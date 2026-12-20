// r143 (2026-12-20): PER-CLASS STARTING STATS - the swap-point half of the StatsComponent block.
// This file carries the six primary-stat starting values as per-archetype DATA (the r139 class-row /
// r141 gear-kit idiom) so the emission reads ArchetypeProfile.StartingStats instead of baking the
// captured Bard constants into the op tables.
//
// THE CLOSED NEGATIVE (full census + evidence: Debugging/stats_per_class_r143.md, scripts
// Debugging/r143_stat_*.py): the per-class six values are NOT present in the client's design cache.
// CacheDB.dbc's OWN StartingStats tables - anchors 289/290/291 (th 0x135D2B042D06AC1F BASE 1 row,
// 0x7E8E3E7C3FF6A339 CLASS 8 rows, 0x479F50B7B04DE0D6 RACE 9 rows, record-store chain names
// "StartingStats_<decimal row id>" join them; 106058590475896 = 0x6075B09C5678) - carry design ids +
// string-pool refs (localized FText keys) and ZERO numeric payloads except the BASE row's six u32
// `10`s. File-wide sweeps negative: no u32/f32/f64 run of the fixture set in any permutation; every
// stat-id-bearing structure (anchor[2] stat defs, SEC133, anchors 263/302/306, the anchor[171]
// curve trap) carries container-CONSTANT parameters (67/273/413/1079 across all six stats), curve
// keyframes, or pool pointers - never per-stat differentiated sixes; the 24B typed-element law's
// value slot never exceeds 18 file-wide, and each CLASS design id occurs exactly once (no keyed
// bodies). The live server DOES send per-class sixes (the r60 Bard fixture was captured from real
// traffic) - they are server-side constants, not client design data. Consequence: ForClassKey below
// returns the fixture for EVERY class until an authentic source exists. NOTHING is fabricated: an
// unknown-vs-known class both ride the byte-identity baseline, exactly as every pre-r143 emission did.
//
// THE SWAP LAW (proven r90, pinned by StatsStreamEmitterTests): the six ride ONLY the H3 fast-array
// ops 0-5 (NetIds 2/4/6/8/10/12) of BaseCharacterStatOps, each op keyed by its u64 stat RECORD id:
//   STR 0x634D499C567C (f32 0x41F00000 = 30)  DEX 0x634D499C567A (0x41C00000 = 24)
//   CON 0x634D499C567B (0x41C00000 = 24)      INT 0x634D499C567F (0x41F00000 = 30)
//   WIS 0x634D499C567D (0x42700000 = 60)      MEN 0x634D499C567E (0x42100000 = 36)
// (anchor[2] definition rows confirm the names "Strength"/"Dexterity"/"Constitution" next to the
// 567C/567A/567B ids; INT/WIS/MEN keep the wire mnemonics.) Family NEIGHBOURS 0x634D49E35680/81,
// 0x634D4A1D5686... are OTHER stats - the substitution is keyed by the exact six ids only.
namespace Aoc.GameServer.World;

/// <summary>One archetype's six primary-stat starting values (wire f32s of the H3 head ops).
/// Immutable; <see cref="Fixture"/> is the captured-Bard baseline and currently the ONLY value
/// (closed negative above - no per-class source exists in client data). Threading this through
/// <c>StatsStreamEmitter</c> is the single swap point: when an authentic per-class table arrives
/// (server-side constants, a future client data dump, or validated external curation arbitrated
/// against the fixture), it drops into <see cref="ForClassKey"/> with no emission change.</summary>
public sealed record StartingStatsKit(string Name,
    float Strength, float Dexterity, float Constitution, float Intelligence, float Wisdom, float Mentality)
{
    // The six H3 op record ids (BaseCharacterStatOps.H3 ops 0-5, verified r90 + PerClassStatsTests).
    public const ulong StrRecord = 0x0000634D499C567CUL;
    public const ulong DexRecord = 0x0000634D499C567AUL;
    public const ulong ConRecord = 0x0000634D499C567BUL;
    public const ulong IntRecord = 0x0000634D499C567FUL;
    public const ulong WisRecord = 0x0000634D499C567DUL;
    public const ulong MenRecord = 0x0000634D499C567EUL;

    /// <summary>The wire baseline: the r60-calibrated captured Bard six (the genuine fixture's
    /// H3 head values 30/24/24/30/60/36 - byte-identity anchor of every pre-r143 emission;
    /// StatsStreamEmitterTests' 57,706-bit capture pin is the arbiter).</summary>
    public static StartingStatsKit Fixture { get; } = new("Fixture (r60 Bard calibration)",
        30f, 24f, 24f, 30f, 60f, 36f);

    /// <summary>The captured character's kit IS the fixture (identity alias, not a copy).</summary>
    public static StartingStatsKit Bard => Fixture;

    /// <summary>IEEE-754 f32 wire bits for one stat value.</summary>
    public static uint ToValueBits(float value) => unchecked((uint)BitConverter.SingleToInt32Bits(value));

    /// <summary>The substitution lookup: the wire bits THIS kit writes for a stat RECORD id.
    /// Returns false for every non-primary id (family neighbours must never be touched).</summary>
    public bool TryValueBits(ulong record, out uint valueBits)
    {
        switch (record)
        {
            case StrRecord: valueBits = ToValueBits(Strength); return true;
            case DexRecord: valueBits = ToValueBits(Dexterity); return true;
            case ConRecord: valueBits = ToValueBits(Constitution); return true;
            case IntRecord: valueBits = ToValueBits(Intelligence); return true;
            case WisRecord: valueBits = ToValueBits(Wisdom); return true;
            case MenRecord: valueBits = ToValueBits(Mentality); return true;
            default: valueBits = 0; return false;
        }
    }

    /// <summary>The kit a catalog class key rides (case-insensitive). CURRENTLY ALWAYS THE FIXTURE:
    /// the closed negative above proved the client cache carries no per-class six values, and no
    /// authenticated external source has been arbitrated against the fixture yet. Kept key-shaped
    /// so a discovered table becomes a one-line dictionary here (the r141 ForClassKey shape).</summary>
    public static StartingStatsKit ForClassKey(string? classKey) => Fixture;
}
