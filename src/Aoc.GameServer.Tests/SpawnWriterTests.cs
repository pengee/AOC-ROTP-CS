using System;
using System.IO;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replay;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

/// <summary>
/// Write-side parity proof for the spawn-header region: <see cref="SpawnHeaderWriter"/> emits
/// the IDA-grounded client grammar (sub_4285F10 / sub_42618D0 / sub_1D30010) and the emitted
/// bits replay the capture verbatim.
///
/// PROVENANCE: fixture = captured_pc_spawn_reassembled.bin. SNA region 3545..4126 =
/// 3×128-bit GUIDs (384 bits) + transform 3929..4013 (84 bits) + 113-bit residual 4013..4126.
/// The writer starts at bit 0, so its "content-block start" offset is 581
/// (= ContentBlockStart − SerializeNewActorStart); byte-parity is checked against the
/// fixture's absolute offsets 3929..4126.
/// </summary>
public class SpawnWriterTests
{
    // 3 × 128-bit IntrepidNetGUIDs precede the transform inside the SNA section.
    private const int GuidSectionBits = 3 * 128;

    // 84-bit transform + 113-bit residual = 197 bits (fixture 3929..4126).
    private const int TailBits = SpawnHeaderReader.ContentBlockStart - SpawnHeaderReader.TransformStart;

    private static byte[] LoadFixture()
    {
        string fixturePath = Path.Combine(
            AppDomain.CurrentDomain.BaseDirectory, "Resources", "captured_pc_spawn_reassembled.bin");
        Assert.True(File.Exists(fixturePath), $"Fixture not found: {fixturePath}");
        return File.ReadAllBytes(fixturePath);
    }

    /// <summary>
    /// Runtime matching the fixture: actor GUID (10341530/60/1860730596), archetype/level
    /// ObjectIds with zero server/randomizer, quantized location at the fixture cm triple,
    /// rot/scale/vel all has=0.
    /// </summary>
    private static ActorRuntime FixtureRuntime() => new()
    {
        ActorNetGuid = 10341530,
        ActorServerId = 60,
        ActorRandomizer = 1860730596,
        ArchetypeNetGuid = 3503756484819958835,
        LevelNetGuid = 16442478405498561049,
        SerializeLocation = true,
        QuantizeLocation = true,
        LocationScaledX = -7776645,
        LocationScaledY = 6165787,
        LocationScaledZ = 159520,
        LocationMaxBits = 24,
        SerializeRotation = false,
        SerializeScale = false,
        SerializeVelocity = false,
    };

    /// <summary>
    /// Write a full spawn tail (loc via <paramref name="writeLoc"/> + rot-has=0 +
    /// scale/vel vectors via the optional writers or has=0) + the 113-bit residual, then
    /// read it back through the public reader. Returns the decoded transform.
    /// </summary>
    private static SpawnHeaderTransform RoundTripTransform(
        Action<Ue5BitWriter> writeLoc,
        Action<Ue5BitWriter>? writeScale = null,
        Action<Ue5BitWriter>? writeVel = null)
    {
        var w = new Ue5BitWriter(128);
        writeLoc(w);
        w.WriteBit(0); // rot-has (fixture has rot has=0)
        if (writeScale != null) writeScale(w);
        else SpawnHeaderWriter.WriteVector(w, false, false, 0, 0, 0, 0, false);
        if (writeVel != null) writeVel(w);
        else SpawnHeaderWriter.WriteVector(w, false, false, 0, 0, 0, 0, false);
        SpawnHeaderWriter.WriteSpawnTailResidual(w);

        var r = new Ue5BitReader(w.ToArray());
        SpawnHeaderTransform t = SpawnHeaderReader.ReadSpawnTransformTail(ref r);

        // The reader consumed exactly the bits the writer emitted (tail + residual).
        Assert.Equal(w.BitPosition, r.Position);
        return t;
    }

    // ── 1. WriteVector round-trips through the reader's vector codec ──

    /// <summary>Fixture values: prefix 88 (v7=1 | numbits=24), comps [-7776645, 6165787, 159520], ÷10 → cm.</summary>
    [Fact]
    public void WriteVector_RoundTrips_ThroughReadVector_FixtureLocation()
    {
        SpawnHeaderTransform t = RoundTripTransform(w => SpawnHeaderWriter.WriteVector(
            w, has: true, quantize: true, -777664.5, 616578.7, 15952.0, numBits: 24, useScale: true));

        Assert.True(t.Location.Has);
        Assert.Equal(-777664.5, t.Location.X, precision: 3);
        Assert.Equal(616578.7, t.Location.Y, precision: 3);
        Assert.Equal(15952.0, t.Location.Z, precision: 3);
        Assert.False(t.Rotation.Has);
        Assert.False(t.Scale.Has);
        Assert.False(t.Velocity.Has);
    }

    /// <summary>has=0 emits a single bit and decodes back to no vector.</summary>
    [Fact]
    public void WriteVector_RoundTrips_ThroughReadVector_HasFalse()
    {
        SpawnHeaderTransform t = RoundTripTransform(w => SpawnHeaderWriter.WriteVector(
            w, has: false, quantize: false, 0, 0, 0, 0, useScale: false));

        Assert.False(t.Location.Has);
        Assert.False(t.Rotation.Has);
        Assert.False(t.Scale.Has);
        Assert.False(t.Velocity.Has);
    }

    /// <summary>q=0: three full-precision doubles, bit-exact.</summary>
    [Fact]
    public void WriteVector_RoundTrips_ThroughReadVector_FullPrecisionDoubles()
    {
        SpawnHeaderTransform t = RoundTripTransform(w => SpawnHeaderWriter.WriteVector(
            w, has: true, quantize: false, 12345.6789, -98765.4321, 0.000123, 0, useScale: false));

        Assert.True(t.Location.Has);
        Assert.Equal(12345.6789, t.Location.X, precision: 10);
        Assert.Equal(-98765.4321, t.Location.Y, precision: 10);
        Assert.Equal(0.000123, t.Location.Z, precision: 10);
    }

    /// <summary>q=1, numbits≠0, useScale=0: 2's-complement ints with no scaling.</summary>
    [Fact]
    public void WriteVector_RoundTrips_ThroughReadVector_QuantizedNoScale()
    {
        SpawnHeaderTransform t = RoundTripTransform(w => SpawnHeaderWriter.WriteVector(
            w, has: true, quantize: true, 1234, -5678, 90, numBits: 20, useScale: false));

        Assert.True(t.Location.Has);
        Assert.Equal(1234, t.Location.X, precision: 0);
        Assert.Equal(-5678, t.Location.Y, precision: 0);
        Assert.Equal(90, t.Location.Z, precision: 0);
    }

    /// <summary>q=1, numbits=0, useScale=0: three 32-bit floats.</summary>
    [Fact]
    public void WriteVector_RoundTrips_ThroughReadVector_Float32()
    {
        SpawnHeaderTransform t = RoundTripTransform(w => SpawnHeaderWriter.WriteVector(
            w, has: true, quantize: true, 1.5f, -2.25f, 3.0f, numBits: 0, useScale: false));

        Assert.True(t.Location.Has);
        Assert.Equal(1.5f, (float)t.Location.X, precision: 4);
        Assert.Equal(-2.25f, (float)t.Location.Y, precision: 4);
        Assert.Equal(3.0f, (float)t.Location.Z, precision: 4);
    }

    /// <summary>q=1, numbits=0, useScale=1: three scaled doubles (comps are cm×10).</summary>
    [Fact]
    public void WriteVector_RoundTrips_ThroughReadVector_ScaledDoubles()
    {
        SpawnHeaderTransform t = RoundTripTransform(w => SpawnHeaderWriter.WriteVector(
            w, has: true, quantize: true, 12.3, -45.6, 789.0, numBits: 0, useScale: true));

        Assert.True(t.Location.Has);
        Assert.Equal(12.3, t.Location.X, precision: 3);
        Assert.Equal(-45.6, t.Location.Y, precision: 3);
        Assert.Equal(789.0, t.Location.Z, precision: 3);
    }

    // ── 2. Full SNA round-trip through ActorBuilder ──

    /// <summary>
    /// Emit the production SNA (ActorBuilder.WriteSerializeNewActor with fixture runtime),
    /// then decode with SpawnHeaderReader.ReadSerializeNewActor: GUID triple matches, loc
    /// matches, and the reader lands exactly at the content-block start (581 bits = the
    /// SNA section length 3545..4126 measured from the writer's bit 0).
    /// </summary>
    [Fact]
    public void WriteSerializeNewActor_RoundTrips_ThroughReadSerializeNewActor()
    {
        var w = new Ue5BitWriter(256);
        ActorBuilder.WriteSerializeNewActor(w, FixtureRuntime());

        Assert.Equal(SpawnHeaderReader.ContentBlockStart - SpawnHeaderReader.SerializeNewActorStart, w.BitPosition);

        var r = new Ue5BitReader(w.ToArray());
        SerializeNewActorHeader h = SpawnHeaderReader.ReadSerializeNewActor(ref r);

        Assert.False(r.Overflowed);
        Assert.Equal(SpawnHeaderReader.ContentBlockStart - SpawnHeaderReader.SerializeNewActorStart, r.Position);

        Assert.Equal(10341530UL, h.Actor.ObjectId);
        Assert.Equal(60u, h.Actor.ServerId);
        Assert.Equal(1860730596u, h.Actor.Randomizer);
        Assert.Equal(3503756484819958835UL, h.Archetype.ObjectId);
        Assert.Equal(0u, h.Archetype.ServerId);
        Assert.Equal(16442478405498561049UL, h.Level.ObjectId);

        Assert.True(h.Transform.Location.Has);
        Assert.Equal(-777664.5, h.Transform.Location.X, precision: 3);
        Assert.Equal(616578.7, h.Transform.Location.Y, precision: 3);
        Assert.Equal(15952.0, h.Transform.Location.Z, precision: 3);
        Assert.False(h.Transform.Rotation.Has);
        Assert.False(h.Transform.Scale.Has);
        Assert.False(h.Transform.Velocity.Has);
    }

    // ── 3. Byte-parity with the fixture ──

    /// <summary>
    /// The emitted SNA (transform + residual, i.e. all bits after the 3 GUIDs) must be
    /// bit-identical to fixture bits 3929..4126. The region is mid-byte in both buffers,
    /// so compare bit-by-bit.
    /// </summary>
    [Fact]
    public void EmittedSna_MatchesFixture_Bits3929_4126()
    {
        var w = new Ue5BitWriter(256);
        ActorBuilder.WriteSerializeNewActor(w, FixtureRuntime());

        Assert.Equal(GuidSectionBits + TailBits, w.BitPosition);
        byte[] emitted = w.ToArray();
        byte[] fixture = LoadFixture();

        for (int i = 0; i < TailBits; i++)
        {
            int emittedBit = GuidSectionBits + i;
            int fixtureBit = SpawnHeaderReader.TransformStart + i;
            int e = (emitted[emittedBit >> 3] >> (emittedBit & 7)) & 1;
            int f = (fixture[fixtureBit >> 3] >> (fixtureBit & 7)) & 1;
            Assert.True(e == f,
                $"bit {i}: emitted[{emittedBit}]={e} vs fixture[{fixtureBit}]={f}");
        }
    }
}
