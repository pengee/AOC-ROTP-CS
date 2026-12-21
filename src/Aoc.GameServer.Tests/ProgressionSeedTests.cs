// ROUND 145 (2026-12-20): the leveling-progression SEED round. Two jobs, zero wire change:
// (1) pin the captured window-B XPTracker FFMap delta HEADERS bit-exactly (the anatomy table
//     behind Debugging/progression_seed_r145.md - the 25/0/12/0/1 reading is extended to the
//     h2/h5 siblings, including the h2 zero-element shape), and
// (2) pin the generated World/LevelingCurves.cs extraction (CacheDB.dbc anchor[295] - the
//     authentic GLOBAL leveling curves) against the geometry + value anchors proven by the
//     r145_prog_* dig scripts. NOTHING here is emission input: the curve ids (typeHash
//     0x61A95485CA13E0CE) have never ridden the wire - window B carries only Skill/SkillRank
//     design-map entries - so the Bard byte-identity tests below are the arbiter that the
//     extraction stayed OFF the wire (assumption 4, PLAN - Archetype-Driven Emission.md).
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.World;
using Aoc.Protocol.Wire;
using Aoc.Store;
using Xunit;

namespace Aoc.GameServer.Tests;

public sealed class ProgressionSeedTests : IDisposable
{
    // ── (1) capture anatomy: the three XPTracker FFMap delta headers, bit-exact ──
    //
    // Window-B property stream (capture oracle PlayerConfigWindowProbe, ch3 seq 993..996):
    // the XPTracker payload starts at bit 3148 and carries THREE [SerializeInt header][16b SIP]
    // entries - ordinals 2 (Experience), 5 (SkillTreePurchasesFastMap... per v55: Certifications)
    // and 6 (SkillTreePurchasesFastMap). The DeltaHeader law (v55 + this round, byte-verified):
    //   [u32 alloc][u64 0][u32 changed][1b 0] = 129 bits; h2 ENDS THERE (P=129 exactly - a
    //   zero-element delta shape exists in the genuine capture); h5/h6 carry a further
    //   [u32 1] (161 bits) before any elements. The counts NEVER match the element count
    //   (16 elements under 25/12/1; 22 h5 records under 89/44), so the parse is BOUNDARY-
    //   driven (the SIP P, not the counts) - the counts' functional meaning is undeciphered
    //   from the single capture (progression_seed_r145.md, closed-by-analysis verdict).

    [Fact]
    public void CaptureWindowB_XpTrackerDeltaHeaders_Anatomy()
    {
        byte[] win = MergeWindowB(out int bits);

        var r = new Ue5BitReader(win, bits);
        r.SetBunchEnd(bits);
        r.Position = 3148;                                   // XPTracker payload start

        // h2 - Experience (ord 2, P=129): the zero-element delta shape.
        Assert.Equal(2u, r.ReadSerializeInt(13));
        Assert.Equal(129UL, r.ReadSip()!.Value);
        Assert.Equal(3168, r.Position);
        Assert.Equal(3UL, r.ReadUInt32());                   // alloc = 3
        Assert.Equal(0UL, r.ReadUInt64());
        Assert.Equal(0UL, r.ReadUInt32());                   // changed = 0
        Assert.Equal(0, r.ReadBit());                        // 1b
        Assert.Equal(3168 + 129, r.Position);                // P consumed - NO tail u32 follows

        // h5 - Certifications (ord 5, P=5255): 89/0/44/0 + tail 1, then the 22 record rows
        // (record internals owned by README-v55 - not re-pinned here).
        Assert.Equal(5u, r.ReadSerializeInt(13));
        Assert.Equal(5255UL, r.ReadSip()!.Value);
        Assert.Equal(3316, r.Position);
        Assert.Equal(89UL, r.ReadUInt32());                  // alloc = 89
        Assert.Equal(0UL, r.ReadUInt64());
        Assert.Equal(44UL, r.ReadUInt32());                  // changed = 44
        Assert.Equal(0, r.ReadBit());                        // 1b
        Assert.Equal(1UL, r.ReadUInt32());                   // tail = 1
        Assert.Equal(3316 + 161, r.Position);
        r.ReadBits(5255 - 161);

        // h6 - SkillTreePurchasesFastMap (ord 6, P=2609): the 25/0/12/0/1 header (v55) plus
        // the first chain key, then the 2,448-bit chain flushes the window payload.
        Assert.Equal(6u, r.ReadSerializeInt(13));
        Assert.Equal(2609UL, r.ReadSip()!.Value);
        Assert.Equal(8590, r.Position);
        Assert.Equal(25UL, r.ReadUInt32());                  // alloc = 25
        Assert.Equal(0UL, r.ReadUInt64());
        Assert.Equal(12UL, r.ReadUInt32());                  // changed = 12
        Assert.Equal(0, r.ReadBit());                        // 1b
        Assert.Equal(1UL, r.ReadUInt32());                   // tail = 1
        Assert.Equal(8590 + 161, r.Position);
        Assert.Equal(0x5429E4BFDB512A84UL, r.ReadUInt64());  // first chain key (SkillRank row 1)
        r.ReadBits(2609 - 161 - 64);
        Assert.Equal(11199, r.Position);                     // chain flush == payload end
    }

    // ── (2a) our emission vs the capture: geometry + bit-exactness through the CURRENT
    //     profile (the default = Bard pin), the explicit Bard kit, and the null paths ──

    [Fact]
    public void EmittedXpTrackerMap_DefaultProfile_MatchesCaptureHeaderAndBits()
    {
        byte[] ourMap = LevelingComponentEmitter.RenderSkillTreePurchasesMap(
            LevelingDesignMaps.ToEntries(ArchetypeProfile.Current.Progression), out int mapBits);
        Assert.Equal(2609, mapBits);                         // capture h6 P

        var h = new Ue5BitReader(ourMap, mapBits);
        Assert.Equal(25UL, h.ReadUInt32());
        Assert.Equal(0UL, h.ReadUInt64());
        Assert.Equal(12UL, h.ReadUInt32());
        Assert.Equal(0, h.ReadBit());
        Assert.Equal(1UL, h.ReadUInt32());
        Assert.Equal(0x5429E4BFDB512A84UL, h.ReadUInt64());
        Assert.Equal(161 + 64, h.Position);

        byte[] win = MergeWindowB(out int bits);             // bit-exact vs capture 8590..11199
        for (int i = 0; i < mapBits; i++)
        {
            Assert.Equal(new Ue5BitReader(win, bits) { Position = 8590 + i }.ReadBit(),
                         (ourMap[i >> 3] >> (i & 7)) & 1);
        }
    }

    [Fact]
    public void ProgressionKit_DefaultBard_ExplicitBard_AndMageProfile_EmitIdenticalBytes()
    {
        // Default state: nobody moved the pin (tests run in isolation; Current = Bard).
        Assert.Same(ArchetypeProfile.Bard, ArchetypeProfile.Current);
        Assert.Same(ArchetypeProfile.Bard.Progression, ArchetypeProfile.Current.Progression);

        byte[] defaultMap = LevelingComponentEmitter.RenderSkillTreePurchasesMap(
            LevelingDesignMaps.ToEntries(ArchetypeProfile.Current.Progression), out int dBits);
        byte[] bardMap = LevelingComponentEmitter.RenderSkillTreePurchasesMap(
            LevelingDesignMaps.ToEntries(ArchetypeProfile.Bard.Progression), out int bBits);
        Assert.Equal(bBits, dBits);
        Assert.Equal(bardMap, defaultMap);

        // r144 threading law (assumption 4): a NON-Bard profile is built with Bard.Progression
        // verbatim (no per-class XP curves exist - census-proved), so a driven Mage boots with
        // byte-identical progression bytes. Same for the unknown-key fallback kit path.
        AbilityCatalog catalog = MakeCatalog(
            Row("Bard_QuickWit", 0x5429E58601CD0000UL),
            Row("Mage_Frostbolt", 0x5429E58601FF0001UL));
        ArchetypeProfile? mage = ArchetypeProfile.FromCatalog(catalog, "Mage");
        Assert.NotNull(mage);
        Assert.Same(ArchetypeProfile.Bard.Progression, mage!.Progression);
        byte[] mageMap = LevelingComponentEmitter.RenderSkillTreePurchasesMap(
            LevelingDesignMaps.ToEntries(mage.Progression), out int mBits);
        Assert.Equal(bBits, mBits);
        Assert.Equal(bardMap, mageMap);

        // Null paths: empty class key / empty catalog return null (the host KEEPS Bard -
        // Current is untouched above), which is the null-kit byte-identity contract.
        Assert.Null(ArchetypeProfile.FromCatalog(catalog, null));
        Assert.Null(ArchetypeProfile.FromCatalog(null, "Mage"));
        Assert.Same(ArchetypeProfile.Bard, ArchetypeProfile.Current);
    }

    // ── (2b) extraction pins: World/LevelingCurves.cs (r145_prog_gen.py output) ──

    [Fact]
    public void Extraction_CensusGeometry_MatchesAnchor295()
    {
        Assert.Equal(0x61A95485CA13E0CEUL, LevelingCurves.CurveTableTypeHash);
        // The decimal form is what rides the EvalCurve $#...:obj$ references (r145_prog_join.py).
        Assert.Equal("7037248826340794574", LevelingCurves.CurveTableTypeHash.ToString());
        Assert.Equal(LevelingCurves.CurveTableRowCount,
                     LevelingCurves.CensusF + LevelingCurves.CensusG
                     + LevelingCurves.CensusB + LevelingCurves.CensusTruncatedTail);
        Assert.Equal(122, LevelingCurves.CurveTableRowCount);

        Assert.Equal(15, LevelingCurves.All.Count);
        Assert.Equal(15, LevelingCurves.All.Select(r => r.Id).Distinct().Count());
        foreach (CurveRow row in LevelingCurves.All)
        {
            Assert.Equal(row.KeyframeCount, row.Keyframes.Count);
            Assert.All(row.Keyframes, v => Assert.False(float.IsNaN(v) || float.IsInfinity(v)));
        }
        // The three stubs + the truncated tail row carry NO inline keyframes (externalized /
        // header-only - see the row-shape law in the generated header).
        Assert.Equal(0, LevelingCurves.XpCurveExternal132.KeyframeCount);
        Assert.Equal(0, LevelingCurves.XpCurveExternal10.KeyframeCount);
        Assert.Equal(0, LevelingCurves.CurveExternalStub3.KeyframeCount);
        Assert.Equal(0, LevelingCurves.XpPerQuest.KeyframeCount);
    }

    [Fact]
    public void Extraction_NamedRows_KeyframePins()
    {
        // Value anchors typed verbatim from the r145 dig output (off-by-one law: cross-checked
        // twice - the generator re-derives them from the dbc on every run).
        Assert.Equal(0x5429E56F4B0E001BUL, LevelingCurves.XpBaseByTargetLevel.Id);
        Assert.Equal(51, LevelingCurves.XpBaseByTargetLevel.KeyframeCount);
        Assert.Equal(0f, LevelingCurves.XpBaseByTargetLevel.Keyframes[0]);
        Assert.Equal(300f, LevelingCurves.XpBaseByTargetLevel.Keyframes[1]);
        Assert.Equal(4000f, LevelingCurves.XpBaseByTargetLevel.Keyframes[2]);
        Assert.Equal(11500f, LevelingCurves.XpBaseByTargetLevel.Keyframes[3]);
        Assert.Equal(207449904f, LevelingCurves.XpBaseByTargetLevel.Keyframes[^1]);

        Assert.Equal(0x5429E792514D000BUL, LevelingCurves.XpPerLevel.Id);
        Assert.Equal(50, LevelingCurves.XpPerLevel.KeyframeCount);
        Assert.Equal(139f, LevelingCurves.XpPerLevel.Keyframes[0]);
        Assert.Equal(5882f, LevelingCurves.XpPerLevel.Keyframes[^1]);

        Assert.Equal(0x5429E7F54E460B11UL, LevelingCurves.XpLevelDecay.Id);
        Assert.Equal(26, LevelingCurves.XpLevelDecay.KeyframeCount);
        Assert.Equal(1f, LevelingCurves.XpLevelDecay.Keyframes[0]);
        Assert.Equal(0.9f, LevelingCurves.XpLevelDecay.Keyframes[10]);
        Assert.Equal(0.5f, LevelingCurves.XpLevelDecay.Keyframes[^1]);

        Assert.Equal(0x5429E570535D020BUL, LevelingCurves.XpDebtFraction.Id);
        Assert.Equal(50, LevelingCurves.XpDebtFraction.KeyframeCount);
        Assert.Equal(0.331261605f, LevelingCurves.XpDebtFraction.Keyframes[0]);
        Assert.Equal(0.679789305f, LevelingCurves.XpDebtFraction.Keyframes[^1]);
        AssertMonotonic(LevelingCurves.XpDebtFraction.Keyframes, increasing: true);

        // LevelDecayByDiff: the user-facing "decay starts at 1.0" family (Experience_LevelDiff,
        // 'const levelDeltaMult' call sites) - 11 keys, flat-at-1 then linear to 0.
        Assert.Equal(0x5429E72ABD350034UL, LevelingCurves.LevelDecayByDiff.Id);
        Assert.Equal(11, LevelingCurves.LevelDecayByDiff.KeyframeCount);
        Assert.Equal(1f, LevelingCurves.LevelDecayByDiff.Keyframes[0]);
        Assert.Equal(0.9f, LevelingCurves.LevelDecayByDiff.Keyframes[1]);
        Assert.Equal(0.8f, LevelingCurves.LevelDecayByDiff.Keyframes[2]);
        Assert.Equal(0.7f, LevelingCurves.LevelDecayByDiff.Keyframes[3]);
        Assert.Equal(0f, LevelingCurves.LevelDecayByDiff.Keyframes[^1]);
        AssertMonotonic(LevelingCurves.LevelDecayByDiff.Keyframes, increasing: false);

        Assert.Equal(0x5429E72CC7B20000UL, LevelingCurves.XpPerLevelDiff.Id);
        Assert.Equal(11, LevelingCurves.XpPerLevelDiff.KeyframeCount);
        Assert.Equal(0f, LevelingCurves.XpPerLevelDiff.Keyframes[0]);
        Assert.Equal(25f, LevelingCurves.XpPerLevelDiff.Keyframes[^1]);

        // The three shape-G rows: IDENTICAL 12-key series (byte-verified in the dbc, probe
        // r145_prog_gcheck2.py) - the Adventuring/Crafting/Gathering LevelUpCurve TRIO
        // candidates (census naming, NOT proven - keep them labelled as candidates).
        float[] series = [0f, 10f, 316f, 700f, 1264f, 1984f, 2880f, 3712f, 4448f, 5840f, 7008f, 8409f];
        Assert.Equal(0x5429E5CA7F940002UL, LevelingCurves.LevelUpCurveSeriesA.Id);
        Assert.Equal(0x5429E65EFCA30005UL, LevelingCurves.LevelUpCurveSeriesB.Id);
        Assert.Equal(0x5429E66C36B40001UL, LevelingCurves.LevelUpCurveSeriesC.Id);
        Assert.Equal(series, LevelingCurves.LevelUpCurveSeriesA.Keyframes.ToArray());
        Assert.Equal(series, LevelingCurves.LevelUpCurveSeriesB.Keyframes.ToArray());
        Assert.Equal(series, LevelingCurves.LevelUpCurveSeriesC.Keyframes.ToArray());

        // Context rows (NOT seeds - the anchor[171] curve trap family, kept labelled).
        Assert.Equal(0x5429E679A4650000UL, LevelingCurves.TotalStatsByLevel.Id);
        Assert.Equal(51, LevelingCurves.TotalStatsByLevel.KeyframeCount);
        Assert.Equal(0f, LevelingCurves.TotalStatsByLevel.Keyframes[0]);
        Assert.Equal(0x5429E526CDC40000UL, LevelingCurves.StatScaleByLevelTrap.Id);
        Assert.Equal(50, LevelingCurves.StatScaleByLevelTrap.KeyframeCount);
        Assert.Equal(30f, LevelingCurves.StatScaleByLevelTrap.Keyframes[0]);
        Assert.Equal(516f, LevelingCurves.StatScaleByLevelTrap.Keyframes[^1]);
    }

    // ── helpers ──

    private static void AssertMonotonic(IReadOnlyList<float> vals, bool increasing)
    {
        for (int i = 1; i < vals.Count; i++)
        {
            if (increasing)
            {
                Assert.True(vals[i] >= vals[i - 1], $"index {i}: {vals[i]} < {vals[i - 1]}");
            }
            else
            {
                Assert.True(vals[i] <= vals[i - 1], $"index {i}: {vals[i]} > {vals[i - 1]}");
            }
        }
    }

    private static Ability Row(string recordName, ulong? guid) => new()
    {
        RecordName = recordName,
        ClassKey = recordName.Split('_')[0],
        Name = recordName.Contains('_') ? recordName.Split('_', 2)[1] : recordName,
        DesignGuid = guid,
        DetailJson = "{}",
    };

    // Throwaway stores per test (the ArchetypeProfileTests harness pattern - eager-snapshot
    // catalog, store deleted only in Dispose, never while the handle is open).
    private readonly List<(IEmulatorStore Store, string File)> _tempStores = new();

    private AbilityCatalog MakeCatalog(params Ability[] rows)
    {
        string dbFile = Path.GetTempFileName();
        IEmulatorStore store = new CharacterStore($"Data Source={dbFile}");
        store.Initialize();
        store.UpsertAbilities(rows);
        _tempStores.Add((store, dbFile));
        return AbilityCatalog.FromStore(store);
    }

    private static byte[] MergeWindowB(out int totalBits)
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

    public void Dispose()
    {
        foreach ((_, string file) in _tempStores)
        {
            if (File.Exists(file)) { File.Delete(file); }
        }
        _tempStores.Clear();
        GC.SuppressFinalize(this);
    }
}
