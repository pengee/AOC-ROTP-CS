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

        // G5 (2026-11-21): the conversion-era generative gates (r70-r105: the CH19_* swaps, the
        // storage/config/gamestate/deltas/registry/wrapper gates, SYNTH_MORPH, BIND_RESOURCE_STORAGE,
        // PATCH_CHAR_NAME, DROP_CH19_COMPONENTS, RESOURCE_CLASS_GUID, SEND_H69_STATUS, SEND_ABILITY_REPLY)
        // are REMOVED - those paths ship unconditional-generative and the captured bytes now live
        // only in src/Aoc.GameServer.Tests/Oracle/. The remaining flags are route kill-switches and
        // diagnostics, not capture rollbacks.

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
        AOC_SEND_GAMESTATE_CHAIN,
        AOC_APPEARANCE_FROM_STORE,
        AOC_SEND_PC_POSTINIT,
        AOC_SEND_PAWN_POSTINIT,
        AOC_SEND_PLAYER_CONFIG,
        AOC_SEND_ARCHETYPE_WARMUP,
        AOC_SEND_ABILITY_REPLY,
        // r107: the PS-open [1][1] root block writing PlayerNamePrivate at visit 28 (the A/B settled:
        // 23 = bIsABot named by the client, 29 = past the array end) + the wB chain PC->PlayerState
        // ref entry at visit 19. AOC_PS_NAME=1 arms both; AOC_PS_NAME_ORD/ORD2 override.
        AOC_PS_NAME,
        AOC_PS_NAME_ORD,
        // r107 A/B probe: optional SECOND ordinal entry in the same chain (0 = single-entry).
        // Both entries carry the name so one run discriminates adjacent-FString slots (28/29).
        AOC_PS_NAME_ORD2,
        // r107p: the ch3 spawn-route BaseCharacterInfo block carries the CharacterName walk
        // chain (visit 8, the Ch19Wrapper law form) - THE stale-paint fix (r107o trace: the
        // nameplate binds from the CI record at actor creation, BEFORE the ch19 name arrives;
        // nothing repaints). DEFAULT ON; AOC_BCI_NAME=0 restores the SIP(0) empty interior.
        AOC_BCI_NAME,
        // r107c: the player_session_state wire form in the XClient SessionReply - off|raw|b64.
        // (A/B settled: the PS-open name write LANDS but the local tag ignores it; the genuine
        // name never touches the game wire, so the client-side session cache is the remaining
        // self-name source. Consumed in Aoc.Server Program.cs, not in the game server itself.)
        AOC_SESSION_STATE,
        // r108c WORLD-STATE FIDELITY (docs/plans/PLAN - World-State Fidelity.md, model B-MINIMAL):
        // the generative registry pushes the genuine sends at world entry. MASTER DEFAULT ON since
        // r108c (the r108b LIVE PASS 2026-11-27: world entry stable, error profile = baseline, the
        // client consumes the node data - AoCNodeSummary property-cmd registrations 0 -> 11; the
        // request loops NOT dropping is CLOSED as refuted - refresh cadence). The ch3 node-summary
        // bunch (_NODES, default TRUE under the master) is now baseline behavior;
        // =0 restores the byte-identical sparse continuation. _WAR FLIPPED DEFAULT TRUE AT r110b
        // (the r110 law-form pair LIVE PASSED 2026-11-29: client made world entry in the expected
        // state, the WarDisplayData property-cmd family registered = the client CONSUMED our
        // records, zero ReadContentBlockPayload FAILED / BunchIsError / ConnectionLost, error
        // profile = baseline). =0 restores the no-war-push baseline.
        // _WAR rides inside the AOC_SEND_PAWN_POSTINIT route block (that route OFF also drops it).
        AOC_WORLD_STATE_FIDELITY,
        AOC_WORLD_STATE_FIDELITY_NODES,
        AOC_WORLD_STATE_FIDELITY_WAR,
        // r109 TRACE INSTRUMENT (Bundle A, docs/RUNBOOK-trace-bundle-A.md): VALUE = path to a
        // war-control file (TraceWarControl format: magic AWC1 + version + totalBits + packed bits;
        // generated by WorldStateTraceControlTests with AOC_TRACE_WAR_GEN=1). When set, the genuine
        // pd986 record pair rides ch19 as a plain bunch BEFORE the generative pair so the client's
        // HDR-ENUM trace (sub_4230D50 @0x423189D) logs a clean genuine read + our re-encode in ONE
        // session - the diff is the 17-bit header law. DIAGNOSTIC-ONLY replay (standing directive);
        // production embeds zero captured bytes (G5); absent/empty = today's exact behavior.
        AOC_TRACE_WAR_CONTROL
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
            Console.WriteLine("[HOST] BUILD STAMP: r110b (_WAR FLIPPED DEFAULT ON - the r110 law-form record pair LIVE PASSED 2026-11-29: client made world entry in the expected state, WarDisplayData property-cmd family registered, zero ReadContentBlockPayload FAILED/BunchIsError/ConnectionLost, profile=baseline. Record = [0][1][SIP N][7-bit handle][SIP paramBits][params], N computed. WORLD-STATE FIDELITY master+nodes+war now ALL default ON; =0 restores sparse. Round history: docs/STATUS.md - keep this line short.)");
            foreach (CommandLineArgs commandLineArg in Enum.GetValues<CommandLineArgs>())
            {
                string argValue = GetCommandLineArg(commandLineArg, string.Empty);

                if (string.IsNullOrEmpty(argValue)) { continue; }

                Console.WriteLine($"[HOST] {commandLineArg} -> {argValue}");
            }
            
            Net.GameServer server = new Net.GameServer(config ?? new GameServerConfig());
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
