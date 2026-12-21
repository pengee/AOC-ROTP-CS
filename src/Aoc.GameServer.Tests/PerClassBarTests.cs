// ROUND 143 (2026-12-20): the CURATED per-class action bar (Debugging/bar_per_class_r143.md).
// The r122 non-Bard bar was assumption-3 GUESS ("first class ability + 4 quick-slots",
// ArchetypeProfile.FromCatalog). r143 replaces the guess with a bar composed ONLY from real
// granted rows: up to 9 DISTINCTIVE abilities on bank 0 - the SEC24 class-template sets in
// stored row order for Ranger/Mage (CacheDB.dbc anchor[24] th 0x7B15E94E64DC37E7, re-dumped by
// Debugging/r143_bar_sec24.py G1/G2: the other six class rows are byte-identical Mage copies,
// so those classes take their ascending keyed catalog grants instead), filled ascending to the
// cap - plus the four bank-4 quick-slot rows transcribed verbatim (class-independent display
// payloads, all three ids inside GenericActionCore). CONTENT is authentic (every AbilityId is a
// member of the profile's own KnownAbilitiesIds - the wire-proven resolvable set, r139/r142);
// slot ORDER is curated and no layout authenticity is claimed (r141 census: bars are
// user-dragged, no preset table exists). SEC43 trait refs are EXCLUDED BY TYPE: the r143 G3
// check found all nine in the Skill table (anchor[271] th 0x04224F3ACCDD26A6) and NEVER in the
// ABILITY design table (header 0, 2,130 rows) - a Skill id is not a bar AbilityId.
// BAR BYTE-IDENTITY: the captured Bard bar (5 rows, 2,493 value bits, the 2,537-bit block vs
// the PcPostInitWindowProbe.PlainContent oracle) is pinned UNTOUCHED by ActionbarLawFormTests;
// FromCatalog short-circuits Bard to the pinned profile, so ComposeClassBar never runs for it.
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.World;
using Aoc.Protocol.Wire;
using Aoc.Store;
using Xunit;

namespace Aoc.GameServer.Tests;

public sealed class PerClassBarTests : IDisposable
{
    private readonly string _dbFile = Path.GetTempFileName();
    private readonly IEmulatorStore _store;

    public PerClassBarTests()
    {
        _store = new CharacterStore($"Data Source={_dbFile}");
        _store.Initialize();
    }

    public void Dispose()
    {
        ArchetypeProfile.Current = ArchetypeProfile.Bard;   // never leak a swapped profile
        try { File.Delete(_dbFile); } catch (IOException) { /* temp file, best effort */ }
        foreach (string f in _extraFiles)
        {
            try { File.Delete(f); } catch (IOException) { /* temp file, best effort */ }
        }
        _extraFiles.Clear();
    }

    /// <summary>The shipped SeedData/abilities.json imported through the production seam (the
    /// MageComponentWindowRoleLawTests pattern) - the marquee pins carry the LIVE host's data.</summary>
    private AbilityCatalog RealCatalog()
    {
        string? dir = AppContext.BaseDirectory;
        string artifact = "";
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir, "AOC-ROTP-CS.sln")))
            {
                artifact = Path.Combine(dir, "src", "Aoc.Server", "SeedData", "abilities.json");
                break;
            }
            dir = Path.GetDirectoryName(dir);
        }
        Assert.True(File.Exists(artifact), "real artifact missing: " + artifact);
        Assert.True(AbilityCatalogImport.Run(_store, artifact).Found);
        return AbilityCatalog.FromStore(_store);
    }

    /// <summary>Independent re-derivation of the FromCatalog grant list (ascending, deduped).</summary>
    private static List<ulong> GrantsOf(AbilityCatalog catalog, string classKey)
    {
        var ids = new HashSet<ulong>();
        foreach (Ability row in catalog.GetByClassKey(classKey))
        {
            if (row.DesignGuid is ulong g) { ids.Add(g); }
        }
        var list = ids.ToList();
        list.Sort();
        return list;
    }

    // ── the SEC24 signature sets (Debugging/r143_bar_sec24.py G1, stored ROW order) ──
    private static readonly ulong[] Sec24Mage =
    [
        0x5429E3D8FABC0004UL, 0x5429E3FCDFF70000UL, 0x0000608AC39A5678UL, 0x5429E3D8F8DA0003UL,
        0x5429E3D7E44E0000UL, 0x5429E40078EB0000UL, 0x5429E400BFD10000UL, 0x5429E3D8EC3E0001UL,
    ];
    private static readonly ulong[] Sec24Ranger =
    [
        0x00006308DFAC567AUL, 0x5429E4BFC8C40000UL, 0x5429E48C65600516UL, 0x5429E4CAA9810030UL,
        0x5429E49DC1F3136BUL, 0x5429E532674E0000UL, 0x5429E4D3C4260F8FUL, 0x5429E4A8441887CFUL,
        0x5429E4DB7A9A0195UL,
    ];
    /// <summary>The unnamed Mage-template ninth (SEC24 stores it, ABILITY table + catalog do not
    /// resolve it - census r141 open item #4). Must NEVER reach a bar.</summary>
    private const ulong UnnamedMageNinth = 0x5429E3D9148E0000UL;

    /// <summary>The SEC43 per-class trait refs (census §4 corrected table) - Skill-TYPED ids,
    /// type-verified by Debugging/r143_bar_sec24.py G3 (in-Skill-obj=True, in-ABILITY-obj=False
    /// for all nine). They must never be emitted as bar AbilityIds.</summary>
    private static readonly ulong[] Sec43TraitSkillIds =
    [
        0x5429E4BFDB512A84UL, 0x0000619281D956ADUL, 0x5429E53CDF930126UL, 0x5429E526AF120B24UL,
        0x00006192820256AEUL, 0x00006192747B5679UL, 0x0000620E5A965678UL, 0x5429E45B7A3008DBUL,
        0x5429E45B794608D8UL,
    ];

    private static void AssertDistinctiveRow(ActionbarSlotRuntimeData row, int slot, ulong abilityId)
    {
        Assert.Equal(0, row.BankIndex);
        Assert.Equal(slot, row.SlotIndex);
        Assert.Equal(1, row.UseType);          // r144 FIX-A: EActionbarUseType::Ability (SDK enum; the r122/r143 use=2 was the misread)
        Assert.Equal(0, row.Instigator);
        Assert.Equal(abilityId, row.AbilityId);
        Assert.Equal(0UL, row.SkillRankId);    // no rank grant for design-form pushes (r122 law)
        Assert.Equal(0UL, row.PetCommandId | row.ItemRecordId);
        Assert.Equal(0u, row.GuidA | row.GuidB | row.GuidC | row.GuidD);
    }

    // ── THE MARQUEE: the real catalog, the live host's own profiles ──

    [Fact]
    public void RealCatalog_Mage_bar_leads_with_the_SEC24_Mage_set()
    {
        ArchetypeProfile mage = ArchetypeProfile.FromCatalog(RealCatalog(), "Mage")!;
        IReadOnlyList<ActionbarSlotRuntimeData> bar = mage.BarSlots;
        Assert.Equal(13, bar.Count);                                    // 9 distinctive + 4 quick-slots
        for (int i = 0; i < Sec24Mage.Length; i++)
        {
            AssertDistinctiveRow(bar[i], i, Sec24Mage[i]);              // SEC24 stored row order
        }
        // The ninth distinctive fills ASCENDING from the remaining keyed grants: the smallest
        // unbarred Mage grant (sec161 label "Thundershock" - UNVERIFIED, ids authoritative).
        AssertDistinctiveRow(bar[8], 8, 0x000060894A3D5678UL);
        Assert.Equal(ArchetypeProfile.Bard.BarSlots.Skip(1), bar.Skip(9));   // quick-slots verbatim
    }

    [Fact]
    public void RealCatalog_Ranger_bar_is_the_SEC24_Ranger_nine_in_row_order()
    {
        ArchetypeProfile ranger = ArchetypeProfile.FromCatalog(RealCatalog(), "Ranger")!;
        IReadOnlyList<ActionbarSlotRuntimeData> bar = ranger.BarSlots;
        Assert.Equal(13, bar.Count);
        for (int i = 0; i < Sec24Ranger.Length; i++)
        {
            AssertDistinctiveRow(bar[i], i, Sec24Ranger[i]);
        }
        Assert.Equal(ArchetypeProfile.Bard.BarSlots.Skip(1), bar.Skip(9));
    }

    [Theory]
    [InlineData("Cleric")]
    [InlineData("Fighter")]
    [InlineData("Rogue")]
    [InlineData("Summoner")]
    [InlineData("Tank")]
    public void RealCatalog_placeholder_classes_take_ascending_catalog_grants_not_the_Mage_copy(string classKey)
    {
        AbilityCatalog catalog = RealCatalog();
        ArchetypeProfile p = ArchetypeProfile.FromCatalog(catalog, classKey)!;
        List<ulong> grants = GrantsOf(catalog, classKey);
        IReadOnlyList<ActionbarSlotRuntimeData> bar = p.BarSlots;
        Assert.Equal(13, bar.Count);
        for (int i = 0; i < ActionbarSlotTable.DistinctiveSlotCap; i++)
        {
            AssertDistinctiveRow(bar[i], i, grants[i]);                 // ascending - no SEC24 sourcing
        }
        // The Mage-template ids must NOT ride these bars (their SEC24 rows are Mage copies):
        // class-keyed grants are disjoint from the Mage keyed rows (unique DesignGuid index).
        Assert.Empty(bar.Select(r => r.AbilityId).Intersect(Sec24Mage));
        Assert.Equal(ArchetypeProfile.Bard.BarSlots.Skip(1), bar.Skip(9));
    }

    [Theory]
    [InlineData("Mage")]
    [InlineData("Ranger")]
    [InlineData("Cleric")]
    [InlineData("Fighter")]
    [InlineData("Rogue")]
    [InlineData("Summoner")]
    [InlineData("Tank")]
    public void Every_curated_bar_row_is_a_granted_id_on_the_profiles_own_known_list(string classKey)
    {
        ArchetypeProfile p = ArchetypeProfile.FromCatalog(RealCatalog(), classKey)!;
        foreach (ActionbarSlotRuntimeData row in p.BarSlots)
        {
            Assert.True(p.KnownAbilitiesIds.Contains(row.AbilityId),
                $"{classKey} bar row {row.AbilityId:X16} is NOT in KnownAbilitiesIds - a fabricated grant");
        }
        Assert.DoesNotContain(UnnamedMageNinth, p.BarSlots.Select(r => r.AbilityId));
    }

    [Theory]
    [InlineData("Mage")]
    [InlineData("Ranger")]
    [InlineData("Cleric")]
    [InlineData("Fighter")]
    [InlineData("Rogue")]
    [InlineData("Summoner")]
    [InlineData("Tank")]
    public void No_SEC43_trait_SKILL_id_reaches_any_bar(string classKey)
    {
        ArchetypeProfile p = ArchetypeProfile.FromCatalog(RealCatalog(), classKey)!;
        Assert.Empty(p.BarSlots.Select(r => r.AbilityId).Intersect(Sec43TraitSkillIds));
    }

    [Fact]
    public void Curated_bar_fits_the_single_bunch_budget()
    {
        // The trailer rides ONE plain reliable bunch; the genuine capture's fragment ceiling is
        // 7,616 BDB (the SE_EMSGSIZE lesson, SpawnEmitters). Max shape = 9 + 4 rows.
        int valueBits = ActionbarSlotTable.ValueBitsFor(
            ActionbarSlotTable.DistinctiveSlotCap + ArchetypeProfile.Bard.BarSlots.Count - 1);   // 13 rows
        Assert.Equal(6453, valueBits);
        int blockBits = ActionbarRpcEmitter.BlockBitsFor(valueBits);
        Assert.Equal(6497, blockBits);
        Assert.True(blockBits <= 7616, $"curated bar block {blockBits}b exceeds the single-bunch cap");
    }

    // ── the law itself (synthetic catalogs - no SeedData dependency) ──

    private static Ability Row(string recordName, ulong? guid) => new()
    {
        RecordName = recordName,
        ClassKey = recordName.Split('_')[0],
        Name = recordName.Contains('_') ? recordName.Split('_', 2)[1] : recordName,
        DesignGuid = guid,
        DetailJson = "{}",
    };

    private readonly List<string> _extraFiles = new();

    private AbilityCatalog MakeSyntheticCatalog(params Ability[] rows)
    {
        string dbFile = Path.GetTempFileName();
        _extraFiles.Add(dbFile);
        IEmulatorStore store = new CharacterStore($"Data Source={dbFile}");
        store.Initialize();
        store.UpsertAbilities(rows);
        return AbilityCatalog.FromStore(store);
    }

    [Fact]
    public void Bard_never_passes_through_the_curation()
    {
        AbilityCatalog catalog = MakeSyntheticCatalog(
            Row("Bard_QuickWit", 0x5429E58601CD0000UL),
            Row("Mage_Fireball", 0x0000608AC39A5678UL));
        ArchetypeProfile bard = ArchetypeProfile.FromCatalog(catalog, "Bard")!;
        Assert.Same(ArchetypeProfile.Bard, bard);                       // the pinned fixture profile
        Assert.Equal(5, bard.BarSlots.Count);                           // the captured 5-row bar
        Assert.Equal(2493, ActionbarSlotTable.ValueBitsFor(bard.BarSlots.Count));
        Assert.DoesNotContain(0x0000608AC39A5678UL, bard.BarSlots.Select(r => r.AbilityId));
    }

    [Fact]
    public void Ungranted_signature_ids_are_skipped_never_fabricated()
    {
        // Ranger catalog row WITHOUT the SEC24 head (AirStrike absent): the SEC24 id may not be
        // emitted (not granted); the bar leads with the granted ids ascending.
        AbilityCatalog catalog = MakeSyntheticCatalog(Row("Ranger_Headshot", 0x5429E4BFC8C40000UL));
        ArchetypeProfile ranger = ArchetypeProfile.FromCatalog(catalog, "Ranger")!;
        Assert.Equal(5, ranger.BarSlots.Count);                         // 1 distinctive + 4 quick-slots
        AssertDistinctiveRow(ranger.BarSlots[0], 0, 0x5429E4BFC8C40000UL);
        Assert.DoesNotContain(0x00006308DFAC567AUL, ranger.BarSlots.Select(r => r.AbilityId));
    }

    [Fact]
    public void Composition_is_deterministic_and_capped()
    {
        var grants = Enumerable.Range(0, 40).Select(i => 0x5429_0000_0000_0000UL + (ulong)i * 0x10007UL).ToList();
        grants.Sort();
        IReadOnlyList<ActionbarSlotRuntimeData> a = ActionbarSlotTable.ComposeClassBar("Tank", grants);
        IReadOnlyList<ActionbarSlotRuntimeData> b = ActionbarSlotTable.ComposeClassBar("Tank", grants);
        Assert.Equal(a, b);
        Assert.Equal(ActionbarSlotTable.DistinctiveSlotCap + 4, a.Count);
        Assert.Equal(grants.Take(ActionbarSlotTable.DistinctiveSlotCap), a.Take(9).Select(r => r.AbilityId));
    }

    [Fact]
    public void Value_region_round_trips_the_curated_rows()
    {
        // Self-consistency of the law-form for a NON-5-row bar (the r102 geometry is count-
        // derived): [has=1][u16 Num][N x 495][ReturnValue=0] reads back field-by-field.
        var grants = new List<ulong> { 0x0000608AC39A5678UL, 0x5429E3D7E44E0000UL, 0x5429E3D8F8DA0003UL };
        IReadOnlyList<ActionbarSlotRuntimeData> bar = ActionbarSlotTable.ComposeClassBar("Mage", grants);
        Assert.Equal(7, bar.Count);                                     // 3 distinctive + 4 quick-slots
        Ue5BitWriter w = new(1024);
        ActionbarSlotTable.WriteValue(w, bar);
        Assert.Equal(ActionbarSlotTable.ValueBitsFor(bar.Count), w.BitPosition);

        Ue5BitReader r = new(w.ToArray(), w.BitPosition);
        Assert.Equal(1, r.ReadBit());
        Assert.Equal((ulong)bar.Count, r.ReadBits(16));
        foreach (ActionbarSlotRuntimeData row in bar)
        {
            Assert.Equal((uint)row.BankIndex, (uint)r.ReadBits(32));
            Assert.Equal((uint)row.SlotIndex, (uint)r.ReadBits(32));
            Assert.Equal((ulong)row.UseType, r.ReadBits(4));
            Assert.Equal((ulong)row.Instigator, r.ReadBits(3));
            Assert.Equal(row.AbilityId, r.ReadUInt64());
            Assert.Equal(row.SkillRankId, r.ReadUInt64());
            Assert.Equal(row.PetCommandId, r.ReadUInt64());
            Assert.Equal(row.ItemRecordId, r.ReadUInt64());
            r.ReadUInt32(); r.ReadUInt32(); r.ReadUInt32(); r.ReadUInt32();
            r.ReadBits(4);                                              // Rarity
            r.ReadBits(32);                                             // Quality
            r.ReadBits(4);                                              // ComboButton
        }
        Assert.Equal(0, r.ReadBit());                                   // ReturnValue
        Assert.Equal(w.BitPosition, r.Position);                        // EXACT consumption
        Assert.False(r.Overflowed);
    }
}
