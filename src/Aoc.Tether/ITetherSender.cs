using System.Net;

namespace Aoc.Tether
{
    /// <summary>
    /// Abstraction over the outbound datagram sink
    /// so the protocol logic is testable without a socket.
    /// </summary>
    public interface ITetherSender
    {
        void Send(IPEndPoint peer, ReadOnlyMemory<byte> datagram);
    }
}
