using System.Runtime.InteropServices;

namespace Mind8Kernel;

public partial class Dispatcher
{
    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int NativeReadFunction(IntPtr handle, [In, Out] byte[]? buffer, uint size,
        out uint read, IntPtr overlapped);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int NativeMultiByteFunction(uint codePage, uint flags, [In] byte[] input, int inputLength,
        [In, Out] byte[]? output, int outputLength);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int NativeDateFunction([In] byte[]? locale, uint flags, [In] byte[]? date,
        [In] byte[]? format, [In, Out] byte[]? output, int outputLength, IntPtr calendar);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int NativeWideByteFunction(uint codePage, uint flags, [In] byte[] input, int inputLength,
        [In, Out] byte[]? output, int outputLength, IntPtr defaultCharacter, IntPtr usedDefaultCharacter);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate int NativeMapStringFunction([In] byte[]? locale, uint flags, [In] byte[] input,
        int inputLength, [In, Out] byte[]? output, int outputLength, IntPtr version, IntPtr reserved, IntPtr sortHandle);

    private byte[] ReadWideString(uint address)
    {
        List<byte> bytes = [];
        for (uint offset = 0; ; offset = checked(offset + 2))
        {
            byte[] unit = ReadStringBytes(AddAddress(address, offset), 2);
            bytes.AddRange(unit);
            if (unit[0] == 0 && unit[1] == 0)
                return [.. bytes];
        }
    }

    private byte[] ReadTypedInput(uint address, int length, bool wide)
    {
        if (address == 0)
            throw new ArgumentException("The API input buffer cannot be null.");
        if (length == -1)
            return wide ? ReadWideString(address) : [.. ReadNullTerminatedBytes(address), 0];
        if (length < 0)
            throw new ArgumentOutOfRangeException(nameof(length));
        return ReadStringBytes(address, checked((uint)length * (wide ? 2u : 1u)));
    }

    private byte[]? ReadTypedOutput(uint address, int length, bool wide)
    {
        if (length < 0)
            throw new ArgumentOutOfRangeException(nameof(length));
        if (length == 0)
            return null;
        if (address == 0)
            throw new ArgumentException("A nonempty API output buffer cannot be null.");
        return ReadStringBytes(address, checked((uint)length * (wide ? 2u : 1u)));
    }

    private void c_API5()
    {
        EnsureWindowsHandles();
        var (function, _) = GetKnownNativeFunction(5);
        uint overlapped = PopNativeQuad();
        uint countAddress = PopNativeQuad();
        uint size = PopNativeQuad();
        uint bufferAddress = PopNativeQuad();
        uint handleId = PopNativeQuad();
        if (overlapped != 0)
            throw new NotSupportedException("Overlapped ReadFile is not supported by the typed API bridge.");
        if (!nativeHandles.TryGetValue(handleId, out IntPtr handle))
            throw new InvalidOperationException($"Unknown or closed native handle 0x{handleId:X8}.");
        if (countAddress == 0)
            throw new ArgumentException("ReadFile requires a byte-count output address.");
        _ = ReadStringBytes(countAddress, 4);
        byte[]? buffer = ReadTypedOutput(bufferAddress, checked((int)size), false);
        int result = Marshal.GetDelegateForFunctionPointer<NativeReadFunction>(function)
            (handle, buffer, size, out uint read, IntPtr.Zero);
        if (buffer is not null)
            WriteMemory(bufferAddress, buffer);
        WriteMemoryWord(countAddress, read);
        PushQuadInteger(unchecked((uint)result));
    }

    private void c_API6()
    {
        EnsureWindowsHandles();
        var (function, _) = GetKnownNativeFunction(6);
        int outputLength = unchecked((int)PopNativeQuad());
        uint outputAddress = PopNativeQuad();
        int inputLength = unchecked((int)PopNativeQuad());
        uint inputAddress = PopNativeQuad();
        uint flags = PopNativeQuad();
        uint codePage = PopNativeQuad();
        byte[] input = ReadTypedInput(inputAddress, inputLength, false);
        byte[]? output = ReadTypedOutput(outputAddress, outputLength, true);
        int result = Marshal.GetDelegateForFunctionPointer<NativeMultiByteFunction>(function)
            (codePage, flags, input, inputLength, output, outputLength);
        if (output is not null)
            WriteMemory(outputAddress, output);
        PushQuadInteger(unchecked((uint)result));
    }

    private void c_API7()
    {
        EnsureWindowsHandles();
        var (function, _) = GetKnownNativeFunction(7);
        uint calendar = PopNativeQuad();
        int outputLength = unchecked((int)PopNativeQuad());
        uint outputAddress = PopNativeQuad();
        uint formatAddress = PopNativeQuad();
        uint dateAddress = PopNativeQuad();
        uint flags = PopNativeQuad();
        uint localeAddress = PopNativeQuad();
        if (calendar != 0)
            throw new NotSupportedException("GetDateFormatEx requires a null reserved calendar argument.");
        byte[]? locale = localeAddress == 0 ? null : ReadWideString(localeAddress);
        byte[]? date = dateAddress == 0 ? null : ReadStringBytes(dateAddress, 16);
        byte[]? format = formatAddress == 0 ? null : ReadWideString(formatAddress);
        byte[]? output = ReadTypedOutput(outputAddress, outputLength, true);
        int result = Marshal.GetDelegateForFunctionPointer<NativeDateFunction>(function)
            (locale, flags, date, format, output, outputLength, IntPtr.Zero);
        if (output is not null)
            WriteMemory(outputAddress, output);
        PushQuadInteger(unchecked((uint)result));
    }

    private void c_API8()
    {
        EnsureWindowsHandles();
        var (function, _) = GetKnownNativeFunction(8);
        uint usedDefault = PopNativeQuad();
        uint defaultCharacter = PopNativeQuad();
        int outputLength = unchecked((int)PopNativeQuad());
        uint outputAddress = PopNativeQuad();
        int inputLength = unchecked((int)PopNativeQuad());
        uint inputAddress = PopNativeQuad();
        uint flags = PopNativeQuad();
        uint codePage = PopNativeQuad();
        if (defaultCharacter != 0 || usedDefault != 0)
            throw new NotSupportedException("WideCharToMultiByte default-character pointers are not supported.");
        byte[] input = ReadTypedInput(inputAddress, inputLength, true);
        byte[]? output = ReadTypedOutput(outputAddress, outputLength, false);
        int result = Marshal.GetDelegateForFunctionPointer<NativeWideByteFunction>(function)
            (codePage, flags, input, inputLength, output, outputLength, IntPtr.Zero, IntPtr.Zero);
        if (output is not null)
            WriteMemory(outputAddress, output);
        PushQuadInteger(unchecked((uint)result));
    }

    private void c_API9()
    {
        EnsureWindowsHandles();
        var (function, _) = GetKnownNativeFunction(9);
        uint sortHandle = PopNativeQuad();
        uint reserved = PopNativeQuad();
        uint version = PopNativeQuad();
        int outputLength = unchecked((int)PopNativeQuad());
        uint outputAddress = PopNativeQuad();
        int inputLength = unchecked((int)PopNativeQuad());
        uint inputAddress = PopNativeQuad();
        uint flags = PopNativeQuad();
        uint localeAddress = PopNativeQuad();
        if (version != 0 || reserved != 0 || sortHandle != 0 || (flags != 0x100 && flags != 0x200))
            throw new NotSupportedException("LCMapStringEx supports only lowercase or uppercase mapping without optional pointers.");
        byte[]? locale = localeAddress == 0 ? null : ReadWideString(localeAddress);
        byte[] input = ReadTypedInput(inputAddress, inputLength, true);
        byte[]? output = ReadTypedOutput(outputAddress, outputLength, true);
        int result = Marshal.GetDelegateForFunctionPointer<NativeMapStringFunction>(function)
            (locale, flags, input, inputLength, output, outputLength, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        if (output is not null)
            WriteMemory(outputAddress, output);
        PushQuadInteger(unchecked((uint)result));
    }
}
