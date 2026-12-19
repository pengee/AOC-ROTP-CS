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

        // The generic ability design catalog snapshot (round 121 - Generic Ability Catalog;
        // set by the host right after construction). null or empty = the statics + knobs
        // carry (byte-identical baseline for every catalog seam).
        public AbilityCatalog? Catalog { get; set; }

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
        /// G2-3 r112/r113 (docs/archive/PLAN - Gameplay Reply ch77.md Q3): THE SINGLE GENERATIVE COOLDOWN
        /// EMISSION PATH. Emits one per-cast Cooldowns ADD (both armed carriers - ch19 casting pawn
        /// PRIMARY + ch77 ghost control) keyed by <paramref name="cooldownKey"/>. r113 PRIORITY: every
        /// real bar cast is keyed by the CLIENT'S OWN DESIGN AbilityId (the stable id echoed from the
        /// trigger - the client names the skill that way in ServerTriggerAbility); the runtime-guid
        /// (BC 73 0F F1) canonical-design-guid path (r111j CANONICAL-GUID law) is the fallback for
        /// guid-only trigger bunches. (The r112 run keyed by the runtime guid anyway: that form matched
        /// first inside the same bunch and shadowed the AbilityId path - the key hypothesis was never
        /// exercised; see the call-site r113 comment.) Carriers are populated only under AOC_CH77_GENERATIVE, so a carrier-empty
            ///  list = gate off (default path emits nothing). Sweep length via the AOC_CH77_COOLDOWN_SECONDS
            ///  CLI arg (env fallback; default 8 s); the expiry REMOVE delay follows the configured length
            ///  so the lifecycle stays coherent when a longer discriminator window is used.
        /// </summary>
        private void EmitGenerativeCooldownReply(ClientSession clientSession, ulong cooldownKey, string keyKind)
        {
            var carriers = NativeConnectSequencer.CooldownCarriers(clientSession);
            if (carriers.Count == 0) return; // gate off (AOC_CH77_GENERATIVE not set / no armed carrier)

            uint elementId = clientSession.NextCh77CooldownElementId();
            double nowSeconds = GameplayCooldownReplyEmitter.SyncNowSeconds();
            // r121 (Generic Ability Catalog): the per-cast sweep length rides the EFFECTIVE
            // source - EXPLICIT knob > catalog resolved base (gate AOC_CH77_COOLDOWN_FROM_CATALOG)
            // > 8 s default. Gate off + no knob = CooldownSeconds() exactly as before.
            (double cooldownSeconds, string cooldownSource) =
                GameplayCooldownReplyEmitter.CooldownSecondsResolved(Catalog, cooldownKey);
            // r111n law: duration rides the CLOCK'S UNITS (DurationInClockUnits), never raw seconds.
            double durationUnits = GameplayCooldownReplyEmitter.DurationInClockUnits(cooldownSeconds);
            foreach ((var comp, uint ch, string tag) in carriers)
            {
                ushort cseq = clientSession.NextReliableChSeq(ch);
                byte[] addBunch = GameplayCooldownReplyEmitter.BuildCooldownAddBunch(
                    comp.ObjectId, comp.ServerId, comp.Randomizer, elementId, cooldownKey,
                    nowSeconds, durationUnits, cseq, ch);
                ReliableDelivery.SendReliable(clientSession,
                    pkt => SendPacket?.Invoke(clientSession, pkt),
                    ch, cseq, addBunch, Environment.TickCount64);
                Console.Error.WriteLine(
                    $"[GameServer] >> {tag} COOLDOWN ADD GENERATIVE r113 (key=0x{cooldownKey:X16} {keyKind} " +
                    $"seconds={cooldownSeconds:F1} src={cooldownSource} " +
                    $"start={nowSeconds:F3} end={nowSeconds + durationUnits:F3} " +
                    $"startLE={GameplayCooldownReplyEmitter.WireHex(nowSeconds)} " +
                    $"endLE={GameplayCooldownReplyEmitter.WireHex(nowSeconds + durationUnits)} " +
                    $"element={elementId} chSeq={cseq} {addBunch.Length}B) -> {clientSession.ClientKey}");
            }
            // AOC_CH77_COOLDOWN_REMOVE=0 keeps the element resident all session (x64dbg HW-READ);
            // otherwise the expiry REMOVE fans out to both carriers via the keepalive drain, delayed
            // to match the configured sweep length so the discriminator run's window is coherent.
            if (GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_CH77_COOLDOWN_REMOVE, string.Empty) != "0")
            {
                lock (clientSession.Ch77CooldownLock)
                {
                    long delayMs = (long)(cooldownSeconds * 1000.0) + 200;
                    clientSession.Ch77PendingCooldownRemovals.Add((Environment.TickCount64 + delayMs, elementId));
                }
            }
        }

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
                        uint? rpcHandle = null;
                        string? rpcName = null;
                        // r135b: the C→S head is the bounded-SI FUNCTION head (the v45 function-index
                        // space), NOT an FName - the FName law this used to call (TRACE §8,
                        // sub_3F33E80) is the client's INBOUND dispatch, so every decode came back
                        // null and the r135 reply leg could never fire. Channel-agnostic: the pawn's
                        // ServerRequestStorageData rides the client-opened actor channel (ch19 on
                        // 2026-12-18, ch78 in the fixture - the client numbers it dynamically, so
                        // the trigger matches the banked head/h177, never the channel). Law +
                        // evidence: Ch3FNameDecoder.ReadCsRpcHandle / ReplicationGrammar.md §2.9.
                        try
                        {
                            Ue5BitReader pr = new Ue5BitReader(payload, (int)bs.BunchDataBits);
                            (rpcHandle, rpcName) = Ch3FNameDecoder.ReadCsRpcHandle(ref pr);
                        }
                        catch { /* diagnostics only */ }

                        // THE STORAGE DATA REPLY (r135, capture-proven; r135b trigger re-keyed to the
                        // handle law): the client calls ServerRequestStorageData once per session
                        // (v45 h=177, 21.4B = 171 bits, pawn channel; our runs already send it
                        // bit-parity - s1-cs-parity.md). The genuine server's ONLY answer was one
                        // re-push of the pawn's ResourceStorage window (capture ch19 chSeq 985 at
                        // +7268 ms, byte-exact equal to the 971 push, PawnPostInitDeltaProbe oracle).
                        // r135b2: the request LATCHES here and answers through TrySendStorageReply.
                        // Live 2026-12-18/19 x2: the ch19 171-bit bunch arrives MID SPAWN ROUTE -
                        // after the ch19 open bunches, before MarkWorldBootstrapComplete runs at the
                        // end of the send loop - so the r135b WorldBootstrapComplete gate silently
                        // swallowed it. The sequencer's bootstrap-complete hook fires the same flush
                        // (the capture's answer rode chSeq 985, right after the 971 push that ends
                        // the route, so either seam is in the captured window).
                        if (rpcHandle == 177 && !clientSession.StorageReplySent)
                        {
                            bool latched = !clientSession.StorageRequestSeen;
                            clientSession.StorageRequestSeen = true;
                            if (latched && !clientSession.WorldBootstrapComplete)
                            {
                                Console.Error.WriteLine("[GameServer] << STORAGE-REQ latched (ServerRequestStorageData h177 mid spawn "
                                    + "route) - answering with the ch19 ResourceStorage re-push once the route completes (r135b2)");
                            }
                            TrySendStorageReply(clientSession, "rpc-arrival");
                        }

                        Console.Error.WriteLine(
                            $"[GameServer] << C→S bunch ch={bs.Channel} seq={bs.CheckSequence} "
                            + $"open={bs.IsOpen} bits={bs.BunchDataBits} hex={Convert.ToHexString(payload)}"
                            + (rpcName is null || rpcHandle is null
                                ? ""
                                : $" rpc={(rpcName == $"h{rpcHandle}" ? rpcName : $"{rpcName}(h{rpcHandle})")}"));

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
                            bool emittedCooldown = false; // r113: emit once per bunch across both trigger-id forms

                            // r113 (2026-12-04) PRIORITY INVERT - THE STABLE ID FIRST. The r112 live run
                            // proved the shadowing: a REAL bar cast carries BOTH ids in the SAME 613-bit
                            // bunch - the runtime ability guid at byte 12 (0x3EF01A9DF10F73BC in this
                            // session) AND the stable DESIGN AbilityId at byte 21 (0x5429E58601CD0000).
                            // The BC730FF1 family's LOW DWORD IS SESSION-VARIABLE (an earlier session's
                            // cast carried 0x3EF01A9C230AB47C at the same byte - the r29f "per-weapon,
                            // re-arm" note was really per-session/randomized), so the hard-coded
                            // BC 73 0F F1 grep is session-fragile; AND when it does match it fires FIRST
                            // and shadowed r112's AbilityId path (both r112 legs emitted
                            // key=0x3EF01A9DF10F73BC designGuid - the "key = the client's OWN AbilityId"
                            // hypothesis was NEVER EXERCISED). The design AbilityId is stable across
                            // sessions and is how the client names the skill: check it FIRST, the guid
                            // loop is the fallback. env AOC_CH77_COOLDOWN_KEY=guid forces the guid
                            // fallback even when a design id is present (tests the OTHER keying
                            // hypothesis in the same build - see CooldownKeyPrefersGuid).
                            if (!GameplayCooldownReplyEmitter.CooldownKeyPrefersGuid() &&
                                Abilities.TryDetectBarTriggerAbilityId(payload, Catalog, out ulong abilityId, out int aoff))
                            {
                                int ainst = aoff + 8 + 4 <= payload.Length
                                    ? BitConverter.ToInt32(payload, aoff + 8) : -1;
                                Console.Error.WriteLine(
                                    $"[GameServer] << ** ServerTriggerAbility (design-AbilityId form) " +
                                    $"ch={bs.Channel} seq={bs.CheckSequence} abilityId=0x{abilityId:X16} " +
                                    $"({Abilities.GetDesignAbilityName(abilityId, Catalog)}) clientInstanceId={ainst} @byte{aoff}");
                                EmitGenerativeCooldownReply(clientSession, abilityId, "abilityId");
                                emittedCooldown = true;
                            }

                            for (int off = 0; off + 8 <= payload.Length; off++)
                            {
                                if (payload[off] == 0xBC && payload[off + 1] == 0x73 && payload[off + 2] == 0x0F && payload[off + 3] == 0xF1)
                                {
                                    ulong guid = BitConverter.ToUInt64(payload, off);
                                    int inst = off + 17 + 4 <= payload.Length ? BitConverter.ToInt32(payload, off + 17) : -1;
                                    string abilityName = Abilities.GetAbilityName(guid);
                                    Console.Error.WriteLine(
                                        $"[GameServer] << ** ServerTriggerAbility ch={bs.Channel} seq={bs.CheckSequence} abilityGuid=0x{guid:X16} clientInstanceId={inst}{abilityName}");
                                    // G5 (2026-11-21): the ch77 ABILITY REPLAY is OUT OF PRODUCTION
                                    // (docs/archive/PLAN - Generative Emission Conversion.md G2/G5).
                                    // History: the r58 framing WORKED (window completed at 4805, the
                                    // stat FastArrays applied clean) but the closer's blocks carried
                                    // the CAPTURED components 594/596/598 under their CAPTURED
                                    // checksums -> NetChecksumMismatch FATAL (dead-by-law: a captured
                                    // checksum hashes the capture's runtime object identity, the
                                    // 2026-08-25 law; every adapted layer revealed the next unowned
                                    // state - archetype r59 -> class registration r61 -> map resize
                                    // r62 -> checksums r63). The generative actionbar law-form
                                    // (r102b, plain1 block2) is the live answer; the forensic decode
                                    // assets (probe bytes + the Wrap form) live in the test oracle
                                    // (src/Aoc.GameServer.Tests/Oracle/Ch77Reply*.cs) - re-arming a
                                    // captured reply is not a supported path.

                                    // G2-3 r111h (docs/archive/PLAN - Gameplay Reply ch77.md Q3): the
                                    // GENERATIVE per-cast COOLDOWN REPLY. r111f proved the per-cast
                                    // bunch plumbing (stat pair = SNAPSHOT, retired to the
                                    // AOC_CH77_STAT_PULSE diagnostic below). r111g proved the ch77
                                    // GHOST component receives the window (CreateReplicator + delta
                                    // read, contained error only - the handle was wrong: 4 =
                                    // ReplicatedActiveAbilities; Cooldowns = 3, the bReplicates-free
                                    // net-decl handle law) but the bar still froze: the action bar
                                    // binds the CASTING PAWN's AbilityComponent (client log: the RPC
                                    // sender) -> r111h dual-fires EVERY cast: ch19 pawn PRIMARY +
                                    // ch77 ghost control, each ONE plain reliable bunch = the
                                    // component block + one Cooldowns window, fresh element; the
                                    // expiry REMOVE fans out to both from the keepalive drain ~8.2 s later.
                                    // r111j TWO FIXES (see Abilities.TryGetCooldownDesignGuid + the
                                    // time-basis note below): (A) key the element by the CANONICAL design
                                    // guid (predicted-first-press and confirmed presses both map to it),
                                    // not blind-offset (r111i produced a phantom 0x5EF01B9D on confirmed
                                    // presses -> unresolvable -> no cooldown painted); (B) r111j's live
                                    // result ELIMINATED the boot-seconds domain (values 740630+ still
                                    // cleared instantly) - and world-seconds was already eliminated by
                                    // r111i (near-zero values cleared instead of freezing). Remaining
                                    // domain = absolute WALL CLOCK (the "Synchronized" naming + the
                                    // component's cooldown PERSISTENCE across sessions demand a
                                    // machine-independent clock): Unix epoch seconds (r111k). If THIS
                                    // still instant-clears, the next candidate is FILETIME seconds.
                                    if (!emittedCooldown && Abilities.TryGetCooldownDesignGuid(guid, out ulong designGuid))
                                    {
                                        // r113: FALLBACK ONLY. The design-AbilityId form above now claims
                                        // every real bar cast (both ids ride the same bunch); this path
                                        // survives for guid-only triggers (e.g. the 437-bit first-press
                                        // form) -> the canonical design guid (r111j CANONICAL-GUID law;
                                        // single emission path shared with the design-AbilityId form).
                                        EmitGenerativeCooldownReply(clientSession, designGuid, "designGuid");
                                        emittedCooldown = true;
                                    }

                                    // r111g RETIRED (diagnostic-only, default OFF): the r111f stat
                                    // pulse. AOC_CH77_STAT_PULSE=1 re-arms it for wire experiments.
                                    if (clientSession.Ch77StatsComponent is { } sc &&
                                        GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_CH77_STAT_PULSE, false))
                                    {
                                        ushort dseq = clientSession.NextReliableChSeq(GameplayStatDeltaEmitter.Channel);
                                        byte[] dBunch = GameplayStatDeltaEmitter.BuildCastPulseBunch(
                                            sc.ObjectId, sc.ServerId, sc.Randomizer, dseq);
                                        ReliableDelivery.SendReliable(clientSession,
                                            pkt => SendPacket?.Invoke(clientSession, pkt),
                                            GameplayStatDeltaEmitter.Channel, dseq, dBunch, Environment.TickCount64);
                                        Console.Error.WriteLine(
                                            $"[GameServer] >> ch77 stat-effect pulse DIAGNOSTIC r111g (abilityGuid=0x{guid:X16} chSeq={dseq} {dBunch.Length}B stats={sc.ObjectId}|{sc.ServerId}) -> {clientSession.ClientKey}");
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

            // ClientAckGoodMove (r122b-M4b GENUINE-LAW REBUILD): the fixture carries 4,189
            // acks at a median 228 ms cadence (NetworkMinTimeBetweenClientAckGoodMoves) from
            // world entry to capture end — ONE ack per throttle window echoing the LATEST
            // move ts, never per-move, and only after the pawn channel is fully open.
            // Wire law + evidence: ClientAckGoodMoveBuilder. Gate DEFAULT OFF (live-verify).
            if (GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SEND_ACK_GOODMOVE, false)
                && clientSession is { NmtState: >= 4, CustomFieldCaptured: true, WorldBootstrapComplete: true }
                && clientSession.CollectedServerMoveTimestamps.Count > 0
                && Environment.TickCount64 - clientSession.LastGoodMoveAckSentMs
                       >= (long)(ClientAckGoodMoveBuilder.MinAckIntervalSeconds * 1000))
            {
                ulong ts = clientSession.CollectedServerMoveTimestamps[^1];
                clientSession.LastGoodMoveAckSentMs = Environment.TickCount64;
                byte[] ackPacket = ClientAckGoodMoveBuilder.Build(clientSession, ts);
                if (!clientSession.GoodMoveAckMarkerPrinted)   // r122 M4 one-shot marker
                {
                    clientSession.GoodMoveAckMarkerPrinted = true;
                    Console.Error.WriteLine($"[ACK] GOODMOVE first ClientAckGoodMove SENT (ts={BitConverter.UInt32BitsToSingle((uint)ts):F3}s) - M4 check: no client fail lines after this = ACCEPT -> {clientSession.ClientKey}");
                }
                SendPacket?.Invoke(clientSession, ackPacket);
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
        /// THE STORAGE-REPLY FLUSH (r135 reply, r135b2 latch-and-flush). Sends the pawn's
        /// ResourceStorage re-push (the capture's ch19 chSeq-985 bunch, byte-exact equal to the
        /// tail's 971 push — <c>PawnPostInitDeltaProbe</c> oracle) exactly once per session, and
        /// only once the spawn route has finished (<see cref="ClientSession.WorldBootstrapComplete"/>):
        /// live 2026-12-18/19 x2 showed the client's ServerRequestStorageData arriving MID ROUTE,
        /// before the r135b gate ever opened, so the r135b trigger silently swallowed it. Riding at
        /// route end is also the SEQUENCE-CLEAN seam — the ch19 reliable counter is owned by the
        /// pre-built appearance tail + post-init track (chSeq 61..93 live), so a mid-route send would
        /// collide with those bunch numbers; the reply now continues the space (chSeq 94 live, the
        /// capture's 985 sits right after its 971 push — the same relative position).
        /// Both call sites go through here: <c>HandleGameData</c> (gate already open) and
        /// <c>NativeConnectSequencer.MarkWorldBootstrapComplete</c> (the route just finished).
        /// </summary>
        public void TrySendStorageReply(ClientSession session, string via)
        {
            if (!session.StorageRequestSeen || session.StorageReplySent || !session.WorldBootstrapComplete)
            {
                return;
            }

            session.StorageReplySent = true;
            ushort sseq = session.NextReliableChSeq(PawnPostInitDeltaEmitter.Channel);
            byte[] reply = PawnPostInitDeltaEmitter.BuildStorageReplyBunch(sseq);
            ReliableDelivery.SendReliable(session,
                pkt => SendPacket?.Invoke(session, pkt),
                PawnPostInitDeltaEmitter.Channel, sseq, reply, Environment.TickCount64);
            Console.Error.WriteLine(
                $"[GameServer] >> STORAGE-REPLY r135b2 (ServerRequestStorageData h177 via {via} -> ch19 ResourceStorage re-push "
                + $"chSeq={sseq} {reply.Length}B) -> {session.ClientKey} "
                + "(watch the client log: ch19 reliable-seq asymmetry, our counter is far below the client's 849+)");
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
                if (!session.SulvAckMarkerPrinted)   // r122 M4 one-shot marker (funcId 0x0aa846e9 live check)
                {
                    session.SulvAckMarkerPrinted = true;
                    Console.Error.WriteLine($"[ACK] SULV first ClientAckUpdateLevelVisibility SENT (pkg={packageName} chSeq={chSeq}) - M4 check: no ReadContentBlockPayload/Close after this = funcId ACCEPT -> {session.ClientKey}");
                }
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
