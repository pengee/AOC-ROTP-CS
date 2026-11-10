using System.Text;
using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

// G4 (2026-11-08): the XPTracker (ULevelingComponent) payload HEAD structure. IDA confirmed the
// five maps are TFastMap<FFMap> keyed by FDesignDataObjectId (element = [objectId u64][tableTypeId
// u64][value]), matching MapEntryWriter. The design-id-family scan found the head (3148..8751) has
// ZERO Skill/SkillRank keys - but the head may hold the OTHER maps (Experience/Debt/Certifications)
// keyed by DIFFERENT table type ids. This scan clusters ANY [u64 a][u64 b] pair in the head by the
// follower b (candidate table type id) where b repeats >= 3 times, revealing map regions + counts.
public class TmpLevelingHeadClusters(ITestOutputHelper output)
{
    private const int HeadStart = 3148;
    private const int ChainStart = 8751;

    [Fact]
    public void Scan()
    {
        var sb = new StringBuilder();
        byte[] win = LoadWindowB(out _);

        // Over the head, tally every u64 that appears as the FOLLOWER of some position where the
        // preceding u64 looks like an id (>= 2^40). A repeated follower = a table type id.
        var follower = new Dictionary<ulong, (int Count, int First, List<int> Pos)>();
        for (int p = HeadStart; p + 128 <= ChainStart; p++)
        {
            var r = new Ue5BitReader(win) { Position = p };
            ulong a = r.ReadUInt64();
            ulong b = r.ReadUInt64();
            if (a < (1UL << 40)) { continue; }
            if (b < (1UL << 40)) { continue; }   // table type ids are high-value like the design ones
            if (!follower.TryGetValue(b, out var e)) { e = (0, p, new List<int>()); }
            follower[b] = (e.Count + 1, e.First, e.Pos);
            if (e.Pos.Count < 6) { e.Pos.Add(p); }
        }

        sb.AppendLine("head [a u64][b u64] pair followers (candidate table type ids) with count>=3:");
        foreach (var kv in follower.Where(k => k.Value.Count >= 3).OrderByDescending(k => k.Value.Count))
        {
            sb.AppendLine($"  tableTypeId? 0x{kv.Key:X16} count={kv.Value.Count} first@{kv.Value.First} " +
                          $"pos=[{string.Join(",", kv.Value.Pos)}]");
        }

        // Also: the two known map type-ids repeated anywhere in the head? (they shouldn't be).
        ulong skill = 0x04224F3ACCDD26A6UL, rank = 0x434767EE0D8559ECUL;
        sb.AppendLine($"\nhead occurrences: Skill-table-id={follower.GetValueOrDefault(skill).Count} " +
                      $"SkillRank-table-id={follower.GetValueOrDefault(rank).Count}");

        // Head high-entropy byte windows: 1-bit density per 128-bit block, to find where the head
        // is dense (records) vs sparse (zeros/framing).
        sb.AppendLine("\nhead 1-bit density per 256-bit block (128b blocks x, showing nonzero):");
        for (int blk = HeadStart; blk < ChainStart; blk += 256)
        {
            int ones = 0;
            int end = Math.Min(blk + 256, ChainStart);
            for (int i = blk; i < end; i++)
            {
                var q = new Ue5BitReader(win) { Position = i };
                ones += q.ReadBit();
            }
            if (ones > 0) { sb.AppendLine($"  @{blk}..{end}: {ones}/{end - blk} ones"); }
        }

        // DECODE: the 233-bit-stride record (head ledger). One record from 3454.
        sb.AppendLine("\n233b-record decode @3454 (the head ledger element):");
        var rr = new Ue5BitReader(win) { Position = 3454 };
        ulong rA = rr.ReadUInt64();
        ulong rB = rr.ReadUInt64();
        sb.AppendLine($"  u64@3454 = 0x{rA:X16}; u64@3518 = 0x{rB:X16}");
        // bits of the record as 32-bit words
        var rec = new StringBuilder("  233b as words: ");
        for (int i = 3454; i < 3454 + 233; i += 32)
        {
            var q = new Ue5BitReader(win) { Position = i };
            rec.Append($"@{i}:0x{q.ReadBits(Math.Min(32, 3454 + 233 - i)):X8}  ");
        }
        sb.AppendLine(rec.ToString());

        // The design-chain PRE-FRAME: bits [8560..8751] — look for a SIP(16) count + ordinal.
        sb.AppendLine("\npre-chain frame 8560..8760 (bit string, 32-wide):");
        var pc = new StringBuilder();
        for (int i = 8560; i < 8760; i++)
        {
            var q = new Ue5BitReader(win) { Position = i };
            pc.Append(q.ReadBit());
            if ((i - 8560 + 1) % 32 == 0) { pc.Append($"|{i + 1} "); }
        }
        sb.AppendLine("  " + pc);
        // Try SIP reads at candidate offsets in the pre-frame.
        foreach (int off in new[] { 8688, 8690, 8718, 8719, 8735 })
        {
            var q = new Ue5BitReader(win) { Position = off };
            ulong? sip = q.ReadSip();
            sb.AppendLine($"  SIP@{off} = {sip?.ToString() ?? "null"}");
        }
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
