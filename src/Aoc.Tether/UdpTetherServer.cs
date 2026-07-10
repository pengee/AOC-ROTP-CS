using System.Net.Sockets;
using Aoc.Services.Tether;
using System.Net;

namespace Aoc.Tether;

/// <summary>
/// UDP socket host for the tether ARQ protocol. Binds a datagram socket, runs a
/// blocking receive loop on a background thread, and feeds datagrams to
/// <see cref="TetherProtocol"/>. Implements <see cref="ITetherSender"/> so the
/// protocol can push replies back out over the same socket. Mirrors
/// <c>TetherServiceImpl::start/recv_loop/send_raw</c> (<c>services/tether/tether_service.h:381</c>).
/// </summary>
public sealed class UdpTetherServer : ITetherSender, IDisposable
{
    private const int BufferSize = 65535;
    
    private readonly Socket _socket;
    private readonly TetherProtocol _protocol;
    private readonly int _configuredPort;
    private Thread? _thread;
    private volatile bool _running;

    public UdpTetherServer(TetherAuthTags authTags, int port = 19021, string icsHost = "127.0.0.1", int icsPort = 443)
    {
        _configuredPort = port;
        _protocol = new TetherProtocol(authTags, this, icsHost, icsPort);
        _socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
    }

    /// <summary>The actually-bound UDP port (may differ from the configured port when 0 was passed).</summary>
    public int Port { get; private set; }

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
    /// ITetherSender
    /// </summary>
    /// <param name="peer"></param>
    /// <param name="datagram"></param>
    public void Send(IPEndPoint peer, ReadOnlyMemory<byte> datagram)
    {
        try
        {
            _socket.SendTo(datagram.Span.ToArray(), peer);
        }
        catch (SocketException) { }
    }

    public void Dispose()
    {
        Stop();
        _socket.Dispose();
    }
}
