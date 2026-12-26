using System.Buffers.Binary;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace Mind8Kernel
{
    public partial class Dispatcher
    {
        private bool UseLowSecurity { get; set; }
        private static bool ctrlCSignalReceived;
        private static bool ctrlBreakSignalReceived;
        private static bool ctrlCSignalSuppressed;
        private static bool ctrlBreakSignalSuppressed;
        private static bool cancelKeyHandlerRegistered;
        private static bool isdst;
        private static (int Year, int Month, int Day, int Weekday, int Hour, int Minute, int Second) unitime;
        private int runtimeErrno;
        private readonly Dictionary<int, Stream> openFiles = [];
        private readonly Dictionary<int, string> openFilePaths = [];
        private readonly Dictionary<uint, IEnumerator<FileSystemInfo>> openDirectories = [];
        private readonly Dictionary<Stream, int> openFileReferenceCounts = [];
        private readonly Dictionary<int, int> standardHandleAliases = [];
        private readonly int[] standardHandleReferenceCounts = [1, 1, 1];
        private readonly bool[] standardHandleClosed = new bool[3];

        private void LowSecurityMode() => UseLowSecurity = true;
        private void HighSecurityMode() => UseLowSecurity = false;

        private void EnableCtrlCSignal(){
            ctrlCSignalSuppressed = false;
            if(!Console.IsInputRedirected){
                Console.TreatControlCAsInput = false;
            }
        }

        private static void RegisterCancelKeyHandler()
        {
            if (cancelKeyHandlerRegistered)
                return;
            Console.CancelKeyPress += HandleConsoleCancelKeyPress;
            cancelKeyHandlerRegistered = true;
        }

        private static void HandleConsoleCancelKeyPress(object? sender, ConsoleCancelEventArgs args)
        {
            if (args.SpecialKey == ConsoleSpecialKey.ControlC && ctrlCSignalSuppressed)
            {
                ctrlCSignalReceived = true;
                args.Cancel = true;
            }
            else if (args.SpecialKey == ConsoleSpecialKey.ControlBreak && ctrlBreakSignalSuppressed)
            {
                ctrlBreakSignalReceived = true;
                args.Cancel = true;
            }
        }

        private void IsBreaked()
        {
            PushQuadInteger(ctrlCSignalReceived ? 1u : 0u);
            ctrlCSignalReceived = false;
        }

        private void IsBreakedBreak()
        {
            PushQuadInteger(ctrlBreakSignalReceived ? 1u : 0u);
            ctrlBreakSignalReceived = false;
        }

        private void SuppressCtrlCSignal()
        {
            ctrlCSignalSuppressed = true;
            RegisterCancelKeyHandler();
        }

        private void SuppressCtrlBREAKSignal()
        {
            ctrlBreakSignalSuppressed = true;
            RegisterCancelKeyHandler();
        }

        private void CTimeOrFtime()
        {
            dtp.PopUl();
            uint mode = dtp.PopUl();
            DateTimeOffset now = DateTimeOffset.UtcNow;
            if (mode == 0)
            {
                PushQuadInteger(1);
                return;
            }

            PushQuadInteger(unchecked((uint)now.ToUnixTimeSeconds()));
            if (mode != 1)
                PushQuadInteger((uint)now.Millisecond);
        }

        private void CLocaltime()
        {
            dtp.PopUl();
            uint timestamp = dtp.PopUl();
            DateTime localTime = DateTimeOffset.FromUnixTimeSeconds(timestamp).LocalDateTime;
            PushQuadInteger((uint)localTime.Year);
            PushQuadInteger((uint)localTime.Month);
            PushQuadInteger((uint)localTime.Day);
            PushQuadInteger((uint)localTime.DayOfWeek);
            PushQuadInteger((uint)localTime.Hour);
            PushQuadInteger((uint)localTime.Minute);
            PushQuadInteger((uint)localTime.Second);
            isdst = TimeZoneInfo.Local.IsDaylightSavingTime(localTime);
        }

        private void CCtime()
        {
            dtp.PopUl();
            uint timestamp = dtp.PopUl();
            DateTime localTime = DateTimeOffset.FromUnixTimeSeconds(timestamp).LocalDateTime;
            byte[] value = System.Text.Encoding.ASCII.GetBytes(
                localTime.ToString("ddd MMM dd HH:mm:ss yyyy", System.Globalization.CultureInfo.InvariantCulture));
            dtp.PushUl(mp.AppendBytes(value));
            dtp.PushUl((uint)value.Length);
        }

        private void CGmtime()
        {
            dtp.PopUl();
            uint timestamp = dtp.PopUl();
            DateTime utcTime = DateTimeOffset.FromUnixTimeSeconds(unchecked((int)timestamp)).UtcDateTime;
            PushQuadInteger((uint)utcTime.Year);
            PushQuadInteger((uint)utcTime.Month);
            PushQuadInteger((uint)utcTime.Day);
            PushQuadInteger((uint)utcTime.DayOfWeek);
            PushQuadInteger((uint)utcTime.Hour);
            PushQuadInteger((uint)utcTime.Minute);
            PushQuadInteger((uint)utcTime.Second);
        }

        private void CMktime()
        {
            int PopQuadSigned()
            {
                dtp.PopUl();
                return unchecked((int)dtp.PopUl());
            }

            int second = PopQuadSigned();
            int minute = PopQuadSigned();
            int hour = PopQuadSigned();
            _ = PopQuadSigned();
            int day = PopQuadSigned();
            int month = unchecked(PopQuadSigned() - 1);
            int year = PopQuadSigned();
            int yearAdjustment = Math.DivRem(month, 12, out int normalizedMonth);
            if (normalizedMonth < 0)
            {
                normalizedMonth += 12;
                yearAdjustment--;
            }

            DateTime localTime = new DateTime(checked(year + yearAdjustment), normalizedMonth + 1, 1,
                0, 0, 0, DateTimeKind.Unspecified)
                .AddDays((long)day - 1)
                .AddHours(hour)
                .AddMinutes(minute)
                .AddSeconds(second);
            unitime = (localTime.Year, localTime.Month - 1, localTime.Day, (int)localTime.DayOfWeek,
                localTime.Hour, localTime.Minute, localTime.Second);
            long timestamp = new DateTimeOffset(localTime, TimeZoneInfo.Local.GetUtcOffset(localTime))
                .ToUnixTimeSeconds();

            PushQuadInteger((uint)localTime.Year);
            PushQuadInteger((uint)localTime.Month);
            PushQuadInteger((uint)localTime.Day);
            PushQuadInteger((uint)localTime.DayOfWeek);
            PushQuadInteger((uint)localTime.Hour);
            PushQuadInteger((uint)localTime.Minute);
            PushQuadInteger((uint)localTime.Second);
            PushQuadInteger(unchecked((uint)timestamp));
        }

        private void CAsctime()
        {
            dtp.PopUl();
            dtp.PopUl();
            string day = unitime.Day.ToString(System.Globalization.CultureInfo.InvariantCulture)
                .PadLeft(2, ' ');
            string weekday = System.Globalization.CultureInfo.InvariantCulture.DateTimeFormat
                .AbbreviatedDayNames[unitime.Weekday];
            string month = System.Globalization.CultureInfo.InvariantCulture.DateTimeFormat
                .AbbreviatedMonthNames[unitime.Month];
            string value = $"{weekday} {month} {day} {unitime.Hour:D2}:{unitime.Minute:D2}:{unitime.Second:D2} " +
                $"{unitime.Year:D4}\n\0";
            dtp.PushUl(mp.AppendBytes(Encoding.ASCII.GetBytes(value)));
            dtp.PushUl(0);
        }

        private void C_CLOCKS_PER_SEC() => PushQuadInteger(1000);

        private void C_clock()
        {
            using Process process = Process.GetCurrentProcess();
            PushQuadInteger(unchecked((uint)process.TotalProcessorTime.TotalMilliseconds));
        }

        private void C_sleep()
        {
            dtp.PopUl();
            uint milliseconds = dtp.PopUl();
            if (milliseconds == 0)
            {
                Thread.Sleep(0);
                return;
            }

            while (milliseconds > 0)
            {
                uint delay = Math.Min(milliseconds, (uint)int.MaxValue);
                Thread.Sleep((int)delay);
                milliseconds -= delay;
            }
        }

        [DllImport("ucrtbase.dll", EntryPoint = "_wchmod", CallingConvention = CallingConvention.Cdecl,
            CharSet = CharSet.Unicode)]
        private static extern int NativeChmod([MarshalAs(UnmanagedType.LPWStr)] string path, int mode);

        private void C_chmod()
        {
            dtp.PopUl();
            int mode = unchecked((int)dtp.PopUl());
            uint pathAddress = dtp.PopUl();
            if (!OperatingSystem.IsWindows())
                throw new PlatformNotSupportedException("c_chmod currently requires the Windows UCRT.");

            string path = Encoding.GetEncoding("shift_jis")
                .GetString(ReadNullTerminatedBytes(pathAddress));
            int result = NativeChmod(path, mode);
            if (result == 0)
            {
                PushQuadInteger(0);
                return;
            }

            int error = Marshal.ReadInt32(NativeErrnoAddress());
            if (error == 0)
                throw new InvalidOperationException("_wchmod failed without setting errno.");
            runtimeErrno = error;
            PushQuadInteger((uint)error);
        }

        private void C_STILL_ACTIVE() => PushQuadInteger(259);
        private void get_process_id() => PushQuadInteger((uint)Environment.ProcessId);

        private void C_wait()
        {
            dtp.PopUl();
            int processId = unchecked((int)dtp.PopUl());
            if (!OperatingSystem.IsWindows())
                throw new PlatformNotSupportedException("c_wait requires the Windows C runtime.");

            IntPtr result = NativeCWait(out int status, new IntPtr(processId), 0);
            if (result.ToInt64() == -1)
            {
                PushQuadInteger(0);
                PushQuadInteger(0);
                PushQuadInteger(12);
                return;
            }

            PushQuadInteger(unchecked((uint)(status & 0xFFFF)));
            PushQuadInteger(unchecked((uint)processId));
            PushQuadInteger(0);
        }

        private void C_CREATE_NEW_CONSOLE() => PushQuadInteger(0x10);
        private void C_DETACHED_PROCESS() => PushQuadInteger(0x8);
        private void C_HIGH_PRIORITY_CLASS() => PushQuadInteger(0x80);
        private void C_IDLE_PRIORITY_CLASS() => PushQuadInteger(0x40);
        private void C_NORMAL_PRIORITY_CLASS() => PushQuadInteger(0x20);
        private void C_REALTIME_PRIORITY_CLASS() => PushQuadInteger(0x100);
        private void C_INFINITE() => PushQuadInteger(uint.MaxValue);
        private void C_WAIT_OBJECT_0() => PushQuadInteger(0);
        private void C_WAIT_ABANDONED_0() => PushQuadInteger(0x80);
        private void C_WAIT_TIMEOUT() => PushQuadInteger(0x102);
        private void C_HKEY_CLASSES_ROOT() => PushQuadInteger(0x80000000);
        private void C_HKEY_CURRENT_USER() => PushQuadInteger(0x80000001);
        private void C_HKEY_LOCAL_MACHINE() => PushQuadInteger(0x80000002);
        private void C_HKEY_USERS() => PushQuadInteger(0x80000003);

        private void C_get_registry_value()
        {
            uint valueNameAddress = dtp.PopUl();
            uint subkeyAddress = dtp.PopUl();
            dtp.PopUl();
            uint topKey = dtp.PopUl();
            if (!OperatingSystem.IsWindows())
                throw new PlatformNotSupportedException("Registry access requires Windows.");

            RegistryHive hive = topKey switch
            {
                0x80000000 => RegistryHive.ClassesRoot,
                0x80000001 => RegistryHive.CurrentUser,
                0x80000002 => RegistryHive.LocalMachine,
                0x80000003 => RegistryHive.Users,
                _ => (RegistryHive)(-1)
            };
            if (!Enum.IsDefined(hive))
            {
                PushEmptyRegistryString();
                return;
            }

            string subkey = Encoding.GetEncoding("shift_jis")
                .GetString(ReadNullTerminatedBytes(subkeyAddress));
            string valueName = Encoding.GetEncoding("shift_jis")
                .GetString(ReadNullTerminatedBytes(valueNameAddress));
            using RegistryKey root = RegistryKey.OpenBaseKey(hive, RegistryView.Default);
            using RegistryKey? key = root.OpenSubKey(subkey);
            object? value = key?.GetValue(valueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            if (value is null)
            {
                PushEmptyRegistryString();
                return;
            }

            Encoding encoding = Encoding.GetEncoding("shift_jis");
            byte[] bytes = value switch
            {
                string text => [.. encoding.GetBytes(text), 0],
                string[] values => [.. encoding.GetBytes(values.FirstOrDefault() ?? string.Empty), 0],
                byte[] binary => binary,
                int number => BitConverter.GetBytes(number),
                uint number => BitConverter.GetBytes(number),
                long number => BitConverter.GetBytes(number),
                ulong number => BitConverter.GetBytes(number),
                _ => throw new InvalidDataException($"Unsupported registry value type: {value.GetType().Name}.")
            };
            if (bytes.Length > 1024)
            {
                PushEmptyRegistryString();
                return;
            }

            byte[] buffer = new byte[1024];
            bytes.CopyTo(buffer, 0);
            int length = Array.IndexOf(buffer, (byte)0);
            if (length < 0)
                throw new InvalidDataException("Registry string fills its 1024-byte native buffer without a terminator.");
            dtp.PushUl(mp.AppendBytes(buffer.AsSpan(0, length + 1)));
            dtp.PushUl((uint)length);
        }

        private void PushEmptyRegistryString()
        {
            dtp.PushUl(mp.AppendBytes([0]));
            dtp.PushUl(0);
        }

        private void famari()
        {
            double divisor = PopFloat();
            double dividend = PopFloat();
            PushFloat(dividend % divisor);
        }

        private void other_dummy_02() { }
        private void other_dummy_03() { }
        private void other_dummy_04() { }
        private void other_dummy_05() { }
        private void other_dummy_06() { }
        private void other_dummy_07() { }
        private void other_dummy_08() { }

        private void CFindinfo_buffSize() => PushQuadInteger(280);

        private void CFinddir()
        {
            dtp.PopUl();
            uint stampAddress = dtp.PopUl();
            uint count = dtp.PopUl();
            uint wildcardAddress = dtp.PopUl();
            bool newSearch = count != 0;
            IEnumerator<FileSystemInfo>? enumerator = null;
            try
            {
                if (newSearch)
                {
                    if (openDirectories.Remove(stampAddress, out IEnumerator<FileSystemInfo>? previous))
                        previous.Dispose();
                    WriteMemoryWord(AddAddress(stampAddress, 16), uint.MaxValue);

                    string wildcard = Encoding.GetEncoding("shift_jis")
                        .GetString(ReadNullTerminatedBytes(wildcardAddress));
                    string directoryPath = Path.GetDirectoryName(wildcard) ?? string.Empty;
                    string searchPattern = Path.GetFileName(wildcard);
                    var directory = new DirectoryInfo(string.IsNullOrEmpty(directoryPath) ? "." : directoryPath);
                    enumerator = directory.EnumerateFileSystemInfos(searchPattern).GetEnumerator();
                }
                else if (!openDirectories.TryGetValue(stampAddress, out enumerator))
                {
                    runtimeErrno = 9;
                    PushQuadInteger((uint)runtimeErrno);
                    return;
                }

                if (enumerator is null)
                    throw new InvalidOperationException("Directory enumeration was not initialized.");
                if (!enumerator.MoveNext())
                {
                    if (newSearch)
                        DisposeNewDirectorySearch(stampAddress, enumerator);
                    runtimeErrno = 2;
                    PushQuadInteger((uint)runtimeErrno);
                    return;
                }

                if (newSearch)
                {
                    openDirectories.Add(stampAddress, enumerator);
                    WriteMemoryWord(AddAddress(stampAddress, 16), 1);
                }

                FileSystemInfo entry = enumerator.Current;
                uint findInfoAddress = ReadMemoryWord(AddAddress(stampAddress, 20));
                FileAttributes attributes = entry.Attributes;
                uint createTime = unchecked((uint)new DateTimeOffset(entry.CreationTimeUtc).ToUnixTimeSeconds());
                uint accessTime = unchecked((uint)new DateTimeOffset(entry.LastAccessTimeUtc).ToUnixTimeSeconds());
                uint modifyTime = unchecked((uint)new DateTimeOffset(entry.LastWriteTimeUtc).ToUnixTimeSeconds());
                uint size = entry is FileInfo file ? unchecked((uint)file.Length) : 0;
                byte[] name = Encoding.GetEncoding("shift_jis").GetBytes(entry.Name + '\0');
                if (name.Length > 260)
                    throw new PathTooLongException("Directory entry name exceeds the C find-data buffer.");

                WriteMemoryWord(findInfoAddress, (uint)attributes);
                WriteMemoryWord(AddAddress(findInfoAddress, 4), createTime);
                WriteMemoryWord(AddAddress(findInfoAddress, 8), accessTime);
                WriteMemoryWord(AddAddress(findInfoAddress, 12), modifyTime);
                WriteMemoryWord(AddAddress(findInfoAddress, 16), size);
                WriteMemory(AddAddress(findInfoAddress, 20), name);
                WriteMemoryWord(stampAddress, accessTime);
                WriteMemoryWord(AddAddress(stampAddress, 4), modifyTime);
                WriteMemoryWord(AddAddress(stampAddress, 8), size);
                Span<byte> mode = stackalloc byte[2];
                BinaryPrimitives.WriteUInt16LittleEndian(mode, unchecked((ushort)attributes));
                WriteMemory(AddAddress(stampAddress, 12), mode);

                dtp.PushUl(AddAddress(findInfoAddress, 20));
                dtp.PushUl(0);
                PushQuadInteger(0);
            }
            catch (IOException exception)
            {
                if (newSearch && enumerator is not null)
                    DisposeNewDirectorySearch(stampAddress, enumerator);
                runtimeErrno = GetPathErrno(exception);
                PushQuadInteger((uint)runtimeErrno);
            }
            catch (UnauthorizedAccessException)
            {
                if (newSearch && enumerator is not null)
                    DisposeNewDirectorySearch(stampAddress, enumerator);
                runtimeErrno = 13;
                PushQuadInteger((uint)runtimeErrno);
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
            {
                if (newSearch && enumerator is not null)
                    DisposeNewDirectorySearch(stampAddress, enumerator);
                runtimeErrno = 22;
                PushQuadInteger((uint)runtimeErrno);
            }
        }

        private void DisposeNewDirectorySearch(uint stampAddress, IEnumerator<FileSystemInfo> enumerator)
        {
            if (openDirectories.Remove(stampAddress, out IEnumerator<FileSystemInfo>? registered))
                registered.Dispose();
            else
                enumerator.Dispose();
            WriteMemoryWord(AddAddress(stampAddress, 16), uint.MaxValue);
        }

        private void CClosedir()
        {
            dtp.PopUl();
            uint stampAddress = dtp.PopUl();
            if (stampAddress == 0)
                return;

            if (openDirectories.Remove(stampAddress, out IEnumerator<FileSystemInfo>? enumerator))
                enumerator.Dispose();
            WriteMemoryWord(AddAddress(stampAddress, 16), uint.MaxValue);
        }

        private void CMalloc()
        {
            dtp.PopUl();
            uint size = dtp.PopUl();
            uint address;
            try
            {
                address = mp.AllocateBytes(size);
            }
            catch (OutOfMemoryException)
            {
                address = 0;
            }
            catch (OverflowException)
            {
                address = 0;
            }
            PushQuadInteger(address);
        }

        private void CFree()
        {
            dtp.PopUl();
            mp.FreeBytes(dtp.PopUl());
        }

        [DllImport("kernel32.dll", EntryPoint = "FormatMessageA", SetLastError = true)]
        private static extern uint FormatSystemMessage(uint flags, IntPtr source, uint messageId,
            uint languageId, out IntPtr buffer, uint size, IntPtr arguments);

        [DllImport("kernel32.dll", EntryPoint = "LocalFree")]
        private static extern IntPtr FreeSystemMessage(IntPtr memory);

        private void c_getErrorStringEx()
        {
            if (!OperatingSystem.IsWindows())
                throw new PlatformNotSupportedException("Windows system error messages require Windows.");

            dtp.PopUl();
            uint error = dtp.PopUl();
            uint length = FormatSystemMessage(0x00001100, IntPtr.Zero, error, 0x0400,
                out IntPtr nativeMessage, 0, IntPtr.Zero);
            uint address = 0;
            if (length != 0)
            {
                try
                {
                    byte[] message = new byte[checked((int)length + 1)];
                    Marshal.Copy(nativeMessage, message, 0, (int)length);
                    address = mp.AllocateBytes((uint)message.Length);
                    WriteMemory(address, message);
                }
                finally
                {
                    FreeSystemMessage(nativeMessage);
                }
            }

            dtp.PushUl(address);
            dtp.PushUl(0);
        }

        private void c_freeErrorStringEx()
        {
            if (!OperatingSystem.IsWindows())
                throw new PlatformNotSupportedException("Windows system error messages require Windows.");

            dtp.PopUl();
            mp.FreeBytes(dtp.PopUl());
        }

        private void CGetcwd()
        {
            dtp.PopUl();
            uint bufferLength = dtp.PopUl();
            dtp.PopUl();
            uint bufferAddress = dtp.PopUl();
            uint length = 0;
            uint error = 0;
            try
            {
                byte[] pathBytes = Encoding.GetEncoding("shift_jis")
                    .GetBytes(Directory.GetCurrentDirectory());
                if (bufferLength <= pathBytes.Length)
                {
                    runtimeErrno = 34;
                    error = (uint)runtimeErrno;
                }
                else
                {
                    WriteMemory(bufferAddress, [.. pathBytes, 0]);
                    length = (uint)pathBytes.Length;
                }
            }
            catch (IOException exception)
            {
                runtimeErrno = GetPathErrno(exception);
                error = (uint)runtimeErrno;
            }
            catch (UnauthorizedAccessException)
            {
                runtimeErrno = 13;
                error = (uint)runtimeErrno;
            }

            PushQuadInteger(length);
            PushQuadInteger(error);
        }

        private void CChdir()
        {
            dtp.PopUl();
            uint pathAddress = dtp.PopUl();
            byte[] pathBytes = ReadNullTerminatedBytes(pathAddress);
            string path = Encoding.GetEncoding("shift_jis").GetString(pathBytes);
            uint error = 0;
            try
            {
                Directory.SetCurrentDirectory(path);
            }
            catch (IOException exception)
            {
                runtimeErrno = GetPathErrno(exception);
                error = (uint)runtimeErrno;
            }
            catch (UnauthorizedAccessException)
            {
                runtimeErrno = 13;
                error = (uint)runtimeErrno;
            }
            catch (ArgumentException)
            {
                runtimeErrno = 22;
                error = (uint)runtimeErrno;
            }
            catch (NotSupportedException)
            {
                runtimeErrno = 22;
                error = (uint)runtimeErrno;
            }

            PushQuadInteger(error);
        }

        private static int GetPathErrno(IOException exception) => exception switch
        {
            DirectoryNotFoundException or FileNotFoundException => 2,
            PathTooLongException => 36,
            _ when (exception.HResult & 0xFFFF) is 17 or 80 or 183 => 17,
            _ when (exception.HResult & 0xFFFF) == 112 => 28,
            _ => 5
        };

        private void CErrno() => PushQuadInteger((uint)runtimeErrno);

        private void CENOENT() => PushQuadInteger(2);

        private void CENOSPC() => PushQuadInteger(28);

        private void CStrerror()
        {
            dtp.PopUl();
            int errorCode = unchecked((int)dtp.PopUl());
            IntPtr messageAddress = OperatingSystem.IsWindows()
                ? NativeStrerrorWindows(errorCode)
                : NativeStrerrorUnix(errorCode);
            string message = Marshal.PtrToStringAnsi(messageAddress)
                ?? throw new InvalidOperationException("The native strerror function returned a null pointer.");
            byte[] messageBytes = Encoding.GetEncoding("shift_jis").GetBytes(message + '\0');
            PushQuadInteger(mp.AppendBytes(messageBytes));
        }

        private void CENOMEM() => PushQuadInteger(12);

        private void CEINTR() => PushQuadInteger(4);

        private void CENAMETOOLONG() => PushQuadInteger(36);

        private void CCreate() => OpenFile(FileMode.Create, FileAccess.ReadWrite);

        private void CCreateNew() => OpenFile(FileMode.CreateNew, FileAccess.ReadWrite);

        private void COpen() => OpenFile(FileMode.Open, FileAccess.Read);

        private void COpenForWrite() => OpenFile(FileMode.Open, FileAccess.ReadWrite);

        private void OpenFile(FileMode mode, FileAccess access)
        {
            dtp.PopUl();
            uint pathAddress = dtp.PopUl();
            string path = Encoding.GetEncoding("shift_jis")
                .GetString(ReadNullTerminatedBytes(pathAddress));
            try
            {
                string fullPath = Path.GetFullPath(path);
                var stream = new FileStream(fullPath, mode, access, FileShare.ReadWrite | FileShare.Delete);
                int handle = AllocateFileHandle();
                AddFileDescriptor(handle, stream, fullPath);
                PushQuadInteger((uint)handle);
                PushQuadInteger(0);
            }
            catch (IOException exception)
            {
                runtimeErrno = GetPathErrno(exception);
                PushQuadInteger(uint.MaxValue);
                PushQuadInteger((uint)runtimeErrno);
            }
            catch (UnauthorizedAccessException)
            {
                runtimeErrno = 13;
                PushQuadInteger(uint.MaxValue);
                PushQuadInteger((uint)runtimeErrno);
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
            {
                runtimeErrno = 22;
                PushQuadInteger(uint.MaxValue);
                PushQuadInteger((uint)runtimeErrno);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PipeSecurityAttributes
        {
            public uint Length;
            public IntPtr SecurityDescriptor;
            [MarshalAs(UnmanagedType.Bool)]
            public bool InheritHandle;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CreatePipe(
            out SafeFileHandle readPipe,
            out SafeFileHandle writePipe,
            ref PipeSecurityAttributes securityAttributes,
            uint size);

        private static int GetPipeErrno(int win32Error) => win32Error switch
        {
            4 => 24,
            5 => 13,
            8 => 12,
            87 => 22,
            _ => 5
        };

        private void openPipes()
        {
            dtp.PopUl();
            uint noInherit = dtp.PopUl();
            dtp.PopUl();
            uint bufferSize = dtp.PopUl();
            if (!OperatingSystem.IsWindows())
                throw new PlatformNotSupportedException("openPipes requires Windows.");

            var securityAttributes = new PipeSecurityAttributes
            {
                Length = (uint)Marshal.SizeOf<PipeSecurityAttributes>(),
                InheritHandle = noInherit == 0
            };
            if (!CreatePipe(out SafeFileHandle readPipe, out SafeFileHandle writePipe,
                ref securityAttributes, bufferSize))
            {
                runtimeErrno = GetPipeErrno(Marshal.GetLastWin32Error());
                PushQuadInteger(0);
                PushQuadInteger(0);
                PushQuadInteger((uint)runtimeErrno);
                return;
            }

            SafeFileHandle? unownedReadPipe = readPipe;
            SafeFileHandle? unownedWritePipe = writePipe;
            FileStream? readStream = null;
            FileStream? writeStream = null;
            int readDescriptor = -1;
            int writeDescriptor = -1;
            try
            {
                readStream = new FileStream(readPipe, FileAccess.Read, 4096, isAsync: false);
                unownedReadPipe = null;
                writeStream = new FileStream(writePipe, FileAccess.Write, 4096, isAsync: false);
                unownedWritePipe = null;

                readDescriptor = AllocateFileHandle();
                AddFileDescriptor(readDescriptor, readStream);
                readStream = null;
                writeDescriptor = AllocateFileHandle();
                AddFileDescriptor(writeDescriptor, writeStream);
                writeStream = null;

                PushQuadInteger((uint)writeDescriptor);
                PushQuadInteger((uint)readDescriptor);
                PushQuadInteger(0);
            }
            catch (IOException exception)
            {
                if (readDescriptor >= 0)
                    CloseDescriptor((uint)readDescriptor);
                runtimeErrno = GetPathErrno(exception);
                PushQuadInteger(0);
                PushQuadInteger(0);
                PushQuadInteger((uint)runtimeErrno);
            }
            catch (UnauthorizedAccessException)
            {
                if (readDescriptor >= 0)
                    CloseDescriptor((uint)readDescriptor);
                runtimeErrno = 13;
                PushQuadInteger(0);
                PushQuadInteger(0);
                PushQuadInteger((uint)runtimeErrno);
            }
            catch (ArgumentException)
            {
                if (readDescriptor >= 0)
                    CloseDescriptor((uint)readDescriptor);
                runtimeErrno = 22;
                PushQuadInteger(0);
                PushQuadInteger(0);
                PushQuadInteger((uint)runtimeErrno);
            }
            finally
            {
                readStream?.Dispose();
                writeStream?.Dispose();
                unownedReadPipe?.Dispose();
                unownedWritePipe?.Dispose();
            }
        }

        private void dup_fd()
        {
            dtp.PopUl();
            uint oldHandle = dtp.PopUl();
            int newHandle = AllocateFileHandle();
            if (oldHandle <= int.MaxValue &&
                openFiles.TryGetValue((int)oldHandle, out Stream? stream))
            {
                string? path = openFilePaths.GetValueOrDefault((int)oldHandle);
                AddFileDescriptor(newHandle, stream, path);
                PushQuadInteger((uint)newHandle);
                PushQuadInteger(0);
                return;
            }

            if (TryResolveStandardHandle(oldHandle, out int standardHandle))
            {
                AddStandardDescriptorAlias(newHandle, standardHandle);
                PushQuadInteger((uint)newHandle);
                PushQuadInteger(0);
                return;
            }

            runtimeErrno = 9;
            PushQuadInteger(0);
            PushQuadInteger((uint)runtimeErrno);
        }

        private void dup_fd2()
        {
            dtp.PopUl();
            uint newHandle = dtp.PopUl();
            dtp.PopUl();
            uint oldHandle = dtp.PopUl();
            if (oldHandle > int.MaxValue || newHandle > int.MaxValue)
            {
                runtimeErrno = 9;
                PushQuadInteger((uint)runtimeErrno);
                return;
            }

            if (oldHandle == newHandle)
            {
                PushQuadInteger(IsDescriptorOpen(oldHandle) ? 0u : 9u);
                return;
            }

            bool sourceIsFile = openFiles.TryGetValue((int)oldHandle, out Stream? stream);
            int standardHandle = -1;
            bool sourceIsStandard = !sourceIsFile &&
                TryResolveStandardHandle(oldHandle, out standardHandle);
            if (!sourceIsFile && !sourceIsStandard)
            {
                runtimeErrno = 9;
                PushQuadInteger((uint)runtimeErrno);
                return;
            }

            try
            {
                CloseDescriptor(newHandle);
                if (sourceIsFile)
                {
                    AddFileDescriptor((int)newHandle, stream!,
                        openFilePaths.GetValueOrDefault((int)oldHandle));
                }
                else
                {
                    AddStandardDescriptorAlias((int)newHandle, standardHandle);
                }

                PushQuadInteger(0);
            }
            catch (IOException exception)
            {
                runtimeErrno = GetPathErrno(exception);
                PushQuadInteger((uint)runtimeErrno);
            }
        }

        private bool IsDescriptorOpen(uint handle) =>
            (handle <= int.MaxValue && openFiles.ContainsKey((int)handle)) ||
            TryResolveStandardHandle(handle, out _);

        private void CClose()
        {
            dtp.PopUl();
            uint handle = dtp.PopUl();
            uint error = 0;
            try
            {
                if (!CloseDescriptor(handle))
                {
                    runtimeErrno = 9;
                    error = (uint)runtimeErrno;
                }
            }
            catch (IOException exception)
            {
                runtimeErrno = GetPathErrno(exception);
                error = (uint)runtimeErrno;
            }

            PushQuadInteger(error);
        }

        private void CSeek()
        {
            dtp.PopUl();
            uint origin = dtp.PopUl();
            dtp.PopUl();
            uint handle = dtp.PopUl();
            dtp.PopUl();
            int offset = unchecked((int)dtp.PopUl());
            uint position = 0;
            uint error = 0;
            if (handle > int.MaxValue || !openFiles.TryGetValue((int)handle, out Stream? stream))
            {
                runtimeErrno = 9;
                error = (uint)runtimeErrno;
            }
            else if (origin > 2)
            {
                runtimeErrno = 22;
                error = (uint)runtimeErrno;
            }
            else
            {
                try
                {
                    long newPosition = stream.Seek(offset, (SeekOrigin)origin);
                    if (newPosition > int.MaxValue)
                    {
                        runtimeErrno = 75;
                        error = (uint)runtimeErrno;
                    }
                    else
                    {
                        position = (uint)newPosition;
                    }
                }
                catch (IOException)
                {
                    runtimeErrno = 22;
                    error = (uint)runtimeErrno;
                }
                catch (ArgumentOutOfRangeException)
                {
                    runtimeErrno = 22;
                    error = (uint)runtimeErrno;
                }
                catch (NotSupportedException)
                {
                    runtimeErrno = 29;
                    error = (uint)runtimeErrno;
                }
            }

            PushQuadInteger(position);
            PushQuadInteger(error);
        }

        private void CSeekSet() => PushQuadInteger(0);

        private void CSeekCur() => PushQuadInteger(1);

        private void CSeekEnd() => PushQuadInteger(2);

        private void CRead() => TransferFileBytes(write: false);

        private void CWrite() => TransferFileBytes(write: true);

        private void TransferFileBytes(bool write)
        {
            dtp.PopUl();
            uint handle = dtp.PopUl();
            uint length = dtp.PopUl();
            uint address = dtp.PopUl();
            if (length > int.MaxValue)
            {
                runtimeErrno = 22;
                PushQuadInteger(uint.MaxValue);
                PushQuadInteger((uint)runtimeErrno);
                return;
            }

            Stream? stream = GetTransferStream(handle);
            if (stream is null || (write ? !stream.CanWrite : !stream.CanRead))
            {
                runtimeErrno = 9;
                PushQuadInteger(uint.MaxValue);
                PushQuadInteger((uint)runtimeErrno);
                return;
            }

            byte[] buffer = new byte[(int)length];
            try
            {
                if (write)
                {
                    buffer = ReadStringBytes(address, length);
                    stream.Write(buffer);
                    stream.Flush();
                    PushQuadInteger(length);
                }
                else
                {
                    int bytesRead = stream.Read(buffer, 0, buffer.Length);
                    WriteMemory(address, buffer.AsSpan(0, bytesRead));
                    PushQuadInteger((uint)bytesRead);
                }

                PushQuadInteger(0);
            }
            catch (IOException exception)
            {
                runtimeErrno = GetPathErrno(exception);
                PushQuadInteger(uint.MaxValue);
                PushQuadInteger((uint)runtimeErrno);
            }
        }

        private static Stream? GetStandardStream(uint handle) => handle switch
        {
            0 => Console.OpenStandardInput(),
            1 => Console.OpenStandardOutput(),
            2 => Console.OpenStandardError(),
            _ => null
        };

        private Stream? GetTransferStream(uint handle)
        {
            if (handle <= int.MaxValue && openFiles.TryGetValue((int)handle, out Stream? stream))
                return stream;
            return TryResolveStandardHandle(handle, out int standardHandle)
                ? GetStandardStream((uint)standardHandle)
                : null;
        }

        private int AllocateFileHandle()
        {
            for (int handle = 3; ; handle = checked(handle + 1))
            {
                if (!openFiles.ContainsKey(handle) && !standardHandleAliases.ContainsKey(handle))
                    return handle;
            }
        }

        private void AddFileDescriptor(int handle, Stream stream, string? path = null)
        {
            if (openFiles.ContainsKey(handle) || standardHandleAliases.ContainsKey(handle) ||
                (handle <= 2 && !standardHandleClosed[handle]))
            {
                throw new InvalidOperationException($"File descriptor {handle} is already open.");
            }

            openFiles.Add(handle, stream);
            openFileReferenceCounts[stream] = openFileReferenceCounts.GetValueOrDefault(stream) + 1;
            if (path is not null)
                openFilePaths.Add(handle, path);
        }

        private bool CloseDescriptor(uint handle)
        {
            if (handle > int.MaxValue)
                return false;

            int descriptor = (int)handle;
            if (openFiles.Remove(descriptor, out Stream? stream))
            {
                openFilePaths.Remove(descriptor);
                int referenceCount = openFileReferenceCounts[stream] - 1;
                if (referenceCount == 0)
                {
                    openFileReferenceCounts.Remove(stream);
                    stream.Dispose();
                }
                else
                {
                    openFileReferenceCounts[stream] = referenceCount;
                }
                return true;
            }

            if (standardHandleAliases.Remove(descriptor, out int aliasedHandle))
            {
                standardHandleReferenceCounts[aliasedHandle]--;
                return true;
            }

            if (descriptor <= 2 && !standardHandleClosed[descriptor])
            {
                standardHandleClosed[descriptor] = true;
                standardHandleReferenceCounts[descriptor]--;
                return true;
            }

            return false;
        }

        private bool TryResolveStandardHandle(uint handle, out int standardHandle)
        {
            if (handle <= int.MaxValue &&
                standardHandleAliases.TryGetValue((int)handle, out standardHandle))
            {
                return standardHandleReferenceCounts[standardHandle] > 0;
            }

            if (handle <= 2 && !standardHandleClosed[(int)handle])
            {
                standardHandle = (int)handle;
                return standardHandleReferenceCounts[standardHandle] > 0;
            }

            standardHandle = -1;
            return false;
        }

        private void AddStandardDescriptorAlias(int descriptor, int standardHandle)
        {
            standardHandleAliases.Add(descriptor, standardHandle);
            standardHandleReferenceCounts[standardHandle]++;
        }

        private void DisposeOpenFiles()
        {
            foreach (Stream stream in openFiles.Values.Distinct())
                stream.Dispose();
            openFiles.Clear();
            openFilePaths.Clear();
            openFileReferenceCounts.Clear();
            standardHandleAliases.Clear();
            foreach (Socket socket in sockets.Values)
                socket.Dispose();
            sockets.Clear();
            foreach (uint address in mp.MappedViewAddresses)
            {
                if (!mp.TryGetMappedView(address, out IntPtr pointer) || !UnmapNativeView(pointer))
                    throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
                mp.RemoveMappedView(address);
            }
            foreach (IntPtr handle in nativeHandles.Values)
                CloseNativeHandle(handle);
            nativeHandles.Clear();
            DisposeNativeModules();
            foreach (IEnumerator<FileSystemInfo> enumerator in openDirectories.Values)
                enumerator.Dispose();
            openDirectories.Clear();
        }

        private void CIFMT() => PushQuadInteger(0xF000);

        private void CIFREG() => PushQuadInteger(0x8000);

        private void CIFDIR() => PushQuadInteger(0x4000);

        private void CFstat()
        {
            dtp.PopUl();
            uint handle = dtp.PopUl();
            uint error;
            if (handle <= int.MaxValue && openFilePaths.TryGetValue((int)handle, out string? path))
                error = PushFileStat(path);
            else
            {
                runtimeErrno = 9;
                error = (uint)runtimeErrno;
            }
            PushQuadInteger(error);
        }

        private void CStat()
        {
            dtp.PopUl();
            uint pathAddress = dtp.PopUl();
            string path = Encoding.GetEncoding("shift_jis")
                .GetString(ReadNullTerminatedBytes(pathAddress));
            PushQuadInteger(PushFileStat(path));
        }

        private uint PushFileStat(string path)
        {
            try
            {
                FileAttributes attributes = File.GetAttributes(path);
                bool isDirectory = (attributes & FileAttributes.Directory) != 0;
                DateTime accessTime;
                DateTime modifyTime;
                uint size;
                if (isDirectory)
                {
                    var info = new DirectoryInfo(path);
                    accessTime = info.LastAccessTimeUtc;
                    modifyTime = info.LastWriteTimeUtc;
                    size = 0;
                }
                else
                {
                    var info = new FileInfo(path);
                    accessTime = info.LastAccessTimeUtc;
                    modifyTime = info.LastWriteTimeUtc;
                    size = unchecked((uint)info.Length);
                }

                uint mode = isDirectory ? 0x41EDu : 0x81A4u;
                PushQuadInteger(unchecked((uint)new DateTimeOffset(accessTime).ToUnixTimeSeconds()));
                PushQuadInteger(unchecked((uint)new DateTimeOffset(modifyTime).ToUnixTimeSeconds()));
                PushQuadInteger(size);
                PushQuadInteger(mode);
                return 0;
            }
            catch (IOException exception)
            {
                runtimeErrno = GetPathErrno(exception);
                return (uint)runtimeErrno;
            }
            catch (UnauthorizedAccessException)
            {
                runtimeErrno = 13;
                return (uint)runtimeErrno;
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
            {
                runtimeErrno = 22;
                return (uint)runtimeErrno;
            }
        }

        private void CUtime()
        {
            dtp.PopUl();
            uint pathAddress = dtp.PopUl();
            dtp.PopUl();
            uint modifyTime = dtp.PopUl();
            dtp.PopUl();
            uint accessTime = dtp.PopUl();
            string path = Encoding.GetEncoding("shift_jis")
                .GetString(ReadNullTerminatedBytes(pathAddress));
            uint error = 0;
            try
            {
                File.SetLastAccessTimeUtc(path, DateTimeOffset.FromUnixTimeSeconds(unchecked((int)accessTime)).UtcDateTime);
                File.SetLastWriteTimeUtc(path, DateTimeOffset.FromUnixTimeSeconds(unchecked((int)modifyTime)).UtcDateTime);
            }
            catch (IOException exception)
            {
                runtimeErrno = GetPathErrno(exception);
                error = (uint)runtimeErrno;
            }
            catch (UnauthorizedAccessException)
            {
                runtimeErrno = 13;
                error = (uint)runtimeErrno;
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
            {
                runtimeErrno = 22;
                error = (uint)runtimeErrno;
            }

            PushQuadInteger(error);
        }

        private void CUnlink()
        {
            dtp.PopUl();
            uint pathAddress = dtp.PopUl();
            string path = Encoding.GetEncoding("shift_jis")
                .GetString(ReadNullTerminatedBytes(pathAddress));
            uint error = 0;
            try
            {
                if (Directory.Exists(path))
                {
                    runtimeErrno = 21;
                    error = (uint)runtimeErrno;
                }
                else if (!File.Exists(path))
                {
                    runtimeErrno = 2;
                    error = (uint)runtimeErrno;
                }
                else
                {
                    File.Delete(path);
                }
            }
            catch (IOException exception)
            {
                runtimeErrno = GetPathErrno(exception);
                error = (uint)runtimeErrno;
            }
            catch (UnauthorizedAccessException)
            {
                runtimeErrno = 13;
                error = (uint)runtimeErrno;
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
            {
                runtimeErrno = 22;
                error = (uint)runtimeErrno;
            }

            PushQuadInteger(error);
        }

        private void CRename()
        {
            dtp.PopUl();
            uint newPathAddress = dtp.PopUl();
            dtp.PopUl();
            uint oldPathAddress = dtp.PopUl();
            string oldPath = Encoding.GetEncoding("shift_jis")
                .GetString(ReadNullTerminatedBytes(oldPathAddress));
            string newPath = Encoding.GetEncoding("shift_jis")
                .GetString(ReadNullTerminatedBytes(newPathAddress));
            uint error = 0;
            try
            {
                if (Directory.Exists(oldPath))
                    Directory.Move(oldPath, newPath);
                else
                    File.Move(oldPath, newPath);
            }
            catch (IOException exception)
            {
                runtimeErrno = GetPathErrno(exception);
                error = (uint)runtimeErrno;
            }
            catch (UnauthorizedAccessException)
            {
                runtimeErrno = 13;
                error = (uint)runtimeErrno;
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
            {
                runtimeErrno = 22;
                error = (uint)runtimeErrno;
            }

            PushQuadInteger(error);
        }

        private void CMkdir()
        {
            dtp.PopUl();
            uint pathAddress = dtp.PopUl();
            string path = Encoding.GetEncoding("shift_jis")
                .GetString(ReadNullTerminatedBytes(pathAddress));
            uint error = 0;
            try
            {
                if (Directory.Exists(path) || File.Exists(path))
                {
                    runtimeErrno = 17;
                    error = (uint)runtimeErrno;
                }
                else
                {
                    Directory.CreateDirectory(path);
                }
            }
            catch (IOException exception)
            {
                runtimeErrno = GetPathErrno(exception);
                error = (uint)runtimeErrno;
            }
            catch (UnauthorizedAccessException)
            {
                runtimeErrno = 13;
                error = (uint)runtimeErrno;
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
            {
                runtimeErrno = 22;
                error = (uint)runtimeErrno;
            }

            PushQuadInteger(error);
        }

        private void CRmdir()
        {
            dtp.PopUl();
            uint pathAddress = dtp.PopUl();
            string path = Encoding.GetEncoding("shift_jis")
                .GetString(ReadNullTerminatedBytes(pathAddress));
            uint error = 0;
            try
            {
                if (File.Exists(path))
                {
                    runtimeErrno = 20;
                    error = (uint)runtimeErrno;
                }
                else if (!Directory.Exists(path))
                {
                    runtimeErrno = 2;
                    error = (uint)runtimeErrno;
                }
                else if (Directory.EnumerateFileSystemEntries(path).Any())
                {
                    runtimeErrno = 39;
                    error = (uint)runtimeErrno;
                }
                else
                {
                    Directory.Delete(path);
                }
            }
            catch (IOException exception)
            {
                runtimeErrno = GetPathErrno(exception);
                error = (uint)runtimeErrno;
            }
            catch (UnauthorizedAccessException)
            {
                runtimeErrno = 13;
                error = (uint)runtimeErrno;
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
            {
                runtimeErrno = 22;
                error = (uint)runtimeErrno;
            }

            PushQuadInteger(error);
        }

        [DllImport("ucrtbase.dll", EntryPoint = "_wspawnv", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr NativeSpawnV(int mode, IntPtr path, IntPtr arguments);

        [DllImport("ucrtbase.dll", EntryPoint = "_wspawnvp", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr NativeSpawnVp(int mode, IntPtr path, IntPtr arguments);

        [DllImport("ucrtbase.dll", EntryPoint = "_errno", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr NativeErrnoAddress();

        [DllImport("ucrtbase.dll", EntryPoint = "_cwait", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr NativeCWait(out int status, IntPtr processId, int action);

        private void CSpawn()
        {
            dtp.PopUl();
            uint overlay = dtp.PopUl();
            dtp.PopUl();
            uint usePath = dtp.PopUl();
            dtp.PopUl();
            uint wait = dtp.PopUl();
            dtp.PopUl();
            uint argumentArrayAddress = dtp.PopUl();
            dtp.PopUl();
            uint programAddress = dtp.PopUl();
            if (!OperatingSystem.IsWindows())
                throw new PlatformNotSupportedException("c_spawn requires the Windows C runtime.");

            Encoding shiftJis = Encoding.GetEncoding("shift_jis");
            string program = shiftJis.GetString(ReadNullTerminatedBytes(programAddress));
            List<string> arguments = [];
            for (uint offset = 0; ; offset = checked(offset + 4))
            {
                uint argumentAddress = ReadMemoryWord(AddAddress(argumentArrayAddress, offset));
                if (argumentAddress == 0)
                    break;
                arguments.Add(shiftJis.GetString(ReadNullTerminatedBytes(argumentAddress)));
            }

            IntPtr nativeProgram = Marshal.StringToHGlobalUni(program);
            IntPtr nativeArguments = Marshal.AllocHGlobal(checked((arguments.Count + 1) * IntPtr.Size));
            List<IntPtr> nativeArgumentStrings = [];
            try
            {
                for (int index = 0; index < arguments.Count; index++)
                {
                    IntPtr argument = Marshal.StringToHGlobalUni(arguments[index]);
                    nativeArgumentStrings.Add(argument);
                    Marshal.WriteIntPtr(nativeArguments, index * IntPtr.Size, argument);
                }
                Marshal.WriteIntPtr(nativeArguments, arguments.Count * IntPtr.Size, IntPtr.Zero);

                int mode = overlay != 0 ? 2 : wait != 0 ? 0 : 1;
                IntPtr result = usePath != 0
                    ? NativeSpawnVp(mode, nativeProgram, nativeArguments)
                    : NativeSpawnV(mode, nativeProgram, nativeArguments);
                if (result.ToInt64() == -1)
                {
                    runtimeErrno = Marshal.ReadInt32(NativeErrnoAddress());
                    PushQuadInteger(0);
                    PushQuadInteger((uint)runtimeErrno);
                }
                else
                {
                    PushQuadInteger(unchecked((uint)result.ToInt64()));
                    PushQuadInteger(0);
                }
            }
            finally
            {
                foreach (IntPtr argument in nativeArgumentStrings)
                    Marshal.FreeHGlobal(argument);
                Marshal.FreeHGlobal(nativeArguments);
                Marshal.FreeHGlobal(nativeProgram);
            }
        }

        [DllImport("ucrtbase.dll", EntryPoint = "strerror", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr NativeStrerrorWindows(int errorCode);

        [DllImport("libc", EntryPoint = "strerror", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr NativeStrerrorUnix(int errorCode);

        private void ItigyoNyuryoku0() => ItigyoNyuryoku0(Console.OpenStandardInput());

        private void ItigyoNyuryoku0(Stream input)
        {
            dtp.PopUl();
            uint length = dtp.PopUl();
            dtp.PopUl();
            uint address = dtp.PopUl();
            if (length > int.MaxValue)
            {
                runtimeErrno = 22;
                PushQuadInteger(uint.MaxValue);
                return;
            }

            byte[] buffer = new byte[length];
            int bytesRead;
            try
            {
                bytesRead = input.Read(buffer, 0, buffer.Length);
            }
            catch (IOException)
            {
                runtimeErrno = 5;
                PushQuadInteger(uint.MaxValue);
                return;
            }
            WriteMemory(address, buffer.AsSpan(0, bytesRead));
            PushQuadInteger((uint)bytesRead);
        }

        private void BinaryMode(){
            dtp.PushUl(0x8000);
            dtp.PushUl(0);
        }
        private void TextMode(){
            dtp.PushUl(0x4000);
            dtp.PushUl(0);
        }
        [DllImport("ucrtbase.dll", EntryPoint = "_setmode", CallingConvention = CallingConvention.Cdecl)]
        private static extern int SetNativeFileMode(int handle, int mode);

        private void SetFileMode(){
            dtp.PopUl();
            int mode = (int)dtp.PopUl();
            dtp.PopUl();
            int handle = (int)dtp.PopUl();
            if(!OperatingSystem.IsWindows()){
                throw new PlatformNotSupportedException("CRT file modes require Windows.");
            }
            if(SetNativeFileMode(handle, mode) == -1){
                throw new IOException($"Cannot set file mode 0x{mode:X} for handle {handle}.");
            }
        }
        /*--------------------- ���̃v���O������  -----------------------*/
        private void CmcodeFullFilename(){		/* ;WORD c_mcodeFullFilename */
                /* M�R�[�h=0x0261 */
            //PUSH_S( FullFilename, 0 );
            //#define  PUSH_S(addr,count)   PUSH_A(addr),PUSH_C(count)
            // #define  PUSH_L(value)        *(--DstackPointer)=(LONG)(value)
            // #define  PUSH_U(value)        PUSH_L(value)
            // #define  PUSH_A(addr)         PUSH_U(addr)
            // #define  PUSH_C(count)        PUSH_U(count)
            byte[] filenameBytes = Encoding.GetEncoding("shift_jis").GetBytes(mcodefilename + '\0');
            dtp.PushUl(mp.AppendBytes(filenameBytes));
            dtp.PushUl(0);
        }
        private void GetArgC()		/* ;WORD �������� */
        {
            /* M�R�[�h=0x0264 */
            /* (. ���@argc) */
            //PUSH_Q( Argc, 0 );
            dtp.PushUl((uint)argumentAddresses.Length);
            dtp.PushUl(0);
        }
        private void SetupArguments(string[] arguments)
        {
            string[] argv = [Environment.GetCommandLineArgs()[0],
                Path.GetFullPath(ResolveMcodeFilename(mcodefilename)), ..arguments];
            argumentAddresses = new uint[argv.Length];
            for (int i = 0; i < argv.Length; i++)
                argumentAddresses[i] = mp.AppendBytes(Encoding.GetEncoding("shift_jis").GetBytes(argv[i] + '\0'));
        }

        private void GetArgN()
        {
            dtp.PopUl();
            uint index = dtp.PopUl();
            if (index >= argumentAddresses.Length)
                throw new ArgumentOutOfRangeException(nameof(index), "Argument index is outside argc.");
            dtp.PushUl(argumentAddresses[index]);
            dtp.PushUl(0);
        }

        private void KankyoHensuNoKensaku_C()
        {
            dtp.PopUl();
            uint keyAddress = dtp.PopUl();
            string key = Encoding.GetEncoding("shift_jis")
                .GetString(ReadNullTerminatedBytes(keyAddress));
            string? value = Environment.GetEnvironmentVariable(key);
            if (value is null)
            {
                dtp.PushUl(0);
                dtp.PushUl(0);
                dtp.PushUl(0);
                dtp.PushUl(0);
                return;
            }

            byte[] valueBytes = Encoding.GetEncoding("shift_jis").GetBytes(value + '\0');
            dtp.PushUl(mp.AppendBytes(valueBytes));
            dtp.PushUl(0);
            dtp.PushUl(1);
            dtp.PushUl(0);
        }

        /*--------------------- �W�����o��  -----------------------------*/
        private void OutputDevice()	/* ;WORD �t�@�C���n���h���w��ŏo�� */
        {
                /* M�R�[�h=0x026D */
            /* (strinfo, filehandle �� .) */
            //     int		 filehandle;
            //     size_t		 length;
            //     UCHAR		*string;
            //#define  POP_U                ((ULONG)(*DstackPointer++))
            //#define  POP_U_OF_Q           (DROP_F,POP_U)
            // filehandle = POP_U_OF_Q;
            // length = POP_C;
            // string = POP_A;
            // write( filehandle, string, length );	/* �G���[�͌��Ȃ� */
            dtp.PopUl();
            uint filehandle=dtp.PopUl();
            uint length=dtp.PopUl();
            uint index=dtp.PopUl();              
            byte[] chars=ReadStringBytes(index,length);
            string text = Encoding.GetEncoding("shift_jis").GetString(chars);
            TextWriter writer = filehandle switch
            {
                1 => Console.Out,
                2 => Console.Error,
                _ => throw new NotSupportedException($"Output handle {filehandle} is not supported.")
            };
            writer.Write(text);
        }

    }
}