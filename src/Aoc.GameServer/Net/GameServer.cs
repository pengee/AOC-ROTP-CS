using System.Collections.Concurrent;
using Aoc.Protocol.Handshake;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using System.Net;
using Aoc.GameServer.World;
using Aoc.GameServer.Protocol.Emit;

namespace Aoc.GameServer.Net
{
    /// <summary>
    /// Configuration for the UDP game server. Defaults to binding on 0.0.0.0 port 7229.
    /// </summary>
    public sealed class GameServerConfig
    {
        // The IP address to bind to (default: 0.0.0.0)
        public string BindIp { get; set; } = "0.0.0.0";
    
        // The UDP port to listen on (default: 7229)
        public int Port { get; set; } = 7229; //7777

        public const string DefaultGameModeBP = "/Game/GameBlueprints/AoCGameModeBaseBP.AoCGameModeBaseBP_C";
        public const string DefaultGameWorld    = "/Game/Levels/Verra_World_Master/Verra_World_Master";
    }

    /// <summary>
    /// GameServer orchestrator: receives datagrams, dispatches handshake vs game-data,
    /// drives the NMT control-channel handshake (Hello→Challenge→Login→Welcome→Join).
    /// Pure logic; sockets live in UdpGameTransport.
    /// </summary>
    public sealed class GameServer
    {
        // StatelessConnect: HMAC-SHA1 cookie challenge/ack for handshake.
        private readonly StatelessConnect _connect;
    
        // Per-client session dictionary keyed by remote endpoint string.
        private readonly ConcurrentDictionary<string, ClientSession> _sessions = new();

        // Game server configuration.
        public GameServerConfig Config { get; }

        // Fired when a client finishes the StatelessConnect handshake.
        public Action<ClientSession>? HandshakeComplete;

        // Fired for every post-handshake data packet (Phase B+ consumes this).
        public Action<ClientSession, GamePacketParser>? GameData;

        /// <summary>
        /// Outbound send callback (set by the host/transport).
        /// Used for NMT control-channel replies and keep-alive, which the server must push
        /// proactively rather than return from <see cref="ProcessDatagram"/>.
        /// </summary>
        public Action<ClientSession, byte[]>? SendPacket;

        // Fired when a client completes the NMT handshake (nmt_state==4).
        public Action<ClientSession>? NmtComplete;

        // AoC repurposes NMT opcode 18 as the client's post-load "world ready" / join signal
        private const NmtOpcode NmtWorldReady = (NmtOpcode) 18;

        // Replay-mode initial sequence override, forwarded to StatelessConnect.
        // Set before the client's Initial arrives so the Challenge cookie carries
        // the captured session's server seq (see StatelessConnect.ReplayInitialSeqOverride).
        public ushort? ReplayInitialSeqOverride
        {
            get => _connect.ReplayInitialSeqOverride;
            set => _connect.ReplayInitialSeqOverride = value;
        }

        private static readonly Random RandomNumberGenerator = new();

        /// <summary>
        /// Create a new GameServer with the given configuration and optional StatelessConnect.
        /// </summary>
        /// <param name="config">The server configuration (uses defaults if null).</param>
        /// <param name="connect">The StatelessConnect instance (uses default if null).</param>
        public GameServer(GameServerConfig? config = null, StatelessConnect? connect = null)
        {
            Config = config ?? new GameServerConfig();
            _connect = connect ?? new StatelessConnect();
        }

        // Get all active client sessions.
        public ICollection<ClientSession> Sessions => _sessions.Values;

        /// <summary>
        /// Process one received datagram. Returns the response bytes to send back
        /// (handshake Challenge/Ack), or null for game-data / unhandled packets.
        /// </summary>
        public byte[]? ProcessDatagram(ReadOnlyMemory<byte> data, IPEndPoint remote)
        {
            string key = remote.ToString();

            if (!HandshakePacket.TryParse(data.Span, out HandshakePacket packet))
            {
                return null;
            }

            if (!packet.IsHandshake)
            {
                return HandleGameData(key, data.Span, remote);
            }

            return packet.PacketType switch
            {
                (byte)HandshakePacketType.Initial => HandleInitial(packet, key, remote),
                (byte)HandshakePacketType.Response => HandleResponse(packet, key, remote),
                _ => null
            };
        }

        /// <summary>
        /// Handle the client's Initial handshake packet. Creates a new ClientSession,
        /// extracts identity and Intrepid extension data, captures the custom field,
        /// and returns the HMAC-SHA1 Challenge.
        /// </summary>
        /// <param name="packet">The parsed Initial handshake packet.</param>
        /// <param name="key">The remote endpoint key string.</param>
        /// <param name="remote">The client's IPEndPoint.</param>
        /// <returns>The Challenge bytes to send back to the client.</returns>
        private byte[] HandleInitial(HandshakePacket packet, string key, IPEndPoint remote)
        {
            ClientSession session = new ClientSession { ClientKey = key, Phase = ClientPhase.AwaitingInitial, RemoteEndpoint = remote };
            session.Init(packet);
        
            Console.Error.WriteLine($"[GameServer] << connect {remote} (IntrepidExt={packet.IntrepidExtRaw.Length}B)");
        
        
            if (packet.IntrepidExtRaw.Length >= 6)
            {
                Array.Copy(packet.IntrepidExtRaw, 0, session.CustomField, 0, 6);
                session.CustomFieldCaptured = true;
            }
            _sessions[key] = session;
            return _connect.BuildChallenge(session, key);
        }

        /// <summary>
        /// Handle the client's Response handshake packet. Validates the HMAC cookie, checks
        /// timestamp mismatch (non-fatal), builds the Ack, and fires HandshakeComplete.
        /// </summary>
        /// <param name="packet">The parsed Response handshake packet.</param>
        /// <param name="key">The remote endpoint key string.</param>
        /// <param name="remote">The client's IPEndPoint.</param>
        /// <returns>The Ack bytes to send back, or null if validation fails.</returns>
        private byte[]? HandleResponse(HandshakePacket packet, string key, IPEndPoint remote)
        {
            if (!_sessions.TryGetValue(key, out ClientSession? session))
            {
                return null;
            }

            session.RemoteEndpoint = remote;

            // Cookie must match the issued challenge
            for (int i = 0; i < HandshakePacket.CookieSize; i++)
            {
                if (packet.Cookie[i] != session.ChallengeCookie[i])
                {
                    return null;
                }
            }

            // does not enforce a Response timestamp mismatch vs the challenge
            // timestamp. Echo that non-fatal check.
            if (Math.Abs(packet.Timestamp - session.ChallengeTimestamp) > 1e-6)
            {
                Console.Error.WriteLine($"[GameServer] << handshake Response timestamp mismatch: {packet.Timestamp} vs challenge {session.ChallengeTimestamp}");
            }

            byte[]? message = _connect.BuildAckMessage(session, key);
            if (message == null)
            {
                return null;
            }

            session.Phase = ClientPhase.HandshakeComplete;
            Console.Error.WriteLine($"[GameServer] >> handshake Complete ({key} Send Ack)");
            HandshakeComplete?.Invoke(session);
            return message;
        }

        private string _lastData = string.Empty;

        // ── AOC_DUMP_CS=1 raw C→S capture ─────────────────────────────────
        // Env-gated dump of the first post-handshake C→S game-data packets
        // (hello/login/netspeed/join) as hex + parse diagnostics, written to
        // Debugging/output/cs_capture_<timestamp>.log. Pins the C→S header
        // misparse (M7 smoke, plan Step 1) against real client bytes.
        private int _csDumpCount;
        private string? _csDumpPath;

        /// <summary>
        /// Handle a post-handshake game-data packet. Validates session state, parses the packet,
        /// captures custom field if not yet captured, updates sequence tracking, invokes GameData,
        /// drives NMT control-channel handshake, and detects the LoadMap-complete signal.
        /// </summary>
        /// <param name="key">The remote endpoint key string.</param>
        /// <param name="data">The raw datagram bytes.</param>
        /// <param name="remote">The client's IPEndPoint.</param>
        /// <returns>null (game-data packets are dispatched via the GameData event).</returns>
        private byte[]? HandleGameData(string key, ReadOnlySpan<byte> data, IPEndPoint remote)
        {
            if (!_sessions.TryGetValue(key, out ClientSession? clientSession))
            {
                return null;
            }

            if (clientSession.Phase < ClientPhase.HandshakeComplete)
            {
                return null;
            }

            if (!GamePacketParser.TryParse(data, out GamePacketParser parsed))
            {
                Console.Error.WriteLine($"[GameServer] << HandleGameData failed to parse data! ({data.Length} len)");
                return null;
            }

            clientSession.PacketReceiveCount++;
        
            if (parsed.CustomField != null && !clientSession.CustomFieldCaptured)
            {
                parsed.CustomField.CopyTo(clientSession.CustomField, 0);
                clientSession.CustomFieldCaptured = true;
            }
        
            // client's latest seq becomes our ack target
            clientSession.InAckSeq = parsed.Seq;
            // Honest notify history: advance our history word by how far the client's AckSeq
            // moved over OUR sequence space (mirrors genuine capture: 0x0 → 0x1 → 0x7 → 0xF…).
            {
                if (!clientSession.NotifyBaselineSet)
                {
                    clientSession.NotifyBaselineSet = true;
                    clientSession.LastClientAckOfUs = parsed.AckedSeq;
                }
                else
                {
                    int advance = (short)(parsed.AckedSeq - clientSession.LastClientAckOfUs);
                    switch (advance)
                    {
                        case > 0:
                        {
                            if (advance >= 32)
                            {
                                clientSession.OutNotifyHistory = 0xFFFFFFFFu;
                            }
                            else
                            {
                                clientSession.OutNotifyHistory = (clientSession.OutNotifyHistory << advance) | ((1u << advance) - 1u);
                            }
                            clientSession.LastClientAckOfUs = parsed.AckedSeq;
                            break;
                        }
                        case < 0:
                            // client seq wrapped (14-bit): reset the baseline, keep history
                            clientSession.LastClientAckOfUs = parsed.AckedSeq;
                            break;
                    }
                }
            }
            // client's ack of OUR S>C seq (the real receipt signal for spawn packets)
            clientSession.ClientAckOfServerSeq = parsed.AckedSeq;
            // S1: retire reliable bunches the cumulative ack now covers, then use this inbound
            // packet as a bounded resend opportunity (a loading client acks constantly, which is
            // exactly when our unacked bunches need healing).
            clientSession.RetireAckedReliable(parsed.AckedSeq);
            if (clientSession.SnapshotUnackedReliable().Count > 0)
            {
                ReliableDelivery.DrainResends(clientSession,
                    pkt => SendPacket?.Invoke(clientSession, pkt),
                    Environment.TickCount64);
            }
            GameData?.Invoke(clientSession, parsed);

            // NMT control-channel handshake. Drive nmt_state 0->4, replying Challenge/Welcome
            // and keeping the connection alive until the client Join/Ready arrives.
            // Scan ALL bunches in this packet (PLAN Task 7): identify NMT opcodes, ServerMove
            // timestamps, and SULV signatures in one pass — the old path read only the first bunch.
            BunchScanResult scan = BunchScanner.Scan(data);

            // AOC_DUMP_CS=1: capture the first post-handshake C→S packets (hello/login/
            // netspeed/join) as hex + parse diagnostics, so the C→S header misparse can be
            // pinned against real client bytes (M7 smoke, plan Step 1).
            if (GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_DUMP_CS, false))
            {
                DumpClientToServerPacket(data, parsed, scan);
            }
            // Post-bootstrap C→S RPC capture. Console keeps short lines for ch3; with
            // AOC_RPC_HUNT=1 every bunch (reliable any-channel + unreliable any-channel
            // with payload bits, no cap) lands in Debugging/output/live_rpc_hunt_<ts>.log
            // for offline handle calibration (SULV=132 anchor + RequestInitializeCharacter
            // hunt — PcRpcProbe doc).
            if (clientSession.WorldBootstrapComplete ||  GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_RPC_HUNT, false))
            {
                ParsedPacket? packet = PacketParser.ParsePacket(data, PacketDirection.ClientToServer);
                foreach (ParsedBunch bs in packet?.Bunches ?? [])
                {
                    // Reliable ch3 → console + full hunt log. With AOC_RPC_HUNT=1, UNRELIABLE
                    // bunches of ANY channel (with payload bits) are also logged: UE channel
                    // indices are symmetric, so the packed ServerMove bunches ride the pawn's
                    // actor channel (the index the server assigned at spawn — ch78/90/94/111 in
                    // the recorded capture, not ch3); the 2026-09-24 v5 trace + hunt run
                    // resolves the true channel (ServerMovePacked = 369..1793-bit unreliable
                    // bunches, the write-path twin of the client-side ServerMove capture).
                    if (!bs.IsReliable)
                    {
                        if (!PcRpcProbe.HuntEnabled || bs.BunchDataBits == 0)
                        {
                            continue;
                        }
                    }
                    else if (bs.Channel == 0 || bs.BunchDataBits == 0)
                    {
                        continue;
                    }

                    int byteCount = ((int)bs.BunchDataBits + 7) / 8;
                    byte[] payload = new byte[byteCount];
                    for (int bi = 0; bi < (int)bs.BunchDataBits; bi++)
                    {
                        int abs = bs.DataStartBit + bi;
                        if (((data[abs >> 3] >> (abs & 7)) & 1) != 0)
                        {
                            payload[bi >> 3] |= (byte)(1 << (bi & 7));
                        }
                    }
                    
                    // ROUND 29c (2026-10-21f): EVERY reliable C→S bunch logs to console, not just
                    // ch3 - the 2026-10-21 23:28 run proved the decisive inbound RPCs ride the
                    // PAWN's channel (ServerTriggerAbility / ServerSetHoverTargetGuid /
                    // ServerSetActiveTarget on AoCAbilityComponent + PlayerPawn), invisible to
                    // the ch3-only console line. The ch3 RPC-name decode stays; the unreliable
                    // movement flood remains filtered above.
                    if (bs.IsReliable)
                    {
                        string rpcName = "";
                        if (bs.Channel == 3 && FNameResolver.IsLoaded)
                        {
                            try
                            {
                                Ue5BitReader pr = new Ue5BitReader(payload, (int)bs.BunchDataBits);
                                string? name = Ch3FNameDecoder.ReadRpcFName(ref pr);
                                if (name != null) rpcName = $" rpc={name}";
                            }
                            catch { /* diagnostics only */ }
                        }

                        Console.Error.WriteLine(
                            $"[GameServer] << C→S bunch ch={bs.Channel} seq={bs.CheckSequence} " + $"open={bs.IsOpen} bits={bs.BunchDataBits} hex={Convert.ToHexString(payload)}{rpcName}");

                        // ROUND 29f (2026-10-21i): the ServerTriggerAbility detector. The
                        // ability RPCs ride the PAWN channel as reliable bunches; the
                        // captured live form (2026-10-21 23:5x run): the params carry the
                        // 8-byte ability design guid whose LOW 4 BYTES = the equipped
                        // weapon's ability family constant (BC 73 0F F1 in the captures;
                        // per-weapon - re-arm from the first trigger if the family differs).
                        // Banked decodes (user-corrected 2026-10-22b): 0x0EF0111DF10F73BC = THE
                        // SPRINT ability (mislabeled "the heal" in r29e, then "Quick Wit" in
                        // round 31 - BOTH WRONG), 0x2EF0121DF10F73BC = the dodge, and the
                        // 250-bit BC73FF1x family (e.g. 0x10E36381F10F73BC) = the ability END
                        // calls. THE ACTUAL BAR SPELL "Quick Wit" NEVER SENDS - its press is
                        // blocked client-side (CanUseAbility: not granted), so its guid is
                        // NOT in this table; it must come from the grant write.
                        // (i64 AbilityGuid, i32 ClientInstanceId, i32 AnimationIndex,
                        // FVector2D InputVector, bool bPvPForceFlag, Targets, TargetLocations,
                        // FItemAbilityData ItemData).
                        if (bs.IsReliable && bs.Channel != 0 && payload.Length >= 16)
                        {
                            for (int off = 0; off + 8 <= payload.Length; off++)
                            {
                                if (payload[off] == 0xBC && payload[off + 1] == 0x73 && payload[off + 2] == 0x0F && payload[off + 3] == 0xF1)
                                {
                                    ulong guid = BitConverter.ToUInt64(payload, off);
                                    int inst = off + 17 + 4 <= payload.Length ? BitConverter.ToInt32(payload, off + 17) : -1;
                                    string abilityName = Abilities.GetAbilityName(guid);
                                    Console.Error.WriteLine(
                                        $"[GameServer] << ** ServerTriggerAbility ch={bs.Channel} seq={bs.CheckSequence} abilityGuid=0x{guid:X16} clientInstanceId={inst}{abilityName}");
                                    // r58 THE ABILITY REPLY — DEAD since the r63 calibration run
                                    // (2026-11-08): default flipped OFF to restore the stable in-world
                                    // path. What the calibration PROVED: the framing works (the window
                                    // completed at 4805, the SNA resolved, and the stat FastArrays APPLIED
                                    // clean - StatInt32InstRep 9 new + StatFloatArrayInstRep 1 new), but the
                                    // closer's blocks reference the CAPTURED components 594/596/598 under
                                    // their CAPTURED checksums; the client recomputes them over its fresh
                                    // Default__PlayerPawn_C components -> "GetObjectFromNetGUID: Network
                                    // checksum mismatch ... InteractInfo, 3806965137, 3257521646" ->
                                    // NetChecksumMismatch FATAL -> connection close (the 2026-08-25 law: a
                                    // captured checksum hashes the capture's runtime object identity). The
                                    // truncation cut only the MAP block - every adapted layer reveals the
                                    // next unowned state (archetype r59 -> class registration r61 -> map
                                    // resize r62 -> component checksums r63). REPLACEMENT = the G2
                                    // generative ch77 emitter (docs/plans/PLAN - Generative Emission
                                    // Conversion.md). AOC_SEND_ABILITY_REPLY=1 re-arms the dead replay for
                                    // forensics only - it MUST NOT become a default again.
                                    if (GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SEND_ABILITY_REPLY, false))
                                    {
                                        // v4 (r58b): OUR headers + the session's ch77 seqs (the
                                        // verbatim-header replay parked the window - the base-seq law).
                                        // r63 FIX: each bunch registers under its OWN seq - the old
                                        // (replyBase + 0) registered the closer under the initial's.
                                        ushort replyBase = clientSession.NextReliableChSeq(77);
                                        foreach (byte[] replyBunch in Protocol.Emit.Ch77ReplyEmitter.BuildReplyBunches(replyBase))
                                        {
                                            ReliableDelivery.SendReliable(clientSession,
                                                pkt => SendPacket?.Invoke(clientSession, pkt),
                                                77, (ushort)(replyBase & 0x3FF), replyBunch, Environment.TickCount64);
                                            replyBase++;
                                        }
                                        // r62: the closer truncated at the last block (the
                                        // map read = the r61 fatal on our fresh component);
                                        // the stat-effect records still ride the earlier blocks.
                                        int closerBits = Protocol.Emit.Ch77ReplyEmitter.LastBlockStartBit;
                                        Console.Error.WriteLine($"[GameServer] >> ** AbilityReply: the ch77 records sent (2 bunches, {Ch77ReplyProbe.Initial.Bits + closerBits}b, the map block dropped) for the{abilityName} trigger");
                                    }
                                    break;
                                }
                            }
                        }
                    }
                    
                    if (PcRpcProbe.HuntEnabled)
                    {
                        PcRpcProbe.LogBunch((int)bs.Channel, bs.CheckSequence, bs.IsOpen, bs.BunchDataBits, payload);
                    }

                    // Possession-response experiments (PcRpcProbe):
                    //   AOC_CIC_HANDLE=n → single parameterless ClientInitializeCharacter at n.
                    //   AOC_CIC_SWEEP=start:count → one candidate per inbound ch3 bunch; wrong
                    //     handles are silently ignored by the client (proven), the right one
                    //     ends "waiting for async loading".
                    if (bs.Channel != 3 || PcRpcProbe.CicMaxHandle <= 0) { continue; }
                    
                    uint? candidate = null;
                    string mode = "";
                    if (PcRpcProbe.Sweep is var sw && sw.HasValue)
                    {
                        // Process-wide cursor: survives client reconnects so lethal
                        // commands (which drop the client) don't lose sweep progress.
                        candidate = PcRpcProbe.NextSweepCandidate();
                        if (candidate is { } c)
                        {
                            mode = $"sweep[{c - sw.Value.Start + 1}/{sw.Value.Count}]";
                        }
                    }
                    else if (!clientSession.CicResponseSent && PcRpcProbe.CicHandleOverride is { } fixedHandle)
                    {
                        candidate = fixedHandle;
                        clientSession.CicResponseSent = true;
                        mode = "single";
                    }

                    if (candidate is not { } handle) { continue; }
                        
                    // pace: sweep candidates go out no faster than PaceMs apart
                    long now = Environment.TickCount64;
                    if (mode.StartsWith("sweep") &&
                        now - clientSession.LastProbeMs < PcRpcProbe.PaceMs)
                    {
                        continue;
                    }
                    clientSession.LastProbeMs = now;

                    ushort chSeq = clientSession.LastOutgoingReliableChSeq.TryGetValue(3, out ushort last3)
                        ? (ushort) ((last3 + 1) & 0x3FF)
                        : (ushort) ((clientSession.InReliableBase + 8) & 0x3FF); // +8: clear of the 3 spawn-open bunches so the probe can't be dropped as a duplicate
                    
                    clientSession.LastOutgoingReliableChSeq[3] = chSeq;
                    
                    try
                    {
                        byte[] bunch = PcRpcProbe.WrapRoot
                            ? PcRpcProbe.BuildParameterlessRpcBunchWrapped(handle, chSeq)
                            : PcRpcProbe.BuildParameterlessRpcBunch(handle, chSeq);
                        SendPacket?.Invoke(clientSession, new GamePacketBuilder().BuildGamePacket(clientSession, bunch));
                        Console.Error.WriteLine(
                            $"[GameServer] >> ClientInitializeCharacter probe {mode} " +
                            $"handle={handle} env={PcRpcProbe.CicEnvelope} " +
                            $"wrap={(PcRpcProbe.WrapRoot ? "root" : "raw")} chSeq={chSeq} " +
                            $"-> {clientSession.ClientKey}");
                        try
                        {
                            File.AppendAllText(Path.Combine(PcRpcProbe.ResolveOutDirPublic(), "sweep_progress.txt"), $"{DateTime.Now:HH:mm:ss} {mode} handle={handle}\n");
                        }
                        catch { /* diagnostics only */ }
                    }
                    catch (ArgumentOutOfRangeException ex)
                    {
                        Console.Error.WriteLine($"[GameServer] !! probe skipped handle={handle}: {ex.Message}");
                    }
                }
            }
            
            Ue5BitReader bunchReader = parsed.CreateBunchReader();

            // Process NMT opcodes — ONLY the FIRST advances the state machine. Subsequent
            // NMT opcodes in the same packet are keep-alive/duplicates and must NOT be fed
            // to ProcessNmt (state machine is strictly sequential).
            if (clientSession.NmtState < 4 && scan.NmtOpcodes.Count > 0)
            {
                ProcessNmt(clientSession, scan.NmtOpcodes[0]);
            }
            for (int i = 1; i < scan.NmtOpcodes.Count; i++)
            {
                Console.Error.WriteLine($"[GameServer] << extra NMT opcode {scan.NmtOpcodes[i]} in packet (skipped)");
            }

            // Collect ServerMove timestamps for ACK emission (below, env-gated).
            foreach (ulong ts in scan.ServerMoveTimestamps)
            {
                clientSession.CollectedServerMoveTimestamps.Add(ts);
            }

            // Queue SULV ACKs — before bootstrap they defer into PendingSulvAcks (drained by
            // NativeConnectSequencer on world-ready); after bootstrap they drain inline here
            // (level streaming).
            // S1 LIVE GATE (2026-09-30): the ORIGINAL C++-RE byte form (8-bit dispatch byte)
            // desynced the client's bounded handle read -> "ReadFieldHeaderAndPayload: Error
            // reading RepIndex" -> disconnect. REBUILT 2026-10-01 (S2 decode of the
            // sub_3F2DC60 content grammar + sub_3F33E80 ReceivedRPC): the ack is a
            // tagged-handle field call [SI(14,2048)][varint payloadBits][params] — see
            // ClientAckUpdateLevelVisibilityBuilder. Still DEFAULT-OFF pending live
            // verification (run 3, AOC_SEND_SULV_ACK=1).
            if (GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SEND_SULV_ACK, false))
            {
                foreach ((string packageName, uint chIndex) in scan.SULVAcks)
                {
                    if (clientSession.WorldBootstrapComplete)
                    {
                        clientSession.SulvAcksAfterBootstrap.Add((packageName, chIndex));
                    }
                    else if (clientSession.PendingSulvAcks.Count < 50)
                    {
                        clientSession.PendingSulvAcks.Add(new PendingSulvAck(packageName, chIndex));
                    }
                }
                if (clientSession is { WorldBootstrapComplete: true, SulvAcksAfterBootstrap.Count: > 0 })
                {
                    DrainSulvAcks(clientSession);
                }
            }

            // Send ClientAckGoodMove for each ServerMove timestamp detected above.
            // Gated by AOC_SEND_ACK_GOODMOVE=1 to avoid breaking the spawn path (PLAN Task 7).
            if (GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SEND_ACK_GOODMOVE, false) && clientSession is { NmtState: >= 4, CustomFieldCaptured: true })
            {
                foreach (ulong ts in clientSession.CollectedServerMoveTimestamps)
                {
                    byte[] ackPacket = ClientAckGoodMoveBuilder.Build(clientSession, ts);
                    SendPacket?.Invoke(clientSession, ackPacket);
                    Console.Error.WriteLine($"[GameServer] >> ClientAckGoodMove (ts=0x{ts:X}) -> {clientSession.ClientKey}");
                }
            }
            clientSession.CollectedServerMoveTimestamps.Clear();

            // The client's first non-control (replication) game-data bunch
            // AFTER the NMT join is the "LoadMap complete" signal.
            // The NativeConnectSequencer waits for MapLoaded
            // before emitting the player spawn so the PC ActorOpen isn't dropped
            // while the level is still loading.
            if (clientSession is not { NmtState: >= 4, MapLoaded: false } || parsed.EffectiveBits <= parsed.BunchStartBit)
            {
                string dataHex = Convert.ToHexString(parsed.Data);

                if (_lastData == dataHex) { return null; }
                _lastData = dataHex;
                if (clientSession.CaptureMachineUniqueId(parsed.Data))
                {
                    Console.Error.WriteLine($"[GameServer] << Received Client Unique Id ({clientSession.ClientMachineUniqueId})");
                }
                //Console.Error.WriteLine($"[GameServer] << HandleGameData incorrect state (MapLoaded={clientSession.MapLoaded} State={clientSession.NmtState} Data={_lastData})");

                return null;
            }
        
            // The first non-control (replication) bunch after the NMT join is the
            // LoadMap-complete signal. NMT control bunches always carry bControl=1
            // A replication bunch is bControl=0 — read just that lead bit, rather
            // than the full header, which would over-read ChName on non-control bunches.
            if (bunchReader.ReadBit() != 0) { return null; }
        
            clientSession.MapLoaded = true;
            Console.Error.WriteLine($"[GameServer] << MapLoaded (ClientKey={clientSession.ClientId} NmtState={clientSession.NmtState})");

            return null;
        }

        /// <summary>
        /// Dump the first ~30 post-handshake C→S game-data packets (raw hex + the lenient
        /// <see cref="GamePacketParser"/> header + the strict <see cref="BunchScanner"/> result)
        /// to Debugging/output/cs_capture_*.log. Gated by AOC_DUMP_CS=1. The strict scan result
        /// shows exactly where the parse diverges from the client's own writer — e.g. a Login
        /// packet whose NMT opcode is not found (the M7 smoke blocker).
        /// </summary>
        private void DumpClientToServerPacket(ReadOnlySpan<byte> data, GamePacketParser parsed, BunchScanResult scan)
        {
            if (_csDumpCount >= 30) { return; }

            _csDumpPath ??= ResolveCsDumpPath();
            if (_csDumpPath == null) { _csDumpCount = 30; return; }

            try
            {
                using StreamWriter w = File.AppendText(_csDumpPath);
                int idx = _csDumpCount++;
                w.WriteLine(
                    $"[#{idx}] {data.Length}B seq={parsed.Seq} ack={parsed.AckedSeq} " +
                    $"hist={parsed.HistoryWords.Length} pktinfo={(parsed.HasPktInfo ? 1 : 0)} " +
                    $"jitter={parsed.Jitter} srvframe={(parsed.HasFrameTime ? 1 : 0)} " +
                    $"bunchStartBit={parsed.BunchStartBit} hex={Convert.ToHexString(data)}");

                for (int i = 0; i < scan.ChIndexes.Count; i++)
                {
                    string op = i < scan.NmtOpcodes.Count
                        ? $" opcode={(byte)scan.NmtOpcodes[i]} ({scan.NmtOpcodes[i]})"
                        : string.Empty;
                    w.WriteLine(
                        $"    bunch[{i}] ch={scan.ChIndexes[i]} " +
                        $"reliable={(scan.IsReliable[i] ? 1 : 0)} bdb={scan.BunchDataBitsList[i]}{op}");
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[GameServer] !! C→S capture write failed: {ex}");
            }
        }

        /// <summary>
        /// Resolve the capture file into the repo's Debugging/output directory (anchors on
        /// AOC-ROTP-CS.sln, walking up from the current dir then the assembly base dir), so the
        /// dump never lands in %TEMP%. Falls back to %TEMP% only if the repo cannot be located.
        /// </summary>
        private static string? ResolveCsDumpPath()
        {
            string name = $"cs_capture_{DateTime.UtcNow:yyyyMMdd-HHmmss}.log";
            foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            {
                for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                {
                    if (!File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln"))) { continue; }
                    
                    string outDir = Path.Combine(d.FullName, "Debugging", "output");
                    Directory.CreateDirectory(outDir);
                    return Path.Combine(outDir, name);
                }
            }
            return Path.Combine(Path.GetTempPath(), name);
        }

        /// <summary>
        /// Advance the NMT handshake for one client packet.
        /// </summary>
        private void ProcessNmt(ClientSession clientSession, NmtOpcode opcode)
        {
            Console.Error.WriteLine($"[GameServer] << >> NMT Change (Client={clientSession.ClientId} op={opcode} state={clientSession.NmtState})");
        
            bool advanced = false;
        
            switch (opcode)
            {
                // Hello -> Challenge (state 1)
                case NmtOpcode.Hello when clientSession.NmtState == 0:
                    SendChallenge(clientSession);
                    clientSession.NmtState = 1;
                    advanced = true;
                    break;
                // Login -> Welcome (state 2)
                case NmtOpcode.Login when clientSession.NmtState == 1:
                    SendWelcome(clientSession);
                    clientSession.NmtState = 2;
                    advanced = true;
                    break;
                // NetSpeed -> keep-alive (state 3)
                case NmtOpcode.Netspeed when clientSession.NmtState >= 2:
                    SendKeepAlive(clientSession);
                    clientSession.NmtState = 3;
                    advanced = true;
                    break;
                // Join/Ready -> keep-alive + fire NmtComplete (state 4)
                case NmtOpcode.Join or NmtWorldReady when clientSession.NmtState >= 2:
                    SendKeepAlive(clientSession);
                    clientSession.NmtState = 4;
                    advanced = true;
                    NmtComplete?.Invoke(clientSession);
                    break;
            }

            // Any packet that does not advance the state still gets
            // keep-alive so the client's connection stays alive
            if (!advanced)
            {
                SendKeepAlive(clientSession);
            }
        }

        /// <summary>
        /// Drain post-bootstrap SULV ACKs inline (level streaming). Pre-bootstrap SULVs
        /// stay in <see cref="ClientSession.PendingSulvAcks"/> until NativeConnectSequencer
        /// drains them on world-ready.
        /// DEFAULT-OFF (2026-09-30 live run): the first live delivery of the C++-RE-derived ack
        /// bunch made the client fail to parse it on the PC's ch3 actor channel
        /// ("ReadContentBlockPayload FAILED ... Closing connection") — instant disconnect.
        /// Set AOC_SEND_SULV_ACK=1 to experiment.
        /// </summary>
        private void DrainSulvAcks(ClientSession session)
        {
            if (!GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SEND_SULV_ACK, false)) { return; }

            foreach ((string packageName, _) in session.SulvAcksAfterBootstrap)
            {
                (byte[] bunch, ushort chSeq) = ClientAckUpdateLevelVisibilityBuilder.BuildBunch(session, packageName);
                ReliableDelivery.SendReliable(session,
                    pkt => SendPacket?.Invoke(session, pkt),
                    3, chSeq, bunch, Environment.TickCount64);
                Console.Error.WriteLine($"[GameServer] >> ClientAckUpdateLevelVisibility (pkg={packageName} chSeq={chSeq} bunchBytes={bunch.Length}) -> {session.ClientKey}");
            }
            session.SulvAcksAfterBootstrap.Clear();
        }

        /// <summary>
        /// Send an NMT Challenge bunch to the client. Generates a random challenge string,
        /// builds the challenge bunch, increments the reliable sequence, and sends it.
        /// </summary>
        private void SendChallenge(ClientSession clientSession)
        {
            NmtBunchContext context = new NmtBunchContext
            {
                ChSequence = (ushort) (clientSession.ReliableSeq & 0x3FF),
                OpensChannel = false
            };
        
            string challenge = RandomNumberGenerator.Next().ToString("X8");
            Ue5BitWriter bunch = NmtBuilder.BuildChallenge(context, challenge);
            clientSession.ReliableSeq = (ushort)((clientSession.ReliableSeq + 1) & 0xFFF);
        
            Console.Error.WriteLine($"[GameServer] >> Sending Challenge (Client={clientSession.ClientId})");
        
            SendNmt(clientSession, bunch);
        }

        /// <summary>
        /// Send an NMT Welcome bunch to the client. Builds the Welcome with the Verra world map
        /// path and AoCGameModeBaseBP, increments the reliable sequence, and sends it.
        /// </summary>
        private void SendWelcome(ClientSession clientSession)
        {
            NmtBunchContext context = new NmtBunchContext
            {
                ChSequence = (ushort) (clientSession.ReliableSeq & 0x3FF),
                OpensChannel = false
            };
        
            Ue5BitWriter bunch = NmtBuilder.BuildWelcome(context, GameServerConfig.DefaultGameWorld, GameServerConfig.DefaultGameModeBP, string.Empty);
            clientSession.ReliableSeq = (ushort) ((clientSession.ReliableSeq + 1) & 0xFFF);
        
            Console.Error.WriteLine($"[GameServer] >> Sending Welcome (Client={clientSession.ClientId})");
        
            SendNmt(clientSession, bunch);
        }

        /// <summary>
        /// Build and send an NMT bunch. Creates a fresh GamePacketBuilder to avoid stateful
        /// writer reuse, wraps the writer bytes into a game packet, and invokes SendPacket.
        /// </summary>
        /// <param name="clientSession">The target client session.</param>
        /// <param name="writer">The NMT bunch bits to send.</param>
        private void SendNmt(ClientSession clientSession, Ue5BitWriter writer)
        {
            if (SendPacket == null) { return; }
        
            // Fresh builder per packet: GamePacketBuilder's Ue5BitWriter is stateful
            // and never resets, so reusing one instance concatenates packets.
            byte[] packet = new GamePacketBuilder().BuildGamePacket(clientSession, writer.ToArray());
            SendPacket.Invoke(clientSession, packet);
        }

        /// <summary>
        /// Build and send a keep-alive packet to the client. Used during NMT handshake to
        /// keep the connection alive when no state-advancing opcode is received.
        /// </summary>
        /// <param name="clientSession">The target client session.</param>
        private void SendKeepAlive(ClientSession clientSession)
        {
            if (SendPacket == null) { return; }
        
            byte[] packet = new GamePacketBuilder().BuildKeepAlive(clientSession);
            SendPacket.Invoke(clientSession, packet);
        }
    }
}
