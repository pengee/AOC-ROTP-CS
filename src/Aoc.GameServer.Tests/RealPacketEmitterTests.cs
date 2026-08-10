using System;
using System.Collections.Generic;
using System.Net;
using Aoc.GameServer.Net;
using Aoc.GameServer.Wire;
using Aoc.GameServer.Replication;
using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.World;
using Xunit;

namespace Aoc.GameServer.Tests;

/// <summary>
/// Verifies the Phase 6a emission spine: the real emitter builds a spawn bunch, registers the
/// actor NetGUID with the client, allocates a per-client channel, tracks the reliable channel
/// sequence, and actually transmits bytes over the transport (not a no-op counter).
/// The SNA byte-fidelity itself is proven by SpawnWriterTests (ActorBuilder.WriteSerializeNewActor
/// round-trips through SpawnHeaderReader) — this test proves the spine *sends* and wires channels.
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
        rt.LocationScaledX = -7700000;
        rt.LocationScaledY = 6100000;
        rt.LocationScaledZ = 159520;
        rt.LocationMaxBits = 24;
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
}
