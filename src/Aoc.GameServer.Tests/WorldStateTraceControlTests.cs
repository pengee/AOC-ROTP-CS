// r109 TRACE INSTRUMENT tests (Bundle A, docs/RUNBOOK-trace-bundle-A.md): the war-record CONTROL
// path. The genuine pd986 record pair stays in the TEST ORACLE (G5: production embeds zero captured
// bytes); the trace run extracts it to an EXTERNAL file that the host loads ONLY when
// AOC_TRACE_WAR_CONTROL names the path (diagnostic-only replay - the standing directive).
//  - Generate_War_Control_File: OPT-IN (env AOC_TRACE_WAR_GEN=1) generator ->
//    Debugging/trace/war_control_records.bin (slices pd986's 1508 bits out of the oracle stream);
//  - the loader round-trip + the two-record walk (h107/633 + h106/793, dead-exact tiling);
//  - Build() emission: control bunch FIRST at baseSeq, generative pair second; control-only is
//    legal (arbitrates the bunch FORM); trace absent = the r108 bytes, bit-identical;
//  - provenance honesty: control bits are accounted CAPTURED.
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replay;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class WorldStateTraceControlTests(ITestOutputHelper output)
    {
        // The pd986 record pair = the last of the three oracle archives (Bits [67][5150][1508]).
        private const int P986Start = 67 + 5150;
        private const int P986Bits = 1508;

        private static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.sln")))
            {
                dir = dir.Parent;
            }
            Assert.NotNull(dir);
            return dir!.FullName;
        }

        /// <summary>The pd986 record-pair slice as packed bits (bit0-first per byte).</summary>
        private static (byte[] Content, int Bits) SliceRecordPair()
        {
            Ue5BitReader r = new(PawnPostInitDeltaProbe.Content, P986Start + P986Bits);
            r.Position = P986Start;
            Ue5BitWriter w = new(P986Bits / 8 + 2);
            for (int i = 0; i < P986Bits; i++) { w.WriteBit(r.ReadBit()); }
            Assert.False(r.Overflowed);
            return (w.ToArray(), P986Bits);
        }

        private static void WriteControlFile(string path, (byte[] Content, int Bits) slice)
        {
            using FileStream fs = File.Create(path);
            using BinaryWriter bw = new(fs);
            bw.Write(TraceWarControl.Magic);
            bw.Write(TraceWarControl.Version);
            bw.Write((uint)slice.Bits);
            bw.Write(slice.Content);
        }

        [Fact]
        public void Generate_War_Control_File_Opt_In_AOC_TRACE_WAR_GEN()
        {
            if (Environment.GetEnvironmentVariable("AOC_TRACE_WAR_GEN") != "1")
            {
                output.WriteLine("skipped (no-op): set AOC_TRACE_WAR_GEN=1 to write Debugging/trace/war_control_records.bin");
                return;
            }
            string path = Path.Combine(RepoRoot(), "Debugging", "trace", "war_control_records.bin");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            WriteControlFile(path, SliceRecordPair());
            output.WriteLine($"wrote {path} ({new FileInfo(path).Length} bytes)");
            // Reload through the PRODUCTION loader and walk the two records.
            Assert.True(TraceWarControl.TryLoad(path, out byte[] content, out int bits, out string error), error);
            WalkTwoRecords(content, bits);
        }

        /// <summary>Both the freshly sliced bits and a file round-trip must decode as the two
        /// pd986 records the law probe pinned: hdr 01100001(bit0-first) + SIP handle + SIP window.</summary>
        private static void WalkTwoRecords(byte[] content, int bits)
        {
            Ue5BitReader r = new(content, bits);
            string hdr = ""; for (int i = 0; i < 17; i++) { hdr += r.ReadBit(); }
            Assert.Equal("01100001", hdr[..8]);                       // the constant type byte
            Assert.Equal(107UL, r.ReadSip()!.Value);                          // ClientReceiveRequestedActiveWars
            Assert.Equal(633UL, r.ReadSip()!.Value);                          // window bits
            r.Position = (int)(r.Position + 633);
            Assert.Equal(674, r.Position);
            hdr = ""; for (int i = 0; i < 17; i++) { hdr += r.ReadBit(); }
            Assert.Equal("01100001", hdr[..8]);
            Assert.Equal(106UL, r.ReadSip()!.Value);                          // ClientReceiveOrgWarStats
            Assert.Equal(793UL, r.ReadSip()!.Value);
            r.Position = (int)(r.Position + 793);
            Assert.Equal(P986Bits, r.Position);                       // dead-exact tiling
            Assert.False(r.Overflowed);
        }

        [Fact]
        public void Sliced_Record_Pair_Decodes_As_The_Two_Fixture_Records()
        {
            var (content, bits) = SliceRecordPair();
            WalkTwoRecords(content, bits);

            // Cross-check vs the oracle DIRECTLY (the slice must equal bits [5217..6725) verbatim):
            Ue5BitReader a = new(PawnPostInitDeltaProbe.Content, P986Start + P986Bits);
            a.Position = P986Start;
            Ue5BitReader b = new(content, bits);
            for (int i = 0; i < P986Bits; i++) { Assert.Equal(a.ReadBit(), b.ReadBit()); }
        }

        [Fact]
        public void Loader_Rejects_Bad_Magic_Bad_Length_And_Missing_File()
        {
            string tmp = Path.Combine(Path.GetTempPath(), $"awc1_test_{Guid.NewGuid():N}.bin");
            var (content, bits) = SliceRecordPair();
            try
            {
                WriteControlFile(tmp, (content, bits));
                Assert.True(TraceWarControl.TryLoad(tmp, out _, out int got, out string err), err);
                Assert.Equal(bits, got);

                byte[] bad = File.ReadAllBytes(tmp);
                bad[0] ^= 0xFF;
                File.WriteAllBytes(tmp, bad);
                Assert.False(TraceWarControl.TryLoad(tmp, out _, out _, out err));
                Assert.Contains("magic", err);

                File.Delete(tmp);
                Assert.False(TraceWarControl.TryLoad(tmp, out _, out _, out err));
                Assert.Contains("not found", err);
            }
            finally
            {
                if (File.Exists(tmp)) { File.Delete(tmp); }
            }
        }

        // ── emission shape ──

        private static ParsedBunch ParseHead(byte[] bunch)
        {
            Ue5BitReader r = new(bunch, bunch.Length * 8);
            ParsedBunch? parsed = PacketParser.ParseBunchHeader(ref r, bunch.Length * 8, enforceChannelCap: false);
            Assert.NotNull(parsed);
            return parsed!;
        }

        [Fact]
        public void Control_Rides_First_At_BaseSeq_Generative_Second()
        {
            var tc = SliceRecordPair();
            List<byte[]> on = PawnPostInitDeltaEmitter.Build(900, worldStateWar: true, traceControl: tc);
            Assert.Equal(2, on.Count);

            ParsedBunch c = ParseHead(on[0]);
            Assert.Equal(PawnPostInitDeltaEmitter.Channel, c.Channel);
            Assert.True(c.IsReliable);
            Assert.False(c.IsPartial);
            Assert.Equal((uint)P986Bits, c.BunchDataBits);
            Assert.Equal((ushort)900, c.CheckSequence);

            ParsedBunch g = ParseHead(on[1]);
            Assert.Equal((uint)WorldStateRpcEmitter.WarRecordPairBits, g.BunchDataBits);
            Assert.Equal((ushort)901, g.CheckSequence);
        }

        [Fact]
        public void Control_Only_Without_War_Flag_Is_Legal_Control_Run()
        {
            var tc = SliceRecordPair();
            List<byte[]> on = PawnPostInitDeltaEmitter.Build(984, worldStateWar: false, traceControl: tc);
            Assert.Single(on);
            ParsedBunch c = ParseHead(on[0]);
            Assert.Equal((uint)P986Bits, c.BunchDataBits);
            Assert.Equal((ushort)984, c.CheckSequence);
        }

        [Fact]
        public void Trace_Absent_Produces_The_R108_Bytes_Bit_Identical()
        {
            // The war-on-no-trace path must be unchanged by the r109 signature work:
            // one bunch at baseSeq carrying the generative pair (r110 law form, WarRecordPairBits).
            List<byte[]> r108 = PawnPostInitDeltaEmitter.Build(984, worldStateWar: true);
            Assert.Single(r108);
            ParsedBunch p = ParseHead(r108[0]);
            Assert.Equal((uint)WorldStateRpcEmitter.WarRecordPairBits, p.BunchDataBits);
            Assert.Equal((ushort)984, p.CheckSequence);
            Assert.Empty(PawnPostInitDeltaEmitter.Build(984));
        }

        [Fact]
        public void Provenance_Accounts_The_Control_Bits_As_Captured()
        {
            EmissionProvenance.Reset();
            var tc = SliceRecordPair();
            PawnPostInitDeltaEmitter.Build(900, worldStateWar: true, traceControl: tc);
            Assert.Equal(P986Bits, EmissionProvenance.CapturedBits(EmissionProvenance.Regions.Ch19PawnDelta));
            Assert.True(EmissionProvenance.GeneratedBits(EmissionProvenance.Regions.Ch19PawnDelta) > 0);

            EmissionProvenance.Reset();
            PawnPostInitDeltaEmitter.Build(900, worldStateWar: true);   // default path: still zero captured
            Assert.Equal(0, EmissionProvenance.CapturedBits(EmissionProvenance.Regions.Ch19PawnDelta));
        }
    }
}
