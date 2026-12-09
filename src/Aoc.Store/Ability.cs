namespace Aoc.Store
{
    /// <summary>
    /// One ABILITY DESIGN record of the generic catalog (round 121 - the Generic Ability
    /// Catalog program). Keyed by the CacheDB record name (e.g. "Bard_QuickWit") - the
    /// stable design key; the wire design guid is a RESOLVED CANDIDATE (null = unresolved,
    /// the extraction tool's honest state - see Debugging/dbc_export_abilities.py).
    /// Hot fields are typed for querying; the rest of the record (assets, $#refs$, the
    /// expression family, cooldown resolution kinds, guid candidates, offsets and the
    /// attribution labels the exporter emits) rides in DetailJson verbatim - the
    /// CustomizationJson precedent. Rows are seeded by the HOST from SeedData/abilities.json
    /// (the store never reads the dbc nor the JSON - seeding is Aoc.Server's job).
    /// The designGuid -> row link into Archetypes is declared-unenforced like every other
    /// lookup here; ClassKey is the design class name ('Bard'), NOT the wire archetype id.
    /// </summary>
    public sealed class Ability
    {
        // The CacheDB record name (the primary key): 'Bard_QuickWit'.
        public string RecordName { get; set; } = "";

        // The design class key from the record name ('Bard'); empty for the 'None_' rows.
        public string ClassKey { get; set; } = "";

        // The record tail after the class prefix ('QuickWit') - the design-side name.
        public string Name { get; set; } = "";

        // The localized display name matched from the dbc FText pools ('Quick Wit');
        // null when no pool entry matched.
        public string? DisplayName { get; set; }

        // The description template (the tooltip text with {token} refs); null when
        // unmatched. VERBATIM from the dbc - never rewritten.
        public string? Description { get; set; }

        // The resolved wire design guid (0x5429E58601CD0000 = Quick Wit); null = unresolved.
        // Unique when present (one wire id = one record).
        public ulong? DesignGuid { get; set; }

        // The primary expression text (the record's own payload when it is an expression);
        // null when the record carries no expression (or the payload was a chain artifact).
        public string? CooldownExpr { get; set; }

        // The hybrid cooldown resolution (round 121): the base value parsed from the
        // simple expression forms (const / SelectFloat false-branch). FIELD ATTRIBUTION
        // IS UNVERIFIED offline (the IDB schema dig is PLAN M5) - the wire knob
        // AOC_CH77_COOLDOWN_SECONDS stays authoritative until a live run arbitrates.
        public double? CooldownSeconds { get; set; }

        // The verbatim remainder of the artifact row (assets, refs, exprFamily,
        // cooldownKinds, guidCandidates, designGuidSource, offsets, attribution).
        public string DetailJson { get; set; } = "";
    }
}
