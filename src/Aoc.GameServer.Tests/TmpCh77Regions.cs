using Aoc.GameServer.Replay;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

// r62: what did the GENUINE send on ch77 — one partial window (954 initial + 955 final)
// or two independent bunches? The reassembler mirrors the client's window logic, so its
// region output for ch77 answers it from the fixture.
public class TmpCh77Regions(ITestOutputHelper output)
{
    [Fact]
    public void Map()
    {
        var fixturePath = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
        ReplayData? replay = ReplayData.TryLoad(fixturePath);
        Assert.NotNull(replay);

        var lines = new List<string>();
        int pktIdx = 0;
        var reassembler = new PartialReassembler(region =>
        {
            if (region.Channel == 77)
            {
                lines.Add($"REGION ch77 seq={region.ChSeq} contentBits={region.ContentBits}");
            }
        });
        int ch77Bunches = 0;
        foreach (ReplayPacket pkt in replay!.Packets)
        {
            pktIdx++;
            if (pkt.BunchBits == 0) { continue; }
            foreach (BunchChunk chunk in BunchFramingWalker.FramePacket(pkt))
            {
                if (chunk.Channel == 77)
                {
                    lines.Add($"BUNCH pkt#{pktIdx} ch={chunk.Channel} seq={chunk.ChSeq} idx={chunk.Index} " +
                        $"reliable={chunk.IsReliable} partial={chunk.IsPartial} initial={chunk.PartialInitial} " +
                        $"final={chunk.PartialFinal} open={chunk.IsOpen} close={chunk.IsClose} " +
                        $"exports={chunk.HasExports} bits={chunk.ContentBitCount} name={chunk.ChannelName}");
                    ch77Bunches++;
                }
                reassembler.Feed(chunk, pkt.Raw);
            }
        }
        reassembler.AbandonAll();
        lines.Insert(0, $"ch77 bunches: {ch77Bunches}");
        string outPath = RepoPath("Debugging/output/ch77_genuine_framing.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        File.WriteAllLines(outPath, lines);
        output.WriteLine($"wrote {outPath} ({lines.Count} lines)");
        foreach (string line in lines.Take(20)) { output.WriteLine(line); }
    }

    private static string RepoPath(string rel)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.sln"))) { dir = dir.Parent; }
        return Path.Combine(dir!.FullName, rel);
    }
}
