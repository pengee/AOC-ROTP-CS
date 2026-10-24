namespace Aoc.Store
{
    /// <summary>
    /// Persistent entity: a player character. Source of truth for the roster;
    /// the game server reads the selected character from here at spawn time.
    /// </summary>
    public sealed class Character
    {
        // EF Core primary key (not used in wire protocol).
        public int Id { get; set; }

        // Unique character ID — used as the lookup key across all services.
        public string CharacterId { get; set; } = "";

        // Display name of the character.
        public string Name { get; set; } = "";

        // World ID this character belongs to.
        public string WorldId { get; set; } = "";

        // The archetype reference: the wire archetype id into the Archetypes lookup table
        // (many-to-one; the display name lives on the lookup row - round 37).
        public ulong ArchetypeId { get; set; }

        // The race reference: the wire race id into the Races lookup table
        // (many-to-one; the display name lives on the lookup row - round 37).
        public ulong RaceId { get; set; }

        // The game has exactly two genders; the wire encoding is 1 = male, 2 = female.
        public bool IsFemale { get; set; }

        // Character level (defaults to 1).
        public uint Level { get; set; } = 1;

        // Creation timestamp in Unix milliseconds.
        public ulong CreatedAtMs { get; set; }

        // Last time the player entered the world with this character (Unix ms; 0 = never).
        // The character-select screen preselects the most-recently-played character and the
        // roster orders by this (round 36: the Selections table replaced by this column).
        public ulong LastPlayedMs { get; set; }

        // JSON-encoded character customization data.
        public string CustomizationJson { get; set; } = "";

        // Raw binary profile bytes — the serialized UE5 character data blob.
        public byte[]? RawProfileBytes { get; set; }
    }
}
