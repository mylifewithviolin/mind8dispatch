using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Mind8Kernel;

public partial class Dispatcher
{
    [StructLayout(LayoutKind.Explicit, Size = 20)]
    private struct NativeConsoleInputRecord
    {
        [FieldOffset(0)] public ushort EventType;
        [FieldOffset(4)] public int KeyDown;
        [FieldOffset(14)] public byte AsciiChar;
    }

    [DllImport("kernel32.dll", EntryPoint = "GetStdHandle", SetLastError = true)]
    private static extern IntPtr GetNativeStandardHandle(int id);

    [DllImport("kernel32.dll", EntryPoint = "PeekConsoleInputA", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PeekNativeConsoleInput(IntPtr handle, [Out] NativeConsoleInputRecord[] records,
        uint count, out uint read);

    private static int CountConsoleKeys(NativeConsoleInputRecord[] records, int count)
    {
        int keys = 0;
        for (int i = 0; i < count; i++)
        {
            if (records[i].EventType != 1 || records[i].KeyDown == 0) continue;
            if (records[i].AsciiChar == 13) return -1;
            keys++;
        }
        return keys;
    }

    private void c_isCRTyped()
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Console input inspection requires Windows.");

        IntPtr input = GetNativeStandardHandle(-10);
        var records = new NativeConsoleInputRecord[160];
        if (!PeekNativeConsoleInput(input, records, (uint)records.Length, out uint read))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not inspect console input.");
        PushQuadInteger(unchecked((uint)CountConsoleKeys(records, (int)read)));
    }
}
