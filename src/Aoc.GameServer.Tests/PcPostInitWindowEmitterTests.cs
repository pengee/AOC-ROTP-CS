// ROUND 28 (2026-10-21): the ch3 post-init storage-window emitter tests. The probe must
// match the fixture extraction byte-for-byte (self-contained re-extraction), and Build
// must produce the 12 partial bunches with the genuine split (the pInit/pFinal pattern
// per window, the fragment sizes, the bit-exact re-concatenation after the pawn-guid
// remap).
using Aoc.GameServer.Wire;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replay;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class PcPostInitWindowEmitterTests(ITestOutputHelper output)
    {
        private static (NetGuidAllocator Alloc, PlayerNetGuidBlock Block) MakeBlock()
        {
            NetGuidAllocator allocator = new();
            return (allocator, allocator.AllocatePlayerBlock("pc-postinit-test"));
        }

        private static List<(int ChSeq, int Bits, byte[] Src, int Start, bool PInit, bool PFinal)> ExtractFirstOccurrences()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            ReplayData? replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);
            var found = new Dictionary<int, (int, int, byte[], int, bool, bool)>();
            for (int i = 0; i < replay!.Packets.Count; i++)
            {
                if (i <= 118) { continue; }
                ReplayPacket pkt = replay.Packets[i];
                if (pkt.BunchBits == 0) { continue; }
                foreach (BunchChunk c in BunchFramingWalker.FramePacket(pkt))
                {
                    if (c.Channel == 3 && c.ChSeq is >= 999 and <= 1010 && !found.ContainsKey(c.ChSeq))
                    {
                        found[c.ChSeq] = (c.ChSeq, c.ContentBitCount, pkt.Raw, c.ContentStartBit, c.PartialInitial, c.PartialFinal);
                    }
                }
            }
            return found.Values.OrderBy(v => v.Item1).Select(v => (v.Item1, v.Item2, v.Item3, v.Item4, v.Item5, v.Item6)).ToList();
        }

        private static byte[] Merge(int[] seqs, List<(int ChSeq, int Bits, byte[] Src, int Start, bool PInit, bool PFinal)> chunks)
        {
            int bits = seqs.Sum(s => chunks.First(c => c.ChSeq == s).Bits);
            byte[] content = new byte[(bits + 7) / 8];
            int wpos = 0;
            foreach (int s in seqs)
            {
                var b = chunks.First(c => c.ChSeq == s);
                for (int i = 0; i < b.Bits; i++)
                {
                    if ((b.Src[(b.Start + i) >> 3] >> ((b.Start + i) & 7) & 1) != 0)
                    {
                        content[(wpos + i) >> 3] |= (byte)(1 << ((wpos + i) & 7));
                    }
                }
                wpos += b.Bits;
            }
            return content;
        }

        [Fact]
        public void Probe_Matches_The_Fixture_Extraction()
        {
            List<(int ChSeq, int Bits, byte[] Src, int Start, bool PInit, bool PFinal)> chunks = ExtractFirstOccurrences();
            Assert.Equal(12, chunks.Count);

            byte[] w1 = Merge([999, 1000, 1001], chunks);
            byte[] w2 = Merge([1002, 1003, 1004, 1005, 1006], chunks);
            byte[] w3 = Merge([1007, 1008, 1009, 1010], chunks);

            Assert.Equal(PcPostInitWindowProbe.Window1Content, w1);
            Assert.Equal(PcPostInitWindowProbe.Window2Content, w2);
            Assert.Equal(PcPostInitWindowProbe.Window3Content, w3);
            Assert.Equal(PcPostInitWindowProbe.Window1Bits, w1.Length * 8 >= PcPostInitWindowProbe.Window1Bits ? PcPostInitWindowProbe.Window1Bits : 0);
        }

        [Fact]
        public void Build_Produces_The_12_Bunches_With_The_Genuine_Split_And_The_Pawn_Remapping()
        {
            (_, PlayerNetGuidBlock block) = MakeBlock();
            const ushort baseSeq = 999;

            List<byte[]> bunches = PcPostInitWindowEmitter.Build(block, baseSeq);
            // 3 storage windows (12 fragments) + 17 plains + 2 wrapped windows (6 fragments).
            Assert.Equal(35, bunches.Count);

            // Parse every bunch header back; verify the channel, the sequential chSeq,
            // the partial-window flags, and the sizes = the genuine splits.
            int[][] splits =
            [
                PcPostInitWindowProbe.Window1Split,
                PcPostInitWindowProbe.Window2Split,
                PcPostInitWindowProbe.Window3Split,
            ];
            int bi = 0;
            var merged = new List<byte[]>();
            for (int w = 0; w < 3; w++)
            {
                int bits = splits[w].Sum();
                byte[] window = new byte[(bits + 7) / 8];
                int wpos = 0;
                for (int i = 0; i < splits[w].Length; i++)
                {
                    Ue5BitReader r = new(bunches[bi], bunches[bi].Length * 8);
                    ParsedBunch? b = PacketParser.ParseBunchHeader(ref r, bunches[bi].Length * 8, enforceChannelCap: false);
                    Assert.NotNull(b);
                    Assert.Equal(3u, b!.Channel);
                    Assert.True(b.IsReliable);
                    Assert.True(b.IsPartial);
                    Assert.False(b.IsOpen);
                    Assert.Equal(i == 0, b.PartialInitial);
                    Assert.Equal(i == splits[w].Length - 1, b.PartialFinal);
                    Assert.Equal((uint)((baseSeq + bi) & 0x3FF), b.CheckSequence);
                    Assert.Equal((uint)splits[w][i], b.BunchDataBits);
                    int dataStart = (int)b.DataStartBit;
                    for (int q = 0; q < splits[w][i]; q++)
                    {
                        if ((bunches[bi][(dataStart + q) >> 3] >> ((dataStart + q) & 7) & 1) != 0)
                        {
                            window[(wpos + q) >> 3] |= (byte)(1 << ((wpos + q) & 7));
                        }
                    }
                    wpos += splits[w][i];
                    bi++;
                }
                merged.Add(window);
            }

            // The re-concatenated windows must equal the REMAPPED probe content: the
            // captured pawn guid absent, the session's pawn guid present.
            byte[] expected1 = (byte[])PcPostInitWindowProbe.Window1Content.Clone();
            Assert.NotEqual(expected1, merged[0]);   // the remap changed it
            Assert.True(!ContainsGuid(merged[0], 10341538, 60, 1860730596), "the captured pawn guid must be remapped away");
            Assert.True(ContainsGuid(merged[0], block.Pawn, 60, SpawnEmitters.RandomHash(block.Pawn)), "the session pawn guid must be present");
            Assert.True(!ContainsGuid(merged[1], 10341538, 60, 1860730596), "W2: the captured pawn guid must be remapped away");
            Assert.True(ContainsGuid(merged[1], block.Pawn, 60, SpawnEmitters.RandomHash(block.Pawn)), "W2: the session pawn guid must be present");
            Assert.True(!ContainsGuid(merged[2], 10341538, 60, 1860730596), "W3: the captured pawn guid must be remapped away");
            Assert.True(ContainsGuid(merged[2], block.Pawn, 60, SpawnEmitters.RandomHash(block.Pawn)), "W3: the session pawn guid must be present");

            // The storage component guids ride VERBATIM (they resolve through our own
            // ch19 export registrations).
            Assert.True(ContainsGuid(merged[0], 10341546, 60, 1860730596), "W1 must still reference the BackpackComponent guid");
            Assert.True(ContainsGuid(merged[1], 10341548, 60, 1860730596), "W2 must still reference the EquipmentComponent guid");
            Assert.True(ContainsGuid(merged[2], 10341550, 60, 1860730596), "W3 must still reference the QuestStorageComponent guid");

            // The 17 plains: plain (non-partial) reliable bunches, the sizes in order, the
            // fragments re-concatenate bit-exact to the probe's plain stream.
            byte[] plains = new byte[(PcPostInitWindowProbe.PlainTotalBits + 7) / 8];
            int ppos = 0;
            foreach (int wantBits in PcPostInitWindowProbe.PlainBits)
            {
                Ue5BitReader r = new(bunches[bi], bunches[bi].Length * 8);
                ParsedBunch? b = PacketParser.ParseBunchHeader(ref r, bunches[bi].Length * 8, enforceChannelCap: false);
                Assert.NotNull(b);
                Assert.Equal(3u, b!.Channel);
                Assert.True(b.IsReliable);
                Assert.False(b.IsPartial);
                Assert.Equal((uint)((baseSeq + bi) & 0x3FF), b.CheckSequence);
                Assert.Equal((uint)wantBits, b.BunchDataBits);
                int dataStart = (int)b.DataStartBit;
                for (int q = 0; q < wantBits; q++)
                {
                    if ((bunches[bi][(dataStart + q) >> 3] >> ((dataStart + q) & 7) & 1) != 0)
                    {
                        plains[(ppos + q) >> 3] |= (byte)(1 << ((ppos + q) & 7));
                    }
                }
                ppos += wantBits;
                bi++;
            }
            Assert.Equal(PcPostInitWindowProbe.PlainTotalBits, ppos);
            // The plain stream = the probe bytes (no remaps touch the plains).
            for (int q = 0; q < plains.Length; q++)
            {
                Assert.Equal(PcPostInitWindowProbe.PlainContent[q], plains[q]);
            }

            // The two wrapped windows: partial bunches with the genuine splits; their
            // pInit fragments are byte-aligned (7616 % 8 == 0) so ALL content merges.
            foreach ((byte[] content, int bits, int[] split) in new[]
                     {
                         (PcPostInitWindowProbe.Wrapped1Content, PcPostInitWindowProbe.Wrapped1Bits, PcPostInitWindowProbe.Wrapped1Split),
                         (PcPostInitWindowProbe.Wrapped2Content, PcPostInitWindowProbe.Wrapped2Bits, PcPostInitWindowProbe.Wrapped2Split),
                     })
            {
                byte[] win = new byte[(bits + 7) / 8];
                int wpos = 0;
                for (int i = 0; i < split.Length; i++)
                {
                    Ue5BitReader r = new(bunches[bi], bunches[bi].Length * 8);
                    ParsedBunch? b = PacketParser.ParseBunchHeader(ref r, bunches[bi].Length * 8, enforceChannelCap: false);
                    Assert.NotNull(b);
                    Assert.True(b!.IsPartial);
                    Assert.Equal(i == 0, b.PartialInitial);
                    Assert.Equal(i == split.Length - 1, b.PartialFinal);
                    Assert.Equal((uint)split[i], b.BunchDataBits);
                    int dataStart = (int)b.DataStartBit;
                    for (int q = 0; q < split[i]; q++)
                    {
                        if ((bunches[bi][(dataStart + q) >> 3] >> ((dataStart + q) & 7) & 1) != 0)
                        {
                            win[(wpos + q) >> 3] |= (byte)(1 << ((wpos + q) & 7));
                        }
                    }
                    wpos += split[i];
                    bi++;
                }
                Assert.Equal(bits, wpos);
                Assert.Equal(content, win);
            }
            Assert.Equal(bunches.Count, bi);

            output.WriteLine($"35 bunches OK; window bits: {merged[0].Length * 8} {merged[1].Length * 8} {merged[2].Length * 8} + plains {ppos}b");
        }

        private static bool ContainsGuid(byte[] content, ulong obj, uint sid, uint rnd)
        {
            ulong[] want = [obj & 0xFFFFFFFFUL, obj >> 32, sid, rnd];
            int totalBits = content.Length * 8;
            for (int start = 0; start + 128 <= totalBits; start++)
            {
                bool match = true;
                for (int q = 0; q < 128; q++)
                {
                    if ((content[(start + q) >> 3] >> ((start + q) & 7) & 1) != (int)((want[q >> 5] >> (q & 31)) & 1)) { match = false; break; }
                }
                if (match) { return true; }
            }
            return false;
        }
    }
}
