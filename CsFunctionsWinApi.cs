using System.Runtime.InteropServices;

namespace Mind8Kernel;

public partial class Dispatcher
{
    [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleA")]
    private static extern IntPtr GetNativeModuleHandle(byte[] name);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate uint NativeIntegerFunction();

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate uint NativeStringFunction([In] byte[] value);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate uint NativeDirectoryFunction([In, Out] byte[] buffer, uint size);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int NativeMulDivFunction(int number, int numerator, int denominator);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate uint NativeEnvironmentFunction([In] byte[] name, [In, Out] byte[] buffer, uint size);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate uint NativeTempFileNameFunction([In] byte[] path, [In] byte[] prefix,
        uint unique, [In, Out] byte[] buffer);

    private (IntPtr Function, string Name) GetKnownNativeFunction(int argumentCount)
    {
        uint id = PopNativeQuad();
        if (!nativeFunctions.TryGetValue(id, out var function))
            throw new InvalidOperationException($"Unknown or released native function ID 0x{id:X8}.");
        IntPtr kernel32 = GetNativeModuleHandle("kernel32.dll\0"u8.ToArray());
        bool known = function.Module == kernel32 && (function.Name switch
        {
            "GetCurrentProcessId" or "GetCurrentThreadId" or "GetTickCount" => argumentCount == 0,
            "GetFileAttributesA" => argumentCount == 1,
            "GetWindowsDirectoryA" or "GetSystemDirectoryA" => argumentCount == 2,
            "MulDiv" or "GetEnvironmentVariableA" => argumentCount == 3,
            "GetTempFileNameA" => argumentCount == 4,
            "ReadFile" => argumentCount == 5,
            "MultiByteToWideChar" => argumentCount == 6,
            "GetDateFormatEx" => argumentCount == 7,
            "WideCharToMultiByte" => argumentCount == 8,
            "LCMapStringEx" => argumentCount == 9,
            _ => false
        });
        if (!known)
            throw new NotSupportedException($"No {argumentCount}-argument signature is defined for {function.Name}.");
        return (function.Function, function.Name);
    }

    private void c_API0()
    {
        EnsureWindowsHandles();
        var (function, _) = GetKnownNativeFunction(0);
        PushQuadInteger(Marshal.GetDelegateForFunctionPointer<NativeIntegerFunction>(function)());
    }

    private void c_API1()
    {
        EnsureWindowsHandles();
        var (function, _) = GetKnownNativeFunction(1);
        byte[]? name = PopNativeName();
        if (name is null)
            throw new ArgumentException("The API string argument cannot be null.");
        PushQuadInteger(Marshal.GetDelegateForFunctionPointer<NativeStringFunction>(function)(name));
    }

    private void c_API2()
    {
        EnsureWindowsHandles();
        var (function, _) = GetKnownNativeFunction(2);
        uint size = PopNativeQuad();
        uint address = PopNativeQuad();
        if (size != 0 && address == 0)
            throw new ArgumentException("A nonempty API output buffer cannot be null.");
        byte[] buffer = size == 0 ? [] : ReadStringBytes(address, size);
        uint result = Marshal.GetDelegateForFunctionPointer<NativeDirectoryFunction>(function)(buffer, size);
        if (size != 0)
            WriteMemory(address, buffer);
        PushQuadInteger(result);
    }

    private void c_API3()
    {
        EnsureWindowsHandles();
        var (function, name) = GetKnownNativeFunction(3);
        if (name == "MulDiv")
        {
            int denominator = unchecked((int)PopNativeQuad());
            int numerator = unchecked((int)PopNativeQuad());
            int number = unchecked((int)PopNativeQuad());
            int value = Marshal.GetDelegateForFunctionPointer<NativeMulDivFunction>(function)
                (number, numerator, denominator);
            PushQuadInteger(unchecked((uint)value));
            return;
        }

        uint size = PopNativeQuad();
        uint address = PopNativeQuad();
        byte[]? variable = PopNativeName();
        if (variable is null || (size != 0 && address == 0))
            throw new ArgumentException("The API name and nonempty output buffer cannot be null.");
        byte[] buffer = size == 0 ? [] : ReadStringBytes(address, size);
        uint result = Marshal.GetDelegateForFunctionPointer<NativeEnvironmentFunction>(function)(variable, buffer, size);
        if (size != 0)
            WriteMemory(address, buffer);
        PushQuadInteger(result);
    }

    private void c_API4()
    {
        EnsureWindowsHandles();
        var (function, _) = GetKnownNativeFunction(4);
        uint address = PopNativeQuad();
        uint unique = PopNativeQuad();
        byte[]? prefix = PopNativeName();
        byte[]? path = PopNativeName();
        if (path is null || prefix is null || address == 0)
            throw new ArgumentException("The API path, prefix, and output buffer cannot be null.");
        byte[] buffer = ReadStringBytes(address, 260);
        uint result = Marshal.GetDelegateForFunctionPointer<NativeTempFileNameFunction>(function)
            (path, prefix, unique, buffer);
        WriteMemory(address, buffer);
        PushQuadInteger(result);
    }
}
