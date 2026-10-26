using Aoc.GameServer.Replay;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

// r58: list EVERY ch77 bunch in the fixture (the packet idx + the seq + the shape).
public class TmpCh77Extract(ITestOutputHelper output)
{
    [Fact]
    public void Extract_Via_BunchStartBit()
    {
        ReplayData? replay = ReplayData.TryLoad(Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin"));
        Assert.NotNull(replay);
        (int pktIdx, int seq)[] targets = [(235, 954), (236, 955)];
        var sb = new System.Text.StringBuilder();
        foreach (var t in targets)
        {
            ReplayPacket pkt = replay!.Packets[t.pktIdx];
            var chunks = BunchFramingWalker.FramePacket(pkt).Where(c => c.Channel == 77 && c.ChSeq == t.seq).ToList();
            Assert.NotEmpty(chunks);
            BunchChunk chunk = chunks[0];
            int end = chunk.ContentStartBit + chunk.ContentBitCount;
            // the TRUE start: sweep around the legacy BunchStartBit (the r2 bias = the +/-1-9)
            int start = -1;
            output.WriteLine($"  pkt#{t.pktIdx} seq={t.seq}: BunchStartBit={pkt.BunchStartBit} BunchBits={pkt.BunchBits} contentStart={chunk.ContentStartBit} contentBits={chunk.ContentBitCount}");
            for (int k = Math.Max(0, chunk.ContentStartBit - 900); k < chunk.ContentStartBit; k++)
            {
                var probe = new Ue5BitReader(pkt.Raw, pkt.Raw.Length * 8) { Position = k };
                ParsedBunch? pb;
                try { pb = PacketParser.ParseBunchHeader(ref probe, pkt.Raw.Length * 8, enforceChannelCap: false); }
                catch { continue; }
                if (pb is null) continue;
                if (pb.Channel == 77)
                {
                    output.WriteLine($"    K={k} seq={pb.CheckSequence} rel={pb.IsReliable} partial={pb.IsPartial} init={pb.PartialInitial} final={pb.PartialFinal} pme={pb.HasPackageMapExports} bdb={pb.BunchDataBits}");
                }
                if (pb.Channel == 77 && pb.CheckSequence == t.seq && pb.IsReliable && pb.IsPartial
                    && pb.PartialInitial == chunk.PartialInitial && pb.PartialFinal == chunk.PartialFinal
                    && (int)pb.BunchDataBits == chunk.ContentBitCount)
                {
                    start = k;
                    output.WriteLine($"  the true start: K={k} (the BunchStartBit={pkt.BunchStartBit}, the delta={k - pkt.BunchStartBit})");
                    break;
                }
            }
            Assert.True(start >= 0, $"no true start found for seq {t.seq}");
            int total = end - start;
            var data = new byte[(total + 7) / 8];
            for (int i = 0; i < total; i++)
            {
                int bit = start + i;
                if ((pkt.Raw[bit >> 3] >> (bit & 7) & 1) != 0) data[i >> 3] |= (byte)(1 << (i & 7));
            }
            // THE SELF-TEST: the extracted bytes must parse back as the same bunch
            var r = new Ue5BitReader(data, data.Length * 8);
            ParsedBunch? b = PacketParser.ParseBunchHeader(ref r, data.Length * 8, enforceChannelCap: false);
            Assert.NotNull(b);
            output.WriteLine($"pkt#{t.pktIdx}: seq={t.seq} start={start} total={total} reparsed: ch={b!.Channel} seq={b.CheckSequence} init={b.PartialInitial} final={b.PartialFinal} pme={b.HasPackageMapExports} bdb={b.BunchDataBits}");
            Assert.Equal(77u, b.Channel);
            Assert.Equal((ushort)t.seq, b.CheckSequence);
            sb.AppendLine($"seq={t.seq} pkt={t.pktIdx} bits={total} b64={Convert.ToBase64String(data)}");
        }
        File.WriteAllText(@"D:/DEV/AOC/AOC-ROTP-CS/Debugging/output/ch77_bunches_v3.txt", sb.ToString());
        output.WriteLine("wrote v3");
    }
}

