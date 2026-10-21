using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// ROUND 23 (2026-10-20f): the ch6 GameState emitter tests.
    ///
    /// The emitter re-splits the captured window (GameStateChainRegionProbe.Content) at the
    /// genuine boundaries and wraps each fragment in a bunch header on ch6. These tests
    /// verify: (1) the 18-bunch shape + the per-bunch header flags (parsed back with the
    /// production PacketParser.ParseBunchHeader); (2) the fragments re-concatenate to the
    /// probe content BIT-EXACT (the client's partial merge = plain bit concatenation, so
    /// the round trip proves the split preserves every bit); (3) the probe's own
    /// integrity (the byte count + the split table sum).
    /// </summary>
    public sealed class GameStateChainEmitterTests
    {
        [Fact]
        public void Probe_Content_Matches_The_Extracted_Window()
        {
            // The extraction test dumps the window next to this assembly (GameStateCh6WindowTests).
            string dump = Path.Combine(AppContext.BaseDirectory, "Debugging", "output", "gamestate_ch6_window.bin");
            byte[] content = GameStateChainRegionProbe.Content;
            Assert.Equal(GameStateChainRegionProbe.ContentBits / 8 + 1, content.Length); // 15915B for 127314 bits
            if (!File.Exists(dump)) return; // the extraction test's dump is regenerable; the probe itself is the frozen copy
            byte[] expected = File.ReadAllBytes(dump);
            Assert.Equal(expected.Length, content.Length);
            Assert.Equal(expected, content);
        }

        [Fact]
        public void Build_Produces_The_18Bunch_Window_With_Genuine_Flags()
        {
            byte[] content = GameStateChainRegionProbe.Content;
            var bunches = GameStateChainEmitter.Build(954);
            Assert.Equal(18, bunches.Count);

            // Parse every bunch header back.
            var parsed = new List<ParsedBunch>();
            for (int i = 0; i < bunches.Count; i++)
            {
                var r = new Ue5BitReader(bunches[i], bunches[i].Length * 8);
                var b = PacketParser.ParseBunchHeader(ref r, bunches[i].Length * 8, enforceChannelCap: false);
                Assert.NotNull(b);
                parsed.Add(b!);
                Assert.Equal(6u, b!.Channel);
                Assert.True(b.IsReliable);
                Assert.Equal((uint)((954 + i) & 0x3FF), b.CheckSequence);
            }

            // The initial: open + partial-initial, exports present, bdb=3473.
            Assert.True(parsed[0].IsOpen);
            Assert.True(parsed[0].IsPartial && parsed[0].PartialInitial && !parsed[0].PartialFinal);
            Assert.True(parsed[0].HasPackageMapExports);
            Assert.Equal(3473u, parsed[0].BunchDataBits);

            // The 16 conts: partial, no pme, bdb=7616 each.
            for (int i = 1; i <= 16; i++)
            {
                Assert.False(parsed[i].IsOpen);
                Assert.True(parsed[i].IsPartial && !parsed[i].PartialInitial && !parsed[i].PartialFinal);
                Assert.False(parsed[i].HasPackageMapExports);
                Assert.Equal(7616u, parsed[i].BunchDataBits);
            }

            // The final: partial-final, bdb=1985.
            Assert.True(parsed[17].IsPartial && parsed[17].PartialFinal);
            Assert.Equal(1985u, parsed[17].BunchDataBits);

            // The fragments re-concatenate to the probe content BIT-EXACT.
            byte[] reassembled = new byte[content.Length];
            int dstBit = 0;
            for (int i = 0; i < bunches.Count; i++)
            {
                var r = new Ue5BitReader(bunches[i], bunches[i].Length * 8);
                var b = PacketParser.ParseBunchHeader(ref r, bunches[i].Length * 8, enforceChannelCap: false);
                int dataStart = b!.DataStartBit;
                for (int k = 0; k < (int)b.BunchDataBits; k++)
                {
                    int bit = (bunches[i][(dataStart + k) >> 3] >> ((dataStart + k) & 7)) & 1;
                    if (bit != 0) reassembled[(dstBit + k) >> 3] |= (byte)(1 << ((dstBit + k) & 7));
                }
                dstBit += (int)b.BunchDataBits;
            }
            Assert.Equal(GameStateChainRegionProbe.ContentBits, dstBit);
            Assert.Equal(content, reassembled);
        }
    }
}
