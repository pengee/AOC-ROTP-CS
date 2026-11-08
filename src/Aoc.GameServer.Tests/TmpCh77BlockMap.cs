using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

// r62: walk the MERGED genuine ch77 window content (954 initial || 955 final, 9698 bits)
// with the production ContentBlockReader to pin the exact start bit of the LAST block
// (the dynamic ULevelingComponent block whose map read crashes on the fresh component).
public class TmpCh77BlockMap(ITestOutputHelper output)
{
    [Fact]
    public void Map()
    {
        byte[] final = Ch77ReplyProbe.Final.Bytes;
        int totalBits = Ch77ReplyProbe.Final.Bits;
        Assert.Equal(6905, totalBits);

        var lines = new List<string> { $"the closer content: {totalBits} bits - the targeted boundary probes" };
        foreach (int start in new[] { 4684, 4700, 4750, 4780, 4800, 4806, 4810, 4812, 4814 })
        {
            var r = new Ue5BitReader(final, totalBits);
            r.SetBunchEnd(totalBits);
            r.Position = start;
            string desc;
            try
            {
                var blk = ContentBlockReader.ReadBlock(ref r, capturePayload: false, forceUnconditionalGuid: true);
                if (blk is null) { desc = "null"; }
                else
                {
                    var b = blk.Value;
                    desc = $"type={b.Type} payloadBits={b.PayloadBits} consumed={b.ConsumedBits} hardOverflow={b.HardOverflow}";
                    if (b.SubGuid.ObjectId != 0) { desc += $" sub={b.SubGuid.ObjectId}|{b.SubGuid.ServerId}|0x{b.SubGuid.Randomizer:X}"; }
                    if (b.ClassGuid.ObjectId != 0) { desc += $" class={b.ClassGuid.ObjectId:X}|{b.ClassGuid.ServerId}"; }
                    desc += $" endPos={r.Position}";
                }
            }
            catch (Exception ex) { desc = $"THROW {ex.GetType().Name}: {ex.Message}"; }
            lines.Add($"start={start}: {desc}");
        }

        string outPath = RepoPath("Debugging/output/ch77_merged_blockmap.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        File.WriteAllLines(outPath, lines);
        output.WriteLine($"wrote {outPath}");
        foreach (string line in lines) { output.WriteLine(line); }
    }

    private static string RepoPath(string rel)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.sln"))) { dir = dir.Parent; }
        return Path.Combine(dir!.FullName, rel);
    }
}
