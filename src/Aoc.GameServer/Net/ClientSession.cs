// Phase A — per-client connection state. Port of game_server.h ClientState
// (the subset needed for the handshake + game-packet framing in Phase A).

using Aoc.Protocol.Handshake;
using Aoc.GameServer.Wire;
using System.Net;

namespace Aoc.GameServer.Net;

public enum ClientPhase
{
    AwaitingInitial,
    ChallengeSent,
    HandshakeComplete,
    Connected,
}

public sealed class ClientSession
{
    public ClientPhase Phase = ClientPhase.AwaitingInitial;
    public string ClientKey = string.Empty;

    // Parsed handshake identity
    public uint MagicHeader;
    public uint NetworkVersion;
    public ushort NetworkFeatures;
    public byte MinVersion;
    public byte CurVersion;
    public byte SessionId;
    public byte ClientId;

    // Handshake auth
    public byte SecretId = 1; // Real AoC server uses 1
    public byte ServerSentCount;
    public double ChallengeTimestamp;
    public readonly byte[] ChallengeCookie = new byte[HandshakePacket.CookieSize];

    // Intrepid custom extension (echoed from Initial)
    public bool HasCustomExt;
    public string CharId = string.Empty;
    public string Token = string.Empty;
    public readonly byte[] CharIdRaw = new byte[16];
    public readonly byte[] TokenRaw = new byte[16];
    public readonly IntrepidHandshakeData HandshakeData = new();

    // Sequence tracking (14-bit seq/ack, 12-bit reliable chSeq)
    public ushort OutSeq;
    public ushort InAckSeq;
    public ushort OutAckSeq;
    public ushort ReliableSeq;
    public ushort InReliableBase;
    public uint PacketReceiveCount;

    // AoC custom field (captured from first game-data packet)
    public bool CustomFieldCaptured;
    public byte[] CustomField = new byte[CustomFieldBytes];

    // Per-channel outgoing reliable chSeq (Phase B needs this)
    public readonly Dictionary<uint, ushort> LastOutgoingReliableChSeq = new();

    // Phase E — remote endpoint + Session-G spawn bunches produced by NativeConnectSequencer.
    public IPEndPoint? RemoteEndpoint;
    public readonly List<byte[]> PendingSpawnBunches = [];

    // Fix #36 / M1.4.d equivalent: set once the client sends its first
    // non-control (replication) game-data bunch after the handshake — the
    // "LoadMap complete" signal. The NativeConnectSequencer waits for this
    // before emitting the player spawn (mirrors C++ native_map_loaded_).
    public bool MapLoaded;

    // NMT control-channel handshake state (mirrors C++ ClientState.nmt_state).
    // 0=AwaitingHello 1=Challenged 2=Welcomed 3=NetSpeed 4=Joined. The spawn
    // sequencer only starts once this reaches 4 (game_server.h:3620).
    public int NmtState;

    public const int CustomFieldBytes = 6;

    public void Init(HandshakePacket packet)
    {
        MagicHeader = packet.MagicHeader;
        NetworkVersion = packet.NetworkVersion;
        NetworkFeatures = packet.NetworkFeatures;
        MinVersion = packet.MinVersion;
        CurVersion = packet.CurVersion;
        SessionId = packet.SessionId;
        ClientId = packet.ClientId;
        
        if (!packet.HasCustomExt) { return; }
        
        CharId = packet.CharId;
        Token = packet.Token;
        packet.CharIdRaw.CopyTo(CharIdRaw, 0);
        packet.TokenRaw.CopyTo(TokenRaw, 0);
        HasCustomExt = true;
    }

    public HandshakePacket AsTemplate() => new()
    {
        MagicHeader = MagicHeader,
        SessionId = SessionId,
        ClientId = ClientId,
        MinVersion = MinVersion,
        CurVersion = CurVersion,
        NetworkVersion = NetworkVersion,
        NetworkFeatures = NetworkFeatures,
    };

    public void InitSequences(ushort serverSeq, ushort clientSeq)
    {
        OutSeq = (ushort) (serverSeq & GamePacketConstants.SeqMask);
        InAckSeq = (ushort) ((clientSeq - 1) & GamePacketConstants.SeqMask);
        OutAckSeq = (ushort) ((OutSeq - 1) & GamePacketConstants.SeqMask);
        // AoC initializes InReliable[ch] = ServerSeq & 0xFFF for all channels.
        InReliableBase = (ushort) (OutSeq & 0xFFF);
        ReliableSeq = (ushort) (InReliableBase + 1);
    }
}
