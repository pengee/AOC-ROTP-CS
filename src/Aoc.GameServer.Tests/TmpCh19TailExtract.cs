using System.Text.Json;
using Aoc.GameServer.Replay;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

// P2 v3 (2026-10-10b): extract the genuine ch19 fragments chSeq 959-983 (the GUIDExport
// partials + the content regions after the region-955 chain we already emit). The
// AppearanceIDs (the 4 equip slots) ride chSeq 983; the SilhouetteMesh likely rides one of
// these too. Per fragment: the framing flags + the content bits/bytes, so the emitter can
// replay them verbatim with the chSeq continuation. Never hard-fails.
public class TmpCh19TailExtract(ITestOutputHelper output)
{
    private sealed record Frag(
        int ChSeq, bool Reliable, bool Open, bool Close, bool Partial,
        bool PartialInitial, bool PartialFinal, bool HasExports, int ContentBits, byte[] Content);

    [Fact]
    public void Extract()
    {
        var fixturePath = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
        ReplayData? replay = ReplayData.TryLoad(fixturePath);
        Assert.NotNull(replay);

        var frags = new List<Frag>();
        foreach (ReplayPacket pkt in replay!.Packets)
        {
            if (pkt.BunchBits == 0) { continue; }
            foreach (BunchChunk chunk in BunchFramingWalker.FramePacket(pkt))
            {
                if (chunk.Channel != 19 || chunk.ChSeq is < 959 or > 983) { continue; }
                int start = chunk.ContentStartBit;
                int count = chunk.ContentBitCount;
                byte[] content = new byte[(count + 7) / 8];
                for (int b = 0; b < count; b++)
                {
                    int bit = start + b;
                    if ((pkt.Raw[bit >> 3] >> (bit & 7) & 1) != 0) { content[b >> 3] |= (byte)(1 << (b & 7)); }
                }
                frags.Add(new Frag(chunk.ChSeq, chunk.IsReliable, chunk.IsOpen, chunk.IsClose,
                    chunk.IsPartial, chunk.PartialInitial, chunk.PartialFinal, chunk.HasExports,
                    count, content));
            }
        }

        var lines = new List<string>
        {
            $"fragments: {frags.Count}; total content bits: {frags.Sum(f => f.ContentBits)}",
        };
        foreach (Frag f in frags)
        {
            lines.Add($"chSeq={f.ChSeq} BDB={f.ContentBits} rel={f.Reliable} open={f.Open} " +
                      $"close={f.Close} partial={f.Partial} init={f.PartialInitial} " +
                      $"final={f.PartialFinal} pme={f.HasExports} contentBytes={f.Content.Length}");
        }

        // Serialize the fragments for the emitter probe.
        var payload = frags.Select(f => new
        {
            f.ChSeq, f.Reliable, f.Open, f.Close, f.Partial, f.PartialInitial,
            f.PartialFinal, f.HasExports, f.ContentBits,
            Content = Convert.ToHexString(f.Content).ToLowerInvariant(),
        });
        string json = JsonSerializer.Serialize(payload,
            new JsonSerializerOptions { WriteIndented = false });
        string jsonPath = RepoPath("Debugging/output/ch19_tail_fragments.json");
        File.WriteAllText(jsonPath, json);

        string outPath = RepoPath("Debugging/output/p2_ch19_tail.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        File.WriteAllLines(outPath, lines);
        foreach (string line in lines.Take(40)) { output.WriteLine(line); }
    }

    private static string RepoPath(string rel)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.sln"))) { dir = dir.Parent; }
        return Path.Combine(dir!.FullName, rel);
    }
}
