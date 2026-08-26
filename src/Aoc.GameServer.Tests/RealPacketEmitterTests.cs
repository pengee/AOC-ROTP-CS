using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using Aoc.GameServer.Net;
using Aoc.GameServer.Wire;
using Aoc.GameServer.Replication;
using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.World;
using Aoc.GameServer.Replay;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Verifies the Phase 6a emission spine: the real emitter builds a spawn bunch, registers the
    /// actor NetGUID with the client, allocates a per-client channel, tracks the reliable channel
    /// sequence, and actually transmits bytes over the transport (not a no-op counter).
    /// The SNA byte-fidelity itself is proven by SpawnWriterTests (ActorBuilder.WriteSerializeNewActor
    /// round-trips through SpawnHeaderReader) — this test proves the spine *sends* and wires channels,
    /// and that the full emitted packet decodes back to the fixture ground-truth location.
    /// </summary>
    public sealed class RealPacketEmitterTests
    {
        private sealed class CaptureTransport : IGameTransport
        {
            public readonly List<(IPEndPoint Dest, byte[] Bytes)> Sent = new();
            public void Send(IPEndPoint dest, ReadOnlyMemory<byte> bytes) => Sent.Add((dest, bytes.ToArray()));
        }

        private static ClientSession MakeSession() => new ClientSession
        {
            ClientKey = "c1",
            RemoteEndpoint = new IPEndPoint(IPAddress.Loopback, 5555),
            ReliableSeq = 0,
            OutSeq = 0,
            InAckSeq = 0,
            // The client's first game-data packet marks the custom field captured
            // (GameServer.cs:216-219); by spawn time (post-handshake) it is always present
            // on the wire, and PacketParser requires it for S>C alignment.
            CustomFieldCaptured = true,
        };

        private static SimulationActor MakeNpc(ulong guid)
        {
            SimulationActor npc = new SimulationActor { NetGuid = guid, Type = ActorType.NPC, OwnerClientKey = "" };
            ActorRuntime rt = npc.Runtime;
            rt.ActorNetGuid = guid;
            rt.ActorServerId = 60;
            rt.ActorRandomizer = SpawnEmitters.RndFor(guid);
            // Arbitrary (unit-test-only) archetype/level GUIDs; the client class resolution is
            // exercised live in M7, not here.
            rt.ArchetypeNetGuid = 0x11111111UL;
            rt.ArchetypeServerId = 60;
            rt.ArchetypeRandomizer = SpawnEmitters.RndFor(0x11111111UL);
            rt.LevelNetGuid = 0x22222222UL;
            rt.LevelServerId = 60;
            rt.LevelRandomizer = SpawnEmitters.RndFor(0x22222222UL);
            rt.SerializeLocation = true;
            rt.QuantizeLocation = true;
            // Same fixed spawn point as the live AOC_SPAWN_NPC seed — the Phase 5 fixture
            // ground truth ([-777664.5, 616578.7, 15952.0] cm) — so the decode-back test
            // below asserts the exact location the real client renders in M7.
            rt.LocationScaledX = SpawnEmitters.ProofOfLoopScaledX;
            rt.LocationScaledY = SpawnEmitters.ProofOfLoopScaledY;
            rt.LocationScaledZ = SpawnEmitters.ProofOfLoopScaledZ;
            rt.LocationMaxBits = SpawnEmitters.ProofOfLoopLocationMaxBits;
            return npc;
        }

        private static RealPacketEmitter MakeEmitter(CaptureTransport transport, ClientSession session, ChannelAllocator channels)
        {
            NetGuidAllocator alloc = new NetGuidAllocator();
            return new RealPacketEmitter(transport, key => key == session.ClientKey ? session : null, alloc, SchemaRegistry.Instance, channels);
        }

        [Fact]
        public void EmitSpawn_SendsNetGuidAssignAndSpawnBunch()
        {
            CaptureTransport transport = new CaptureTransport();
            ClientSession session = MakeSession();
            ChannelAllocator channels = new ChannelAllocator();
            RealPacketEmitter emitter = MakeEmitter(transport, session, channels);

            emitter.EmitSpawn("c1", MakeNpc(0x03000000UL));

            // NetGUIDAssign (control) + spawn bunch (actor-open) = 2 packets, both non-empty.
            Assert.Equal(2, transport.Sent.Count);
            Assert.True(transport.Sent[0].Bytes.Length > 0);
            Assert.True(transport.Sent[1].Bytes.Length > 0);

            // Channel allocated in the per-client pool and chSeq recorded on the session.
            Assert.Equal(4u, channels.GetChannel("c1", 0x03000000UL));
            Assert.True(session.LastOutgoingReliableChSeq.TryGetValue(4, out ushort chSeq));
            Assert.Equal((ushort)0, chSeq);
        }

        [Fact]
        public void EmitSpawn_AllocatesDistinctChannelsPerActor()
        {
            CaptureTransport transport = new CaptureTransport();
            ClientSession session = MakeSession();
            ChannelAllocator channels = new ChannelAllocator();
            RealPacketEmitter emitter = MakeEmitter(transport, session, channels);

            emitter.EmitSpawn("c1", MakeNpc(0x03000000UL));
            emitter.EmitSpawn("c1", MakeNpc(0x03000001UL));

            Assert.Equal(4u, channels.GetChannel("c1", 0x03000000UL));
            Assert.Equal(5u, channels.GetChannel("c1", 0x03000001UL));
        }

        [Fact]
        public void EmitDestroy_SendsCloseBunchAndAdvancesChSeq()
        {
            CaptureTransport transport = new CaptureTransport();
            ClientSession session = MakeSession();
            ChannelAllocator channels = new ChannelAllocator();
            RealPacketEmitter emitter = MakeEmitter(transport, session, channels);
            ulong guid = 0x03000000UL;
            emitter.EmitSpawn("c1", MakeNpc(guid));
            transport.Sent.Clear();

            emitter.EmitDestroy("c1", guid);

            Assert.Single(transport.Sent);
            Assert.True(transport.Sent[0].Bytes.Length > 0);
            Assert.Equal((ushort)1, session.LastOutgoingReliableChSeq[4]);
        }

        [Fact]
        public void EmitSpawn_NoSessionOrEndpoint_IsNoOp()
        {
            CaptureTransport transport = new CaptureTransport();
            ChannelAllocator channels = new ChannelAllocator();
            NetGuidAllocator alloc = new NetGuidAllocator();
            RealPacketEmitter emitter = new RealPacketEmitter(transport, _ => null, alloc, SchemaRegistry.Instance, channels);

            emitter.EmitSpawn("ghost", MakeNpc(0x03000000UL));

            Assert.Empty(transport.Sent);
        }

        /// <summary>
        /// Phase 6a Step 1/3 decode-back requirement: the emitted spawn packet (after the
        /// NetGUIDAssign) must parse as an actor-open bunch, walk its PackageMap export
        /// section (IDA sub_42740F0 grammar, via PartialReassembler.StripExportSection), and
        /// the SNA right after it must decode via SpawnHeaderReader to the fixture
        /// ground-truth location — the point the real client must render in M7.
        /// </summary>
        [Fact]
        public void EmitSpawn_SpawnBunch_DecodesBack_AtFixtureGroundTruth()
        {
            CaptureTransport transport = new CaptureTransport();
            ClientSession session = MakeSession();
            ChannelAllocator channels = new ChannelAllocator();
            RealPacketEmitter emitter = MakeEmitter(transport, session, channels);

            emitter.EmitSpawn("c1", MakeNpc(0x03000000UL));

            // packet[1] = the actor-open spawn bunch (packet[0] is the NetGUIDAssign).
            byte[] packet = transport.Sent[1].Bytes;
            ParsedPacket parsed = PacketParser.ParsePacket(packet, PacketDirection.ServerToClient)
                                  ?? throw new InvalidOperationException("spawn packet failed to parse");

            ParsedBunch? spawn = parsed.Bunches.FirstOrDefault(b => b.IsControl && b.IsOpen && b.IsReliable && b.HasPackageMapExports);
            Assert.NotNull(spawn);

            int totalBits = packet.Length * 8;
            // Walk the PackageMap export section the way the client does before reading bunch
            // content; the SNA begins immediately after it.
            int exportBits = PartialReassembler.StripExportSection(packet, spawn.DataStartBit, totalBits, null, (int)spawn.Channel);
            Assert.True(exportBits > 0, "expected the spawn bunch to carry a PackageMap export section");

            var r = new Ue5BitReader(packet, totalBits) { Position = spawn.DataStartBit + exportBits };
            SerializeNewActorHeader h = SpawnHeaderReader.ReadSerializeNewActor(ref r);

            Assert.False(r.Overflowed);
            // The SNA section consumed exactly 581 bits (ContentBlockStart - SerializeNewActorStart),
            // matching the fixture layout — nothing left before the content-block region.
            Assert.Equal(SpawnHeaderReader.ContentBlockStart - SpawnHeaderReader.SerializeNewActorStart,
                r.Position - (spawn.DataStartBit + exportBits));

            // Location lands at the fixture ground truth ([-777664.5, 616578.7, 15952.0] cm);
            // rotation/scale/velocity all absent, matching the fixture's has=0 flags.
            Assert.True(h.Transform.Location.Has);
            Assert.Equal(-777664.5, h.Transform.Location.X, precision: 3);
            Assert.Equal(616578.7, h.Transform.Location.Y, precision: 3);
            Assert.Equal(15952.0, h.Transform.Location.Z, precision: 3);
            Assert.False(h.Transform.Rotation.Has);
            Assert.False(h.Transform.Scale.Has);
            Assert.False(h.Transform.Velocity.Has);
        }
    }
}
