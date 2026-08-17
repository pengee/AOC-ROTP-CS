using System;
using System.IO;
using Aoc.GameServer.Replay;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

/// <summary>
/// Spawn-header decode tests against captured_pc_spawn_reassembled.bin.
/// Expected values were derived with an IDA-grounded Python walk (Debugging/output/spawn_header_verify.py,
/// grammar in Debugging/sna_tail_sweep.py) before being asserted here.
/// </summary>
public class SpawnHeaderTests
{
    private static byte[] LoadFixture()
    {
        string fixturePath = Path.Combine(
            AppDomain.CurrentDomain.BaseDirectory, "Resources", "captured_pc_spawn_reassembled.bin");
        Assert.True(File.Exists(fixturePath), $"Fixture not found: {fixturePath}");
        return File.ReadAllBytes(fixturePath);
    }

    [Fact]
    public void ReadSpawnTransformTail_LandsExactlyAtContentBlockStart()
    {
        var reader = new Ue5BitReader(LoadFixture());
        reader.Position = SpawnHeaderReader.TransformStart; // 3929

        SpawnHeaderTransform t = SpawnHeaderReader.ReadSpawnTransformTail(ref reader);

        // 84-bit transform + 127-bit documented residual = 211 bits, ending exactly at 4140.
        Assert.Equal(SpawnHeaderReader.ContentBlockStart, reader.Position);

        // Location: MAIN codec, prefix=88 (v7=1, numbits=24), comps [9000571, 6165787, 159520],
        // sign-extended and ÷10 -> cm coordinates.
        Assert.True(t.Location.Has);
        Assert.Equal(-777664.5, t.Location.X, precision: 3);
        Assert.Equal(616578.7, t.Location.Y, precision: 3);
        Assert.Equal(15952.0, t.Location.Z, precision: 3);

        // Plausible-coordinate sanity beyond raw position: X strongly negative, magnitudes 1e3..1e6.
        Assert.InRange(t.Location.X, -1_000_000, -100_000);
        Assert.InRange(Math.Abs(t.Location.Y), 10_000, 1_000_000);
        Assert.InRange(Math.Abs(t.Location.Z), 1_000, 1_000_000);

        // Rotation/scale/velocity has-bits are all 0 in the fixture (rot-has @4010, scale @4011, vel @4012).
        Assert.False(t.Rotation.Has);
        Assert.False(t.Scale.Has);
        Assert.False(t.Velocity.Has);
    }

    [Fact]
    public void ReadSerializeNewActor_ReadsGuidTripleAndTail()
    {
        var reader = new Ue5BitReader(LoadFixture());
        reader.Position = SpawnHeaderReader.SerializeNewActorStart; // 3545

        SerializeNewActorHeader h = SpawnHeaderReader.ReadSerializeNewActor(ref reader);

        // 3 x 128-bit GUIDs + 211-bit tail = 595 bits, ending exactly at 4140.
        Assert.Equal(SpawnHeaderReader.ContentBlockStart, reader.Position);

        // Actor GUID @3545: ObjectId 10341530, ServerId 60, Randomizer 1860730596.
        Assert.Equal(10341530UL, h.Actor.ObjectId);
        Assert.Equal(60u, h.Actor.ServerId);
        Assert.Equal(1860730596u, h.Actor.Randomizer);
        Assert.True(h.Actor.IsValid);

        // Archetype @3673 / level @3801 have no server/randomizer components in this fixture.
        Assert.Equal(3503756484819958835UL, h.Archetype.ObjectId);
        Assert.Equal(16442478405498561049UL, h.Level.ObjectId);

        Assert.True(h.Transform.Location.Has);
        Assert.Equal(-777664.5, h.Transform.Location.X, precision: 3);
    }
}
