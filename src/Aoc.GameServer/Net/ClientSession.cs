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

        // G2-3 r111f (docs/archive/PLAN - Gameplay Reply ch77.md): the session's StatsComponent mint triple,
        // set by the sequencer WHEN the ch77 design-actor window was sent (gate AOC_CH77_GENERATIVE).
        // The ServerTriggerAbility detector fires the per-cast stat-effect pulse only when this is
        // non-null = the ch77 channel is OPEN and the component client-registered (never touch a
        // closed channel: r50 bunch-content + window-form laws).
        public (ulong ObjectId, uint ServerId, uint Randomizer)? Ch77StatsComponent;

        // G2-3 r111g (docs/archive/PLAN - Gameplay Reply ch77.md Q3): the per-cast COOLDOWN REPLY state. The
        // detector adds an element per cast (fresh id, CANONICAL design guid law r111j:
        // Abilities.TryGetCooldownDesignGuid - predicted first-press AND confirmed triggers both
        // map to the design guid) and queues the expiry REMOVE; the post-spawn keepalive loop
        // drains due removals. TIME BASIS r111j: CooldownSynchronized* ride the client's
        // FPlatformTime::Seconds domain (seconds since boot - on Windows QPC starts at boot, the
        // same origin as GetTickCount64; client and emulator share the machine), i.e.
        // Environment.TickCount64/1000 absolute. The r111i session-epoch basis (near-zero values)
        // read as ancient past -> instant-expiry; no session epoch is needed or kept.
        public (ulong ObjectId, uint ServerId, uint Randomizer)? Ch77AbilityComponent;

        // G2-3 r111h (PLAN Q3 / §2.11 carrier law): the CH19 PAWN's AbilityComponent triple
        // (block+6, RandomHash randomizer - the component the client SENDS ServerTriggerAbility
        // from, per the r111g client log). r111g proved the ch77 ghost component receives the
        // Cooldowns window but the bar froze anyway -> the action bar binds the casting pawn's
        // component. Detector + expiry drain fire BOTH carriers; same element ids (independent
        // per-array id spaces), same handle (3), same class.
        public (ulong ObjectId, uint ServerId, uint Randomizer)? Ch19PawnAbilityComponent;
        private uint _ch77CooldownElementId;
        public uint NextCh77CooldownElementId() => Interlocked.Increment(ref _ch77CooldownElementId);

        /// <summary>Queued expiry removals: (due ms, element id). Touched by the receive thread
        /// (add) and the keepalive task (drain) under Ch77CooldownLock.</summary>
        public readonly object Ch77CooldownLock = new();
        public readonly List<(long DueMs, uint ElementId)> Ch77PendingCooldownRemovals = [];

        // ── S1 reliable-delivery bookkeeping (2026-09-30 spawn ledger) ──
        // The live client discards any packet whose notify seq repeats and parks every reliable
        // bunch behind the first missing per-channel chSeq forever (PersistentFault) — so every
        // reliable bunch MUST be (a) sent with a fresh OutSeq, (b) sequenced from ONE per-channel
        // tracker, and (c) retransmitted until the client's cumulative ack covers it.

        /// <summary>One reliable S&gt;C bunch awaiting the client's cumulative packet ack.</summary>
        public sealed class UnackedReliableBunch
        {
            public uint Channel;
            public ushort ChSeq;
            public byte[] Bunch = [];
            public ushort CarrierOutSeq;
            public long FirstSentMs;
            public long LastSentMs;
            public int SendCount;
        }

        public readonly List<UnackedReliableBunch> UnackedReliableBunches = [];
        private readonly object _reliableLock = new();

        /// <summary>
        /// Allocate the next S&gt;C reliable chSeq for <paramref name="channel"/> from the single
        /// per-channel tracker. First use on a channel seeds from InReliableBase+1 — AoC
        /// initializes the client's InReliable[ch] from our server seq for ALL channels
        /// (<see cref="InitSequences"/>), so that is the value the client expects first
        /// (live-proven 2026-09-30: PC/Pawn/PS opens all carried InReliableBase+1 and were accepted).
        /// </summary>
        public ushort NextReliableChSeq(uint channel)
        {
            lock (_reliableLock)
            {
                if (LastOutgoingReliableChSeq.TryGetValue(channel, out ushort last))
                {
                    ushort next = (ushort)((last + 1) & 0x3FF);
                    if (next == 0) { next = 1; }
                    LastOutgoingReliableChSeq[channel] = next;
                    return next;
                }

                ushort seed = (ushort)((InReliableBase + 1) & 0x3FF);
                if (seed == 0) { seed = 1; }
                LastOutgoingReliableChSeq[channel] = seed;
                return seed;
            }
        }

        /// <summary>Record the highest chSeq a bulk emitter consumed on a channel (spawn burst), so
        /// post-spawn senders continue without a gap. <paramref name="lastUsedChSeq"/> is stored verbatim.</summary>
        public void SeedReliableChSeq(uint channel, ushort lastUsedChSeq)
        {
            lock (_reliableLock)
            {
                LastOutgoingReliableChSeq[channel] = lastUsedChSeq;
            }
        }

        /// <summary>Track a sent reliable bunch for resend-until-acked.</summary>
        public void RegisterReliableBunch(uint channel, ushort chSeq, byte[] bunch, ushort carrierOutSeq, long nowMs)
        {
            lock (_reliableLock)
            {
                UnackedReliableBunches.Add(new UnackedReliableBunch
                {
                    Channel = channel,
                    ChSeq = chSeq,
                    Bunch = bunch,
                    CarrierOutSeq = carrierOutSeq,
                    FirstSentMs = nowMs,
                    LastSentMs = nowMs,
                    SendCount = 1,
                });
            }
        }

        /// <summary>
        /// Retire every tracked bunch whose carrier packet seq is covered by the client's
        /// cumulative ack (14-bit wrap-aware). Returns the number retired.
        /// </summary>
        public int RetireAckedReliable(ushort ackedSeq)
        {
            lock (_reliableLock)
            {
                int before = UnackedReliableBunches.Count;
                UnackedReliableBunches.RemoveAll(b => IsSeqAcked(ackedSeq, b.CarrierOutSeq));
                return before - UnackedReliableBunches.Count;
            }
        }

        /// <summary>Snapshot of the unacked reliable bunches (oldest first).</summary>
        public List<UnackedReliableBunch> SnapshotUnackedReliable()
        {
            lock (_reliableLock)
            {
                return [.. UnackedReliableBunches];
            }
        }

        /// <summary>Remove a tracked bunch (resend budget exhausted or explicit retire).</summary>
        public void RemoveUnackedReliable(UnackedReliableBunch bunch)
        {
            lock (_reliableLock)
            {
                UnackedReliableBunches.Remove(bunch);
            }
        }

        /// <summary>14-bit wrap-aware "acked has reached target" (UE5 sequence semantics).</summary>
        public static bool IsSeqAcked(ushort ackedSeq, ushort targetSeq)
        {
            const int mask = GamePacketConstants.SeqMask;
            int delta = (ackedSeq - targetSeq) & mask;
            return delta <= mask / 2;
        }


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

        // r122b-M4b: ClientAckGoodMove throttle (genuine cadence 228 ms median; Environment.
        // TickCount64 of the last send). One ack per window echoing the latest move ts.
        public long LastGoodMoveAckSentMs;

        // r122 M4 one-shot [ACK] markers (PLAN - Roadmap.md M4 / STATUS open row): the FIRST
        // emission of each ack path prints one loud line, so an ordinary gated run
        // (AOC_SEND_ACK_GOODMOVE 1 / AOC_SEND_SULV_ACK 1) settles "does the client accept the
        // ack form" straight from the log: marker + zero client fail lines afterwards = ACCEPT.
        // (The GoodMove form was REBUILT r122b-M4b to the fixture-proven content-block law —
        // see ClientAckGoodMoveBuilder; the old funcId 0x0aa846e9 spec is dead.)
        public bool GoodMoveAckMarkerPrinted { get; set; }
        public bool SulvAckMarkerPrinted { get; set; }

        // M5 / Task 5 gates — pkt78 (Pawn ActorOpen) emitted, reactive ClientRestart sent.
        public bool Pkt78Emitted { get; set; }
        public bool ReactiveClientRestartSent { get; set; }

        // r135: the reactive ServerRequestStorageData answer fired once (the genuine server
        // re-pushed the pawn ResourceStorage exactly once per request; retransmit safety).
        public bool StorageReplySent { get; set; }

        // r135b2: the client's ServerRequestStorageData ARRIVES MID SPAWN ROUTE (2026-12-18/19
        // live x2: the 171-bit ch19 bunch lands after the ch19 open bunches but BEFORE
        // MarkWorldBootstrapComplete runs at the end of the send loop) - latch the request here and
        // answer it once the route finished, via GameServer.TrySendStorageReply (called from both
        // HandleGameData and NativeConnectSequencer.MarkWorldBootstrapComplete).
        public bool StorageRequestSeen { get; set; }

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
