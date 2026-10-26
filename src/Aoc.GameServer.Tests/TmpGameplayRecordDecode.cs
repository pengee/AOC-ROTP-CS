using Aoc.GameServer.Replay;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

// r56: the ch77 merged region = the ACTOR OPEN: the SNA then the blocks.
public class TmpGameplayRecordDecode(ITestOutputHelper output)
{
    [Fact]
    public void Read_Ch77_Sna_And_Blocks()
    {
        ReplayData? replay = ReplayData.TryLoad(Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin"));
        Assert.NotNull(replay);

        byte[]? content = null;
        int bits = 0;
        var reassembler = new PartialReassembler(region =>
        {
            if (region.Channel == 77 && content is null)
            {
                content = region.Content;
                bits = region.ContentBits;
            }
        });
        foreach (ReplayPacket pkt in replay!.Packets)
        {
            if (pkt.BunchBits == 0) continue;
            foreach (BunchChunk chunk in BunchFramingWalker.FramePacket(pkt))
            {
                if (chunk.Channel == 77)
                {
                    reassembler.Feed(chunk, pkt.Raw);
                    if (content is not null) break;
                }
            }
            if (content is not null) break;
        }
        reassembler.AbandonAll();
        Assert.NotNull(content);
        output.WriteLine($"the ch77 merged region: {bits} bits");

        var r = new Ue5BitReader(content!, bits);
        r.SetBunchEnd(bits);
        var sna = SpawnHeaderReader.ReadSerializeNewActor(ref r);
        output.WriteLine($"SNA: actor={sna.Actor.ObjectId:X}|{sna.Actor.ServerId}|{sna.Actor.Randomizer:X}");
        output.WriteLine($"     archetype={sna.Archetype.ObjectId:X} level={sna.Level.ObjectId:X}");
        output.WriteLine($"     pos after SNA = {r.Position} (the blocks start)");

        // the design-id hits inside the SNA vs the blocks
        var sb = new System.Text.StringBuilder(bits);
        for (int i = 0; i < bits; i++)
        {
            sb.Append((content![i >> 3] >> (i & 7) & 1) == 1 ? '1' : '0');
        }
        string S = sb.ToString();
        int hits = 0;
        for (int i = 0; i + 64 <= bits; i++)
        {
            if (S.Substring(i + 52, 12) == "010000101010") hits++;
        }
        output.WriteLine($"designHits total={hits}");
    }
}
