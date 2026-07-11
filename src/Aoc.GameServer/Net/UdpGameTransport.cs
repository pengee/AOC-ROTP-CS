// Phase A — UDP transport for the game server. Binds 0.0.0.0:Port, runs a
// blocking recv loop on a thread, and feeds datagrams to a GameServer.
// Self-poke (zero-length send to loopback) unblocks Stop(). Mirrors the
// tether transport's shutdown trick.

using System.Net;
using System.Net.Sockets;

namespace Aoc.GameServer.Net;

public sealed class UdpGameTransport : IDisposable
{
    private readonly Socket _sock;
    private readonly GameServer _server;
    private Thread? _thread;
    private volatile bool _running;

    public int Port { get; private set; }

    public UdpGameTransport(GameServer server)
    {
        _server = server;
        _sock = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
    }

    public void Start()
    {
        _sock.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        var ep = new IPEndPoint(IPAddress.Any, _server.Config.Port);
        _sock.Bind(ep);
        Port = ((IPEndPoint)_sock.LocalEndPoint!).Port;

        _running = true;
        _thread = new Thread(RecvLoop) { IsBackground = true, Name = "game-recv" };
        _thread.Start();
    }

    public void Send(IPEndPoint dest, ReadOnlyMemory<byte> bytes)
        => _sock.SendTo(bytes.Span.ToArray(), dest);

    private void RecvLoop()
    {
        var buffer = new byte[65536];
        var remote = new IPEndPoint(IPAddress.Any, 0);
        var remoteEp = (EndPoint)remote;

        while (_running)
        {
            try
            {
                int n = _sock.ReceiveFrom(buffer, ref remoteEp);
                if (n == 0) continue; // self-poke -> shutdown sentinel
                var remoteIp = (IPEndPoint)remoteEp;
                byte[]? response = _server.ProcessDatagram(new ReadOnlyMemory<byte>(buffer, 0, n), remoteIp);
                if (response != null)
                    _sock.SendTo(response, remoteIp);
            }
            catch (SocketException) when (!_running)
            {
                break;
            }
            catch (Exception ex)
            {
                if (_running) Console.Error.WriteLine($"[GameServer] recv error: {ex.Message}");
            }
        }
    }

    public void Stop()
    {
        if (!_running) return;
        _running = false;
        try { _sock.SendTo(Array.Empty<byte>(), new IPEndPoint(IPAddress.Loopback, Port)); }
        catch { /* socket may already be closing */ }
        try { _sock.Close(); } catch { }
        _thread?.Join(TimeSpan.FromMilliseconds(500));
    }

    public void Dispose()
    {
        Stop();
        _sock.Dispose();
    }
}
