// ROUND 102 (2026-11-19): the server-side action bar - the data half of the r102
// LAW-FORM for ClientReceiveActionbarSlotPayload (ch3 PC channel; RPC handle 213,
// fn FName 119250 - both runtime-verified by v81c/v81d).
//
// THE v81d DECODE (trace run 2026-11-19, Debugging/v81d_parse_params.py, re-encode
// identity BIT-EXACT vs the capture): the client's own param deserializer narrated the
// wire value region as
//     [1b param has][u16 LE Num][Num x 495-bit FActionbarSlotRuntimeData][1b ReturnValue]
// and per element (fixed-width fields - constant widths across all elements):
//     BankIndex i32(32) | SlotIndex i32(32) | UseType enum(4) | Instigator enum(3) |
//     AbilityId i64(64) | SkillRankId i64(64) | PetCommandId i64(64) | ItemRecordId i64(64) |
//     FGuid 4x32 | Rarity enum(4) | Quality i32(32) | ComboButton enum(4)   = 495 bits
// (PetCommandId is NOT in the Dumper-7 struct dump - the 64-bit field between
// SkillRankId and ItemRecordId is wire-real; the client's EF550 cache reads it.)
//
// The BAR ROWS are server-side design data (the same standing as
// World/LevelingDesignMaps.cs): semantically decoded from the capture oracle,
// transcribed as data, written generatively. r122: the rows MOVED to
// World/ArchetypeProfile.cs (ArchetypeProfile.Bard.BarSlots) - this class keeps the
// wire law (widths + writer) and the DefaultBardBar compatibility view.
//
// THE LOAD-BEARING LAW (r101 batch 2026-11-18): omitting this push kills the spell bar
// (Quick Wit uncastable - the client's ServerSetActionbarSlotUseData uplinks wait for
// the echo). It is the ONLY registry-track RPC that is; the other 20 blocks stay
// sparse-omit. See docs/RUNBOOK-batch-r100.md + docs/RUNBOOK-trace-v81d.md.
namespace Aoc.GameServer.World;

using Aoc.Protocol.Wire;

/// <summary>One FActionbarSlotRuntimeData row (SDK GameSystemsPlugin_structs.hpp:12327
/// + the wire-real PetCommandId). Widths per field are fixed by the r102 law.</summary>
public readonly record struct ActionbarSlotRuntimeData(
    int BankIndex,
    int SlotIndex,
    int UseType,
    int Instigator,
    ulong AbilityId,
    ulong SkillRankId,
    ulong PetCommandId,
    ulong ItemRecordId,
    uint GuidA, uint GuidB, uint GuidC, uint GuidD,
    int Rarity,
    int Quality,
    int ComboButton);

public static class ActionbarSlotTable
{
    /// <summary>The narrated fixed widths (r102 law).</summary>
    public const int ElementBits = 32 + 32 + 4 + 3 + 64 + 64 + 64 + 64 + 32 * 4 + 4 + 32 + 4;   // 495

    /// <summary>has(1) + Num(u16) + rows + ReturnValue(1).</summary>
    public static int ValueBitsFor(int slotCount) => 1 + 16 + slotCount * ElementBits + 1;

    /// <summary>The default bard bar rows (r122: MOVED to <see cref="ArchetypeProfile.Bard"/>;
    /// this property is the compatibility view - e0 = the Quick Wit grant (AbilityId
    /// 0x5429E58601CD0000, SkillRankId 0x5429E58602DA0005; use=2 = the SKILL form WITH its real
    /// rank grant - the ONLY bank-0 row ever observed to RENDER an icon (r77/r102b/r119); r144:
    /// the r122 note calling this "the design-ability form" was an enum misread),
    /// e1-e4 = bank-4 quick-slots (use=1 / use=7 forms; ids ride verbatim - no NetGUID).</summary>
    public static IReadOnlyList<ActionbarSlotRuntimeData> DefaultBardBar => ArchetypeProfile.Bard.BarSlots;

    public static int DefaultValueBits => ValueBitsFor(DefaultBardBar.Count);   // 2493

    // ── r143 CURATED PER-CLASS BAR (2026-12-20) ─────────────────────────────────────────
    // Replaces the r122 assumption-3 GUESSED non-Bard bar (e0 = classIds[0] + the four quick-
    // slots). The r141 ground-truth census: NO bar-layout/preset/slot table exists anywhere in
    // the client data (bars are user-dragged per the in-game tooltip; "slot ORDER has no
    // ground truth") - but the per-class GRANTS are authentic, and TWO classes carry a real
    // distinctive set in the game's own class-template table: CacheDB.dbc anchor[24]
    // th 0x7B15E94E64DC37E7 (25 rows). r143 re-dump (Debugging/r143_bar_sec24.py G1/G2,
    // Debugging/bar_per_class_r143.md): the Ranger row (seg 0x668) holds 9 Ranger abilities and
    // the Mage template (segs 0x32c/0x14d8/0x187c) 8 named Mage abilities (+ one id unresolved
    // in BOTH the ABILITY design table and the catalog - EXCLUDED); the remaining six class rows
    // are BYTE-IDENTICAL copies of the Mage template, so those classes are sourced from their
    // catalog grants ONLY (sourcing them from SEC24 would put mage spells on a Tank bar).
    //
    // COMPOSITION LAW (r143 + r144 FIX-A): bank 0 slots 0..8 = up to DistinctiveSlotCap DISTINCTIVE
    // granted abilities as EActionbarUseType::ABILITY (use=1, SkillRankId 0). [r144: the r122 "design
    // form use=2" was an ENUM MISREAD - SDK EActionbarUseType is 1=Ability, 2=Skill; use=2 with an
    // ABILITY-table id + rank 0 resolves to NOTHING and is the common factor of EVERY zero-icon
    // observation (r122 B2-B4, r139-r143), while the only rows ever OBSERVED to render (Quick Wit,
    // r77/r102b/r119) rode use=2 + a REAL SkillRankId = the Skill form. The captured quick-slot rows
    // themselves ride use=1 - the enum-correct plain-Ability reference our ids fit. Display verdict =
    // the r144 boot card; Debugging/hotbar_empty_r144.md.] SEC24
    // stored row order first (the only order-BEARING authentic artifact - NOT a claimed layout,
    // the captured Bard bar itself ignores its own SEC24 row), the remainder of the class's
    // keyed catalog grants ascending; tail = the four bank-4 quick-slot rows transcribed
    // VERBATIM from the captured bar (class-independent display payloads - all three of their
    // ids sit in GenericActionCore). CAP 9 + 4 quick-slots = 13 rows = 6497 block bits, inside
    // the single-bunch budget (the genuine 7,616-bit fragment ceiling, the SE_EMSGSIZE lesson).
    // CONTENT is authentic (every AbilityId is a real granted row inside the profile's own
    // KnownAbilitiesIds - wire-proven resolvable, r139/r142); ORDER is curated, never claimed.
    // SEC43 trait refs are EXCLUDED BY TYPE: every one is a Skill-table object (anchor[271]
    // th 0x04224F3ACCDD26A6) and NEVER an ABILITY-table one (header 0, 2,130 rows) - a Skill id
    // is not a bar AbilityId (the Quick Wit triple proves the domains: Skill 0x5429E4BFDB512A84
    // vs AbilityId 0x5429E58601CD0000 vs SkillRankId 0x5429E58602DA0005). Type proof:
    // Debugging/r143_bar_sec24.py G3.

    /// <summary>The curated distinct-ability budget on bank 0 = the SEC24 template width (9).</summary>
    public const int DistinctiveSlotCap = 9;

    /// <summary>SEC24 class-template ability grants in STORED ROW ORDER (r143_bar_sec24.py G1).
    /// Ranger and Mage ONLY - the other six SEC24 class rows are byte-identical Mage copies.
    /// Names of the rows are sec161-lineage labels (UNVERIFIED, live name law r142); the ids'
    /// existence in the ABILITY design table + class attribution via the keyed-header law are
    /// wire-proven. The unnamed Mage ninth (0x5429E3D9148E0000) is absent: unresolvable.</summary>
    internal static readonly IReadOnlyDictionary<string, ulong[]> Sec24SignatureOrder =
        new Dictionary<string, ulong[]>(StringComparer.OrdinalIgnoreCase)
        {
            // Ranger row seg 0x668-0x878: AirStrike, Headshot, HuntOfTheBear, Barrage,
            // Disengage, Snipe, ThunderingShot, EnhanceArmament_Weight, RainingDeath.
            ["Ranger"] =
            [
                0x00006308DFAC567AUL, 0x5429E4BFC8C40000UL, 0x5429E48C65600516UL, 0x5429E4CAA9810030UL,
                0x5429E49DC1F3136BUL, 0x5429E532674E0000UL, 0x5429E4D3C4260F8FUL, 0x5429E4A8441887CFUL,
                0x5429E4DB7A9A0195UL,
            ],
            // Mage template seg 0x32c (== 0x14d8 == 0x187c): ArcaneVolley, BallLightning,
            // Fireball, Blizzard, Frostbolt, MagmaField, GlacialVortex, ChainLightning.
            ["Mage"] =
            [
                0x5429E3D8FABC0004UL, 0x5429E3FCDFF70000UL, 0x0000608AC39A5678UL, 0x5429E3D8F8DA0003UL,
                0x5429E3D7E44E0000UL, 0x5429E40078EB0000UL, 0x5429E400BFD10000UL, 0x5429E3D8EC3E0001UL,
            ],
        };

    /// <summary>THE r143 CURATED BAR (see the law block above). <paramref name="classGrantIds"/>
    /// = the class's keyed catalog grants (ascending, deduped - the FromCatalog contract).
    /// Every emitted AbilityId is a member of that list (SEC24 ids that are NOT granted are
    /// skipped, never fabricated onto the bar). Never called for Bard - the pinned fixture bar
    /// short-circuits in <see cref="ArchetypeProfile.FromCatalog"/>.</summary>
    public static IReadOnlyList<ActionbarSlotRuntimeData> ComposeClassBar(
        string classKey, IReadOnlyList<ulong> classGrantIds)
    {
        var granted = new HashSet<ulong>(classGrantIds);
        var distinctive = new List<ulong>(DistinctiveSlotCap);
        if (Sec24SignatureOrder.TryGetValue(classKey, out ulong[]? signature))
        {
            foreach (ulong id in signature)
            {
                if (granted.Contains(id)) { distinctive.Add(id); }   // dedup: ids are unique here
            }
        }
        foreach (ulong id in classGrantIds)   // ascending fill to the cap (deterministic)
        {
            if (distinctive.Count >= DistinctiveSlotCap) { break; }
            if (!distinctive.Contains(id)) { distinctive.Add(id); }
        }
        var rows = new List<ActionbarSlotRuntimeData>(distinctive.Count + 4);
        for (int i = 0; i < distinctive.Count; i++)
        {
            rows.Add(new ActionbarSlotRuntimeData(0, i, 1, 0, distinctive[i], 0, 0, 0, 0, 0, 0, 0, 0, 0, 0));   // r144 FIX-A: use=1 Ability
        }
        rows.AddRange(ArchetypeProfile.Bard.BarSlots.Skip(1));   // the four bank-4 quick-slots
        return rows;
    }

    /// <summary>Writes the RPC value region exactly as the client reads it (r101b law):
    /// [has=1][u16 Num][rows x 495][ReturnValue=0].</summary>
    public static void WriteValue(Ue5BitWriter w, IReadOnlyList<ActionbarSlotRuntimeData>? slots = null)
    {
        slots ??= ArchetypeProfile.Current.BarSlots;   // r122: the active profile (B-pinned to Bard)
        w.WriteBit(1);                          // the TArray param presence bit
        w.WriteBits((ulong)slots.Count, 16);    // raw u16 LE count (narrated: 16 bits for Num=5)
        foreach (ActionbarSlotRuntimeData s in slots)
        {
            WriteSlot(w, in s);
        }
        w.WriteBit(0);                          // the RPC ReturnValue bit (bool - 0 in the capture)
    }

    public static void WriteSlot(Ue5BitWriter w, in ActionbarSlotRuntimeData s)
    {
        w.WriteBits((ulong)s.BankIndex, 32);
        w.WriteBits((ulong)s.SlotIndex, 32);
        w.WriteBits((ulong)s.UseType, 4);
        w.WriteBits((ulong)s.Instigator, 3);
        w.WriteUInt64(s.AbilityId);
        w.WriteUInt64(s.SkillRankId);
        w.WriteUInt64(s.PetCommandId);
        w.WriteUInt64(s.ItemRecordId);
        w.WriteUInt32(s.GuidA);
        w.WriteUInt32(s.GuidB);
        w.WriteUInt32(s.GuidC);
        w.WriteUInt32(s.GuidD);
        w.WriteBits((ulong)s.Rarity, 4);
        w.WriteBits((ulong)s.Quality, 32);
        w.WriteBits((ulong)s.ComboButton, 4);
    }
}
