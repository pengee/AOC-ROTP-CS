using System.Net;

namespace Aoc.GameServer.Net
{
    /// <summary>
    /// Abstraction over the UDP game-world transport so the emitter can be unit-tested with a
    /// capturing fake. <see cref="UdpGameTransport"/> implements this.
    /// </summary>
    public interface IGameTransport
    {
        void Send(IPEndPoint dest, ReadOnlyMemory<byte> bytes);
    }
}
