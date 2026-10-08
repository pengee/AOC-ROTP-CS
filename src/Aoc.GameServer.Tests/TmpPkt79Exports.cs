using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

// P2 v3 (2026-10-09b): decode pkt#79's export section - the archetype leaves with the
// REAL paths (the 0x5BBA1FB9 family = the template for the appearance-archetype leaves).
public class TmpPkt79Exports(ITestOutputHelper output)
{
    [Fact]
    public void Decode()
    {
        var fixturePath = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
        ReplayData? replay = ReplayData.TryLoad(fixturePath);
        Assert.NotNull(replay);

        // Locate the packet whose bytes contain the 0x5BBA1FB9 archetype leaf.
        byte[] le = BitConverter.GetBytes(0x000005BBA1FB9000);
        ReplayPacket pkt = null;
        foreach (ReplayPacket p in replay!.Packets)
        {
            byte[] raw = p.Raw;
            for (int i = 0; i + le.Length <= raw.Length; i++)
            {
                bool m = true;
                for (int j = 0; j < le.Length; j++) { if (raw[i + j] != le[j]) { m = false; break; } }
                if (m) { pkt = p; break; }
            }
            if (pkt != null) { break; }
        }
        Assert.NotNull(pkt);

        var lines = new List<string> { $"pkt: BunchBits={pkt!.BunchBits} raw={pkt.Raw.Length}B" };
        var r = new Ue5BitReader(pkt.Raw, pkt.Raw.Length * 8);
        try
        {
            ParsedBunch? b = PacketParser.ParseBunchHeader(ref r, pkt.Raw.Length * 8, enforceChannelCap: false);
            lines.Add(b is null ? "bunch: NOT PARSED" :
                $"bunch: ch={b!.Channel} chSeq={b.CheckSequence} BDB={b.BunchDataBits} pme={b.HasPackageMapExports} dataStartBit={r.Position}");
        }
        catch (Exception ex) { lines.Add($"bunch parse threw: {ex.GetType().Name}"); }

        // Export section: [1 bit][u32 count][entries] - read the count, then walk entries
        // with the PackageMapExporter entry form (guid/flags/outer-recursive/path/checksum).
        int bit0 = r.ReadBit();
        uint count = r.ReadUInt32();
        lines.Add($"export section: bHasRepLayoutExport={bit0} NumGUIDs={count} at bit {r.Position}");
        for (int e = 0; e < (int)Math.Min(count, 24) && r.Position + 136 < pkt.Raw.Length * 8; e++)
        {
            int entryStart = r.Position;
            FIntrepidNetworkGUID guid = IntrepidNetGuid.Read(ref r);
            if (guid.ObjectId == 0)
            {
                lines.Add($"  entry{e} @bit{entryStart}: NULL guid terminator");
                break;
            }
            byte flags = r.ReadUInt8();
            string desc = $"guid=0x{guid.ObjectId:X} sid={guid.ServerId} rnd={guid.Randomizer} flags=0x{flags:x2}";
            if ((flags & 0x01) == 0)
            {
                lines.Add($"  entry{e} @bit{entryStart}: {desc} (no path)");
                continue;
            }
            // outer: recursive - read one outer guid + its path if flagged, deepest-first is
            // flattened in the serializer as [outer guid][outer path] before [path][checksum].
            FIntrepidNetworkGUID outer = IntrepidNetGuid.Read(ref r);
            string outerPath = "";
            if (outer.ObjectId != 0)
            {
                byte oflags = r.ReadUInt8();
                if ((oflags & 0x01) != 0)
                {
                    outerPath = " outerPath=" + r.ReadFString();
                }
            }
            string path = r.ReadFString();
            uint checksum = 0;
            if ((flags & 0x04) != 0) { checksum = r.ReadUInt32(); }
            lines.Add($"  entry{e} @bit{entryStart}: {desc} path=\"{path}\"{outerPath} " +
                      $"outer=[0x{outer.ObjectId:X} sid={outer.ServerId}] checksum=0x{checksum:x8}");
        }

        string outPath = RepoPath("Debugging/output/p2_pkt79_exports.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        File.WriteAllLines(outPath, lines);
        output.WriteLine(string.Join(Environment.NewLine, lines.Take(12)));
    }

    private static string RepoPath(string rel)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.sln"))) { dir = dir.Parent; }
        return Path.Combine(dir!.FullName, rel);
    }
}
