// Stage 2 (2026-09-02) regression guards for ContentBlockReader.
// The rule most often mis-claimed by a "loose" reader: every surviving block
// reads a payload SIP (NumPayloadBits). The legacy reader skipped the SIP on
// stably-named / bNew / no-payload blocks; that under-consumption was the
// source of the 23k+ MALFORMED blocks the full-replay reader was flagging.
//
// We use the forceUnconditionalGuid path so the test exercises a single
// deterministic sub-GUID layout (the 128-bit IntrepidNetGuid the shipping
// client actually consumes, per IDA sub_42740F0 -> sub_141E960).

using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.Protocol.Tests
{
    public class ContentBlockReaderSipOnEveryBlockTests
    {
        /// <summary>
        /// Build a 3-block V3 stream (3 × [hasRep=1][isActor=0] stably-named sub-objects,
        /// each 2 header bits + 128 sub-GUID + 1 stably bit + 8 payload SIP = 139 bits).
        /// Walk it with the client-faithful 128-bit sub-GUID path and confirm every
        /// surviving block reads its payload SIP — even when bStablyNamed=1.
        /// </summary>
        [Fact]
        public void ThreeStablyNamedBlocks_EachReadsPayloadSip()
        {
            Ue5BitWriter w = new Ue5BitWriter();
            for (int i = 0; i < 3; i++)
            {
                w.WriteBit(1); // hasRep=1
                w.WriteBit(0); // isActor=0
                // 128-bit sub-GUID (4 × uint32 LE)
                w.WriteUInt32(0xDEADBEEF);
                w.WriteUInt32(0xCAFEBABE);
                w.WriteUInt32(0x12345678);
                w.WriteUInt32(0x9ABCDEF0);
                w.WriteBit(1); // bStablyNamed=1
                w.WriteSip(0); // payload size = 0 (no payload)
            }
            w.AddTermination();
            byte[] bytes = w.ToArray();

            Ue5BitReader r = new Ue5BitReader(bytes, bytes.Length * 8) { Position = 0 };

            var seen = new List<(int payloadBits, int consumed)>();
            // Bound the walk to 3 — the fixture has exactly 3 blocks. We don't
            // want to read into the terminator's tail as a 4th block; the test
            // is about whether each of the 3 blocks reads its payload SIP.
            for (int i = 0; i < 3; i++)
            {
                if (ContentBlockReader.ReadBlock(
                        ref r, capturePayload: true, forceUnconditionalGuid: true) is not { } b) break;
                seen.Add((b.PayloadBits, b.ConsumedBits));
            }

            Assert.Equal(3, seen.Count);
            foreach ((int payloadBits, int consumed) in seen)
            {
                Assert.Equal(0, payloadBits); // SIP(0) was decoded
                Assert.Equal(139, consumed);  // 2 + 128 + 1 + 8 = 139
            }
            Assert.False(r.Overflowed);
        }

        /// <summary>
        /// When the surviving block's payload SIP is non-zero, the block reads
        /// exactly that many payload bits past the SIP. This is the "every
        /// surviving block reads a SIP and a payload" rule that the legacy
        /// divergence violated by skipping the SIP on stably-named blocks.
        /// </summary>
        [Fact]
        public void StablyNamedBlock_WithPayload_ReadsSipAndPayload()
        {
            Ue5BitWriter w = new Ue5BitWriter();
            w.WriteBit(1); w.WriteBit(0);                   // [hasRep=1][isActor=0]
            w.WriteUInt32(0x11111111); w.WriteUInt32(0x22222222);
            w.WriteUInt32(0x33333333); w.WriteUInt32(0x44444444);
            w.WriteBit(1);                                   // bStablyNamed=1
            w.WriteSip(16);                                  // payload = 16 bits
            w.WriteBits(0xCAFE, 16);                         // payload bits
            w.AddTermination();
            byte[] bytes = w.ToArray();

            Ue5BitReader r = new Ue5BitReader(bytes, bytes.Length * 8) { Position = 0 };
            ContentBlockReader.ContentBlock? bn = ContentBlockReader.ReadBlock(
                ref r, capturePayload: true, forceUnconditionalGuid: true);
            Assert.NotNull(bn);
            ContentBlockReader.ContentBlock b = bn!.Value;

            Assert.Equal(16, b.PayloadBits);
            Assert.Equal(155, b.ConsumedBits); // 2 + 128 + 1 + 8 + 16
            Assert.False(b.HardOverflow);
        }

        /// <summary>
        /// Stage 2.5 (2026-09-03) fix: on a hard overflow mid-block, the cursor
        /// snaps to the bunch's BDB end, the HardOverflow flag is set, and the
        /// overflow flag is cleared so the next block read starts clean. Before
        /// the fix, the cursor lagged the BDB end and the walker reported 2+
        /// blocks from one real block's bits.
        /// </summary>
        [Fact]
        public void HardOverflow_SnapsCursorToBunchEnd()
        {
            // Build: a 2-bit actor-root header + a SIP that decodes to 16 bits
            // of payload, with only 4 bits remaining in the bunch. The SIP read
            // succeeds (16 bits of payload), but the subsequent 16-bit payload
            // read hits the bunch end and overflows.
            Ue5BitWriter w = new Ue5BitWriter();
            w.WriteBit(0); // hasRep=0
            w.WriteBit(1); // isActor=1 → actor-root
            w.WriteSip(16); // NumPayloadBits = 16
            w.WriteBits(0xCAFE, 16); // would be 16 bits, but bunch ends first
            w.AddTermination();
            byte[] bytes = w.ToArray();

            // bunch end at bit 14: 2 (header) + 8 (SIP) + 4 (partial payload) = 14.
            // The SIP read consumes 2..10 (8 bits), then the 16-bit payload read
            // starts at bit 10 and would need bits 10..26, but the bunch ends at 14.
            const int bunchEnd = 14;
            Ue5BitReader r = new Ue5BitReader(bytes, bytes.Length * 8) { Position = 0 };
            r.SetBunchEnd(bunchEnd);

            ContentBlockReader.ContentBlock? bn = ContentBlockReader.ReadBlock(ref r);
            Assert.NotNull(bn);
            ContentBlockReader.ContentBlock b = bn!.Value;

            Assert.True(b.HardOverflow, "HardOverflow must be set when the read overflows");
            Assert.Equal(bunchEnd, r.Position);
            Assert.False(r.Overflowed, "Overflowed must be cleared after the snap so the next read starts clean");
        }

        /// <summary>
        /// When the bunch end is NOT set (no SetBunchEnd call) and a hard overflow
        /// happens, the cursor snaps to the byte-rounded end of the buffer
        /// (EffectiveBits), not int.MaxValue.
        /// </summary>
        [Fact]
        public void HardOverflow_NoBunchEnd_SnapsToEffectiveBits()
        {
            Ue5BitWriter w = new Ue5BitWriter();
            w.WriteBit(0); w.WriteBit(1);   // [hasRep=0][isActor=1] actor-root
            w.WriteSip(16);                  // payload 16 bits
            w.WriteBits(0xCAFE, 16);          // would be 16 bits
            w.AddTermination();
            byte[] bytes = w.ToArray();

            // No SetBunchEnd call. Set EffectiveBits to 12 so the payload read
            // (starting at bit 10) overflows the buffer.
            Ue5BitReader r = new Ue5BitReader(bytes, 12) { Position = 0 };

            ContentBlockReader.ContentBlock? bn = ContentBlockReader.ReadBlock(ref r);
            Assert.NotNull(bn);
            ContentBlockReader.ContentBlock b = bn!.Value;

            Assert.True(b.HardOverflow);
            Assert.Equal(12, r.Position);
            Assert.False(r.Overflowed);
        }
    }
}
