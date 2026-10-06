using Aoc.GameServer.Replay;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

public class TmpExtractGenuinePayload(ITestOutputHelper output)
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
        int payloadStart = 145;
        int payloadEnd = 7587;
        var r = new Ue5BitReader(content!, bits);
        r.SetBunchEnd(bits);
        byte[] payload = r.GetBytesAt(payloadStart, payloadEnd - payloadStart);
        string outPath = RepoPath("Debugging/output/appearance_genuine_payload.bin");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        File.WriteAllBytes(outPath, payload);
        output.WriteLine($"wrote {outPath}: {payload.Length} bytes ({payloadEnd - payloadStart} bits)");
    }

    private static string RepoPath(string rel)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.sln"))) { dir = dir.Parent; }
        return Path.Combine(dir!.FullName, rel);
    }
}
