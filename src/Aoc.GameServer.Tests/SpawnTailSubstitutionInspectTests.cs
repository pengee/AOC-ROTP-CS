// Inspect the captured-PC-tail GUID substitution: report every 128-bit window whose bits match
// the substitution predicate (ObjectId in [10341500,10341600] && ServerId==60) and the offset.
// If any hit lands at a non-byte-aligned offset or in a region that is clearly a property value
// (not a GUID slot), the substitution would corrupt the RepLayout tail and could cause the client
// to mis-parse (and thus overflow). This is the one differentiator from the real capture.

using Aoc.GameServer.Protocol.Emit;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class SpawnTailSubstitutionInspectTests
    {
        private readonly ITestOutputHelper _output;
        public SpawnTailSubstitutionInspectTests(ITestOutputHelper output) => _output = output;

        private static byte[] LoadFixture(string name) =>
            File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Resources", name));

        private static uint ReadU32Le(byte[] b, int bitOff)
        {
            uint v = 0;
            for (int i = 0; i < 32; i++)
            {
                int bp = bitOff + i;
                if (((b[bp >> 3] >> (bp & 7)) & 1) != 0) v |= (uint)1 << i;
            }
            return v;
        }

        [Fact]
        public void InspectSubstitutionTargets()
        {
            byte[] tail = LoadFixture("captured_pc_tail_bytes.bin");
            int bitCount = tail.Length * 8;
            var hits = new List<(int off, ulong obj, uint srv, bool byteAligned)>();

            for (int off = 0; off + 128 <= bitCount; off++)
            {
                ulong obj = ReadU32Le(tail, off) | ((ulong)ReadU32Le(tail, off + 32) << 32);
                uint srv = ReadU32Le(tail, off + 64);
                if (srv != 60) continue;
                if (obj < 10341500 || obj > 10341600) continue;
                hits.Add((off, obj, srv, off % 8 == 0));
            }

            _output.WriteLine($"tail bits = {bitCount} ({tail.Length} bytes); substitution hits = {hits.Count}");
            foreach (var h in hits)
                _output.WriteLine($"  off={h.off} (0x{h.off:X}) byteAligned={h.byteAligned} obj={h.obj} srv={h.srv}");

            // Both hits are legitimate captured subobject GUIDs (ObjectId in [10341500,10341600],
            // ServerId==60) that the real client resolves — they MUST be remapped to safe-range
            // GUIDs. The non-byte-aligned one (10341528 @ bit 126) is a real mid-byte GUID slot in
            // this RepLayout tail, NOT a coincidental property value, so the bit-scanned substitution
            // is correct (it does not skip it). The substitution preserves the 128-bit width, so the
            // tail structure is unchanged — only the GUID values are remapped.
            Assert.Equal(2, hits.Count);
            Assert.Contains(hits, h => h.obj == 10341528);
            Assert.Contains(hits, h => h.obj == 10341532);
        }
    }
}
