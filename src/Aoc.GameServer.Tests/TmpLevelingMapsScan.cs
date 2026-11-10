using System.Text;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

// G4 (2026-11-08): decode the XPTracker (ULevelingComponent) payload HEAD (3148..8751) - the
// region before the design-map chain. Hypothesis: it is the OTHER ULevelingComponent FFMaps
// (ExperienceFastMap / ExperienceDebtFastMap / LevelingCertificationsFastMap, all
// FFMap<FDesignDataObjectId,int64>) written in the SAME [guid64][table-type-id64][value] form
// as the SkillPoint/SkillRank chain (MapEntryWriter), just with different table-type ids.
// Method: scan the whole XPTracker payload for [design-id-family guid][64-bit value] and
// cluster by the follower 64-bit (the candidate table type id) + bit position, so the map
// regions + their owning tables fall out. Scratch - one-shot.
public class TmpLevelingMapsScan(ITestOutputHelper output)
{
    // The ULevelingComponent payload within window B (PlayerConfigWindowWalkTests pins 3148..11199).
    private const int PayloadStart = 3148;
    private const int PayloadEnd = 11199;
    private const int ChainStart = 8751;
    private const int ChainEnd = 11199;

    [Fact]
    public void Scan()
    {
        var sb = new StringBuilder();
        byte[] win = LoadWindowB(out int bits);

        // Collect every 64-bit value that is a design-id-family guid, and its following 64-bit
        // (the candidate table-type id), over the whole payload.
        var entries = new List<(int Pos, ulong Guid, ulong Follower)>();
        for (int p = PayloadStart; p + 128 <= PayloadEnd; p++)
        {
            var r = new Ue5BitReader(win) { Position = p };
            ulong g = r.ReadUInt64();
            if (!MapEntryWriter.IsDesignIdFamily(g)) { continue; }
            ulong follower = r.ReadUInt64();
            entries.Add((p, g, follower));
        }

        // Cluster by the follower (candidate table type id).
        var byFollower = entries
            .GroupBy(e => e.Follower)
            .OrderByDescending(g => g.Count())
            .ToList();
        sb.AppendLine($"design-id-family hits: {entries.Count} over [{PayloadStart}..{PayloadEnd})");
        sb.AppendLine("follower(64-bit) clusters (candidate table type id):");
        foreach (var grp in byFollower)
        {
            int minP = grp.Min(e => e.Pos), maxP = grp.Max(e => e.Pos);
            sb.AppendLine($"  0x{grp.Key:X16} = {grp.Key}  count={grp.Count()}  pos {minP}..{maxP}  " +
                          $"(in-chain={minP >= ChainStart})");
        }

        // The known Skill/SkillRank prefixes vs any NEW table ids in the head.
        sb.AppendLine($"\nknown A(Skill) low64 = 0x{MapEntryWriter.PrefixLow64(DesignMapGroup.SkillRank16):X16}");
        sb.AppendLine($"known B(SkillRank) low64 = 0x{MapEntryWriter.PrefixLow64(DesignMapGroup.SkillTreePurchase):X16}");
        var headGroups = byFollower.Where(g => g.Any(e => e.Pos < ChainStart)).ToList();
        sb.AppendLine($"\nclusters that appear in the HEAD (<{ChainStart}):");
        foreach (var grp in headGroups)
        {
            var headHits = grp.Where(e => e.Pos < ChainStart).OrderBy(e => e.Pos).ToList();
            sb.AppendLine($"  0x{grp.Key:X16}: {headHits.Count} head hits, first at {headHits[0].Pos} " +
                          $"(guid 0x{headHits[0].Guid:X16})");
        }

        // Spine: the sequence of (pos, guid, table-id) in the head, adjacent-guid stride.
        sb.AppendLine("\nHEAD spine (first 40 design-guid hits before the chain):");
        foreach (var e in entries.Where(e => e.Pos < ChainStart).OrderBy(e => e.Pos).Take(40))
        {
            sb.AppendLine($"  @{e.Pos}: guid 0x{e.Guid:X16} follower 0x{e.Follower:X16}");
        }

        // Characterize the head: the walk-chain prelude + a stride histogram of its 1-bits.
        var r0 = new Ue5BitReader(win) { Position = PayloadStart };
        sb.AppendLine($"\nhead prelude: [bit0={r0.ReadBit()}] then SIP=");
        r0.Position = PayloadStart + 1;
        sb.AppendLine($"  SIP(ordinal?)={r0.ReadSip()}  (pos now {r0.Position})");
        // 1-bit run positions in the head (reveals fixed strides = repeated records).
        var ones = new List<int>();
        for (int i = PayloadStart; i < ChainStart; i++)
        {
            var q = new Ue5BitReader(win) { Position = i };
            if (q.ReadBit() == 1) { ones.Add(i); }
        }
        sb.AppendLine($"head 1-bit count = {ones.Count} (head = {ChainStart - PayloadStart} bits)");
        var gaps = new Dictionary<int, int>();
        for (int i = 1; i < ones.Count; i++)
        {
            int g = ones[i] - ones[i - 1];
            gaps[g] = gaps.GetValueOrDefault(g) + 1;
        }
        sb.AppendLine($"top 1-bit gaps (stride): {string.Join(", ", gaps.OrderByDescending(k => k.Value).Take(12).Select(k => $"{k.Value}x{k.Key}b"))}");
        // First 256 bits of the head as a bit string, 32-wide.
        sb.AppendLine("head bits 3148..3404:");
        var hb = new StringBuilder();
        for (int i = PayloadStart; i < PayloadStart + 256 && i < ChainStart; i++)
        {
            var q = new Ue5BitReader(win) { Position = i };
            hb.Append(q.ReadBit());
            if ((i - PayloadStart + 1) % 32 == 0) { hb.Append($"\n  [{i - 31}..{i}] "); }
        }
        sb.AppendLine("  [" + PayloadStart + "..] " + hb);

        // The 32 bits immediately before the chain (the chain's own count/terminator framing).
        sb.AppendLine($"\nbits {ChainStart - 96}..{ChainStart}:");
        var pb = new StringBuilder();
        for (int i = ChainStart - 96; i < ChainStart; i++)
        {
            var q = new Ue5BitReader(win) { Position = i };
            pb.Append(q.ReadBit());
            if ((i - (ChainStart - 96) + 1) % 32 == 0) { pb.Append("|"); }
        }
        sb.AppendLine("  " + pb);

        output.WriteLine(sb.ToString());
    }

    private static byte[] LoadWindowB(out int totalBits)
    {
        PlayerConfigWindowProbe.Fragment[] frags =
            [.. PlayerConfigWindowProbe.Fragments.Where(f => f.ChSeq is >= 993 and <= 996)];
        totalBits = frags.Sum(f => f.ContentBits);
        byte[] buf = new byte[(totalBits + 7) / 8];
        int dst = 0;
        foreach (var f in frags)
        {
            for (int i = 0; i < f.ContentBits; i++)
            {
                if (((f.Content[i >> 3] >> (i & 7)) & 1) != 0) { buf[dst >> 3] |= (byte)(1 << (dst & 7)); }
                dst++;
            }
        }
        return buf;
    }
}
