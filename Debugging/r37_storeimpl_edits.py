# r37: the CharacterStore impls + the migration v2
import sys

p = r'src/Aoc.Store/CharacterStore.cs'
s = open(p, encoding='utf-8').read()
ok = []

# 6. the lookup impls (append after GetLatestPlayedCharacter's method close)
old = '''        public Character? GetLatestPlayedCharacter()
        {
            using EmulatorDbContext context = Open();
            // The ulong comparison is not translatable by the SQLite EF provider - the
            // roster is a handful of rows, so filter/order in memory.
            return context.Characters.AsNoTracking().AsEnumerable()
                .Where(c => c.LastPlayedMs > 0)
                .OrderByDescending(c => c.LastPlayedMs)
                .ThenByDescending(c => c.Id)
                .FirstOrDefault();
        }'''
new = '''        public Character? GetLatestPlayedCharacter()
        {
            using EmulatorDbContext context = Open();
            // The ulong comparison is not translatable by the SQLite EF provider - the
            // roster is a handful of rows, so filter/order in memory.
            return context.Characters.AsNoTracking().AsEnumerable()
                .Where(c => c.LastPlayedMs > 0)
                .OrderByDescending(c => c.LastPlayedMs)
                .ThenByDescending(c => c.Id)
                .FirstOrDefault();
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
        }'''
if old in s:
    s = s.replace(old, new); ok.append('6 impls')

# 7. the migration: the seeds from the legacy name columns + the IsFemale + the drops
old = '''            bool hasLastPlayed = false;
            bool hasSelections = false;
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
                    if (reader.GetString(1) == "LastPlayedMs") { hasLastPlayed = true; }
                }
            }
            if (!hasLastPlayed)
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = "ALTER TABLE Characters ADD COLUMN LastPlayedMs INTEGER NOT NULL DEFAULT 0";
                cmd.ExecuteNonQuery();
            }
            if (hasSelections)
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = "DROP TABLE IF EXISTS Selections";
                cmd.ExecuteNonQuery();
            }'''
new = '''            bool hasLastPlayed = false;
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
            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table'";
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    string name = reader.GetString(0);
                    if (name == "Archetypes") { hasArchetypes = true; }
                    if (name == "Races") { hasRaces = true; }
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
            }'''
if old in s:
    s = s.replace(old, new); ok.append('7 migration')
open(p, 'w', encoding='utf-8', newline='\n').write(s)

print('applied:', ok)
missing = [x for x in ['6 impls', '7 migration'] if x not in ok]
if missing:
    print('MISSING:', missing)
    sys.exit(1)
