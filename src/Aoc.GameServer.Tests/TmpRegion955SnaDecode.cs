using Aoc.GameServer.Replay;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

// P2 v3 (2026-10-08): decode region 955 as the SNA ([guid][archetype][level][transform])
// with the verified SpawnHeaderReader. If it decodes cleanly, the ch19 chain = the
// standard actor-open (exports-initial + SNA + the content blocks), the "SIP 7442
// payload" was a misread of the archetype/level guids, and the morphs ride the blocks
// after the transform.
public class TmpRegion955SnaDecode(ITestOutputHelper output)
{
    [Fact]
    public void Decode()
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

        var lines = new List<string> { $"region 955: {bits} bits" };
        var r = new Ue5BitReader(content!, bits);
        r.SetBunchEnd(bits);
        try
        {
            SerializeNewActorHeader sna = SpawnHeaderReader.ReadSerializeNewActor(ref r);
            lines.Add($"SNA actor: obj=0x{sna.Actor.ObjectId:X} sid={sna.Actor.ServerId} rnd={sna.Actor.Randomizer}");
            lines.Add($"SNA archetype: obj=0x{sna.Archetype.ObjectId:X} sid={sna.Archetype.ServerId} rnd={sna.Archetype.Randomizer}");
            lines.Add($"SNA level: obj=0x{sna.Level.ObjectId:X} sid={sna.Level.ServerId} rnd={sna.Level.Randomizer}");
            var loc = sna.Transform.Location;
            var rot = sna.Transform.Rotation;
            var scl = sna.Transform.Scale;
            var vel = sna.Transform.Velocity;
            lines.Add($"SNA transform: loc=[{loc.X:0.##},{loc.Y:0.##},{loc.Z:0.##}] has={loc.Has} " +
                      $"rot=[{rot.X:0.##},{rot.Y:0.##},{rot.Z:0.##}] has={rot.Has} " +
                      $"scale=[{scl.X:0.##},{scl.Y:0.##},{scl.Z:0.##}] has={scl.Has} " +
                      $"vel=[{vel.X:0.##},{vel.Y:0.##},{vel.Z:0.##}] has={vel.Has}");
            lines.Add($"SNA ends at bit {r.Position} of {bits}");
        }
        catch (Exception ex)
        {
            lines.Add($"SNA decode FAILED: {ex.GetType().Name}: {ex.Message} at bit {r.Position}");
        }

        string outPath = RepoPath("Debugging/output/p2_region955_sna.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        File.WriteAllLines(outPath, lines);
        output.WriteLine(string.Join(Environment.NewLine, lines));
    }

    private static string RepoPath(string rel)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.sln"))) { dir = dir.Parent; }
        return Path.Combine(dir!.FullName, rel);
    }
}
