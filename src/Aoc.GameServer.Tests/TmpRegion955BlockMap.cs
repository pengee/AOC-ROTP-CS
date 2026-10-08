using Aoc.GameServer.Replay;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

// P2 v3 groundwork (2026-10-06i): region 955 = MANY content blocks (the ch19 chain:
// the channel actor + the stably "Character Appearance" sub-object + DYNAMIC class-guid
// sub-object blocks carrying the morph data). Walk with the production ContentBlockReader
// and map every block's bounds + FString hits.
public class TmpRegion955BlockMap(ITestOutputHelper output)
{
    [Fact]
    public void Map()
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

        var lines = new List<string> { $"region 955: {bits} bits - blocks from the SNA end (487)" };
        var r = new Ue5BitReader(content!, bits);
        r.SetBunchEnd(bits);
        r.Position = 487;
        int blockIdx = 0;
        while (r.Position + 2 < bits && blockIdx < 64)
        {
            int start = r.Position;
            ContentBlockReader.ContentBlock? blk;
            try
            {
                blk = ContentBlockReader.ReadBlock(ref r, capturePayload: true, forceUnconditionalGuid: true);
            }
            catch (Exception ex)
            {
                lines.Add($"blk{blockIdx} @bit{start}: THROW {ex.GetType().Name}: {ex.Message}");
                break;
            }
            if (blk is null)
            {
                lines.Add($"blk{blockIdx} @bit{start}: null (walk end) pos={r.Position}");
                break;
            }
            var b = blk.Value;
            string desc = $"type={b.Type} payloadBits={b.PayloadBits}";
            if (b.SubGuid.ObjectId != 0) { desc += $" subGuid=0x{b.SubGuid.ObjectId:X} sid={b.SubGuid.ServerId}"; }
            var hits = StringsIn(content!, bits, start, Math.Min(bits, r.Position));
            lines.Add($"blk{blockIdx} @bit{start}..{r.Position} {desc} fstrings={hits.Count}");
            foreach (string h in hits.Take(5)) { lines.Add("    " + h); }
            blockIdx++;
        }
        lines.Add($"walk ended at {r.Position}/{bits}, blocks={blockIdx}");

        string outPath = RepoPath("Debugging/output/p2_region955_blockmap.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        File.WriteAllLines(outPath, lines);
        output.WriteLine($"wrote {outPath}");
    }

    private static List<string> StringsIn(byte[] content, int totalBits, int fromBit, int toBit)
    {
        var hits = new List<string>();
        for (int bit = Math.Max(fromBit, 0); bit + 8 * 8 <= toBit && hits.Count < 20; bit++)
        {
            uint len = 0;
            for (int i = 0; i < 32; i++)
            {
                if (((content[(bit + i) >> 3] >> ((bit + i) & 7)) & 1) != 0) { len |= 1u << i; }
            }
            if (len is < 4 or > 64 || bit + 32 + (int)len * 8 > toBit) { continue; }
            bool printable = true;
            var chars = new char[len];
            for (int i = 0; i < (int)len - 1; i++)
            {
                char c = (char)ByteAt(content, bit + 32 + i * 8);
                chars[i] = c;
                if (c is < (char)0x20 or > (char)0x7E) { printable = false; break; }
            }
            if (!printable) { continue; }
            if (ByteAt(content, bit + 32 + ((int)len - 1) * 8) != 0) { continue; }
            hits.Add($"@bit{bit} len={len} \"{new string(chars, 0, (int)len - 1)}\"");
        }
        return hits;
    }

    private static int ByteAt(byte[] content, int bit)
    {
        int v = 0;
        for (int i = 0; i < 8; i++)
        {
            if (((content[(bit + i) >> 3] >> ((bit + i) & 7)) & 1) != 0) { v |= 1 << i; }
        }
        return v;
    }

    private static string RepoPath(string rel)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.sln"))) { dir = dir.Parent; }
        return Path.Combine(dir!.FullName, rel);
    }
}
