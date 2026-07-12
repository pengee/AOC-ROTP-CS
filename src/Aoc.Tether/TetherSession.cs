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
    
    // next outgoing sequence number (server -> client)
    public long SendSequence;
    
    // last sequence number received from the client
    public long ReceiveSequence;
    
    public uint WindowSize = 64;
    
    // echoed from Connect
    public byte Version = 2;
    
    public bool Connected;
    
    // true after a proactive connection_info push
    public bool ConnectionInfoPushed;

    public IPEndPoint? Peer;
    
    // Ring buffer of sent data payloads indexed by seq % SENT_WINDOW (retransmit on AskWindow).
    private const int SentWindow = 16;
    
    private readonly byte[]?[] _sent = new byte[SentWindow][];

    public void StoreSent(long seq, byte[] payload) => _sent[seq & (SentWindow - 1)] = payload;

    public byte[]? GetSent(long seq) => _sent[seq & (SentWindow - 1)];
}
