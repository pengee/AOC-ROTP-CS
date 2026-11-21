using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replication;
using Aoc.GameServer.Replay;
using Aoc.GameServer.World;
using Aoc.GameServer.Wire;
using Aoc.GameServer.Net;
using Aoc.Store;
using Aoc.Services.XClient;
// ReSharper disable InconsistentNaming
// ReSharper disable IdentifierTypo

namespace Aoc.GameServer
{
    public enum CommandLineArgs : byte
    {
        SPAWN_REPLAY,
        AOC_SPAWN_REPLAY_MAX_PACKETS,
        AOC_SPAWN_V3_JSON,
        AOC_SPAWN_V3_DUMP,
        AOC_SPAWN_V3_DUMP_FILE,
        AOC_SPAWN_V3_SPAWN_FILE,
        AOC_SPAWN_V3_DIFF_REPLAY,
        AOC_SPAWN_V3_REPLAY_FILE,
        AOC_DECODE_REPLAY,
        AOC_DUMP_CS,
        AOC_RPC_HUNT,
        AOC_CIC_PACE_MS,
        AOC_CIC_HANDLE,
        AOC_CIC_MAXHANDLE,
        AOC_CIC_SWEEP,
        AOC_CIC_ENVELOPE,
        AOC_CIC_WRAP,
        AOC_SPAWN_BUNCH_KINDS,
        AOC_SPAWN_BUNCH_KINDS_CPP_DECODED,
        AOC_SPAWN_NPC,
        AOC_SEND_SULV_ACK,
        AOC_SEND_WORLD_STREAMING,
        AOC_SPAWN_MINIMAL,
        AOC_SEND_NETGUID_ASSIGN,
        AOC_SEND_ACK_GOODMOVE,
        AOC_SEND_TERRAIN,
        AOC_SEND_PAWN_APPEARANCE,
        // r63 G1a: AOC_SEND_APPEARANCE_GENUINE removed (the v31/v32 trace probe +
        // AppearanceGenuinePayloadProbe - superseded by the appearance chain).
        AOC_SEND_APPEARANCE_CHAIN,
        AOC_SEND_PC_INIT_CHAIN,
        AOC_SEND_PS_LINK,
        AOC_SEND_PC_ROOT_STATE,
        AOC_SEND_PC_LOGIN_RESPONSES,
        AOC_SYNTH_MORPH,
        AOC_SEND_GAMESTATE_CHAIN,
        AOC_PATCH_CHAR_NAME,
        AOC_APPEARANCE_FROM_STORE,
        AOC_SEND_PC_POSTINIT,
        AOC_SEND_PAWN_POSTINIT,
        AOC_SEND_PLAYER_CONFIG,
        // r70 (2026-11-09): G4 window-B generative XPTracker block (v55 capture ordinals;
        // LevelingComponentEmitter). OFF = the captured block replay; ON = sparse generative.
        AOC_WINDOW_B_GENERATIVE,
        AOC_PC_ROOTS_GENERATIVE,
        AOC_SEND_H69_STATUS,
        AOC_STORAGE_GENERATIVE,
        // r82 (2026-11-11) / r84 FLIP: P6-a - the ch19 PAWN-channel Backpack + QuestStorage windows
        // (tail chSeq 959/967, pawn-space h108) generative, reusing the P4a FItemStorageData grid,
        // minted trio. DEFAULT ON (r84, component-wise live proof: r82 run proved generative
        // W1/W3 parse CLEAN (13,338/18,694, zero errors on them); W2 verbatim = the bytes proven every
        // prior session; the r84 CONFIRMATION RUN is pending). Equipment (962) stays verbatim inside the ON path until P6-b
        // (content-shaped length - the zero-fill Mismatch-reads; see StoragePayloadEmitter notes).
        AOC_STORAGE_CH19_GENERATIVE,
        // r86 (2026-11-12): P6-c TRIAGE - drop the ch19 972-983 component chunk (82,444b captured,
        // the last tail replay) entirely. The offline walk of the capture is unresolved (the IDA
        // content-block iterator proves an actor-tagged block TERMINATES the stream - our reader
        // mis-frames this window at several points), so the scope question "what does this window
        // deliver beyond ch4's spawn state + the ch77 stats + the pawn deltas" is answered LIVE:
        // the r74 h69 playbook. OFF = today's behavior (verbatim replay). ON = zero bunches for
        // 972-983; everything else (open, storage windows, 971, pawn deltas) unchanged.
        AOC_DROP_CH19_COMPONENTS,
        // r89 (2026-11-13) / r90 (2026-11-14): P6-c increment 1 - GENERATIVE StatsComponent block
        // inside the ch19 972-983 component window (StatsStreamEmitter + BaseCharacterStatOps).
        // r89's sparse-h3 model FAILED live (client parsed cleanly, zero stats applied - the r89
        // client trace proved the true fast-array grammar: 129-bit header + 128-bit ops; the h5/h6
        // float scopes are what the stat system renders). r90 emits the COMPLETE default-character
        // op tables {h3,h5,h6,h10} = a bit-exact re-encode of the capture's 57,706-bit block.
        // OFF = verbatim replay; ON = the window rebuilt (captured pInit + eight verbatim blocks
        // kept; block replaced at merged bits [23,038..80,744), re-fragmented to the same 12).
        // r90b (2026-11-15): LIVE-PROVEN (stats bar populated, Quick Wit usable, movement normal,
        // error profile = baseline; client read NumChanged 335/96/11 + its own StatFloatArrayInstRep
        // deserializer consumed our writes) -> DEFAULT ON. Rollback = AOC_CH19_STATS_GENERATIVE 0.
        AOC_CH19_STATS_GENERATIVE,
        // r91 (2026-11-15): P6-c increment 2a - GENERATIVE CombatInfo component block inside the
        // ch19 972-983 window (ComponentChainEmitter: stably-named header + walk chain
        // [flag 0][SIP 5][bool false][SIP 0], the r91 offline-unique solve - visit 5; the
        // phantom '10' was the offline SIP double-shift, see the round-91 STATUS note).
        // Same-size bit-exact swap of the 157-bit captured block (captured 10341542 ->
        // block.CombatComponent, the minted id the ch4 pawn opens already register). Shares the
        // stats window's rebuild + 12-bunch split; independent of AOC_CH19_STATS_GENERATIVE. DEFAULT ON since r94b (batch live-proven); 0 = verbatim rollback.
        AOC_CH19_COMBAT_GENERATIVE,
        // r92 (2026-11-15): P6-c increment 2b - GENERATIVE ResourceStorage component block inside
        // the ch19 972-983 window (ComponentChainEmitter: dynamic-sub-object header [bind-contract
        // object 10341556|60|1860730596 + the client's deterministic class guid via
        // ResourceStorageBind.ClassGuid()] + walk chain [flag 0][SIP 3][5-bit 0b01011][SIP 0],
        // the r92 offline-unique solve). Same-size bit-exact swap (291 bits); composes with the
        // stats/combat swaps. DEFAULT ON since r94b (2026-11-15 batch run LIVE-PROVEN: ch19 apply archive Completed at 78,235 bits, error profile = baseline); 0 = verbatim rollback.
        AOC_CH19_RESOURCE_GENERATIVE,
        // r93 (2026-11-15): P6-c increment 2c - GENERATIVE pawn ROOT-CHAIN block inside the
        // ch19 972-983 window (ComponentChainEmitter.WritePawnRootBlock: the window's FIRST
        // content block, [1][1] actor-root header + walk chain
        // [flag 0][SIP 1][52-bit AActor constant 0x4210600000000][SIP 18][pawn triple]
        // [SIP 21][PlayerState triple][SIP 22][PlayerController triple][SIP 0] - the r52
        // structure re-derived bit-exactly offline, 477/477 bits consumed; the 52-bit value
        // has five one-bits, no session-dependent content). The three references are exactly
        // what ApplyGuidRemaps rewrites to the minted block.Pawn/PlayerState/PlayerController,
        // so the swap is same-size and BIT-EXACT (495 bits). DEFAULT ON since r94b (2026-11-15 batch run LIVE-PROVEN: ch19 apply archive Completed at 78,235 bits, error profile = baseline); 0 = verbatim rollback.
        AOC_CH19_ROOT_GENERATIVE,
        // r94 (2026-11-15): P6-c increment 2d - GENERATIVE AlignmentComponent block inside the
        // ch19 972-983 window (ComponentChainEmitter.WriteAlignmentBlock: stably-named header
        // + walk chain visit 4 = a TMap delta [u32 added=4] + 4 x [design key 64][u32 flag 1]
        // [FGuid 128] + [u32 removed=0]; the r94 solver: keys at value bits 32/256/480/704 =
        // exact stride 224, 32+4x224+32+8 terminates the 977-bit payload EXACTLY). The default
        // character's four alignment instances = a named constant table (the r90 BaseCharacterStat
        // Ops pattern; keys = the session-independent 0x5429E4xx design family per the r60/r89
        // record law). Same-size bit-exact swap (1,124 bits). DEFAULT ON since r94b (2026-11-15 batch run LIVE-PROVEN: ch19 apply archive Completed at 78,235 bits, error profile = baseline); 0 = verbatim rollback.
        AOC_CH19_ALIGNMENT_GENERATIVE,
        // r95 (2026-11-15): P6-c increment 3a - GENERATIVE pInit export head (window bits
        // [0..4,209)) of the ch19 972-983 component window (ComponentChainEmitter.WritePInitExportHead:
        // the 8 recursive export entries re-encoded through PackageMapExporter - the ch4-proven
        // writer of this grammar, IDA sub_42740F0; entry 7 = the two-level class registration
        // ResourceStorageComponent -> /Script/GameSystemsPlugin under the client's deterministic
        // path-mint guids). Component entries carry the MINTED triples (sid 60 + RandomHash),
        // OwnerInfo its static triple - exactly the bytes ApplyGuidRemaps produces for the replay,
        // so the swap is same-size and BIT-EXACT (4,209 bits). DEFAULT ON since r95b (2026-11-15 batch run LIVE-PROVEN: ch19 apply archive Completed at 78,235 bits, error profile = baseline); 0 = verbatim rollback.
        AOC_CH19_PINIT_GENERATIVE,
        // r97 (2026-11-15): P6-c increment 3c - GENERATIVE OwnerInfo block (window bits
        // [80,744..81,357)) of the ch19 972-983 component window (ComponentChainEmitter.WriteOwnerInfoBlock:
        // stably header on the STATIC triple + walk chain visits 63/65/66 = the two weapon-skill-line
        // records (design id 0x5429E6F8; packed name "Weapon_1H_Scepter") + ResourceContainers
        // carrying the bind-contract storage triple. Leaf table + exact field widths from the v81b
        // walk capture (r96: terminators at 458/466 = payload end EXACT). Same-size bit-exact swap
        // (613 bits). FLIPPED DEFAULT ON at r97b (live-proven 2026-11-16 batch run); 0 = verbatim rollback.
        AOC_CH19_OWNER_GENERATIVE,
        // r97 (2026-11-15): P6-c increment 3c - GENERATIVE Character Appearance block (window bits
        // [81,357..82,153)) (ComponentChainEmitter.WriteAppearanceBlock: stably header on the MINTED
        // block.Appearance + walk chain visit 3 = AppearanceIDs fast-array: delta header (SIP 2, 0, 1)
        // + four 152-bit records [shared table key 64][X 32][design id 0x5429E5xx 32][3 x u8] + SIP 0
        // at the payload end EXACT; v81b elements @33/185/337/489, CNT chain 2..4). Same-size
        // bit-exact swap (796 bits). FLIPPED DEFAULT ON at r97b (live-proven 2026-11-16); 0 = verbatim rollback.
        AOC_CH19_APPEARANCE_GENERATIVE,
        // r97 (2026-11-15): P6-c increment 3e - GENERATIVE AbilityComponent block (window bits
        // [9,000..23,038), 14,038 bits) (ComponentChainEmitter.WriteAbilityBlock: stably header on
        // the MINTED block.AbilityComponent + the KnownAbilities delta walk = [S3][NON-MINIMAL
        // SIP(28) 0x39 0x00] + counts 1..57 each followed by its design id (57 entries) + S0 +
        // [S6][u16 58] + [S1][root design id] + 58 tagged groups (group tag 0x198CB7F1DD552CB7 +
        // nine-bit flag 1; groups 1..57 carry a design id) + S0 S0. ALL 235 count reads + 231 leaf
        // positions v81b-anchored; the model reproduces the payload with ZERO bit diff (r97 offline).
        // Same-size bit-exact swap. FLIPPED DEFAULT ON at r97b (live-proven 2026-11-16); 0 = verbatim rollback.
        AOC_CH19_ABILITY_GENERATIVE,
        // r97 (2026-11-15): P6-c increment 3d - GENERATIVE BaseCharacterInfo block (window bits
        // [5,828..8,843), 3,015 bits) (ComponentChainEmitter.WriteBaseCharBlock: stably header on
        // the MINTED block.BaseCharacterInfo + walk chain Frames(12)=60 / bIsPhasedOut(19) /
        // bClientIsReadyToPhaseIn(20) / bHasBeenPossessed(22) / bShouldSendOrgsAtWarWithToast(25) /
        // WorldAttunements(58): struct head [u16 1][S1][u16 1][S1][u8 1] + three nested SIP(0)
        // terminators + the 2,703-bit attunement state blob (sparse one-bit index table; native
        // struct semantics stay an open doc item). ZERO bit diff vs the capture payload (r97
        // offline). Same-size bit-exact swap. FLIPPED DEFAULT ON at r97b (live-proven 2026-11-16); 0 = verbatim rollback.
        AOC_CH19_BASECHAR_GENERATIVE,
        // r98/r99 (2026-11-16): P5 ch6 GameState join-window generative (G4). The captured window
        // is the r23 begin-play blob (GameStateChainRegionProbe, 127,314b). Generative path =
        // PackageMapExporter export trio (bit-identical head) + the pinned SNA (actor
        // 4608|60|1860730596 + archetype 0x72516BAC9471F0E3 + level 0xE42F6AFE6AC5E219 + zero
        // transform) + an ActorRootRepLayout walk chain (GameStateRootBlockEmitter). The r98
        // SPARSE twin LOST the live A/B (world entered BROKEN - content drives activation, not
        // completion). r99 adds the ENGINE-STATE HEAD (v81b-anchored wire ordinals 1..30:
        // AuthServerID/RemoteRole/Role/GameMode-ref/bReplicatedHasBegunPlay/world-clock/scalars,
        // round-trip proven bit-exact through bit 360); the registry / war / quest containers
        // stay omitted (per-session world state). FLIPPED DEFAULT ON at r99b (the r99 live run
        // PASSED 2026-11-17: ch6 Completed at 774 bits, world alive - environment/mesh/UI intact);
        // 0 = verbatim replay rollback.
        AOC_GAMESTATE_GENERATIVE,
        // r100 (2026-11-18): P4b - SPARSE-OMIT the ch3 post-init registry continuation
        // (17 plains 68,535b + 2 wrapped windows 36,610b = 105,145 captured bits). The v81c
        // live decode names all 21 content blocks as S->C RPC DISPLAY pushes -
        // ClientReceiveSiegeSummary x38, ClientReceiveNodeSummary x5, ClientUpdateGroup,
        // ClientReceiveActionbarSlotPayload, ClientReceiveStoragePayload,
        // RequestRegisterWithEACServer (Debugging/output/v81c_ch3_registry_tables.md) -
        // per-session world state a fresh character has none of (ch6 containers precedent).
        // OFF (default) = the captured continuation ships; ON = only the generative storage
        // trio remains post-init. Live A/B owed (docs/RUNBOOK-batch-r100.md); flip = r100b.
        AOC_CH3_REGISTRY_GENERATIVE,
        // r101 (2026-11-18): P3 - SPARSE-OMIT the pawn channel's three post-init deltas
        // (ch19 984/985/986 = 6,725 captured bits). v81c decode: 984 = ReliableClientMoveResponsePacked
        // (pre-r29 sessions ran without it); 985 = BYTE-EXACT DUPLICATE of the ch19-tail 971
        // storage push (zero byte diff vs AppearanceChainTailProbe - that content has been
        // generative since r85, so omitting re-ships nothing); 986 = ClientReceiveRequestedActiveWars +
        // ClientReceiveOrgWarStats war display (the P4b law). OFF (default) = the replay;
        // ON = zero delta bunches. Batched A/B with r100; flip = r101b.
        AOC_PAWN_DELTAS_GENERATIVE,
        // r105 (2026-11-20): G3c - the GENERATIVE ch19 region-955 structural wrapper (the SNA +
        // the 8 small blocks - the last captured emission on the live path; law:
        // G3cWrapperLawTests + Debugging/output/v81b_walk_table_ch19_region.md). OFF (default)
        // = the probe replay + splices; ON = Ch19WrapperEmitter end-to-end, zero probe bytes.
        // Live A/B = docs/RUNBOOK-batch-r105.md; flip = r105b.
        AOC_CH19_WRAPPER_GENERATIVE,
        // r63 G1a: AOC_SEND_STAT_ARRAY / AOC_STAT_HANDLE removed (the r36b dead route -
        // the RPC-CALL header fatal; stats land via ch77, see the 2026-11-08 calibration).
        AOC_BIND_RESOURCE_STORAGE,
        AOC_RESOURCE_CLASS_GUID,
        AOC_SEND_ARCHETYPE_WARMUP,
        AOC_SEND_ABILITY_REPLY
    }
    
    /// <summary>
    /// Composition root for the live game server. Owns the NetGuidAllocator, Net.GameServer,
    /// UdpGameTransport, NativeConnectSequencer, WorldClock, EventBus, ActorRegistry,
    /// VisibilityManager, and BroadcastManager. Starts/stops the 20 Hz replication tick.
    /// </summary>
    public sealed class GameServerHost : IDisposable
    {
        // The UDP port the game server is listening on (7229 by default).
        public int Port => _transport.Port;
    
        // Shared NetGUID allocator for player blocks.
        private readonly NetGuidAllocator _alloc = new();
        // Core NMT game server handler (handshake + packet dispatch).
        // UDP transport on port 7229 for StatelessConnect and game packets.
        private readonly UdpGameTransport _transport;
        // Sequencer that allocates player NetGUIDs and builds spawn bunches.
        private readonly NativeConnectSequencer _sequencer;
        // World clock for simulated time (GameTimeScalar from config).
        private readonly WorldClock _clock = new();
        // Event bus for world events (tick, map change, etc.).
        private readonly EventBus _bus = new();
        // Registry of all actors in the current world.
        private readonly ActorRegistry _registry;
        // Visibility manager — currently flat all-see-all.
        private readonly VisibilityManager _visibility = new();
        // Broadcast manager fans spawn/delta/destroy/movement to clients at 20 Hz.
        private readonly BroadcastManager _broadcast;
        // Per-client actor-channel allocator used by the real emitter (Phase 6a spine).
        private readonly ChannelAllocator _channelAllocator = new();
        // Timer for the 20 Hz replication tick.
        private Timer? _replicationTick;
        // True once Start() has been called.
        private bool _started;

        /// <summary>
        /// Create a GameServerHost with optional config and store.
        /// </summary>
        /// <param name="config">Game server configuration (default ports, time scale, etc.).</param>
        /// <param name="store">Persistent character store for spawn data.</param>
        public GameServerHost(GameServerConfig? config = null, IEmulatorStore? store = null, XClientEmulator? xclient = null)
        {
            // THE BUILD STAMP (r46): the stale-host law has bitten three times (r43/r46) -
            // a live run against a pre-change binary wastes a whole user round. This line is
            // THE version check: it must name the round the code was built from. If the
            // stamp does not match the current round, STOP and rebuild before testing.
            Console.WriteLine("[HOST] BUILD STAMP: r105b (G3c CLOSED - the generative ch19 region wrapper is LIVE-PROVEN and DEFAULT ON; default-path emitted-captured = ZERO. AOC_CH19_WRAPPER_GENERATIVE=0 = the r104d replay). Round history: docs/STATUS.md - do NOT append here again; keep this line short.)");
            foreach (CommandLineArgs commandLineArg in Enum.GetValues<CommandLineArgs>())
            {
                string argValue = GetCommandLineArg(commandLineArg, string.Empty);

                if (string.IsNullOrEmpty(argValue)) { continue; }

                Console.WriteLine($"[HOST] {commandLineArg} -> {argValue}");
            }
            
            var server = new Net.GameServer(config ?? new GameServerConfig());
            _transport = new UdpGameTransport(server);
            _sequencer = new NativeConnectSequencer(server, _alloc, _transport, store, xclient);
            _registry = new ActorRegistry(_bus, _clock);
            _broadcast = new BroadcastManager(_bus, _registry, _visibility,
                new RealPacketEmitter(_transport, key => server.Sessions.FirstOrDefault(s => s.ClientKey == key), _alloc, SchemaRegistry.Instance, _channelAllocator),
                SchemaRegistry.Instance);
            _broadcast.InstallSubscriptions();
            SchemaRegistry.Instance.LoadAll();
            SeedProofOfLoopNpc();
        
            // NMT control-channel replies / keep-alive are pushed via this callback
            // (the server is otherwise a pure request/response handler).
            server.SendPacket = (cs, bytes) =>
            {
                if (cs.RemoteEndpoint != null)
                {
                    _transport.Send(cs.RemoteEndpoint, bytes);
                }
            };
            
            _sequencer.WireHandshake();
            
            // ── SPAWN_REPLAY: arm the full captured-stream replay path ──
            // Loaded ONCE here (before any client connects) because the handshake
            // cookie must carry the captured initial_seq (StatelessConnect patches
            // cookie[0:2] → InReliableBase=1977). The replay stream then carries the
            // captured NetGUID registration context our synthetic path lacks.
            // Synthetic path stays the default; this is purely additive and gated.

            bool spawnReplay = GetCommandLineArg(CommandLineArgs.SPAWN_REPLAY, false);
        
            if (spawnReplay)
            {
                ReplayData? replay = TryLoadReplay();
                if (replay != null)
                {
                    server.ReplayInitialSeqOverride = replay.InitialSeq;
                    _sequencer.ReplayData = replay;
                    Console.Error.WriteLine($"[Host] SPAWN_REPLAY armed: {replay.LoadedPacketCount} packets, initial_seq={replay.InitialSeq} (InReliableBase={replay.InitialSeq & 0xFFF})");

                    // AOC_DECODE_REPLAY=1: decode the entire loaded replay into a resolved-name
                    // transcript (Debugging/output/replay_full.json) in the background, so live
                    // replay runs self-document. A full decode is ~3.5 min, so it runs off the
                    // startup path and just logs when finished.
                    if (GetCommandLineArg(CommandLineArgs.AOC_DECODE_REPLAY, false))
                    {
                        _ = Task.Run(() =>
                        {
                            try
                            {
                                ReplayJsonEmitter emitter = new ReplayJsonEmitter();
                                new FullReplayReader().Run(replay!, emitter);
                                Console.Error.WriteLine($"[Host] AOC_DECODE_REPLAY: wrote transcript ({emitter.ChannelCount} channels) to Debugging/output/replay_full.json");
                            }
                            catch (Exception ex)
                            {
                                Console.Error.WriteLine($"[Host] AOC_DECODE_REPLAY failed: {ex.Message}");
                            }
                        });
                    }
                }
                else
                {
                    Console.Error.WriteLine("[Host] SPAWN_REPLAY set but replay_data.bin could not be loaded — falling back to synthetic spawn");
                }
            }

            // Register clients with the broadcast manager only once the world is
            // ready (after the player spawn is delivered), so property/movement
            // deltas fan out after LoadMap — not before. Spawn bunches are delivered
            // directly by the sequencer; OnClientWorldReady fires at that point.
            _sequencer.OnClientWorldReady += cs => _broadcast.AddClient(cs.ClientKey);
        }

        /// <summary>
        /// Phase 6a proof-of-loop: seed one NPC into the world (opt-in via AOC_SPAWN_NPC=1) so the
        /// 20 Hz tick emits it to every connecting client through the real emitter. The NPC reuses the
        /// known-good PlayerPawn archetype/class path so the real client reliably renders it; 6e swaps
        /// in real creature classes from the SDK dump. Registry.Spawn fires ActorSpawned → BroadcastManager
        /// → VisibilityManager, so the next tick opens the actor channel on the client.
        /// </summary>
        private void SeedProofOfLoopNpc()
        {
            if (!GetCommandLineArg(CommandLineArgs.AOC_SPAWN_NPC, false)) { return; }

            ulong npcGuid = _alloc.AllocateNpcGuid();
            SimulationActor npc = new SimulationActor
            {
                NetGuid = npcGuid,
                Type = ActorType.NPC,
                OwnerClientKey = "",
            };

            ActorRuntime rt = npc.Runtime;
            rt.ActorNetGuid = npcGuid;
            rt.ActorServerId = 60;
            rt.ActorRandomizer = SpawnEmitters.RandomHash(npcGuid);
            rt.ArchetypeNetGuid = SpawnEmitters.PawnArchetypeObj;
            rt.ArchetypeServerId = 60;
            rt.ArchetypeRandomizer = SpawnEmitters.RandomHash(SpawnEmitters.PawnArchetypeObj);
            rt.LevelNetGuid = SpawnEmitters.PcLevelObj;
            rt.LevelServerId = 60;
            rt.LevelRandomizer = SpawnEmitters.RandomHash(SpawnEmitters.PcLevelObj);
            rt.SerializeLocation = true;
            rt.QuantizeLocation = true;
            // Fixed 6a spawn point = the Phase 5 fixture ground truth (see
            // SpawnEmitters.ProofOfLoop*), so the emitter decode-back test asserts the
            // exact location the real client must render in M7.
            rt.LocationScaledX = SpawnEmitters.ProofOfLoopScaledX;
            rt.LocationScaledY = SpawnEmitters.ProofOfLoopScaledY;
            rt.LocationScaledZ = SpawnEmitters.ProofOfLoopScaledZ;
            rt.LocationMaxBits = SpawnEmitters.ProofOfLoopLocationMaxBits;

            _registry.Spawn(npc);
        }

        /// <summary>
        /// Locate + load replay_data.bin. Resolution order:
        ///   SPAWN_REPLAY_FILE (explicit path) → Resources\replay_data.bin under
        ///   AppContext.BaseDirectory (matches the captured_*.bin fixture convention)
        ///   → replay_data.bin in the current directory.
        /// </summary>
        private static ReplayData? TryLoadReplay()
        {
            string? explicitPath = null;
            string[] candidates = explicitPath is { Length: > 0 }
                ? [explicitPath]
                : [
                    Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin"),
                    Path.Combine(Directory.GetCurrentDirectory(), "replay_data.bin"),
                ];

            foreach (string candidate in candidates)
            {
                if (!File.Exists(candidate))
                {
                    Console.WriteLine($"{candidate} MISSING");
                    continue;
                }
                ReplayData? replay = ReplayData.TryLoad(candidate);
                if (replay != null) { return replay; }
            }

            return null;
        }
    
        /// <summary>
        /// Start the game server: begin listening on UDP and start the 20 Hz replication tick.
        /// Idempotent — calling multiple times has no effect.
        /// </summary>
        public void Start()
        {
            if (_started) return;
        
            _started = true;
            _transport.Start();
        
            // Replication tick at the configured cadence (default 20 Hz).
            TickConfig tick = new TickConfig();
            int intervalMs = (int) (1_000_000 / tick.ReplicationHz / 1000);
            _replicationTick = new Timer(_ => _broadcast.Tick(), null, 0, intervalMs);
        }

        /// <summary>
        /// Stop the game server: dispose the replication tick timer, dispose the sequencer, and stop UDP transport.
        /// </summary>
        public void Stop()
        {
            _replicationTick?.Dispose();
            _replicationTick = null;
            _sequencer.Dispose();
        
            if (!_started) { return; }
        
            _transport.Stop();
            _started = false;
        }

        /// <summary>Disposes resources by calling Stop(). Implements IDisposable.</summary>
        public void Dispose() => Stop();
        
        /// <summary>
        /// Handles named arguments (e.g., "KEY VALUE" on the command line).
        /// Falls back to an environment variable of the same name when the key is
        /// not present as a CLI arg — the documented "env-var gates" convention
        /// (STATUS.md, RUNBOOK-live-client.md) sets these with "set AOC_*=1".
        /// Precedence: CLI arg > env var > defaultValue.
        /// </summary>
        /// <param name="key"></param>
        /// <param name="defaultValue"></param>
        /// <returns></returns>
        public static string GetCommandLineArg(CommandLineArgs key, string defaultValue)
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, key.ToString());

            if (index != -1 && args.Length >= index + 2)
            {
                return args[index + 1];
            }
            return Environment.GetEnvironmentVariable(key.ToString()) ?? defaultValue;
        }
        
        // Accepts the documented gate spellings: "1"/"true" enable, "0"/"false" disable,
        // anything else (or absent) falls back to defaultValue. CLI arg wins over env var.
        public static bool GetCommandLineArg(CommandLineArgs key, bool defaultValue)
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, key.ToString());
            if (index != -1 && args.Length >= index + 2)
            {
                return ParseGateBool(args[index + 1]) ?? defaultValue;
            }
            return ParseGateBool(Environment.GetEnvironmentVariable(key.ToString())) ?? defaultValue;

            static bool? ParseGateBool(string? value) => value?.ToUpper() switch
            {
                "1" or "TRUE" => true,
                "0" or "FALSE" => false,
                _ => null
            };
        }

        public static int GetCommandLineArg(CommandLineArgs key, int defaultValue) => int.TryParse(GetCommandLineArg(key, defaultValue.ToString()), out int result) ? result : defaultValue;

        public static long GetCommandLineArg(CommandLineArgs key, long defaultValue) => long.TryParse(GetCommandLineArg(key, defaultValue.ToString()), out long result) ? result : defaultValue;
    }
}
