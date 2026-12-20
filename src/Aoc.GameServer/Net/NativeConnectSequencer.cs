using Aoc.GameServer;
using Aoc.GameServer.Net;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.GameServer.World;
using Aoc.Protocol.Wire;
using Aoc.Store;
using System.Diagnostics;
using System.Text;
using Aoc.Services.XClient;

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
    private readonly XClientEmulator? _xClient;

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
    /// <param name="xClient"></param>
    public NativeConnectSequencer(GameServer server, NetGuidAllocator alloc, UdpGameTransport transport, IEmulatorStore? store = null, XClientEmulator? xClient = null)
    {
        _server = server;
        _alloc = alloc;
        _transport = transport;
        _store = store;
        _xClient = xClient;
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
    /// Send one reliable bunch and WAIT (bounded) until the client's cumulative ack
    /// has caught up to the carrier packet OR the in-flight window is clear.
    /// History: the 2026-10-10c run sent the 19KB ch19 chain as one burst while the
    /// client was still on the loading screen and overflowed its incoming reliable
    /// buffer (ClosedConnectionsDueToReliableBufferOverflow) — the guard this method
    /// implements is BOUNDED IN-FLIGHT, not serialization. The strict per-bunch form
    /// (wait for EVERY carrier before the next send) converted a normal Dec-19 client
    /// load hitch into a 2s-per-bunch serial stall (ch19 seq 318..337, ~40s; the
    /// client parsed everything cleanly — zero wire errors — then the session rolled
    /// back). WINDOW PACING (r138b): stall only while the carrier leads the client's
    /// cumulative ack by MORE than AckPaceWindow packets; a flowing ack costs zero
    /// time, a frozen ack still drains at one bunch per AckPaceTimeoutMs (the
    /// original safety valve). NOTE the ack space: ClientAckOfServerSeq =
    /// parsed.AckedSeq, the client's ack of OUR packet sequence. InAckSeq is the
    /// client's own C>S seq — the wrong space, which is why the first paced run
    /// timed out on every bunch while the acks were actually flowing.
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
            if (AckWindowClear(carrier, session.ClientAckOfServerSeq)) { return; }
            Thread.Sleep(5);
        }
        Console.Error.WriteLine(
            $"[Sequencer] !! ack-paced send timeout ch{channel} seq={chSeq} carrier={carrier} window={AckPaceWindow} (ClientAckOfServerSeq={session.ClientAckOfServerSeq}) — continuing anyway");
    }

    /// <summary>
    /// r138b window-pacing predicate. ahead = (ushort)(carrier - ack) is the forward
    /// distance the carrier leads the client's cumulative ack on the 16-bit ring:
    /// ack caught up or passed -> ahead == 0 or ahead >= 0x4000 (half-ring wrap);
    /// carrier leads by d in 1..0x3FFF. Clear = caught up OR leading by at most the
    /// window. Pure math — pinned by SequencerAckPacingTests.
    /// </summary>
    internal static bool AckWindowClear(ushort carrier, ushort ack)
    {
        ushort ahead = (ushort)(carrier - ack);
        return ahead >= 0x4000 || ahead <= AckPaceWindow;
    }

    /// <summary>Bound on one ack-paced wait before sending continues regardless.</summary>
    private const int AckPaceTimeoutMs = 2000;

    /// <summary>
    /// r138b: how many packets the carrier may lead the client's cumulative ack
    /// before SendAckPaced stalls. 16 pipelines every healthy session (loopback acks
    /// flow in milliseconds) yet stays under the reliable-buffer ceiling that killed
    /// the unpaced 2026-10-10c burst (died ~8 bunches deep during a full freeze).
    /// </summary>
    internal const int AckPaceWindow = 16;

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
        EmissionProvenance.Reset();

        PlayerNetGuidBlock block = _alloc.AllocatePlayerBlock(session.ClientKey);
        
        Character? selected = ResolveSelectedCharacter(session);

        // r122f PROFILE-AT-SPAWN (run-B4 verdict): make the WIRE MATCH the character the client
        // actually plays - a Mage created in the client's own UI must get the mage
        // KnownAbilities/bar, a Bard the Bard set. The startup selection (host ctor) is now only
        // the pre-spawn marker + fallback; re-resolve here from the SELECTED store row.
        // AOC_FORCE_CLASSKEY still overrides (test knob).
        // [IDENTITY-LAW HISTORY: r122f read this as "identity is CLIENT-LOCAL" - FALSIFIED by
        // r139/RERUN-B5: the class DISPLAY rides the replicated CombatInfo PrimaryClassId class
        // row (profile-threaded, wrapper block 2) and the race/gender LABELS ride the BCI
        // identity entries below. B3/B4 only proved the ICS RECORD fields inert for display.]
        if (GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_ARCHETYPE_DRIVE, true))   // r140: default ON
        {
            string spawnClassKey = GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_FORCE_CLASSKEY, string.Empty).Trim();
            if (spawnClassKey.Length == 0)
            {
                spawnClassKey = ArchetypeProfile.ClassKeyForArchetype(selected?.ArchetypeId ?? 0) ?? string.Empty;
            }
            ArchetypeProfile? spawnProfile = ArchetypeProfile.FromCatalog(_server.Catalog, spawnClassKey);
            if (spawnProfile is not null && spawnProfile.ClassKey != ArchetypeProfile.Current.ClassKey)
            {
                ArchetypeProfile.Current = spawnProfile;
                Console.Error.WriteLine($"[Sequencer] >> PROFILE-AT-SPAWN: '{selected?.Name ?? "<none>"}' (archetype {selected?.ArchetypeId ?? 0}) -> " +
                    $"class={spawnProfile.ClassKey} known={spawnProfile.KnownAbilitiesIds.Count} groups={spawnProfile.GroupAbilityIds.Count} " +
                    $"blockBits={spawnProfile.AbilityBlockBits}");
            }
            else if (spawnProfile is null)
            {
                Console.Error.WriteLine($"[Sequencer] !! PROFILE-AT-SPAWN: classKey '{spawnClassKey}' unresolved " +
                    $"(selected archetype {selected?.ArchetypeId ?? 0}) - keeping {ArchetypeProfile.Current.ClassKey}");
            }
        }

        SpawnProfile profile = new SpawnProfile
        {
            CharacterName = selected?.Name ?? "StevenSharif",
            PcChSequence = (ushort) ((session.InReliableBase + 1) & 0x3FF),
            IsGm = session.IsGm,
            // RUNG-3 (2026-10-20i; FLIPPED DEFAULT ON r104d 2026-11-20): the store's creator
            // payload drives the ch19 morph block - the r104c live run proved the per-
            // character M1 emission (ch19 completed, zero errors). A row without json falls
            // back to the SPARSE generative default model (warning, never a throw; the rung-2
            // captured slice retired at G5 - MorphStructLawTests pins Build(default) bit-exact).
            AppearanceJson = GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_APPEARANCE_FROM_STORE, true)
                ? selected?.CustomizationJson
                : null,
            // r107: the PS-open root-block name write (the 3D nametag). Default OFF until the
            // visit-ordinal A/B passes; AOC_PS_NAME_ORD overrides the 23 default (try 24 next).
            PsNameWrite = GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_PS_NAME, false),
            // r107 A/B outcome: 23 = bIsABot (named by the client), 29 = past the array end =>
            // PlayerNamePrivate = 28 = THE SHIPPED DEFAULT (run 4 died on 23 because ORD was unset).
            PsNameVisitOrdinal = (uint)GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_PS_NAME_ORD, 28),
            PsNameVisitOrdinal2 = (uint)GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_PS_NAME_ORD2, 0),
            // r107p: THE stale-paint fix (r107o trace) - the CharacterName rides the ch3 spawn-
            // route BaseCharacterInfo block (visit-8 walk chain) so the record holds it BEFORE
            // the nameplate bind paints. Default ON; AOC_BCI_NAME=0 restores the SIP(0) empty.
            BciNameOnRoute = GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_BCI_NAME, true),
            // r122h BCI IDENTITY (AOC_BCI_IDENTITY, DEFAULT ON since r140 - the header race/
            // gender LABELS follow these writes, r139 law live-verified by RERUN-B5; =0
            // restores the byte-identical r107p name-only chain): Race (SIP 9, 4b) + Gender
            // (SIP 10, 2b) ride the SAME ch3 BaseCharacterInfo chain as the r107p name -
            // UCharacterInfo.Race/Gender are Net+RepNotify, the only replicated race site.
            // Values resolve from the store row's CustomizationJson just below.
            BciIdentityOnRoute = GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_BCI_IDENTITY, true),
            // r122i/r122j: walk handles re-targetable with ZERO rebuild; DEFAULTS ARE THE DERIVED
            // TRUTH 10/11 (v81b Name=8 + B8's handle-9=CreatureOwnerName + ObjectDump 0x130/0x140/
            // 0x150 zero-gap table).
            BciRaceOrdinal = GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_BCI_RACE_ORD, 10),
            BciGenderOrdinal = GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_BCI_GENDER_ORD, 11),
        };
        if (profile.BciIdentityOnRoute)
        {
            if (!profile.BciNameOnRoute)
            {
                Console.Error.WriteLine("[Sequencer] !! AOC_BCI_IDENTITY needs the chain AOC_BCI_NAME builds - identity SKIPPED (AOC_BCI_NAME=0 was set)");
                profile.BciIdentityOnRoute = false;
            }
            else
            {
                try
                {
                    AppearanceCustomization identModel = selected?.CustomizationJson is { Length: > 0 } identJson
                        ? AppearanceStoreMapper.FromJson(identJson)
                        : new AppearanceCustomization();
                    profile.BciRace = identModel.Race;
                    profile.BciGender = identModel.Gender;
                    if (profile.BciRace is null && profile.BciGender is null)
                    {
                        Console.Error.WriteLine($"[Sequencer] !! AOC_BCI_IDENTITY armed but '{profile.CharacterName}'s row json resolves NO race/gender - the chain rides NAME-ONLY (SIP 8)");
                    }
                    else
                    {
                        // r123 W5 THE WORLD CARRIER (D4.2): with AOC_BCI_IDENTITY_WORLD the SAME
                        // entries ALSO ride the pawn's bound ch19 region-955 BCI block, where the
                        // appearance-component construction-time seed reads them (W1 BASE BODY LAW:
                        // mirror bytes seeded ONCE at component construction; region-955 props
                        // apply before the window-final init burst, r22/r23). OFF = byte-identical.
                        profile.BciIdentityInWorld =
                            GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_BCI_IDENTITY_WORLD, false)
                            && (profile.BciRace is not null || profile.BciGender is not null);
                        Console.Error.WriteLine($"[Sequencer] >> BCI IDENTITY ON: '{profile.CharacterName}' writes Race={profile.BciRace?.ToString() ?? "<skip>"} (SIP {profile.BciRaceOrdinal}, 4b) + Gender={profile.BciGender?.ToString() ?? "<skip>"} (SIP {profile.BciGenderOrdinal}, 2b) into BaseCharacterInfo (UPlayerInfo) - the r122h race-carrier law, r122i ordinals{(profile.BciIdentityInWorld ? " + WORLD CARRIER (ch19 region-955 bound BCI, r123 W5) ON" : string.Empty)}");
                    }
                }
                catch (Exception e)
                {
                    Console.Error.WriteLine($"[Sequencer] !! AOC_BCI_IDENTITY json resolve failed for '{profile.CharacterName}' ({e.GetType().Name}: {e.Message}) - the chain rides NAME-ONLY");
                    profile.BciIdentityOnRoute = false;
                }
            }
        }
        if (profile.BciNameOnRoute)
        {
            Console.Error.WriteLine($"[Sequencer] >> BCI name chain ON: the ch3 pawn open writes CharacterName='{profile.CharacterName}' into BaseCharacterInfo (visit 8) - the r107p stale-paint fix");
        }
        if (profile.AppearanceJson is not null)
        {
            Console.Error.WriteLine($"[Sequencer] >> AOC_APPEARANCE_FROM_STORE armed: '{profile.CharacterName}'s appearance rides the store's CustomizationJson ({profile.AppearanceJson.Length} chars)");
        }
        if (profile.PsNameWrite)
        {
            string ordTxt = profile.PsNameVisitOrdinal2 > profile.PsNameVisitOrdinal
                ? $"{profile.PsNameVisitOrdinal}+{profile.PsNameVisitOrdinal2} (two-entry probe)"
                : profile.PsNameVisitOrdinal.ToString();
            Console.Error.WriteLine($"[Sequencer] >> AOC_PS_NAME armed: PS open rides a [1][1] root chain writing PlayerNamePrivate='{profile.CharacterName}' at visit ordinal {ordTxt} + wB chain carries the PC->PlayerState ref entry (visit 19)");
        }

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
            // r46: +1 when the archetype warm-up rides (it takes ch3 pc+2, pushing the
            // possession one slot - keep the ch3 reliable sequence gapless). r50: back to
            // the r48 form - the name bunch is gated again (the r49 always-route fatal).
            bool nameRides = GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SPAWN_MINIMAL, false);
            bool warmupRides = GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SEND_ARCHETYPE_WARMUP, true);
            ushort baseSeq = (ushort)((profile.PcChSequence + (nameRides ? 4 : 3) + (warmupRides ? 1 : 0)) & 0x3FF);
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
            // TmpPhaseDResponsesDecode): voice pair (h70/h27), ClientSetTime
            // (h260), ClientRestart+ClientSetCameraMode (h45 = [1][our pawn guid] / h50).
            // The r48 live run proved the client completes its login semantic chain
            // (ServerRequestStorageData -> ... -> ServerClientIsReadyToPhaseIn) and waits;
            // NO phase-in RPC exists in the capture — the client self-completes once the
            // server data arrives. The h69 streaming-status push rode this cluster since
            // Phase-D; RETIRED live-proven at r74 and DELETED at G5 (the blob was the capture
            // session's streaming-region state - see PcPostOpenPropertyEmitter).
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
                // G5 (2026-11-21): every ch19 chain/segment is generative end-to-end (r77/r82-
                // r97b/r101b/r104d/r105b all LIVE-PROVEN) - the per-region replay gates and their
                // captured rollback branches are DELETED. AOC_SEND_APPEARANCE_CHAIN stays as the
                // route kill switch (suppresses the whole chain).
                (List<byte[]> open, List<byte[]> tail) = AppearanceChainEmitter.BuildChain(block, profile, acSeq);
                ch19Chain = open.Select((b, idx) => (b, (ushort)(acSeq + idx))).ToList();
                ch19Tail = tail.Select((b, idx) => (b, (ushort)(acSeq + open.Count + idx))).ToList();
                Console.Error.WriteLine($"[Sequencer] >> ch19 appearance chain pre-built (open {ch19Chain.Count} bunches chSeq {acSeq}.., tail {ch19Tail.Count} bunches LATE after the spawn route -> the Phase D-2 race fix; GENERATIVE end-to-end: r105b wrapper + r89-r97b component window + r85 storage windows - G5 made every swap unconditional)");
            }
            bool ch19Sent = false;

            try
            {
                foreach ((byte[] bunch, uint channel, ushort chSeq, string label) in spawnRouted)
                {
                    // r45 (2026-10-24c): the ch19 chain NO LONGER rides before the ch4 bunches.
                    // Three of four runs lost the package-residency race there: fragA's
                    // archetype pair (sid=0 statics - the client eager-loads them REGARDLESS of
                    // NoLoad) fired "Failed to load path name" -> InBunch.IsError -> the bunch
                    // discarded as a CORRUPTED PACKET -> the partial state destroyed -> the
                    // eternal queue. The ch4 open's own eager pair has won its race in EVERY
                    // observed run (it processes a few frames later, after the client's map-load
                    // async completes), so riding the ch19 chain AFTER the full spawn route means
                    // fragA's registrations resolve from the already-bound cache with NO loads at
                    // all - the same Phase D-2 logic the tail already uses. The chain + tail now
                    // send together at the tail site below.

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
                    // r99b (2026-11-17): the zero-captured-bit window (engine-head walk chain) is the
                    // DEFAULT - LIVE-PROVEN (stamp r99 run: ch6 Completed at 774 bits, world alive).
                    // G5 (2026-11-21): the captured replay is DELETED (bytes moved to the test oracle);
                    // the rollback obligation was released with the r105b verdict.
                    ushort gsSeq = session.NextReliableChSeq(GameStateChainEmitter.GameStateChannel);
                    List<byte[]> gsBunches = GameStateChainEmitter.BuildGenerative(gsSeq);
                    for (int gi = 0; gi < gsBunches.Count; gi++)
                    {
                        ushort seq = (ushort)((gsSeq + gi) & 0x3FF);
                        ReliableDelivery.SendReliable(session,
                            pkt => _transport.Send(session.RemoteEndpoint!, pkt),
                            GameStateChainEmitter.GameStateChannel, seq, gsBunches[gi], Environment.TickCount64);
                    }
                    Console.Error.WriteLine($"[Sequencer] >> ch6 GameState window ({gsBunches.Count} bunches, chSeq {gsSeq}..{(gsSeq + gsBunches.Count - 1) & 0x3FF}, {gsBunches.Sum(b => b.Length)}B total, GENERATIVE engine-head walk chain r99b - G5 unconditional) sent after the spawn route -> {session.ClientKey}");
                }

                // PHASE D-2 (2026-10-12): the ch19 appearance TAIL rides LATE — after the full
                // spawn route (pawn open, possession, the init chain). The r49 run proved the
                // race when it rode inside the chain: the ClientReceiveStoragePayload pushes
                // reference the pawn's storage components (Backpack/Equipment/QuestStorage) while
                // they are still PENDING-OUTER (the chain runs before ch4 creates the pawn) ->
                // "TargetStorage does not exist on client yet! Replication race condition!!!" and
                // the payloads discarded. The genuine itself sends these deltas at pkt#84-#118,
                // long after the opens. By now the pawn exists and the components resolved.
                if (ch19Chain != null && !ch19Sent)
                {
                    ch19Sent = true;
                    foreach ((byte[] acBunch, ushort acSeq) in ch19Chain)
                    {
                        SendAckPaced(session, AppearanceChainEmitter.AppearanceChannel, acSeq, acBunch);
                    }
                    Console.Error.WriteLine($"[Sequencer] >> ch19 appearance chain ({ch19Chain.Count} bunches) sent AFTER the spawn route (the r45 race fix: fragA resolves from the bound cache, no asset loads) -> {session.ClientKey}");
                }
                if (ch19Tail != null)
                {
                    foreach ((byte[] tailBunch, ushort tailSeq) in ch19Tail)
                    {
                        SendAckPaced(session, AppearanceChainEmitter.AppearanceChannel, tailSeq, tailBunch);
                    }
                    Console.Error.WriteLine($"[Sequencer] >> ch19 appearance TAIL ({ch19Tail.Count} bunches, chSeq {ch19Tail[0].chSeq}..{ch19Tail[^1].chSeq}) sent AFTER the spawn route -> {session.ClientKey}");
                }

                // ROUND 33->34 (2026-10-22c/2026-10-23b): the player's ch3 CONFIG WINDOWS -
                // the genuine's fully-configured-player data derived from the replay (the
                // user's r33 direction): window A (the quest/objectives: [960 pInit w/
                // exports][961-963 conts][964 final]) + window B (THE CHARACTER PROGRESSION:
                // the design-data map + the purchased skill ranks: [993 pInit w/exports]
                // [994-995 conts][996 final]). ROUND 33 shipped only the FINALS and the
                // client disconnected (the window-final-without-its-window law, the
                // 2026-10-23 run: "ReadContentBlockPayload FAILED" -> back to select);
                // ROUND 34 ships each window COMPLETE with the fixture's true partial
                // flags, and remaps window B's genuine-pawn-guid references to the
                // session's pawn. RIDES BEFORE the storage windows.
                // AOC_SEND_PLAYER_CONFIG 0 = rollback.
                if (GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SEND_PLAYER_CONFIG, true))
                {
                    ushort pcSeq = session.NextReliableChSeq(PlayerConfigEmitter.Channel);
                    // r107: AOC_PS_NAME also rides the wB chain's PlayerState-ref entry (visit 19) -
                    // without it PC.PlayerState stays NULL (zero FGuidReferences PlayerState lines
                    // vs the genuine's resolve pair) and the 3D tag widget defaults to 'player'.
                    List<byte[]> pcBunches = PlayerConfigEmitter.BuildCh3(pcSeq, block.Pawn, block.PlayerController,
                        profile.CharacterName, profile.PsNameWrite ? block.PlayerState : 0);                    for (int pc = 0; pc < pcBunches.Count; pc++)
                    {
                        ushort seq = (ushort)((pcSeq + pc) & 0x3FF);
                        ReliableDelivery.SendReliable(session,
                            pkt => _transport.Send(session.RemoteEndpoint!, pkt),
                            PlayerConfigEmitter.Channel, seq, pcBunches[pc], Environment.TickCount64);
                    }
                    Console.Error.WriteLine($"[Sequencer] >> ch3 player-config windows ({pcBunches.Count} fragments, chSeq {pcSeq}..{(ushort)((pcSeq + pcBunches.Count - 1) & 0x3FF)}, {pcBunches.Sum(b => b.Length)}B, GENERATIVE - G5) sent BEFORE the storage windows -> {session.ClientKey}");
                    // r76b THE W1 FIX + r76c THE OFF-BY-ONE CORRECTION: the config loop never
                    // advanced the session's ch3 counter, so the storage windows' piSeq
                    // (NextReliableChSeq) re-used the config range - the Backpack window arrived
                    // OUTDATED on every pre-r76b run. r76b seeded (pcSeq + COUNT) - but
                    // SeedReliableChSeq takes the LAST USED seq (the spawnRouted flush seeds the
                    // per-channel max), so that seed burned 429: NextReliableChSeq returned 430
                    // and the client PARKED all 35 post-init bunches (r76c run: "Queuing bunch
                    // with unreceived dependency: N / 429" x35 - storage + plains + wrapped never
                    // processed -> no storage RPC -> no action bar/spells). Seed the LAST used.
                    session.SeedReliableChSeq(PlayerConfigEmitter.Channel, (ushort)((pcSeq + pcBunches.Count - 1) & 0x3FF));
                }

                // ROUND 28 (2026-10-21): the ch3 post-init storage windows - THE ACTION-BAR
                // PUSH. The genuine answers the client's post-init requests (the
                // ServerRequestStorageData / the game flow's RequestInitializeCharacter) with
                // three partial windows on the already-open ch3 (chSeq 999-1010, pkts 597-606):
                // the Backpack, Equipment (the equipped items = the action-bar data), and
                // QuestStorage payloads. Rides LATEST - after the ch19 tail - so the components
                // exist first (the Phase D-2 race lesson; the genuine's own timing is post-init).
                // AOC_SEND_PC_POSTINIT 0 = the pre-round-28 behavior (instant rollback).
                if (GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SEND_PC_POSTINIT, true))
                {
                    // r108c WORLD-STATE FIDELITY: AOC_WORLD_STATE_FIDELITY DEFAULT ON (the r108b
                    // LIVE PASS 2026-11-27: world entry stable, error profile = baseline, and the
                    // client CONSUMES the node data - the AoCNodeSummary property-cmd tree registers
                    // 0 -> 11 lines; AOC_WORLD_STATE_FIDELITY=0 restores the sparse baseline).
                    // The request loops did NOT drop (49=49 baseline) - CLOSED as REFUTED: the loop
                    // is a refresh cadence, not an unsatisfied request. _WAR (ch19, pd986 position)
                    // stays DEFAULT OFF: FATAL at r108 (ReadContentBlockPayload FAILED - the 17-bit
                    // record header is content/size-dependent; the crack needs the banked live-trace
                    // dig on sub_4230D50). Sub-flag semantics: _NODES default TRUE under the master.
                    bool worldState = GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_WORLD_STATE_FIDELITY, true);
                    bool wsNodes = worldState && GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_WORLD_STATE_FIDELITY_NODES, true);
                    ushort piSeq = session.NextReliableChSeq(PcPostInitWindowEmitter.Channel);
                    List<byte[]> piBunches = PcPostInitWindowEmitter.Build(block, piSeq, wsNodes);   // G5: windows generative + the r102 law-form trailer; replays DELETED

                    for (int pi = 0; pi < piBunches.Count; pi++)
                    {
                        ushort seq = (ushort)((piSeq + pi) & 0x3FF);
                        ReliableDelivery.SendReliable(session,
                            pkt => _transport.Send(session.RemoteEndpoint!, pkt),
                            PcPostInitWindowEmitter.Channel, seq, piBunches[pi], Environment.TickCount64);
                    }
                    Console.Error.WriteLine($"[Sequencer] >> ch3 post-init storage windows ({piBunches.Count} bunches, chSeq {piSeq}..{(ushort)((piSeq + piBunches.Count - 1) & 0x3FF)}, {piBunches.Sum(b => b.Length)}B total, registry=SPARSE-OMIT + ACTIONBAR LAW-FORM r100/r102 - G5 unconditional, NODES={(wsNodes ? "GENERATIVE r108" : "omit")}) sent after the appearance tail -> {session.ClientKey}");
                    session.SeedReliableChSeq(PcPostInitWindowEmitter.Channel, (ushort)((piSeq + piBunches.Count - 1) & 0x3FF));   // r76b hygiene (r76c: LAST-used semantics)
                }

                // W10 (2026-12-13) THE RACE-REPAINT PROBE (AOC_W10_RACE_RPC <enum byte>, default
                // OFF): one reliable ch3 bunch carrying ServerSetRace (h902, v45 field map) sent
                // AFTER the post-init windows - the position the genuine creator flow uses
                // post-entry. The client-side chain (exec wrapper sub_6C490C0 -> pawn SetRace ->
                // comp SetRace gate {1,2,0}, our pawn logs Role:1 = pass) would set the mirror
                // @0x782/0x783 and repaint from the @0x4E0 preset's map slot -> non-KaeM body.
                // The open question (direction check on a delivered Server* RPC) + the companion
                // AOC_W10_SAI2_DELTA trigger semantics are pre-declared in
                // Debugging/ord4_reader_runbook.md W10 / the run card.
                if (PcPostOpenPropertyEmitter.W10RaceRpc is { } w10Race)
                {
                    ushort raceSeq = session.NextReliableChSeq(PcPostInitWindowEmitter.Channel);
                    byte[] raceBunch = PcPostOpenPropertyEmitter.BuildRaceRpcBunch(profile, raceSeq);
                    ReliableDelivery.SendReliable(session,
                        pkt => _transport.Send(session.RemoteEndpoint!, pkt),
                        PcPostInitWindowEmitter.Channel, raceSeq, raceBunch, Environment.TickCount64);
                    session.SeedReliableChSeq(PcPostInitWindowEmitter.Channel, raceSeq);
                    Console.Error.WriteLine($"[Sequencer] >> W10 ServerSetRace(h902, value={w10Race}) bunch (ch3 chSeq={raceSeq}, {raceBunch.Length}B) sent after the post-init windows -> {session.ClientKey}");
                }

                // ROUND 29 (2026-10-21d) + ROUND 33: the pawn channel's post-init stream - the
                // FOUR plain ch19 bunches the genuine sends around its tail (983 the stat/held-
                // item set, then 67b/5150b/1508b). The live run proved the action bar populates
                // but the spell press blocks client-locally (no activation RPC) - the 5150b
                // delta = the ClientReceiveStoragePayload whose TargetStorage resolves NULL
                // (the r32 smoking gun). AOC_SEND_PAWN_POSTINIT 0 = rollback.
                if (GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SEND_PAWN_POSTINIT, true))
                {
                    // THE chSeq COLLISION FIX (round 29b): the appearance tail's chSeqs are a
                    // PRE-ALLOCATED contiguous range (acSeq + open.Count + idx at BuildChain
                    // time) that never advances the session's ch19 counter - NextReliableChSeq
                    // would return a value INSIDE the tail's range and the two streams
                    // interleave on the wire (the 2026-10-21 23:11 run: the client merged a
                    // mangled 78,235-bit window from the collision). Continue from the tail's
                    // LAST chSeq instead; fall back to the counter only when no tail exists.
                    ushort pdSeq = ch19Tail is { Count: > 0 }
                        ? (ushort)((ch19Tail[^1].chSeq + 1) & 0x3FF)
                        : session.NextReliableChSeq(PawnPostInitDeltaEmitter.Channel);
                    // WORLD-STATE FIDELITY _WAR: FLIPPED DEFAULT TRUE AT r110b (the r110 validation
                    // run 2026-11-29: world entry in the expected state, the client's WarDisplayData
                    // property-cmd family registered = it CONSUMED our law-form records, zero
                    // ReadContentBlockPayload FAILED / BunchIsError / ConnectionLost, profile =
                    // baseline). The law (WriteWarRecords): record = [0][1][SIP N][7-bit handle]
                    // [SIP paramBits][params], N computed - the r108 FATAL was the artifact
                    // 17-bit headers. _WAR=0 restores the no-war-push baseline; master=0 kills all.
                    // r109c GATE FIX (kept): master default-true here, so _WAR reads stand-alone.
                    bool wsWar = GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_WORLD_STATE_FIDELITY, true)
                              && GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_WORLD_STATE_FIDELITY_WAR, true);
                    // r109 TRACE (Bundle A, docs/RUNBOOK-trace-bundle-A.md - CLOSED r110: its two
                    // sessions fed the control-parse proof + the gate fix; the law itself landed
                    // offline): AOC_TRACE_WAR_CONTROL=<path> loads the genuine pd986 record pair from
                    // an EXTERNAL control file and rides it as a plain ch19 bunch BEFORE the
                    // generative pair (the diff-arbitration instrument, kept for future re-use).
                    // Diagnostic-only; a load failure logs and continues (never fatal). Production
                    // embeds zero captured bytes (G5).
                    (byte[] Content, int Bits)? traceControl = null;
                    string tracePath = GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_TRACE_WAR_CONTROL, string.Empty);
                    if (!string.IsNullOrWhiteSpace(tracePath))
                    {
                        if (TraceWarControl.TryLoad(tracePath, out byte[] tcBytes, out int tcBits, out string tcError))
                        {
                            traceControl = (tcBytes, tcBits);
                            Console.Error.WriteLine($"[Sequencer] TRACE WAR-CONTROL loaded: {tcBits}b from {tracePath} -> rides ch19 chSeq {pdSeq} BEFORE the generative pair -> {session.ClientKey}");
                        }
                        else
                        {
                            Console.Error.WriteLine($"[Sequencer] !! TRACE WAR-CONTROL NOT LOADED ({tcError}) - session continues WITHOUT the control bunch -> {session.ClientKey}");
                        }
                    }
                    List<byte[]> pdBunches = PawnPostInitDeltaEmitter.Build(pdSeq, wsWar, traceControl);   // r101 sparse-omit; G5: the replay is DELETED
                    for (int pd = 0; pd < pdBunches.Count; pd++)
                    {
                        ushort seq = (ushort)((pdSeq + pd) & 0x3FF);
                        ReliableDelivery.SendReliable(session,
                            pkt => _transport.Send(session.RemoteEndpoint!, pkt),
                            PawnPostInitDeltaEmitter.Channel, seq, pdBunches[pd], Environment.TickCount64);
                    }
                    Console.Error.WriteLine(pdBunches.Count == 0
                        ? $"[Sequencer] >> ch19 pawn post-init deltas SPARSE-OMIT (r101) - 0 bunches (next ch19 seq would be {pdSeq}) -> {session.ClientKey}"
                        : $"[Sequencer] >> ch19 pawn post-init ({pdBunches.Count} bunches, chSeq {pdSeq}..{(ushort)((pdSeq + pdBunches.Count - 1) & 0x3FF)}, {pdBunches.Sum(b => b.Length)}B, {(wsWar ? "WAR/ORG=GENERATIVE-LAW r110" : "no war push")}{(traceControl != null ? " + CONTROL-REPLAY r109" : "")}) sent after the ch3 windows -> {session.ClientKey}");
                    if (pdBunches.Count > 0)
                    {
                        session.SeedReliableChSeq(PawnPostInitDeltaEmitter.Channel, (ushort)((pdSeq + pdBunches.Count - 1) & 0x3FF));   // r108: keep the ch19 counter past the war bunch
                    }
                }

                // r63 G1a: the ch4 stat-array write (StatArrayWriteEmitter + probe) is
                // DELETED. The route was default-OFF since r36b (its 18-bit header = the
                // RPC-CALL block type -> "ReceivePropertiesForRPC - Mismatch read" fatal)
                // and the stat records now land via the ch77 design channel (proved by the
                // 2026-11-08 calibration run: StatInt32InstRep 9 new + StatFloatArrayInstRep
                // 1 new applied). The ch77 property-record form is the G2 path.

                // r111 GAMEPLAY REPLY G2-2 (docs/archive/PLAN - Gameplay Reply ch77.md, model (b)
                // signed off 2026-11-29): the GENERATIVE ch77 design-actor window - open + OUR
                // export section (six minted components under the minted actor, checksums 0) +
                // partial-final (SNA on the pawn-CDO archetype + A1 + the six component blocks).
                // Every id from GameplayActorRegistry (never the genuine 60|0x6EE87EE4 family);
                // zero captured bits (the r58-r63 replay stays dead + test-oracle-only). Rides
                // AFTER the ch19/ch3 post-init tracks so the pawn route is fully bound first
                // (the Phase D-2 race lesson). GATE FLIPPED DEFAULT ON at r120 (G2-4): the r119
                // LIVE PASS 2026-12-08 (Quick Wit showed a true 2m cooldown = end - clientNow in
                // the ONE-CLOCK domain, zero fatal error families) closed the A/B; kill-switch
                // AOC_CH77_GENERATIVE=0 restores the no-ch77 baseline. Base-seq law: NextReliableChSeq
                // per bunch (WorldStreamingEmitter form).
                if (GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_CH77_GENERATIVE, true))
                {
                    ushort gaSeq = session.NextReliableChSeq(GameplayActorEmitter.Channel);
                    List<byte[]> gaBunches = GameplayActorEmitter.Build(block, gaSeq, profile.ServerId, profile);
                    for (int ga = 0; ga < gaBunches.Count; ga++)
                    {
                        ushort seq = (ushort)((gaSeq + ga) & 0x3FF);
                        ReliableDelivery.SendReliable(session,
                            pkt => _transport.Send(session.RemoteEndpoint!, pkt),
                            GameplayActorEmitter.Channel, seq, gaBunches[ga], Environment.TickCount64);
                    }
                    Console.Error.WriteLine($"[Sequencer] >> ch77 design-actor window GENERATIVE r111f ({gaBunches.Count} bunches, chSeq {gaSeq}..{(ushort)((gaSeq + gaBunches.Count - 1) & 0x3FF)}, {gaBunches.Sum(b => b.Length)}B, ids {block.GameplayActor}..{block.GameplayStatsComponent}|{profile.ServerId}) sent after the post-init tracks -> {session.ClientKey}");
                    session.SeedReliableChSeq(GameplayActorEmitter.Channel, (ushort)((gaSeq + gaBunches.Count - 1) & 0x3FF));

                    // G2-3 r111f: arm the per-cast stat-effect pulse. The window is OPEN and the
                    // StatsComponent is client-registered -> the ServerTriggerAbility detector in
                    // GameServer fires the GameplayStatDeltaEmitter pulse (h6 apply/remove pair)
                    // on this channel from now on. Triple = OUR mint (never the genuine family).
                    var gaStats = GameplayActorRegistry.StatsComponentGuid(block, profile.ServerId);
                    session.Ch77StatsComponent = (gaStats.ObjectId, gaStats.ServerId, gaStats.Randomizer);

                    // G2-3 r111g (Q3): arm the per-cast COOLDOWN REPLY. The 600 AbilityComponent is
                    // client-registered by the closer (r111 live: "AoCAbilityComponent" resolved);
                    // the detector queues a Cooldowns-array ADD per cast + the keepalive drains the
                    // expiry REMOVE. CooldownSynchronized* ride SyncNowSeconds (r111k: the
                    // synchronized-clock domain; see GameplayCooldownReplyEmitter.SyncNowSeconds);
                    // the r111i session epoch is retired.
                    var gaAbility = GameplayActorRegistry.ComponentGuid(block, 4, profile.ServerId);
                    session.Ch77AbilityComponent = (gaAbility.ObjectId, gaAbility.ServerId, gaAbility.Randomizer);

                    // G2-3 r111h (CARRIER LAW, PLAN S2.11): r111g proved the ghost component reads
                    // our window but the bar froze - the action bar binds the CASTING PAWN's
                    // AbilityComponent (client log: "Sent RPC: AoCAbilityComponent
                    // PlayerPawn_C_*.AbilityComponent::ServerTriggerAbility", NetGUID block+6 =
                    // 16777222|60|2084822255-class triple, ch19). Arm it as the PRIMARY carrier;
                    // the ghost stays as the control (dual-fire, either can drive the sweep).
                    session.Ch19PawnAbilityComponent =
                        (block.AbilityComponent, profile.ServerId, SpawnEmitters.RandomHash(block.AbilityComponent));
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
                    long nextSetTimePushMs = 0;   // r118: periodic ClientSetTime deadline (first tick fires one)
                    while (!_cancellationToken.IsCancellationRequested)
                    {
                        try
                        {
                            await Task.Delay(1000, _cancellationToken.Token);
                            if (session.RemoteEndpoint != null)
                            {
                                SendKeepAlive(session);

                                // r118/r119 PERIODIC ClientSetTime (AOC_SETTIME_PUSH_SECONDS): the
                                // genuine re-pushes h260 on ch3 REPEATEDLY. The r119 EXCAVATION of
                                // replay_data.bin recovered ALL EIGHT blocks (pkts 23/5128/8807/
                                // 12400/15994/19587/23179/26773 at bunch bit 252): PERIOD 120.0 s
                                // EXACTLY (now the knob default), sync = world-uptime seconds ~15.06e6
                                // rate 1.0, game = 9.0 x sync + 39,389,244.94 - and the cooldown + ch6
                                // ord23 doubles now ride the SAME SharedWorldClock (one-clock law), so
                                // every push keeps the client's comparator aligned with our windows.
                                // ReliableDelivery handles the ack window; the client dedups by chSeq.
                                {
                                    int stPushSec = PcPostOpenPropertyEmitter.PushIntervalSeconds();
                                    if (stPushSec > 0 && Environment.TickCount64 >= nextSetTimePushMs)
                                    {
                                        nextSetTimePushMs = Environment.TickCount64 + stPushSec * 1000L;
                                        (byte[] stContent, int stBits) = PcPostOpenPropertyEmitter.BuildSetTimeContent();
                                        ushort stSeq = session.NextReliableChSeq(profile.PcChannel);
                                        byte[] stBunch = PcPostOpenPropertyEmitter.BuildDeltaRpcBunch(profile, stSeq, stContent, stBits);
                                        ReliableDelivery.SendReliable(session,
                                            pkt => _transport.Send(session.RemoteEndpoint!, pkt),
                                            profile.PcChannel, stSeq, stBunch, Environment.TickCount64);
                                        Console.Error.WriteLine(
                                            $"[Sequencer] >> ClientSetTime PUSH r119 (ch3 chSeq={stSeq} sync={PcPostOpenPropertyEmitter.LastSetTimeSyncSeconds:F1} every={stPushSec}s) -> {session.ClientKey}");
                                    }
                                }

                                // S1: heal any reliable bunch the client never acked (lost in the
                                // load-time burst). The client dedups by chSeq, so resends are safe.
                                int resends = ReliableDelivery.DrainResends(session,
                                    pkt => _transport.Send(session.RemoteEndpoint!, pkt),
                                    Environment.TickCount64);
                                if (resends > 0)
                                {
                                    Console.Error.WriteLine($"[Sequencer] >> resent {resends} unacked reliable bunch(es) to {session.ClientKey}");
                                }

                                // G2-3 r111h (PLAN Q3/S2.11): drain due Cooldowns expiry REMOVEs on
                                // BOTH carriers (ch19 pawn PRIMARY + ch77 ghost control; one window
                                // NumDeletes=1 + the element id each -> OnPreReplicatedCooldownRemove
                                // completes the client's bar sweep). Same element ids (independent
                                // per-array id spaces), per-carrier chSeqs. 1 Hz tick vs 8.2 s timer:
                                // the <=1 s slop is invisible under the client's own expiry flag.
                                {
                                    var carriers = CooldownCarriers(session);
                                    if (carriers.Count > 0)
                                    {
                                        List<(long, uint)> due = [];
                                        lock (session.Ch77CooldownLock)
                                        {
                                            for (int d = session.Ch77PendingCooldownRemovals.Count - 1; d >= 0; d--)
                                            {
                                                if (session.Ch77PendingCooldownRemovals[d].DueMs <= Environment.TickCount64)
                                                {
                                                    due.Add(session.Ch77PendingCooldownRemovals[d]);
                                                    session.Ch77PendingCooldownRemovals.RemoveAt(d);
                                                }
                                            }
                                        }
                                        foreach ((_, uint elemId) in due)
                                        {
                                            foreach ((var comp, uint ch, string tag) in carriers)
                                            {
                                                ushort cseq = session.NextReliableChSeq(ch);
                                                byte[] removeBunch = GameplayCooldownReplyEmitter.BuildCooldownRemoveBunch(
                                                    comp.ObjectId, comp.ServerId, comp.Randomizer, [elemId], cseq, ch);
                                                ReliableDelivery.SendReliable(session,
                                                    pkt => _transport.Send(session.RemoteEndpoint!, pkt),
                                                    ch, cseq, removeBunch, Environment.TickCount64);
                                                Console.Error.WriteLine(
                                                    $"[Sequencer] >> {tag} cooldown REMOVE GENERATIVE r111n (element={elemId} chSeq={cseq} {removeBunch.Length}B) -> {session.ClientKey}");
                                            }
                                        }
                                    }
                                }
                            }
                        }
                        catch (OperationCanceledException) { break; }
                        catch (Exception ex)
                        {
                            // r111q-live2 HOTFIX (2026-12-04): this used to `break` - a single
                            // transient exception (e.g. a transport hiccup during the cooldown
                            // REMOVE drain) PERMANENTLY killed the keepalive loop; the client then
                            // timed out to character select (observed live). The loop must survive:
                            // log and continue, cancellation remains the only exit.
                            await Console.Error.WriteLineAsync($"[Sequencer] !! post-spawn keepalive tick failed (continuing): {ex}");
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
        // THE PROVENANCE METRIC (2026-10-20i): the generated-vs-captured bit ratio over
        // everything this session's spawn route emitted (the probe-copy sites tag
        // captured; the writer-built emitters tag generated; untagged = a metric bug).
        Console.Error.WriteLine(EmissionProvenance.Summary());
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

        // r135b2: the client's ServerRequestStorageData ARRIVES MID SPAWN ROUTE (live 2026-12-18/19
        // x2 - the 171-bit ch19 bunch lands before this point), so the latched request is answered
        // HERE: the first seam after the ch19 appearance tail + post-init track consumed the
        // reliable counter (ours rides chSeq 94 live; the capture's answer rode 985, right after its
        // 971 push). No-op unless HandleGameData latched StorageRequestSeen.
        _server.TrySendStorageReply(session, "bootstrap-complete");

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
            if (!session.SulvAckMarkerPrinted)   // r122 M4 one-shot marker (funcId 0x0aa846e9 live check)
            {
                session.SulvAckMarkerPrinted = true;
                Console.Error.WriteLine($"[ACK] SULV first ClientAckUpdateLevelVisibility SENT (pkg={ack.PackageName} chSeq={chSeq}) - M4 check: no ReadContentBlockPayload/Close after this = funcId ACCEPT -> {session.ClientKey}");
            }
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
    private static List<(byte[] Bunch, uint Channel, ushort ChSeq, string Label)> SpawnRoutedBunches(PlayerPawnSequence sequence, SpawnProfile profile)
    {
        bool includeName = GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SPAWN_MINIMAL, false);
        ushort pc = (ushort)(profile.PcChSequence & 0x3FF);
        List<(byte[] Bunch, uint Channel, ushort ChSeq, string Label)> routed =
        [
            (sequence.PcSpawn, profile.PcChannel, pc, "PC open (partial-initial)"),
            (sequence.PcSpawnFinal, profile.PcChannel, (ushort)((pc + 1) & 0x3FF), "PC open final"),
        ];
        // r46: the PAWN-ARCHETYPE WARM-UP rides BETWEEN the PC open and the first ch4
        // bunch - it pre-loads the pawn package (retry-on-retransmission) so the ch4 open's
        // own eager pair resolves from the bound cache instead of racing the residency (the
        // r46 run: ch4-first lost the race 3x once ch19 stopped pre-triggering the load).
        int possOffset = 2;
        if (GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SEND_ARCHETYPE_WARMUP, true))
        {
            ushort warmSeq = (ushort)((pc + 2) & 0x3FF);
            byte[] warmBunch = PcV3BlockGenerator.BuildExportsOnlyBunch(
                profile.PcChannel, warmSeq, SpawnEmitters.BuildPawnArchetypeWarmupEntries());
            routed.Insert(2, (warmBunch, profile.PcChannel, warmSeq, "Pawn-archetype warm-up exports"));
            possOffset = 3;
            Console.Error.WriteLine($"[Sequencer] >> pawn-archetype warm-up bunch (ch3 chSeq={warmSeq}, {warmBunch.Length}B) inserted before the ch4 pawn bunches -> the r46 residency-race fix");
        }
        for (int i = 0; i < sequence.PawnSpawnBunches.Count; i++)
        {
            routed.Add((sequence.PawnSpawnBunches[i], 4, (ushort)((pc + i) & 0x3FF), $"Pawn frag{(char)('A' + i)}"));
        }
        routed.Add((sequence.PlayerStateSpawn, 5, pc, "PlayerState open (partial-initial)"));
        routed.Add((sequence.PlayerStateFinal, 5, (ushort)((pc + 1) & 0x3FF), "PlayerState open final"));
        routed.Add((sequence.Possession, profile.PcChannel, (ushort)((pc + possOffset) & 0x3FF), "Possession"));
        // r50: the NameUpdate is GATED AGAIN (AOC_SPAWN_MINIMAL) - the r49 always-route
        // FATAL'd the connection: the bunch's payload = the pre-content-block "property
        // command" form, and the client parses EVERY bunch on an open actor channel as a
        // content-block stream -> the payload desynced into a garbage guid read ->
        // "ReadContentBlockHeader FAILED" -> ConnectionLost (the r50 log, ch3 seq 885).
        // The r24-era "live-safe" note was wrong for the current channel state. The pawn
        // tag needs the name delivered as a proper content-block record (the Phase-A root
        // blob's Name property or the ch114 property-record form) - NOT this bunch.
        if (includeName)
        {
            routed.Add((sequence.NameUpdate, profile.PcChannel, (ushort)((pc + possOffset + 1) & 0x3FF), "NameUpdate"));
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
    /// Resolve the session's selected character from the store (token-matched selection,
    /// else the latest selection). Returns null when no store/selection/character is
    /// available - callers apply their own defaults. Shared by the name and the RUNG-3
    /// appearance json.
    /// </summary>
    private Character? ResolveSelectedCharacter(ClientSession session)
    {
        if (_store == null)
        {
            Console.Error.WriteLine("[Sequencer] >> ResolveSelectedCharacter: no store; defaulting to StevenSharif");
            return null;
        }

        Character? character = null;
        bool byToken = false;

        // Round 36: the token -> character linkage = the XClientEmulator's in-memory Play
        // map (the Selections table retired). The fallback = the latest-played character
        // (Characters.LastPlayedMs).
        if (_xClient != null && !string.IsNullOrEmpty(session.Token) && _xClient.TryGetCharacterIdByToken(session.Token, out string? tokenCharId))
        {
            character = _store.GetCharacter(tokenCharId);
            byToken = character != null;
        }

        if (character == null)
        {
            Character? latest = _store.GetLatestPlayedCharacter();
            if (latest != null)
            {
                Console.Error.WriteLine($"[Sequencer] >> ResolveSelectedCharacter: token='{session.Token}' did not resolve via the Play-token map; falling back to the latest-played character (name={latest.Name})");
            }
            character = latest;
        }

        if (character == null)
        {
            Console.Error.WriteLine("[Sequencer] >> ResolveSelectedCharacter: no played character at all; defaulting to StevenSharif");
            return null;
        }

        // Round 38: the LastPlayedMs stamp happens at the PlayRequest receipt (the
        // XClient's Play flow), NOT here - the resolver only reads.
        Console.Error.WriteLine($"[Sequencer] >> ResolveSelectedCharacter: token='{session.Token}' byToken={byToken} charId={character.CharacterId} -> name={character.Name}");
        return character;
    }

    /// <summary>G2-3 r111h (PLAN S2.11 carrier law): the armed Cooldowns carriers, PRIMARY first -
    /// the ch19 casting pawn's AbilityComponent, then the ch77 design-actor control. Same triple
    /// list shape the GameServer detector uses; empty = no reply armed (gate off).</summary>
    internal static List<((ulong ObjectId, uint ServerId, uint Randomizer) Comp, uint Ch, string Tag)>
        CooldownCarriers(ClientSession session)
    {
        var carriers = new List<((ulong ObjectId, uint ServerId, uint Randomizer) Comp, uint Ch, string Tag)>(2);
        if (session.Ch19PawnAbilityComponent is { } pa)
        {
            carriers.Add((pa, GameplayCooldownReplyEmitter.PawnChannel, "ch19"));
        }
        if (session.Ch77AbilityComponent is { } ga)
        {
            carriers.Add((ga, GameplayCooldownReplyEmitter.Channel, "ch77"));
        }
        return carriers;
    }

    /// <summary>
    /// Cancel the MapLoaded polling task and release resources.
    /// </summary>
    public void Dispose() => _cancellationToken.Cancel();
}
