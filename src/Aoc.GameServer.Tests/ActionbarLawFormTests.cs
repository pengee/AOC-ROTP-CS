// ROUND 102 (2026-11-19): the generative ClientReceiveActionbarSlotPayload law-form.
// The v81d property-narration run (docs/RUNBOOK-trace-v81d.md, trace
// ClientLogs/x64dbg_TraceExecLogger_v81d_prop_narration.txt) pinned the wire law with
// the CLIENT AS THE READER: value region = [has 1b][u16 Num][N x 495b elements]
// [ReturnValue 1b]; block = the canonical [0][1] form (WriteRpcBlock) with the fixed
// 11-bit handle field carrying 2 x 213 - v81c's handle, v81d re-verified bit-exact.
// These tests pin the generative writer against the CAPTURED block2 of plain1 as a
// bit-level oracle (replay-as-oracle = reader-side test, the standing directive) and
// against the full-plain tiling law. Debugging/v81d_parse_params.py mirrors them in
// python (exit-code gate for the trace tooling).
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.World;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class ActionbarLawFormTests(ITestOutputHelper output)
    {
        // plain1 geometry (PcPostInitWindowProbe.PlainContent, v81c block grid + v81d values):
        // block1 (ClientUpdateGroup) = [0, 527); block2 (actionbar) = [527, 3064); value @571.
        private const int Plain1Block2Start = 527;
        private const int Plain1Block2ValueStart = 571;
        private const int Plain1Bits = 3064;

        [Fact]
        public void Value_Region_Is_BitExact_Vs_The_Captured_Block2()
        {
            Ue5BitWriter w = new(512);
            ActionbarSlotTable.WriteValue(w);
            Assert.Equal(ActionbarSlotTable.DefaultValueBits, w.BitPosition);
            Assert.Equal(2493, w.BitPosition);

            AssertRegionEqual(w.ToArray(), w.BitPosition, PcPostInitWindowProbe.PlainContent, Plain1Block2ValueStart);
        }

        [Fact]
        public void Full_Block_Is_BitExact_Vs_Captured_Plain1_Tail()
        {
            Ue5BitWriter w = new(512);
            ActionbarRpcEmitter.WriteBlock(w);
            int bits = w.BitPosition;
            Assert.Equal(2537, bits);
            Assert.Equal(2537, ActionbarRpcEmitter.BlockBitsFor(ActionbarRpcEmitter.ValueBits));

            // exact tile: block2 fills plain1 from 527 to the end
            Assert.Equal(Plain1Bits, Plain1Block2Start + bits);

            AssertRegionEqual(w.ToArray(), bits, PcPostInitWindowProbe.PlainContent, Plain1Block2Start);
            output.WriteLine($"actionbar block {bits} bits BIT-EXACT vs the capture (handle 213, "
                             + $"{ActionbarSlotTable.DefaultBardBar.Count} slots x {ActionbarSlotTable.ElementBits}b)");
        }

        [Fact]
        public void Slot_Table_Holds_The_Decoded_Bar()
        {
            IReadOnlyList<ActionbarSlotRuntimeData> bar = ActionbarSlotTable.DefaultBardBar;
            Assert.Equal(5, bar.Count);
            Assert.Equal(495, ActionbarSlotTable.ElementBits);
            // e0 = Quick Wit (the v81d decode; the r49 milestone ability, design family 0x5429E586)
            Assert.Equal(0x5429E58601CD0000UL, bar[0].AbilityId);
            Assert.Equal(0x5429E58602DA0005UL, bar[0].SkillRankId);
            Assert.Equal(2, bar[0].UseType);
            // no row carries a guid or an item record (no NetGUID references on the wire)
            foreach (ActionbarSlotRuntimeData s in bar)
            {
                Assert.Equal(0u, s.GuidA | s.GuidB | s.GuidC | s.GuidD);
                Assert.Equal(0UL, s.ItemRecordId);
            }
        }

        private static void AssertRegionEqual(byte[] mine, int bitCount, byte[] capture, int captureStartBit)
        {
            for (int i = 0; i < bitCount; i++)
            {
                int a = (mine[i >> 3] >> (i & 7)) & 1;
                int b = (capture[(captureStartBit + i) >> 3] >> ((captureStartBit + i) & 7)) & 1;
                Assert.True(a == b, $"bit {i}: ours {a} capture {b}");
            }
        }
    }
}
