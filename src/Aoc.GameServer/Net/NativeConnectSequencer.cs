using Aoc.GameServer;
using Aoc.GameServer.Net;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Aoc.Store;
using System.Diagnostics;
using System.Text;

/// <summary>
/// On handshake-complete we do NOT emit the player spawn immediately — wait a fixed
/// spawnReadyDelay after the client's NMT_Join (NmtComplete), which the client sends only
/// after LoadMap completes (AOC.log: join 1ms after "LoadMap complete"). Send keep-alive
/// in the meantime so the client's NetConnection doesn't time out during the level load.
/// Only then do we build + frame the PC/Pawn/PlayerState/NameUpdate spawn bunches and
/// register the client with the BroadcastManager (via OnClientWorldReady) so live
/// replication begins once the world is actually ready.
/// </summary>
public sealed class NativeConnectSequencer : IDisposable
{
    // The game server instance for NMT state tracking.
    private readonly GameServer _server;
    
    // NetGuidAllocator: allocates per-player NetGUID blocks.
    private readonly NetGuidAllocator _alloc;
    
    // UdpGameTransport: sends game packets to the client.
    private readonly UdpGameTransport _transport;
    
    // Optional persistent store for character/selection lookup.
    private readonly IEmulatorStore? _store;

    // Replay-armed path: when SPAWN_REPLAY and this is non-null, the
    // sequencer plays the full captured S→C stream (ReplayLoop) instead of the
    // synthetic spawn. Loaded once by GameServerHost at startup so the handshake
    // cookie can carry the captured initial_seq (StatelessConnect). Default null
    // → synthetic path (AOC_SPAWN_MINIMAL etc.) behaves exactly as before.
    public ReplayData? ReplayData { get; set; }
    
    // Cancellation token source for the MapLoaded polling task.
    private readonly CancellationTokenSource _cancellationToken = new();
    
    // Whether we have subscribed to NmtComplete (idempotent guard).
    private bool _subscribed;

    /// <summary>
    /// Fired once a client's spawn bunches have been delivered and the world is ready.
    /// The host wires this to BroadcastManager.AddClient.
    /// </summary>
    public Action<ClientSession>? OnClientWorldReady;

    /// <summary>
    /// Create a new NativeConnectSequencer wired to the given server, NetGuidAllocator,
    /// and transport. Optionally accepts a persistent store for character lookup.
    /// </summary>
    /// <param name="server">The GameServer instance.</param>
    /// <param name="alloc">The NetGuidAllocator for player block allocation.</param>
    /// <param name="transport">The UdpGameTransport for sending packets.</param>
    /// <param name="store">Optional IEmulatorStore for character/selection lookup.</param>
    public NativeConnectSequencer(GameServer server, NetGuidAllocator alloc, UdpGameTransport transport, IEmulatorStore? store = null)
    {
        _server = server;
        _alloc = alloc;
        _transport = transport;
        _store = store;
    }

    /// <summary>
    /// Wire to GameServer.NmtComplete (idempotent). The spawn sequencer
    /// only starts once the client has finished the NMT handshake
    /// </summary>
    public void WireHandshake()
    {
        if (_subscribed) { return; }
        
        _subscribed = true;
        _server.NmtComplete += HandleHandshakeComplete;
    }

    /// <summary>
    /// Handle the NmtComplete callback. If the session has no transport endpoint (unit test),
    /// spawns immediately. Otherwise, polls a spawnReadyDelay window in a background task,
    /// sending keep-alive every 500ms, with a 120s safety timeout. The wait is bounded by the
    /// client's join (NmtComplete) — not MapLoaded — because the client only sends replication
    /// bunches AFTER the server opens ch3, which the spawn itself performs (circular under the
    /// old gate).
    /// </summary>
    /// <param name="session">The client session that completed the NMT handshake.</param>
    private void HandleHandshakeComplete(ClientSession session)
    {
        // ── SPAWN_REPLAY: full captured S→C stream replay ─────────
        // Separate env-gated path that bypasses the synthetic spawn entirely.
        // The replay stream carries the captured NetGUID registration context
        // (NetGUIDAssign sequences, sub-object 10341532, GlobalGMCommands
        // classObjId 485698175673737329) that our synthetic path cannot reproduce
        // — the root cause of "SubObj: Null / ContentBlockHeaderObjFail". Replay
        // packets are re-emitted verbatim with per-session outer headers; the
        // ReplayLoop does its own MapLoaded keepalive wait (Fix #36 equivalent).
        // 2026-09-12 (Grammar Completion Phase 1): routed through GetCommandLineArg so the
        // documented env-var convention (CLI wins, same-named env var accepted) applies here
        // too — this gate previously read Environment.GetCommandLineArgs() directly, which
        // made SPAWN_REPLAY un-armable from tests and inconsistent with every other gate.
        if (ReplayData != null && GameServerHost.GetCommandLineArg(CommandLineArgs.SPAWN_REPLAY, false))
        {
            if (session.RemoteEndpoint == null)
            {
                Console.Error.WriteLine("[Sequencer] >> SPAWN_REPLAY armed but no RemoteEndpoint; skipping replay");
                return;
            }

            session.Phase = ClientPhase.Connected;
            Console.Error.WriteLine($"[Sequencer] >> SPAWN_REPLAY=1: launching ReplayLoop ({ReplayData.Packets.Count} packets) for {session.ClientKey}");
            ReplayLoop.Start(session, ReplayData, _transport, _cancellationToken.Token);
            return;
        }

        // No transport endpoint (e.g. a bare session in a unit test) → spawn now.
        if (session.RemoteEndpoint == null)
        {
            OnHandshakeComplete(session);
            return;
        }

        // poll for the client being world-ready, sending keep-alive in between.
        // NmtComplete (this handler) fires on the client's NMT_Join, which the client
        // sends only 1ms AFTER its LoadMap completes (AOC.log: "LoadMap complete"
        // 05:55:33.453 → join pkt 3541 @ 05:55:33.454) — so the join IS the ready
        // signal. The old MapLoaded gate waited for the client's first non-control
        // bunch, but the client only sends replication bunches AFTER the server opens
        // ch3, which this sequencer only does on spawn — a circular wait that pushed
        // spawn to the 120s timeout, far past the client's ~9s EnterGame budget.
        // Synthetic path: proceed on a fixed spawnReadyDelay after the join; MapLoaded
        // (if it ever fires early) short-circuits the wait; 120s remains the safety net.
        // Keep sending keep-alive throughout so the connection doesn't time out.
        _ = Task.Run(async () =>
        {
            const int loadWaitTimeoutMs = 120_000;
            const int spawnReadyDelayMs = 5000;
            Stopwatch stopWatch = Stopwatch.StartNew();
            
            try
            {
                while (stopWatch.ElapsedMilliseconds < loadWaitTimeoutMs
                       && !_cancellationToken.IsCancellationRequested
                       && !session.MapLoaded
                       && stopWatch.ElapsedMilliseconds < spawnReadyDelayMs)
                {
                    await Task.Delay(500, _cancellationToken.Token);
                    try
                    {
                        SendKeepAlive(session);
                    }
                    catch (Exception kaEx)
                    {
                        await Console.Error.WriteLineAsync($"[Sequencer] !! keep-alive failed: {kaEx}");
                    }
                }
            }
            catch (OperationCanceledException) { /* shutting down */ }
            catch (Exception ex)
            {
                await Console.Error.WriteLineAsync($"[Sequencer] !! poll task faulted for {session.ClientKey}: {ex}");
                return;
            }
            
            try
            {
                OnHandshakeComplete(session);
            }
            catch (Exception ex)
            {
                await Console.Error.WriteLineAsync($"[Sequencer] !! OnHandshakeComplete faulted for {session.ClientKey}: {ex}");
            }
        }, _cancellationToken.Token);
    }

    /// <summary>
    /// Send one reliable bunch and wait (bounded) for the client's cumulative ack to
    /// cover the carrier packet before returning. The 2026-10-10c run: the 19KB ch19
    /// chain sent as one burst while the client was still on the loading screen
    /// overflowed its incoming reliable buffer (ClosedConnectionsDueToReliableBuffer-
    /// Overflow) — the session died at ~8 tail bunches and the client reconnected in a
    /// loop. The client DOES ack during loading, so waiting on its cumulative ack
    /// (session.InAckSeq, updated per inbound packet) throttles the chain to what the
    /// client has actually drained. Timeout is a safety valve, not the expected path.
    /// </summary>
    private void SendAckPaced(ClientSession session, uint channel, ushort chSeq, byte[] bunch)
    {
        ushort carrier = session.OutSeq; // BuildGamePacket stamps this seq, then increments
        ReliableDelivery.SendReliable(session,
            pkt => _transport.Send(session.RemoteEndpoint!, pkt),
            channel, chSeq, bunch, Environment.TickCount64);

        long deadline = Environment.TickCount64 + AckPaceTimeoutMs;
        while (Environment.TickCount64 < deadline)
        {
            // Circular compare: the carrier is acked once the client's latest cumulative
            // ack of OUR sequence space (ClientAckOfServerSeq = parsed.AckedSeq) has moved
            // up to or past it on the 16-bit sequence ring. (InAckSeq is the client's own
            // C>S packet seq - the wrong space, which is why the first paced run timed
            // out on every bunch while the acks were actually flowing.)
            if ((ushort)(session.ClientAckOfServerSeq - carrier) < 0x4000) { return; }
            Thread.Sleep(5);
        }
        Console.Error.WriteLine(
            $"[Sequencer] !! ack-paced send timeout ch{channel} seq={chSeq} carrier={carrier} (ClientAckOfServerSeq={session.ClientAckOfServerSeq}) — continuing anyway");
    }

    /// <summary>Bound on one ack-paced wait before sending continues regardless.</summary>
    private const int AckPaceTimeoutMs = 2000;

    /// <summary>
    /// Allocate the block + build the 4 Session-G bunches for one client,
    /// frame them into S>C game packets, send them, and signal world-ready.
    /// Safe to call once per client (guarded by ClientPhase).
    /// </summary>
    public PlayerPawnSequence OnHandshakeComplete(ClientSession session)
    {
        if (session.Phase == ClientPhase.Connected)
        {
            Console.Error.WriteLine($"[Sequencer] >> OnHandshakeComplete skipped (already Connected) {session.ClientKey}");
            return new PlayerPawnSequence();
        }

        Console.Error.WriteLine($"[Sequencer] >> OnHandshakeComplete start {session.ClientKey} Phase={session.Phase} RemoteEndpoint={session.RemoteEndpoint}");

        PlayerNetGuidBlock block = _alloc.AllocatePlayerBlock(session.ClientKey);
        
        SpawnProfile profile = new SpawnProfile
        {
            CharacterName = ResolveCharacterName(session),
            PcChSequence = (ushort) ((session.InReliableBase + 1) & 0x3FF),
            IsGm = session.IsGm,
        };

        PlayerPawnSequence sequence;
        List<(byte[] Bunch, uint Channel, ushort ChSeq, string Label)> spawnRouted = [];
        try
        {
            // Generated (schema-driven) PC spawn is the only path. The captured/verbatim
            // replay path has been retired as a spawn source: its capture carries an
            // incomplete GlobalGMCommands object and mismatched per-session GUIDs, so it
            // cannot be relied on. The V3 content-block structure is emitted from first
            // principles via PlayerPawnSplicer.Assemble.
            // P2 (2026-10-05): AOC_SEND_PAWN_APPEARANCE appends the stably-named
            // "Character Appearance" sub-object block + its export leaf. 2026-10-11a: the
            // DEFAULT FLIPPED TO OFF - the live replay-vs-generative comparison proved the
            // ch4-pre-created component NEVER ACTIVATES (the initial-section notify for
            // SharedAppearanceInfoId is silent when the object pre-exists), while the
            // genuine flow creates the component fresh via the ch19 chain, whose notify
            // fires, drives the setup copy, and activates it (the MergedMesh then builds).
            // The ch19 open registers the path (NoLoad) and its stably-named block creates
            // the component. ON = the legacy ch4-pre-creation escape hatch.
            bool includeAppearance = GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SEND_PAWN_APPEARANCE, false);
            // AOC_SEND_PC_INIT_CHAIN (2026-10-12, round 32): append the genuine open's
            // GlobalGMCommands class chain + [0][0] instantiation block (round 30 proved the
            // IntrepidInitialize dispatch NEVER runs in our sessions — the leading mechanism
            // = the PC's sub-object ecosystem never arrives, deferring BeginPlay forever).
            // Default ON: the genuine sends it for EVERY player.
            bool includePcInitChain = GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SEND_PC_INIT_CHAIN, true);
            // AOC_SEND_PC_ROOT_STATE (2026-10-12, Phase A): the ch3 open's actor-root block
            // carries the genuine WALK CHAIN — [ord 19 -> PlayerState guid][ord 22 ->
            // SpawnLocation 3 doubles][terminator] — instead of the empty changelist. This
            // is the ONLY client-legal delivery of PC.PlayerState (the r46 law: the [0][1]
            // delta path is RPC-only; property values ride the root). Default ON; false =
            // the r40 baseline root (instant rollback without a rebuild).
            bool sendPcRootState = GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SEND_PC_ROOT_STATE, true);
            sequence = PlayerPawnSplicer.Assemble(block, profile, includeAppearance, includePcInitChain, sendPcRootState);
            Console.Error.WriteLine($"[Sequencer] >> assembled (generated) {sequence.AllBunches().Count} bunches (emitting {SpawnRoutedBunches(sequence, profile).Count}); PC={block.PlayerController} Pawn={block.Pawn} PS={block.PlayerState}");
            spawnRouted = SpawnRoutedBunches(sequence, profile);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Sequencer] !! Assemble failed for {session.ClientKey}: {ex}");
            throw;
        }

        // The PC init-chain follow-up bunches (rounds 32+36+42, AOC_SEND_PC_INIT_CHAIN): the
        // genuine's post-open ch3 content. (1) The BP_AOCHUD class-registration bunch (the
        // genuine chSeq-956 exports form). (2) THE HUD-SETUP RPC (round 36): the genuine's
        // chSeq-956 [0][1] field entry — [handle 53][len 129][1][128-bit BP_AOCHUD_C guid] —
        // the client-RPC call that actually CREATES the HUD; the exports alone only register
        // the class. (3) THE PLAYERSTATE-LINK (round 42, DEFAULT OFF since r43): the delta-
        // grammar equivalent of the genuine root blob's initial-state PS ref — the r43 live
        // run proved the write form correct (the client read field 14 exactly as written) but
        // field 14 is INVALID in the client's real field space and an invalid field KILLS THE
        // CONNECTION ("ReceivedBunch: Invalid replicated field 14" -> connection close ->
        // character select). THE r46 LIVE LAW (h13 ALSO killed the connection): the
        // [0][1] delta-block path is RPC-ONLY -- sub_3F2F820's tail gate rejects ANY
        // FProperty entry whose *(DWORD)(FProperty+0x10) lacks bit 0x100000, and EVERY
        // property we have touched fails it (both AController props; the genuine capture's
        // post-open ch3 writes are 100% UFunction handles -- it NEVER writes properties
        // this way). Property values ride the ROOT BLOB (the r41 PreInit ordinal-chain
        // path). The PS-link stays gated OFF (AOC_SEND_PS_LINK) until the root-blob
        // replication (Phase A) lands. All
        // bunches ride LAST on ch3, strictly after every lower sequence (the client DROPS
        // out-of-order reliable bunches): possession = pc+2, NameUpdate = pc+3, then the HUD
        // exports and the HUD-setup RPC.
        if (GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SEND_PC_INIT_CHAIN, true))
        {
            bool nameRides = GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SPAWN_MINIMAL, false);
            ushort baseSeq = (ushort)((profile.PcChSequence + (nameRides ? 4 : 3)) & 0x3FF);
            ushort hudSeq = baseSeq;
            byte[] hudBunch = PcV3BlockGenerator.BuildHudClassExportBunch(profile.PcChannel, hudSeq);
            spawnRouted.Add((hudBunch, profile.PcChannel, hudSeq, "BP_AOCHUD class exports"));
            Console.Error.WriteLine($"[Sequencer] >> BP_AOCHUD class-export bunch (ch3 chSeq={hudSeq}, {hudBunch.Length}B) appended to the spawn route");

            ushort hudRpcSeq = (ushort)((baseSeq + 1) & 0x3FF);
            byte[] hudRpcBunch = PcPostOpenPropertyEmitter.BuildHudSetupRpcBunch(profile, hudRpcSeq);
            spawnRouted.Add((hudRpcBunch, profile.PcChannel, hudRpcSeq, "HUD-setup RPC (h53/BP_AOCHUD_C)"));
            Console.Error.WriteLine($"[Sequencer] >> HUD-setup RPC bunch (ch3 chSeq={hudRpcSeq}, {hudRpcBunch.Length}B) appended to the spawn route");

            // PHASE D (2026-10-12): the genuine's LOGIN-RESPONSE cluster — the ch3 [0][1] RPC
            // bunches the real server sends right after the open (bit-exact decodes,
            // TmpPhaseDResponsesDecode): voice+streaming-status (h70/h27/h69), ClientSetTime
            // (h260), ClientRestart+ClientSetCameraMode (h45 = [1][our pawn guid] / h50).
            // The r48 live run proved the client completes its login semantic chain
            // (ServerRequestStorageData -> ... -> ServerClientIsReadyToPhaseIn) and waits;
            // NO phase-in RPC exists in the capture — the client self-completes once the
            // server data arrives. The h69 streaming-status push is the top
            // environment-activation candidate. Default ON; false = the pre-Phase-D route.
            if (GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SEND_PC_LOGIN_RESPONSES, true))
            {
                ushort loginSeq = (ushort)((baseSeq + 2) & 0x3FF);
                foreach ((byte[] bunch, ushort seq, string label) in PcPostOpenPropertyEmitter.BuildLoginResponseBunches(profile, block, loginSeq))
                {
                    spawnRouted.Add((bunch, profile.PcChannel, seq, label));
                    Console.Error.WriteLine($"[Sequencer] >> login-response bunch '{label}' (ch3 chSeq={seq}, {bunch.Length}B) appended to the spawn route");
                }
            }

            // The PS-link (r42) — DEFAULT OFF since the r43 live run: the wire form WORKS (the
            // client read field 14 exactly as written) but field 14 is INVALID in the client's
            // real field space -> "LogRep: ReceivedBunch: Invalid replicated field 14" ->
            // "Replicator.ReceivedBunch failed. Closing connection." (ObjectReplicatorReceivedBunchFail)
            // -> the client returns to character select. Two corrections: (1) PcSchema's
            // SDK-derived property ordinals are NOT the client's wire field space (where
            // ClientRestart=45/ClientSetHUD=53 are the live-proven entries); (2) an invalid
            // field is FATAL (connection close), NOT a benign no-op — the r36-era "failed
            // resolution just logs and continues" model is superseded for property writes.
            // Re-enable only with the true PlayerState field index, from the Phase-B live
            // segment-table dump (GRAMMAR_PARITY_PLAN.md Phase B).
            if (GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SEND_PS_LINK, false) && GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SEND_PC_INIT_CHAIN, true))
            {
                ushort psLinkSeq = (ushort)((baseSeq + 5) & 0x3FF);
                byte[] psLinkBunch = PcPostOpenPropertyEmitter.BuildPsLinkBunch(profile, block, psLinkSeq);
                spawnRouted.Add((psLinkBunch, profile.PcChannel, psLinkSeq, "PlayerState-link (h14/PC.PlayerState)"));
                Console.Error.WriteLine($"[Sequencer] >> PlayerState-link bunch (ch3 chSeq={psLinkSeq}, {psLinkBunch.Length}B) appended to the spawn route");
            }
        }

        // Store on the session for Phase F transport framing.
        session.PendingSpawnBunches.Clear();
        session.PendingSpawnBunches.AddRange(spawnRouted.Select(r => r.Bunch));

        // Pre-register the per-player actor NetGUIDs with the client via NMT
        // NetGUIDAssign BEFORE any spawn bunch references them. The possession
        // bunch (ClientRestart RPC) reads its Pawn parameter via SerializeObject,
        // which resolves the GUID through the client's NetGUID cache; if the GUID
        // is only introduced later by the Pawn/PlayerState actor-opens (which the
        // client may process AFTER the possession), the lookup fails with
        // "SubObj: Null" / ContentBlockHeaderObjFail. Assigning first mirrors the
        // real AOC server's handshake and makes the references resolvable
        // regardless of cross-channel processing order.
        AssignPlayerGuids(session, block, profile);

        // Frame each Session-G bunch into a proper S>C game packet and send it.
        // The outer (packet-level) sequence number is advanced inside
        // GamePacketBuilder.BuildGamePacket (mirrors C++ wrap_and_send_with_state).
        ushort outSeqBeforeDump = session.OutSeq;
        DumpSpawnState(session, sequence, bunch => new GamePacketBuilder().BuildGamePacket(session, bunch));
        session.OutSeq = outSeqBeforeDump; // the dump consumed OutSeq increments; re-stamp the same seqs for the real send

        if (session.RemoteEndpoint == null)
        {
            Console.Error.WriteLine($"[Sequencer] >> no RemoteEndpoint; skipping send for {session.ClientKey}");
        }
        else
        {
            int i = 0;
            List<ushort> spawnSequence = [];

            // 2026-10-11b: the ch19 appearance chain = PRE-BUILT and sent BEFORE the first
            // ch4 (pawn) bunch - the genuine architecture: the ch19 SNA = the pawn's SPAWN
            // channel (the first reference to the pawn guid spawns the actor through the
            // genuine path), so the appearance component is created DURING the spawn and
            // the spawn finalization registers + ACTIVATES it (the replay session proved
            // the chain: activation 0xB4 -> pending drained -> MergedMesh built). With the
            // ch4 SNA first (the old order) the component is created mid-session after
            // finalization and never activates. AOC_SEND_APPEARANCE_CHAIN 0 = the legacy
            // disable.
            List<(byte[] bunch, ushort chSeq)>? ch19Chain = null;
            List<(byte[] bunch, ushort chSeq)>? ch19Tail = null;
            if (GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SEND_APPEARANCE_CHAIN, true))
            {
                ushort acSeq = session.NextReliableChSeq(AppearanceChainEmitter.AppearanceChannel);
                (List<byte[]> open, List<byte[]> tail) = AppearanceChainEmitter.BuildChain(block, profile, acSeq);
                ch19Chain = open.Select((b, idx) => (b, (ushort)(acSeq + idx))).ToList();
                ch19Tail = tail.Select((b, idx) => (b, (ushort)(acSeq + open.Count + idx))).ToList();
                Console.Error.WriteLine($"[Sequencer] >> ch19 appearance chain pre-built (open {ch19Chain.Count} bunches chSeq {acSeq}.., tail {ch19Tail.Count} bunches LATE after the spawn route -> the Phase D-2 race fix)");
            }
            bool ch19Sent = false;

            try
            {
                foreach ((byte[] bunch, uint channel, ushort chSeq, string label) in spawnRouted)
                {
                    // The ch19 chain = BEFORE the first ch4 (pawn) bunch - the spawn-order
                    // fix (the ownership note above).
                    if (channel == 4 && ch19Chain != null && !ch19Sent)
                    {
                        ch19Sent = true;
                        foreach ((byte[] acBunch, ushort acSeq) in ch19Chain)
                        {
                            SendAckPaced(session, AppearanceChainEmitter.AppearanceChannel, acSeq, acBunch);
                        }
                        Console.Error.WriteLine($"[Sequencer] >> ch19 appearance chain ({ch19Chain.Count} bunches) sent BEFORE the ch4 pawn bunches -> {session.ClientKey}");
                    }

                    // S1: fresh packet per bunch (BuildGamePacket advances OutSeq) + resend-until-acked
                    // registration — the 2026-09-30 ledger showed one lost bunch parks the channel forever.
                    ReliableDelivery.SendReliable(session,
                        pkt => _transport.Send(session.RemoteEndpoint!, pkt),
                        channel, chSeq, bunch, Environment.TickCount64);
                    spawnSequence.Add(session.OutSeq);
                    Console.Error.WriteLine($"[Sequencer] >> spawn bunch #{i} {label} (ch{channel} chSeq={chSeq}, {bunch.Length}B payload) seq={session.OutSeq} -> {session.RemoteEndpoint}");
                    i++;

                    // TESTING DELAY
                    //if (i < spawnBunches.Count)
                    //{
                    //    Thread.Sleep(gapMs);
                    //}
                }

                // S1b: hand the burst's last consumed chSeq per channel to the single tracker so
                // post-spawn senders (SULV acks, NPC emit) continue without a gap.
                Dictionary<uint, ushort> lastPerChannel = [];
                foreach ((_, uint channel, ushort chSeq, _) in spawnRouted)
                {
                    if (!lastPerChannel.TryGetValue(channel, out ushort max) || chSeq > max) { lastPerChannel[channel] = chSeq; }
                }
                foreach ((uint channel, ushort max) in lastPerChannel)
                {
                    session.SeedReliableChSeq(channel, max);
                }
                Console.Error.WriteLine($"[Sequencer] >> reliable chSeq tracker seeded: {string.Join(", ", lastPerChannel.OrderBy(kv => kv.Key).Select(kv => $"ch{kv.Key}={kv.Value}"))}");

                // ROUND 23 (2026-10-20f) — THE ROOT-CAUSE FIX: the ch6 GameState join window.
                // The v53/v54 fixture-replay runs proved the client's world completion
                // (sub_47BB130 -> BeginPlay across the channel actors -> SetActorsInitialized)
                // fires ONLY when the genuine's ch6 GameState actor (AoCGameStateBP_C,
                // guid 4608|60) receives its join window (the 18-bunch partial stream whose
                // FastArray maps — GlobalNarrativeInstance, ClientNodeDataMap, the guid maps —
                // drive the catch-up). Our live sessions never spawned this actor: THE root
                // cause of the universal BeginPlay 0-hit law (STATUS 2026-10-20e). The window
                // rides after the core opens (PC + pawn + PS — the genuine's ch3/ch4/ch5 open
                // before ch6's stream, and the driver needs those channels populated to
                // dispatch their BeginPlay). AOC_SEND_GAMESTATE_CHAIN 0 = the pre-round-23
                // behavior (instant rollback without a rebuild).
                if (GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SEND_GAMESTATE_CHAIN, true))
                {
                    ushort gsSeq = session.NextReliableChSeq(GameStateChainEmitter.GameStateChannel);
                    List<byte[]> gsBunches = GameStateChainEmitter.Build(gsSeq);
                    for (int gi = 0; gi < gsBunches.Count; gi++)
                    {
                        ushort seq = (ushort)((gsSeq + gi) & 0x3FF);
                        ReliableDelivery.SendReliable(session,
                            pkt => _transport.Send(session.RemoteEndpoint!, pkt),
                            GameStateChainEmitter.GameStateChannel, seq, gsBunches[gi], Environment.TickCount64);
                    }
                    Console.Error.WriteLine($"[Sequencer] >> ch6 GameState window ({gsBunches.Count} bunches, chSeq {gsSeq}..{(gsSeq + gsBunches.Count - 1) & 0x3FF}, {gsBunches.Sum(b => b.Length)}B total) sent after the spawn route -> {session.ClientKey}");
                }

                // PHASE D-2 (2026-10-12): the ch19 appearance TAIL rides LATE — after the full
                // spawn route (pawn open, possession, the init chain). The r49 run proved the
                // race when it rode inside the chain: the ClientReceiveStoragePayload pushes
                // reference the pawn's storage components (Backpack/Equipment/QuestStorage) while
                // they are still PENDING-OUTER (the chain runs before ch4 creates the pawn) ->
                // "TargetStorage does not exist on client yet! Replication race condition!!!" and
                // the payloads discarded. The genuine itself sends these deltas at pkt#84-#118,
                // long after the opens. By now the pawn exists and the components resolved.
                if (ch19Tail != null)
                {
                    foreach ((byte[] tailBunch, ushort tailSeq) in ch19Tail)
                    {
                        SendAckPaced(session, AppearanceChainEmitter.AppearanceChannel, tailSeq, tailBunch);
                    }
                    Console.Error.WriteLine($"[Sequencer] >> ch19 appearance TAIL ({ch19Tail.Count} bunches, chSeq {ch19Tail[0].chSeq}..{ch19Tail[^1].chSeq}) sent AFTER the spawn route -> {session.ClientKey}");
                }

                // S2 (2026-10-01): open the world-streaming channel (ch14) — THE streaming gate.
                // The real capture's pkt#62 shape: actor-open, partial-initial, pme=1, EName[102],
                // bdb = the export section exactly (7 capture-derived entries: Goblin CDO pair,
                // map chain, _Generated_ sub-level actor chain, 4 AoC components of actor 0x92610).
                // Without it the client never registers the _Generated_ sub-level packages and no
                // terrain streams (Debugging/sulv_s2c_capture_notes.md pass 4-5). The bunch is
                // BitDiff-gated byte-exact vs the capture (WorldStreamingEmitterTests).
                if (GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SEND_WORLD_STREAMING, true))
                {
                    ushort wsSeq = session.NextReliableChSeq(WorldStreamingEmitter.WorldStreamingChannel);
                    byte[] wsBunch = WorldStreamingEmitter.BuildCh14OpenBunch(wsSeq);
                    ReliableDelivery.SendReliable(session,
                        pkt => _transport.Send(session.RemoteEndpoint!, pkt),
                        WorldStreamingEmitter.WorldStreamingChannel, wsSeq, wsBunch, Environment.TickCount64);
                    Console.Error.WriteLine($"[Sequencer] >> world-streaming open ch14 chSeq={wsSeq} ({wsBunch.Length}B) -> {session.ClientKey}");

                    // Partial-FINAL continuation: completes the open chain (exports -> SNA of the
                    // channel actor 0x92610). The 2026-10-01 live run proved the client consumes
                    // the export-only initial ("ReceiveNetGUIDBunch end. BitPos: 7329", sub-level
                    // packages MAPPED) but then parks waiting for this fragment.
                    ushort wsSeqFinal = session.NextReliableChSeq(WorldStreamingEmitter.WorldStreamingChannel);
                    byte[] wsFinal = WorldStreamingEmitter.BuildCh14FinalBunch(wsSeqFinal);
                    ReliableDelivery.SendReliable(session,
                        pkt => _transport.Send(session.RemoteEndpoint!, pkt),
                        WorldStreamingEmitter.WorldStreamingChannel, wsSeqFinal, wsFinal, Environment.TickCount64);
                    Console.Error.WriteLine($"[Sequencer] >> world-streaming final ch14 chSeq={wsSeqFinal} ({wsFinal.Length}B) -> {session.ClientKey}");
                }

                // ch114: the LandscapeStreamingProxy terrain cell (capture pkt#680, decoded by
                // Ch114OpenDecode -> Debugging/output/ch114_open_decode.txt). Same two-fragment
                // shape as ch14: [exports-only partial-initial][partial-final SNA of the channel
                // actor 0xD16]. The genuine open = exports ONLY (BDB 6985 = the export section
                // exactly, zero leftover); the terrain chain (NoLoad on every link) + the
                // Guard_Soldier CDO pair + 6 AoC components register the sub-level packages the
                // World Partition loader needs. Default-on; AOC_SEND_TERRAIN 0 to A/B.
                if (GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SEND_TERRAIN, true))
                {
                    ushort tSeq = session.NextReliableChSeq(WorldStreamingEmitter.TerrainChannel);
                    byte[] terrainOpen = WorldStreamingEmitter.BuildCh114OpenBunch(tSeq);
                    ReliableDelivery.SendReliable(session,
                        pkt => _transport.Send(session.RemoteEndpoint!, pkt),
                        WorldStreamingEmitter.TerrainChannel, tSeq, terrainOpen, Environment.TickCount64);
                    Console.Error.WriteLine($"[Sequencer] >> terrain open ch114 chSeq={tSeq} ({terrainOpen.Length}B) -> {session.ClientKey}");

                    ushort tSeqFinal = session.NextReliableChSeq(WorldStreamingEmitter.TerrainChannel);
                    byte[] terrainFinal = WorldStreamingEmitter.BuildCh114FinalBunch(tSeqFinal);
                    ReliableDelivery.SendReliable(session,
                        pkt => _transport.Send(session.RemoteEndpoint!, pkt),
                        WorldStreamingEmitter.TerrainChannel, tSeqFinal, terrainFinal, Environment.TickCount64);
                    Console.Error.WriteLine($"[Sequencer] >> terrain final ch114 chSeq={tSeqFinal} ({terrainFinal.Length}B) -> {session.ClientKey}");
                }
                
                Console.Error.WriteLine($"[Sequencer] >> sent {i} spawn bunches to {session.ClientKey} (MapLoaded={session.MapLoaded})");

                ScheduleArrivalProbe(session, spawnSequence);

                // CONTINUOUS POST-SPAWN KEEPALIVE (2026-08-24 live run #5): after the spawn burst
                // the server previously went silent, so the client's packets went unacknowledged
                // and UNetConnection::Tick killed the session at its 60 s threshold
                // ("Connection TIMED OUT … Threshold: 60.00") — the "returned to character
                // select" symptom. Each keep-alive packet carries the current inbound ack state,
                // keeping both sides' ack clocks fed for the life of the session.
                _ = Task.Run(async () =>
                {
                    while (!_cancellationToken.IsCancellationRequested)
                    {
                        try
                        {
                            await Task.Delay(1000, _cancellationToken.Token);
                            if (session.RemoteEndpoint != null)
                            {
                                SendKeepAlive(session);
                                // S1: heal any reliable bunch the client never acked (lost in the
                                // load-time burst). The client dedups by chSeq, so resends are safe.
                                int resends = ReliableDelivery.DrainResends(session,
                                    pkt => _transport.Send(session.RemoteEndpoint!, pkt),
                                    Environment.TickCount64);
                                if (resends > 0)
                                {
                                    Console.Error.WriteLine($"[Sequencer] >> resent {resends} unacked reliable bunch(es) to {session.ClientKey}");
                                }
                            }
                        }
                        catch (OperationCanceledException) { break; }
                        catch (Exception ex)
                        {
                            await Console.Error.WriteLineAsync($"[Sequencer] !! post-spawn keepalive failed: {ex}");
                            break;
                        }
                    }
                });
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[Sequencer] !! send failed after {i} bunches for {session.ClientKey}: {ex}");
                throw;
            }
        }

        session.Phase = ClientPhase.Connected;
        OnClientWorldReady?.Invoke(session);
        MarkWorldBootstrapComplete(session);
        return sequence;
    }

    /// <summary>
    /// Mark the client's world bootstrap complete and drain any SULV ACKs queued before
    /// world-ready (PLAN Task 8). Also records that the PC spawn has shipped (Pkt78Emitted),
    /// the trigger the reactive ClientRestart path (Task 5, deferred to 6b) waits on.
    /// </summary>
    private void MarkWorldBootstrapComplete(ClientSession session)
    {
        session.Pkt78Emitted = true;
        session.WorldBootstrapComplete = true;

        // SULV ACKs DEFAULT-OFF. The ORIGINAL C++-RE byte form failed live (2026-09-30: the
        // client's bounded handle read desynced the 8-bit dispatch byte -> content-block
        // failure -> disconnect). REBUILT 2026-10-01 as a tagged-handle field call
        // ([SI(14,2048)][varint payloadBits][soft FName + txnId u32 + canMakeVisible bit])
        // per the S2 decode of sub_3F2DC60/sub_3F33E80 — pending live verification (run 3).
        // Set AOC_SEND_SULV_ACK=1 to experiment.
        if (!GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SEND_SULV_ACK, false)) { return; }

        foreach (PendingSulvAck ack in session.PendingSulvAcks)
        {
            (byte[] bunch, ushort chSeq) = ClientAckUpdateLevelVisibilityBuilder.BuildBunch(session, ack.PackageName);
            ReliableDelivery.SendReliable(session,
                pkt => _server.SendPacket?.Invoke(session, pkt),
                3, chSeq, bunch, Environment.TickCount64);
            Console.Error.WriteLine($"[Sequencer] >> ClientAckUpdateLevelVisibility (pkg={ack.PackageName} chSeq={chSeq} bunchBytes={bunch.Length}) -> {session.ClientKey}");
        }
        session.PendingSulvAcks.Clear();
    }

    /// <summary>
    /// Choose which bunches to actually frame + send, WITH their per-channel reliable chSeq
    /// routing (S1b). Default (unset/=0): the four proven-working bunches (PC/Pawn/PlayerState/
    /// Possession — the live-accepted set). <c>AOC_SPAWN_MINIMAL=1</c> adds NameUpdate (the full
    /// 5-bunch sequence) for A/B comparison. The chSeq assignments mirror the emitters' own
    /// allocations (round 38: the PC open = a PARTIAL window at PcChSequence/+1 — the client's
    /// begin-play path only fires on the window close; possession = +2; name = +3, all ch3; pawn
    /// fragments = PcChSequence/+1 on ch4; the PlayerState open = PcChSequence/+1 on ch5).
    /// </summary>
    private static List<(byte[] Bunch, uint Channel, ushort ChSeq, string Label)> SpawnRoutedBunches(
        PlayerPawnSequence sequence, SpawnProfile profile)
    {
        bool includeName = GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SPAWN_MINIMAL, false);
        ushort pc = (ushort)(profile.PcChSequence & 0x3FF);
        List<(byte[] Bunch, uint Channel, ushort ChSeq, string Label)> routed =
        [
            (sequence.PcSpawn, profile.PcChannel, pc, "PC open (partial-initial)"),
            (sequence.PcSpawnFinal, profile.PcChannel, (ushort)((pc + 1) & 0x3FF), "PC open final"),
        ];
        for (int i = 0; i < sequence.PawnSpawnBunches.Count; i++)
        {
            routed.Add((sequence.PawnSpawnBunches[i], 4, (ushort)((pc + i) & 0x3FF), $"Pawn frag{(char)('A' + i)}"));
        }
        routed.Add((sequence.PlayerStateSpawn, 5, pc, "PlayerState open (partial-initial)"));
        routed.Add((sequence.PlayerStateFinal, 5, (ushort)((pc + 1) & 0x3FF), "PlayerState open final"));
        routed.Add((sequence.Possession, profile.PcChannel, (ushort)((pc + 2) & 0x3FF), "Possession"));
        if (includeName)
        {
            routed.Add((sequence.NameUpdate, profile.PcChannel, (ushort)((pc + 3) & 0x3FF), "NameUpdate"));
        }
        // Filter out empty bunches (e.g., possession embedded in PC ActorOpen)
        return routed.Where(r => r.Bunch.Length > 0).ToList();
    }

    /// <summary>
    /// Diagnostic: dump the exact bytes the emulator sends for each spawn bunch (raw bunch +
    /// wrapped S&gt;C packet) plus the ClientSession framing state, to a temp file. This lets us
    /// byte-compare what we transmit against what the client actually receives (e.g. a loopback
    /// Wireshark capture on the game port) to locate any divergence behind a "Bunch header overflowed".
    /// The wire format has been verified byte-faithful to the real capture in isolation, so any
    /// live overflow is environmental — this dump is the artifact needed to pin it down.
    /// </summary>
    private static void DumpSpawnState(ClientSession session, PlayerPawnSequence sequence, Func<byte[], byte[]> wrap)
    {
        try
        {
            // Repo dump-location rule: diagnostics go to Debugging/output, never %TEMP%.
            string dir = Path.Combine(Directory.GetCurrentDirectory(), "Debugging", "output");
            string path = Path.Combine(dir, "aoc_spawn_dump.txt");
            if (!Directory.Exists(dir))
            {
                dir = Path.GetTempPath();
                path = Path.Combine(dir, "aoc_spawn_dump.txt");
            }
            StringBuilder builder = new StringBuilder();
            builder.AppendLine($"=== AOC spawn send dump ({DateTime.UtcNow:u}) ===");
            builder.AppendLine($"Session: Magic=0x{session.MagicHeader:X8} SessionId={session.SessionId} ClientId={session.ClientId} " +
                          $"OutSeq={session.OutSeq} InAckSeq={session.InAckSeq} CustomFieldCaptured={session.CustomFieldCaptured} " +
                          $"CustomField=[{string.Concat(session.CustomField.Select(b => $"{b:X2} "))}] Remote={session.RemoteEndpoint} " +
                          $"MapLoaded={session.MapLoaded} NmtState={session.NmtState}");
            
            List<byte[]> bunches = sequence.AllBunches();
            
            for (int i = 0; i < bunches.Count; i++)
            {
                byte[] bunch = bunches[i];
                byte[] packet = wrap(bunch);
                builder.AppendLine();
                builder.AppendLine($"--- bunch #{i} (RAW {bunch.Length}B) ---");
                builder.AppendLine(ToHexRows(bunch));
                builder.AppendLine($"--- bunch #{i} (WRAPPED PACKET {packet.Length}B) ---");
                builder.AppendLine(ToHexRows(packet));
            }
            
            builder.AppendLine();
            builder.AppendLine("=== end dump ===");
            File.WriteAllText(path, builder.ToString());
            Console.Error.WriteLine($"[Sequencer] >> spawn dump written to {path}");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Sequencer] !! spawn dump failed: {ex}");
        }
    }

    private static string ToHexRows(byte[] data)
    {
        StringBuilder builder = new StringBuilder();
        for (int r = 0; r < data.Length; r += 32)
        {
            int n = Math.Min(32, data.Length - r);
            builder.Append($"{r,5:X}: ");
            
            for (int j = 0; j < n; j++)
            {
                builder.Append($"{data[r + j]:X2} ");
            }
            
            builder.AppendLine();
        }
        return builder.ToString();
    }

    /// <summary>
    /// Arrival telemetry: sample the client's ack of our S&gt;C sequence
    /// (<see cref="ClientSession.ClientAckOfServerSeq"/>, read from the client's C&gt;S AckedSeq field)
    /// a few seconds after spawn. If <c>ClientAckOfServerSeq</c> advances past the highest spawn
    /// <c>OutSeq</c>, the client received + parsed + acked the spawn (so any remaining gap is
    /// downstream — HUD/possession logic, or the user closing early). If it stays stuck, the packets
    /// never reached the client or were dropped at parse (framing/seq), which our own parser cannot detect.
    /// NOTE: this is deliberately <see cref="ClientSession.ClientAckOfServerSeq"/> (the client's ack of
    /// OUR S&gt;C seq), NOT <see cref="ClientSession.InAckSeq"/> (which is the client's C&gt;S OutSeq and
    /// is used only to populate our outgoing AckedSeq field).
    /// </summary>
    private void ScheduleArrivalProbe(ClientSession session, IReadOnlyList<ushort> spawnSequence)
    {
        if (spawnSequence.Count == 0) { return; }

        ushort maxSpawnSeq = spawnSequence[0];
        maxSpawnSeq = spawnSequence.Aggregate(maxSpawnSeq, (current, s) => s > current ? s : current);

        foreach (int delayMs in new[] { 1000, 3000, 5000 })
        {
            _ = Task.Delay(delayMs, _cancellationToken.Token).ContinueWith(_ =>
            {
                if (_cancellationToken.IsCancellationRequested) { return; }

                bool acked = IsSeqAcked(session.ClientAckOfServerSeq, maxSpawnSeq);
                Console.Error.WriteLine($"[Sequencer] >> arrival probe +{delayMs}ms: ClientAckOfServerSeq={session.ClientAckOfServerSeq} maxSpawnSeq={maxSpawnSeq} spawnSeqs=[{string.Join(",", spawnSequence)}] acked={acked}");
            }, TaskScheduler.Default);
        }
    }

    /// <summary>
    /// True if <paramref name="targetSeq"/> is in the past or equal relative to
    /// <paramref name="ackedSeq"/> under 14-bit UE5 sequence wraparound (i.e. the client has
    /// acked <paramref name="targetSeq"/>).
    /// </summary>
    private static bool IsSeqAcked(ushort ackedSeq, ushort targetSeq)
    {
        const int mask = GamePacketConstants.SeqMask;
        int delta = (ackedSeq - targetSeq) & mask;
        return delta <= mask / 2;
    }

    /// <summary>
    /// Assign the per-player actor NetGUIDs (PC, Pawn, PlayerState) to their
    /// blueprint class paths via NMT NetGUIDAssign, so the client's NetGUID cache
    /// knows them before any spawn bunch (notably the possession's ClientRestart
    /// Pawn reference) is processed.
    /// </summary>
    /// <param name="session">The target client session.</param>
    /// <param name="block">The minted per-player NetGUID block.</param>
    /// <param name="profile">The spawn profile (carries ServerId).</param>
        private void AssignPlayerGuids(ClientSession session, PlayerNetGuidBlock block, SpawnProfile profile)
        {
            // DISABLED by default (2026-08-24 live run): these NMT-18 control bunches are an
            // UNVALIDATED construct — the real client registered NONE of the 11 assignments
            // (zero RegisterNetGUID_Client lines for them in AOC.log) and flagged their packet
            // "Received corrupted packet data with SequenceId 6762". Component resolution now
            // rides entirely on the PC open's inline export section: class GUIDs bind eagerly
            // (NoLoad=false /Script/... chains, IDA sub_427EF30 passes bNoLoad into the resolver),
            // and instance GUIDs are bound by the client itself when it constructs each component
            // from its class during ReadContentBlockHeader (same flow as the channel actor).
            // Set AOC_SEND_NETGUID_ASSIGN=1 to re-enable for experiments.
            if (!GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SEND_NETGUID_ASSIGN, false))
            {
                Console.Error.WriteLine("[Sequencer] >> NetGuidAssign skipped (AOC_SEND_NETGUID_ASSIGN unset; inline exports carry component classes)");
                return;
            }

            AssignOne(session, block.PlayerController, AssetStrings.AssetPaths.PlayerController, profile.ServerId);
            AssignOne(session, block.Pawn, AssetStrings.AssetPaths.PlayerPawn, profile.ServerId);
            AssignOne(session, block.PlayerState, AssetStrings.AssetPaths.PlayerState, profile.ServerId);
            // The pawn CLASS CDO registration is now carried by the pawn export pair (run-3
            // fix: the export pair registers the static-form 128 bits the SNA writes; the NMT
            // flat path never resolved, and the NMT-assigned srv=60 form mismatched it).

            // Assign the four native PC component INSTANCE GUIDs to the client's GLOBAL NetGUID
            // cache. The genuine server assigns these at level load; the PC spawn's V3 content-block
            // sub-object refs then resolve each component by GUID VALUE (full 128-bit GUID, the
            // exported=0 SerializeObject path) rather than by a local export index. Without this the
            // client's SerializeObject returns SubObj:Null -> ReadContentBlockHeader fails ->
            // ContentBlockFail -> disconnect (see 2026-08-19 root cause). Pure first-principles:
            // the instance GUIDs are deterministically minted from the PC ObjectId via
            // SpawnEmitters.DeriveComponentObjId, never captured.
            ulong pcObjId = block.PlayerController;
            uint pcServerId = profile.ServerId;
            uint pcRandomizer = SpawnEmitters.RandomHash(pcObjId);
            for (int i = 0; i < SpawnEmitters.PcComponentScriptPaths.Length; i++)
            {
                // Instance GUID — the new sub-object's identity (content-block SubObj reference).
                ulong compObj = SpawnEmitters.DeriveComponentObjId(pcObjId, (uint)(i + 1));
                FIntrepidNetworkGUID compGuid = new FIntrepidNetworkGUID
                {
                    ObjectId = compObj,
                    ServerId = pcServerId,
                    Randomizer = pcRandomizer,
                };
                SendNetGuidAssign(session, compGuid, SpawnEmitters.PcComponentScriptPaths[i]);

                // CLASS GUID — the content-block ClassObj reference; resolves to the component UClass.
                ulong classObj = SpawnEmitters.DeriveComponentClassObjId(pcObjId, (uint)(i + 1));
                FIntrepidNetworkGUID classGuid = new FIntrepidNetworkGUID
                {
                    ObjectId = classObj,
                    ServerId = pcServerId,
                    Randomizer = pcRandomizer,
                };
                SendNetGuidAssign(session, classGuid, SpawnEmitters.PcComponentScriptPaths[i]);
            }
        }

    private void AssignOne(ClientSession session, ulong objId, string path, uint serverId)
    {
        FIntrepidNetworkGUID guid = new FIntrepidNetworkGUID
        {
            ObjectId = objId,
            ServerId = serverId,
            Randomizer = SpawnEmitters.RandomHash(objId),
        };
        SendNetGuidAssign(session, guid, path);
    }

    /// <summary>
    /// Send a keep-alive packet to the client during the MapLoaded wait. Used by the polling
    /// task to prevent the client's NetConnection from timing out while the level loads.
    /// </summary>
    /// <param name="session">The target client session.</param>
    private void SendKeepAlive(ClientSession session)
    {
        if (session.RemoteEndpoint == null) { return; }
        
        _transport.Send(session.RemoteEndpoint, new GamePacketBuilder().BuildKeepAlive(session));
    }

    /// <summary>
    /// Emit an NMT NetGuidAssign bunch on the control channel, mapping a 128-bit
    /// FIntrepidNetworkGUID to a package path. Uses the session's control-channel
    /// reliable sequence counter. The client must have these assignments before
    /// processing actor-open payloads that reference the corresponding classObjId
    /// values.
    /// </summary>
    private void SendNetGuidAssign(ClientSession session, FIntrepidNetworkGUID netGuid, string path)
    {
        if (session.RemoteEndpoint == null) { return; }

        ushort seq = (ushort)(session.ReliableSeq & 0x3FF);
        var context = new NmtBunchContext { ChSequence = seq, OpensChannel = false };
        session.ReliableSeq = (ushort)((session.ReliableSeq + 1) & 0xFFF);

        Ue5BitWriter bunch = NmtBuilder.BuildNetGuidAssign(context, netGuid, path);
        byte[] packet = new GamePacketBuilder().BuildGamePacket(session, bunch.ToArray());

        _transport.Send(session.RemoteEndpoint, packet);
        Console.Error.WriteLine($"[Sequencer] >> NetGuidAssign(guid={netGuid.ObjectId}, path=\"{path}\") sent (ctrl-seq={seq})");
    }

    /// <summary>
    /// Resolve the spawn character name from the persistent store. The game
    /// client carries the PlayReply token into the StatelessConnect handshake;
    /// we look that up first, then fall back to the most-recent selection so a
    /// client that omits the token still spawns a real (last-selected) character.
    /// Returns the canned "StevenSharif" only when no store/selection is available.
    /// </summary>
    private string ResolveCharacterName(ClientSession session)
    {
        if (_store == null)
        {
            Console.Error.WriteLine("[Sequencer] >> ResolveCharacterName: no store; defaulting to StevenSharif");
            return "StevenSharif";
        }

        Selection? selection = null;
        bool byToken = false;

        if (!string.IsNullOrEmpty(session.Token))
        {
            selection = _store.GetSelectionByToken(session.Token);
            byToken = selection != null;
        }

        if (selection == null)
        {
            Selection? latest = _store.GetLatestSelection();
            if (latest != null)
            {
                Console.Error.WriteLine($"[Sequencer] >> ResolveCharacterName: token='{session.Token}' did NOT match any selection; falling back to latest selection (charId={latest.CharacterId})");
            }

            selection = latest;
        }

        if (selection == null)
        {
            Console.Error.WriteLine("[Sequencer] >> ResolveCharacterName: no selection at all; defaulting to StevenSharif");
            return "StevenSharif";
        }

        Character? character = _store.GetCharacter(selection.CharacterId);
        string name = character?.Name ?? "StevenSharif";
        Console.Error.WriteLine($"[Sequencer] >> ResolveCharacterName: token='{session.Token}' byToken={byToken} charId={selection.CharacterId} -> name={name}");
        return name;
    }

    /// <summary>
    /// Cancel the MapLoaded polling task and release resources.
    /// </summary>
    public void Dispose() => _cancellationToken.Cancel();
}
