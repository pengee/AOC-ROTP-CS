using Aoc.GameServer.Replay;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

// Extract region 955's full content (the ch19 SNA + the 9 blocks, 29350 bits) as the
// probe payload for the ch19 chain emitter.
public class TmpExtractRegion955(ITestOutputHelper output)
{
    [Fact]
    public void Extract()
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
        Assert.Equal(29350, bits);

        byte[] data = (new Ue5BitReader(content!, bits)).GetBytesAt(0, bits);
        string outPath = RepoPath("Debugging/output/ch19_region955_content.bin");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        File.WriteAllBytes(outPath, data);
        output.WriteLine($"wrote {outPath}: {data.Length} bytes ({bits} bits)");
    }

    private static string RepoPath(string rel)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.sln"))) { dir = dir.Parent; }
        return Path.Combine(dir!.FullName, rel);
    }
}
