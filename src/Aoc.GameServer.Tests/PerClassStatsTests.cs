// r143 (2026-12-20) oracles: the per-archetype STARTING STATS threading (World/StartingStatsKit ->
// ArchetypeProfile.StartingStats -> StatsStreamEmitter record-keyed substitution). Pins:
//  1. the fixture six == the captured H3 head ops 0-5 (pinned wire bits, the r60 Bard calibration);
//  2. the six primary record ids ride ONLY those six ops (never H5/H6, never the family neighbours);
//  3. the null-kit, fixture-kit and Bard-kit blocks are BYTE-IDENTICAL (Bard never changes);
//  4. a non-fixture kit touches EXACTLY the six 32-bit value slots - framing, NetIds, Records,
//     h5/h6/h10 and the 57,706-bit total all untouched;
//  5. the CLOSED NEGATIVE: ForClassKey returns the fixture for every catalog key (the client cache
//     carries no per-class six values - Debugging/stats_per_class_r143.md), and FromCatalog threads
//     it so a future authentic table swaps in without any emission change.
using System;
using System.Collections.Generic;
using System.Linq;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.World;
using Aoc.Protocol.Wire;
using Aoc.Store;
using Xunit;

namespace Aoc.GameServer.Tests;

public sealed class PerClassStatsTests : IDisposable
{
    // The captured fixture bits (BaseCharacterStatOps.H3 ops 0-5 ValueBits, verbatim).
    private const uint Bits30 = 0x41F00000u, Bits24 = 0x41C00000u, Bits60 = 0x42700000u, Bits36 = 0x42100000u;

    // A probe kit distinct from the fixture in ALL six stats (drives the substitution).
    private static readonly StartingStatsKit Probe = new("Probe", 31f, 25f, 26f, 32f, 61f, 37f);

    private readonly List<(IEmulatorStore Store, string File)> _tempStores = new();

    public void Dispose()
    {
        foreach ((_, string file) in _tempStores)
        {
            if (File.Exists(file)) { File.Delete(file); }
        }
        _tempStores.Clear();
        GC.SuppressFinalize(this);
    }

    private static Ability Row(string recordName, ulong? guid) => new()
    {
        RecordName = recordName,
        ClassKey = recordName.Split('_')[0],
        Name = recordName.Contains('_') ? recordName.Split('_', 2)[1] : recordName,
        DesignGuid = guid,
        DetailJson = "{}",
    };

    private AbilityCatalog MakeCatalog(params Ability[] rows)
    {
        string dbFile = Path.GetTempFileName();
        IEmulatorStore store = new CharacterStore($"Data Source={dbFile}");
        store.Initialize();
        store.UpsertAbilities(rows);
        _tempStores.Add((store, dbFile));
        return AbilityCatalog.FromStore(store);
    }

    // ── 1. the fixture six are the captured H3 head, pinned as wire bits ──────────────

    [Fact]
    public void FixtureSix_AreTheCapturedH3Head_WithPinnedWireBits()
    {
        Assert.Equal((30f, 24f, 24f, 30f, 60f, 36f),
            (StartingStatsKit.Fixture.Strength, StartingStatsKit.Fixture.Dexterity,
             StartingStatsKit.Fixture.Constitution, StartingStatsKit.Fixture.Intelligence,
             StartingStatsKit.Fixture.Wisdom, StartingStatsKit.Fixture.Mentality));
        Assert.Same(StartingStatsKit.Fixture, StartingStatsKit.Bard);

        (ulong Record, uint Want)[] six =
        [
            (StartingStatsKit.StrRecord, Bits30), (StartingStatsKit.DexRecord, Bits24),
            (StartingStatsKit.ConRecord, Bits24), (StartingStatsKit.IntRecord, Bits30),
            (StartingStatsKit.WisRecord, Bits60), (StartingStatsKit.MenRecord, Bits36),
        ];
        for (int i = 0; i < six.Length; i++)
        {
            Assert.True(StartingStatsKit.Fixture.TryValueBits(six[i].Record, out uint bits));
            Assert.Equal(six[i].Want, bits);
            // and the fixture bits ARE the captured table's ops 0-5 (the byte-identity anchor).
            Assert.Equal(six[i].Record, BaseCharacterStatOps.H3[i].Record);
            Assert.Equal(six[i].Want, BaseCharacterStatOps.H3[i].ValueBits);
        }
    }

    // ── 2. substitution scope: the six records exist ONLY at H3 ops 0-5 ───────────────

    [Fact]
    public void PrimaryRecords_RideOnlyTheH3HeadOps()
    {
        ulong[] six =
        [
            StartingStatsKit.StrRecord, StartingStatsKit.DexRecord, StartingStatsKit.ConRecord,
            StartingStatsKit.IntRecord, StartingStatsKit.WisRecord, StartingStatsKit.MenRecord,
        ];
        foreach (ulong rec in six)
        {
            Assert.Equal(1, BaseCharacterStatOps.H3.Count(op => op.Record == rec));
            Assert.Equal(0, BaseCharacterStatOps.H5.Count(op => op.Record == rec));
            Assert.Equal(0, BaseCharacterStatOps.H6.Count(op => op.Record == rec));
            Assert.True(Array.IndexOf(BaseCharacterStatOps.H3.Select(op => op.Record).ToArray(), rec) < 6);
        }
    }

    [Fact]
    public void TryValueBits_IgnoresTheStatFamilyNeighbours()
    {
        // Real stat-record ids in the SAME 0x634D49xx/634D4Axx families (H3 ops 24, 42, 65, the
        // h10 record...) - a substitution that matched on the family would corrupt them.
        ulong[] neighbours =
        [
            0x0000634D49E35680UL, 0x0000634D49E35681UL, 0x0000634D4A1D5686UL,
            0x0000634D4A1D5689UL, 0x0000634D4A1E568FUL, 0x0000634D49FE5683UL,
            BaseCharacterStatOps.H10.Record, 0UL, 0x0000634D499C5678UL,  // incl. the 5678 sibling
        ];
        foreach (ulong rec in neighbours)
        {
            Assert.False(StartingStatsKit.Fixture.TryValueBits(rec, out _));
            Assert.False(Probe.TryValueBits(rec, out _));
        }
    }

    // ── 3. byte-identity: null == fixture == Bard (the wire never changes) ────────────

    private static (Ue5BitWriter W, int Bits) RenderBlock(StartingStatsKit? kit)
    {
        var w = new Ue5BitWriter(65536);
        StatsStreamEmitter.WriteStatsBlock(w, 0x0000_00AB_CDEF_0123UL, 60, 0x0BADF00D, kit);
        return (w, w.BitPosition);
    }

    [Fact]
    public void NullAndFixtureAndBardKits_RenderTheByteIdenticalBlock()
    {
        (Ue5BitWriter wNull, int bitsNull) = RenderBlock(null);
        (Ue5BitWriter wFix, int bitsFix) = RenderBlock(StartingStatsKit.Fixture);
        (Ue5BitWriter wBard, int bitsBard) = RenderBlock(StartingStatsKit.Bard);
        Assert.Equal(57_706, bitsNull);              // the capture pin, unchanged
        Assert.Equal(bitsNull, bitsFix);
        Assert.Equal(bitsNull, bitsBard);
        byte[] n = wNull.RawBytes.ToArray(), f = wFix.RawBytes.ToArray(), b = wBard.RawBytes.ToArray();
        Assert.Empty(DiffBits(n, f, bitsNull));
        Assert.Empty(DiffBits(n, b, bitsNull));
    }

    // ── 4. a swap kit touches EXACTLY the six 32-bit value slots ──────────────────────

    private static (uint Handle, int WindowStart, int WindowBits)[] WalkMembers(Ue5BitWriter w)
    {
        var r = new Ue5BitReader(w.RawBytes, w.BitPosition);
        r.SetBunchEnd(w.BitPosition);
        r.ReadBit(); r.ReadBit();                                   // repLayout/actor flags
        r.ReadUInt32(); r.ReadUInt32(); r.ReadUInt32(); r.ReadUInt32();   // FGuid
        r.ReadBit();                                                // bStablyNamed
        r.ReadSip();                                                // payload bits
        var members = new (uint, int, int)[4];
        for (int m = 0; m < 4; m++)
        {
            uint h = r.ReadSerializeInt(BaseCharacterStatOps.OrdinalBound);
            long wb = (long)r.ReadSip()!.Value;
            int start = r.Position;
            members[m] = (h, start, (int)wb);
            r.Position = start + (int)wb;
        }
        Assert.Equal(w.BitPosition, r.Position);                    // flush walk
        return members;
    }

    private static List<int> DiffBits(byte[] a, byte[] b, int bits)
    {
        var diffs = new List<int>();
        for (int i = 0; i < bits; i++)
        {
            if (((a[i >> 3] >> (i & 7)) & 1) != ((b[i >> 3] >> (i & 7)) & 1)) { diffs.Add(i); }
        }
        return diffs;
    }

    private static int Popcount(uint x) => System.Numerics.BitOperations.PopCount(x);

    [Fact]
    public void SwapKit_ChangesExactlyTheSixF32Slots_NothingElse()
    {
        (Ue5BitWriter baseW, int baseBits) = RenderBlock(null);
        (Ue5BitWriter swapW, int swapBits) = RenderBlock(Probe);
        Assert.Equal(57_706, swapBits);                             // geometry constant

        (uint Handle, int Start, int Bits)[] baseM = WalkMembers(baseW);
        (uint Handle, int Start, int Bits)[] swapM = WalkMembers(swapW);
        Assert.Equal(baseM.Select(m => (m.Handle, m.Bits)).ToArray(),
                     swapM.Select(m => (m.Handle, m.Bits)).ToArray());   // member framing identical
        Assert.Equal([3u, 5u, 6u, 10u], swapM.Select(m => m.Handle).ToArray());
        Assert.Equal([43_265, 12_417, 1_537, 241], swapM.Select(m => m.Bits).ToArray());

        // Every diff bit sits in the h3 window, ops 0-5, f32 half (offset >= 96 in the 128-bit op);
        // per-slot diff counts equal the XOR popcounts; the six values decode to the probe bits.
        (int Start, int Bits) h3 = (swapM[0].Start, swapM[0].Bits);
        uint[] fixtureBits = [Bits30, Bits24, Bits24, Bits30, Bits60, Bits36];
        uint[] probeBits =
        [
            StartingStatsKit.ToValueBits(31f), StartingStatsKit.ToValueBits(25f),
            StartingStatsKit.ToValueBits(26f), StartingStatsKit.ToValueBits(32f),
            StartingStatsKit.ToValueBits(61f), StartingStatsKit.ToValueBits(37f),
        ];
        int expectedTotal = 0;
        var expectedPerSlot = new int[6];
        for (int k = 0; k < 6; k++)
        {
            expectedPerSlot[k] = Popcount(fixtureBits[k] ^ probeBits[k]);
            Assert.True(expectedPerSlot[k] > 0);                    // probe differs in all six
            expectedTotal += expectedPerSlot[k];
        }

        List<int> diffs = DiffBits(baseW.RawBytes.ToArray(), swapW.RawBytes.ToArray(), baseBits);
        Assert.Equal(expectedTotal, diffs.Count);
        var slotHits = new int[6];
        foreach (int d in diffs)
        {
            int rel = d - h3.Start - 129;
            Assert.True(rel >= 0 && rel < 337 * 128);               // inside the h3 op sequence
            int op = rel / 128;
            Assert.True(op < 6, $"diff bit {d} hit op {op} - only ops 0-5 may change");
            Assert.True(rel % 128 >= 96, $"diff bit {d} hit the NetId/Record field of op {op}");
            slotHits[op]++;
        }
        Assert.Equal(expectedPerSlot, slotHits);

        // positive decode: the swapped values read back as the probe bits
        var r = new Ue5BitReader(swapW.RawBytes, swapBits);
        r.SetBunchEnd(swapBits);
        r.Position = h3.Start + 129;
        for (int k = 0; k < 6; k++)
        {
            r.ReadUInt32();                                          // NetId
            Assert.Equal(BaseCharacterStatOps.H3[k].Record, r.ReadUInt64());
            Assert.Equal(probeBits[k], r.ReadUInt32());
        }
    }

    // ── 5. the closed negative + profile threading ─────────────────────────────────────

    [Fact]
    public void ForClassKey_RidesTheFixtureForEveryKey_TheClosedNegativePin()
    {
        // CLOSED NEGATIVE (Debugging/stats_per_class_r143.md): CacheDB.dbc anchors 289/290/291 hold
        // no per-class numerics, so EVERY key - real, unknown, null - rides the fixture. When an
        // authentic table arrives THIS is the pin that gets replaced (r141 ForClassKey shape).
        foreach (string key in new[] { "Ranger", "Bard", "Cleric", "Fighter", "Rogue",
                                       "Summoner", "Tank", "Mage", "bard", "MAGE", "Guardian",
                                       "", "   ", "not-a-class" })
        {
            Assert.Same(StartingStatsKit.Fixture, StartingStatsKit.ForClassKey(key));
        }
        Assert.Same(StartingStatsKit.Fixture, StartingStatsKit.ForClassKey(null));
    }

    [Fact]
    public void Profiles_DefaultAndCatalogBothRideTheFixtureKit()
    {
        Assert.Same(StartingStatsKit.Fixture, ArchetypeProfile.Bard.StartingStats);
        // bare positional construction (the byte-identity-oracle shape) defaults to the fixture:
        var bare = new ArchetypeProfile("X", [], [], [], [], 0);
        Assert.Same(StartingStatsKit.Fixture, bare.StartingStats);
        // the init property round-trips (the swap point is real, not decorative):
        var swapped = new ArchetypeProfile("X", [], [], [], [], 0) { StartingStats = Probe };
        Assert.Same(Probe, swapped.StartingStats);
        // FromCatalog threads ForClassKey (today = fixture) into every catalog-derived profile:
        AbilityCatalog catalog = MakeCatalog(
            Row("Bard_QuickWit", 0x5429E58601CD0000UL),
            Row("Mage_Frostbolt", 0x5429E58601FF0001UL));
        ArchetypeProfile? mage = ArchetypeProfile.FromCatalog(catalog, "Mage");
        Assert.NotNull(mage);
        Assert.Same(StartingStatsKit.Fixture, mage!.StartingStats);
    }
}
