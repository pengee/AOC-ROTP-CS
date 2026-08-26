using System.Text;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// T1 (2026-08-15): the REAL V3 topology of the captured pawn ActorOpen, decoded directly
    /// from the reassembled ch78/ch94/ch111 fixtures.
    ///
    /// METHOD (all positions proven, not guessed):
    ///  - The session Randomizer is constant per capture (0x394B2249) and ServerId 0x3D, so
    ///    every full 128-bit FIntrepidNetworkGUID on the wire is locatable by pattern search.
    ///    9 sub-object GUIDs anchor the whole region (ObjectId start bits):
    ///        883, 1030, 1166, 1372, 2048, 2348, 2736, 2893, 3242
    ///    with ObjectIds actor+{2,0,2,6,8,10,12,14,16} — the real server allocates the pawn's
    ///    sub-objects as a stride-2 GUID block off the pawn ObjectId.
    ///  - ch78/ch94/ch111 (619 B / 4950 bits each) share IDENTICAL anchor positions; the only
    ///    differing bits cluster in per-player value slots (verified via cross-channel XOR).
    ///  - Tail structure of the stably-named blocks B5/B7/B9 is
    ///        [hdr 2][GUID 128][bStablyNamed=1][SIP(payloadBits)][payload]
    ///    with canonical LSB-continuation SIPs; B9's payload closes the stream at exactly
    ///    bit 4950 (= ContentBits from the reassembler — walk-independent).
    ///
    /// SUPERSEDES: the "postV3@2656 root property stream" and the "72-bit compressed NEW ref"
    /// readings of this fixture — both were misparses of overlapping bits of the V3 block
    /// stream (the earlier ContentBlockReader walk garbage-cascaded at the first [1][0] block
    /// and stopped at 2656; the h10/h15 "handles" were phantom).
    ///
    /// Output: Debugging/output/pawn_topology_dump.md (per-channel params + C# constants for
    /// the PawnSpawnTemplate transcription).
    /// </summary>
    public class PawnSpawnTopologyTests
    {
        private readonly ITestOutputHelper _output;
        public PawnSpawnTopologyTests(ITestOutputHelper output) => _output = output;

        private static string OutputDir
        {
            get
            {
                foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                    for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                        if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                            return Path.Combine(d.FullName, "Debugging", "output");
                return Path.Combine(Path.GetTempPath(), "pawn-topology");
            }
        }

        // ── Proven segmentation (bit offsets in the 4950-bit export-stripped stream) ──
        private const int ContentBits = 4950;               // 619 B byte-padded
        private const int SnaActor = 0;                     // 0..128    param (pawn GUID)
        private const int SnaArchetype = 128;               // 128..256  const
        private const int SnaLevel = 256;                   // 256..384  const
        private const int TransformStart = 384;             // ..680     loc(param)+rot(yaw param)+scale/vel(const)
        private const int ResidualStart = 680;              // 680..807  param (127b, SNA-caller field)
        private const int ResidualBits = 127;
        private const int V3Start = 807;

        // Block 0: [1][0] header + per-player 64-bit content hash + const tail.
        private const int S0Hash = 809;                     // 809..873  param (64b content hash)
        private const int S0Tail = 873;                     // 873..881  const (8b)

        // GUID-bearing blocks: hdr at guid-2, guid 128 bits, then a tail.
        // (guidStart, deltaFromActorObjectId, tailStart)
        private static readonly (int Guid, int Delta, int Tail)[] Blocks =
        [
            ( 883,  2, 1011),   // B1 tail 1011..1028 (17b const)
            (1030,  0, 1158),   // B2 tail 1158..1164 (6b const)
            (1166,  2, 1294),   // B3 tail 1294..1370 (76b const)
            (1372,  6, 1500),   // B4 tail 1500..2046 (378b const prefix ..1878, then 168b param ..2046)
            (2048,  8, 2176),   // B5 [st=1][SIP(153)][153b const payload] -> 2346
            (2348, 10, 2476),   // B6 tail 2476..2734 (26b const, 148b param 2502..2650, 84b const)
            (2736, 12, 2864),   // B7 [st=1][SIP(18)][18b const payload] -> 2891
            (2893, 14, 3021),   // B8 tail 3021..3240 (219b const)
            (3242, 16, 3370),   // B9 [st=1][SIP(1563)][1563b const payload] -> 4950 EXACT
        ];

        private const int B4ParamStart = 1878;              // 1878..2046 (168b per-player)
        private const int B6ParamStart = 2502;              // 2502..2650 (148b per-player)
        private const int B6PostConst = 2652;               // 2652..2734 (82b const)

        // Verified tail closures: (tailStart, stablyBit, sipValue, payloadStart)
        private static readonly (int Tail, int Sip, int PayloadStart, int PayloadEnd)[] StablyClosures =
        [
            (2176, 153,   2193,  2346),   // B5
            (2864,  18,   2873,  2891),   // B7
            (3370, 1563,  3387,  4950),   // B9 — closes the stream at ContentBits
        ];

        private const ulong ArchetypeObj = 0x6D5B8B6E7A3DDD97UL;
        private const ulong LevelObj = 0xE42F6AFE6AC5E219UL;
        private const uint SessionServerId = 0x3D;

        [Fact]
        public void Ch78_Topology_DecodesAndCloses()
        {
            var topo = Decode(78);
            Assert.Equal(619 * 8, topo.ContentBits); // byte-padded file; true content = 4950, proven by B9 closure
            Assert.Equal(V3Start, topo.V3Start);
            Assert.All(topo.Anchors, a => Assert.Equal(SessionServerId, a.Srv));
            Assert.All(topo.Anchors, a => Assert.Equal(topo.Randomizer, a.Rnd));
            Assert.Equal(0x394B2249u, topo.Randomizer);
            Assert.Equal(ArchetypeObj, topo.Archetype.ObjectId);
        }

        [Fact]
        public void Siblings_ShareAnchorsAndConstants()
        {
            var ch78 = Decode(78);
            foreach (int ch in new[] { 94, 111 })
            {
                var t = Decode(ch);
                Assert.Equal(ch78.ContentBits, t.ContentBits);
                Assert.Equal(ch78.V3Start, t.V3Start);
                Assert.Equal(ch78.Randomizer, t.Randomizer);

                // Same GUID slots at the same bit positions, values = own actor + same deltas.
                for (int i = 0; i < Blocks.Length; i++)
                {
                    Assert.Equal(Blocks[i].Guid, t.Anchors[i].ObjStart);
                    Assert.Equal(t.Actor.ObjectId + (ulong)Blocks[i].Delta, t.Anchors[i].Obj);
                }

                // Class-constant regions are bit-identical across players.
                foreach ((int lo, int hi) in ConstantRegions(t.LocBits, t.RotEnd))
                {
                    Assert.True(BitRangeEqual(ch78.Data, t.Data, lo, hi),
                        $"const region [{lo}..{hi}) differs between ch78 and ch{ch}");
                }
            }
        }

        [Fact]
        public void DumpTemplateConstants()
        {
            var sb = new StringBuilder();
            sb.AppendLine("# Pawn spawn topology dump (2026-08-15, T1)");
            sb.AppendLine();
            foreach (int ch in new[] { 78, 94, 111 })
            {
                var t = Decode(ch);
                sb.AppendLine($"## ch{ch}: actor=0x{t.Actor.ObjectId:X} srv=0x{t.Actor.ServerId:X} rnd=0x{t.Randomizer:X} " +
                              $"loc=({t.LocX},{t.LocY},{t.LocZ})cm numBits={t.LocBits} locEnd={393 + 3 * t.LocBits} rotEnd={t.RotEnd}");
                sb.AppendLine($"  Hash64            = 0x{t.Hash64:X16}");
                sb.AppendLine($"  LocRaw            = ({t.LocRawX},{t.LocRawY},{t.LocRawZ}) numBits={t.LocBits}");
                sb.AppendLine($"  RotHex            = \"{t.RotHex}\"");
                sb.AppendLine($"  Residual127Hex    = \"{t.ResidualHex}\"");
                sb.AppendLine($"  B4Param168Hex     = \"{t.B4ParamHex}\"");
                sb.AppendLine($"  B6Param148Hex     = \"{t.B6ParamHex}\"");
                sb.AppendLine();
            }

            var ch78 = Decode(78);
            sb.AppendLine("## C# constants (PawnSpawnTemplate transcription source, ch78)");
            sb.AppendLine("```csharp");
            void Const(string name, int lo, int hi)
                => sb.AppendLine($"internal static readonly byte[] {name} = FromHex(\"{HexRange(ch78.Data, lo, hi)}\"); // [{lo}..{hi}) {hi - lo}b");
            Const("ArchetypeGuidConst", SnaArchetype, SnaLevel);
            Const("LevelGuidConst", SnaLevel, TransformStart);
            Const("LocPrefixConst", TransformStart, 393);
            Const("ScaleVelConst", ch78.RotEnd, ResidualStart);
            Const("S0TailConst", S0Tail, S0Tail + 8);
            Const("B1TailConst", 1011, 1028);
            Const("B2TailConst", 1158, 1164);
            Const("B3TailConst", 1294, 1370);
            Const("B4PreConst", 1500, B4ParamStart);
            Const("B5StablyHeader", 2176, 2193);
            Const("B5PayloadConst", 2193, 2346);
            Const("B6PreConst", 2476, B6ParamStart);
            Const("B6PostConst", B6PostConst, 2734);
            Const("B7StablyHeader", 2864, 2873);
            Const("B7PayloadConst", 2873, 2891);
            Const("B8TailConst", 3021, 3240);
            Const("B9StablyHeader", 3370, 3387);
            Const("B9PayloadConst", 3387, 4950);
            sb.AppendLine("```");
            sb.AppendLine();
            sb.AppendLine("## Header bits before each GUID anchor");
            foreach (var (g, d, _) in Blocks)
                sb.AppendLine($"  @{g - 2} (delta +{d}): hdr={ReadBit(ch78.Data, g - 2)}{ReadBit(ch78.Data, g - 1)}");

            string path = Path.Combine(OutputDir, "pawn_topology_dump.md");
            Directory.CreateDirectory(OutputDir);
            File.WriteAllText(path, sb.ToString());
            _output.WriteLine($"wrote {path}");
        }

        /// <summary>
        /// Decode a channel's per-player profile from its fixture (test-side param source for
        /// the sibling BitDiff gates; the EMITTER itself never reads fixtures).
        /// </summary>
        public static PawnSpawnTemplate.Profile DecodeProfile(int ch)
        {
            var t = Decode(ch);
            return new PawnSpawnTemplate.Profile(
                t.LocRawX, t.LocRawY, t.LocRawZ, t.Hash64,
                Convert.FromHexString(t.RotHex),
                Convert.FromHexString(t.ResidualHex),
                Convert.FromHexString(t.B4ParamHex),
                Convert.FromHexString(t.B6ParamHex));
        }

        // ── decode model ─────────────────────────────────────────────────────────────

        private sealed record Topo(
            byte[] Data,
            int ContentBits,
            (int ObjStart, ulong Obj, uint Srv, uint Rnd)[] Anchors,
            FIntrepidNetworkGUID Actor,
            FIntrepidNetworkGUID Archetype,
            uint Randomizer,
            int V3Start,
            int LocBits,
            int RotEnd,                     // rot region [393+3*LocBits .. RotEnd) is per-player
            string RotHex,                  // raw rot bits (has + per-component flag[+16b])
            long LocRawX, long LocRawY, long LocRawZ,
            double LocX, double LocY, double LocZ,
            ulong Hash64,
            string ResidualHex, string B4ParamHex, string B6ParamHex);

        private static Topo Decode(int ch)
        {
            byte[] data = File.ReadAllBytes(Path.Combine(OutputDir, $"captured_pawn_spawn_reassembled_ch{ch}.bin"));
            int total = data.Length * 8;
            Assert.Equal(619, data.Length);

            // SNA
            var r = new Ue5BitReader(data, total);
            r.SetBunchEnd(total);
            var actor = ReadGuid(data, SnaActor);
            var arch = ReadGuid(data, SnaArchetype);
            var level = ReadGuid(data, SnaLevel);
            Assert.Equal(ArchetypeObj, arch.ObjectId);
            Assert.Equal(LevelObj, level.ObjectId);

            // Transform via the verified reader (lands at ResidualStart).
            var rt = new Ue5BitReader(data, total);
            rt.Position = TransformStart;
            rt.SetBunchEnd(total);
            // mirror SpawnHeaderReader.ReadSpawnTransformTail but capture field widths
            int p0 = rt.Position;
            bool hasLoc = ReadVec(ref rt, out double lx, out double ly, out double lz, out int locBits, out long rX, out long rY, out long rZ);
            Assert.True(hasLoc);
            bool hasRot = rt.ReadBit() != 0;
            Assert.True(hasRot);
            // sub_14436C0 quantized components: flag(1) [+16b]. Record presence + raw values;
            // the present-set is per-channel data (ch78: yaw only, 330.47deg).
            bool pitchHas = rt.ReadBit() != 0;
            ushort pitch = pitchHas ? (ushort)rt.ReadBits(16) : (ushort)0;
            bool yawHas = rt.ReadBit() != 0;
            ushort yaw = yawHas ? (ushort)rt.ReadBits(16) : (ushort)0;
            bool rollHas = rt.ReadBit() != 0;
            ushort roll = rollHas ? (ushort)rt.ReadBits(16) : (ushort)0;
            bool hasScale = ReadVec(ref rt, out double sx, out double sy, out double sz, out _, out _, out _, out _);
            Assert.True(hasScale, $"scale absent at pos {rt.Position} (locBits={locBits}, pitch={pitchHas}/{pitch}, yaw={yawHas}/{yaw}, roll={rollHas}/{roll})");
            Assert.Equal(1.5, sx, 12); // ch78 pawn scale = 1.5 (full-precision doubles)
            Assert.Equal(1.5, sy, 12);
            Assert.Equal(1.5, sz, 12);
            bool hasVel = ReadVec(ref rt, out _, out _, out _, out _, out _, out _, out _);
            Assert.False(hasVel);
            Assert.Equal(ResidualStart, rt.Position);
            int rotEnd = ResidualStart - 195;   // scale(1+1+192)+vel(1) = 195 const bits; rot = [locEnd..rotEnd)
            string rotHex = HexRange(data, 393 + 3 * locBits, rotEnd);
            _ = p0;

            // Residual
            rt.Position += ResidualBits;
            Assert.Equal(V3Start, rt.Position);

            // Anchors
            var anchors = new (int, ulong, uint, uint)[Blocks.Length];
            for (int i = 0; i < Blocks.Length; i++)
            {
                var g = ReadGuid(data, Blocks[i].Guid);
                anchors[i] = (Blocks[i].Guid, g.ObjectId, g.ServerId, g.Randomizer);
                Assert.Equal(actor.ObjectId + (ulong)Blocks[i].Delta, g.ObjectId);
                Assert.Equal(actor.ServerId, g.ServerId);
                Assert.Equal(actor.Randomizer, g.Randomizer);
            }

            // Verified stably closures (B5/B7/B9)
            foreach (var (tail, sip, payloadStart, payloadEnd) in StablyClosures)
            {
                Assert.Equal(1, ReadBit(data, tail));
                var rs = new Ue5BitReader(data, total);
                rs.Position = tail + 1;
                rs.SetBunchEnd(total);
                ulong? v = rs.ReadSip();
                Assert.NotNull(v);
                Assert.Equal((ulong)sip, v!.Value);
                Assert.Equal(payloadStart, rs.Position);
                Assert.Equal(payloadEnd, payloadStart + sip);
            }

            return new Topo(
                data, total, anchors,
                actor,
                arch,
                actor.Randomizer,
                V3Start,
                locBits,
                rotEnd,
                rotHex,
                rX, rY, rZ,
                lx, ly, lz,
                ReadBits64(data, S0Hash, 64),
                HexRange(data, ResidualStart, V3Start),
                HexRange(data, B4ParamStart, 2046),
                HexRange(data, B6ParamStart, B6PostConst));
        }

        /// <summary>Class-constant regions (SNA archetype/level, loc prefix, scale+vel, block headers and tails).</summary>
        private static IEnumerable<(int, int)> ConstantRegions(int locBits, int rotEnd)
        {
            yield return (SnaArchetype, SnaLevel);           // archetype GUID
            yield return (SnaLevel, TransformStart);         // level GUID
            yield return (TransformStart, 393);              // loc has+q+prefix
            yield return (rotEnd, ResidualStart);            // scale (3x double 1.0) + vel has=0
            yield return (V3Start, S0Hash);                  // S0 [1][0] header
            yield return (S0Tail, Blocks[0].Guid - 2);
            yield return (881, 883);                         // B1 hdr
            yield return (1011, 1028);
            yield return (1028, 1030);                       // B2 hdr
            yield return (1158, 1164);
            yield return (1164, 1166);                       // B3 hdr
            yield return (1294, 1370);
            yield return (1370, 1372);                       // B4 hdr
            yield return (1500, B4ParamStart);
            yield return (2046, 2048);                       // B5 hdr
            yield return (2176, 2193);                       // B5 st+SIP(153)
            yield return (2193, 2346);                       // B5 payload
            yield return (2346, 2348);                       // B6 hdr
            yield return (2476, B6ParamStart);
            yield return (B6PostConst, 2734);
            yield return (2734, 2736);                       // B7 hdr
            yield return (2864, 2873);                       // B7 st+SIP(18)
            yield return (2873, 2891);                       // B7 payload
            yield return (2891, 2893);                       // B8 hdr
            yield return (3021, 3240);
            yield return (3240, 3242);                       // B9 hdr
            yield return (3370, 3387);                       // B9 st+SIP(1563)
            yield return (3387, 4950);                       // B9 payload
        }

        // ── bit helpers (LSB-first, UE5 semantics) ───────────────────────────────────

        private static int ReadBit(byte[] d, int pos) => (d[pos >> 3] >> (pos & 7)) & 1;

        private static ulong ReadBits64(byte[] d, int pos, int n)
        {
            ulong v = 0;
            for (int i = 0; i < n; i++)
                if (ReadBit(d, pos + i) != 0) v |= 1UL << i;
            return v;
        }

        private static FIntrepidNetworkGUID ReadGuid(byte[] d, int pos)
            => new()
            {
                ObjectId = ReadBits64(d, pos, 64),
                ServerId = (uint)ReadBits64(d, pos + 64, 32),
                Randomizer = (uint)ReadBits64(d, pos + 96, 32),
            };

        /// <summary>Pack [lo,hi) bits LSB-first into bytes and return uppercase hex (writer-symmetric).</summary>
        private static string HexRange(byte[] d, int lo, int hi)
        {
            var bytes = new byte[(hi - lo + 7) / 8];
            for (int i = 0; i < hi - lo; i++)
                if (ReadBit(d, lo + i) != 0) bytes[i >> 3] |= (byte)(1 << (i & 7));
            return Convert.ToHexString(bytes);
        }

        private static bool BitRangeEqual(byte[] a, byte[] b, int lo, int hi)
        {
            for (int i = lo; i < hi; i++)
                if (ReadBit(a, i) != ReadBit(b, i)) return false;
            return true;
        }

        /// <summary>Mirror of SpawnHeaderReader.ReadVector that also captures raw components.</summary>
        private static bool ReadVec(ref Ue5BitReader r, out double x, out double y, out double z,
            out int numBits, out long rawX, out long rawY, out long rawZ)
        {
            x = y = z = 0; numBits = 0; rawX = rawY = rawZ = 0;
            if (r.ReadBit() == 0) return false;
            if (r.ReadBit() == 0)
            {
                x = BitConverter.Int64BitsToDouble((long)r.ReadBits(64));
                y = BitConverter.Int64BitsToDouble((long)r.ReadBits(64));
                z = BitConverter.Int64BitsToDouble((long)r.ReadBits(64));
                return true;
            }
            uint prefix = r.ReadSerializeInt(128);
            bool useScale = (prefix >> 6) != 0;
            numBits = (int)(prefix & 0x3F);
            if (numBits != 0)
            {
                rawX = Sdec(r.ReadBits(numBits), numBits);
                rawY = Sdec(r.ReadBits(numBits), numBits);
                rawZ = Sdec(r.ReadBits(numBits), numBits);
                double s = useScale ? 10.0 : 1.0;
                x = rawX / s; y = rawY / s; z = rawZ / s;
            }
            else if (useScale)
            {
                x = BitConverter.Int64BitsToDouble((long)r.ReadBits(64));
                y = BitConverter.Int64BitsToDouble((long)r.ReadBits(64));
                z = BitConverter.Int64BitsToDouble((long)r.ReadBits(64));
            }
            else
            {
                x = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
                y = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
                z = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
            }
            return true;
        }

        private static long Sdec(ulong raw, int n)
        {
            ulong sign = 1UL << (n - 1);
            return (long)(raw ^ sign) - (long)sign;
        }
    }
}
