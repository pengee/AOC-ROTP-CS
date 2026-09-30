using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Replay;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Phase 5 item 3 (2026-09-22): decode-verification of the genuine no-rep actor-root
    /// ([0][1] / A0) command-tree-block candidates from the corpus sweep
    /// (Debugging/output/command_tree_sweep.txt), under BOTH candidate grammars.
    ///
    /// IDA-derived story (session 78482e2a, 2026-09-22): sub_3F2F820 (the per-block dispatch)
    /// runs the property loop (sub_3F2DC60) UNCONDITIONALLY after both a4 paths converge, so
    /// actor-root payloads are consumed by the property loop's grammar (Mode B for the
    /// flag-clear connections — the fh-verified handle-based form, fh oracle 904/904). The
    /// command tree (sub_44E55B0 = ReceiveProperties_r) is the PreInit PRELUDE (a4=1/hasInit),
    /// not the A0 payload form. The "44-bit command-tree" label in the plan item is a stale
    /// preliminary label from the retired client-truth (force:true) decode; the current-model
    /// boundary for the PC spawn's A0 block is 19 bits (98 CC 05).
    ///
    /// Wire-shape ambiguity: the cmd-tree form (SIP(cmd)+SIP(valueBits)+value) and the
    /// property-loop form (handle+NumPayloadBits+value) are structurally identical
    /// (SIP+SIP+value), so small A0 payloads parse under both — these tests snapshot the
    /// actual behavior of each on the genuine payload bytes so the emitter work (M6) starts
    /// from a pinned baseline.
    /// </summary>
    public class CommandTreeDecodeTests
    {
        // Genuine A0 candidate from the ChSeq=954 PC actor-open (the current-model walk,
        // command_tree_sweep.txt row ch3/954/region2/blk3): 19 bits, hex 98 CC 05.
        private const int PcBlk1Bits = 19;
        private static readonly byte[] PcBlk1Payload = { 0x98, 0xCC, 0x05 };

        // Genuine recurring 87-bit A0 template (command_tree_sweep.txt: repeated across ch85,
        // ch10882, ch80, ch206 ...): SIP(cmd=53)+SIP(valueBits=71)+71-bit value, exact fit.
        private const int Template87Bits = 87;
        private static readonly byte[] Template87Payload =
        {
            0x6C, 0x8E, 0x6E, 0xEE, 0x25, 0xA8, 0x4D, 0x2C, 0xAD, 0xCC, 0x0D,
        };

        private static ActorSchema Schema(int propCount) => new()
        {
            ClassName = "SweepActor",
            RootProperties = Enumerable.Range(1, propCount)
                .Select(i => new PropertySchema { Handle = (uint)i, Name = $"p{i}", Type = PropType.Int32 })
                .ToList(),
        };

        [Fact]
        public void GenuinePcBlk1_CmdTreeDecode_ExactConsume_WithValueOverflow()
        {
            // The cmd-tree decode (sub_44E55B0 port) consumes exactly the 19 payload bits but
            // overflows reading the 102-bit value (only 3 bits remain) — the entry's RawValue is
            // the partial buffer. Snapshot: consumed == payloadBits, Overflowed set, one entry.
            Ue5BitReader r = new(PcBlk1Payload, PcBlk1Bits);
            List<ActorRootReader.ActorRootEntry> entries = ActorRootReader.Decode(ref r, maxPropertyCount: 1024);

            Assert.Single(entries);
            Assert.Equal(PcBlk1Bits, r.Position);
            Assert.True(r.Overflowed);
            Assert.Equal(75u, entries[0].CmdIndex); // raw cmd 76, 1-based idx 75
            Assert.Equal(102, entries[0].ValueBits);
        }

        [Fact]
        public void GenuinePcBlk1_PropertyLoopDecode_BoundaryGuardFires()
        {
            // The property-loop form (fh-verified): handle = bounded ReadSerializeInt, payload =
            // unconditional ReadSip read BEFORE the lookup. On the 19-bit payload the payload SIP
            // overruns (its 2nd chunk needs 7 more bits than remain), so the decoder restores to
            // before the handle read and returns null — the boundary guard, matching the
            // fh-verified termination rule.
            Ue5BitReader r = new(PcBlk1Payload, PcBlk1Bits);
            List<PropertyValueDecoder.DecodedProperty>? props =
                PropertyValueDecoder.DecodeRepLayout(ref r, Schema(64), PcBlk1Bits);

            Assert.Null(props);
        }

        [Fact]
        public void GenuineTemplate87_CmdTreeDecode_ExactConsume_WithValueFits()
        {
            // The recurring 87-bit template parses EXACTLY under the cmd-tree grammar: 8 (SIP cmd)
            // + 8 (SIP valueBits=71) + 71 (value) = 87 bits, no overflow — the value fits, so this
            // form is structurally complete on the wire.
            Ue5BitReader r = new(Template87Payload, Template87Bits);
            List<ActorRootReader.ActorRootEntry> entries = ActorRootReader.Decode(ref r, maxPropertyCount: 1024);

            Assert.Single(entries);
            Assert.Equal(Template87Bits, r.Position);
            Assert.False(r.Overflowed);
            Assert.Equal(53u, entries[0].CmdIndex);
            Assert.Equal(71, entries[0].ValueBits);
        }
    }
}
