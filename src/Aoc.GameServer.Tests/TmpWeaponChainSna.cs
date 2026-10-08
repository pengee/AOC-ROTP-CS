using Aoc.GameServer.Replay;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

// P2 v3 (2026-10-09): decode the COMPLETE ch19-family chains (regions 959-975 = the
// weapon-appearance chain 972 + the distant players' chains) SNAs to get their archetype
// guids; the weapon chain is COMPLETE so its archetype's leaf (with the REAL path form)
// must be somewhere in the capture.
public class TmpWeaponChainSna(ITestOutputHelper output)
{
    [Fact]
    public void Decode()
    {
        var fixturePath = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
        ReplayData? replay = ReplayData.TryLoad(fixturePath);
        Assert.NotNull(replay);

        var lines = new List<string>();
        var archetypeGuids = new List<ulong>();
        var reassembler = new PartialReassembler(region =>
        {
            if (region.Channel == 19 && region.ChSeq >= 959 && region.ChSeq <= 975)
            {
                var r = new Ue5BitReader(region.Content, region.ContentBits);
                r.SetBunchEnd(region.ContentBits);
                try
                {
                    SerializeNewActorHeader sna = SpawnHeaderReader.ReadSerializeNewActor(ref r);
                    lines.Add($"region chSeq={region.ChSeq} ({region.ContentBits}b): " +
                              $"actor=0x{sna.Actor.ObjectId:X}|{sna.Actor.ServerId}|{sna.Actor.Randomizer} " +
                              $"arch=0x{sna.Archetype.ObjectId:X}|{sna.Archetype.ServerId} " +
                              $"level=0x{sna.Level.ObjectId:X}|{sna.Level.ServerId}");
                    if (sna.Archetype.ObjectId != 0 && sna.Archetype.ServerId == 0)
                    {
                        archetypeGuids.Add(sna.Archetype.ObjectId);
                    }
                }
                catch (Exception ex)
                {
                    lines.Add($"region chSeq={region.ChSeq}: SNA decode failed: {ex.GetType().Name}");
                }
            }
        });
        foreach (ReplayPacket pkt in replay!.Packets)
        {
            if (pkt.BunchBits == 0) { continue; }
            foreach (BunchChunk chunk in BunchFramingWalker.FramePacket(pkt))
            {
                reassembler.Feed(chunk, pkt.Raw);
            }
        }
        reassembler.AbandonAll();

        // Scan the capture for each archetype guid's LE bytes (the leaf!).
        foreach (ulong arch in archetypeGuids.Distinct().Take(8))
        {
            byte[] le = BitConverter.GetBytes(arch);
            int hits = 0;
            foreach (ReplayPacket pkt in replay!.Packets)
            {
                byte[] raw = pkt.Raw;
                for (int i = 0; i + le.Length <= raw.Length; i++)
                {
                    bool m = true;
                    for (int j = 0; j < le.Length; j++) { if (raw[i + j] != le[j]) { m = false; break; } }
                    if (m)
                    {
                        hits++;
                        if (hits <= 3) { lines.Add($"  arch 0x{arch:X} leaf @pkt byte {i} (BunchBits={pkt.BunchBits})"); }
                        break;
                    }
                }
            }
            lines.Add($"  arch 0x{arch:X}: {hits} packet(s) contain its bytes");
        }

        string outPath = RepoPath("Debugging/output/p2_weapon_chain_sna.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        File.WriteAllLines(outPath, lines);
        output.WriteLine(string.Join(Environment.NewLine, lines.Take(14)));
    }

    private static string RepoPath(string rel)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.sln"))) { dir = dir.Parent; }
        return Path.Combine(dir!.FullName, rel);
    }
}
