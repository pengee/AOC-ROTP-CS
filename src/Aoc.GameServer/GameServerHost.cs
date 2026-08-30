using Aoc.GameServer.Net;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Replication;
using Aoc.GameServer.Wire;
using Aoc.GameServer.World;
using Aoc.Store;

namespace Aoc.GameServer
{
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
        private readonly Net.GameServer _server;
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
        public GameServerHost(GameServerConfig? config = null, IEmulatorStore? store = null)
        {
            _server = new Net.GameServer(config ?? new GameServerConfig());
            _transport = new UdpGameTransport(_server);
            _sequencer = new NativeConnectSequencer(_server, _alloc, _transport, store);
            _registry = new ActorRegistry(_bus, _clock);
            _broadcast = new BroadcastManager(_bus, _registry, _visibility,
                new RealPacketEmitter(_transport, key => _server.Sessions.FirstOrDefault(s => s.ClientKey == key), _alloc, SchemaRegistry.Instance, _channelAllocator),
                SchemaRegistry.Instance);
            _broadcast.InstallSubscriptions();
            SchemaRegistry.Instance.LoadAll();
            SeedProofOfLoopNpc();
        
            // NMT control-channel replies / keep-alive are pushed via this callback
            // (the server is otherwise a pure request/response handler).
            _server.SendPacket = (cs, bytes) =>
            {
                if (cs.RemoteEndpoint != null)
                {
                    _transport.Send(cs.RemoteEndpoint, bytes);
                }
            };
            _sequencer.WireHandshake();

            // Possession-handshake probe config echo (PcRpcProbe): makes an env var set in the
            // wrong shell / after launch visible immediately instead of silently no-op'ing.
            Console.Error.WriteLine($"[Host] RPC probe: {Net.PcRpcProbe.DescribeConfig()}");

            // ── SPAWN_REPLAY: arm the full captured-stream replay path ──
            // Loaded ONCE here (before any client connects) because the handshake
            // cookie must carry the captured initial_seq (StatelessConnect patches
            // cookie[0:2] → InReliableBase=1977). The replay stream then carries the
            // captured NetGUID registration context our synthetic path lacks.
            // Synthetic path stays the default; this is purely additive and gated.

            bool spawnReplay = GetCommandLineArg("SPAWN_REPLAY", false);
        
            if (spawnReplay)
            {
                ReplayData? replay = TryLoadReplay();
                if (replay != null)
                {
                    _server.ReplayInitialSeqOverride = replay.InitialSeq;
                    _sequencer.ReplayData = replay;
                    Console.Error.WriteLine($"[Host] SPAWN_REPLAY armed: {replay.LoadedPacketCount} packets, initial_seq={replay.InitialSeq} (InReliableBase={replay.InitialSeq & 0xFFF})");

                    // AOC_DECODE_REPLAY=1: decode the entire loaded replay into a resolved-name
                    // transcript (Debugging/output/replay_full.json) in the background, so live
                    // replay runs self-document. A full decode is ~3.5 min, so it runs off the
                    // startup path and just logs when finished.
                    if (GetCommandLineArg("AOC_DECODE_REPLAY", false))
                    {
                        _ = Task.Run(() =>
                        {
                            try
                            {
                                var emitter = new ReplayJsonEmitter();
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
            if (!GetCommandLineArg("AOC_SPAWN_NPC", false)) { return; }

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
            rt.ActorRandomizer = SpawnEmitters.RndFor(npcGuid);
            rt.ArchetypeNetGuid = SpawnEmitters.PawnArchetypeObj;
            rt.ArchetypeServerId = 60;
            rt.ArchetypeRandomizer = SpawnEmitters.RndFor(SpawnEmitters.PawnArchetypeObj);
            rt.LevelNetGuid = SpawnEmitters.PcLevelObj;
            rt.LevelServerId = 60;
            rt.LevelRandomizer = SpawnEmitters.RndFor(SpawnEmitters.PcLevelObj);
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
        /// Handles named arguments safely (e.g., --key value)
        /// </summary>
        /// <param name="key"></param>
        /// <param name="defaultValue"></param>
        /// <returns></returns>
        public static string GetCommandLineArg(string key, string defaultValue)
        {
            int index = Array.IndexOf(Environment.GetCommandLineArgs(), key);
            if (index != -1 && Environment.GetCommandLineArgs().Length > index + 1)
            {
                return Environment.GetCommandLineArgs()[index + 1];
            }
            return defaultValue;
        }
        
        public static bool GetCommandLineArg(string key, bool defaultValue) => GetCommandLineArg(key, defaultValue.ToString()) == "TRUE";

        public static int GetCommandLineArg(string key, int defaultValue) => int.TryParse(GetCommandLineArg(key, defaultValue.ToString()), out int result) ? result : defaultValue;
    }
}
