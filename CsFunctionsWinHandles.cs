using System.Buffers.Binary;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Mind8Kernel;

public partial class Dispatcher
{
    private readonly Dictionary<uint, IntPtr> nativeHandles = [];
    private uint nextNativeHandle = 0xD0000000;

    [DllImport("kernel32.dll", EntryPoint = "CreatePipe", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateNativePipe(out IntPtr read, out IntPtr write, IntPtr attributes, uint size);

    [DllImport("kernel32.dll", EntryPoint = "CreateFileA", SetLastError = true)]
    private static extern IntPtr CreateNativeFile(byte[] name, uint access, uint share, IntPtr attributes,
        uint disposition, uint flags, IntPtr template);

    [DllImport("kernel32.dll", EntryPoint = "ReadFile", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ReadNativeFile(IntPtr handle, byte[] buffer, uint count, out uint read, IntPtr overlapped);

    [DllImport("kernel32.dll", EntryPoint = "WriteFile", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WriteNativeFile(IntPtr handle, byte[] buffer, uint count, out uint written, IntPtr overlapped);

    [DllImport("kernel32.dll", EntryPoint = "CloseHandle", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseNativeHandle(IntPtr handle);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool InitializeSecurityDescriptor(IntPtr descriptor, uint revision);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetSecurityDescriptorDacl(IntPtr descriptor,
        [MarshalAs(UnmanagedType.Bool)] bool present, IntPtr dacl,
        [MarshalAs(UnmanagedType.Bool)] bool defaulted);

    private static void EnsureWindowsHandles()
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Windows handle opcodes require Windows.");
    }

    private uint RegisterNativeHandle(IntPtr handle)
    {
        uint first = nextNativeHandle;
        do
        {
            uint id = nextNativeHandle++;
            if (nextNativeHandle < 0xD0000000 || nextNativeHandle >= 0xE0000000)
                nextNativeHandle = 0xD0000000;
            if (nativeHandles.TryAdd(id, handle))
                return id;
        } while (nextNativeHandle != first);
        throw new InvalidOperationException("No virtual Windows handles are available.");
    }

    private uint PopNativeQuad()
    {
        dtp.PopUl();
        return dtp.PopUl();
    }

    private void PushNativeResult(IntPtr handle, uint error)
    {
        PushQuadInteger(error == 0 ? RegisterNativeHandle(handle) : 0);
        PushQuadInteger(error);
    }

    private uint AllocateNativeSecurity(out IntPtr descriptor, out IntPtr attributes)
    {
        descriptor = IntPtr.Zero;
        attributes = IntPtr.Zero;
        if (!UseLowSecurity) return 0;

        descriptor = Marshal.AllocHGlobal(64);
        if (!InitializeSecurityDescriptor(descriptor, 1) ||
            !SetSecurityDescriptorDacl(descriptor, true, IntPtr.Zero, false))
            return (uint)Marshal.GetLastWin32Error();

        var security = new PipeSecurityAttributes
        {
            Length = (uint)Marshal.SizeOf<PipeSecurityAttributes>(),
            SecurityDescriptor = descriptor,
            InheritHandle = true
        };
        attributes = Marshal.AllocHGlobal(Marshal.SizeOf<PipeSecurityAttributes>());
        Marshal.StructureToPtr(security, attributes, false);
        return 0;
    }

    private void c_createAnonymousPipe()
    {
        EnsureWindowsHandles();
        uint size = PopNativeQuad();
        IntPtr descriptor = IntPtr.Zero;
        IntPtr attributes = IntPtr.Zero;
        try
        {
            uint securityError = AllocateNativeSecurity(out descriptor, out attributes);
            if (securityError != 0)
            {
                PushQuadInteger(0); PushQuadInteger(0); PushQuadInteger(securityError);
                return;
            }

            if (!CreateNativePipe(out IntPtr read, out IntPtr write, attributes, size))
            {
                uint error = (uint)Marshal.GetLastWin32Error();
                PushQuadInteger(0); PushQuadInteger(0); PushQuadInteger(error);
                return;
            }
            PushQuadInteger(RegisterNativeHandle(write));
            PushQuadInteger(RegisterNativeHandle(read));
            PushQuadInteger(0);
        }
        finally
        {
            Marshal.FreeHGlobal(attributes);
            Marshal.FreeHGlobal(descriptor);
        }
    }

    private void c_CreateFile()
    {
        EnsureWindowsHandles();
        uint create = PopNativeQuad();
        uint address = PopNativeQuad();
        byte[] name = [.. ReadNullTerminatedBytes(address), 0];
        IntPtr handle = CreateNativeFile(name, 0xC0000000, 3, IntPtr.Zero,
            create == 0 ? 3u : 4u, 0x80, IntPtr.Zero);
        uint error = handle == new IntPtr(-1) ? (uint)Marshal.GetLastWin32Error() : 0;
        PushNativeResult(handle, error);
    }

    private void c_closeHandle()
    {
        EnsureWindowsHandles();
        uint id = PopNativeQuad();
        if (!nativeHandles.TryGetValue(id, out IntPtr handle))
        {
            PushQuadInteger(6);
            return;
        }
        if (!CloseNativeHandle(handle))
        {
            PushQuadInteger((uint)Marshal.GetLastWin32Error());
            return;
        }
        nativeHandles.Remove(id);
        PushQuadInteger(0);
    }

    private uint ReadHandle(IntPtr handle, byte[] buffer, uint size, out uint read)
    {
        if (!ReadNativeFile(handle, buffer, size, out read, IntPtr.Zero))
            return (uint)Marshal.GetLastWin32Error();
        return 0;
    }

    private uint WriteHandle(IntPtr handle, byte[] buffer)
    {
        if (!WriteNativeFile(handle, buffer, (uint)buffer.Length, out uint written, IntPtr.Zero))
            return (uint)Marshal.GetLastWin32Error();
        return written == buffer.Length ? 0u : 112u;
    }

    private void ReadFileExCore(bool fixedSize, bool block)
    {
        EnsureWindowsHandles();
        uint id = PopNativeQuad();
        uint size = dtp.PopUl();
        uint address = dtp.PopUl();
        uint resultSize = fixedSize ? size : 0;
        uint error = 0;
        if (!nativeHandles.TryGetValue(id, out IntPtr handle))
            error = 6;
        else if (size > int.MaxValue)
            error = 87;
        else
        {
            uint wanted = size;
            if (block)
            {
                byte[] prefix = new byte[2];
                error = ReadHandle(handle, prefix, 2, out uint readPrefix);
                if (error == 0 && readPrefix != 2) error = 38;
                if (error == 0)
                {
                    wanted = BinaryPrimitives.ReadUInt16LittleEndian(prefix);
                    if (wanted > size) error = 111;
                }
            }
            if (error == 0)
            {
                byte[] bytes = new byte[(int)wanted];
                error = ReadHandle(handle, bytes, wanted, out uint read);
                if (read > 0) WriteMemory(address, bytes.AsSpan(0, (int)read));
                if (error == 0 && (fixedSize || block) && read != wanted) error = 38;
                if (!fixedSize && (!block || error == 0)) resultSize = read;
            }
        }
        dtp.PushUl(address);
        dtp.PushUl(resultSize);
        PushQuadInteger(error);
    }

    private void c_readFileEx() => ReadFileExCore(fixedSize: false, block: false);
    private void c_readFixedSizeEx() => ReadFileExCore(fixedSize: true, block: false);
    private void c_readBlockEx() => ReadFileExCore(fixedSize: false, block: true);

    private void WriteFileExCore(bool block)
    {
        EnsureWindowsHandles();
        uint id = PopNativeQuad();
        uint size = dtp.PopUl();
        uint address = dtp.PopUl();
        uint error;
        if (!nativeHandles.TryGetValue(id, out IntPtr handle))
            error = 6;
        else
        {
            uint length = block ? (ushort)size : size;
            error = 0;
            if (block)
            {
                byte[] prefix = new byte[2];
                BinaryPrimitives.WriteUInt16LittleEndian(prefix, (ushort)length);
                error = WriteHandle(handle, prefix);
            }
            if (error == 0) error = WriteHandle(handle, ReadStringBytes(address, length));
        }
        PushQuadInteger(error);
    }

    private void c_writeEx() => WriteFileExCore(block: false);
    private void c_writeBlockEx() => WriteFileExCore(block: true);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeStartupInfo
    {
        public uint Size;
        public IntPtr Reserved, Desktop, Title;
        public uint X, Y, XSize, YSize, XCountChars, YCountChars, FillAttribute, Flags;
        public ushort ShowWindow, ReservedSize;
        public IntPtr Reserved2, StdInput, StdOutput, StdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeProcessInfo
    {
        public IntPtr Process, Thread;
        public uint ProcessId, ThreadId;
    }

    [DllImport("kernel32.dll", EntryPoint = "CreateProcessA", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateNativeProcess(IntPtr application, [In, Out] byte[] command,
        IntPtr processAttributes, IntPtr threadAttributes, [MarshalAs(UnmanagedType.Bool)] bool inherit,
        uint flags, IntPtr environment, IntPtr directory, ref NativeStartupInfo startup, out NativeProcessInfo info);

    [DllImport("kernel32.dll", EntryPoint = "GetExitCodeProcess", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetNativeProcessExitCode(IntPtr process, out uint exitCode);

    private void c_CreateProcess()
    {
        EnsureWindowsHandles();
        uint flags = PopNativeQuad();
        uint address = PopNativeQuad();
        byte[] command = [.. ReadNullTerminatedBytes(address), 0];
        IntPtr descriptor = IntPtr.Zero, attributes = IntPtr.Zero;
        try
        {
            uint error = AllocateNativeSecurity(out descriptor, out attributes);
            var startup = new NativeStartupInfo { Size = (uint)Marshal.SizeOf<NativeStartupInfo>() };
            NativeProcessInfo info = default;
            if (error == 0 && !CreateNativeProcess(IntPtr.Zero, command, attributes, attributes,
                true, flags, IntPtr.Zero, IntPtr.Zero, ref startup, out info))
                error = (uint)Marshal.GetLastWin32Error();
            if (error != 0)
            {
                PushQuadInteger(0); PushQuadInteger(0); PushQuadInteger(error);
                return;
            }
            if (!CloseNativeHandle(info.Thread))
            {
                int closeError = Marshal.GetLastWin32Error();
                CloseNativeHandle(info.Process);
                throw new Win32Exception(closeError, "Could not close the process thread handle.");
            }
            PushQuadInteger(RegisterNativeHandle(info.Process));
            PushQuadInteger(info.ProcessId);
            PushQuadInteger(0);
        }
        finally
        {
            Marshal.FreeHGlobal(attributes);
            Marshal.FreeHGlobal(descriptor);
        }
    }

    private void c_procstatus_2()
    {
        EnsureWindowsHandles();
        uint id = PopNativeQuad();
        uint result = 0;
        uint error;
        if (!nativeHandles.TryGetValue(id, out IntPtr process))
            error = 6;
        else if (!GetNativeProcessExitCode(process, out result))
            error = (uint)Marshal.GetLastWin32Error();
        else
            error = 0;
        PushQuadInteger(result);
        PushQuadInteger(error);
    }
}
