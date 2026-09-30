using Aoc.Protocol.Wire;
using Aoc.GameServer.Wire;

namespace Aoc.GameServer.Replay
{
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
    /// Emitted/received stream offsets (SNA region of the genuine PC-spawn capture,
    /// <c>realcapture_decode.txt</c> / <c>pc_spawn_capture_analysis.txt</c> — a REAL AOC
    /// capture, authoritative for client behavior):
    ///   3545 actor GUID, 3673 archetype GUID, 3801 level GUID   -> 3929
    ///   3929..4010 transform (loc MAIN + rot/scale/vel has-bits); SNA location ends 4010
    ///   4010..4013 rot/scale/vel has-bits (3 bits)
    ///   4013..      content blocks (V3 start @ 4013)
    ///
    /// There is NO residual gap between the transform and the content-block loop in the genuine
    /// capture (the earlier "127-bit residual" model was derived from
    /// <c>captured_pc_spawn_reassembled.bin</c>, which is a PHANTOM / corpus-disowned
    /// reassembly — see <see cref="FixtureResidualBits"/>): on the non-PC channels the block
    /// loop begins immediately after the transform's rot/scale/vel has-bits. On the PC one
    /// more field follows: the PC-only 40-bit all-zero post-transform tail
    /// (<see cref="PcV3BlockGenerator"/> PostTransformTailBits — wire-real, live-proven
    /// 2026-08-24; Phase 5 item 6 2026-09-22 re-verified the pawn/PS channels have none).
    /// Emitting the phantom residual pushed our content blocks 127 bits past where the real
    /// client expects them, so the client read our residual zero-bits as a block header and the
    /// leading bits of our real component GUIDs as the SubObj → "NOT_IN_CACHE" → ContentBlockFail.
    ///
    /// The methods are position-relative: callers seek to the offset first, and on return
    /// the reader is positioned at the content-block start (4013 for the fixture stream;
    /// the PC emit lands at 5977+468 = 6445 — see PcV3BlockGenerator, which carries a larger
    /// inline export section, so its SNA start is later than the 3-GUID fixture).
    /// </summary>
    public static class SpawnHeaderReader
    {
        // Stream-relative bit offsets (documentation + test anchors; not used internally).
        public const int SerializeNewActorStart = 3545;
        public const int TransformStart = 3929;
        public const int ContentBlockStart = 4013;

        /// <summary>
        /// SNA-caller field between the transform and the content-block loop.
        ///
        /// GENUINE CAPTURE (realcapture_decode.txt / pc_spawn_capture_analysis.txt): the SNA is
        /// 468 bits (384 GUIDs + 84-bit transform — asserted in SpawnWriterTests); the SNA
        /// location ends at bit 4010, the rot/scale/vel has-bits are 4010..4013, and the V3
        /// content-block region follows. On the PC there is one more field: the PC-only 40-bit
        /// all-zero post-transform tail (see PcV3BlockGenerator.PostTransformTailBits —
        /// wire-real, client-consumed exactly, live-proven 2026-08-24). The earlier 127-bit
        /// value was an artifact of the phantom <c>captured_pc_spawn_reassembled.bin</c>
        /// reassembly (corpus-disowned) and must not be emitted: doing so pushed content
        /// blocks 127 bits past where the real client reads them.
        ///
        /// Phase 5 item 6 (2026-09-22): the pawn opens carry NO residual either — the walk
        /// from the transform end (T=680, the full 296-bit transform) consumes the region
        /// exactly as 7 V3 blocks; the old pawn "residual 127b/136b" labels are artifacts of
        /// the 2026-08-16 walk (ConstantSemanticsDiag/Tests). The +40 reader's long-standing
        /// prime suspect (the UActorChannel vtable+1000 call) is OVERTURNED — sub_3F1C7D0 = a
        /// flag-setter, zero bunch reads; the reader remains unattributed.
        ///
        /// Kept as a named constant (0) so the writer/reader pair stays in lock-step and the
        /// value is documented at a single source of truth.
        /// </summary>
        public const int SpawnTailResidualBits = 0;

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
        public const double RotationQuantScale = 0.0054931640625;

        /// <summary>
        /// Stage 2 (2026-09-20, SNA-false-positive-fix plan): the capture's surveyed
        /// ARCHETYPE GUIDs — the distinct nonzero 2nd-GUID values from
        /// <c>Debugging/output/actor_archetype_survey.tsv</c> (real actor channels, ch ≥ 3;
        /// 63 values; the zero row is excluded here and by <see cref="IsValidSpawnHeader"/>'s
        /// GUID-validity check). ReadSerializeNewActor performs no validation of its own —
        /// 3 fixed-384-bit GUID reads always "decode" — so the SNA prelude trials in
        /// GtContentPath (WalkMerged/WalkPacket) accept ONLY when the read validates against
        /// this set. Evidence: the ch117 seq955 real SNA carries archetype
        /// 0x6D5B8B6E7A3DDD97 (in the set); every false-positive SNA on pure-block-stream
        /// content decodes a garbage archetype not in the set (sna_trial_guard_diag.txt).
        /// A future capture with a class outside this set would be rejected (a false
        /// negative — the walk starts raw) — widen from the new survey rather than guessing.
        /// </summary>
        public static readonly HashSet<ulong> KnownArchetypeObjectIds = new()
        {
            0x0B359315214B240AUL, 0x0C80049C29CA83E0UL, 0x0D05000000000000UL, 0x0EE7B22329DFAEEBUL,
            0x10082A480637148EUL, 0x1057D00ADF339D8EUL, 0x1456EC2D76564B6BUL, 0x1CB486316E8BBB21UL,
            0x1CF1EB6594108D91UL, 0x20FB8B0B28D0B589UL, 0x273B0580DA80B289UL, 0x288D2C83F51BDDB7UL,
            0x2A4D080880410056UL, 0x2A74E3D65702D647UL, 0x309FD7F5912A3C33UL, 0x3379D099433517A3UL,
            0x34076EE87EE40000UL, 0x3C7A706352D15A69UL, 0x3F967E629B8A596BUL, 0x420F14A18D505DD5UL,
            0x439348A92002B9CDUL, 0x45E1F8E727622B0FUL, 0x4AA62D38AC18E8A5UL, 0x4D05000000000000UL,
            0x4E8F7C315B8B9203UL, 0x510808804141403EUL, 0x510808804153C029UL, 0x574AA3BF9B8F54C7UL,
            0x6200018615600F88UL, 0x6D5B8B6E7A3DDD97UL, 0x72516BAC9471F0E3UL, 0x75ACF7050DE9DD75UL,
            0x7808890AEEE13367UL, 0x7992161929F5F503UL, 0x7D5B9EC68375C30BUL, 0x7D68D4E30EFCE6EFUL,
            0x800000000010A26FUL, 0x817231B97E0AE84BUL, 0x88FDF8E066128BF1UL, 0x90A4026A33ACEAA5UL,
            0x974616C75706F502UL, 0x993A4CE1C30918A9UL, 0x99A74D28F0B1D5A3UL, 0xA37121D60ABDBF4DUL,
            0xA9546C7D1CAFD503UL, 0xAAAC54F75A0D393BUL, 0xABC8560EC9D1C9F1UL, 0xB12608D661943D8BUL,
            0xB4DCDD69D87EC8EFUL, 0xB783B29DF686B03BUL, 0xB967BD85504F753FUL, 0xBF79D9FF30FA15FBUL,
            0xC3E8EE6168429C0DUL, 0xD408000001A80000UL, 0xDAEC263A9CFADD49UL, 0xDC1EDEFE8A7F6FDFUL,
            0xDE917003BA3B725FUL, 0xE2D0000C30AB007CUL, 0xE9B480FE5E62D031UL, 0xEC935FCF2AFDC047UL,
            0xF1DC16AA68ADE625UL, 0xF746341656761696UL, 0xFDDA8BF60590E119UL,
        };

        /// <summary>The capture's surveyed LEVEL GUIDs (real actor channels, ch ≥ 3):
        /// the dominant value only (269/274 reads — the singletons are misaligned
        /// survey reads). The widened guard's second signal.</summary>
        public static readonly HashSet<ulong> KnownLevelObjectIds = new()
        {
            0xE42F6AFE6AC5E219UL,
        };

        /// <summary>
        /// The SNA-trial validation guard (widened 2026-09-20): a real spawn header's
        /// ARCHETYPE GUID (the 2nd read) must be a known class archetype, OR the LEVEL
        /// GUID (the 3rd read) must be a known level; all three GUIDs must be valid
        /// (ObjectId != 0 — the trial reader can decode zeros out of garbage bits).
        /// The archetype-only form false-negatives on 85 merged groups whose real SNAs
        /// carry archetypes absent from the survey (the survey's own SNA triples are
        /// incomplete — sna_trial_guard_diag.txt "false negatives to fix: 85"); the level
        /// is a second strong discriminator: every false-positive SNA on pure-block-stream
        /// content decodes a garbage level, while the real ones carry the surveyed level.
        /// The transform's has-bits are NOT validated: they vary per capture (ch117 seq955:
        /// loc/rot/scale all set; the pawn fixture: only location), so they carry no
        /// discrimination signal.
        /// </summary>
        public static bool IsValidSpawnHeader(SerializeNewActorHeader sna)
        {
            if (sna.Archetype.ObjectId == 0 && sna.Level.ObjectId == 0)
            {
                // The 1-GUID form (ReadSerializeNewActor's early-exit branch): only returned
                // when the actor GUID carries ServerId=0/Randomizer=0 (a wire-structural
                // marker, not garbage), so validity is the actor GUID alone — the archetype
                // is resolved from the exports-fragment path on the client, never serialized.
                return sna.Actor.ObjectId != 0;
            }
            return sna.Actor.ObjectId != 0
                && sna.Archetype.ObjectId != 0
                && sna.Level.ObjectId != 0
                && (KnownArchetypeObjectIds.Contains(sna.Archetype.ObjectId)
                    || KnownLevelObjectIds.Contains(sna.Level.ObjectId));
        }

        /// <summary>
        /// Reads the spawn transform tail (3929..4011, 82 bits in the genuine stream):
        /// loc (vector codec) + rot-has + scale-has + vel-has, then the (zero-width) documented
        /// residual gap. The genuine capture has no residual — content blocks follow immediately.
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
        ///
        /// P6.1c (2026-09-29) — the 1-GUID form. sub_4285F10's asm (0x42860f3..0x4286110 and
        /// 0x42862c9..0x42862d6) gates the archetype/level/transform reads on the actor GUID's
        /// ServerId+Randomizer qword: the full-SNA path requires that qword non-zero with its
        /// bit 0 clear (plus bunch+40 bit 0 clear). Actors whose archetype is resolved from the
        /// exports-fragment path (RegisterNetGUIDFromPath_Client) serialize ServerId=0 /
        /// Randomizer=0 — their SNA reads ONE 128-bit GUID and returns. Trace evidence: the
        /// 209-bit open bunches log SNA ret Pos=128 (114 entries / 115 rets, Total=209) and the
        /// client then applies ONE 71-bit ActorRootRepLayout block (the bIsActor=1 header) with
        /// zero property reads — 128 + 2 + 8 + 71 = 209 exactly. The pre-fix 3-GUID read
        /// mis-decoded the block bytes as "archetype + level + transform" GUIDs (the
        /// pseudo-archetype 0x088000000000123B artifact).
        /// </summary>
        public static SerializeNewActorHeader ReadSerializeNewActor(ref Ue5BitReader r)
        {
            FIntrepidNetworkGUID actor = IntrepidNetGuid.Read(ref r);
            if (actor.ServerId == 0 && actor.Randomizer == 0)
            {
                // 1-GUID form: the archetype/level/transform are not on the wire.
                return new SerializeNewActorHeader(actor, default, default, default);
            }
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
}
