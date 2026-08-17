using System;
using System.IO;
using Aoc.Protocol.Replication;
using Xunit;

namespace Aoc.Protocol.Tests
{
    public class BitDiffTests
    {
        /// <summary>
        /// Deterministic pseudo-random payload so the test needs no committed capture fixture and
        /// never silently skips. A bit-exact copy must pass; a single-bit mutation must fail.
        /// </summary>
        private static byte[] SyntheticBunch(int length, uint seed)
        {
            var data = new byte[length];
            uint state = seed;
            for (int i = 0; i < length; i++)
            {
                // xorshift32
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                data[i] = (byte)(state & 0xFF);
            }
            return data;
        }

        [Fact]
        public void IdenticalBunches_Pass()
        {
            var dir = Path.Combine(Path.GetTempPath(), "bitdiff_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var cap = Path.Combine(dir, "cap.bin");
                var emit = Path.Combine(dir, "emit.bin");
                var outp = Path.Combine(dir, "report.md");
                var data = SyntheticBunch(4096, 0x1234_ABCD);
                File.WriteAllBytes(cap, data);
                File.WriteAllBytes(emit, data); // bit-exact copy

                var result = BitDiff.Compare(cap, emit, outp);

                Assert.True(result.Passed, $"Identical bunches must pass. Report: {outp}");
                Assert.Equal(-1, result.FirstDiffBit);
                Assert.Equal(0, result.TotalDiffBits);
                Assert.True(File.Exists(outp));
            }
            finally
            {
                Directory.Delete(dir, recursive: true);
            }
        }

        [Fact]
        public void SingleBitMutation_Fails()
        {
            var dir = Path.Combine(Path.GetTempPath(), "bitdiff_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var cap = Path.Combine(dir, "cap.bin");
                var emit = Path.Combine(dir, "emit.bin");
                var outp = Path.Combine(dir, "report.md");
                var data = SyntheticBunch(4096, 0x1234_ABCD);
                File.WriteAllBytes(cap, data);
                var mutated = (byte[])data.Clone();
                // flip one bit in the middle of the payload
                mutated[2048] ^= 0x40;
                File.WriteAllBytes(emit, mutated);

                var result = BitDiff.Compare(cap, emit, outp);

                Assert.False(result.Passed, $"A bit-level divergence must fail the gate. Report: {outp}");
                Assert.True(result.FirstDiffBit >= 0, "FirstDiffBit should pinpoint the divergence.");
                Assert.True(result.TotalDiffBits > 0);
            }
            finally
            {
                Directory.Delete(dir, recursive: true);
            }
        }

        [Fact]
        public void LengthMismatch_Fails()
        {
            var dir = Path.Combine(Path.GetTempPath(), "bitdiff_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var cap = Path.Combine(dir, "cap.bin");
                var emit = Path.Combine(dir, "emit.bin");
                var outp = Path.Combine(dir, "report.md");
                File.WriteAllBytes(cap, SyntheticBunch(4096, 0x1234_ABCD));
                File.WriteAllBytes(emit, SyntheticBunch(4095, 0x1234_ABCD)); // one byte shorter

                var result = BitDiff.Compare(cap, emit, outp);

                Assert.False(result.Passed, "A length mismatch must fail the gate.");
            }
            finally
            {
                Directory.Delete(dir, recursive: true);
            }
        }

        /// <summary>
        /// Informational regression: the real PC-spawn capture must diff cleanly against itself.
        /// Skips (does not fail) when the capture is absent in this checkout — but never asserts
        /// a false pass, unlike the old self-diff that only checked the report file existed.
        /// </summary>
        [Fact]
        public void RealCapture_SelfDiff_Passes_WhenPresent()
        {
            var capture = Path.Combine(
                AppContext.BaseDirectory,
                "..", "..", "..",
                "..", "Aoc.GameServer.Tests", "Resources",
                "captured_pc_spawn_reassembled.bin");
            capture = Path.GetFullPath(capture);
            if (!File.Exists(capture)) return; // not in this checkout; do not fail

            var outp = Path.Combine(Path.GetTempPath(), "bitdiff_real_" + Guid.NewGuid().ToString("N") + ".md");
            var result = BitDiff.Compare(capture, capture, outp);
            Assert.True(result.Passed, $"Real capture must self-diff cleanly. Report: {outp}");
            Assert.Equal(-1, result.FirstDiffBit);
        }
    }
}
