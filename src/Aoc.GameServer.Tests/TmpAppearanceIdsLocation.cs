using Aoc.GameServer.Replay;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

// P2 v3 (2026-10-10b): locate the genuine AppearanceIDs (the 4 equip slots' TypeId +
// RecordGuids) in the capture - which packet, which channel, which chSeq. The region-955
// probe has ZERO bit-level hits, so the array rides a later ch19 region; this pins it.
public class TmpAppearanceIdsLocation(ITestOutputHelper output)
{
    [Fact]
    public void Locate()
    {
        var fixturePath = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
        ReplayData? replay = ReplayData.TryLoad(fixturePath);
        Assert.NotNull(replay);

        ulong typeid = 2616523457551378613;
        ulong[] recordGuids =
            [6064630736269279236, 6064630214426886486, 6064630214427083132, 6064630214427279778];

        var lines = new List<string>();
        int pktIndex = 0;
        foreach (ReplayPacket pkt in replay!.Packets)
        {
            bool hit = Contains(pkt.Raw, typeid) || recordGuids.Any(g => Contains(pkt.Raw, g));
            if (!hit) { pktIndex++; continue; }

            var which = new List<string>();
            if (Contains(pkt.Raw, typeid)) { which.Add("TypeId"); }
            for (int i = 0; i < recordGuids.Length; i++)
            {
                if (Contains(pkt.Raw, recordGuids[i])) { which.Add($"RecordGuid[{i}]"); }
            }

            var bunches = BunchFramingWalker.FramePacket(pkt);
            var bdesc = bunches.Select(b =>
                $"ch{b.Channel}/seq{b.ChSeq}/{b.Kind}{(b.PartialInitial ? "-init" : "")}{(b.PartialFinal ? "-final" : "")}");
            lines.Add($"pkt#{pktIndex} ({pkt.Raw.Length}B): {string.Join(",", which)} | " +
                      string.Join("; ", bdesc));
            pktIndex++;
        }

        string outPath = RepoPath("Debugging/output/p2_appearance_ids_location.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        File.WriteAllLines(outPath, lines);
        foreach (string line in lines.Take(30)) { output.WriteLine(line); }
    }

    private static bool Contains(byte[] data, ulong val)
    {
        byte[] pat = BitConverter.GetBytes(val);
        for (int i = 0; i + pat.Length <= data.Length; i++)
        {
            bool m = true;
            for (int j = 0; j < pat.Length; j++) { if (data[i + j] != pat[j]) { m = false; break; } }
            if (m) { return true; }
        }
        return false;
    }

    private static string RepoPath(string rel)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.sln"))) { dir = dir.Parent; }
        return Path.Combine(dir!.FullName, rel);
    }
}
