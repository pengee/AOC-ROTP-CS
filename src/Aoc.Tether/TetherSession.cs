using System.Net;

namespace Aoc.Tether;

/// <summary>
/// Single-client ARQ session state. Mirrors <c>tether::wire::TetherSession</c>
/// (<c>services/tether/tether_service.h:333</c>). The real tether is single-session:
/// a new Connect replaces any previous session.
/// </summary>
public sealed class TetherSession
{
    public uint SessionId;
    public long SendSeq;            // next outgoing sequence number (server -> client)
    public long RecvSeq;            // last sequence number received from the client
    public uint WindowSize = 64;
    public byte Version = 2;        // echoed from Connect
    public IPEndPoint? Peer;
    public bool Connected;
    public bool ConnectionInfoPushed; // true after a proactive connection_info push

    // Ring buffer of sent data payloads indexed by seq % SENT_WINDOW (retransmit on AskWindow).
    private const int SentWindow = 16;
    private readonly byte[]?[] _sent = new byte[SentWindow][];

    public void StoreSent(long seq, byte[] payload) => _sent[seq & (SentWindow - 1)] = payload;

    public byte[]? GetSent(long seq) => _sent[seq & (SentWindow - 1)];
}
