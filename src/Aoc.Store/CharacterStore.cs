// EF Core + SQLite implementation of IEmulatorStore. Each operation opens a
// short-lived EmulatorDbContext from the shared options, so the repository is
// safe to register as a singleton and call concurrently from the XClient gRPC
// service, the handshake path and the 20 Hz replication tick.
using Microsoft.EntityFrameworkCore;
using System.Buffers.Binary;

namespace Aoc.Store
{
    public sealed class CharacterStore : IEmulatorStore
    {
        // EF Core DbContext options — shared across all short-lived context instances.
        private readonly DbContextOptions<EmulatorDbContext> _options;

        // Lock object protecting the Initialize method against double-init on concurrent threads.
        private readonly Lock _initLock = new();

        /// <summary>
        /// Creates a CharacterStore backed by the given SQLite connection string.
        /// Pooling is disabled automatically to prevent deadlocks during EnsureCreated + seed writes.
        /// </summary>
        /// <param name="connectionString">SQLite connection string (semicolon appended if omitted)</param>
        public CharacterStore(string connectionString)
        {
            string terminatedConnectionString = connectionString.Contains(";") ? connectionString : connectionString + ";Pooling=false";
            _options = new DbContextOptionsBuilder<EmulatorDbContext>().UseSqlite(terminatedConnectionString).Options;
        }

        /// <summary>
        /// Opens a new EmulatorDbContext with PRAGMA busy_timeout=10000 set per-connection,
        /// making writers wait 10 seconds instead of immediately failing with "database is locked".
        /// </summary>
        /// <returns>A new configured EmulatorDbContext instance</returns>
        private EmulatorDbContext Open()
        {
            EmulatorDbContext context = new EmulatorDbContext(_options);
            context.Database.ExecuteSqlRaw("PRAGMA busy_timeout = 10000;");
            return context;
        }

        /// <summary>
        /// Initializes the database schema (EnsureCreated) and seeds the default world.
        /// Guarded by a lock to prevent double-init when the singleton is resolved on multiple threads.
        /// </summary>
        public void Initialize()
        {
            lock (_initLock)
            {
                using EmulatorDbContext dbContext = Open();
                dbContext.Database.EnsureCreated();
                MigrateSchema(dbContext);

                // r129 realm-shape reconciliation (docs/plans/PLAN - Realm Environment
                // Watermark Review.md F2, LIVE-PROVEN 2026-12-14): the advertised WorldId
                // is the release-shaped RealmWorldId.Default — its "release" token makes
                // the client classify the realm as Production, so the NDA watermark is
                // never painted. Because the client echoes the advertised id back in
                // GetCharactersRequest and we filter Characters.WorldId ==
                // request.WorldId, the stored rows MUST match the advertised id or
                // character select empties (r127 one-site-consistency law). Re-key the
                // exact pair members (both tables) to Default on every start; any other
                // world id is left untouched.
                ReconcileRealmWorldId(dbContext, RealmWorldId.Default);

                if (dbContext.Worlds.Any()) { return; }

                dbContext.Worlds.Add(new World
                {
                    WorldId = RealmWorldId.Default,
                    DisplayName = "[EMU] Ashes of Mismanagement",
                    Available = true,
                });

                dbContext.SaveChanges();
            }
        }

        // Re-keys Characters.WorldId/Worlds.WorldId from the realm pair to `target`.
        // Only the exact pair members (RealmWorldId.Legacy / Default) are rewritten, so
        // unrelated worlds are untouched; idempotent; runs every Initialize.
        private static void ReconcileRealmWorldId(EmulatorDbContext context, string target)
        {
            string[] pair = { RealmWorldId.Legacy, RealmWorldId.Default };

            foreach (Character character in context.Characters.Where(x => pair.Contains(x.WorldId)).ToList())
            {
                if (character.WorldId != target) { character.WorldId = target; }
            }

            foreach (World world in context.Worlds.Where(x => pair.Contains(x.WorldId)).ToList())
            {
                if (world.WorldId != target) { world.WorldId = target; }
            }

            context.SaveChanges();
        }

        // ── Characters ──

        /// <summary>
        /// Upserts a character: inserts if not found by CharacterId, or updates existing fields
        /// (preserving the EF Core primary key and RawProfileBytes) if it already exists.
        /// </summary>
        /// <param name="character">The character data to insert or update</param>
        public void UpsertCharacter(Character character)
        {
            using EmulatorDbContext context = Open();
            Character? existing = context.Characters.FirstOrDefault(x => x.CharacterId == character.CharacterId);
            if (existing == null)
            {
                context.Characters.Add(character);
            }
            else
            {
                // Keep the EF Core primary key stable before copying values from the incoming character.
                character.Id = existing.Id;
                context.Entry(existing).CurrentValues.SetValues(character);
                existing.RawProfileBytes = character.RawProfileBytes;
            }
            context.SaveChanges();
        }

        /// <summary>
        /// Retrieves a single character by its CharacterId. Returns null if not found.
        /// </summary>
        /// <param name="characterId">The unique character ID</param>
        /// <returns>The Character, or null</returns>
        public Character? GetCharacter(string characterId)
        {
            using EmulatorDbContext context = Open();
            return context.Characters.FirstOrDefault(x => x.CharacterId == characterId);
        }

        /// <summary>
        /// Retrieves all characters in the store with no-tracking for read-only performance.
        /// </summary>
        /// <returns>A read-only list of all characters</returns>
        public IReadOnlyList<Character> GetAllCharacters()
        {
            using EmulatorDbContext context = Open();
            return context.Characters.AsNoTracking().ToList();
        }

        /// <summary>
        /// Retrieves all characters belonging to a specific world with no-tracking.
        /// </summary>
        /// <param name="worldId">The world ID to filter by</param>
        /// <returns>A read-only list of characters in the specified world</returns>
        public IReadOnlyList<Character> GetCharacters(string worldId)
        {
            using EmulatorDbContext context = Open();
            return context.Characters.AsNoTracking().Where(x => x.WorldId == worldId).ToList();
        }

        /// <summary>
        /// Returns true if the store contains at least one character.
        /// </summary>
        /// <returns>True if any characters exist</returns>
        public bool HasAnyCharacter()
        {
            using EmulatorDbContext context = Open();
            return context.Characters.Any();
        }

        /// <summary>
        /// Deletes a character by its CharacterId. Silently does nothing if not found.
        /// </summary>
        /// <param name="characterId">The unique character ID to delete</param>
        public void DeleteCharacter(string characterId)
        {
            using EmulatorDbContext context = Open();
            Character? character = context.Characters.FirstOrDefault(x => x.CharacterId == characterId);

            if (character == null) { return; }

            context.Characters.Remove(character);
            context.SaveChanges();
        }

        /// <summary>
        /// Counts the number of characters in a specific world.
        /// </summary>
        /// <param name="worldId">The world ID to count characters for</param>
        /// <returns>The character count for the specified world</returns>
        public int CountInWorld(string worldId)
        {
            using EmulatorDbContext context = Open();
            return context.Characters.Count(x => x.WorldId == worldId);
        }

        // ── Worlds ──

        /// <summary>
        /// Retrieves all worlds with no-tracking.
        /// </summary>
        /// <returns>A read-only list of all worlds</returns>
        public IReadOnlyList<World> GetWorlds()
        {
            using EmulatorDbContext dbContext = Open();
            return dbContext.Worlds.AsNoTracking().ToList();
        }

        /// <summary>
        /// Updates the character count on a world. Silently does nothing if the world is not found.
        /// </summary>
        /// <param name="worldId">The world ID to update</param>
        /// <param name="count">The new character count</param>
        public void SetWorldCharacterCount(string worldId, int count)
        {
            using EmulatorDbContext context = Open();
            World? world = context.Worlds.FirstOrDefault(x => x.WorldId == worldId);

            if (world == null) { return; }

            world.CharacterCount = count;
            context.SaveChanges();
        }

        // ── Selections ──

        /// <summary>
        /// Marks the character as played NOW (LastPlayedMs = the current Unix ms). Written
        /// when the player enters the world with the character - the timestamp drives the
        /// character-select preselect ordering (round 36: the Selections table replaced).
        /// </summary>
        /// <param name="characterId">The character that entered the world.</param>
        public void MarkPlayed(string characterId)
        {
            using EmulatorDbContext context = Open();
            Character? character = context.Characters.FirstOrDefault(c => c.CharacterId == characterId);
            if (character == null) { return; }
            character.LastPlayedMs = (ulong) DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            context.SaveChanges();
        }

        /// <summary>
        /// Retrieves the character with the latest LastPlayedMs (the most recently played),
        /// or null when no character has been played yet.
        /// </summary>
        /// <returns>The most recently played Character, or null.</returns>
        public Character? GetLatestPlayedCharacter()
        {
            using EmulatorDbContext context = Open();
            // The ulong comparison is not translatable by the SQLite EF provider - the
            // roster is a handful of rows, so filter/order in memory.
            return context.Characters.AsNoTracking().AsEnumerable().Where(c => c.LastPlayedMs > 0).MaxBy(c => c.LastPlayedMs); // 
        }

        /// <summary>
        /// Inserts the archetype lookup row (or updates its name). Keyed by the wire
        /// archetype id.
        /// </summary>
        public void UpsertArchetype(ulong archetypeId, string name)
        {
            using EmulatorDbContext context = Open();
            Archetype? row = context.Archetypes.FirstOrDefault(a => a.ArchetypeId == archetypeId);
            if (row == null)
            {
                context.Archetypes.Add(new Archetype { ArchetypeId = archetypeId, Name = name });
            }
            else
            {
                row.Name = name;
            }
            context.SaveChanges();
        }

        /// <summary>
        /// Inserts the race lookup row (or updates its name). Keyed by the wire race id.
        /// </summary>
        public void UpsertRace(ulong raceId, string name)
        {
            using EmulatorDbContext context = Open();
            Race? row = context.Races.FirstOrDefault(r => r.RaceId == raceId);
            if (row == null)
            {
                context.Races.Add(new Race { RaceId = raceId, Name = name });
            }
            else
            {
                row.Name = name;
            }
            context.SaveChanges();
        }

        /// <summary>
        /// Retrieves all archetype lookup rows (ordered by the wire id).
        /// </summary>
        public IReadOnlyList<Archetype> GetArchetypes()
        {
            using EmulatorDbContext context = Open();
            return context.Archetypes.AsNoTracking().OrderBy(a => a.ArchetypeId).ToList();
        }

        /// <summary>
        /// Retrieves all race lookup rows (ordered by the wire id).
        /// </summary>
        public IReadOnlyList<Race> GetRaces()
        {
            using EmulatorDbContext context = Open();
            return context.Races.AsNoTracking().OrderBy(r => r.RaceId).ToList();
        }

        // ── Abilities (round 121 - the generic ability catalog) ──

        /// <summary>
        /// Batch upsert of ability design rows keyed by RecordName (the host's one-shot
        /// import-abilities command re-imports SeedData/abilities.json on demand -
        /// idempotent; the whole table is a
        /// handful of thousand rows, so it is loaded once rather than IN-filtered).
        /// </summary>
        public void UpsertAbilities(IEnumerable<Ability> abilities)
        {
            List<Ability> incoming = abilities.ToList();
            if (incoming.Count == 0) { return; }
            using EmulatorDbContext context = Open();
            Dictionary<string, Ability> existing = context.Abilities.ToDictionary(a => a.RecordName);
            foreach (Ability ability in incoming)
            {
                if (existing.TryGetValue(ability.RecordName, out Ability? row))
                {
                    context.Entry(row).CurrentValues.SetValues(ability);
                }
                else
                {
                    context.Abilities.Add(ability);
                }
            }
            context.SaveChanges();
        }

        /// <summary>
        /// Retrieves all ability design rows (ordered by RecordName; no-tracking).
        /// </summary>
        public IReadOnlyList<Ability> GetAbilities()
        {
            using EmulatorDbContext context = Open();
            return context.Abilities.AsNoTracking().OrderBy(a => a.RecordName).ToList();
        }

    /// <summary>
    /// Brings an existing database file up to the current schema without EF migrations:
    /// adds Characters.LastPlayedMs when missing (round 36) and drops the retired
    /// Selections table. Idempotent; no-op on a fresh EnsureCreated database.
    /// </summary>
    private static void MigrateSchema(EmulatorDbContext context)
    {
        var connection = context.Database.GetDbConnection();
        bool opened = false;
        if (connection.State != System.Data.ConnectionState.Open)
        {
            connection.Open();
            opened = true;
        }
        try
        {
            bool hasLastPlayed = false;
            bool hasSelections = false;
            var characterColumns = new HashSet<string>();
            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table'";
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    string name = reader.GetString(0);
                    if (name == "Selections") { hasSelections = true; }
                }
            }
            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = "PRAGMA table_info(Characters)";
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    string col = reader.GetString(1);
                    characterColumns.Add(col);
                    if (col == "LastPlayedMs") { hasLastPlayed = true; }
                }
            }
            if (!hasLastPlayed)
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = "ALTER TABLE Characters ADD COLUMN LastPlayedMs INTEGER NOT NULL DEFAULT 0";
                cmd.ExecuteNonQuery();
            }

            // Round 37: the Archetypes/Races lookup tables. The legacy databases carry the
            // display names on the Characters rows (ClassName/RaceName) - seed the lookups
            // from them before dropping the columns; fresh databases get empty lookups
            // (the creation flow upserts as characters arrive).
            bool hasArchetypes = false;
            bool hasRaces = false;
            bool hasAbilities = false;
            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table'";
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    string name = reader.GetString(0);
                    if (name == "Archetypes") { hasArchetypes = true; }
                    if (name == "Races") { hasRaces = true; }
                    if (name == "Abilities") { hasAbilities = true; }
                }
            }
            if (!hasArchetypes)
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = "CREATE TABLE Archetypes (ArchetypeId INTEGER NOT NULL PRIMARY KEY, Name TEXT NOT NULL)";
                cmd.ExecuteNonQuery();
                if (characterColumns.Contains("ClassName"))
                {
                    using var seed = connection.CreateCommand();
                    seed.CommandText = "INSERT OR IGNORE INTO Archetypes (ArchetypeId, Name) SELECT DISTINCT ArchetypeId, ClassName FROM Characters WHERE ClassName IS NOT NULL AND ClassName != '' AND ArchetypeId > 0";
                    seed.ExecuteNonQuery();
                }
            }
            if (!hasRaces)
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = "CREATE TABLE Races (RaceId INTEGER NOT NULL PRIMARY KEY, Name TEXT NOT NULL)";
                cmd.ExecuteNonQuery();
                if (characterColumns.Contains("RaceName"))
                {
                    using var seed = connection.CreateCommand();
                    seed.CommandText = "INSERT OR IGNORE INTO Races (RaceId, Name) SELECT DISTINCT RaceId, RaceName FROM Characters WHERE RaceName IS NOT NULL AND RaceName != '' AND RaceId > 0";
                    seed.ExecuteNonQuery();
                }
            }

            // Round 121: the generic ability catalog table. Fresh databases get it from
            // EnsureCreated (DbSet + the unique DesignGuid index in OnModelCreating);
            // legacy databases get it here - the DDL mirrors what EnsureCreated generates
            // so EF reads both alike. Rows are seeded by the HOST at startup (the store
            // never reads the dbc/JSON - seeding is Aoc.Server's job, store DOX).
            if (!hasAbilities)
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = "CREATE TABLE Abilities (RecordName TEXT NOT NULL PRIMARY KEY, ClassKey TEXT NOT NULL, Name TEXT NOT NULL, DisplayName TEXT NULL, Description TEXT NULL, DesignGuid INTEGER NULL, CooldownExpr TEXT NULL, CooldownSeconds REAL NULL, DetailJson TEXT NOT NULL)";
                cmd.ExecuteNonQuery();
                using var idx = connection.CreateCommand();
                idx.CommandText = "CREATE UNIQUE INDEX IX_Abilities_DesignGuid ON Abilities (DesignGuid)";
                idx.ExecuteNonQuery();
            }

            // The gender bit: the legacy rows carry the truth in GenderName (the GenderId
            // column was never written); the fresh databases get the column from EnsureCreated.
            bool hasIsFemale = characterColumns.Contains("IsFemale");
            if (!hasIsFemale && characterColumns.Contains("GenderName"))
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = "ALTER TABLE Characters ADD COLUMN IsFemale INTEGER NOT NULL DEFAULT 0";
                cmd.ExecuteNonQuery();
                using var fill = connection.CreateCommand();
                fill.CommandText = "UPDATE Characters SET IsFemale = 1 WHERE GenderName = 'Female'";
                fill.ExecuteNonQuery();
            }

            // The retired columns (the SQLite DROP COLUMN needs 3.35+; the bundled provider qualifies).
            foreach (string retired in new[] { "ClassName", "RaceName", "GenderName", "GenderId" })
            {
                if (characterColumns.Contains(retired))
                {
                    using var cmd = connection.CreateCommand();
                    cmd.CommandText = "ALTER TABLE Characters DROP COLUMN " + retired;
                    cmd.ExecuteNonQuery();
                }
            }
            if (hasSelections)
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = "DROP TABLE IF EXISTS Selections";
                cmd.ExecuteNonQuery();
            }
        }
        finally
        {
            if (opened) { connection.Close(); }
        }
    }
    }
}