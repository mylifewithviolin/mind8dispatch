using System.Runtime.InteropServices;

namespace Mind8Kernel;

public partial class Dispatcher
{
    private readonly Dictionary<uint, IntPtr> nativeModules = [];
    private readonly Dictionary<uint, (IntPtr Function, IntPtr Module, string Name)> nativeFunctions = [];
    private uint nextModuleId = 0xF0000000;
    private uint nextFunctionId = 0xF4000000;

    [DllImport("kernel32.dll", EntryPoint = "LoadLibraryA", SetLastError = true)]
    private static extern IntPtr LoadNativeLibrary(byte[] name);

    [DllImport("kernel32.dll", EntryPoint = "GetProcAddress", SetLastError = true)]
    private static extern IntPtr GetNativeFunction(IntPtr module, byte[] name);

    [DllImport("kernel32.dll", EntryPoint = "FreeLibrary", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool FreeNativeLibrary(IntPtr module);

    private static uint AllocateNativeId<T>(Dictionary<uint, T> table, ref uint next, uint first, uint limit, T value)
    {
        uint start = next;
        do
        {
            uint id = next++;
            if (next == limit) next = first;
            if (table.TryAdd(id, value)) return id;
        } while (next != start);
        throw new InvalidOperationException("The virtual library ID range is exhausted.");
    }

    private uint RegisterModule(IntPtr module)
    {
        bool registered = false;
        try
        {
            uint id = AllocateNativeId(nativeModules, ref nextModuleId, 0xF0000000, 0xF4000000, module);
            registered = true;
            return id;
        }
        finally
        {
            if (!registered && !FreeNativeLibrary(module))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }
    }

    private uint RegisterFunction(IntPtr module, IntPtr function, byte[] name) =>
        AllocateNativeId(nativeFunctions, ref nextFunctionId, 0xF4000000, 0xF8000000,
            (function, module, System.Text.Encoding.ASCII.GetString(name, 0, name.Length - 1)));

    private void c_load_module()
    {
        EnsureWindowsHandles();
        byte[]? functionName = PopNativeName();
        byte[]? moduleName = PopNativeName();
        if (moduleName is null)
        {
            PushQuadInteger(0);
            return;
        }
        IntPtr module = LoadNativeLibrary(moduleName);
        if (module == IntPtr.Zero)
        {
            PushQuadInteger(0);
            return;
        }
        RegisterModule(module);
        IntPtr function = functionName is null ? IntPtr.Zero : GetNativeFunction(module, functionName);
        PushQuadInteger(function == IntPtr.Zero ? 1 : RegisterFunction(module, function, functionName!));
    }

    private void c_load_module_only()
    {
        EnsureWindowsHandles();
        byte[]? name = PopNativeName();
        IntPtr module = name is null ? IntPtr.Zero : LoadNativeLibrary(name);
        PushQuadInteger(module == IntPtr.Zero ? 0 : RegisterModule(module));
    }

    private void c_get_funcaddr_only()
    {
        EnsureWindowsHandles();
        uint id = PopNativeQuad();
        byte[]? name = PopNativeName();
        if (name is null || !nativeModules.TryGetValue(id, out IntPtr module))
        {
            PushQuadInteger(0);
            return;
        }
        IntPtr function = GetNativeFunction(module, name);
        PushQuadInteger(function == IntPtr.Zero ? 0 : RegisterFunction(module, function, name));
    }

    private bool FreeModule(uint id)
    {
        if (!nativeModules.TryGetValue(id, out IntPtr module) || !FreeNativeLibrary(module))
            return false;
        nativeModules.Remove(id);
        if (!nativeModules.Values.Contains(module))
        {
            foreach (uint function in nativeFunctions.Where(entry => entry.Value.Module == module)
                .Select(entry => entry.Key).ToArray())
                nativeFunctions.Remove(function);
        }
        return true;
    }

    private void c_free_library()
    {
        EnsureWindowsHandles();
        PushQuadInteger(FreeModule(PopNativeQuad()) ? 1u : 0u);
    }

    private void DisposeNativeModules()
    {
        foreach (uint id in nativeModules.Keys.ToArray())
            if (!FreeModule(id))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
    }
}
