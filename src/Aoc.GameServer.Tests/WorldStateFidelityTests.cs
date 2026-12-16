// WORLD-STATE FIDELITY F1d (r108, 2026-11-27; war-record law r110, 2026-11-28): the emission
// tests for the generative registry pushes (docs/archive/PLAN - World-State Fidelity.md, model
// B-MINIMAL). The wire LAWS these emit against are pinned against the captured oracles by
// WorldStateLawProbeTests; here the same grammars are verified against OUR writers:
//  - the ch3 node-summary bunch (3 x [0][1] handle-232 blocks, 429 b each, plain17 shape);
//  - the ch19 war/org record bunch — the r110 cracked record law (see ReadRecord):
//    [0][1][SIP N][7-bit handle][SIP paramBits][params], N computed, never copied;
//  - gate-OFF byte-parity (the default path stays the r102 stream, bit-identical);
//  - fragment-cap accounting (7616 b).
using Aoc.GameServer.Wire;
using Aoc.GameServer.World;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replay;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    public class WorldStateFidelityTests
    {
        private static PlayerNetGuidBlock MakeBlock()
        {
            NetGuidAllocator allocator = new();
            return allocator.AllocatePlayerBlock("world-state-fidelity-test");
        }

        // ── the law-probe parsers, reused against OUR emission (mirrors WorldStateLawProbeTests) ──

        private readonly record struct RpcBlock(int StartBit, uint Handle, int ValueStart, int ValueBits);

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
            uint handle2 = r.ReadSerializeIntFull(2048);
            int valueBits = (int)(r.ReadSip() ?? 0xFFFFFFFF);
            return new RpcBlock(start, handle2 >> 1, r.Position, valueBits);
        }

        private static void ReadEmptyNodeValue(ref Ue5BitReader r, in WorldStateRegistry.NodeSeed want)
        {
            int start = r.Position;
            Assert.Equal(1, r.ReadBit());                          // has
            Assert.Equal(want.Node, r.ReadBits(64));               // Node
            Assert.Equal(0uL, r.ReadBits(64));                     // Layout
            Assert.Equal(0u, r.ReadBits(32));                      // NodeLevel
            Assert.Equal(want.Culture, r.ReadBits(4));             // Culture
            for (int i = 0; i < 3; i++) Assert.Equal(0u, r.ReadBits(16));   // plot/war/skillpoint counts
            Assert.Equal(0uL, r.ReadBits(64));                     // A
            Assert.Equal(0u, r.ReadBits(32));                      // I
            Assert.Equal((ulong)long.MaxValue, r.ReadBits(64));    // B = no-maintenance sentinel
            Assert.Equal(0u, r.ReadBits(8)); Assert.Equal(0u, r.ReadBits(8)); Assert.Equal(0u, r.ReadBits(8));
            for (int i = 0; i < 2; i++) Assert.Equal(0u, r.ReadBits(16));   // evaluated-cost counts
            Assert.Equal(start + WorldStateRegistry.EmptyNodeSummaryBits, r.Position);   // dead exact
        }

        // THE r110 CRACKED RECORD LAW (mirrors WorldStateRpcEmitter): every N/paramBits relation
        // is ASSERTED, never assumed — the same checks that made the offline tiling crack unique.
        private static int SipBytes(ulong value)
        {
            int n = 1; value >>= 7;
            while (value != 0) { n++; value >>= 7; }
            return n;
        }

        private static (int StartBit, uint Export, int N, int ParamBits, int ParamsStart) ReadRecord(ref Ue5BitReader r)
        {
            int start = r.Position;
            Assert.Equal(0, r.ReadBit());                          // header bit 0
            Assert.Equal(1, r.ReadBit());                          // header bit 1 = the early-return marker
            int n = (int)r.ReadSip()!.Value;                       // NumPayloadBits (post-SIP span)
            uint handle = r.ReadSerializeIntFull(128);             // 7 bits — early-exit is fixed-width at max 128
            int paramBits = (int)r.ReadSip()!.Value;
            Assert.Equal(7 + SipBytes((ulong)paramBits) * 8 + paramBits, n);   // the N law
            int headerBits = 2 + SipBytes((ulong)n) * 8 + 7 + SipBytes((ulong)paramBits) * 8;
            Assert.Equal(start + headerBits, r.Position);          // exact framing consumed
            return (start, handle, n, paramBits, r.Position);
        }

        // ── the registry data itself ──────────────────────────────────────────────────────

        [Fact]
        public void Registry_Node_Ids_Are_The_V81c_Dispatch_Registers()
        {
            // The plain17 RPCRET registers (Debugging/output/v81c_ch3_registry_tables.md rows
            // 5879/5889/5897: p0 = 6064634132054344390 / 6064630651307950121 / 6064634132002701330
            // = 0x5429E89C7DCF02C6 / 0x5429E57211280029 / 0x5429E89C7ABB0012; p2 = 0x900000000 =
            // the Culture=9 register half). Pin so an edit cannot silently change the world entry.
            Assert.Equal(new ulong[]
            {
                0x5429E89C_7DCF02C6UL, 0x5429E572_11280029UL, 0x5429E89C_7ABB0012UL,
            }, WorldStateRegistry.SpawnRegionNodes.Select(n => n.Node).ToArray());
            Assert.All(WorldStateRegistry.SpawnRegionNodes, n => Assert.Equal(9, n.Culture));
            Assert.Equal(long.MaxValue, WorldStateRegistry.NoMaintenanceSentinel);
            Assert.Equal(429, WorldStateRegistry.EmptyNodeSummaryBits);
            Assert.Equal(17, WorldStateRegistry.EmptyArrayParamBits);
        }

        // ── the ch3 node bunch ────────────────────────────────────────────────────────────

        [Fact]
        public void NodeSummaries_Tile_As_Three_Handle232_Blocks_And_Decode_Empty_Law()
        {
            Ue5BitWriter w = new(256);
            WorldStateRpcEmitter.WriteNodeSummaries(w);
            byte[] content = w.ToArray();
            int bits = w.BitPosition;
            Assert.Equal(3 * WorldStateRpcEmitter.EmptyNodeBlockBits, bits);           // 3 x 473 = 1419
            Assert.True(bits <= 7616, $"fragment cap: {bits}");                        // S->C cap law

            Ue5BitReader r = new(content, bits);
            r.SetBunchEnd(bits);
            for (int i = 0; i < 3; i++)
            {
                RpcBlock b = ReadRpcBlock(ref r);
                Assert.Equal(i * WorldStateRpcEmitter.EmptyNodeBlockBits, b.StartBit); // tiling
                Assert.Equal(232u, b.Handle);                                          // ClientRecieveNodeSummary
                Assert.Equal(429, b.ValueBits);
                ReadEmptyNodeValue(ref r, WorldStateRegistry.SpawnRegionNodes[i]);
            }
            Assert.Equal(bits, r.Position);                                            // exact tiling
            Assert.False(r.Overflowed);
        }

        [Fact]
        public void GateOn_Nodes_Append_One_Plain_Ch3_Bunch_After_The_Actionbar_Trailer()
        {
            PlayerNetGuidBlock block = MakeBlock();
            const ushort baseSeq = 999;
            List<byte[]> off = PcPostInitWindowEmitter.Build(block, baseSeq, worldStateNodes: false);
            List<byte[]> on = PcPostInitWindowEmitter.Build(block, baseSeq, worldStateNodes: true);

            Assert.Equal(off.Count + 1, on.Count);
            for (int i = 0; i < off.Count; i++)
            {
                Assert.Equal(off[i], on[i]);       // head untouched, bit-identical
            }

            Ue5BitReader r = new(on[^1], on[^1].Length * 8);
            ParsedBunch? parsed = PacketParser.ParseBunchHeader(ref r, on[^1].Length * 8, enforceChannelCap: false);
            Assert.NotNull(parsed);
            Assert.Equal(3u, parsed!.Channel);
            Assert.True(parsed.IsReliable);
            Assert.False(parsed.IsPartial);
            Assert.Equal((uint)(3 * WorldStateRpcEmitter.EmptyNodeBlockBits), parsed.BunchDataBits);
            Assert.Equal((ushort)((baseSeq + on.Count - 1) & 0x3FF), parsed.CheckSequence);

            // the frame carries the emitter's content bits verbatim
            Ue5BitWriter w = new(256);
            WorldStateRpcEmitter.WriteNodeSummaries(w);
            for (int i = 0; i < w.BitPosition; i++)
            {
                Assert.Equal((int)(w.ToArray()[i >> 3] >> (i & 7) & 1), r.ReadBit());
            }
        }

        [Fact]
        public void GateOff_PcTrack_Is_The_R102_Stream_Unchanged()
        {
            // The r108 ship law: the DEFAULT Build (no arg) is byte-identical to the pre-r108
            // stream = the generative storage trio + the actionbar law-form trailer.
            PlayerNetGuidBlock block = MakeBlock();
            const ushort baseSeq = 999;
            List<byte[]> defaultBunches = PcPostInitWindowEmitter.Build(block, baseSeq);
            List<byte[]> explicitOff = PcPostInitWindowEmitter.Build(block, baseSeq, worldStateNodes: false);

            Assert.Equal(defaultBunches.Count, explicitOff.Count);
            for (int i = 0; i < defaultBunches.Count; i++)
            {
                Assert.Equal(defaultBunches[i], explicitOff[i]);
            }

            ushort probeSeq = baseSeq;
            List<byte[]> trio = StoragePayloadEmitter.BuildWindows(block, ref probeSeq);
            Assert.Equal(trio.Count + 1, defaultBunches.Count);        // trio + actionbar trailer, nothing else
            for (int i = 0; i < trio.Count; i++)
            {
                Assert.Equal(trio[i], defaultBunches[i]);
            }
        }

        // ── the ch19 war/org bunch ────────────────────────────────────────────────────────

        [Fact]
        public void WarRecords_Decode_As_Two_Empty_Param_Records()
        {
            // r110 law form: [0][1][SIP N=32][7-bit handle][SIP 17][17 b empty-array params]
            // per record = 42 b; the ReadRecord asserts ARE the law (N relation + exact framing).
            Ue5BitWriter w = new(64);
            WorldStateRpcEmitter.WriteWarRecords(w);
            byte[] content = w.ToArray();
            int bits = w.BitPosition;
            Assert.Equal(WorldStateRpcEmitter.WarRecordPairBits, bits);                // 2 x 42 = 84
            Assert.Equal(84, bits);
            Assert.True(bits <= 7616, $"fragment cap: {bits}");

            Ue5BitReader r = new(content, bits);
            r.SetBunchEnd(bits);

            var recA = ReadRecord(ref r);
            Assert.Equal(0, recA.StartBit);
            Assert.Equal(107u, recA.Export);                                           // ClientReceiveRequestedActiveWars
            Assert.Equal(32, recA.N);
            Assert.Equal(17, recA.ParamBits);
            Assert.Equal(1, r.ReadBit()); Assert.Equal(0u, r.ReadBits(16));            // empty array param

            var recB = ReadRecord(ref r);
            Assert.Equal(42, recB.StartBit);                                           // exact tiling
            Assert.Equal(106u, recB.Export);                                           // ClientReceiveOrgWarStats
            Assert.Equal(32, recB.N);
            Assert.Equal(17, recB.ParamBits);
            Assert.Equal(1, r.ReadBit()); Assert.Equal(0u, r.ReadBits(16));

            Assert.Equal(bits, r.Position);                                            // exact tiling
            Assert.False(r.Overflowed);
        }

        [Fact]
        public void RecordLaw_Reproduces_The_Fixture_N_Anchors()
        {
            // The offline tiling crack (2026-11-28): the fixture's two war records carry N=656 and
            // N=816 in the exact same relative position (payload start + 23), for paramBits 633
            // (h107) and 793 (h106). The cracked law N = 7 + sipBytes(paramBits)*8 + paramBits
            // reproduces BOTH — the unique tiling solution; the old "17-bit header" read of the
            // same bits was the reinterpretation artifact behind the r108 fatal.
            Assert.Equal(656, 7 + SipBytes(633) * 8 + 633);
            Assert.Equal(816, 7 + SipBytes(793) * 8 + 793);
            // And the artifact itself: the old "constant type byte 01100001" = the record's first
            // 8 wire bits = [0][1] + the first 6 bits of the N-SIP. N=656 -> SIP byte0 =
            // cont 1 | (656 & 0x7F) << 1 = 0x21 = "10000100" bit0-first; the record window is
            // "01" + "100001" = "01100001".
            int sipByte0 = 1 | ((656 & 0x7F) << 1);
            Assert.Equal(0x21, sipByte0);
            Assert.Equal("01100001", "01" + Convert.ToString(sipByte0 & 0x3F, 2).PadLeft(6, '0'));
        }

        [Fact]
        public void PawnTrack_WarBunch_Rides_Ch19_Plain_At_BaseSeq_And_Default_Is_Empty()
        {
            // The r101 baseline: the track sends NOTHING by default (the r100b/r101 omit law
            // the r102 A/B settled). r108 adds the war bunch ONLY under the flag.
            Assert.Empty(PawnPostInitDeltaEmitter.Build(984));
            Assert.Empty(PawnPostInitDeltaEmitter.Build(984, worldStateWar: false));

            List<byte[]> on = PawnPostInitDeltaEmitter.Build(984, worldStateWar: true);
            Assert.Single(on);

            Ue5BitReader r = new(on[0], on[0].Length * 8);
            ParsedBunch? parsed = PacketParser.ParseBunchHeader(ref r, on[0].Length * 8, enforceChannelCap: false);
            Assert.NotNull(parsed);
            Assert.Equal(19u, parsed!.Channel);
            Assert.True(parsed.IsReliable);
            Assert.False(parsed.IsPartial);
            Assert.Equal((uint)WorldStateRpcEmitter.WarRecordPairBits, parsed.BunchDataBits);
            Assert.Equal((ushort)984, parsed.CheckSequence);

            // the frame carries the record pair verbatim
            Ue5BitWriter w = new(64);
            WorldStateRpcEmitter.WriteWarRecords(w);
            byte[] content = w.ToArray();
            for (int i = 0; i < w.BitPosition; i++)
            {
                Assert.Equal((int)(content[i >> 3] >> (i & 7) & 1), r.ReadBit());
            }
        }

        [Fact]
        public void Emitted_Content_Bits_Are_All_Generated()
        {
            // G5 invariant: the fidelity pushes must hold ZERO captured bits.
            EmissionProvenance.Reset();
            PlayerNetGuidBlock block = MakeBlock();
            PcPostInitWindowEmitter.Build(block, 999, worldStateNodes: true);
            PawnPostInitDeltaEmitter.Build(984, worldStateWar: true);
            Assert.Equal(0, EmissionProvenance.CapturedBits(EmissionProvenance.Regions.Ch3PostInit));
            Assert.Equal(0, EmissionProvenance.CapturedBits(EmissionProvenance.Regions.Ch19PawnDelta));
            Assert.True(EmissionProvenance.GeneratedBits(EmissionProvenance.Regions.Ch3PostInit) > 0);
            Assert.True(EmissionProvenance.GeneratedBits(EmissionProvenance.Regions.Ch19PawnDelta) >=
                        WorldStateRpcEmitter.WarRecordPairBits);
            EmissionProvenance.Reset();
        }
    }
}
