// Tests for the ParseBunchHeader channel-cap seam (Stage 1, 2026-09-02).
// The shipping parser rejects ChIndex SIPs > 100000 as a defensive desync guard.
// The shipping client reads ChIndex as an unconditional SIP with no upper bound
// and lets the channel-creation gate decide what to do. The cap is therefore a
// policy, not a grammar rule. Stage 1's ground-truth reader passes
// enforceChannelCap: false to mirror client-faithful behavior.
//
// These tests cover the seam in isolation so the default stays
// behavior-identical while a single boolean unlocks the client-faithful path.

using Aoc.Protocol.Wire;

namespace Aoc.Protocol.Tests
{
    public class ParseBunchHeaderCapTests
    {
        /// <summary>
        /// Build a buffer that contains a single bunch whose ChIndex is encoded as
        /// the supplied SIP value. Writes the minimum header needed for the parser
        /// to reach the channel field, then encodes the SIP, then adds 0 bits of
        /// payload + a terminator so the walk has a well-defined end.
        /// </summary>
        private static byte[] BuildBunchWithChannel(ulong chIndexSip)
        {
            Ue5BitWriter writer = new Ue5BitWriter();

            // Outer header padding (38 bits) — not parsed here, just so the
            // loop's reader has a valid bunchStreamStart in the few-bit reader
            // path if reused. The cap tests call ParseBunchHeader directly on
            // a fresh reader so this is mostly a stub.
            writer.WriteBits(0u, PacketParser.OuterHdrBits);

            // We don't write a full outer (no seq/ack/history), so use the
            // direct API: skip the outer entirely and call ParseBunchHeader
            // on a fresh reader. Return the writer's content as the bunch
            // bytes; the test will build its own reader.
            Ue5BitWriter bunch = new Ue5BitWriter();

            // Control=0, Open=0, Close=0
            bunch.WriteBit(0);
            // Paused=0
            bunch.WriteBit(0);
            // Reliable=0
            bunch.WriteBit(0);
            // ChIndex (unconditional SIP)
            bunch.WriteSip(chIndexSip);
            // HasPackageMapExports=0, HasMustMapGuids=0, IsPartial=0
            bunch.WriteBit(0); bunch.WriteBit(0); bunch.WriteBit(0);
            // BunchDataBits=0 (no payload, just a header)
            bunch.WriteSerializeInt(0, PacketParser.MaxPktBits);
            // No partial/reliable name, no payload
            bunch.AddTermination();

            return bunch.ToArray();
        }

        private static Ue5BitReader ReaderAtStart(byte[] bytes) =>
            new Ue5BitReader(bytes, bytes.Length * 8) { Position = 0 };

        [Fact]
        public void Default_CapEnforced_RejectsChannelSipAbove100000()
        {
            // ChIndex = 100001 SIP (one above the cap)
            byte[] bytes = BuildBunchWithChannel(100001);
            Ue5BitReader r = ReaderAtStart(bytes);

            ParsedBunch? bunch = PacketParser.ParseBunchHeader(ref r, bytes.Length * 8);

            Assert.Null(bunch);
        }

        [Fact]
        public void Default_CapEnforced_AcceptsChannelSipAt100000()
        {
            // ChIndex = 100000 SIP (at the cap boundary, accepted)
            byte[] bytes = BuildBunchWithChannel(100000);
            Ue5BitReader r = ReaderAtStart(bytes);

            ParsedBunch? bunch = PacketParser.ParseBunchHeader(ref r, bytes.Length * 8);

            Assert.NotNull(bunch);
            Assert.Equal(100000u, bunch!.Channel);
        }

        [Fact]
        public void CapDisabled_AcceptsChannelSipAbove100000()
        {
            // ChIndex = 200000 SIP — the client would not reject this; it would
            // hit the channel-creation gate and either create or discard the bunch.
            byte[] bytes = BuildBunchWithChannel(200000);
            Ue5BitReader r = ReaderAtStart(bytes);

            ParsedBunch? bunch = PacketParser.ParseBunchHeader(
                ref r, bytes.Length * 8, enforceChannelCap: false);

            Assert.NotNull(bunch);
            Assert.Equal(200000u, bunch!.Channel);
        }

        [Fact]
        public void CapDisabled_StillRejectsNullSip()
        {
            // Even with the cap off, an out-of-bits / overflowed SIP read must
            // still return null — that is overflow semantics, not policy.
            byte[] bytes = new byte[] { 0xFF }; // 8 bits, all set, no terminator
            Ue5BitReader r = new Ue5BitReader(bytes, 4); // only 4 effective bits
            r.Position = 0;

            ParsedBunch? bunch = PacketParser.ParseBunchHeader(
                ref r, 4, enforceChannelCap: false);

            Assert.Null(bunch);
        }

        [Fact]
        public void CapDisabled_ReadsInRangeChannelUnchanged()
        {
            // Sanity: a normal in-range channel with the cap disabled must
            // produce the same result as the default.
            byte[] bytes = BuildBunchWithChannel(42);
            Ue5BitReader r = ReaderAtStart(bytes);

            ParsedBunch? bunch = PacketParser.ParseBunchHeader(
                ref r, bytes.Length * 8, enforceChannelCap: false);

            Assert.NotNull(bunch);
            Assert.Equal(42u, bunch!.Channel);
        }
    }
}
