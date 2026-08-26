using Aoc.Services.Tether;
using System.Net.Sockets;
using System.Net;

namespace Aoc.Tether
{
    /// <summary>
    /// UDP socket host for the tether ARQ protocol. Binds a datagram socket, runs a
    /// blocking receive loop on a background thread, and feeds datagrams to
    /// <see cref="TetherProtocol"/>. Implements <see cref="ITetherSender"/> so the
    /// protocol can push replies back out over the same socket. Mirrors
    /// <c>UdpTetherServer</c> (<c>services/tether/tether_service.h</c>).
    /// </summary>
    public sealed class UdpTetherServer : ITetherSender, IDisposable
    {
        // Maximum UDP datagram size (65535 bytes).
        private const int BufferSize = 65535;
    
        /// <summary>
        /// The actually-bound UDP port (may differ from the configured port when 0 was passed).
        /// </summary>
        public int Port { get; private set; }

        // Raw UDP socket for sending and receiving datagrams.
        private readonly Socket _socket;

        // ARQ protocol handler that processes received datagrams and generates replies.
        private readonly TetherProtocol _protocol;

        // The port requested during construction (actual bound port may differ when 0 is passed).
        private readonly int _configuredPort;

        // Background thread running receive loop.
        private Thread? _thread;

        // Volatile flag indicating whether the server is actively running.
        private volatile bool _running;

        /// <summary>
        /// Creates a UdpTetherServer that binds to the specified port and forwards datagrams
        /// to a new TetherProtocol instance with the given auth tags and ICS endpoint.
        /// Default port is 19021.
        /// </summary>
        /// <param name="authTags">Auth tags injected into reply messages</param>
        /// <param name="port">UDP port to bind to (0 = OS assigns any available port)</param>
        /// <param name="icsHost">ICS gRPC endpoint host advertised in connection_info replies</param>
        /// <param name="icsPort">ICS gRPC endpoint port advertised in connection_info replies</param>
        public UdpTetherServer(TetherAuthTags authTags, int port = 19021, string icsHost = "127.0.0.1", int icsPort = 443)
        {
            _configuredPort = port;
            _protocol = new TetherProtocol(authTags, this, icsHost, icsPort);
            _socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        }

        /// <summary>
        /// Binds the UDP socket to the configured port with SO_REUSEADDR, starts a background
        /// thread running receive loop, and returns true on success.
        /// </summary>
        /// <returns>True if the server started successfully</returns>
        public bool Start()
        {
            _socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            _socket.Bind(new IPEndPoint(IPAddress.Any, _configuredPort));
            Port = ((IPEndPoint)_socket.LocalEndPoint!).Port;

            _running = true;
            _thread = new Thread(ReceiveLoop) { IsBackground = true, Name = "TetherUdp" };
            _thread.Start();
            return true;
        }

        /// <summary>
        /// Stops the server: sets _running to false, sends a loopback self-poke to unblock
        /// the ReceiveFrom call, then closes the socket.
        /// </summary>
        public void Stop()
        {
            if (!_running) return;
            _running = false;

            // Wake the blocking receive from with a loopback self-poke.
            try
            {
                _socket.SendTo(Array.Empty<byte>(), new IPEndPoint(IPAddress.Loopback, Port));
            }
            catch (SocketException) { }

            try { _socket.Close(); } catch (SocketException) { }
        }

        /// <summary>
        /// Background receive loop: blocks on ReceiveFrom, skips zero-length self-pokes
        /// used to unblock the socket, and feeds each datagram to TetherProtocol.HandlePacket.
        /// Exits cleanly on SocketException/ObjectDisposedException/Exception when _running is false.
        /// </summary>
        private void ReceiveLoop()
        {
            byte[] buffer = new byte[BufferSize];
            EndPoint remote = new IPEndPoint(IPAddress.Any, 0);
            while (_running)
            {
                try
                {
                    int nextMessage = _socket.ReceiveFrom(buffer, ref remote);
                    if (!_running) break;
                    if (nextMessage == 0) continue; // self-poke used to unblock
                    _protocol.HandlePacket(new ReadOnlySpan<byte>(buffer, 0, nextMessage), (IPEndPoint)remote);
                }
                catch (SocketException) when (!_running) { break; }
                catch (ObjectDisposedException) when (!_running) { break; }
                catch (Exception) when (!_running) { break; }
                catch (Exception) { /* tolerate transient receive errors */ }
            }
        }

        /// <summary>
        /// ITetherSender implementation: sends a datagram to the specified peer over the UDP socket.
        /// Silently drops on SocketException.
        /// </summary>
        /// <param name="peer">The destination IPEndPoint</param>
        /// <param name="datagram">The datagram bytes to send</param>
        public void Send(IPEndPoint peer, ReadOnlyMemory<byte> datagram)
        {
            try
            {
                _socket.SendTo(datagram.Span.ToArray(), peer);
            }
            catch (SocketException) { }
        }

        /// <summary>
        /// Disposes the server: stops receive loop and disposes the socket.
        /// </summary>
        public void Dispose()
        {
            Stop();
            _socket.Dispose();
        }
    }
}
