// Phase E — World simulation + replication dispatch tests.

using Aoc.GameServer.Net;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Replication;
using Aoc.GameServer.Wire;
using Aoc.GameServer.World;
using Xunit;

namespace Aoc.GameServer.Tests
{
    public class WorldSimTests
    {
        // (a) EventBus dispatch invokes subscribed handler for each event type.
        [Fact]
        public void EventBus_Dispatches_All_Event_Types()
        {
            var bus = new EventBus();
            int spawn = 0, destroyed = 0, prop = 0, moved = 0;
            bus.Subscribe((ActorSpawned _) => spawn++);
            bus.Subscribe((ActorDestroyed _) => destroyed++);
            bus.Subscribe((PropertyChanged _) => prop++);
            bus.Subscribe((ActorMoved _) => moved++);

            bus.Emit(new ActorSpawned { NetGuid = 1 });
            bus.Emit(new ActorDestroyed { NetGuid = 1 });
            bus.Emit(new PropertyChanged { NetGuid = 1, Handle = 5 });
            bus.Emit(new ActorMoved { NetGuid = 1 });

            Assert.Equal(1, spawn);
            Assert.Equal(1, destroyed);
            Assert.Equal(1, prop);
            Assert.Equal(1, moved);
            Assert.Equal(4, bus.ListenerCount());
        }

        // (b) ActorRegistry.spawn fires ActorSpawned; duplicate returns false/no second event.
        [Fact]
        public void ActorRegistry_Spawn_Fires_Event_And_Rejects_Duplicate()
        {
            var bus = new EventBus();
            var clock = new WorldClock();
            var reg = new ActorRegistry(bus, clock);
            int spawnCount = 0;
            bus.Subscribe((ActorSpawned _) => spawnCount++);

            var actor = new SimulationActor { NetGuid = 100, Type = ActorType.NPC };
            Assert.True(reg.Spawn(actor));
            Assert.Equal(1, spawnCount);
            Assert.Equal(1, reg.Size());

            // Duplicate
            var dup = new SimulationActor { NetGuid = 100, Type = ActorType.NPC };
            Assert.False(reg.Spawn(dup));
            Assert.Equal(1, spawnCount);
            Assert.Equal(1, reg.Size());
        }

        // (c) set_root_property fires PropertyChanged only when value changes.
        [Fact]
        public void ActorRegistry_SetRoot_Fires_Only_On_Change()
        {
            var bus = new EventBus();
            var clock = new WorldClock();
            var reg = new ActorRegistry(bus, clock);
            int propCount = 0;
            bus.Subscribe((PropertyChanged _) => propCount++);

            var actor = new SimulationActor { NetGuid = 200, Type = ActorType.PlayerState };
            reg.Spawn(actor);

            var v1 = SchemaValue.GetU32(42);
            var v2 = SchemaValue.GetU32(42);  // equal → no-op
            var v3 = SchemaValue.GetU32(43);  // different → fires

            Assert.True(reg.SetRootProperty(200, 7, v1));
            Assert.Equal(1, propCount);
            Assert.False(reg.SetRootProperty(200, 7, v2));
            Assert.Equal(1, propCount);
            Assert.True(reg.SetRootProperty(200, 7, v3));
            Assert.Equal(2, propCount);
        }

        // (d) BroadcastManager.tick() emits emit_spawn once for a visible actor.
        [Fact]
        public void BroadcastManager_Tick_Emits_Spawn_Once_Per_ActorClient()
        {
            var bus = new EventBus();
            var clock = new WorldClock();
            var reg = new ActorRegistry(bus, clock);
            var vis = new VisibilityManager();
            var emitter = new RecordingEmitter();
            var bm = new BroadcastManager(bus, reg, vis, emitter, SchemaRegistry.Instance);
            bm.InstallSubscriptions();

            const string client = "127.0.0.1:1";
            bm.AddClient(client);

            var actor = new SimulationActor { NetGuid = 500, Type = ActorType.Pawn };
            reg.Spawn(actor);   // fires ActorSpawned → visibility.add_actor

            bm.Tick();
            Assert.Equal(1, emitter.CountsFor(client).Spawn);
            Assert.Equal(0, emitter.CountsFor(client).Destroy);

            // Second tick must NOT re-emit spawn (actor already visible).
            bm.Tick();
            Assert.Equal(1, emitter.CountsFor(client).Spawn);

            // A second client added later sees the already-known actor as newly visible.
            const string client2 = "127.0.0.1:2";
            bm.AddClient(client2);
            bm.Tick();
            Assert.Equal(1, emitter.CountsFor(client2).Spawn);
        }

        [Fact]
        public void BroadcastManager_Destroy_Emits_To_Visible_Client()
        {
            var bus = new EventBus();
            var clock = new WorldClock();
            var reg = new ActorRegistry(bus, clock);
            var vis = new VisibilityManager();
            var emitter = new RecordingEmitter();
            var bm = new BroadcastManager(bus, reg, vis, emitter, SchemaRegistry.Instance);
            bm.InstallSubscriptions();

            const string client = "127.0.0.1:2";
            bm.AddClient(client);

            var actor = new SimulationActor { NetGuid = 600, Type = ActorType.StaticWorld };
            reg.Spawn(actor);
            bm.Tick();  // spawn emitted, now visible

            reg.Destroy(600);
            bm.Tick();  // destroy emitted to the still-visible client
            Assert.Equal(1, emitter.CountsFor(client).Spawn);
            Assert.Equal(1, emitter.CountsFor(client).Destroy);
        }

        // (e) WorldClock.interval_us(20) == 50000.
        [Fact]
        public void WorldClock_Interval_For_20Hz_Is_50000us()
        {
            Assert.Equal(50000UL, WorldClock.IntervalUs(20));
            Assert.Equal(33333UL, WorldClock.IntervalUs(30));
        }

        // (f) NativeConnectSequencer produces the minimal spawn set (PC, Pawn, Possession);
        //     PC bunch has open bit set.
        [Fact]
        public void NativeConnectSequencer_Produces_Four_SessionG_Bunches()
        {
            var server = new Aoc.GameServer.Net.GameServer();
            var alloc = new NetGuidAllocator();
            var transport = new UdpGameTransport(server);
            var seq = new NativeConnectSequencer(server, alloc, transport);

            var cs = new ClientSession { ClientKey = "127.0.0.1:9999" };
            var result = seq.OnHandshakeComplete(cs);

            Assert.NotEmpty(result.PcSpawn);
            Assert.NotEmpty(result.PawnSpawnBunches);
            Assert.NotEmpty(result.PlayerStateSpawn);
            Assert.NotEmpty(result.NameUpdate);
            // F1 (2026-08-29): possession is ALWAYS emitted (ch3 PC.Pawn property change);
            // P6.4 run-2: the pawn open is TWO partial fragments, so the emitted set is
            // PC, Pawn(2), PlayerState, Possession.
            Assert.NotEmpty(result.Possession);

            // PC bunch is a control bunch with BOpen=true → first bit (LSB of byte 0) == 1.
            Assert.Equal(1, result.PcSpawn[0] & 1);

            List<byte[]> expected = [result.PcSpawn, result.PcSpawnFinal, ..result.PawnSpawnBunches, result.PlayerStateSpawn, result.PlayerStateFinal, result.Possession];
            // Rounds 32+35: the PC init-chain follow-ups ride LAST on ch3 when
            // AOC_SEND_PC_INIT_CHAIN is on (the default — no CLI args in the test environment):
            // the BP_AOCHUD class-export bunch, then the HUD-setup RPC bunch (round 36), then
            // the THREE Phase-D login-response bunches (2026-10-12: voice+streaming-status,
            // ClientSetTime, ClientRestart+ClientSetCameraMode — bit-exact vs the genuine
            // chSeq 958/959/992, gated AOC_SEND_PC_LOGIN_RESPONSES default ON). The
            // round-42 PlayerState-link is gated behind AOC_SEND_PS_LINK (DEFAULT OFF since
            // r43: the r46 law — the [0][1] delta path is RPC-only).
            // r46: the PAWN-ARCHETYPE WARM-UP rides at index 2 (between the PC open pair
            // and the pawn fragments — the residency-race fix), +1 bunch.
            Assert.Equal(expected.Count + 6, cs.PendingSpawnBunches.Count);
            Assert.Equal(expected[0], cs.PendingSpawnBunches[0]);  // PC open
            Assert.Equal(expected[1], cs.PendingSpawnBunches[1]);  // PC open final
            Assert.NotEmpty(cs.PendingSpawnBunches[2]);            // the r46 warm-up exports bunch
            for (int i = 2; i < expected.Count; i++)
                Assert.Equal(expected[i], cs.PendingSpawnBunches[i + 1]);
            Assert.NotEmpty(cs.PendingSpawnBunches[^5]);   // the BP_AOCHUD class-export bunch
            Assert.NotEmpty(cs.PendingSpawnBunches[^4]);   // the HUD-setup RPC bunch (h53/BP_AOCHUD_C)
            Assert.NotEmpty(cs.PendingSpawnBunches[^3]);   // voice+streaming-status (h70/h27/h69)
            Assert.NotEmpty(cs.PendingSpawnBunches[^2]);   // ClientSetTime (h260)
            Assert.NotEmpty(cs.PendingSpawnBunches[^1]);   // ClientRestart+ClientSetCameraMode (h45/h50)
            // The PlayerState-link stays OFF by default (the r46 law: the [0][1] delta
            // path is RPC-only; property writes are connection-killers -- the PS-ref
            // moves to the Phase-A root-blob replication).
        }
    }
}
