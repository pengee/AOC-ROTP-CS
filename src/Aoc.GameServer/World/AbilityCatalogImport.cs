using System.Text.Json;
using Aoc.Store;

namespace Aoc.GameServer.World
{
    /// <summary>
    /// Imports the extraction artifact (SeedData/abilities.json, produced by
    /// Debugging/dbc_export_abilities.py from the client's CacheDB.dbc) into the store's
    /// Abilities table ON DEMAND (round 121b, user decision: a ONE-SHOT trigger, not boot
    /// behavior - `Aoc.Server import-abilities [path]` imports and EXITS without starting
    /// the server; re-run it after regenerating the artifact, the upsert is idempotent).
    /// The host owns seeding, per the store DOX; the server boot never imports - it only
    /// READS the table (the AbilityCatalog snapshot; an empty table = statics + knobs
    /// carry, with a one-line startup hint). The JSON is the artifact, SQLite is the
    /// runtime store and the AbilityCatalog snapshot is the read path. The JSON -> entity
    /// mapping lives here, next to the schema knowledge - the Python tool never touches
    /// the schema (the user decision r121: JSON hand-off, C#-owned schema).
    /// </summary>
    public static class AbilityCatalogImport
    {
        /// <summary>Outcome of one import pass (the [IMPORT] truth line + tests).</summary>
        public sealed record Result(bool Found, string ResolvedPath, int Imported, int GuidResolved, int CooldownResolved, int GuidConflictsDropped);

        /// <summary>The first-arg subcommand token that turns Aoc.Server into a one-shot
        /// importer (leading "--" also accepted). Optional second arg: the artifact path.</summary>
        public const string ImportCommandToken = "import-abilities";

        /// <summary>True when args[0] names the import subcommand (case-insensitive).</summary>
        public static bool IsImportCommand(string[]? args)
            => args is { Length: > 0 } &&
               (string.Equals(args[0], ImportCommandToken, StringComparison.OrdinalIgnoreCase)
                || string.Equals(args[0], "--" + ImportCommandToken, StringComparison.OrdinalIgnoreCase));

        /// <summary>The artifact path for import mode: positional args[1] when given, else
        /// the caller-supplied default (knob resolution lives in Program, above the store).</summary>
        public static string ImportPathFrom(string[]? args, string defaultPath)
            => args is { Length: > 1 } && !string.IsNullOrWhiteSpace(args[1]) ? args[1] : defaultPath;

        /// <summary>
        /// Runs the import. A missing/malformed artifact is NOT fatal: the store keeps
        /// whatever it had (the result reports Found=false; the catalog snapshot and the
        /// fallback knobs carry the day). Path resolution: absolute as given, else CWD,
        /// else AppContext.BaseDirectory (the resources convention).
        /// </summary>
        public static Result Run(IEmulatorStore store, string path)
        {
            string resolved = ResolvePath(path);
            if (resolved is null || !File.Exists(resolved))
            {
                return new Result(false, path, 0, 0, 0, 0);
            }
            store.Initialize(); // idempotent; the import must land on a migrated schema

            List<Ability> rows = [];
            using (JsonDocument doc = JsonDocument.Parse(File.ReadAllText(resolved)))
            {
                if (!doc.RootElement.TryGetProperty("abilities", out JsonElement arr)
                    || arr.ValueKind != JsonValueKind.Array)
                {
                    return new Result(false, resolved, 0, 0, 0, 0);
                }
                foreach (JsonElement row in arr.EnumerateArray())
                {
                    string recordName = GetString(row, "recordName");
                    if (string.IsNullOrEmpty(recordName)) { continue; }
                    rows.Add(new Ability
                    {
                        RecordName = recordName,
                        ClassKey = GetString(row, "classKey"),
                        Name = GetString(row, "name"),
                        DisplayName = GetStringOrNull(row, "displayName"),
                        Description = GetStringOrNull(row, "description"),
                        DesignGuid = ParseHexGuid(GetStringOrNull(row, "designGuid")),
                        CooldownExpr = GetStringOrNull(row, "expr"),
                        CooldownSeconds = GetDoubleOrNull(row, "cooldownSecondsBase"),
                        // The whole row verbatim (assets, $#refs$, the expr family, the
                        // cooldown kinds incl. the upgraded branch, guid candidates, the
                        // attribution labels) - the CustomizationJson precedent.
                        DetailJson = row.GetRawText(),
                    });
                }
            }

            // Defense at the trust boundary: two records resolving to ONE guid (the
            // sec000-window-first heuristic can collide) would violate the unique index
            // and abort the whole import - keep the first claimant, downgrade the rest.
            var claimed = new HashSet<ulong>();
            int conflicts = 0;
            foreach (Ability ability in rows)
            {
                if (ability.DesignGuid is ulong guid && !claimed.Add(guid))
                {
                    ability.DesignGuid = null;
                    conflicts++;
                }
            }

            store.UpsertAbilities(rows);
            int resolvedGuids = rows.Count(r => r.DesignGuid is not null);
            int cooldowns = rows.Count(r => r.CooldownSeconds is not null);
            return new Result(true, resolved, rows.Count, resolvedGuids, cooldowns, conflicts);
        }

        private static string? ResolvePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) { return null; }
            if (Path.IsPathRooted(path)) { return path; }
            if (File.Exists(path)) { return path; }
            string beside = Path.Combine(AppContext.BaseDirectory, path);
            return File.Exists(beside) ? beside : path;
        }

        private static string GetString(JsonElement row, string property)
            => GetStringOrNull(row, property) ?? "";

        private static string? GetStringOrNull(JsonElement row, string property)
            => row.TryGetProperty(property, out JsonElement value) && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;

        private static double? GetDoubleOrNull(JsonElement row, string property)
            => row.TryGetProperty(property, out JsonElement value) && value.ValueKind == JsonValueKind.Number
                ? value.GetDouble()
                : null;

        /// <summary>Accepts the artifact's "0x5429E58601CD0000" form (and plain hex).</summary>
        private static ulong? ParseHexGuid(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) { return null; }
            text = text.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? text[2..] : text;
            return ulong.TryParse(text, System.Globalization.NumberStyles.HexNumber,
                System.Globalization.CultureInfo.InvariantCulture, out ulong value) ? value : null;
        }
    }
}
