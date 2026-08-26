using Aoc.Protocol.Handshake;
using Aoc.GameServer.Wire;
using System.Net;

namespace Aoc.GameServer.Net
{
    /// <summary>
    /// Connection phase for a client session, progressing from initial contact through to fully connected.
    /// </summary>
    public enum ClientPhase
    {
        // Waiting for the client's Initial packet
        AwaitingInitial,
        // Challenge has been sent; awaiting the client's Response
        ChallengeSent,
        // Handshake HMAC verification succeeded
        HandshakeComplete,
        // Client is fully connected and receiving game-data packets
        Connected,
    }

    /// <summary>
    /// Per-client connection state. Tracks handshake identity, sequence numbers, NMT control-channel state,
    /// and pending spawn bunches for Session-G bootstrap. Port of game_server.h ClientState.
    /// </summary>
    public sealed class ClientSession
    {
        // MachineUniqueId start marker
        private static readonly byte[] NameMarker = "Name="u8.ToArray();
    
        /// <summary>
        /// Size of the AoC custom field in bytes (6 bytes / 48 bits).
        /// </summary>
        public const int CustomFieldBytes = 6;
    
        // Current connection phase.
        public ClientPhase Phase = ClientPhase.AwaitingInitial;
    
        // Unique key for this client session.
        public string ClientKey = string.Empty;

        public string ClientMachineUniqueId = string.Empty;
    
        // Parsed handshake identity.
        public uint MagicHeader;
        public uint NetworkVersion;
        public ushort NetworkFeatures;
        public byte MinVersion;
        public byte CurVersion;
        public byte SessionId;
        public byte ClientId;

        // Handshake auth - Real AoC server uses 1
        public byte SecretId = 1;
        public byte ServerSentCount;
        public double ChallengeTimestamp;
        public readonly byte[] ChallengeCookie = new byte[HandshakePacket.CookieSize];

        // Intrepid custom extension (echoed from Initial).
        public bool HasCustomExt;
        public string CharId = string.Empty;
        public string Token = string.Empty;
        public readonly byte[] CharIdRaw = new byte[16];
        public readonly byte[] TokenRaw = new byte[16];
        public readonly IntrepidHandshakeData HandshakeData = new();

        // Sequence tracking (14-bit seq/ack, 12-bit reliable chSeq).
        public ushort OutSeq;
        // Highest C>S sequence the client has sent (used to populate our outgoing AckedSeq field).
        public ushort InAckSeq;
    
        // Highest S>C sequence the CLIENT has acked (read from the client's C>S AckedSeq field).
        // This is the real signal of whether the client received our S>C packets (e.g. the spawn).
        public ushort ClientAckOfServerSeq;
        public ushort OutAckSeq;
        public ushort ReliableSeq;
        public ushort InReliableBase;
    
        public uint PacketReceiveCount;

        // AoC custom field (captured from first game-data packet).
        public bool CustomFieldCaptured;
        public byte[] CustomField = new byte[CustomFieldBytes];

        // Per-channel outgoing reliable chSeq (Phase B needs this).
        public readonly Dictionary<uint, ushort> LastOutgoingReliableChSeq = new();

        // Remote endpoint + Session-G spawn bunches produced by NativeConnectSequencer.
        public IPEndPoint? RemoteEndpoint;
        public readonly List<byte[]> PendingSpawnBunches = [];

        // Set once the client sends its first non-control (replication)
        // game-data bunch after the handshake — the "LoadMap complete" signal. The NativeConnectSequencer
        // waits for this before emitting the player spawn
        public bool MapLoaded;

        // One-shot guard for the AOC_CIC_HANDLE possession-response experiment
        // (PcRpcProbe): send at most one parameterless ClientInitializeCharacter bunch.
        public bool CicResponseSent;

        // Next candidate index for the AOC_CIC_SWEEP mode (PcRpcProbe).
        public uint CicSweepNext;

        // TickCount64 of the last sweep probe send (PcRpcProbe pacing).
        public long LastProbeMs;

        // Honest FNetPacketNotify history word: bit pattern of which of OUR recent OutSeq
        // packets the client has acknowledged (fed from parsed.AckedSeq advances in
        // HandleGameData). The genuine server starts at 0x0 and grows bit-by-bit
        // (capture_ack_scan.txt); the old constant 0xFFFFFFFF claimed impossible acks.
        public uint OutNotifyHistory;

        // Last client-packet sequence we observed as acking OUR stream (for delta computation).
        public bool NotifyBaselineSet;
        public ushort LastClientAckOfUs;

        /// <summary>
        /// True when the account behind this session has been flagged as a GM. The account/auth
        /// layer sets this (e.g. from a GM allow-list keyed by the handshake Token/CharId). When
        /// true, the PC spawn export section includes the GlobalGMCommands export; otherwise it is
        /// omitted. NativeConnectSequencer copies this onto the per-player SpawnProfile.IsGm.
        /// </summary>
        public bool IsGm { get; set; }

        // NMT control-channel handshake state 
        // 0=AwaitingHello
        // 1=Challenged
        // 2=Welcomed
        // 3=NetSpeed
        // 4=Joined.
        // The spawn sequencer only starts once this reaches 4
        public int NmtState;

        // M5 ACK tracking — ServerMove timestamps collected from BunchScanner.
        public readonly List<ulong> CollectedServerMoveTimestamps = [];

        // M5 ACK tracking — SULV ACKs deferred until world bootstrap completes.
        public readonly List<PendingSulvAck> PendingSulvAcks = [];
        public readonly List<(string PackageName, uint ChIndex)> SulvAcksAfterBootstrap = [];
        public bool WorldBootstrapComplete { get; set; }

        // M5 / Task 5 gates — pkt78 (Pawn ActorOpen) emitted, reactive ClientRestart sent.
        public bool Pkt78Emitted { get; set; }
        public bool ReactiveClientRestartSent { get; set; }

        /// <summary>
        /// Initialize this session from a parsed HandshakePacket. Copies identity fields and
        /// extracts Intrepid custom extension data (CharId, Token, raw bytes) if present.
        /// </summary>
        /// <param name="packet">The parsed HandshakePacket from the client.</param>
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

        /// <summary>
        /// Build a HandshakePacket template from this session's identity fields. Used as the
        /// server's challenge/response handshake packet structure.
        /// </summary>
        /// <returns>A new HandshakePacket populated with this session's identity.</returns>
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

        /// <summary>
        /// Initialize sequence tracking for this session. Sets outgoing sequence, inbound ACK,
        /// outbound ACK, and reliable channel base from the handshake values.
        /// </summary>
        /// <param name="serverSeq">The server's initial sequence number (14-bit).</param>
        /// <param name="clientSeq">The client's initial sequence number (14-bit).</param>
        public void InitSequences(ushort serverSeq, ushort clientSeq)
        {
            OutSeq = (ushort) (serverSeq & GamePacketConstants.SeqMask);
            InAckSeq = (ushort) ((clientSeq - 1) & GamePacketConstants.SeqMask);
            OutAckSeq = (ushort) ((OutSeq - 1) & GamePacketConstants.SeqMask);
        
            // AoC initializes InReliable[ch] = ServerSeq & 0xFFF for all channels.
            InReliableBase = (ushort) (OutSeq & 0xFFF);
            ReliableSeq = (ushort) (InReliableBase + 1);
        }
    
        /// <summary>
        /// Parse the unique computer name sent by the client
        /// after GameServer welcome message
        /// TODO: this should get logged w/ the player's account
        /// </summary>
        /// <param name="data"></param>
        /// <returns></returns>
        public bool CaptureMachineUniqueId(ReadOnlySpan<byte> data)
        {
            if (!string.IsNullOrEmpty(ClientMachineUniqueId)) { return false; }
        
            int i = data.IndexOf(NameMarker.AsSpan());
        
            if (i < 0) { return false; }
        
            int start = i + NameMarker.Length;
        
            // NULL terminator
            int z = data[start..].IndexOf((byte) 0);
            int end = z < 0 ? data.Length : start + z;
        
            ClientMachineUniqueId = System.Text.Encoding.ASCII.GetString(data.ToArray(), start, end - start);
        
            return true;
        }
    }
}
