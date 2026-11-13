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
            Console.WriteLine("[HOST] BUILD STAMP: r86b (P6-c TRIAGE GATE - AOC_DROP_CH19_COMPONENTS ships DEFAULT OFF. Context: r85 live-confirmed (zero Mismatch/bIncompatible, storage chunk FULLY generative, debt ~350,996; the ONLY remaining tail capture = the ch19 972-983 component chunk, 82,444b). IDA pass on the client's content-block machinery (sub_3F2A2A0 iterator / sub_3F2DA40 payload / sub_3F2C340 header): payload = SIP(NumPayloadBits) via archive vtable+408 for sub-object blocks; an ACTOR-tagged block TERMINATES the block loop (and is an error-78 connection error outside the actor-open path); the component guid triples (0x9DCCxx|60|1860730596) exist ONLY in the 972 pInit export region - content refs are NOT the full-128 form our reader assumes there. Offline walk unresolved BY DESIGN - the scope question (what does 972-983 deliver beyond ch4 spawn state + ch77 stats + pawn deltas) goes to ONE live A/B (r74 h69 playbook): run with AOC_DROP_CH19_COMPONENTS 1 -> expect in-world + model + bar + stats + Quick Wit; ANY regression names the exact block (root-chain/Alignment/BaseCharInfo/CombatInfo/Ability 13,891/Stats 57,551/OwnerInfo/Appearance 649/Resource 22). Rollback = drop the flag. Tail emits 24 -> 12 with the gate ON; pdSeq continues from the last EMITTED chSeq (r76c seed law intact).)");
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
