using Aoc.GameServer.Protocol.Emit;

namespace Aoc.GameServer.World;

/// <summary>
/// One row of the server-owned character-progression state: a design-map entry of the
/// <c>ULevelingComponent</c> maps delivered in the ch3 window-B root blob (the initial-write
/// form written by <see cref="MapEntryWriter"/>). Group A = <c>SkillPointFastMap</c>
/// (design table <c>Skill</c>, type id 297887639323616934) - the skill's OBJECT id keyed to
/// the points invested; group B = <c>SkillTreePurchasesFastMap</c> (design table
/// <c>SkillRank</c>, type id 4847957796014348780) - a purchased tree-node id keyed to its
/// per-node value (key-only = the owned flag). The type-id/prefix identity was confirmed
/// offline 2026-11-08 (G2.2): the dbc's inline reference form
/// <c>$#&lt;typeId&gt;:&lt;objectId&gt;$</c> (e.g. the <c>GetSkillPurchased(GetInstigator(),
/// $#297887639323616934:6064629885900499588$, $#4847957796014348780:...$)</c> guard) carries
/// the SAME 64 bits the wire prefix does.
/// </summary>
/// <param name="Group">The map group (A skill-points / B skill-rank purchase).</param>
/// <param name="DesignId">The design-object id key (the raw 64-bit id, dbc-side).</param>
/// <param name="Name">Human name from the design-data cache (documentation; never on the wire).</param>
/// <param name="Value">The value tail: A = the rank (u16); B = the per-node value (u32) or null (key-only).</param>
public readonly record struct ProgressionRow(DesignMapGroup Group, ulong DesignId, string Name, uint? Value);

/// <summary>
/// The per-archetype progression seed tables - server-owned STATE (the conversion program's
/// grammar-vs-state boundary: the fixture told us the SHAPE and the bard's decoded values;
/// this table is our data, and the live server edits it as characters progress).
/// The row order = the fixture's chain order (the maps are order-insensitive semantics-wise;
/// keeping the order preserves the bit-exact fixture projection for the conversion tests).
/// </summary>
public static class LevelingDesignMaps
{
    /// <summary>
    /// The bard progression decoded from the genuine window-B chain (G2.2, 2026-11-08;
    /// the full decode notes MOVED with the rows to <see cref="ArchetypeProfile.Bard"/>
    /// at r122 - including the G4 row-16 KEY-ONLY correction: the earlier "value
    /// 41366136" was the next block's header swallowed by the lookahead-less chain read,
    /// see <see cref="MapEntryWriter.ReadChain"/>). This property is the compatibility
    /// view; emission reads <see cref="ArchetypeProfile.Current"/> (B-pinned to Bard).
    /// </summary>
    public static IReadOnlyList<ProgressionRow> BardFixtureState => ArchetypeProfile.Bard.Progression;

    /// <summary>Project progression rows onto the wire entry chain (the emission source for
    /// the root-blob map nodes once the head framing + ordinal are pinned - G4).</summary>
    public static DesignMapEntry[] ToEntries(IReadOnlyList<ProgressionRow> rows)
    {
        var entries = new DesignMapEntry[rows.Count];
        for (int i = 0; i < rows.Count; i++)
        {
            ProgressionRow r = rows[i];
            entries[i] = new DesignMapEntry(r.DesignId, r.Group, r.Value);
        }
        return entries;
    }
}
