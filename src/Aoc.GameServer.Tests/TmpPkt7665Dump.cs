using Aoc.GameServer.Replay;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

// P2 v3 (2026-10-08c): dump pkt#7665 - the export bunch carrying the ch19 actor's
// archetype leaf (guid 0x817231B97E0AE84B @byte 41) and the actor guid (byte 25).
public class TmpPkt7665Dump(ITestOutputHelper output)
{
    [Fact]
    public void Dump()
    {
        var fixturePath = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
        ReplayData? replay = ReplayData.TryLoad(fixturePath);
        Assert.NotNull(replay);

        // The archetype-guid scan (p2_archetype_scan.txt) locates the leaf's packet.
        ReplayPacket pkt = FindArchetypePacket(replay!.Packets);
        Assert.NotNull(pkt);
        var lines = new List<string>
        {
            $"pkt#7665: BunchBits={pkt.BunchBits} raw={pkt.Raw.Length}B",
        };

        // Try the bunch header (may not parse on this packet); dump raw bytes regardless.
        try
        {
            var r = new Ue5BitReader(pkt.Raw, pkt.Raw.Length * 8);
            ParsedBunch? b = PacketParser.ParseBunchHeader(ref r, pkt.Raw.Length * 8, enforceChannelCap: false);
            if (b is not null)
            {
                lines.Add($"bunch: ch={b!.Channel} chSeq={b.CheckSequence} BDB={b.BunchDataBits} " +
                          $"rel={b.IsReliable} ctrl={b.IsControl} open={b.IsOpen} pme={b.HasPackageMapExports} " +
                          $"dataStartBit={r.Position}");
            }
            else
            {
                lines.Add("bunch header: NOT PARSED");
            }
        }
        catch (Exception ex)
        {
            lines.Add($"bunch header: THROW {ex.GetType().Name}: {ex.Message}");
        }

        // Hex of the first 176 raw bytes (the leaf region around the guids).
        byte[] raw2 = pkt.Raw;
        for (int i = 0; i < Math.Min(176, raw2.Length); i += 16)
        {
            lines.Add($"byte{i,4}: " + string.Join(' ', raw2[i..Math.Min(i + 16, raw2.Length)].Select(bb => $"{bb:x2}")));
        }

        string outPath = RepoPath("Debugging/output/p2_pkt7665_dump.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        File.WriteAllLines(outPath, lines);
        output.WriteLine(string.Join(Environment.NewLine, lines.Take(6)));
    }

    private static ReplayPacket? FindArchetypePacket(List<ReplayPacket> packets)
    {
        byte[] archLe = BitConverter.GetBytes(0x817231B97E0AE84B);
        for (int pi = 0; pi < packets.Count; pi++)
        {
            byte[] raw = packets[pi].Raw;
            for (int i = 0; i + archLe.Length <= raw.Length; i++)
            {
                bool m = true;
                for (int j = 0; j < archLe.Length; j++) { if (raw[i + j] != archLe[j]) { m = false; break; } }
                if (m) { return packets[pi]; }
            }
        }
        return null;
    }

    private static string RepoPath(string rel)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.sln"))) { dir = dir.Parent; }
        return Path.Combine(dir!.FullName, rel);
    }
}
