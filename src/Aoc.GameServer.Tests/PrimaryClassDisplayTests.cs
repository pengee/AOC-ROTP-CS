// r139 (2026-12-20) D3.2 CLASS-DISPLAY LAW pins. The replicated CombatInfo visit-23 i64
// (PrimaryClassId, ch19 wrapper block 2) is the design row KEY of the client's SEC44 class
// display table (CacheDB.dbc section idx 43, typeHash 0x2B2122875FCEE9FA) - the carrier of
// the in-world player-window class label (live evidence: r129 'Vek Bard' + the 2026-12-20
// RenKaiMage boot 'Male Kaelar Bard' while the profile was Mage; the row keys climb
// 0x...5678 -> 0x...567F in ECharacterClass order 1..8, the Bard row being the captured
// constant - dig: Debugging/r139_class_sections.py + r139_class_verify_counts.py).
// Pins: the row table, the profile plumbing, the wrapper default BYTE-IDENTITY, and the
// per-profile row swap (exactly the 64 value bits differ).
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.World;
using Aoc.Store;
using Xunit;

namespace Aoc.GameServer.Tests;

public sealed class PrimaryClassDisplayTests : IDisposable
{
    // The SEC44 class-display rows transcribed from CacheDB.dbc (the D3.2 table, see the
    // World.ArchetypeProfile law comment).
    private const ulong Ranger = 0x000062CEC1ED5678UL;
    private const ulong Bard = 0x000062CEC20F5679UL;
    private const ulong Cleric = 0x000062CEC23A567AUL;
    private const ulong Fighter = 0x000062CEC256567BUL;
    private const ulong Rogue = 0x000062CEC312567CUL;
    private const ulong Summoner = 0x000062CEC3A3567DUL;
    private const ulong Tank = 0x000062CEC4A1567EUL;
    private const ulong Mage = 0x000062CEC52C567FUL;

    // ── the row table ───────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("Ranger", Ranger)]
    [InlineData("Bard", Bard)]
    [InlineData("Cleric", Cleric)]
    [InlineData("Fighter", Fighter)]
    [InlineData("Rogue", Rogue)]
    [InlineData("Summoner", Summoner)]
    [InlineData("Tank", Tank)]
    [InlineData("Mage", Mage)]
    [InlineData("mage", Mage)]       // case-insensitive (the catalog keys travel mixed)
    public void PrimaryClassRowFor_Sec44Table(string classKey, ulong expected) =>
        Assert.Equal(expected, ArchetypeProfile.PrimaryClassRowFor(classKey));

    [Theory]
    [InlineData("")]
    [InlineData("Steward")]          // not an ECharacterClass row - rides the Bard anchor
    public void PrimaryClassRowFor_Unknown_RidesBard(string classKey) =>
        Assert.Equal(Bard, ArchetypeProfile.PrimaryClassRowFor(classKey));

    [Fact]
    public void PrimaryClassRowFor_Null_RidesBard() =>
        Assert.Equal(Bard, ArchetypeProfile.PrimaryClassRowFor(null));

    [Fact]
    public void BardRow_IsTheCapturedWrapperConstant() =>
        // the byte-identity anchor: the Bard SEC44 row == the pre-r139 captured constant.
        Assert.Equal(Ch19WrapperEmitter.PrimaryClassId, Bard);

    // ── the profile plumbing ────────────────────────────────────────────────────────

    [Fact]
    public void BardProfile_DefaultsToTheCapturedRow() =>
        Assert.Equal(Ch19WrapperEmitter.PrimaryClassId, ArchetypeProfile.Bard.PrimaryClassDesignId);

    [Fact]
    public void FromCatalog_Mage_CarriesTheMageRow()
    {
        _store.UpsertAbilities([Row("Mage_Frostbolt", 0x5429E58601FF0001UL)]);
        AbilityCatalog catalog = AbilityCatalog.FromStore(_store);

        ArchetypeProfile? mage = ArchetypeProfile.FromCatalog(catalog, "Mage");
        Assert.NotNull(mage);
        Assert.Equal(Mage, mage!.PrimaryClassDesignId);

        // the Bard key still returns the PINNED profile (constant row), and an unknown key
        // derives NOTHING (host keeps Bard - the row question never arises).
        Assert.Same(ArchetypeProfile.Bard, ArchetypeProfile.FromCatalog(catalog, "Bard"));
        Assert.Null(ArchetypeProfile.FromCatalog(catalog, "Nope"));
    }

    // ── the wrapper emission ────────────────────────────────────────────────────────

    [Fact]
    public void Wrapper_DefaultParameter_ByteIdenticalToTheConstant()
    {
        byte[] a = Wrapper(out int bitsA);
        byte[] b = Wrapper(out int bitsB, Ch19WrapperEmitter.PrimaryClassId);
        Assert.Equal(bitsA, bitsB);
        Assert.Equal(a, b);
    }

    [Fact]
    public void Wrapper_MageRow_SwapsExactlyThe64ValueBits()
    {
        byte[] bard = Wrapper(out int bardBits);
        byte[] mage = Wrapper(out int mageBits, Mage);
        Assert.Equal(bardBits, mageBits);

        int at = FindU64(bard, Bard);
        Assert.True(at >= 0, "the Bard row key is not present in the default wrapper content");
        Assert.Equal(-1, FindU64(bard, Mage));                    // Mage absent from the default
        Assert.Equal(at, FindU64(mage, Mage));                    // ...and it swaps IN at the same bit
        Assert.Equal(-1, FindU64(mage, Bard));

        // every bit OUTSIDE [at, at+64) is identical - the swap touches the visit-23 value only
        for (int i = 0; i < bardBits; i++)
        {
            bool inside = i >= at && i < at + 64;
            int ba = (bard[i >> 3] >> (i & 7)) & 1;
            int ma = (mage[i >> 3] >> (i & 7)) & 1;
            if (!inside) Assert.Equal(ba, ma);
        }
    }

    private static byte[] Wrapper(out int contentBits, ulong? primaryClassId = null) =>
        Ch19WrapperEmitter.Build(Ch19WrapperEmitter.ForCaptureForm(), "TestClassChar", [0xAA], 8,
            includeBind: false, out contentBits, primaryClassId: primaryClassId);

    /// <summary>Bit offset of the first LSB-first 64-bit read equal to <paramref name="v"/>,
    /// or -1 (the writer packs LSB-first, cf. Ue5BitWriter.WriteUInt64 = WriteBits(v, 64)).</summary>
    private static int FindU64(byte[] data, ulong v)
    {
        for (int p = 0; p + 64 <= data.Length * 8; p++)
        {
            ulong read = 0;
            for (int b = 0; b < 64; b++)
            {
                int i = p + b;
                read |= (ulong)((data[i >> 3] >> (i & 7)) & 1) << b;
            }
            if (read == v) return p;
        }
        return -1;
    }

    // ── harness (the AbilityCatalogTests pattern) ───────────────────────────────────

    private readonly string _dbFile;
    private readonly IEmulatorStore _store;

    public PrimaryClassDisplayTests()
    {
        _dbFile = Path.GetTempFileName();
        _store = new CharacterStore($"Data Source={_dbFile}");
        _store.Initialize();
    }

    public void Dispose()
    {
        if (File.Exists(_dbFile)) { File.Delete(_dbFile); }
        GC.SuppressFinalize(this);
    }

    private static Ability Row(string recordName, ulong guid) => new()
    {
        RecordName = recordName,
        ClassKey = recordName.Split('_')[0],
        Name = recordName.Split('_', 2)[1],
        Description = "desc " + recordName,
        DesignGuid = guid,
        DetailJson = "{}",
    };
}
