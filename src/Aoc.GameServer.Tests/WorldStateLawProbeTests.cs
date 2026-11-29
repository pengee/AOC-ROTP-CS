// WORLD-STATE FIDELITY F1a (2026-11-27): the law probe over the registry oracles.
// Reads the [0][1] RPC-CALL blocks out of the captured continuation (reader-side oracle
// use of the captured bytes - the standing directive) and pins:
//  - the RPC HANDLES (the fixed-11-bit field, >>1) for siege / node / wars / org-stats;
//  - the block tiling (blocks tile each archive exactly);
//  - the value-region geometry per RPC (for the layout pin against the SDK struct order).
// Findings graduate into WorldStateFidelityTests + the emitter constants.
using Aoc.GameServer.Protocol.Emit;   // the Oracle probes keep the production FQNs (G5 convention)
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class WorldStateLawProbeTests(ITestOutputHelper output)
    {
        private const uint MaxHandle = 2048;   // PcPostOpenPropertyEmitter.PcMaxHandle

        private readonly record struct RpcBlock(int StartBit, int BlockBits, uint Handle,
            int ValueStart, int ValueBits);

        /// <summary>Inverse of WriteRpcBlock's header: [0][1] + cont-chunked blockBits
        /// (7-bit cont groups carry 7 value bits, the final 7-bit group carries 6 - the
        /// cont bit is bit0 of every group) + SerializeIntFull(handle&lt;&lt;1, 2048) + SIP.</summary>
        private static RpcBlock ReadRpcBlock(ref Ue5BitReader r)
        {
            int start = r.Position;
            Assert.Equal(0, r.ReadBit());
            Assert.Equal(1, r.ReadBit());
            uint blockBits = 0; int shift = 0;
            while (true)
            {
                uint g = (uint)r.ReadBits(7);
                uint cont = g & 1;
                blockBits |= (g >> 1) << shift;
                if (cont == 0) break;
                blockBits |= (uint)r.ReadBit() << (shift + 6);
                shift += 7;
            }
            uint handle2 = r.ReadSerializeIntFull(MaxHandle);
            int valueBits = (int)(r.ReadSip() ?? 0xFFFFFFFF);
            int valueStart = r.Position;
            return new RpcBlock(start, (int)blockBits, handle2 >> 1, valueStart, valueBits);
        }

        private readonly record struct PawnBlock(ulong Handle, int WinStart, int WinBits);

        /// <summary>LEGACY artifact framing (superseded by the r110 law — see the fixture
        /// read-back in Pawn_Tail_986_Carries_Wars_And_OrgStats). The "17-bit header" is a
        /// REINTERPRETATION: true record = [0][1][SIP N][7-bit handle][SIP paramBits][params],
        /// and 17+8 == 2+16+7, so this decoder lands on the same handle/paramBits offsets and
        /// tiles the fixture identically — kept only as a cross-check of the new read.</summary>
        private static PawnBlock ReadPawnRpcBlock(ref Ue5BitReader r, int baseBit, int at)
        {
            r.Position = baseBit + at;
            string hdr = ""; for (int i = 0; i < 17; i++) hdr += r.ReadBit();
            Assert.Equal("01100001", hdr[..8]);   // the constant type byte
            ulong handle = r.ReadSip()!.Value;
            int win = (int)r.ReadSip()!.Value;
            return new PawnBlock(handle, r.Position, win);
        }

        private static List<RpcBlock> Walk(byte[] stream, int offset, int totalBits)
        {
            Ue5BitReader r = new(stream, stream.Length * 8);
            r.SetBunchEnd(offset + totalBits);
            r.Position = offset;
            var blocks = new List<RpcBlock>();
            while (r.Position < offset + totalBits)
            {
                RpcBlock b = ReadRpcBlock(ref r);
                blocks.Add(b);
                r.Position = b.ValueStart + b.ValueBits;
            }
            Assert.Equal(offset + totalBits, r.Position);   // exact tiling
            Assert.False(r.Overflowed);
            return blocks;
        }

        private static int PlainStart(int index0)
        {
            int s = 0;
            for (int i = 0; i < index0; i++) s += PcPostInitWindowProbe.PlainBits[i];
            return s;
        }

        [Fact]
        public void Siege_Plains_2_To_15_Share_One_Handle_And_Tile()
        {
            var handles = new HashSet<uint>();
            int total = 0;
            for (int i = 2; i <= 15; i++)
            {
                var blocks = Walk(PcPostInitWindowProbe.PlainContent, PlainStart(i),
                    PcPostInitWindowProbe.PlainBits[i]);
                foreach (var b in blocks) { handles.Add(b.Handle); total++; }
                output.WriteLine($"plain{i + 1} ({PcPostInitWindowProbe.PlainBits[i]}b): "
                    + string.Join(", ", blocks.Select(b => $"h{b.Handle} val@{b.ValueStart - PlainStart(i)}+{b.ValueBits}b")));
            }
            output.WriteLine($"siege plains: {total} blocks, handles = [{string.Join(",", handles)}]");
            // v81c: plains 3-16 = 38 ClientReceiveSiegeSummary (handle 233) + plain16 tail
            // block @1529 = RequestRegisterWithEACServer (handle 369, ZERO-param void RPC).
            Assert.Equal(new uint[] { 233, 369 }, handles.OrderBy(x => x).ToArray());
            Assert.Equal(39, total);
        }

        [Fact]
        public void Plain1_Carries_UpdateGroup_300_And_Actionbar_213()
        {
            // v81c plain1 = ClientUpdateGroup + ClientReceiveActionbarSlotPayload.
            // The group wire handle is 300; its groupless value = 483 b (NOT all-zero:
            // fixture marker bits at +404/+412/+415... - semantics unknown, F1 does not
            // emit a group push; pinned here so any future one starts from the truth).
            var blocks = Walk(PcPostInitWindowProbe.PlainContent, 0, PcPostInitWindowProbe.PlainBits[0]);
            Assert.Equal(2, blocks.Count);
            Assert.Equal(0, blocks[0].StartBit); Assert.Equal(300u, blocks[0].Handle);
            Assert.Equal(483, blocks[0].ValueBits);
            Assert.Equal(527, blocks[1].StartBit); Assert.Equal(213u, blocks[1].Handle);   // r102 law
            Assert.Equal(2493, blocks[1].ValueBits);
        }

        [Fact]
        public void NodeSummary_Empty_Form_Is_429_Bits_Dead_Exact()
        {
            // THE NODESUMMARY WIRE LAW (cracked 2026-11-27; triple-verified: fixture
            // arithmetic + the 11.22 v81d narration (fn=119588, exact pos deltas) + the
            // v81c RPCRET p0/p1 registers). The client's LIVE struct is 17 net fields -
            // the SDK dump (10) is STALE (the 6 scalars @+213 are not in it).
            //   [has 1][Node i64][Layout i64][NodeLevel i32][Culture u4]
            //   [PlotOverview cnt16][AvailableWars cnt16][NodeSkillPoints cnt16]
            //   [A i64][I i32][B i64][b0 u8][b1 u8][b2 u8]
            //   [EvaluatedBuildingCostData cnt16][EvaluatedExpansionCostData cnt16]  = 429 b
            // Unowned/unmaintained node constants (both fixture blocks agree):
            //   Layout=0 Level=0 all counts=0 A=0 I=0 B=MAX_int64 b=0,0,0.
            foreach (int blockRel in new[] { 0, 1387 })
            {
                var b = Walk(PcPostInitWindowProbe.PlainContent, PlainStart(16),
                             PcPostInitWindowProbe.PlainBits[16])
                          .First(x => x.StartBit - PlainStart(16) == blockRel);
                Assert.Equal(429, b.ValueBits);
                Ue5BitReader r = new(PcPostInitWindowProbe.PlainContent, int.MaxValue);
                r.Position = b.ValueStart;
                Assert.Equal(1, r.ReadBit());                          // has
                Assert.Equal(0x5429u, r.ReadBits(64) >> 48);           // Node (design-id family)
                Assert.Equal(0uL, r.ReadBits(64));                     // Layout
                Assert.Equal(0u, r.ReadBits(32));                      // NodeLevel
                Assert.Equal(9u, r.ReadBits(4));                       // Culture
                for (int i = 0; i < 3; i++) Assert.Equal(0u, r.ReadBits(16));
                Assert.Equal(0uL, r.ReadBits(64));
                Assert.Equal(0u, r.ReadBits(32));
                Assert.Equal((ulong)long.MaxValue, r.ReadBits(64));    // no-maintenance sentinel
                Assert.Equal(0u, r.ReadBits(8)); Assert.Equal(0u, r.ReadBits(8)); Assert.Equal(0u, r.ReadBits(8));
                for (int i = 0; i < 2; i++) Assert.Equal(0u, r.ReadBits(16));
                Assert.Equal(b.ValueStart + 429, r.Position);          // dead exact
            }
        }

        [Fact]
        public void Pawn_Windows_Array_Param_Law_Has_Bit_Plus_16b_Count_No_Trailer()
        {
            // TArray RPC param value = [has 1][count 16][elements], NO trailing bit -
            // both pd986 windows decode DEAD-EXACT to the last bit with real readable
            // data (the same law the 11.22 v81d narration shows for ch3 arrays).
            //   FWarDisplayData:      [i64 WarRecordID][u8 phase][3 x i64 dates][FString x2]
            //                         [u16 x2 scores][FGuid 4 x u32]
            //   FOrgWarStatsDisplayData: [FString OrgName][i32 W][i32 L][i32 T]
            // FString bit law: [i32 len incl NUL][len ASCII bytes incl NUL] (ANSI path).
            // Empty-form (what F1 emits): [1][0] = 17 bits.
            int p986 = PawnPostInitDeltaProbe.Bits[0] + PawnPostInitDeltaProbe.Bits[1];
            Ue5BitReader r = new(PawnPostInitDeltaProbe.Content, PawnPostInitDeltaProbe.Content.Length * 8);
            var w = ReadPawnRpcBlock(ref r, p986, 0);
            r.Position = w.WinStart;
            Assert.Equal(1, r.ReadBit());
            Assert.Equal(1u, r.ReadBits(16));                                    // 1 war (v81c {Num=1,Max=4})
            Assert.Equal(0x5429E893A7AD0000UL, r.ReadBits(64));                  // WarRecordID
            Assert.Equal(1u, r.ReadBits(8));                                     // CurrentPhaseIndex
            Assert.Equal(1770392293UL, r.ReadBits(64));                          // DateStarted (unix s)
            Assert.Equal(ulong.MaxValue, r.ReadBits(64));                        // DateEnded = -1
            Assert.Equal(1770395897UL, r.ReadBits(64));                          // DatePhaseStarted
            Assert.Equal("Vhalgadim", ReadNetString(ref r));
            Assert.Equal("Joeva", ReadNetString(ref r));
            Assert.Equal(4u, r.ReadBits(16)); Assert.Equal(0u, r.ReadBits(16));  // scores
            Assert.NotEqual(0uL, r.ReadBits(32) | r.ReadBits(32) | r.ReadBits(32) | r.ReadBits(32));
            Assert.Equal(w.WinStart + w.WinBits, r.Position);                    // dead exact

            var o = ReadPawnRpcBlock(ref r, p986, 674);
            r.Position = o.WinStart;
            Assert.Equal(1, r.ReadBit());
            Assert.Equal(4u, r.ReadBits(16));
            var expect = new[] { ("Miraleth", 0u, 2u, 0u), ("Joeva", 1u, 1u, 0u),
                                 ("Wildport", 1u, 0u, 0u), ("Winstead", 1u, 0u, 0u) };
            foreach (var (name, wi, lo, ti) in expect)
            {
                Assert.Equal(name, ReadNetString(ref r));
                Assert.Equal(wi, r.ReadBits(32)); Assert.Equal(lo, r.ReadBits(32)); Assert.Equal(ti, r.ReadBits(32));
            }
            Assert.Equal(o.WinStart + o.WinBits, r.Position);                    // dead exact
        }

        /// <summary>UE net FString over the bit reader (ANSI path only - UTF-16 fails here).</summary>
        private static string ReadNetString(ref Ue5BitReader r)
        {
            int len = (int)r.ReadBits(32);
            Assert.InRange(len, 0, 4096);
            var chars = new char[Math.Max(0, len - 1)];
            for (int i = 0; i < len - 1; i++) chars[i] = (char)r.ReadBits(8);
            r.ReadBits(8);   // the NUL included in len
            return new string(chars);
        }

        [Fact]
        public void Ch3_Block_Hdr_Positions_Match_V81c()
        {
            // Permanent pin of the WriteRpcBlock inverse against the v81c "blocks (HDR pos)" column.
            var p14 = Walk(PcPostInitWindowProbe.PlainContent, PlainStart(13), PcPostInitWindowProbe.PlainBits[13]);
            Assert.Equal(new int[] { 0, 1529, 3058, 4571, 6076 }, p14.Select(b => b.StartBit - PlainStart(13)).ToArray());
            var p17 = Walk(PcPostInitWindowProbe.PlainContent, PlainStart(16), PcPostInitWindowProbe.PlainBits[16]);
            Assert.Equal(new int[] { 0, 473, 1387 }, p17.Select(b => b.StartBit - PlainStart(16)).ToArray());
        }

        [Fact]
        public void Node_Plain_17_Has_Three_Blocks_Of_One_Handle()
        {
            var blocks = Walk(PcPostInitWindowProbe.PlainContent, PlainStart(16),
                PcPostInitWindowProbe.PlainBits[16]);
            foreach (var b in blocks)
                output.WriteLine($"plain17 block: h{b.Handle} val@{b.ValueStart - PlainStart(16)}+{b.ValueBits}b");
            Assert.Equal(3, blocks.Count);
            Assert.Equal(blocks[0].Handle, blocks[1].Handle);
            Assert.Equal(blocks[0].Handle, blocks[2].Handle);
        }

        [Fact]
        public void Wrapped_Windows_Start_With_Node_Blocks()
        {
            var w1 = Walk(PcPostInitWindowProbe.Wrapped1Content, 0, PcPostInitWindowProbe.Wrapped1Bits);
            var w2 = Walk(PcPostInitWindowProbe.Wrapped2Content, 0, PcPostInitWindowProbe.Wrapped2Bits);
            foreach (var b in w1) output.WriteLine($"WRAP1: h{b.Handle} @{b.StartBit} val+{b.ValueBits}b");
            foreach (var b in w2) output.WriteLine($"WRAP2: h{b.Handle} @{b.StartBit} val+{b.ValueBits}b");
            Assert.True(w1.Count >= 1);
            Assert.True(w2.Count >= 1);
        }

        [Fact]
        public void Pawn_Tail_986_Carries_Wars_And_OrgStats()
        {
            // THE r110 CRACKED RECORD LAW, pinned straight against the fixture (unique offline
            // tiling solution, r109c trace run + crack; both anchors agree at the same relative
            // offsets — old law-probe window positions 41/715 = payload+23 in this framing):
            //   record = [0][1][SIP N][handle: fixed 7 bits (early-exit SerializeInt, max 128)]
            //            [SIP paramBits][paramBits params]     N = 7 + sipBytes(paramBits)*8 + paramBits
            //   block1 @0    N=656 = 7+16+633, h107 ClientReceiveRequestedActiveWars, 633 b params
            //   block2 @674  N=816 = 7+16+793, h106 ClientReceiveOrgWarStats,          793 b params
            // The old "17-bit header" / "constant type byte 01100001" = bits 0-1 + the N-SIP's
            // leading bits read as a field — a reinterpretation artifact; copying those constants
            // with our 17-bit empty params was the r108 live fatal (garbage N -> overrun). The
            // artifact framing below is kept ONLY as a cross-check (its 17+8 prefix lands on the
            // same handle/paramBits bit offsets as the true 2+16+7).
            int p986 = PawnPostInitDeltaProbe.Bits[0] + PawnPostInitDeltaProbe.Bits[1];

            Ue5BitReader t = new(PawnPostInitDeltaProbe.Content, PawnPostInitDeltaProbe.Content.Length * 8);
            t.SetBunchEnd(p986 + PawnPostInitDeltaProbe.Bits[2]);
            t.Position = p986;
            Assert.Equal(0, t.ReadBit()); Assert.Equal(1, t.ReadBit());
            Assert.Equal(656u, t.ReadSip()!.Value);                       // N, block 1
            Assert.Equal(107u, t.ReadSerializeIntFull(128));              // ClientReceiveRequestedActiveWars
            Assert.Equal(633u, t.ReadSip()!.Value);                       // paramBits
            t.Position += 633;
            Assert.Equal(p986 + 674, t.Position);                         // exact tiling to block 2
            Assert.Equal(0, t.ReadBit()); Assert.Equal(1, t.ReadBit());
            Assert.Equal(816u, t.ReadSip()!.Value);
            Assert.Equal(106u, t.ReadSerializeIntFull(128));              // ClientReceiveOrgWarStats
            Assert.Equal(793u, t.ReadSip()!.Value);
            t.Position += 793;
            Assert.Equal(p986 + 1508, t.Position);                        // exact tiling of pd986
            Assert.False(t.Overflowed);

            Ue5BitReader r = new(PawnPostInitDeltaProbe.Content, PawnPostInitDeltaProbe.Content.Length * 8);
            r.SetBunchEnd(p986 + PawnPostInitDeltaProbe.Bits[2]);
            var b1 = ReadPawnRpcBlock(ref r, p986, 0);
            var b2 = ReadPawnRpcBlock(ref r, p986, 674);
            Assert.Equal(107u, b1.Handle);
            Assert.Equal(674, b1.WinStart - p986 + b1.WinBits);   // block1 fills to block2
            Assert.Equal(106u, b2.Handle);
            Assert.Equal(1508, b2.WinStart - p986 + b2.WinBits);  // artifact framing agrees
            output.WriteLine($"pd986 PINNED (r110 law): b1 N656 h107 p633 | b2 N816 h106 p793; " +
                             $"artifact read agrees: b1 h{b1.Handle} win@{b1.WinStart - p986}+{b1.WinBits}b | " +
                             $"b2 h{b2.Handle} win@{b2.WinStart - p986}+{b2.WinBits}b");

            DumpBitString("Wars-window", PawnPostInitDeltaProbe.Content, b1.WinStart, 128);
            DumpBitString("OrgStats-window", PawnPostInitDeltaProbe.Content, b2.WinStart, 128);
        }

        [Fact]
        public void Dump_One_NodeSummary_And_One_Siege_Value_Region()
        {
            // plain17 block1 value region (NodeSummary) - hex for the SDK-order layout pin.
            var nb = Walk(PcPostInitWindowProbe.PlainContent, PlainStart(16), PcPostInitWindowProbe.PlainBits[16])[0];
            DumpBitString("NodeSummary-head128", PcPostInitWindowProbe.PlainContent, nb.ValueStart, 128);

            // plain3 block1 (SiegeSummary).
            var sb = Walk(PcPostInitWindowProbe.PlainContent, PlainStart(2), PcPostInitWindowProbe.PlainBits[2])[0];
            DumpBits("SiegeSummary#" + sb.Handle, PcPostInitWindowProbe.PlainContent, sb.ValueStart, sb.ValueBits);

            // (pd986 war windows: dumped once the pawn record preamble is pinned - see
            // Pawn_Tail_986_Carries_Wars_And_OrgStats.)
        }

        /// <summary>Bit-string dump (bit0 first, 8 chars per byte) for hand-decoding field encodings.</summary>
        private void DumpBitString(string label, byte[] stream, int startBit, int bits)
        {
            output.WriteLine($"~~~~ {label} [{bits}b] ~~~~");
            Ue5BitReader r = new(stream, stream.Length * 8);
            r.Position = startBit;
            string line = "";
            for (int i = 0; i < bits && !r.Overflowed; i++)
            {
                line += r.ReadBit();
                if ((i + 1) % 64 == 0) { output.WriteLine($"+{i - 63}: {line}"); line = ""; }
            }
            if (line != "") output.WriteLine($"+{startBit}..: {line}");
        }

        private void DumpBits(string label, byte[] stream, int startBit, int bits)
        {
            output.WriteLine($"---- {label} @{startBit} ({bits}b) ----");
            Ue5BitReader r = new(stream, stream.Length * 8);
            r.Position = startBit;
            int i = 0;
            string line = "";
            while (r.Position - startBit + 32 <= bits && !r.Overflowed)
            {
                ulong q = r.ReadBits(32);
                line += $"[{i * 32:X4}]=0x{q:X8} ";
                i++;
                if (i % 6 == 0) { output.WriteLine(line); line = ""; }
                if (r.Overflowed) break;
            }
            int rem = bits - (r.Position - startBit);
            if (rem > 0 && !r.Overflowed) line += $"[{i * 32:X4}]={rem}b tail";
            if (line != "") output.WriteLine(line);
        }
    }
}
