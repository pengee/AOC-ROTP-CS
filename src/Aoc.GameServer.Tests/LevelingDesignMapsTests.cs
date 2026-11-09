using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.World;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

/// <summary>
/// G2.2 (2026-11-08): the semantic progression-state model must project onto the wire
/// exactly as the genuine does - the state table (server-owned, names decoded from the
/// design-data cache) + <see cref="MapEntryWriter"/> reproduces the captured window-B
/// chain bit for bit (the conversion oracle, model direction).
/// </summary>
public class LevelingDesignMapsTests
{
    private const int ChainStartBit = 8751;
    // The host XPTracker/ULevelingComponent payload ends FLUSH at 11199 (G4 walk 2026-11-08);
    // the chain's last entry (Destiny_Novice) is key-only. Reading with the wrong end 11231
    // fabricates its value (41366136 = the next block header) - see MapEntryWriter.ReadChain.
    private const int ChainEndBit = 11199;

    private static byte[] LoadWindowB()
    {
        PlayerConfigWindowProbe.Fragment[] frags =
            [.. PlayerConfigWindowProbe.Fragments.Where(f => f.ChSeq is >= 993 and <= 996)];
        int total = frags.Sum(f => f.ContentBits);
        byte[] buf = new byte[(total + 7) / 8];
        int dst = 0;
        foreach (var f in frags)
        {
            for (int i = 0; i < f.ContentBits; i++)
            {
                if (((f.Content[i >> 3] >> (i & 7)) & 1) != 0)
                {
                    buf[dst >> 3] |= (byte)(1 << (dst & 7));
                }
                dst++;
            }
        }
        return buf;
    }

    [Fact]
    public void BardState_TableShapeIsSane()
    {
        IReadOnlyList<ProgressionRow> rows = LevelingDesignMaps.BardFixtureState;
        Assert.Equal(16, rows.Count);
        Assert.Equal(6, rows.Count(r => r.Group == DesignMapGroup.SkillRank16));
        Assert.Equal(10, rows.Count(r => r.Group == DesignMapGroup.SkillTreePurchase));
        Assert.All(rows, r => Assert.False(string.IsNullOrWhiteSpace(r.Name)));
        // Every A row carries its rank; the group-B key-only rows are the purchased flags.
        Assert.All(rows.Where(r => r.Group == DesignMapGroup.SkillRank16), r => Assert.NotNull(r.Value));
    }

    [Fact]
    public void BardState_ReadsBackIdenticalFromTheCapture()
    {
        byte[] win = LoadWindowB();
        List<DesignMapEntry> walked = MapEntryWriter.ReadChain(win, ChainStartBit, ChainEndBit);
        DesignMapEntry[] projected = LevelingDesignMaps.ToEntries(LevelingDesignMaps.BardFixtureState);
        Assert.Equal(projected.Length, walked.Count);
        for (int i = 0; i < projected.Length; i++)
        {
            Assert.Equal(projected[i], walked[i]);
        }
    }

    [Fact]
    public void BardState_ProjectsToTheCapturedChain_BitExactly()
    {
        byte[] win = LoadWindowB();
        DesignMapEntry[] entries = LevelingDesignMaps.ToEntries(LevelingDesignMaps.BardFixtureState);

        Ue5BitWriter w = new(512);
        MapEntryWriter.WriteChain(w, entries);
        Assert.Equal(ChainEndBit - ChainStartBit, w.BitPosition);
        byte[] ours = w.ToArray();

        for (int i = 0; i < ChainEndBit - ChainStartBit; i++)
        {
            int c = ChainStartBit + i;
            int e = (win[c >> 3] >> (c & 7)) & 1;
            int a = (ours[i >> 3] >> (i & 7)) & 1;
            if (e != a)
            {
                Assert.Fail($"bit mismatch at chain offset {i} (capture {e}, model {a})");
            }
        }
    }
}
