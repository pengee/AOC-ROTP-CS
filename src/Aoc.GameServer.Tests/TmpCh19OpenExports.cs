using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

// P2 v3 (2026-10-09d): the genuine ch19 open bunch - the exports-only partial-initial
// before the region (chSeq 955). Decode every ch19 fragment's header + export section from
// chSeq 948 up, so the sub-object registrations (BaseCharacterInfo etc.) and their exact
// flag/outer forms are captured. The walker's own decoded fields are authoritative (the
// fixture's packets carry the 38-bit client prefix; re-parsing from bit 0 misreads).
// Never hard-fails.
public class TmpCh19OpenExports(ITestOutputHelper output)
{
    [Fact]
    public void Decode()
    {
        var fixturePath = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
        ReplayData? replay = ReplayData.TryLoad(fixturePath);
        Assert.NotNull(replay);

        var lines = new List<string>();
        var reassembler = new PartialReassembler(region => { });
        foreach (ReplayPacket pkt in replay!.Packets)
        {
            if (pkt.BunchBits == 0) { continue; }
            foreach (BunchChunk chunk in BunchFramingWalker.FramePacket(pkt))
            {
                if (chunk.Channel != 19 || chunk.ChSeq is < 900 or > 981) { reassembler.Feed(chunk, pkt.Raw); continue; }
                var r = new Ue5BitReader(pkt.Raw, pkt.Raw.Length * 8);
                try
                {
                    lines.Add($"chSeq={chunk.ChSeq} BDB={chunk.ContentBitCount} rel={chunk.IsReliable} " +
                              $"open={chunk.IsOpen} partial={chunk.IsPartial} init={chunk.PartialInitial} " +
                              $"final={chunk.PartialFinal} pme={chunk.HasExports} " +
                              $"contentStartBit={chunk.ContentStartBit} kind={chunk.Kind}");
                    if (chunk.HasExports)
                    {
                        r.Position = chunk.ContentStartBit;
                        int bit0 = r.ReadBit();
                        uint count = r.ReadUInt32();
                        lines.Add($"  exports: bit0={bit0} NumGUIDs={count}");
                        for (int e = 0; e < (int)Math.Min(count, 40) && r.Position + 40 < pkt.Raw.Length * 8; e++)
                        {
                            int entryStart = r.Position;
                            FIntrepidNetworkGUID guid = IntrepidNetGuid.Read(ref r);
                            if (guid.ObjectId == 0)
                            {
                                lines.Add($"  entry{e}: NULL terminator");
                                break;
                            }
                            byte flags = r.ReadUInt8();
                            string desc = $"guid=0x{guid.ObjectId:X} sid={guid.ServerId} rnd={guid.Randomizer} flags=0x{flags:x2}";
                            if ((flags & 0x01) == 0)
                            {
                                lines.Add($"  entry{e}: {desc} (no path)");
                                continue;
                            }
                            FIntrepidNetworkGUID outer = IntrepidNetGuid.Read(ref r);
                            string outerPath = "";
                            if (outer.ObjectId != 0)
                            {
                                byte oflags = r.ReadUInt8();
                                if ((oflags & 0x01) != 0) { outerPath = " outerPath=" + r.ReadFString(); }
                            }
                            string path = r.ReadFString();
                            uint checksum = 0;
                            if ((flags & 0x04) != 0) { checksum = r.ReadUInt32(); }
                            lines.Add($"  entry{e}: {desc} path=\"{path}\"{outerPath} " +
                                      $"outer=[0x{outer.ObjectId:X} sid={outer.ServerId}] checksum=0x{checksum:x8}");
                        }
                    }
                }
                catch (Exception ex)
                {
                    lines.Add($"chSeq={chunk.ChSeq} walk threw: {ex.GetType().Name}: {ex.Message[..Math.Min(120, ex.Message.Length)]}");
                }
                reassembler.Feed(chunk, pkt.Raw);
            }
        }
        reassembler.AbandonAll();

        string outPath = RepoPath("Debugging/output/p2_ch19_open_exports.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        File.WriteAllLines(outPath, lines);
        foreach (string line in lines.Take(50)) { output.WriteLine(line); }
    }

    private static string RepoPath(string rel)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.sln"))) { dir = dir.Parent; }
        return Path.Combine(dir!.FullName, rel);
    }
}
