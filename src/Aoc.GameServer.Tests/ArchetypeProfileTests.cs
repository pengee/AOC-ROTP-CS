// ROUND 122 (2026-12-08): the ArchetypeProfile extraction arbiter (PLAN - Archetype-Driven
// Emission.md, step B). The profile MOVED the Bard constants out of ActionbarSlotTable /
// LevelingDesignMaps / ComponentChainEmitter WITHOUT rewriting them - these tests pin the
// moved values against the original literals (every id typed here comes from the pre-r122
// source), so a silent "tidy" during the move fails loudly. The 752-test bit-exact suite
// (unmodified) is the wire-level arbiter; this is the data-level one.
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.World;
using Aoc.Protocol.Wire;
using Aoc.Store;
using Xunit;

namespace Aoc.GameServer.Tests;

public sealed class ArchetypeProfileTests : IDisposable
{
    public void Dispose()
    {
        foreach ((_, string file) in _tempStores)
        {
            // SQLite opens with FILE_SHARE_DELETE (the AbilityCatalogTests harness pattern)
            if (File.Exists(file)) { File.Delete(file); }
        }
        _tempStores.Clear();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void Bard_is_the_current_profile_by_default()
    {
        Assert.Same(ArchetypeProfile.Bard, ArchetypeProfile.Current);
        Assert.Equal("Bard", ArchetypeProfile.Current.ClassKey);
    }

    [Fact]
    public void Bard_bar_rows_are_the_five_transcribed_r102_rows()
    {
        IReadOnlyList<ActionbarSlotRuntimeData> bar = ArchetypeProfile.Bard.BarSlots;
        Assert.Same(bar, ActionbarSlotTable.DefaultBardBar);           // the compat view IS the profile data
        Assert.Equal(5, bar.Count);
        Assert.Equal(2493, ActionbarSlotTable.DefaultValueBits);
        Assert.Equal((0, 0, 2, 0x5429E58601CD0000UL, 0x5429E58602DA0005UL),
            (bar[0].BankIndex, bar[0].SlotIndex, bar[0].UseType, bar[0].AbilityId, bar[0].SkillRankId));
        Assert.Equal((4, 1, 1, 0x0000621F69885678UL), (bar[1].BankIndex, bar[1].SlotIndex, bar[1].UseType, bar[1].AbilityId));
        Assert.Equal((4, 2, 1, 0x5429E658A60B0054UL), (bar[2].BankIndex, bar[2].SlotIndex, bar[2].UseType, bar[2].AbilityId));
        Assert.Equal((4, 4, 1, 0x0000618D1B8C5678UL), (bar[3].BankIndex, bar[3].SlotIndex, bar[3].UseType, bar[3].AbilityId));
        Assert.Equal((4, 3, 7, 0x0000618D1B8C5678UL), (bar[4].BankIndex, bar[4].SlotIndex, bar[4].UseType, bar[4].AbilityId));
    }

    [Fact]
    public void Bard_progression_rows_are_the_sixteen_G22_decoded_rows()
    {
        IReadOnlyList<ProgressionRow> prog = ArchetypeProfile.Bard.Progression;
        Assert.Same(prog, LevelingDesignMaps.BardFixtureState);        // the compat view IS the profile data
        Assert.Equal(16, prog.Count);
        // spot anchors incl. the G4 KEY-ONLY correction (row 16) and the first two rows
        Assert.Equal((0x5429E4BFDB512A84UL, "Quick Wit", (uint?)1), (prog[0].DesignId, prog[0].Name, prog[0].Value));
        Assert.Equal((0x5429E58602DA0005UL, 2u), (prog[1].DesignId, prog[1].Value));
        Assert.Equal((0x5429E8E6ACE5091AUL, "Destiny_Novice_Gathering_01", (uint?)null),
            (prog[15].DesignId, prog[15].Name, prog[15].Value));
        Assert.Equal(6, prog.Count(r => r.Group == DesignMapGroup.SkillRank16));
        Assert.Equal(10, prog.Count(r => r.Group == DesignMapGroup.SkillTreePurchase));
    }

    [Fact]
    public void Bard_known_and_group_walk_lists_reproduce_the_v81b_tables()
    {
        ArchetypeProfile bard = ArchetypeProfile.Bard;
        Assert.Same(bard.KnownAbilitiesIds, ComponentChainEmitter.AbilityKnownDesignIds);
        Assert.Same(bard.GroupAbilityIds, ComponentChainEmitter.AbilityGroupDesignIds);
        Assert.Equal(57, bard.KnownAbilitiesIds.Count);
        Assert.Equal(57, bard.GroupAbilityIds.Count);
        Assert.Equal(0x5429E733B9B90000UL, bard.KnownAbilitiesIds[0]);     // Unstuck = keyed-walk root (v81b node 38)
        Assert.Equal(0x5429E733B9B90000UL, bard.GroupRootDesignId);
        Assert.Equal(0x5429E8494C3B0154UL, bard.KnownAbilitiesIds[^1]);
        Assert.Equal(0x5429E8494C3B0154UL, bard.GroupAbilityIds[^1]);
        // Phase 2 = Phase 1 [1..] plus the inserted 0x5429E5C62C110001 after 0x5429E688310D01C5
        Assert.Equal(0x5429E688310D01C5UL, bard.GroupAbilityIds[10]);
        Assert.Equal(0x5429E5C62C110001UL, bard.GroupAbilityIds[11]);
        Assert.True(bard.KnownAbilitiesIds.Skip(1).SequenceEqual(
            bard.GroupAbilityIds.Where(id => id != 0x5429E5C62C110001UL)));
        // the four foreign-domain 52-bit entries of the capture list
        foreach (ulong foreign in new ulong[] { 0x0000637E37615678UL, 0x000061718D465678UL, 0x0000618D1B8C5678UL, 0x0000621F69885678UL })
        {
            Assert.Contains(foreign, bard.KnownAbilitiesIds);
        }
        // (r122b: the DeltaScalarGroupA/B "NON-MINIMAL SIP(28)" pins are GONE - those bytes are
        // the RAW u16 known count (0x0039 = 57), derived from KnownAbilitiesIds.Count; the walk
        // test below asserts the field for every shape.)
        Assert.Equal(14_038, bard.AbilityBlockBits);                      // v81b-anchored literal (C2 formula round)
    }

    [Fact]
    public void Geometry_law_reproduces_the_v81b_literals_exactly()
    {
        // r122 C2: the formula must BE the capture anchor for the Bard shape.
        Assert.Equal(8, ComponentChainEmitter.SipBitWidth(0));
        Assert.Equal(8, ComponentChainEmitter.SipBitWidth(127));
        Assert.Equal(16, ComponentChainEmitter.SipBitWidth(128));
        Assert.Equal(16, ComponentChainEmitter.SipBitWidth(13_891));
        Assert.Equal(13_891, ComponentChainEmitter.KnownAbilitiesPayloadBits(57, 57));
        Assert.Equal(ComponentChainEmitter.AbilityBlockBits, ArchetypeProfile.Bard.AbilityBlockBits);
        Assert.Equal(14_038, ArchetypeProfile.Bard.AbilityBlockBits);
    }

    private static ulong ReadChainSip(ref Ue5BitReader r)
    {
        ulong v = 0;
        int sh = 0;
        while (true)
        {
            ulong grp = r.ReadBits(8);
            v |= ((grp >> 1) & 0x7F) << sh;
            sh += 7;
            if ((grp & 1) == 0) { return v; }
        }
    }

    /// <summary>Write the ability block for the CURRENT profile and walk it field-by-field
    /// to the exact end (the r122 C2 offline arbiter; counts crossing 128 included).</summary>
    private static void WriteAndWalkAbilityBlockExact(ArchetypeProfile p)
    {
        int n = p.KnownAbilitiesIds.Count, m = p.GroupAbilityIds.Count;
        try
        {
            ArchetypeProfile.Current = p;
            Ue5BitWriter w = new(8192);
            ComponentChainEmitter.WriteAbilityBlock(w, 10341564, 60, 0x99_ED_1F_2E);
            Assert.Equal(p.AbilityBlockBits, w.BitPosition);
            Assert.Equal(ComponentChainEmitter.KnownAbilityBlockBits(n, m), w.BitPosition);

            Ue5BitReader r = new(w.ToArray(), w.BitPosition);
            Assert.Equal(1, r.ReadBit());                                   // bHasRepLayout
            Assert.Equal(0, r.ReadBit());                                   // bIsActor
            r.ReadUInt32(); r.ReadUInt32(); r.ReadUInt32(); r.ReadUInt32();  // triple
            Assert.Equal(1, r.ReadBit());                                   // bStablyNamed
            Assert.Equal((ulong)ComponentChainEmitter.KnownAbilitiesPayloadBits(n, m), ReadChainSip(ref r));
            Assert.Equal(0, r.ReadBit());                                   // chain flag
            Assert.Equal(ComponentChainEmitter.AbilityVisitKnownAbilities, (uint)ReadChainSip(ref r));
            // r122b THE KNOWN-COUNT FIELD: raw u16 little-endian N at payload bits 9..24
            // (v81b trace: walk enters at bit 9, first ordinal SIP ends at 33 -> a 16-bit
            // NON-SIP read between; the client read exactly 57 pairs -> 0x0039 = 57 = n.
            // Bard-identical: 0x39 0x00. A CONSTANT here is the r122 Mage-run fatal desync.)
            Assert.Equal((ulong)n, r.ReadBits(16));
            for (int k = 0; k < n; k++)
            {
                Assert.Equal((ulong)k + 1, ReadChainSip(ref r));
                Assert.Equal(p.KnownAbilitiesIds[k], r.ReadUInt64());
            }
            Assert.Equal(0UL, ReadChainSip(ref r));                         // KnownAbilities terminator
            Assert.Equal(6UL, ReadChainSip(ref r));                         // node-4 outer count
            Assert.Equal((ulong)m + 1, r.ReadBits(16));                     // group count
            Assert.Equal(1UL, ReadChainSip(ref r));                         // node-38 anchor
            Assert.Equal(p.GroupRootDesignId, r.ReadUInt64());
            ulong c = 2;
            for (int k = 0; k < m; k++)
            {
                Assert.Equal(c++, ReadChainSip(ref r));
                Assert.Equal(ComponentChainEmitter.AbilityGroupTag, r.ReadUInt64());
                Assert.Equal(c++, ReadChainSip(ref r));
                Assert.Equal(1UL, r.ReadBits(9));
                Assert.Equal(c++, ReadChainSip(ref r));
                Assert.Equal(p.GroupAbilityIds[k], r.ReadUInt64());
            }
            Assert.Equal(c++, ReadChainSip(ref r));                         // tail group: no id
            Assert.Equal(ComponentChainEmitter.AbilityGroupTag, r.ReadUInt64());
            Assert.Equal(c++, ReadChainSip(ref r));
            Assert.Equal(1UL, r.ReadBits(9));
            Assert.Equal(0UL, ReadChainSip(ref r));                         // node-41 terminator
            Assert.Equal(0UL, ReadChainSip(ref r));                         // node-42 terminator
            Assert.Equal(w.BitPosition, r.Position);                        // EXACT consumption
            Assert.False(r.Overflowed);
        }
        finally
        {
            ArchetypeProfile.Current = ArchetypeProfile.Bard;
        }
    }

    [Fact]
    public void Mage_sized_ability_block_is_consumed_exactly_by_the_law()
    {
        // r122 C2 offline arbiter (no live dependency): a synthetic Mage-shape profile (42
        // keyed-resolved Mage wire ids is the measured catalog coverage) writes a block the
        // law-form walker consumes BIT-EXACT - counts crossing 128 at group 42 included.
        const int n = 42, m = 42;
        ArchetypeProfile mage = ArchetypeProfile.Bard with
        {
            ClassKey = "Mage",
            KnownAbilitiesIds = Enumerable.Range(0, n).Select(i => 0x5429E58600000000UL + (uint)i).ToList(),
            GroupAbilityIds = Enumerable.Range(0, m).Select(i => 0x5429E58601000000UL + (uint)i).ToList(),
            GroupRootDesignId = 0x5429E58600000000UL,
        };
        WriteAndWalkAbilityBlockExact(mage);
    }

    [Fact]
    public void Abilityblock_emits_identical_bits_under_a_Bard_identical_current()
    {
        // The B law: emitters read Current, and Current is Bard -> the block equals the one
        // built while Current was swapped to a Bard-EQUAL clone (profile indirection cannot
        // shift a bit when the data is identical).
        Ue5BitWriter baseline = new(4096);
        ComponentChainEmitter.WriteAbilityBlock(baseline, 10341564, 60, 0x1234_5678);
        byte[] baselineBytes = baseline.ToArray();
        int baselineBits = baseline.BitPosition;
        try
        {
            ArchetypeProfile.Current = ArchetypeProfile.Bard with { ClassKey = "Bard2" };   // data-identical, label differs
            Ue5BitWriter swapped = new(4096);
            ComponentChainEmitter.WriteAbilityBlock(swapped, 10341564, 60, 0x1234_5678);
            Assert.Equal(baselineBits, swapped.BitPosition);
            Assert.Equal(baselineBytes, swapped.ToArray());
            Assert.Equal(14_038, swapped.BitPosition);
        }
        finally
        {
            ArchetypeProfile.Current = ArchetypeProfile.Bard;
        }
    }

    // ── r122 C3-C5: catalog-derived profiles ──

    private static Ability Row(string recordName, ulong? guid) => new()
    {
        RecordName = recordName,
        ClassKey = recordName.Split('_')[0],
        Name = recordName.Contains('_') ? recordName.Split('_', 2)[1] : recordName,
        DesignGuid = guid,
        DetailJson = "{}",
    };

    [Fact]
    public void ClassKeyForArchetype_maps_the_17747_wire_domain()
    {
        // r42 id-domain law: wire archetype id = 17747 + the XClient enum.
        Assert.Equal("Bard", ArchetypeProfile.ClassKeyForArchetype(17747));
        Assert.Equal("Cleric", ArchetypeProfile.ClassKeyForArchetype(17748));
        Assert.Equal("Fighter", ArchetypeProfile.ClassKeyForArchetype(17749));
        Assert.Equal("Mage", ArchetypeProfile.ClassKeyForArchetype(17750));
        Assert.Equal("Ranger", ArchetypeProfile.ClassKeyForArchetype(17751));
        Assert.Equal("Rogue", ArchetypeProfile.ClassKeyForArchetype(17752));
        Assert.Equal("Summoner", ArchetypeProfile.ClassKeyForArchetype(17753));
        Assert.Equal("Tank", ArchetypeProfile.ClassKeyForArchetype(17754));
        Assert.Null(ArchetypeProfile.ClassKeyForArchetype(999));
    }

    // Throwaway stores per test (the AbilityCatalogTests harness pattern; the catalog is an
    // EAGER snapshot so the store only needs to outlive MakeCatalog - deleted in Dispose,
    // never while the handle is open).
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

    [Fact]
    public void FromCatalog_bard_is_pinned_unknown_and_empty_are_null()
    {
        AbilityCatalog catalog = MakeCatalog(
            Row("Bard_QuickWit", 0x5429E58601CD0000UL),
            Row("Mage_Frostbolt", 0x5429E58601FF0001UL));
        Assert.Same(ArchetypeProfile.Bard, ArchetypeProfile.FromCatalog(catalog, "Bard"));
        Assert.Same(ArchetypeProfile.Bard, ArchetypeProfile.FromCatalog(catalog, "bard"));
        Assert.Null(ArchetypeProfile.FromCatalog(catalog, null));
        Assert.Null(ArchetypeProfile.FromCatalog(catalog, "  "));
        Assert.Null(ArchetypeProfile.FromCatalog(null, "Mage"));
        Assert.Null(ArchetypeProfile.FromCatalog(catalog, "Guardian"));    // no rows of this class
        Assert.Null(ArchetypeProfile.FromCatalog(catalog, "Ranger"));      // no rows of this class
    }

    [Fact]
    public void FromCatalog_mage_is_generic_core_plus_keyed_class_rows()
    {
        AbilityCatalog catalog = MakeCatalog(
            Row("Bard_QuickWit", 0x5429E58601CD0000UL),
            Row("Mage_Frostbolt", 0x5429E58601FF0001UL),
            Row("Mage_ArcaneBolt", 0x5429E58601FF0002UL),
            Row("Mage_Unkeyed", null));                    // unresolved row must NOT enter the
                                                           // list (a duplicate guid CANNOT be
                                                           // injected: the store's unique index
                                                           // is the last-resort guard, and the
                                                           // FromCatalog dedup is defense-in-depth)
        ArchetypeProfile? mage = ArchetypeProfile.FromCatalog(catalog, "Mage");
        Assert.NotNull(mage);
        Assert.Equal("Mage", mage!.ClassKey);
        // generic core (56, Unstuck first, no Quick Wit) + the 2 keyed class ids, appended
        Assert.Equal(56, ArchetypeProfile.GenericActionCore.Count);
        Assert.Equal(58, mage.KnownAbilitiesIds.Count);
        Assert.False(mage.KnownAbilitiesIds.Contains(ArchetypeProfile.BardQuickWitId));
        Assert.Equal(ArchetypeProfile.GenericRootId, mage.KnownAbilitiesIds[0]);
        Assert.Equal(0x5429E58601FF0001UL, mage.KnownAbilitiesIds[56]);   // sorted append
        Assert.Equal(0x5429E58601FF0002UL, mage.KnownAbilitiesIds[57]);
        // groups = known[1..] + the inserted id after the Hit-3 generic entry
        Assert.Equal(mage.KnownAbilitiesIds.Count, mage.GroupAbilityIds.Count);
        int hit3 = mage.GroupAbilityIds.ToList().IndexOf(0x5429E688310D01C5UL);
        Assert.True(hit3 >= 0);
        Assert.Equal(ArchetypeProfile.GroupInsertId, mage.GroupAbilityIds[hit3 + 1]);
        Assert.Equal(ArchetypeProfile.GenericRootId, mage.GroupRootDesignId);
        // r143 CURATED bar (THIS PIN CHANGED LOUDLY: it pinned the r122 assumption-3 GUESS that
        // r143 replaces - PerClassBarTests + Debugging/bar_per_class_r143.md are the new arbiter).
        // Two granted class ids < the 9-cap -> both ride bank 0 ascending + the 4 quick-slots.
        Assert.Equal(6, mage.BarSlots.Count);
        Assert.Equal((0, 0, 2, 0x5429E58601FF0001UL, 0UL),
            (mage.BarSlots[0].BankIndex, mage.BarSlots[0].SlotIndex, mage.BarSlots[0].UseType,
             mage.BarSlots[0].AbilityId, mage.BarSlots[0].SkillRankId));
        Assert.Equal((0, 1, 2, 0x5429E58601FF0002UL, 0UL),
            (mage.BarSlots[1].BankIndex, mage.BarSlots[1].SlotIndex, mage.BarSlots[1].UseType,
             mage.BarSlots[1].AbilityId, mage.BarSlots[1].SkillRankId));
        Assert.Equal(ArchetypeProfile.Bard.BarSlots.Skip(1), mage.BarSlots.Skip(2));
        // progression placeholder (assumption 4): byte-identical to the proven bard stream
        Assert.Same(ArchetypeProfile.Bard.Progression, mage.Progression);
        // the block walks EXACT under the derived profile (offline geometry arbiter)
        WriteAndWalkAbilityBlockExact(mage);
    }
}
