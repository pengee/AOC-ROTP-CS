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

        // Archetype ID from the game's data tables.
        public ulong ArchetypeId { get; set; }

        // Race ID from the game's data tables.
        public ulong RaceId { get; set; }

        // Gender ID from the game's data tables.
        public ulong GenderId { get; set; }

        // Character level (defaults to 1).
        public uint Level { get; set; } = 1;

        // Human-readable class name (e.g., "Fighter").
        public string ClassName { get; set; } = "";

        // Human-readable race name (e.g., "Kaelar").
        public string RaceName { get; set; } = "";

        // Human-readable gender name (e.g., "Male").
        public string GenderName { get; set; } = "";

        // Creation timestamp in Unix milliseconds.
        public ulong CreatedAtMs { get; set; }

        // JSON-encoded character customization data.
        public string CustomizationJson { get; set; } = "";

        // Raw binary profile bytes — the serialized UE5 character data blob.
        public byte[]? RawProfileBytes { get; set; }
    }
}
