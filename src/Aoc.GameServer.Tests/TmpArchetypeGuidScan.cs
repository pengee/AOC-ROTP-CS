using Aoc.GameServer.Replay;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

// P2 v3 (2026-10-08b): find the ch19 actor's archetype guid (0x817231B97E0AE84B) and the
// actor guid (0x9DCCA2|60) in the capture's export entries - their leaves carry the paths
// the client needs to resolve them.
public class TmpArchetypeGuidScan(ITestOutputHelper output)
{
    [Fact]
    public void Scan()
    {
        var fixturePath = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
        ReplayData? replay = ReplayData.TryLoad(fixturePath);
        Assert.NotNull(replay);

        // The archetype guid's LE byte pattern.
        ulong arch = 0x817231B97E0AE84B;
        byte[] archLe = BitConverter.GetBytes(arch);
        // The actor guid: obj 0x9DCCA2 + sid 60.
        byte[] actorLe = [0xA2, 0xCC, 0x9D, 0x00, 0x00, 0x00, 0x00, 0x00, 0x3C, 0x00, 0x00, 0x00];

        var lines = new List<string>();
        int archHits = 0, actorHits = 0;
        for (int pi = 0; pi < replay!.Packets.Count; pi++)
        {
            ReplayPacket pkt = replay.Packets[pi];
            byte[] raw = pkt.Raw;
            for (int i = 0; i + archLe.Length <= raw.Length; i++)
            {
                bool m = true;
                for (int j = 0; j < archLe.Length; j++) { if (raw[i + j] != archLe[j]) { m = false; break; } }
                if (m)
                {
                    archHits++;
                    if (archHits <= 6)
                    {
                        lines.Add($"archetype guid @pkt#{pi} BunchBits={pkt.BunchBits} byte {i}");
                    }
                }
            }
            for (int i = 0; i + actorLe.Length <= raw.Length; i++)
            {
                bool m = true;
                for (int j = 0; j < actorLe.Length; j++) { if (raw[i + j] != actorLe[j]) { m = false; break; } }
                if (m)
                {
                    actorHits++;
                    if (actorHits <= 6)
                    {
                        lines.Add($"actor guid @pkt#{pi} BunchBits={pkt.BunchBits} byte {i}");
                    }
                }
            }
        }
        lines.Add($"archetype guid bytes found: {archHits}; actor guid: {actorHits}");
        foreach (string l in lines.Take(12)) { output.WriteLine(l); }

        string outPath = RepoPath("Debugging/output/p2_archetype_scan.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        File.WriteAllLines(outPath, lines);
    }

    private static string RepoPath(string rel)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.sln"))) { dir = dir.Parent; }
        return Path.Combine(dir!.FullName, rel);
    }
}
