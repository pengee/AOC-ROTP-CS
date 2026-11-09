using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

/// <summary>
/// G2 step 1 (2026-11-08): the design-map entry grammar shared by the G2 ch77 generative
/// emitter and the G4 window-B rebuild. The oracle is the canonical conversion pattern in
/// READER direction — walk the CAPTURE (fixture = legal test oracle), re-emit the region
/// with OUR writer, assert bit-exactness over the whole 2,448-bit chain. The 73-bit group
/// prefixes are grammar constants (per-group constant, 16/16 fixture entries zero
/// variance); the 16 bard entries below are the decoded STATE table (G2 step 2 will
/// replace the literal list with the semantic per-archetype model + dbc skill ids).
/// The chain read MUST pass the region's true end (the host block's payload end = 11199,
/// G4 geometry) — see <see cref="TrailingKeyOnly_TheRegionEndLaw"/>.
/// </summary>
public class MapEntryWriterTests
{
    // The bard chain, decoded from the genuine ch3 window B (fragments 993-996 of the
    // PlayerConfigWindowProbe; Debugging/extract_map_prefixes_g2.py, re-deriving r53-C
    // exactly). Group A = 16-bit skill rank; group B = key-only (the purchased flag) or
    // a 32-bit value. Entry 0 = Quick Wit (r53).
    private static readonly DesignMapEntry[] BardChain =
    [
        new(0x5429E4BFDB512A84UL, DesignMapGroup.SkillRank16, 1),        // Quick Wit
        new(0x5429E58602DA0005UL, DesignMapGroup.SkillTreePurchase, 2),
        new(0x5429E481A3D50000UL, DesignMapGroup.SkillRank16, 1),
        new(0x5429E6E3FE3F0006UL, DesignMapGroup.SkillTreePurchase, 3),
        new(0x5429E52D45880000UL, DesignMapGroup.SkillRank16, 1),
        new(0x5429E6E40069000FUL, DesignMapGroup.SkillTreePurchase, 4),
        new(0x5429E52D459D0001UL, DesignMapGroup.SkillRank16, 1),
        new(0x5429E6E40020000CUL, DesignMapGroup.SkillTreePurchase, 5),
        new(0x5429E52D46070002UL, DesignMapGroup.SkillRank16, 3),
        new(0x5429E6E3FFD70009UL, DesignMapGroup.SkillTreePurchase, null),
        new(0x5429E7BD91E4000DUL, DesignMapGroup.SkillTreePurchase, null),
        new(0x5429E7EC03430007UL, DesignMapGroup.SkillTreePurchase, 6),
        new(0x5429E52D46130003UL, DesignMapGroup.SkillRank16, 3),
        new(0x5429E5F1B0810003UL, DesignMapGroup.SkillTreePurchase, null),
        new(0x5429E6E3FD6C0003UL, DesignMapGroup.SkillTreePurchase, null),
        // Destiny_Novice_Gathering_01 - KEY-ONLY (G4 boundary fix 2026-11-08: the old
        // "value" 41366136 = 10341534 << 2 = the QuestConsumer block's type bits + guid low30,
        // swallowed by the pre-region-law chain read; the host block's payload ends at 11199).
        new(0x5429E8E6ACE5091AUL, DesignMapGroup.SkillTreePurchase, null),
    ];

    // The chain geometry in the CANONICAL bit-contiguous window (the probe-extraction
    // byte-pad law; 993's 1,449-bit pInit pads 7 bits in a byte-boundary join, which is
    // why the G2.1 python tool - byte-joined - reports 8758/11238). The end 11199 = the
    // host XPTracker/ULevelingComponent block's payload end (G4 walk: block boundaries
    // 1449/3001/11199/23271; the chain terminates FLUSH with the payload = 2,448 bits).
    private const int ChainStartBit = 8751;
    private const int ChainEndBit = 11199;

    /// <summary>Window B = the four 993-996 probe fragments, bit-contiguous over each
    /// fragment's ContentBits (the probe-extraction byte-pad law).</summary>
    private static (byte[] Bits, int Count) LoadWindowB()
    {
        PlayerConfigWindowProbe.Fragment[] frags =
            [.. PlayerConfigWindowProbe.Fragments.Where(f => f.ChSeq is >= 993 and <= 996)];
        Assert.Equal(4, frags.Length);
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
        return (buf, total);
    }

    private static void AssertBitsEqual(byte[] expected, int expectedStart, byte[] actual, int actualStart, int count)
    {
        for (int i = 0; i < count; i++)
        {
            int e = (expected[(expectedStart + i) >> 3] >> ((expectedStart + i) & 7)) & 1;
            int a = (actual[(actualStart + i) >> 3] >> ((actualStart + i) & 7)) & 1;
            if (e != a)
            {
                Assert.Fail($"bit mismatch at offset {i} (expected {e}, got {a})");
            }
        }
    }

    [Fact]
    public void ChainWidths_MatchTheFixtureGeometry()
    {
        // A = 64+73+16, B0 = 64+73, B32 = 64+73+32; the bard total = 2,480 bits.
        Assert.Equal(153, BardChain[0].BitCount);
        Assert.Equal(169, BardChain[1].BitCount);
        Assert.Equal(137, BardChain[9].BitCount);
        Assert.Equal(ChainEndBit - ChainStartBit, MapEntryWriter.ChainBits(BardChain));
    }

    [Fact]
    public void CapturedBardChain_ReadsBackToThePinnedTable()
    {
        (byte[] win, int total) = LoadWindowB();

        // Locate the chain by the Quick Wit key + group-A prefix (robust; then pin the
        // absolute geometry so a probe re-extraction can't silently shift alignment).
        int start = -1;
        for (int p = 0; p + 137 <= total; p++)
        {
            var r = new Ue5BitReader(win) { Position = p };
            if (r.ReadUInt64() == BardChain[0].Guid &&
                MapEntryWriter.MatchGroup(win, p + 64) == DesignMapGroup.SkillRank16)
            {
                start = p;
                break;
            }
        }
        Assert.Equal(ChainStartBit, start);

        List<DesignMapEntry> walked = MapEntryWriter.ReadChain(win, start, ChainEndBit);
        Assert.Equal(BardChain.Length, walked.Count);
        Assert.Equal(ChainEndBit, start + MapEntryWriter.ChainBits(BardChain));
        for (int i = 0; i < BardChain.Length; i++)
        {
            Assert.Equal(BardChain[i], walked[i]);
        }
    }

    [Fact]
    public void TrailingKeyOnly_TheRegionEndLaw()
    {
        (byte[] win, int total) = LoadWindowB();

        // G4 boundary proof (2026-11-08): at the chain's end the host XPTracker payload
        // terminates FLUSH at 11199; the 32 bits there are the NEXT block's header - its
        // sub-guid low half: type(2 bits)=00 + QuestConsumer guid 10341534 = u32 value
        // 10341534 << 2 = 41366136 (the pre-law ReadChain fabricated this as entry 16's value).
        var at = new Ue5BitReader(win) { Position = ChainEndBit };
        Assert.Equal(10341534UL * 4, at.ReadUInt32());

        // With the correct region end the trailing entry is KEY-ONLY and the chain lands
        // flush; the walk also stops exactly there (no 17th entry - the next guid read is
        // the block header, outside the design-id family).
        List<DesignMapEntry> walked = MapEntryWriter.ReadChain(win, ChainStartBit, ChainEndBit);
        Assert.Equal(BardChain.Length, walked.Count);
        Assert.Null(walked[^1].Value);
        Assert.Equal(ChainEndBit, ChainStartBit + MapEntryWriter.ChainBits(walked));
    }

    [Fact]
    public void BardChain_RebuiltWithOurWriter_IsBitExactAgainstTheCapture()
    {
        (byte[] win, int total) = LoadWindowB();

        Ue5BitWriter w = new(512);
        MapEntryWriter.WriteChain(w, BardChain);
        Assert.Equal(ChainEndBit - ChainStartBit, w.BitPosition);
        byte[] ours = w.ToArray();

        // The canonical conversion oracle, reader direction: OUR emitted region == the
        // genuine bits over all 2,448 bits — the entry form + both prefix constants +
        // the table reproduce the fixture exactly (STATE here is test-only, never emitted).
        Assert.True(ChainEndBit <= total);
        AssertBitsEqual(win, ChainStartBit, ours, 0, ChainEndBit - ChainStartBit);
    }

    [Fact]
    public void GroupPrefixes_AreTheCapturedGrammarConstants()
    {
        (byte[] win, int total) = LoadWindowB();

        // Every one of the 16 captured entries must carry the SAME 73-bit constant for its
        // group (the zero-variance claim of the G2.1 extraction) - and the constants are
        // [TypeId low 64][1-bit flag = 1][8 zero bits].
        Assert.Equal(0x001u, MapEntryWriter.PrefixHigh9);
        int p = ChainStartBit;
        foreach (DesignMapEntry e in BardChain)
        {
            (ulong low, uint high) = MapEntryWriter.ReadPrefix(win, p + 64);
            Assert.Equal(MapEntryWriter.PrefixHigh9, high);
            Assert.Equal(MapEntryWriter.PrefixLow64(e.Group), low);
            p += e.BitCount;
        }
        Assert.Equal(ChainEndBit, p);

        // The two groups are distinct 73-bit constants.
        Assert.NotEqual(MapEntryWriter.PrefixLow64(DesignMapGroup.SkillRank16),
                        MapEntryWriter.PrefixLow64(DesignMapGroup.SkillTreePurchase));
    }

    [Fact]
    public void WriteReadRoundTrip_OnOurOwnBuffer()
    {
        Ue5BitWriter w = new(512);
        MapEntryWriter.WriteChain(w, BardChain);
        byte[] ours = w.ToArray();
        List<DesignMapEntry> back = MapEntryWriter.ReadChain(ours, 0, w.BitPosition);
        Assert.Equal(BardChain, back);
    }

    [Fact]
    public void EntryGuards_RejectInvalidShapes()
    {
        Ue5BitWriter w = new(64);

        // Group A carries the 16-bit rank: null and over-wide values are rejected.
        Assert.Throws<InvalidOperationException>(() =>
            MapEntryWriter.WriteEntry(w, new DesignMapEntry(0x5429E4BFDB512A84UL, DesignMapGroup.SkillRank16, null)));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MapEntryWriter.WriteEntry(w, new DesignMapEntry(0x5429E4BFDB512A84UL, DesignMapGroup.SkillRank16, 0x1_0000)));
    }
}
