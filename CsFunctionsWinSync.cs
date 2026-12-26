using System.Runtime.InteropServices;

namespace Mind8Kernel;

public partial class Dispatcher
{
    [DllImport("kernel32.dll", EntryPoint = "CreateEventA", SetLastError = true)]
    private static extern IntPtr CreateNativeEvent(IntPtr attributes,
        [MarshalAs(UnmanagedType.Bool)] bool manualReset, [MarshalAs(UnmanagedType.Bool)] bool initialState,
        byte[]? name);

    [DllImport("kernel32.dll", EntryPoint = "OpenEventA", SetLastError = true)]
    private static extern IntPtr OpenNativeEvent(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, byte[] name);

    [DllImport("kernel32.dll", EntryPoint = "SetEvent", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetNativeEvent(IntPtr handle);

    [DllImport("kernel32.dll", EntryPoint = "CreateMutexA", SetLastError = true)]
    private static extern IntPtr CreateNativeMutex(IntPtr attributes,
        [MarshalAs(UnmanagedType.Bool)] bool initialOwner, byte[]? name);

    [DllImport("kernel32.dll", EntryPoint = "OpenMutexA", SetLastError = true)]
    private static extern IntPtr OpenNativeMutex(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, byte[] name);

    [DllImport("kernel32.dll", EntryPoint = "ReleaseMutex", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ReleaseNativeMutex(IntPtr handle);

    [DllImport("kernel32.dll", EntryPoint = "WaitForSingleObject", SetLastError = true)]
    private static extern uint WaitNativeSingle(IntPtr handle, uint timeout);

    [DllImport("kernel32.dll", EntryPoint = "WaitForMultipleObjects", SetLastError = true)]
    private static extern uint WaitNativeMultiple(uint count, IntPtr[] handles,
        [MarshalAs(UnmanagedType.Bool)] bool waitAll, uint timeout);

    private byte[]? PopNativeName()
    {
        uint address = PopNativeQuad();
        return address == 0 ? null : [.. ReadNullTerminatedBytes(address), 0];
    }

    private void CreateSyncObject(bool mutex, bool anonymous, bool force)
    {
        EnsureWindowsHandles();
        byte[]? name = anonymous ? null : PopNativeName();
        IntPtr descriptor = IntPtr.Zero, attributes = IntPtr.Zero;
        try
        {
            uint error = AllocateNativeSecurity(out descriptor, out attributes);
            IntPtr handle = IntPtr.Zero;
            bool existed = false;
            if (error == 0)
            {
                handle = mutex
                    ? CreateNativeMutex(attributes, true, name)
                    : CreateNativeEvent(attributes, false, false, name);
                uint apiError = (uint)Marshal.GetLastWin32Error();
                if (handle == IntPtr.Zero)
                    error = apiError;
                else if (apiError == 183)
                {
                    if (force)
                        existed = true;
                    else
                    {
                        if (!CloseNativeHandle(handle))
                            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
                        handle = IntPtr.Zero;
                        error = 183;
                    }
                }
            }
            PushQuadInteger(error == 0 ? RegisterNativeHandle(handle) : 0);
            if (force) PushQuadInteger(existed ? 1u : 0u);
            PushQuadInteger(error);
        }
        finally
        {
            Marshal.FreeHGlobal(attributes);
            Marshal.FreeHGlobal(descriptor);
        }
    }

    private void c_CreateEvent() => CreateSyncObject(mutex: false, anonymous: false, force: false);
    private void c_CreateAnonymousEvent() => CreateSyncObject(mutex: false, anonymous: true, force: false);
    private void c_CreateMutex() => CreateSyncObject(mutex: true, anonymous: false, force: false);
    private void c_CreateMutexForce() => CreateSyncObject(mutex: true, anonymous: false, force: true);

    private void OpenSyncObject(bool mutex)
    {
        EnsureWindowsHandles();
        byte[]? name = PopNativeName();
        if (name is null)
        {
            PushQuadInteger(0); PushQuadInteger(87);
            return;
        }
        IntPtr handle = mutex ? OpenNativeMutex(0x1F0001, false, name) : OpenNativeEvent(0x1F0003, false, name);
        uint error = handle == IntPtr.Zero ? (uint)Marshal.GetLastWin32Error() : 0;
        PushNativeResult(handle, error);
    }

    private void c_OpenEvent() => OpenSyncObject(mutex: false);
    private void c_OpenMutex() => OpenSyncObject(mutex: true);

    private void SignalSyncObject(bool mutex)
    {
        EnsureWindowsHandles();
        uint id = PopNativeQuad();
        if (!nativeHandles.TryGetValue(id, out IntPtr handle))
        {
            PushQuadInteger(6);
            return;
        }
        bool result = mutex ? ReleaseNativeMutex(handle) : SetNativeEvent(handle);
        PushQuadInteger(result ? 0u : (uint)Marshal.GetLastWin32Error());
    }

    private void c_SetEvent() => SignalSyncObject(mutex: false);
    private void c_ReleaseMutex() => SignalSyncObject(mutex: true);

    private void PushWaitResult(uint result, uint count)
    {
        if (result == uint.MaxValue)
        {
            PushQuadInteger(0);
            PushQuadInteger((uint)Marshal.GetLastWin32Error());
        }
        else
        {
            uint value = result < count ? result + 1
                : result >= 0x80 && result - 0x80 < count ? unchecked(0u - (result - 0x80 + 1))
                : 0;
            PushQuadInteger(value);
            PushQuadInteger(0);
        }
    }

    private void c_WaitForSingleObject()
    {
        EnsureWindowsHandles();
        uint timeout = PopNativeQuad();
        uint id = PopNativeQuad();
        if (!nativeHandles.TryGetValue(id, out IntPtr handle))
        {
            PushQuadInteger(0); PushQuadInteger(6);
            return;
        }
        PushWaitResult(WaitNativeSingle(handle, timeout), 1);
    }

    private void c_WaitForMultipleObject()
    {
        EnsureWindowsHandles();
        uint timeout = PopNativeQuad();
        int count = unchecked((int)PopNativeQuad());
        if (count <= 0)
        {
            PushQuadInteger(0); PushQuadInteger(87);
            return;
        }
        IntPtr[] handles = new IntPtr[Math.Min(count, 5)];
        bool invalid = false;
        for (int i = count - 1; i >= 0; i--)
        {
            uint id = PopNativeQuad();
            if (i < handles.Length)
            {
                if (!nativeHandles.TryGetValue(id, out handles[i]))
                    invalid = true;
            }
        }
        if (count > 5)
        {
            PushQuadInteger(0); PushQuadInteger(152);
        }
        else if (invalid)
        {
            PushQuadInteger(0); PushQuadInteger(6);
        }
        else
            PushWaitResult(WaitNativeMultiple((uint)count, handles, false, timeout), (uint)count);
    }
}
