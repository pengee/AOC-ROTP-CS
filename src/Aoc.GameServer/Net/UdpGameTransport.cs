using System.Net.Sockets;
using System.Net;

namespace Aoc.GameServer.Net
{
    /// <summary>
    /// UDP transport for the game server. Binds a socket, runs a blocking receive loop on a
    /// background thread, and feeds datagrams to a GameServer. Implements IDisposable for
    /// clean shutdown. Port of the UDP transport layer.
    /// </summary>
    public sealed class UdpGameTransport : IDisposable, IGameTransport
    {
        // The UDP socket for sending/receiving datagrams.
        private readonly Socket _sock;
    
        // The GameServer instance that processes received datagrams.
        private readonly GameServer _server;
    
        // The background thread running the receive-loop.
        private Thread? _thread;
    
        // Whether the transport is currently running.
        private volatile bool _running;

        // TickCount64 of the last rate-limited receive-error log line.
        private long _lastRecvErrMs;

        // The actual port the socket is bound to (may differ from Config.Port if 0 was specified).
        public int Port { get; private set; }

        /// <summary>
        /// Create a new UdpGameTransport bound to the given GameServer. Does not start listening.
        /// </summary>
        /// <param name="server">The GameServer instance that processes received datagrams.</param>
        public UdpGameTransport(GameServer server)
        {
            _server = server;
            _sock = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        }

        /// <summary>
        /// Bind the socket to the configured port and start the background receive loop.
        /// Sets ReuseAddress for quick restarts.
        /// </summary>
        public void Start()
        {
            _sock.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            if (OperatingSystem.IsWindows())
            {
                // SIO_UDP_CONNRESET=false: without this, Windows surfaces ICMP port-unreachable
                // (client gone) as WSAECONNRESET on the next ReceiveFrom — one spam line per
                // packet we try to send to the dead endpoint.
                try
                {
                    const int sioUdpConnReset = unchecked((int)0x9800000C); // IOC_IN|IOC_VENDOR|12
                    _sock.IOControl(sioUdpConnReset, new byte[] { 0 }, null);
                }
                catch { /* best-effort; rate-limited logging below still covers it */ }
            }
            IPEndPoint endPoint = new IPEndPoint(IPAddress.Any, _server.Config.Port);
            _sock.Bind(endPoint);
            Port = ((IPEndPoint) _sock.LocalEndPoint!).Port;

            _running = true;
            _thread = new Thread(ReceiveLoop) { IsBackground = true, Name = "game-recv" };
            _thread.Start();
        }

        // Send a datagram to the specified destination endpoint.
        public void Send(IPEndPoint dest, ReadOnlyMemory<byte> bytes) => _sock.SendTo(bytes.Span.ToArray(), dest);

        /// <summary>
        /// Background receive loop: blocks on ReceiveFrom, feeds datagrams to GameServer,
        /// and sends response packets back. Self-poke (zero-length send) is used as a
        /// shutdown sentinel.
        /// </summary>
        private void ReceiveLoop()
        {
            byte[] buffer = new byte[65536];
            EndPoint remoteEp = new IPEndPoint(IPAddress.Any, 0);

            while (_running)
            {
                try
                {
                    int length = _sock.ReceiveFrom(buffer, ref remoteEp);
                
                    // self-poke -> shutdown sentinel
                    if (length == 0) { continue; }
                
                    IPEndPoint remoteIp = (IPEndPoint) remoteEp;
                    byte[]? response = _server.ProcessDatagram(new ReadOnlyMemory<byte>(buffer, 0, length), remoteIp);
                    if (response != null)
                    {
                        _sock.SendTo(response, remoteIp);
                    }
                }
                catch (SocketException) when (!_running)
                {
                    break;
                }
                catch (Exception ex)
                {
                    if (_running)
                    {
                        // rate-limit: transport-level errors (e.g. resets not covered by the
                        // ioctl above) repeat per packet to a dead endpoint.
                        long now = Environment.TickCount64;
                        if (now - _lastRecvErrMs > 10_000)
                        {
                            _lastRecvErrMs = now;
                            Console.Error.WriteLine(
                                $"[GameServer] receive error: {ex.Message} (suppressing repeats for 10s)");
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Stop the transport. Sends a self-poke to unblock the receive-loop, closes the socket,
        /// and joins the background thread with a 500ms timeout.
        /// </summary>
        public void Stop()
        {
            if (!_running) { return; }
            _running = false;

            try
            {
                _sock.SendTo(Array.Empty<byte>(), new IPEndPoint(IPAddress.Loopback, Port));
            }
            catch
            {
                /* socket may already be closing */
            }

            try
            {
                _sock.Close();
            }
            catch
            {
                //
            }
        
            _thread?.Join(TimeSpan.FromMilliseconds(500));
        }

        // Stop the transport and release the socket. Calls Stop() then disposes the socket.
        public void Dispose()
        {
            Stop();
            _sock.Dispose();
        }
    }
}
