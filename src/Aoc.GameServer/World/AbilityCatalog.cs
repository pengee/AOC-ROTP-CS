using Aoc.Store;

namespace Aoc.GameServer.World
{
    /// <summary>
    /// THE GENERIC ABILITY DESIGN CATALOG (round 121, docs/plans/PLAN - Generic Ability
    /// Catalog.md): the immutable in-memory snapshot of the store's Abilities table.
    /// Rows are the design records extracted from the client's CacheDB.dbc by
    /// Debugging/dbc_export_abilities.py (the JSON is the extraction artifact; SQLite is
    /// the runtime store; this snapshot is the ONLY read path the wire uses - nobody hits
    /// SQLite per cast). Grammar-vs-state (the standing boundary): this is STATE - the
    /// wire grammar (handles, bit widths, the prediction-offset math) stays in the
    /// emitters; every per-spell fact consumers ask for lives here, keyed by the wire
    /// design guid when the extraction resolved one.
    /// </summary>
    public sealed class AbilityCatalog
    {
        private readonly Dictionary<ulong, Ability> _byGuid;
        private readonly Dictionary<string, Ability> _byRecordName;
        private readonly Dictionary<string, List<Ability>> _byClassKey;

        /// <summary>Total rows in the snapshot.</summary>
        public int Count => _byRecordName.Count;

        /// <summary>Rows whose wire design guid was resolved by the extraction.</summary>
        public int ResolvedGuidCount { get; }

        /// <summary>Rows whose cooldown base value was resolved (hybrid: const or
        /// SelectFloat false-branch parsed; field attribution is PLAN M5 pending).</summary>
        public int CooldownResolvedCount { get; }

        private AbilityCatalog(
            Dictionary<string, Ability> byRecordName,
            Dictionary<ulong, Ability> byGuid,
            Dictionary<string, List<Ability>> byClassKey,
            int resolvedGuidCount,
            int cooldownResolvedCount)
        {
            _byRecordName = byRecordName;
            _byGuid = byGuid;
            _byClassKey = byClassKey;
            ResolvedGuidCount = resolvedGuidCount;
            CooldownResolvedCount = cooldownResolvedCount;
        }

        /// <summary>
        /// Builds the snapshot from the store (called once at host startup; the table is
        /// filled by the one-shot import-abilities command - AbilityCatalogImport, r121b).
        /// Safe on an empty table.
        /// </summary>
        public static AbilityCatalog FromStore(IEmulatorStore store)
        {
            IReadOnlyList<Ability> rows = store.GetAbilities();
            var byRecord = new Dictionary<string, Ability>(StringComparer.Ordinal);
            var byGuid = new Dictionary<ulong, Ability>();
            var byClass = new Dictionary<string, List<Ability>>(StringComparer.Ordinal);
            int resolvedGuid = 0, resolvedCooldown = 0;
            foreach (Ability row in rows)
            {
                if (string.IsNullOrEmpty(row.RecordName)) { continue; }
                byRecord[row.RecordName] = row;
                if (row.DesignGuid is ulong guid)
                {
                    byGuid[guid] = row;
                    resolvedGuid++;
                }
                if (row.CooldownSeconds is not null) { resolvedCooldown++; }
                string classKey = row.ClassKey ?? "";
                if (!byClass.TryGetValue(classKey, out List<Ability>? bucket))
                {
                    bucket = [];
                    byClass[classKey] = bucket;
                }
                bucket.Add(row);
            }
            return new AbilityCatalog(byRecord, byGuid, byClass, resolvedGuid, resolvedCooldown);
        }

        /// <summary>Row by wire design guid (the canonical id the cooldown/bar paths key on).</summary>
        public bool TryGetByDesignGuid(ulong designGuid, out Ability row)
            => _byGuid.TryGetValue(designGuid, out row!);

        /// <summary>Row by the CacheDB record name ('Bard_QuickWit');</summary>
        public Ability? GetByRecordName(string recordName)
            => _byRecordName.GetValueOrDefault(recordName);

        /// <summary>All rows of one design class key ('Bard'); empty when unknown.</summary>
        public IReadOnlyList<Ability> GetByClassKey(string classKey)
            => _byClassKey.GetValueOrDefault(classKey) ?? [];

        /// <summary>
        /// The hybrid cooldown lookup (round 121): the resolved base seconds for a design
        /// guid, or null when unresolved - callers fall back to their own knob/default.
        /// </summary>
        public double? GetCooldownSeconds(ulong designGuid)
            => _byGuid.TryGetValue(designGuid, out Ability? row) ? row.CooldownSeconds : null;

        /// <summary>
        /// Guid-resolved rows that carry a resolved cooldown base (round 121): the candidate
        /// EXTENDED bar-trigger set under AOC_CH77_COOLDOWN_FROM_CATALOG. Attribution caveat
        /// stands (PLAN M5): a resolved base means the record's primary expression parsed as
        /// a simple form, NOT a verified Cooldown field - the live run arbitrates.
        /// </summary>
        public IEnumerable<Ability> ResolvedCooldownRows =>
            _byGuid.Values.Where(a => a.DesignGuid is not null && a.CooldownSeconds is > 0);
    }
}
