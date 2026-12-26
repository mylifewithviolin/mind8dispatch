using System.Runtime.InteropServices;

namespace Mind8Kernel;

public partial class Dispatcher
{
    [StructLayout(LayoutKind.Sequential)]
    private struct NativeMemoryInfo
    {
        public IntPtr BaseAddress, AllocationBase;
        public uint AllocationProtect;
        public nuint RegionSize;
        public uint State, Protect, Type;
    }

    [DllImport("kernel32.dll", EntryPoint = "CreateFileMappingA", SetLastError = true)]
    private static extern IntPtr CreateNativeMapping(IntPtr file, IntPtr attributes, uint protection,
        uint sizeHigh, uint sizeLow, byte[]? name);

    [DllImport("kernel32.dll", EntryPoint = "OpenFileMappingA", SetLastError = true)]
    private static extern IntPtr OpenNativeMapping(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, byte[] name);

    [DllImport("kernel32.dll", EntryPoint = "MapViewOfFile", SetLastError = true)]
    private static extern IntPtr MapNativeView(IntPtr mapping, uint access, uint offsetHigh, uint offsetLow, nuint size);

    [DllImport("kernel32.dll", EntryPoint = "UnmapViewOfFile", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnmapNativeView(IntPtr address);

    [DllImport("kernel32.dll", EntryPoint = "VirtualQuery", SetLastError = true)]
    private static extern nuint QueryNativeMemory(IntPtr address, out NativeMemoryInfo info, nuint size);

    private void c_CreateFileMapping()
    {
        EnsureWindowsHandles();
        byte[]? name = PopNativeName();
        uint size = PopNativeQuad();
        uint fileId = PopNativeQuad();
        IntPtr file;
        if (fileId == uint.MaxValue)
            file = new IntPtr(-1);
        else if (!nativeHandles.TryGetValue(fileId, out file))
        {
            PushQuadInteger(0); PushQuadInteger(6);
            return;
        }

        IntPtr descriptor = IntPtr.Zero, attributes = IntPtr.Zero;
        try
        {
            uint error = AllocateNativeSecurity(out descriptor, out attributes);
            IntPtr mapping = IntPtr.Zero;
            if (error == 0)
            {
                mapping = CreateNativeMapping(file, attributes, 4, 0, size, name);
                uint apiError = (uint)Marshal.GetLastWin32Error();
                if (mapping == IntPtr.Zero)
                    error = apiError;
                else if (apiError == 183)
                {
                    if (!CloseNativeHandle(mapping))
                        throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
                    mapping = IntPtr.Zero;
                    error = 183;
                }
            }
            PushNativeResult(mapping, error);
        }
        finally
        {
            Marshal.FreeHGlobal(attributes);
            Marshal.FreeHGlobal(descriptor);
        }
    }

    private void c_OpenFileMapping()
    {
        EnsureWindowsHandles();
        byte[]? name = PopNativeName();
        if (name is null)
        {
            PushQuadInteger(0); PushQuadInteger(87);
            return;
        }
        IntPtr mapping = OpenNativeMapping(2, false, name);
        PushNativeResult(mapping, mapping == IntPtr.Zero ? (uint)Marshal.GetLastWin32Error() : 0);
    }

    private void c_MapViewOfFile()
    {
        EnsureWindowsHandles();
        uint id = PopNativeQuad();
        if (!nativeHandles.TryGetValue(id, out IntPtr mapping))
        {
            PushQuadInteger(0); PushQuadInteger(6);
            return;
        }
        IntPtr pointer = MapNativeView(mapping, 2, 0, 0, 0);
        if (pointer == IntPtr.Zero)
        {
            PushQuadInteger(0); PushQuadInteger((uint)Marshal.GetLastWin32Error());
            return;
        }

        uint error = 0, address = 0;
        if (QueryNativeMemory(pointer, out NativeMemoryInfo info, (nuint)Marshal.SizeOf<NativeMemoryInfo>()) == 0)
            error = (uint)Marshal.GetLastWin32Error();
        else if (info.RegionSize == 0 || info.RegionSize > int.MaxValue)
            error = 8;
        else
        {
            try { address = mp.RegisterMappedView(pointer, (uint)info.RegionSize); }
            catch (OutOfMemoryException) { error = 8; }
            catch (OverflowException) { error = 8; }
        }
        if (error != 0 && !UnmapNativeView(pointer))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        PushQuadInteger(address);
        PushQuadInteger(error);
    }

    private void c_UnmapViewOfFile()
    {
        EnsureWindowsHandles();
        uint address = PopNativeQuad();
        if (!mp.TryGetMappedView(address, out IntPtr pointer))
        {
            PushQuadInteger(487);
            return;
        }
        if (!UnmapNativeView(pointer))
        {
            PushQuadInteger((uint)Marshal.GetLastWin32Error());
            return;
        }
        mp.RemoveMappedView(address);
        PushQuadInteger(0);
    }
}
