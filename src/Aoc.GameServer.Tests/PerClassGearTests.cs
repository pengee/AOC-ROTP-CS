// r141 (2026-12-20): PER-CLASS STARTER GEAR pins. The worn/bagged item rows the ch3 + ch19
// storage windows mint follow ArchetypeProfile.Current.StarterGear - the per-archetype kits of
// the client's OWN starter-kit table (CacheDB.dbc sec 289; evidence + dig scripts:
// Debugging/gear_per_class_r141.md, Debugging/r141_gear_*.py). Pins here:
//   1. StarterGearKit.Bard IS the captured fixture arrays (the byte-identity anchor);
//   2. the new optional kit parameter withholds NOTHING - default == explicit Bard, byte-identical
//      windows AND splits AND ch3 bunches (so the gate-OFF / unresolvable class path cannot drift);
//   3. every kit (discovered + curated) tiles the r133 value law: the StorageLawReader walk, the
//      837 + 178*nodes + 1095*items geometry recomputation, slot-set and row-by-row identity;
//   4. the weapon rows + bag spare ride the exact sec289 design ids;
//   5. the profile plumbing (ForClassKey table, FromCatalog, the Bard-pinned default init).
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.GameServer.World;
using Aoc.Protocol.Wire;
using Aoc.Store;
using Xunit;

namespace Aoc.GameServer.Tests;

public sealed class PerClassGearTests : IDisposable
{
    // ── 1. the byte-identity anchor ──────────────────────────────────────────────────

    [Fact]
    public void BardKit_IsTheCapturedFixture_Verbatim()
    {
        Assert.Equal(
            ItemStorageTable.StartingEquipment.Select(r => (r.Slot, r.RecordId, r.Field128)),
            StarterGearKit.Bard.Equipment.Select(r => (r.Slot, r.RecordId, r.Field128)));
        Assert.Equal(
            ItemStorageTable.StartingBackpack.Select(r => (r.Slot, r.RecordId, r.Field128)),
            StarterGearKit.Bard.Backpack.Select(r => (r.Slot, r.RecordId, r.Field128)));
    }

    // ── 2. default == explicit Bard == the pre-r141 emission ─────────────────────────

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Ch19Windows_DefaultIsBardKit_ByteIdentical(int windowIdx)
    {
        PlayerNetGuidBlock block = MakeBlock("gear-default");
        byte[] a = StoragePayloadEmitter.BuildCh19Window(block, windowIdx, out int bitsA);
        byte[] b = StoragePayloadEmitter.BuildCh19Window(block, windowIdx, out int bitsB, StarterGearKit.Bard);
        Assert.Equal(bitsA, bitsB);
        Assert.Equal(a, b);
        Assert.Equal(StoragePayloadEmitter.Ch19WindowSplit(windowIdx),
                     StoragePayloadEmitter.Ch19WindowSplit(windowIdx, StarterGearKit.Bard));
    }

    [Fact]
    public void Ch3Windows_DefaultIsBardKit_ByteIdentical()
    {
        PlayerNetGuidBlock block = MakeBlock("gear-default-ch3");
        ushort seqA = 999, seqB = 999;
        List<byte[]> a = StoragePayloadEmitter.BuildWindows(block, ref seqA);
        List<byte[]> b = StoragePayloadEmitter.BuildWindows(block, ref seqB, StarterGearKit.Bard);
        Assert.Equal(seqA, seqB);
        Assert.Equal(a, b);
    }

    // ── 3. every kit tiles the value law ─────────────────────────────────────────────

    public static IEnumerable<object[]> Kits() =>
    [
        [StarterGearKit.Bard], [StarterGearKit.Ranger], [StarterGearKit.Cleric], [StarterGearKit.Rogue],
        [StarterGearKit.Summoner], [StarterGearKit.Tank], [StarterGearKit.Fighter], [StarterGearKit.Mage],
    ];

    [Theory]
    [MemberData(nameof(Kits))]
    public void EveryKit_TilesTheValueLaw_AndRidesItsRows(StarterGearKit kit)
    {
        PlayerNetGuidBlock block = MakeBlock("gear-law-" + kit.Name);
        foreach (int kind in new[] { 0, 1 })
        {
            IReadOnlyList<GearRow> expected = kind == 0 ? kit.Backpack : kit.Equipment;
            // 837 fixed value bits + the empty-node grid + one interior per worn row (the r133 law;
            // 178 = ItemStorageTable.EmptyNodeBits, 1095 = ItemStorageTable.ItemBits).
            Assert.Equal(837 + ItemStorageTable.EmptyNodeBits * StoragePayloadEmitter.SlotCountFor(kind)
                            + ItemStorageTable.ItemBits * expected.Count,
                         StoragePayloadEmitter.ValueBitsFor(kind, kit));

            StorageLawReader.Value v = ReadCh19Window(block, kind, kit, out int bits);
            Assert.Equal(expected.Count, v.Items.Length);
            // instance guids stay MINTED, not transcribed: no null guids anywhere in the kit
            Assert.All(v.Items, n => Assert.NotEqual((uint)0, n.Item.GuidA));
        }
    }

    [Theory]
    [MemberData(nameof(Kits))]
    public void Worn_Item_Rows_RoundTrip_Slot_RecordId_And_F128(StarterGearKit kit)
    {
        PlayerNetGuidBlock block = MakeBlock("gear-rows-" + kit.Name);
        StorageLawReader.Value v = ReadCh19Window(block, 1, kit, out _);
        Assert.Equal(
            kit.Equipment.Select(r => (r.Slot, r.RecordId, r.Field128)),
            v.Items.Select(n => (n.Slot, n.Item.RecordId, n.Item.Field128)));
    }

    // ── 4. the sec289 weapon rows + the bag spare, per class ─────────────────────────

    [Theory]
    //        class      eqCount  slot17 (=OFF-hand per the r142 live slot law)  slot16 (ranged)  slot15 (=MAIN-hand)     bag spare (slot 2)
    [InlineData("Bard",      13, StarterGearKit.MoonKeyId,           StarterGearKit.SplinteredLongbowId, StarterGearKit.RustyDaggerId,       StarterGearKit.SplinteredLongbowId)]
    [InlineData("Ranger",    11, StarterGearKit.RustyMaceId,         0UL,                                StarterGearKit.BrooksteelHatchetId, StarterGearKit.RustyMaceId)]
    [InlineData("Cleric",    11, StarterGearKit.WarpedWandId,        0UL,                                StarterGearKit.RubyPowderId,        StarterGearKit.WarpedWandId)]
    [InlineData("Rogue",     11, StarterGearKit.WarpedWandId,        0UL,                                StarterGearKit.BrooksteelDaggerId,  StarterGearKit.WarpedWandId)]
    [InlineData("Summoner",  12, StarterGearKit.RustyGreatswordId,   StarterGearKit.SplinteredLongbowId, StarterGearKit.RustyDaggerId,       StarterGearKit.SplinteredLongbowId)]
    [InlineData("Tank",      12, StarterGearKit.MoonKeyId,           StarterGearKit.SplinteredLongbowId, StarterGearKit.RustyDaggerId,       StarterGearKit.SplinteredLongbowId)]
    [InlineData("Fighter",   12, StarterGearKit.RustyGreatswordId,   StarterGearKit.SplinteredLongbowId, StarterGearKit.RustyDaggerId,       StarterGearKit.SplinteredLongbowId)]
    [InlineData("Mage",      10, 0UL,                                0UL,                                StarterGearKit.OathScepterId,       StarterGearKit.OathScepterId)]
    public void Kits_CarryTheDiscoveredRows(string classKey, int equipCount,
        ulong slot17, ulong ranged, ulong mainHand, ulong bagSpare)
    {
        StarterGearKit kit = StarterGearKit.ForClassKey(classKey);
        Assert.Equal(equipCount, kit.Equipment.Count);
        if (slot17 == 0) { Assert.DoesNotContain(kit.Equipment, r => r.Slot == 17); }
        else { Assert.Equal(slot17, kit.Equipment.Single(r => r.Slot == 17).RecordId); }
        Assert.Equal(mainHand, kit.Equipment.Single(r => r.Slot == 15).RecordId);
        if (ranged == 0) { Assert.DoesNotContain(kit.Equipment, r => r.Slot == 16); }
        else { Assert.Equal(ranged, kit.Equipment.Single(r => r.Slot == 16).RecordId); }
        Assert.Equal(bagSpare, kit.Backpack.Single(r => r.Slot == 2).RecordId);

        // the four clothing rows + the five gathering-tool rows are EVERY kit's (sec289 law)
        foreach (ulong common in new[] { 0x5429E50C59040156UL, 0x5429E50C5907017CUL, 0x5429E50C590A01A2UL,
                                         0x5429E44AA9AA0326UL, 0x5429E92B1B6F0143UL, 0x5429E92B1B4C0142UL,
                                         0x5429E92B1B170140UL, 0x5429E92B1AFA013FUL, 0x5429E92B1B2D0141UL })
        {
            Assert.Contains(kit.Equipment, r => r.RecordId == common);
        }
    }

    // ── 5. the profile plumbing ──────────────────────────────────────────────────────

    [Fact]
    public void BardProfile_DefaultsToTheCapturedKit() =>
        Assert.Same(StarterGearKit.Bard, ArchetypeProfile.Bard.StarterGear);

    [Fact]
    public void FreshProfile_Without_Init_RidesTheBardKit()
    {
        ArchetypeProfile p = new("Whatever", [], [], [], [], ArchetypeProfile.GenericRootId);
        Assert.Same(StarterGearKit.Bard, p.StarterGear);
    }

    [Theory]
    [InlineData("Ranger")]
    [InlineData("Bard")]
    [InlineData("Cleric")]
    [InlineData("Fighter")]
    [InlineData("Rogue")]
    [InlineData("Summoner")]
    [InlineData("Tank")]
    [InlineData("Mage")]
    [InlineData("mage")]        // catalog keys travel mixed-case
    public void ForClassKey_HitsTheKit(string classKey) =>
        Assert.Equal(classKey.ToLowerInvariant(), StarterGearKit.ForClassKey(classKey).Name.ToLowerInvariant());

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Steward")]     // not an ECharacterClass - rides the Bard anchor (the byte baseline)
    public void ForClassKey_Unknown_RidesBardKit(string? classKey) =>
        Assert.Same(StarterGearKit.Bard, StarterGearKit.ForClassKey(classKey));

    [Fact]
    public void FromCatalog_Mage_CarriesTheMageKit()
    {
        _store.UpsertAbilities([Row("Mage_Frostbolt", 0x5429E58601FF0001UL)]);
        AbilityCatalog catalog = AbilityCatalog.FromStore(_store);

        ArchetypeProfile? mage = ArchetypeProfile.FromCatalog(catalog, "Mage");
        Assert.NotNull(mage);
        Assert.Same(StarterGearKit.Mage, mage!.StarterGear);

        Assert.Same(ArchetypeProfile.Bard, ArchetypeProfile.FromCatalog(catalog, "Bard"));
        Assert.Null(ArchetypeProfile.FromCatalog(catalog, "Nope"));
    }

    // ── minting stays per-character with a non-Bard kit ──────────────────────────────

    [Fact]
    public void Minted_Rows_Remain_Per_Character_With_PerClass_Kits()
    {
        NetGuidAllocator alloc = new();
        PlayerNetGuidBlock a1 = alloc.AllocatePlayerBlock("mint-r1");
        PlayerNetGuidBlock a1b = new NetGuidAllocator().AllocatePlayerBlock("mint-r1");
        PlayerNetGuidBlock a2 = alloc.AllocatePlayerBlock("mint-r2");

        StorageItem[] r1 = StoragePayloadEmitter.MintItems(1, a1.EquipmentComponent, StarterGearKit.Ranger);
        StorageItem[] r1b = StoragePayloadEmitter.MintItems(1, a1b.EquipmentComponent, StarterGearKit.Ranger);
        StorageItem[] r2 = StoragePayloadEmitter.MintItems(1, a2.EquipmentComponent, StarterGearKit.Ranger);
        Assert.Equal(11, r1.Length);
        Assert.Equal(r1, r1b);                          // deterministic per character
        Assert.NotEqual(r1, r2);                        // per-character guids
        Assert.NotEqual(r1.Select(i => i.Item.GuidA),  // distinct from the SAME character's Bard mint
                       StoragePayloadEmitter.MintItems(1, a1.EquipmentComponent).Select(i => i.Item.GuidA));
    }

    // ── harness ──────────────────────────────────────────────────────────────────────

    private static PlayerNetGuidBlock MakeBlock(string name) => new NetGuidAllocator().AllocatePlayerBlock(name);

    /// <summary>Builds the ch19 window for (block, kind, kit) and walks its value region with the
    /// law reader (the Ch19StorageWindowsTests parse idiom). Asserts the split sums to the stream
    /// and the block SIP tiles every bit.</summary>
    private static StorageLawReader.Value ReadCh19Window(PlayerNetGuidBlock block, int kind,
        StarterGearKit kit, out int bits)
    {
        byte[] buffer = StoragePayloadEmitter.BuildCh19Window(block, kind, out bits, kit);
        int[] split = StoragePayloadEmitter.Ch19WindowSplit(kind, kit);
        Assert.Equal(split.Sum(), bits);
        int processedBits = bits - split[0];
        byte[] stream = TailBits(buffer, split[0], processedBits);

        var r = new Ue5BitReader(stream, processedBits);
        r.SetBunchEnd(processedBits);
        Assert.Equal(0, r.ReadBit());                          // bHasRepLayout
        Assert.Equal(1, r.ReadBit());                          // bIsActor
        ulong blockBits = r.ReadSip()!.Value;
        Assert.Equal(processedBits, r.Position + (long)blockBits);
        uint handle = r.ReadSerializeInt(StoragePayloadEmitter.Ch19HandleSpaceMax);
        Assert.Equal(StoragePayloadEmitter.Ch19StoragePayloadHandle, handle);
        ulong valueBits = r.ReadSip()!.Value;
        Assert.Equal((ulong)StoragePayloadEmitter.ValueBitsFor(kind, kit), valueBits);

        Assert.Equal(1, r.ReadBit());                          // TargetStorage flag
        ulong objLo = r.ReadUInt32(), objHi = r.ReadUInt32();
        r.ReadUInt32();                                        // server component (reader re-asserts 60)
        r.ReadUInt32();                                        // randomizer
        ulong obj = objLo | (objHi << 32);
        Assert.Equal(kind == 0 ? block.BackpackComponent : block.EquipmentComponent, obj);
        r.Position -= 129;                                     // re-enter at the value start
        StorageLawReader.Value v = StorageLawReader.ReadValue(ref r, (int)valueBits);
        Assert.Equal(processedBits, v.StartBit + v.ValueBits);  // the value ENDS the processed window
        return v;
    }

    /// <summary>bit-accurate tail copy (the Ch19StorageWindowsTests helper).</summary>
    private static byte[] TailBits(byte[] src, int startBit, int bitCount)
    {
        var dst = new byte[(bitCount + 7) / 8];
        for (int i = 0; i < bitCount; i++)
        {
            if (((src[(startBit + i) >> 3] >> ((startBit + i) & 7)) & 1) != 0)
            {
                dst[i >> 3] |= (byte)(1 << (i & 7));
            }
        }
        return dst;
    }

    private readonly string _dbFile;
    private readonly IEmulatorStore _store;

    public PerClassGearTests()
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
