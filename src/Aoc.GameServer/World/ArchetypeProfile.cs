// ROUND 122 (2026-12-08): the ARCHETYPE PROFILE - the data half of the archetype-driven
// emission program (docs/plans/PLAN - Archetype-Driven Emission.md).
//
// Everything per-character gameplay emission used to be Bard-hardcoded in three places:
// the action bar (ActionbarSlotTable.DefaultBardBar), the progression seed
// (LevelingDesignMaps.BardFixtureState) and the AbilityComponent KnownAbilities/group
// walk (ComponentChainEmitter.AbilityKnownDesignIds/AbilityGroupDesignIds). B moves the
// constants HERE verbatim (provenance docs travel with the data) and rewires the consumers
// to read ArchetypeProfile.Current - which in this round is ALWAYS Bard, so every emitted
// bit is unchanged (the 752-test bit-exact suite unmodified is the arbiter).
//
// The C track (gate AOC_ARCHETYPE_DRIVE, DEFAULT ON since r140) replaces Current's selection with
// catalog-derived profiles (World-guid law: the keyed-header law, r122 C1 - see
// docs/plans PLAN - Archetype-Driven Emission.md sec 3): 57/57 of the wire-proven bard
// KnownAbilities ids recover from CacheDB.dbc's keyed record headers, so non-Bard lists
// become derivable instead of hand-typed.
using Aoc.GameServer.Protocol.Emit;   // DesignMapGroup (MapEntryWriter)

namespace Aoc.GameServer.World;

/// <summary>
/// One archetype's emission state: the server-side design/progression DATA the spawn
/// route pushes (bar rows, progression rows, KnownAbilities walk lists). Immutable;
/// <see cref="Bard"/> is the wire-proven baseline, <see cref="Current"/> is the host-set
/// active profile (set once at startup before any session; emitters read it without
/// signature ripple - the repo's host-static idiom, cf. SharedWorldClock/EmissionProvenance).
/// </summary>
/// <param name="ClassKey">Catalog class key (Bard/Mage/...; matches Abilities.json classKey).</param>
/// <param name="BarSlots">The ClientReceiveActionbarSlotPayload rows (the r101 LOAD-BEARING push).</param>
/// <param name="Progression">The ULevelingComponent window-B seed rows.</param>
/// <param name="KnownAbilitiesIds">The KnownAbilities fast-array delta ids (walk Phase 1, ascending counts 1..N).</param>
/// <param name="GroupAbilityIds">The tagged-group design ids (walk Phase 2; group count = this + 1, the last group carries no id).</param>
/// <param name="GroupRootDesignId">Phase 2 keyed-walk root design id (v81b node 38).</param>
public sealed record ArchetypeProfile(
    string ClassKey,
    IReadOnlyList<ActionbarSlotRuntimeData> BarSlots,
    IReadOnlyList<ProgressionRow> Progression,
    IReadOnlyList<ulong> KnownAbilitiesIds,
    IReadOnlyList<ulong> GroupAbilityIds,
    ulong GroupRootDesignId)
// r122b: the former DeltaScalarGroupA/B byte pair (0x39/0x00) is GONE - the v81b trace + the
// Mage live run proved those bytes are the RAW u16 KNOWN COUNT (0x0039 = 57), derived from
// KnownAbilitiesIds.Count by the writer; a constant re-emission desynced the Mage counted walk.
{
    /// <summary>The wire-proven default character (the genuine fixture's bard). EVERY value
    /// here is transcribed from the capture-anchored constants that shipped r96-r102 - do
    /// not "tidy": the bit-exact tests (ChainWindowWalk/ActionbarLawForm/LevelingDesignMaps/
    /// AbilityBaseCharSwap + the ch19 82,444-bit window total) are the arbiter.</summary>
    public static ArchetypeProfile Bard { get; } = new(
        ClassKey: "Bard",
        BarSlots:
        [
            // (ActionbarSlotTable r102 notes, moved:) the rows are the BARD STARTING BAR as
            // server-side design data, semantically decoded from the capture oracle and
            // transcribed as data. e0 = the Quick Wit grant (design family 0x5429E586...,
            // rank id low bits 0x02DA0005 - the same skill the r49 milestone casts);
            // e1-e4 = bank-4 quick-slots with non-design ids (display payloads; the client
            // stores them verbatim - their id semantics are an open item, they resolve no
            // NetGUID and gate no subsystem).
            new(0, 0, 2, 0, 0x5429E58601CD0000UL, 0x5429E58602DA0005UL, 0, 0, 0, 0, 0, 0, 0, 0, 0),
            new(4, 1, 1, 0, 0x0000621F69885678UL, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
            new(4, 2, 1, 0, 0x5429E658A60B0054UL, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
            new(4, 4, 1, 0, 0x0000618D1B8C5678UL, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
            new(4, 3, 7, 0, 0x0000618D1B8C5678UL, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
        ],
        Progression:
        [
            // (LevelingDesignMaps G2.2/G4 notes, moved:) decoded from the genuine window-B
            // chain; row 16 (Destiny_Novice_Gathering_01) is KEY-ONLY (the earlier "value
            // 41366136" was the next block's header swallowed by the lookahead-less chain
            // read). The B32 values 2/3/4/5/6 ride with the survey-pylon rows = purchased-
            // rank counts (semantics OPEN; kept verbatim per the state model). Four B rows
            // are unnamed Weapon-tree binary nodes (no name record exists in the cache).
            new(DesignMapGroup.SkillRank16,        0x5429E4BFDB512A84UL, "Quick Wit",                     1),
            new(DesignMapGroup.SkillTreePurchase,  0x5429E58602DA0005UL, "(unnamed Weapon-tree node)",    2),
            new(DesignMapGroup.SkillRank16,        0x5429E481A3D50000UL, "Mining",                        1),
            new(DesignMapGroup.SkillTreePurchase,  0x5429E6E3FE3F0006UL, "Mining_SurveyPylon",            3),
            new(DesignMapGroup.SkillRank16,        0x5429E52D45880000UL, "Herbalism",                     1),
            new(DesignMapGroup.SkillTreePurchase,  0x5429E6E40069000FUL, "Herbalism_SurveyPylon",         4),
            new(DesignMapGroup.SkillRank16,        0x5429E52D459D0001UL, "Lumberjacking",                 1),
            new(DesignMapGroup.SkillTreePurchase,  0x5429E6E40020000CUL, "Lumberjacking_SurveyPylon",     5),
            new(DesignMapGroup.SkillRank16,        0x5429E52D46070002UL, "Hunting",                       3),
            new(DesignMapGroup.SkillTreePurchase,  0x5429E6E3FFD70009UL, "Hunting_SurveyPylon",           null),
            new(DesignMapGroup.SkillTreePurchase,  0x5429E7BD91E4000DUL, "(unnamed Weapon-tree node)",    null),
            new(DesignMapGroup.SkillTreePurchase,  0x5429E7EC03430007UL, "(unnamed Weapon-tree node)",    6),
            new(DesignMapGroup.SkillRank16,        0x5429E52D46130003UL, "Fishing",                       3),
            new(DesignMapGroup.SkillTreePurchase,  0x5429E5F1B0810003UL, "(unnamed Weapon-tree node)",    null),
            new(DesignMapGroup.SkillTreePurchase,  0x5429E6E3FD6C0003UL, "Fishing_SurveyPylon",           null),
            new(DesignMapGroup.SkillTreePurchase,  0x5429E8E6ACE5091AUL, "Destiny_Novice_Gathering_01",   null),
        ],
        // (ComponentChainEmitter P6-c increment 3e notes, moved:) the 57 KnownAbilities
        // design ids (v81b walk nodes 2/3; 0x5429E4xx-E8xx design family per the r53-E rule,
        // plus four 52-bit foreign-domain entries), re-encoded from the r96 v81b walk table +
        // fixture anchors. Phase 1 and Phase 2 differ only by the inserted
        // 0x5429E5C62C110001 and the leading root entry. r122 C1 pins: all 57 recover from
        // the dbc keyed-header law (57/57).
        KnownAbilitiesIds:
        [
            0x5429E733B9B90000UL,
            0x5429E58601CD0000UL,
            0x5429E6990F500004UL,
            0x5429E6A7E45C037CUL,
            0x5429E6A7E45F037EUL,
            0x5429E6A7E45A037BUL,
            0x5429E7BD8C8C0003UL,
            0x5429E7EBFB510002UL,
            0x5429E5A7EC910000UL,
            0x5429E6A7E45E037DUL,
            0x5429E8B6A2A00000UL,
            0x5429E688310D01C5UL,
            0x5429E8B03B1D0000UL,
            0x5429E8B03C200001UL,
            0x5429E8B03C730004UL,
            0x5429E8B03C5E0003UL,
            0x5429E8B03C3A0002UL,
            0x0000637E37615678UL,
            0x5429E4942B640026UL,
            0x5429E4942E3C002EUL,
            0x5429E49321DB05AEUL,
            0x5429E4931A9404D0UL,
            0x5429E4942D72002BUL,
            0x5429E4942C3B0027UL,
            0x5429E4942C8E0028UL,
            0x5429E4942DC8002DUL,
            0x5429E4942E830030UL,
            0x5429E4942D8C002CUL,
            0x5429E4942F7F0033UL,
            0x5429E4942C9E0029UL,
            0x5429E4931BCD0534UL,
            0x5429E4931C7D0543UL,
            0x5429E49321F005AFUL,
            0x5429E4942D5A002AUL,
            0x5429E49321C205ADUL,
            0x5429E492F3F4022AUL,
            0x5429E4942F620032UL,
            0x5429E493220605B0UL,
            0x5429E4942F430031UL,
            0x5429E4942E4E002FUL,
            0x000061718D465678UL,
            0x5429E49321A305ACUL,
            0x5429E4943693029CUL,
            0x5429E49C16950558UL,
            0x0000618D1B8C5678UL,
            0x0000621F69885678UL,
            0x5429E658A60B0054UL,
            0x5429E72369471BC7UL,
            0x5429E723696B1BC8UL,
            0x5429E72369841BC9UL,
            0x5429E72369971BCAUL,
            0x5429E7376714000DUL,
            0x5429E7376703000CUL,
            0x5429E83DAE730009UL,
            0x5429E83DAE83000AUL,
            0x5429E83DAE91000BUL,
            0x5429E8494C3B0154UL,
        ],
        // Phase 2: = KnownAbilitiesIds[1..] plus the inserted 0x5429E5C62C110001 (written
        // after 0x5429E688310D01C5; v81b nodes 39/40/41 re-encode).
        GroupAbilityIds:
        [
            0x5429E58601CD0000UL,
            0x5429E6990F500004UL,
            0x5429E6A7E45C037CUL,
            0x5429E6A7E45F037EUL,
            0x5429E6A7E45A037BUL,
            0x5429E7BD8C8C0003UL,
            0x5429E7EBFB510002UL,
            0x5429E5A7EC910000UL,
            0x5429E6A7E45E037DUL,
            0x5429E8B6A2A00000UL,
            0x5429E688310D01C5UL,
            0x5429E5C62C110001UL,
            0x5429E8B03B1D0000UL,
            0x5429E8B03C200001UL,
            0x5429E8B03C730004UL,
            0x5429E8B03C5E0003UL,
            0x5429E8B03C3A0002UL,
            0x0000637E37615678UL,
            0x5429E4942B640026UL,
            0x5429E4942E3C002EUL,
            0x5429E49321DB05AEUL,
            0x5429E4931A9404D0UL,
            0x5429E4942D72002BUL,
            0x5429E4942C3B0027UL,
            0x5429E4942C8E0028UL,
            0x5429E4942DC8002DUL,
            0x5429E4942E830030UL,
            0x5429E4942D8C002CUL,
            0x5429E4942F7F0033UL,
            0x5429E4942C9E0029UL,
            0x5429E4931BCD0534UL,
            0x5429E4931C7D0543UL,
            0x5429E49321F005AFUL,
            0x5429E4942D5A002AUL,
            0x5429E49321C205ADUL,
            0x5429E492F3F4022AUL,
            0x5429E4942F620032UL,
            0x5429E493220605B0UL,
            0x5429E4942F430031UL,
            0x5429E4942E4E002FUL,
            0x000061718D465678UL,
            0x5429E49321A305ACUL,
            0x5429E4943693029CUL,
            0x5429E49C16950558UL,
            0x0000618D1B8C5678UL,
            0x0000621F69885678UL,
            0x5429E658A60B0054UL,
            0x5429E72369471BC7UL,
            0x5429E723696B1BC8UL,
            0x5429E72369841BC9UL,
            0x5429E72369971BCAUL,
            0x5429E7376714000DUL,
            0x5429E7376703000CUL,
            0x5429E83DAE730009UL,
            0x5429E83DAE83000AUL,
            0x5429E83DAE91000BUL,
            0x5429E8494C3B0154UL,
        ],
        // (v81b node 38:) in the default bard state the keyed-walk root = KnownAbilities[0].
        GroupRootDesignId: 0x5429E733B9B90000UL);
        // (r122b:) the old "delta-header scalar 28 / NON-MINIMAL SIP" transcribed bytes were
        // proven to be the raw u16 known count (57) - derived from KnownAbilitiesIds.Count in
        // ComponentChainEmitter.WriteAbilityBlock, no longer stored here.

    /// <summary>The ACTIVE profile. B pins it to <see cref="Bard"/> (the host sets it once at
    /// startup; every bit stays identical to the pre-profile emitters). The C track selects
    /// catalog-derived profiles here behind AOC_ARCHETYPE_DRIVE (DEFAULT ON since r140; a Bard
    /// row still resolves to the pinned Bard profile = byte-identical).</summary>
    public static ArchetypeProfile Current { get; set; } = Bard;

    // ---- r122 C3: catalog-derived profiles (AOC_ARCHETYPE_DRIVE; DEFAULT ON since r140) --------
    //
    // WHY THE CATALOG CAN CARRY THIS (r122 C1 keyed-header law): the KnownAbilities ids are
    // DESIGN-PROVIDER keys, not NetGUIDs - the client resolves them from its own CacheDB.dbc
    // ABILITY map (the live walk read num=2130; the [TAG][99][0x43] shape isolates 2,113 here,
    // the 17-record gap unattributed). A guid recovered by the keyed law therefore needs NO
    // wire registration: the client's reader names the record locally. Non-Bard lists come from
    // keyed-resolved catalog rows
    // (currently Mage 42 / Tank 38 / Ranger 32 / Cleric 31 / Rogue 20 / Summoner 19 /
    // Fighter 19) plus the generic action core below.
    //
    // DOCUMENTED ASSUMPTIONS (arbitrated by live run 2, PLAN sec 6):
    //  1. GENERIC ACTION CORE = the wire-proven 57-entry bard KnownAbilities list MINUS the
    //     single Bard-specific row (Quick Wit) = 56 entries: Unstuck (root), the four Survey
    //     Pylons, Fishing/Sport Fishing/Pull Left/Right/Slow Reel/Ease Line, Rest, emotes,
    //     Hunting Bow/Trap, Assist Stance and the four foreign-domain ids. Life/emote actions
    //     are class-independent; "3. Hit 3" is a weapon-combat entry kept generic.
    //  2. GROUP STRUCTURE = same law as the bard capture: GroupAbilityIds = Known[1..] with
    //     GroupInsertId after 0x5429E688310D01C5 (the Hit-3 entry sits in the generic core),
    //     root = Unstuck, tail group carries no id.
    //  3. NON-BARD BAR ROWS ARE CURATED (r143 SUPERSEDES the r122 guess; r144 FIX-A): up to 9 DISTINCTIVE
    //     GRANTED abilities ride bank 0 as EActionbarUseType::ABILITY (use=1, SkillRankId 0 - the r122
    //     "use=2 design form" was an ENUM MISREAD; use=2 is the Skill form and renders only WITH a real
    //     rank grant, cf. Quick Wit), SEC24 template row order first for Ranger/Mage (the two
    //     classes whose SEC24 rows are real sets; the other six rows are byte-identical Mage
    //     copies), the class's keyed catalog grants ascending; tail = the four class-
    //     independent bank-4 quick-slots transcribed verbatim. Every AbilityId is a REAL
    //     granted row inside the profile's KnownAbilitiesIds - CONTENT authentic; slot ORDER
    //     has no ground truth (r141 census) and none is claimed. Law + evidence:
    //     ActionbarSlotTable.ComposeClassBar + Debugging/bar_per_class_r143.md.
    //  4. PROGRESSION STAYS THE BARD PLACEHOLDER for every profile: the window-B FFMap delta
    //     header (25/0/12/0/1) was live-proven ONLY with the bard chain, so a zero/short
    //     chain is an unproven wire shape (desync = fatal). The gathering rows are class-
    //     plausible; the Quick-Wit rank rows are harmless stored state (real design ids the
    //     client resolves but never bars). A per-archetype leveling seed needs its own
    //     program (delta-header semantics dig) - tracked in PLAN.
    //  5. STATS stay the fixture values (Str/Dex/Con/Int/Wis/Men from the r60 calibration) for
    //     EVERY profile - r143 CLOSED NEGATIVE (Debugging/stats_per_class_r143.md): the client
    //     cache's StartingStats tables (dbc anchors 289/290/291) carry no per-class numerics.
    //     The per-archetype swap point now EXISTS (World/StartingStatsKit, threaded like
    //     StarterGear below); only an authentic value table is missing - nothing is fabricated.

    /// <summary>Phase 2's inserted group id (after the Hit-3 entry; in the bard capture it is
    /// the ONLY group id absent from KnownAbilities).</summary>
    public const ulong GroupInsertId = 0x5429E5C62C110001UL;

    /// <summary>The keyed-walk root (Unstuck) - generic across archetypes (assumption 2).</summary>
    public const ulong GenericRootId = 0x5429E733B9B90000UL;

    /// <summary>The Quick Wit design id (the one Bard-specific row inside the wire 57).</summary>
    public const ulong BardQuickWitId = 0x5429E58601CD0000UL;

    // ── r139 D3.2 CLASS-DISPLAY LAW (2026-12-20) ────────────────────────────────────
    // The replicated CombatInfo.PrimaryClassId (walk handle 23, i64 - the ch19 wrapper
    // block-2 site, Ch19WrapperEmitter) is a DESIGN ROW KEY into the client's class-display
    // table: CacheDB.dbc section idx 43, typeHash 0x2B2122875FCEE9FA (the runbook's
    // "SEC44 CLASS TABLE", 16 rows = 8 display rows + 8 *Stage rows with no strings). The
    // row key rides each row's TAIL as a 6-byte LE design id and the keys climb
    // 0x...5678 -> 0x...567F in ECharacterClass order 1..8 (dbc dig:
    // Debugging/r139_class_sections.py + r139_class_verify_counts.py - each key sits
    // EXACTLY once in the class section and 5-6 times in the sec24 display-pair table; the
    // two off-pattern ids 0x62FF9F5E5679/0x620E5A965678 are inner row refs, 0 sec24 hits).
    // LIVE LABEL LAW: the in-world player-window class label reads exactly this row. The
    // captured constant below is the BARD row - the anchor: the genuine capture's Bard
    // boonthug rides it, and r129 ('Vek Bard' on the Mage roster) + the 2026-12-20
    // RenKaiMage boot ('Male Kaelar Bard' while PROFILE-AT-SPAWN class=Mage) prove the
    // label is WIRE-DRIVEN by it, superseding the r132 C1 'client-local' reading (full
    // record: Debugging/ord4_reader_runbook.md 'r139 CLASS-DISPLAY LAW').
    /// <summary>The Bard class-display row - the captured PrimaryClassId constant, the
    /// byte-identity anchor of every pre-r139 emission.</summary>
    public const ulong PrimaryClassRowBard = 0x000062CEC20F5679UL;

    private static readonly Dictionary<string, ulong> ClassDisplayRows = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Ranger"] = 0x000062CEC1ED5678UL,
        ["Bard"] = PrimaryClassRowBard,
        ["Cleric"] = 0x000062CEC23A567AUL,
        ["Fighter"] = 0x000062CEC256567BUL,
        ["Rogue"] = 0x000062CEC312567CUL,
        ["Summoner"] = 0x000062CEC3A3567DUL,
        ["Tank"] = 0x000062CEC4A1567EUL,
        ["Mage"] = 0x000062CEC52C567FUL,
    };

    /// <summary>The SEC44 class-display row key for a catalog class key (case-insensitive).
    /// Unknown/empty keys ride the Bard row (= the captured constant = pre-r139 behavior).</summary>
    public static ulong PrimaryClassRowFor(string? classKey) =>
        classKey is not null && ClassDisplayRows.TryGetValue(classKey, out ulong row) ? row : PrimaryClassRowBard;

    /// <summary>r139: the class-display row THIS profile replicates as CombatInfo's
    /// PrimaryClassId (the in-world class label's wire carrier). Default = the Bard row, so
    /// a profile built without it (the pinned Bard baseline, byte-identity oracles) emits
    /// the captured constant unchanged.</summary>
    public ulong PrimaryClassDesignId { get; init; } = PrimaryClassRowBard;

    /// <summary>r141: the fresh-character kit (worn Equipment rows + Backpack rows) THIS profile's
    /// storage windows ride. Default = <see cref="StarterGearKit.Bard"/>, which IS the captured
    /// <see cref="ItemStorageTable"/> fixture - a profile built without it (the pinned Bard
    /// baseline, byte-identity oracles) emits the captured rows unchanged. The per-class kits are
    /// discovered from the client's own starter-kit table (CacheDB.dbc sec 289 - evidence and the
    /// two curated exceptions in World/StarterGearKit + Debugging/gear_per_class_r141.md).</summary>
    public StarterGearKit StarterGear { get; init; } = StarterGearKit.Bard;

    /// <summary>r143: the six primary-stat starting values THIS profile's StatsComponent block
    /// rides (the H3 head ops, keyed by stat record id at emission). Default = <see
    /// cref="World.StartingStatsKit.Fixture"/>, which IS the captured Bard six - a profile built
    /// without it (the pinned Bard baseline, byte-identity oracles) emits the captured values
    /// unchanged. Catalog keys currently ALL ride the fixture: the r143 dig closed NEGATIVE on a
    /// per-class table in CacheDB.dbc (World/StartingStats.cs header + Debugging/stats_per_class_r143.md);
    /// the property is the swap point for a future authentic table.</summary>
    public StartingStatsKit StartingStats { get; init; } = StartingStatsKit.Fixture;

    /// <summary>Assumption 1: the class-independent 56-entry action core (the wire 57 minus
    /// Quick Wit, capture order preserved).</summary>
    public static IReadOnlyList<ulong> GenericActionCore { get; } =
        Bard.KnownAbilitiesIds.Where(id => id != BardQuickWitId).ToArray();

    /// <summary>r37-38 + r42 id-domain law: the WIRE archetype id = 17747 + the XClient
    /// Archetypes enum (Bard=0, Cleric=1, Fighter=2, Mage=3, Ranger=4, Rogue=5, Summoner=6,
    /// Tank=7). Unknown ids map to null (caller keeps the Bard baseline).</summary>
    public static string? ClassKeyForArchetype(ulong wireArchetypeId) => (wireArchetypeId - 17747UL) switch
    {
        0 => "Bard", 1 => "Cleric", 2 => "Fighter", 3 => "Mage", 4 => "Ranger",
        5 => "Rogue", 6 => "Summoner", 7 => "Tank", _ => null,
    };

    /// <summary>
    /// r122 C3: build the profile for <paramref name="classKey"/> from the ability catalog
    /// (the keyed-header wire guids imported from SeedData/abilities.json). Returns null for
    /// unknown/empty keys (host keeps Bard + warns). Bard itself always returns the pinned
    /// <see cref="Bard"/> profile. See the assumptions block above for what is law vs guess.
    /// </summary>
    public static ArchetypeProfile? FromCatalog(AbilityCatalog? catalog, string? classKey)
    {
        if (string.IsNullOrWhiteSpace(classKey)) { return null; }
        if (string.Equals(classKey, "Bard", StringComparison.OrdinalIgnoreCase)) { return Bard; }
        if (catalog is null || catalog.Count == 0) { return null; }
        IReadOnlyList<Store.Ability> classRows = catalog.GetByClassKey(classKey);
        var classIds = new List<ulong>();
        foreach (Store.Ability row in classRows)
        {
            if (row.DesignGuid is ulong g && !classIds.Contains(g)) { classIds.Add(g); }
        }
        if (classIds.Count == 0) { return null; }
        classIds.Sort();   // deterministic (store enumeration order must not reach the wire)

        var known = new List<ulong>(GenericActionCore);
        foreach (ulong g in classIds)
        {
            if (!known.Contains(g)) { known.Add(g); }
        }
        var groups = new List<ulong>(known.Count);
        foreach (ulong g in known.Skip(1))
        {
            groups.Add(g);
            if (g == 0x5429E688310D01C5UL) { groups.Add(GroupInsertId); }
        }
        // r143 CURATED bar (supersedes the r122 assumption-3 guess): up to 9 distinctive GRANTED
        // abilities on bank 0 (SEC24 template order for Ranger/Mage, ascending keyed catalog
        // grants elsewhere) + the four transcribed bank-4 quick-slots. Content = real grants,
        // every id inside 'known'; order curated, no layout claim. Debugging/bar_per_class_r143.md.
        IReadOnlyList<ActionbarSlotRuntimeData> bar = ActionbarSlotTable.ComposeClassBar(classKey, classIds);
        return new ArchetypeProfile(classKey, bar, Bard.Progression, known, groups,
            GenericRootId)    // r122b: known count derived (u16), not transcribed
        {
            // r139 D3.2: the profile's class rides the wire as the SEC44 display row - the
            // in-world class label follows it (the AOC_ARCHETYPE_DRIVE half of the identity).
            PrimaryClassDesignId = PrimaryClassRowFor(classKey),
            // r141: and as its sec289 STARTER KIT - the worn/bagged item rows the ch3 + ch19
            // storage windows mint (unknown keys ride the captured Bard kit, same contract).
            StarterGear = StarterGearKit.ForClassKey(classKey),
            // r143: and its STARTING STATS six (the StatsComponent H3 head values). ForClassKey is
            // the fixture for every key today - closed negative, see World/StartingStats.cs; the
            // threading is live so a discovered table swaps in with no emission change.
            StartingStats = StartingStatsKit.ForClassKey(classKey),
        };
    }

    /// <summary>Total generated AbilityComponent block size for THIS profile shape, via the
    /// r122 C2 geometry law (ComponentChainEmitter.KnownAbilityBlockBits). Bard (57,57):
    /// 147-bit header + 13,891-bit counted walk = 14,038 - the v81b capture anchor
    /// (all 235 count reads + 231 leaf positions verified; the formula equals the literal
    /// ComponentChainEmitter.AbilityBlockBits exactly, pinned by ArchetypeProfileTests).</summary>
    public int AbilityBlockBits => Protocol.Emit.ComponentChainEmitter.KnownAbilityBlockBits(
        KnownAbilitiesIds.Count, GroupAbilityIds.Count);
}
