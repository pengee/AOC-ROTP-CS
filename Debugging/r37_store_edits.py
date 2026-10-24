# r37 (the user's directive): the lookup tables Archetypes/Races + the Characters slimming
import sys

ok = []

# 1. the Archetype entity
open(r'src/Aoc.Store/Archetype.cs', 'w', encoding='utf-8', newline='\n').write('''namespace Aoc.Store
{
    /// <summary>
    /// Lookup row for one playable archetype. The key = the WIRE archetype id
    /// (ArchetypeBase 17747 + the class enum value) the character proto carries, so the
    /// client-facing values never change; Name = the class display name (the round-37
    /// replacement for the Characters.ClassName column).
    /// </summary>
    public sealed class Archetype
    {
        // The wire archetype id (the primary key; the value the character proto encodes).
        public ulong ArchetypeId { get; set; }

        // The archetype display name (e.g., "Tank", "Bard").
        public string Name { get; set; } = "";
    }
}
''')
ok.append('1 archetype-entity')

# 2. the Race entity
open(r'src/Aoc.Store/Race.cs', 'w', encoding='utf-8', newline='\n').write('''namespace Aoc.Store
{
    /// <summary>
    /// Lookup row for one playable race. The key = the WIRE race id (the create-info's
    /// field 4 varint, 2 = the default), so the client-facing values never change;
    /// Name = the race display name (the round-37 replacement for Characters.RaceName).
    /// </summary>
    public sealed class Race
    {
        // The wire race id (the primary key; the value the character proto encodes).
        public ulong RaceId { get; set; }

        // The race display name (e.g., "Kaelar", "Vaelune").
        public string Name { get; set; } = "";
    }
}
''')
ok.append('2 race-entity')

# 3. the Character entity: the columns out, IsFemale in
p = r'src/Aoc.Store/Character.cs'
s = open(p, encoding='utf-8').read()
old = '''        // Archetype ID from the game's data tables.
        public ulong ArchetypeId { get; set; }

        // Race ID from the game's data tables.
        public ulong RaceId { get; set; }

        // Gender ID from the game's data tables.
        public ulong GenderId { get; set; }
'''
new = '''        // The archetype reference: the wire archetype id into the Archetypes lookup table
        // (many-to-one; the display name lives on the lookup row - round 37).
        public ulong ArchetypeId { get; set; }

        // The race reference: the wire race id into the Races lookup table
        // (many-to-one; the display name lives on the lookup row - round 37).
        public ulong RaceId { get; set; }

        // The game has exactly two genders; the wire encoding is 1 = male, 2 = female.
        public bool IsFemale { get; set; }
'''
assert old in s, 'character ids anchor'
s = s.replace(old, new)
old = '''        // Human-readable class name (e.g., "Fighter").
        public string ClassName { get; set; } = "";

        // Human-readable race name (e.g., "Kaelar").
        public string RaceName { get; set; } = "";

        // Human-readable gender name (e.g., "Male").
        public string GenderName { get; set; } = "";

'''
assert old in s, 'character names anchor'
s = s.replace(old, new)
open(p, 'w', encoding='utf-8', newline='\n').write(s)
ok.append('3 character-entity')

# 4. the DbContext: the lookups in
p = r'src/Aoc.Store/EmulatorDbContext.cs'
s = open(p, encoding='utf-8').read()
old = '''        // DbSet for World entities — available game worlds (seeded on Initialize).
        public DbSet<World> Worlds => Set<World>();'''
new = '''        // DbSet for World entities — available game worlds (seeded on Initialize).
        public DbSet<World> Worlds => Set<World>();

        // Lookup tables for the character references (round 37): the display names live
        // here, keyed by the wire ids the character proto encodes.
        public DbSet<Archetype> Archetypes => Set<Archetype>();
        public DbSet<Race> Races => Set<Race>();'''
assert old in s, 'dbcontext anchor'
s = s.replace(old, new)
open(p, 'w', encoding='utf-8', newline='\n').write(s)
ok.append('4 dbcontext')

# 5. IEmulatorStore: the lookup surface
p = r'src/Aoc.Store/IEmulatorStore.cs'
s = open(p, encoding='utf-8').read()
old = '''        /// <summary>
        /// Counts the number of characters in a specific world.
        /// </summary>
        /// <param name="worldId">The world ID to count characters for</param>
        /// <returns>The character count for the specified world</returns>
        int CountInWorld(string worldId);
        #endregion'''
new = '''        /// <summary>
        /// Counts the number of characters in a specific world.
        /// </summary>
        /// <param name="worldId">The world ID to count characters for</param>
        /// <returns>The character count for the specified world</returns>
        int CountInWorld(string worldId);

        /// <summary>
        /// Inserts the archetype lookup row (or updates its name) - called at character
        /// creation with the wire id + the class display name.
        /// </summary>
        void UpsertArchetype(ulong archetypeId, string name);

        /// <summary>
        /// Inserts the race lookup row (or updates its name) - called at character
        /// creation with the wire id + the race display name.
        /// </summary>
        void UpsertRace(ulong raceId, string name);

        /// <summary>
        /// Retrieves all archetype lookup rows.
        /// </summary>
        IReadOnlyList<Archetype> GetArchetypes();

        /// <summary>
        /// Retrieves all race lookup rows.
        /// </summary>
        IReadOnlyList<Race> GetRaces();
        #endregion'''
assert old in s, 'istore anchor'
s = s.replace(old, new)
open(p, 'w', encoding='utf-8', newline='\n').write(s)
ok.append('5 istore')

print('applied:', ok)
missing = [x for x in ['1 archetype-entity', '2 race-entity', '3 character-entity', '4 dbcontext', '5 istore'] if x not in ok]
if missing:
    print('MISSING:', missing)
    sys.exit(1)
