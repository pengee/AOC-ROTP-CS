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

            List<byte[]> expected = [result.PcSpawn, ..result.PawnSpawnBunches, result.PlayerStateSpawn, result.Possession];
            Assert.Equal(expected.Count, cs.PendingSpawnBunches.Count);
            for (int i = 0; i < expected.Count; i++)
                Assert.Equal(expected[i], cs.PendingSpawnBunches[i]);
        }
    }
}
