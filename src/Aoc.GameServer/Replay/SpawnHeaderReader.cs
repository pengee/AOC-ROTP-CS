using Aoc.Protocol.Wire;
using Aoc.GameServer.Wire;

namespace Aoc.GameServer.Replay;

/// <summary>Optional 3-component vector (e.g. location, scale, velocity) with an explicit has-bit.</summary>
public readonly record struct OptionalVector3(bool Has, double X, double Y, double Z);

/// <summary>
/// Transform decoded from the spawn-header tail of an AoC PC-spawn bunch:
/// location -> rotation -> scale -> velocity, in that order (sub_4285F10 / SerializeNewActor).
/// </summary>
public readonly record struct SpawnHeaderTransform(
    OptionalVector3 Location,
    OptionalVector3 Rotation,
    OptionalVector3 Scale,
    OptionalVector3 Velocity);

/// <summary>The SerializeNewActor header: three IntrepidNetGUIDs followed by the spawn transform.</summary>
public readonly record struct SerializeNewActorHeader(
    FIntrepidNetworkGUID Actor,
    FIntrepidNetworkGUID Archetype,
    FIntrepidNetworkGUID Level,
    SpawnHeaderTransform Transform);

/// <summary>
/// Decodes the spawn-header region of the PC-spawn bunch fixture
/// (<c>captured_pc_spawn_reassembled.bin</c>). Grammar is IDA-grounded — see
/// <c>Debugging/sna_tail_sweep.py</c> and memory <c>spawn-tail-ida-serialize-new-actor</c>.
///
/// Emitted/received stream offsets (SNA region of the PC-spawn bunch):
///   3545 actor GUID, 3673 archetype GUID, 3801 level GUID   -> 3929
///   3929..4013 transform (84 bits): loc MAIN + rot/scale/vel has-bits
///   4013..4140 residual (127 bits): read by the SNA caller (ProcessBunch), undecoded
///   4140..      content blocks
///
/// The methods are position-relative: callers seek to the offset first, and on return
/// the reader is positioned at the content-block start (4140 for the client-exact stream).
///
/// The 127-bit residual is the CLIENT's consumption (frame-568 log: SNA starts at BitPos
/// 3545 and the block-0 sub-object read happens at window@4142, so the client's block loop
/// lands at 4140 = 4013 + 127 → the emitter must write 127 and its content blocks must
/// start at 4140). The 4126-anchored walker frame was our reassembly artifact — see
/// <see cref="FixtureResidualBits"/>.
/// </summary>
public static class SpawnHeaderReader
{
    // Stream-relative bit offsets (documentation + test anchors; not used internally).
    public const int SerializeNewActorStart = 3545;
    public const int TransformStart = 3929;
    public const int ContentBlockStart = 4140;

    /// <summary>
    /// SNA-caller field between the transform and the content-block loop: the client
    /// consumes 127 bits here (SNA BitPos 3545 log anchor + block-0 sub-guid window@4142
    /// prove 4013 + 127 = 4140). NOT read by SNA (sub_4285F10), the block loop (sub_3F2A2A0),
    /// or its callers. Read by the SNA caller (ProcessBunch), which is vtable-dispatched
    /// only — decode deferred to a stable-IDA follow-up. Kept in lock-step with
    /// SpawnHeaderWriter.WriteSpawnTailResidual (emits exactly this many bits).
    /// </summary>
    public const int SpawnTailResidualBits = 127;

    /// <summary>
    /// Residual width of the REASSEMBLED fixture (4013..4126 = 113 bits), whose content
    /// region was reconstructed in the 4126-anchored walker frame. Distinct from
    /// <see cref="SpawnTailResidualBits"/> (the client's +14 consumption) — fixture
    /// analysis (ContentBlockReader, PcSpawnGroundTruthTest) uses this value so the
    /// committed fixture block table (block-0 @4126 140b, block-1 @4266) stays anchored.
    /// </summary>
    public const int FixtureResidualBits = 113;

    // sub_1D30010 scale factor: SNA passes a HARDCODED 10 for location (÷10 after sign-extend).
    // Scale/velocity share the codec and have has=0 in the fixture, so their a1 is unverified.
    private const double VectorScale = 10.0;

    /// <summary>360/65536 — quantized-rotation per-component scale (sub_14436C0).</summary>
    private const double RotationQuantScale = 0.0054931640625;

    /// <summary>
    /// Reads the spawn transform tail (3929..4140, 211 bits in the client-exact stream):
    /// loc (vector codec) + rot-has + scale-has + vel-has, then the 127-bit documented residual.
    /// </summary>
    public static SpawnHeaderTransform ReadSpawnTransformTail(ref Ue5BitReader r)
    {
        bool hasLoc = ReadVector(ref r, VectorScale, out double lx, out double ly, out double lz);

        bool hasRot = r.ReadBit() != 0;
        double rx = 0, ry = 0, rz = 0;
        if (hasRot)
        {
            // sub_14436C0 quantized path (type byte_D294DB2 = 1): 3x (flag(1) [+16b]).
            rx = ReadQuantizedComponent(ref r);
            ry = ReadQuantizedComponent(ref r);
            rz = ReadQuantizedComponent(ref r);
        }

        bool hasScale = ReadVector(ref r, VectorScale, out double sx, out double sy, out double sz);
        bool hasVel = ReadVector(ref r, VectorScale, out double vx, out double vy, out double vz);

        // Documented skip: SNA-caller field, undecoded (see SpawnTailResidualBits).
        r.Position += SpawnTailResidualBits;

        return new SpawnHeaderTransform(
            new OptionalVector3(hasLoc, lx, ly, lz),
            new OptionalVector3(hasRot, rx, ry, rz),
            new OptionalVector3(hasScale, sx, sy, sz),
            new OptionalVector3(hasVel, vx, vy, vz));
    }

    /// <summary>
    /// Reads the full SerializeNewActor header (3545..4140, 595 bits in the client-exact
    /// stream): 3x IntrepidNetGuid (actor, archetype, level) + spawn transform tail.
    /// </summary>
    public static SerializeNewActorHeader ReadSerializeNewActor(ref Ue5BitReader r)
    {
        FIntrepidNetworkGUID actor = IntrepidNetGuid.Read(ref r);
        FIntrepidNetworkGUID archetype = IntrepidNetGuid.Read(ref r);
        FIntrepidNetworkGUID level = IntrepidNetGuid.Read(ref r);
        SpawnHeaderTransform transform = ReadSpawnTransformTail(ref r);
        return new SerializeNewActorHeader(actor, archetype, level, transform);
    }

    /// <summary>
    /// sub_42618D0 vector codec. has(1) -> q(1) -> branch. The slot-69 call is a custom-version
    /// cache lookup and consumes 0 wire bits. q==0 means full-precision doubles.
    /// MAIN branch (sub_1D30010): prefix = SerializeInt(128); v7 = prefix>>6; numbits = prefix&amp;0x3F;
    /// numbits!=0 -> 3x numbits-bit comps, sdec sign-extend, ÷VectorScale if v7;
    /// numbits==0 -> v7 ? 3x64-bit doubles : 3x32-bit floats.
    /// </summary>
    private static bool ReadVector(ref Ue5BitReader r, double scale, out double x, out double y, out double z)
    {
        x = y = z = 0;
        if (r.ReadBit() == 0) // has
        {
            return false;
        }

        if (r.ReadBit() == 0) // q == 0 -> full-precision doubles (slot-69 lookup = 0 wire bits)
        {
            x = ReadDouble(ref r);
            y = ReadDouble(ref r);
            z = ReadDouble(ref r);
            return true;
        }

        uint prefix = r.ReadSerializeInt(128);
        bool useScale = (prefix >> 6) != 0;
        int numBits = (int)(prefix & 0x3F);

        if (numBits != 0)
        {
            x = Sdec(r.ReadBits(numBits), numBits);
            y = Sdec(r.ReadBits(numBits), numBits);
            z = Sdec(r.ReadBits(numBits), numBits);
            if (useScale)
            {
                x /= scale;
                y /= scale;
                z /= scale;
            }
        }
        else if (useScale)
        {
            x = ReadDouble(ref r);
            y = ReadDouble(ref r);
            z = ReadDouble(ref r);
        }
        else
        {
            x = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
            y = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
            z = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
        }
        return true;
    }

    /// <summary>sub_14436C0 quantized rotation component: flag(1) then [+16b] if set.</summary>
    private static double ReadQuantizedComponent(ref Ue5BitReader r)
    {
        if (r.ReadBit() == 0)
        {
            return 0;
        }
        return r.ReadBits(16) * RotationQuantScale;
    }

    /// <summary>(raw ^ (1&lt;&lt;(n-1))) - (1&lt;&lt;(n-1)) — sign-extend an n-bit 2's-complement value.</summary>
    private static long Sdec(ulong raw, int numBits)
    {
        if (numBits <= 0)
        {
            return 0;
        }
        ulong sign = 1UL << (numBits - 1);
        return (long)(raw ^ sign) - (long)sign;
    }

    private static double ReadDouble(ref Ue5BitReader r) => BitConverter.Int64BitsToDouble((long)r.ReadBits(64));
}
