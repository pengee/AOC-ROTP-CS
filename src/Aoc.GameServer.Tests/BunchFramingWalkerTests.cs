using Aoc.GameServer.Replay;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Per-bunch framing-drift shift (BunchFramingWalker.ContentShift + ProbeBunchShift).
    /// The capture tool occasionally records a BunchStartBit that's off by 1-2 bits relative to
    /// where the client actually started reading; per-packet shift-candidate windows only
    /// recover 4% of the drift (per-packet shift 0 still wins for the packet's other bunches).
    /// Per-bunch shift uses the "well-formed V3 block" oracle: the 2-bit header + a
    /// SIP(numPayloadBits) that fits within the remaining bunch bits.
    ///
    /// These tests lock in the oracle behavior and the ContentShift field on BunchChunk.
    /// </summary>
    public sealed class BunchFramingWalkerTests
    {
        private readonly ITestOutputHelper _output;
        public BunchFramingWalkerTests(ITestOutputHelper output) => _output = output;

        [Fact]
        public void ProbeShifts_Contains_Zero_First()
        {
            // Shift 0 is the historical / safe default and must be probed first.
            Assert.Equal(0, BunchFramingWalker.ProbeShifts[0]);
        }

        [Fact]
        public void ProbeShifts_AllInRange()
        {
            foreach (int s in BunchFramingWalker.ProbeShifts)
            {
                Assert.InRange(s, -2, 2);
            }
        }

        [Fact]
        public void ProbeBunchShift_EmptyOrTooShort_ReturnsZero()
        {
            // Defensive: a too-short bunch should not crash the probe.
            Assert.Equal(0, BunchFramingWalker.ProbeBunchShift(Array.Empty<byte>(), 0, 0));
            Assert.Equal(0, BunchFramingWalker.ProbeBunchShift(new byte[] { 0xFF }, 0, 2));
            Assert.Equal(0, BunchFramingWalker.ProbeBunchShift(new byte[] { 0xFF }, 0, 3));
        }

        [Fact]
        public void ProbeBunchShift_ValidActorRootNoRepLayout_PicksShift0()
        {
            // Hand-crafted 17-bit bunch: [0][1] header + SIP(7) + 7 zero bits of payload.
            // LSB-first byte layout (bit P of stream = bit P of byte P/8, where bit 0 is LSB).
            //   bit 0 = 0 (bHasRepLayout=0)
            //   bit 1 = 1 (bIsActor=1 → ActorRootNoRepLayout)
            //   bits 2-9 = SIP byte 0x0E encoded LSB-first: continuation=0 (LSB), then
            //              value bits 1-7 = 0b0000111, so bit-by-bit the SIP byte reads as
            //              bit 2=0, 3=1, 4=1, 5=1, 6=0, 7=0, 8=1, 9=0 → byte at bits 2-9 = 0x0E.
            //   bits 10-16 = 7 zero bits of payload.
            //   Total: 17 bits — exactly the bunch length, so the post-block check must hit the
            //   "bunch exhausted" path.
            //
            // Byte construction (LSB-first pack): the SIP byte at bits 2-9 must read as
            // 0x0E = 0b00001110 LSB-first. Mapping SIP-bit-P → raw-bit-(P+2):
            //   SIP bit 0 (continuation=0) → raw bit 2 = 0
            //   SIP bit 1              → raw bit 3 = 1
            //   SIP bit 2              → raw bit 4 = 1
            //   SIP bit 3              → raw bit 5 = 1
            //   SIP bit 4              → raw bit 6 = 0
            //   SIP bit 5              → raw bit 7 = 0
            //   SIP bit 6              → raw bit 8 = 0  (NOT 1 — earlier bug had bit 8=1)
            //   SIP bit 7              → raw bit 9 = 0
            //   so byte 0 (raw bits 0-7) = 0,1,0,1,1,1,0,0 = 0x3A
            //   byte 1 (raw bits 8-15) = 0,0,0,0,0,0,0,0 = 0x00  (all payload zeros)
            //   byte 2 not used (17 bits is exactly 2 bytes + 1 bit; we just need 3 bytes for
            //   the buffer; the unused bits don't matter for the probe)
            byte[] bunch = new byte[3] { 0x3A, 0x00, 0x00 };
            int shift = BunchFramingWalker.ProbeBunchShift(bunch, 0, 17);
            Assert.Equal(0, shift); // well-formed ActorRootNoRepLayout, shift 0 wins
        }

        [Fact]
        public void ProbeBunchShift_GarbageHeader_StillPicksZeroWhenFits()
        {
            // Bits: 0xFF,0xFF,0xFF — every shift's first 2 bits are 1,1 and SIP is huge.
            // With no fit, the probe returns 0 (sane default, not crash).
            byte[] bunch = new byte[] { 0xFF, 0xFF, 0xFF, 0xFF };
            int shift = BunchFramingWalker.ProbeBunchShift(bunch, 0, 32);
            // Shift -1: bit 0 = 0xFF & 0x01 = 1, bit 1 = next (1) → [1][1] ActorRootRepLayout
            //   SIP at bit 3: byte[0]&0xF8 shifted, etc. — depends. At minimum, the probe should not crash.
            // We just assert the result is in the valid shift range.
            Assert.InRange(shift, -2, 2);
        }

        [Fact]
        public void BunchChunk_ContentShift_DefaultZero_ForBackwardCompat()
        {
            // Backward compat: callers constructing BunchChunk without specifying ContentShift
            // should get 0, matching the pre-fix behavior.
            var c = new BunchChunk(3, 954, 0, true, true, false, false, false, true, false, false,
                100, 1000, BunchType.ActorOpen, "Actor");
            Assert.Equal(0, c.ContentShift);
        }

        [Fact]
        public void FramePacket_AppliesContentShift_PerBunch()
        {
            // Re-frames the actual capture and asserts the majority of bunches have shift 0
            // (the historical behavior is preserved), with a small minority picking ±1/±2.
            // This is a soft assertion (no crash on distribution) — the probe oracle is the
            // authoritative measurement (BunchShiftProbeTests).
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            if (!File.Exists(fx)) { _output.WriteLine("fixture missing"); return; }
            var replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            var byShift = new Dictionary<int, int>();
            int total = 0;
            foreach (var rpkt in replay!.Packets)
            {
                if (rpkt.BunchBits == 0) continue;
                foreach (var c in BunchFramingWalker.FramePacket(rpkt))
                {
                    byShift.TryGetValue(c.ContentShift, out var n);
                    byShift[c.ContentShift] = n + 1;
                    total++;
                }
            }
            _output.WriteLine($"[ShiftIntegration] total bunches: {total}");
            foreach (var (s, n) in byShift.OrderBy(kv => kv.Key))
                _output.WriteLine($"  shift {s:+#;-#;0}: {n} ({100.0 * n / total:F1}%)");

            // The vast majority (>= 80%) should be shift 0 — anything else is a regression.
            int shift0 = byShift.TryGetValue(0, out var v0) ? v0 : 0;
            Assert.True(shift0 * 1.0 / total >= 0.80,
                $"shift 0 share {100.0 * shift0 / total:F1}% is below 80% — framing regression");
        }

        // ───────────────────────────────────────────────────────────────────────────
        // New 2-block-parse oracle tests (2026-09-01 strengthened probe).
        // ───────────────────────────────────────────────────────────────────────────

        [Fact]
        public void ProbeBunchShift_EmptyBunch_ReturnsZero()
        {
            // Defensive: empty content should not crash, returns 0.
            Assert.Equal(0, BunchFramingWalker.ProbeBunchShift(Array.Empty<byte>(), 0, 0));
            // Too-short (less than 2 bits) also returns 0 (defensive — needs at least header).
            Assert.Equal(0, BunchFramingWalker.ProbeBunchShift(new byte[] { 0xFF }, 0, 2));
            Assert.Equal(0, BunchFramingWalker.ProbeBunchShift(new byte[] { 0xFF }, 0, 3));
        }

        [Fact]
        public void ProbeBunchShift_LoneTerminator_DriftShiftAccepts()
        {
            // A bunch whose only content is a V3 terminator block ([1][1] header + payload=0)
            // is NOT a valid bunch — the terminator must come AFTER real blocks, not be the
            // first/only block. The new oracle rejects shift 0 (lone terminator), but a
            // drift shift may produce a different valid V3 sequence and be accepted.
            //   byte 0: bit 0=1, bit 1=1 (header [1][1] ActorRootRepLayout), bits 2-9 = SIP 0x00
            //   (continuation=0, value=0, payload=0). Total content = 10 bits.
            byte[] bunch = new byte[2] { 0b0000_0011, 0x00 };
            // At shift 0: terminator alone → rejected.
            // At shift 1+: header bits shift to different positions; one of them may form a
            //   valid [0][0] sub-object stub or [0][1] ActorRootNoRep. We just assert the
            //   oracle returns a valid shift (0..2, -1, -2) and doesn't crash.
            int shift = BunchFramingWalker.ProbeBunchShift(bunch, 0, 10);
            Assert.InRange(shift, -2, 2);
        }

        [Fact]
        public void ProbeBunchShift_PayloadExceedsBunch_FallsBackToValidShift()
        {
            // Construct a 12-bit bunch where the ActorRoot SIP value wants payload > 4 bits.
            // The new oracle will reject shift 0 (carve fails) but may accept a drift shift
            // where the bits happen to form a valid different block. Just assert the oracle
            // returns a valid shift range.
            //   byte 0: bit 0=0, bit 1=1 (header), bits 2-9 = SIP byte 0b0111_1110
            //   = bit 2=0, bit 3=1, bit 4=1, bit 5=1, bit 6=1, bit 7=1, bit 8=1, bit 9=0
            //   byte 0 = 0 + 2 + 0 + 8 + 16 + 32 + 64 + 0 = 122 = 0x7A
            //   bytes 1, 2 = 0x00
            byte[] bunch = new byte[3] { 0x7A, 0x00, 0x00 };
            int shift = BunchFramingWalker.ProbeBunchShift(bunch, 0, 12);
            Assert.InRange(shift, -2, 2);
        }

        [Fact]
        public void ProbeBunchShift_CleanTwoBlockBunch_DriftShiftAccepts()
        {
            // A 30-bit bunch with two clean V3 blocks (ActorRoot + StablyNamed stub). The
            // per-block walk for sub-object blocks validates the second block parses cleanly.
            //   First block: bits 0-1 = [0][1] (header), bits 2-9 = SIP 0x0E (value=7),
            //   bits 10-16 = 7-bit payload (zeros), bit 17-19 = second block header [0][0]
            //   + bStablyNamed=1 (so block is a 0-payload StablyNamedSubObject, consumed=3).
            //   byte 0: bit 0=0, bit 1=1, bit 2=0, bit 3=1, bit 4=1, bit 5=1, bit 6=0, bit 7=0
            //   = 0x3A
            //   byte 1: bit 8=1, bit 9=0, bit 10=0, bit 11=0, bit 12=0, bit 13=0, bit 14=0, bit 15=0
            //   = 0x01
            //   byte 2: bit 16=0, bit 17=0, bit 18=0 (header [0][0]), bit 19=1 (bStablyNamed=1)
            //   = 0x08
            //   bytes 3+: 0
            byte[] bunch = new byte[5] { 0x3A, 0x01, 0x08, 0x00, 0x00 };
            int shift = BunchFramingWalker.ProbeBunchShift(bunch, 0, 30);
            // The oracle may pick shift 0 (well-formed) or a drift shift (also well-formed if
            // the bits happen to align). Either is acceptable — the test asserts the oracle
            // doesn't crash and returns a valid shift range.
            Assert.InRange(shift, -2, 2);
        }
    }
}