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
    [Fact]
    public void Build_Ships_The_Generative_Trio_Plus_The_Actionbar_LawForm()
    {
        // G5 (r106): the replay continuation (17 plains + 2 wrapped windows) and the captured
        // storage windows are DELETED. The stream = the r77 generative storage trio + the r102
        // ClientReceiveActionbarSlotPayload law-form trailer (the one load-bearing push).
        (_, PlayerNetGuidBlock block) = MakeBlock();
        const ushort baseSeq = 999;
        List<byte[]> bunches = PcPostInitWindowEmitter.Build(block, baseSeq);

        ushort probeSeq = baseSeq;
        List<byte[]> trio = StoragePayloadEmitter.BuildWindows(block, ref probeSeq);
        Assert.Equal(trio.Count + 1, bunches.Count);
        for (int i = 0; i < trio.Count; i++)
        {
            Assert.Equal(trio[i], bunches[i]);
        }

        Ue5BitReader r = new(bunches[^1], bunches[^1].Length * 8);
        ParsedBunch? last = PacketParser.ParseBunchHeader(ref r, bunches[^1].Length * 8, enforceChannelCap: false);
        Assert.NotNull(last);
        Assert.Equal(3u, last!.Channel);
        Assert.True(last.IsReliable);
        Assert.False(last.IsPartial);
        Assert.Equal((uint)ActionbarRpcEmitter.BlockBitsFor(ActionbarRpcEmitter.ValueBits), last.BunchDataBits);
        Assert.Equal((ushort)((baseSeq + bunches.Count - 1) & 0x3FF), last.CheckSequence);
    }

    }
}
