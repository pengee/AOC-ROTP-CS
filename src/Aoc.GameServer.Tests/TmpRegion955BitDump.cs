using Aoc.GameServer.Replay;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

// P2 v3 (2026-10-07): raw bit dumps of region 955 for the hand decode of the ch19 chain
// blocks (blk1..blk5 and the RandomChar anchor @1153).
public class TmpRegion955BitDump(ITestOutputHelper output)
{
    [Fact]
    public void Dump()
    {
        var fixturePath = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
        byte[]? content = null;
        int bits = 0;
        var reassembler = new PartialReassembler(region =>
        {
            if (region.Channel == 19 && region.ChSeq == 955 && content is null)
            {
                content = region.Content;
                bits = region.ContentBits;
            }
        });
        ReplayData? replay = ReplayData.TryLoad(fixturePath);
        Assert.NotNull(replay);
        foreach (ReplayPacket pkt in replay!.Packets)
        {
            if (pkt.BunchBits == 0) { continue; }
            foreach (BunchChunk chunk in BunchFramingWalker.FramePacket(pkt))
            {
                reassembler.Feed(chunk, pkt.Raw);
            }
        }
        reassembler.AbandonAll();
        Assert.NotNull(content);

        var r = new Ue5BitReader(content!, bits);
        r.SetBunchEnd(bits);

        var lines = new List<string>();
        // Bit string of the first 1400 bits, 32 bits per line with absolute bit indices.
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < 1400; i++)
        {
            if (i % 32 == 0) { sb.Append($"bit{i,5}: "); }
            sb.Append(r.PeekBit(i));
            if (i % 32 == 31) { lines.Add(sb.ToString()); sb.Clear(); }
        }
        // Hex of bytes 0..300 (bits 0..2400).
        byte[] head = r.GetBytesAt(0, 2400);
        for (int i = 0; i < head.Length; i += 16)
        {
            lines.Add($"byte{i,4}: " + string.Join(' ', head[i..Math.Min(i + 16, head.Length)].Select(b => $"{b:x2}")));
        }

        string outPath = RepoPath("Debugging/output/p2_region955_bitdump.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        File.WriteAllLines(outPath, lines);
        output.WriteLine($"wrote {outPath}");
    }

    private static string RepoPath(string rel)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.sln"))) { dir = dir.Parent; }
        return Path.Combine(dir!.FullName, rel);
    }
}
