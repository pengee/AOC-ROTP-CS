// r141 (2026-12-20): PER-CLASS STARTER GEAR - the kit half of the storage payload, discovered
// in the client's own design cache (full evidence + dig scripts: Debugging/gear_per_class_r141.md,
// Debugging/r141_gear_*.py).
//
// THE SOURCE: CacheDB.dbc section idx 289, typeHash 0x755EADF869DEF228 (off 101674564, size 4,565,
// cnt 8) is the game's OWN fresh-character starter-kit table: 8 rows, each header ending
// [u32 pad][u64 ROW KEY][u64 0][u32 ptrA3][u32 0][u64 ptrB][u32 entryCount] (40-44 B), followed by
// entryCount x 44-byte entries [u32 SLOT-DESC RID][pad][u64 item design id][u64 0x244FC238C1D3A8B5
// (the sec161 name-index typeHash)][u32 99][pad][u64 0x6A09120ECC5D368D (the ITEM design family)]
// [u32 99]. ROW 3 IS THE CAPTURED BARD: its 13 (rid, design id) pairs equal the wire fixture
// ItemStorageTable.StartingEquipment exactly (set identity, pinned by PerClassGearTests).
//
// CLASS LAW (r139, ArchetypeProfile.ClassDisplayRows): design-row keys in this id-space carry the
// ECharacterClass ordinal in the low 16 bits (...5678 = Ranger .. ...567F = Mage). Six sec289 row
// keys follow it - R2 0x6311E2B55678 Ranger, R3 0x6311E2CB5679 Bard (fixture-anchored, the law's
// external check), R4 0x6311E302567A Cleric, R5 0x6311E337567C Rogue, R6 0x6311E345567D Summoner,
// R7 0x6311E351567E Tank - and the kits read class-plausible under it (Cleric gets the Warped Wand
// + Ruby Powder, Rogue the Brooksteel Dagger). The two exceptions are documented below (R1, R0).
//
// RID -> WIRE SLOT is anchored from the Bard row against the capture (the rid is a slot descriptor,
// stable across rows): 0x1cbf0d->1, 0x1cbf24->2, 0x1cbf50->5, 0x1cbf65->6, 0x1cc021->15,
// 0x1cc135->16, 0x1cc00a->17, 0x1cc039->23, 0x1cc0ae->26, 0x1cc0c6->29, 0x1cc0da->33,
// 0x42cd29->35, 0x42cf56->38. Rows R0/R6 additionally carry rid 0x1cc117 - NO captured window ever
// rode it, its slot is unknown: the duplicate Splintered Longbow it holds is EMITTED IN THE
// BACKPACK instead (the captured bag already carries a spare of the worn Longbow, so a worn+spare
// pair is the fixture's own pattern; nothing is dropped from the kit, nothing rides an invented slot).
//
// Field128 (the interior +128 f32, durability-or-charges, semantics OPEN): transcribed where the id
// rode the capture (Moon Key 12.0, Bloom/satchel 0.0, clothing/weapons 11.0, tools 38.0); ids that
// never rode the capture take their captured FAMILY value (weapons 11.0, non-weapon props 0.0).
// The field is wire-free-form inside the fixed 1,095-bit interior - no geometry depends on it.
namespace Aoc.GameServer.World;

/// <summary>One starter-kit row: the container slot, the item DESIGN RECORD id (the 0x5429 design
/// family - resolved client-side from CacheDB.dbc, live-proven 2026-12-17) and the interior +128
/// f32. Instance guids are NEVER stored here - they are minted per character by
/// <see cref="ItemStorageTable.Mint"/> exactly as the Bard baseline always was.</summary>
public readonly record struct GearRow(int Slot, ulong RecordId, float Field128);

/// <summary>One archetype's fresh-character kit: the rows the Equipment container and the Backpack
/// container ride on every storage window. Immutable; <see cref="Bard"/> is the captured wire
/// baseline (byte-identity anchor - it IS the verbatim <see cref="ItemStorageTable"/> transcription).
/// The kit does NOT have to be 13+3 rows: the storage-window law derives all split geometry from
/// the content (StoragePayloadEmitter "geometry follows the content, never a captured byte
/// count"), so the discovered 11/12-row kits just shrink the value region.</summary>
public sealed record StarterGearKit(string Name, IReadOnlyList<GearRow> Equipment, IReadOnlyList<GearRow> Backpack)
{
    // ── the rows EVERY sec289 kit carries (identical in all eight rows). NAMES: r142 law = the
    // client render is the only authority; the r141 boot LIVE-confirmed three of these ──
    private static readonly GearRow[] Clothing =
    [
        new(2,  0x5429E50C59040156UL, 11.0f),   // LIVE: Adventurer's Pants   (sec161 agrees)
        new(5,  0x5429E50C5907017CUL, 11.0f),   // LIVE: Adventurer's Boots   (sec161 agrees)
        new(6,  0x5429E50C590A01A2UL, 11.0f),   // LIVE: Adventurer's Garb    (sec161 mis-named it "Wooden Chassis")
        new(23, 0x5429E44AA9AA0326UL, 0.0f),    // sec161 label "Novice Mining Satchel" - UNVERIFIED
    ];

    private static readonly GearRow[] Tools =
    [
        new(26, 0x5429E92B1B6F0143UL, 38.0f),   // LIVE: Crude Mining Pickaxe (sec161 found NO name here)
        new(29, 0x5429E92B1B4C0142UL, 38.0f),   // LIVE: Crude Lumberjacking Axe (sec161 mis-named it "Mining Pickaxe")
        new(33, 0x5429E92B1B170140UL, 38.0f),   // sec161 label "Crude Hunting Bow" - UNVERIFIED
        new(35, 0x5429E92B1AFA013FUL, 38.0f),   // sec161 label "Crude Herbalism Sickle" - UNVERIFIED
        new(38, 0x5429E92B1B2D0141UL, 38.0f),   // sec161 label "Crude Lumberjacking Axe" - UNVERIFIED (the family carries an off-by-one)
    ];

    // ── the sec289 item ids (design ids verbatim from the table; names anchored in the sec161 index) ──
    public const ulong MoonKeyId           = 0x5429E65F79FE0081UL;   // Moon Key          (captured f128 12.0)
    public const ulong MoonlightBloomId    = 0x5429E585D93F0004UL;   // Moonlight Bloom   (captured f128 0.0)
    public const ulong RustyDaggerId       = 0x5429E5E1EA100004UL;   // Rusty Dagger      (captured f128 11.0)
    public const ulong SplinteredLongbowId = 0x5429E57C5A600000UL;   // Splintered Longbow (captured f128 11.0)
    public const ulong RustyMaceId         = 0x5429E57C5AE40004UL;   // Rusty Mace        (sec289 ROWS 1/2)
    public const ulong BrooksteelHatchetId = 0x5429E85EBBA7004EUL;   // Brooksteel Hatchet (sec289 ROW 2)
    public const ulong WarpedWandId        = 0x5429E57C5CBF0010UL;   // Warped Wand       (sec289 ROWS 4/5)
    public const ulong RubyPowderId        = 0x5429E57C6224001FUL;   // Ruby Powder       (sec289 ROW 4)
    public const ulong BrooksteelDaggerId  = 0x5429E7D42BFD0030UL;   // Brooksteel Dagger (sec289 ROW 5)
    public const ulong RustyGreatswordId   = 0x5429E57C5E720000UL;   // Rusty Greatsword  (sec289 ROWS 0/6)
    // ── the two curated-weapon ids. r142 LIVE NAME LAW (2026-12-20 user boot, RenKaiMage): the
    // client's in-world rendering is the ONLY name authority - the sec161 offline join was FALSIFIED
    // (an off-by-one family shift; e.g. it called 0x5429E5E1E9FD0000 "Rusty Scepter"). LIVE = user-
    // confirmed render; every OTHER name comment in this file is a sec161 LABEL ONLY - the design ids
    // stay verbatim sec289 rows, only the names were wrong. ──
    public const ulong OathScepterId       = 0x5429E5E1E9FD0000UL;   // LIVE: Verdant Oath Scepter (sec161 mis-named it "Rusty Scepter")
    public const ulong ChallengePetitionId = 0x5429E65DFDF50000UL;   // LIVE: Torn Challenge Petition Piece - quest junk, NOT a weapon (sec161 mis-named it "Musty Spellbook")

    /// <summary>THE wire baseline: the 2026-12-17 live-verified captured rows, verbatim from
    /// <see cref="ItemStorageTable.StartingEquipment"/> / <see cref="ItemStorageTable.StartingBackpack"/>
    /// (the capture-anchored transcription - do NOT re-order or "tidy"; the
    /// ItemStorageLawTests/Ch19StorageWindowsTests transcription pins are the arbiter).</summary>
    public static StarterGearKit Bard { get; } = new(
        "Bard", ToRows(ItemStorageTable.StartingEquipment), ToRows(ItemStorageTable.StartingBackpack));

    /// <summary>sec289 ROW 2, key 0x6311E2B55678 (tail 5678 = Ranger, r139 law; the first key of the
    /// coherent 0x6311E2xx-6311E3xx creation series). Rusty Mace main hand, Brooksteel Hatchet off.</summary>
    public static StarterGearKit Ranger { get; } = Kit("Ranger",
        [new(15, BrooksteelHatchetId, 11.0f), new(17, RustyMaceId, 11.0f)], spare: new(17, RustyMaceId, 11.0f));

    /// <summary>sec289 ROW 4, key 0x6311E302567A (tail 567A = Cleric). Warped Wand + Ruby Powder.</summary>
    public static StarterGearKit Cleric { get; } = Kit("Cleric",
        [new(15, RubyPowderId, 0.0f), new(17, WarpedWandId, 11.0f)], spare: new(17, WarpedWandId, 11.0f));

    /// <summary>sec289 ROW 5, key 0x6311E337567C (tail 567C = Rogue). Warped Wand + Brooksteel Dagger.</summary>
    public static StarterGearKit Rogue { get; } = Kit("Rogue",
        [new(15, BrooksteelDaggerId, 11.0f), new(17, WarpedWandId, 11.0f)], spare: new(17, WarpedWandId, 11.0f));

    /// <summary>sec289 ROW 6, key 0x6311E345567D (tail 567D = Summoner). Rusty Greatsword main hand,
    /// Rusty Dagger off, Splintered Longbow ranged; the row's SECOND Longbow (unanchored rid 0x1cc117)
    /// rides the backpack as the spare - see the header note.</summary>
    public static StarterGearKit Summoner { get; } = Kit("Summoner",
        [new(15, RustyDaggerId, 11.0f), new(16, SplinteredLongbowId, 11.0f), new(17, RustyGreatswordId, 11.0f)],
        spare: new(16, SplinteredLongbowId, 11.0f));

    /// <summary>sec289 ROW 7, key 0x6311E351567E (tail 567E = Tank). Moon Key main hand, Rusty Dagger
    /// off, Splintered Longbow ranged.</summary>
    public static StarterGearKit Tank { get; } = Kit("Tank",
        [new(15, RustyDaggerId, 11.0f), new(16, SplinteredLongbowId, 11.0f), new(17, MoonKeyId, 12.0f)],
        spare: new(16, SplinteredLongbowId, 11.0f));

    // ── the two classes WITHOUT a sec289 row (documented curation, honest labels) ──
    /// <summary>CURATED: sec289 carries no ...567B (Fighter) row. Fighter rides the table's own
    /// greatsword kit - the identical 13-row kit of ROW 6 and of ROW 0, whose row key
    /// (0x5429E883AD1D, read at the section boundary) carries NO class-tail ordinal at all, so the
    /// table itself never assigns it to a class; the greatsword kit on the Fighter is flavor, not
    /// discovery. Same 12 worn rows as <see cref="Summoner"/> (the unanchored second Longbow rides
    /// the bag here for the same reason).</summary>
    public static StarterGearKit Fighter { get; } = Kit("Fighter",
        [new(15, RustyDaggerId, 11.0f), new(16, SplinteredLongbowId, 11.0f), new(17, RustyGreatswordId, 11.0f)],
        spare: new(16, SplinteredLongbowId, 11.0f));

    /// <summary>CURATED (r142 FIX): sec289 carries no ...567F (Mage) row. The r141 boot rendered the
    /// old curation wrong - the slot assumption was INVERTED (wire 15 = MAIN HAND, 17 = OFF-hand;
    /// proof: the bag spare rode 0x5429E5E1E9FD0000 and read "Verdant Oath Scepter", the SAME name the
    /// off-hand showed, while the slot-17 "weapon" read "Torn Challenge Petition Piece" - identical
    /// ids always render identical names). Mage now wears ONLY the LIVE-confirmed weapon - the Verdant
    /// Oath Scepter at slot 15 - no off-hand (no verified focus row exists; the petition piece is
    /// quest junk and is dropped from the kit). Bag spare = the same scepter (worn+spare = the
    /// fixture's own pattern).</summary>
    public static StarterGearKit Mage { get; } = Kit("Mage",
        [new(15, OathScepterId, 11.0f)], spare: new(15, OathScepterId, 11.0f));

    /// <summary>Assembly rule (fixture-anchored): equipment = the shared clothing + the class weapon
    /// rows + the shared tools, sorted by slot; backpack = the captured bag pattern - tool[0], the
    /// Pickaxe and a SPARE of the worn ranged weapon at bag slot 2, falling back to the main hand
    /// when the kit has no ranged row (the captured Bard bag's row 3 IS a duplicate of the worn
    /// Splintered Longbow). <paramref name="spare"/> contributes design id + f128 only; its Slot is
    /// the WORN slot for documentation. Slots stay inside each container (Equipment 83, Backpack 70).</summary>
    private static StarterGearKit Kit(string name, GearRow[] weapons, GearRow spare)
    {
        var equipment = new List<GearRow>(Clothing.Length + weapons.Length + Tools.Length);
        equipment.AddRange(Clothing);
        equipment.AddRange(weapons);
        equipment.AddRange(Tools);
        equipment.Sort(static (a, b) => a.Slot.CompareTo(b.Slot));
        GearRow[] backpack = [Tools[0], Tools[1], new GearRow(2, spare.RecordId, spare.Field128)];
        return new StarterGearKit(name, equipment, backpack);
    }

    private static GearRow[] ToRows((int Slot, ulong RecordId, float Field128)[] fixture) =>
        [.. fixture.Select(r => new GearRow(r.Slot, r.RecordId, r.Field128))];

    /// <summary>The kit a catalog class key rides (case-insensitive). Unknown/empty keys ride the
    /// captured <see cref="Bard"/> kit (= the byte-identity baseline; the host's "unresolvable keeps
    /// Bard + loud line" contract already guards the normal path).</summary>
    public static StarterGearKit ForClassKey(string? classKey) => classKey?.Trim().ToLowerInvariant() switch
    {
        "ranger" => Ranger,
        "bard" => Bard,
        "cleric" => Cleric,
        "fighter" => Fighter,
        "rogue" => Rogue,
        "summoner" => Summoner,
        "tank" => Tank,
        "mage" => Mage,
        _ => Bard,
    };
}
