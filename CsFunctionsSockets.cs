using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace Mind8Kernel
{
    public partial class Dispatcher
    {
        private const uint FirstSocketHandle = 0xE0000000;
        private const int FdSetCapacity = 64;
        private const int FdSetSize = 4 + FdSetCapacity * 4;
        private readonly Dictionary<uint, Socket> sockets = [];
        private uint nextSocketHandle = FirstSocketHandle;

        [DllImport("ws2_32.dll", EntryPoint = "WSAStartup")]
        private static extern int NativeWsaStartup(ushort version, IntPtr data);

        [DllImport("ws2_32.dll", EntryPoint = "WSACleanup")]
        private static extern int NativeWsaCleanup();

        private static void EnsureWindowsSockets()
        {
            if (!OperatingSystem.IsWindows())
                throw new PlatformNotSupportedException("The console socket opcodes require Windows Winsock.");
        }

        private uint PopSocketQuad()
        {
            dtp.PopUl();
            return dtp.PopUl();
        }

        private uint PopSocketStringAddress()
        {
            dtp.PopUl();
            return dtp.PopUl();
        }

        private uint RegisterSocket(Socket socket)
        {
            uint start = nextSocketHandle;
            do
            {
                uint handle = nextSocketHandle;
                nextSocketHandle = nextSocketHandle == uint.MaxValue
                    ? FirstSocketHandle
                    : nextSocketHandle + 1;
                if (sockets.TryAdd(handle, socket))
                    return handle;
            }
            while (nextSocketHandle != start);

            throw new InvalidOperationException("No virtual socket handles are available.");
        }

        private bool TryGetSocket(uint handle, out Socket socket) =>
            sockets.TryGetValue(handle, out socket!);

        private static IPAddress GetSocketAddress(uint hostOrderAddress) =>
            new([
                (byte)(hostOrderAddress >> 24),
                (byte)(hostOrderAddress >> 16),
                (byte)(hostOrderAddress >> 8),
                (byte)hostOrderAddress
            ]);

        private static uint GetHostOrderAddress(IPAddress address)
        {
            byte[] bytes = address.GetAddressBytes();
            if (bytes.Length != 4)
                throw new ArgumentException("An IPv4 address is required.", nameof(address));
            return BinaryPrimitives.ReadUInt32BigEndian(bytes);
        }

        private void C_WSAStartup()
        {
            EnsureWindowsSockets();
            IntPtr data = Marshal.AllocHGlobal(512);
            try
            {
                int result = NativeWsaStartup(0x0101, data);
                if (result != 0)
                {
                    PushQuadInteger(uint.MaxValue);
                    return;
                }

                ushort version = unchecked((ushort)Marshal.ReadInt16(data));
                if ((version > 8) != true || (version & 0xFF) != 1)
                {
                    PushQuadInteger(uint.MaxValue - 1);
                    return;
                }

                PushQuadInteger(1);
            }
            finally
            {
                Marshal.FreeHGlobal(data);
            }
        }

        private void C_WSACleanup()
        {
            EnsureWindowsSockets();
            _ = NativeWsaCleanup();
        }

        private void C_gethostbyname()
        {
            EnsureWindowsSockets();
            uint hostnameAddress = PopSocketStringAddress();
            string hostname = System.Text.Encoding.GetEncoding("shift_jis")
                .GetString(ReadNullTerminatedBytes(hostnameAddress));
            IPAddress[] addresses;
            try
            {
                addresses = Dns.GetHostAddresses(hostname);
            }
            catch (SocketException)
            {
                PushQuadInteger(0);
                PushQuadInteger(1);
                return;
            }
            catch (ArgumentException)
            {
                PushQuadInteger(0);
                PushQuadInteger(1);
                return;
            }

            IPAddress? address = addresses.FirstOrDefault(candidate =>
                candidate.AddressFamily == AddressFamily.InterNetwork);
            if (address is null)
            {
                PushQuadInteger(0);
                PushQuadInteger(2);
                return;
            }

            PushQuadInteger(GetHostOrderAddress(address));
            PushQuadInteger(0);
        }

        private void listen_or_connect_plus()
        {
            EnsureWindowsSockets();
            uint asyncMode = PopSocketQuad();
            int listenQueueSize = unchecked((int)PopSocketQuad());
            ushort port = unchecked((ushort)PopSocketQuad());
            uint hostOrderAddress = PopSocketQuad();
            Socket? socket = null;
            try
            {
                socket = listenQueueSize < 0
                    ? new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp)
                    : new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            }
            catch (SocketException)
            {
                PushQuadInteger(0);
                PushQuadInteger(2);
                return;
            }

            IPEndPoint endpoint = new(GetSocketAddress(hostOrderAddress), port);
            if (listenQueueSize != 0)
            {
                try
                {
                    socket.Bind(endpoint);
                }
                catch (SocketException)
                {
                    socket.Dispose();
                    PushQuadInteger(0);
                    PushQuadInteger(3);
                    return;
                }

                if (listenQueueSize < 0)
                {
                    PushQuadInteger(RegisterSocket(socket));
                    PushQuadInteger(0);
                    return;
                }

                try
                {
                    socket.Listen(listenQueueSize);
                }
                catch (SocketException)
                {
                    socket.Dispose();
                    PushQuadInteger(0);
                    PushQuadInteger(4);
                    return;
                }

                PushQuadInteger(RegisterSocket(socket));
                PushQuadInteger(0);
                return;
            }

            if (asyncMode != 0)
                socket.Blocking = false;
            try
            {
                socket.Connect(endpoint);
                PushQuadInteger(RegisterSocket(socket));
                PushQuadInteger(0);
            }
            catch (SocketException exception) when (asyncMode != 0 &&
                exception.SocketErrorCode is SocketError.WouldBlock or
                    SocketError.InProgress or SocketError.AlreadyInProgress)
            {
                PushQuadInteger(RegisterSocket(socket));
                PushQuadInteger(10);
            }
            catch (SocketException)
            {
                socket.Dispose();
                PushQuadInteger(0);
                PushQuadInteger(5);
            }
        }

        private void c_accept()
        {
            EnsureWindowsSockets();
            uint waitingHandle = PopSocketQuad();
            if (!TryGetSocket(waitingHandle, out Socket waitingSocket))
            {
                PushQuadInteger(0);
                PushQuadInteger(8);
                return;
            }

            try
            {
                PushQuadInteger(RegisterSocket(waitingSocket.Accept()));
                PushQuadInteger(0);
            }
            catch (SocketException)
            {
                PushQuadInteger(0);
                PushQuadInteger(8);
            }
        }

        private void c_accept_ex()
        {
            EnsureWindowsSockets();
            uint waitingHandle = PopSocketQuad();
            if (!TryGetSocket(waitingHandle, out Socket waitingSocket))
            {
                PushQuadInteger(8);
                return;
            }

            try
            {
                Socket accepted = waitingSocket.Accept();
                if (accepted.RemoteEndPoint is not IPEndPoint remote)
                {
                    accepted.Dispose();
                    PushQuadInteger(8);
                    return;
                }

                PushQuadInteger(GetHostOrderAddress(remote.Address));
                PushQuadInteger((uint)remote.Port);
                PushQuadInteger(RegisterSocket(accepted));
                PushQuadInteger(0);
            }
            catch (SocketException)
            {
                PushQuadInteger(8);
            }
        }

        private void c_closesocket()
        {
            EnsureWindowsSockets();
            uint handle = PopSocketQuad();
            if (!sockets.Remove(handle, out Socket? socket))
            {
                PushQuadInteger(uint.MaxValue);
                return;
            }

            try
            {
                socket.Dispose();
                PushQuadInteger(0);
            }
            catch (SocketException)
            {
                PushQuadInteger(uint.MaxValue);
            }
        }

        private void c_shutdown()
        {
            EnsureWindowsSockets();
            int how = unchecked((int)PopSocketQuad());
            uint handle = PopSocketQuad();
            if (!TryGetSocket(handle, out Socket socket) || how is < 0 or > 2)
            {
                PushQuadInteger(uint.MaxValue);
                return;
            }

            try
            {
                socket.Shutdown((SocketShutdown)how);
                PushQuadInteger(0);
            }
            catch (SocketException)
            {
                PushQuadInteger(uint.MaxValue);
            }
        }

        private void c_fd_set_size() => PushQuadInteger(FdSetSize);

        private void c_FD_ZERO()
        {
            uint address = PopSocketStringAddress();
            WriteMemoryWord(address, 0);
        }

        private void c_FD_SET()
        {
            uint address = PopSocketStringAddress();
            uint handle = PopSocketQuad();
            uint count = ReadMemoryWord(address);
            if (count > FdSetCapacity)
                throw new InvalidDataException($"fd_set count {count} exceeds {FdSetCapacity}.");

            for (uint index = 0; index < count; index++)
            {
                if (ReadMemoryWord(AddAddress(address, 4 + index * 4)) == handle)
                    return;
            }

            if (count < FdSetCapacity)
            {
                WriteMemoryWord(AddAddress(address, 4 + count * 4), handle);
                WriteMemoryWord(address, count + 1);
            }
        }

        private void c_FD_ISSET()
        {
            uint address = PopSocketStringAddress();
            uint handle = PopSocketQuad();
            uint count = ReadMemoryWord(address);
            if (count > FdSetCapacity)
                throw new InvalidDataException($"fd_set count {count} exceeds {FdSetCapacity}.");

            bool found = false;
            for (uint index = 0; index < count; index++)
                found |= ReadMemoryWord(AddAddress(address, 4 + index * 4)) == handle;
            PushQuadInteger(found ? 1u : 0u);
        }

        private List<(uint Handle, Socket Socket)> ReadSocketSet(uint address)
        {
            uint count = ReadMemoryWord(address);
            if (count > FdSetCapacity)
                throw new InvalidDataException($"fd_set count {count} exceeds {FdSetCapacity}.");

            List<(uint Handle, Socket Socket)> result = new(checked((int)count));
            for (uint index = 0; index < count; index++)
            {
                uint handle = ReadMemoryWord(AddAddress(address, 4 + index * 4));
                if (!TryGetSocket(handle, out Socket socket))
                    throw new SocketException(10038);
                result.Add((handle, socket));
            }

            return result;
        }

        private void WriteSocketSet(uint address, IEnumerable<uint> handles)
        {
            uint count = 0;
            foreach (uint handle in handles)
            {
                WriteMemoryWord(AddAddress(address, 4 + count * 4), handle);
                count++;
            }
            WriteMemoryWord(address, count);
        }

        private void c_select()
        {
            EnsureWindowsSockets();
            int milliseconds = unchecked((int)dtp.PopUl());
            int seconds = unchecked((int)dtp.PopUl());
            uint exceptionAddress = PopSocketStringAddress();
            uint writeAddress = PopSocketStringAddress();
            uint readAddress = PopSocketStringAddress();
            _ = PopSocketQuad();

            List<(uint Handle, Socket Socket)>? readEntries = null;
            List<(uint Handle, Socket Socket)>? writeEntries = null;
            List<(uint Handle, Socket Socket)>? exceptionEntries = null;
            try
            {
                if (readAddress != 0)
                    readEntries = ReadSocketSet(readAddress);
                if (writeAddress != 0)
                    writeEntries = ReadSocketSet(writeAddress);
                if (exceptionAddress != 0)
                    exceptionEntries = ReadSocketSet(exceptionAddress);

                long timeout = seconds < 0
                    ? -1
                    : (long)seconds * 1_000_000 + (long)milliseconds * 1_000;
                if (timeout < -1 || timeout > int.MaxValue)
                {
                    PushQuadInteger(10022);
                    PushQuadInteger(0);
                    return;
                }

                List<Socket>? readSockets = readEntries?.Select(entry => entry.Socket).ToList();
                List<Socket>? writeSockets = writeEntries?.Select(entry => entry.Socket).ToList();
                List<Socket>? exceptionSockets = exceptionEntries?.Select(entry => entry.Socket).ToList();
                Socket.Select(readSockets, writeSockets, exceptionSockets, (int)timeout);
                int readyCount = (readSockets?.Count ?? 0) + (writeSockets?.Count ?? 0) +
                    (exceptionSockets?.Count ?? 0);

                if (readEntries is not null)
                {
                    HashSet<Socket> ready = readSockets!.ToHashSet();
                    WriteSocketSet(readAddress, readEntries.Where(entry => ready.Contains(entry.Socket))
                        .Select(entry => entry.Handle));
                }
                if (writeEntries is not null)
                {
                    HashSet<Socket> ready = writeSockets!.ToHashSet();
                    WriteSocketSet(writeAddress, writeEntries.Where(entry => ready.Contains(entry.Socket))
                        .Select(entry => entry.Handle));
                }
                if (exceptionEntries is not null)
                {
                    HashSet<Socket> ready = exceptionSockets!.ToHashSet();
                    WriteSocketSet(exceptionAddress, exceptionEntries
                        .Where(entry => ready.Contains(entry.Socket)).Select(entry => entry.Handle));
                }

                PushQuadInteger((uint)readyCount);
                PushQuadInteger(1);
            }
            catch (SocketException exception)
            {
                PushQuadInteger(unchecked((uint)exception.ErrorCode));
                PushQuadInteger(0);
            }
            catch (ArgumentException)
            {
                PushQuadInteger(10022);
                PushQuadInteger(0);
            }
        }

        private void c_getsockerror()
        {
            EnsureWindowsSockets();
            uint handle = PopSocketQuad();
            int status = 0;
            int retcode = -1;
            if (TryGetSocket(handle, out Socket socket))
            {
                try
                {
                    status = Convert.ToInt32(
                        socket.GetSocketOption(SocketOptionLevel.Socket, SocketOptionName.Error),
                        System.Globalization.CultureInfo.InvariantCulture);
                    retcode = 0;
                }
                catch (SocketException)
                {
                    retcode = -1;
                }
            }

            PushQuadInteger(unchecked((uint)status));
            PushQuadInteger(unchecked((uint)retcode));
        }

        private void TransferSocketBytes(bool write)
        {
            EnsureWindowsSockets();
            uint handle = PopSocketQuad();
            uint length = dtp.PopUl();
            uint address = dtp.PopUl();
            if (length > int.MaxValue)
            {
                PushQuadInteger(uint.MaxValue);
                PushQuadInteger(10022);
                return;
            }
            if (!TryGetSocket(handle, out Socket socket))
            {
                PushQuadInteger(uint.MaxValue);
                PushQuadInteger(10038);
                return;
            }

            try
            {
                if (write)
                {
                    byte[] bytes = ReadStringBytes(address, length);
                    int sent = socket.Send(bytes, SocketFlags.None);
                    PushQuadInteger((uint)sent);
                    PushQuadInteger((uint)(sent == bytes.Length ? 0 : 28));
                }
                else
                {
                    byte[] bytes = new byte[(int)length];
                    int received = socket.Receive(bytes, SocketFlags.None);
                    WriteMemory(address, bytes.AsSpan(0, received));
                    PushQuadInteger((uint)received);
                    PushQuadInteger(0);
                }
            }
            catch (SocketException exception)
            {
                PushQuadInteger(uint.MaxValue);
                PushQuadInteger(unchecked((uint)exception.ErrorCode));
            }
        }

        private void c_read_socket() => TransferSocketBytes(write: false);

        private void c_write_socket() => TransferSocketBytes(write: true);

        private void c_recvfrom()
        {
            EnsureWindowsSockets();
            uint handle = PopSocketQuad();
            uint length = dtp.PopUl();
            uint address = dtp.PopUl();
            if (length > int.MaxValue || !TryGetSocket(handle, out Socket socket))
            {
                PushQuadInteger(0);
                PushQuadInteger(0);
                PushQuadInteger(uint.MaxValue);
                return;
            }

            byte[] bytes = new byte[(int)length];
            EndPoint remote = new IPEndPoint(IPAddress.Any, 0);
            try
            {
                int received = socket.ReceiveFrom(bytes, SocketFlags.None, ref remote);
                WriteMemory(address, bytes.AsSpan(0, received));
                IPEndPoint endpoint = (IPEndPoint)remote;
                PushQuadInteger(GetHostOrderAddress(endpoint.Address));
                PushQuadInteger((uint)endpoint.Port);
                PushQuadInteger((uint)received);
            }
            catch (SocketException)
            {
                PushQuadInteger(0);
                PushQuadInteger(0);
                PushQuadInteger(uint.MaxValue);
            }
        }

        private void c_sendto()
        {
            EnsureWindowsSockets();
            ushort port = unchecked((ushort)PopSocketQuad());
            uint hostOrderAddress = PopSocketQuad();
            uint handle = PopSocketQuad();
            uint length = dtp.PopUl();
            uint address = dtp.PopUl();
            if (length > int.MaxValue || !TryGetSocket(handle, out Socket socket))
            {
                PushQuadInteger(uint.MaxValue);
                return;
            }

            byte[] bytes = ReadStringBytes(address, length);
            try
            {
                int sent = socket.SendTo(bytes, SocketFlags.None,
                    new IPEndPoint(GetSocketAddress(hostOrderAddress), port));
                PushQuadInteger((uint)sent);
            }
            catch (SocketException)
            {
                PushQuadInteger(uint.MaxValue);
            }
        }
    }
}
