namespace Aoc.Services.XClient
{
    /// <summary>
    /// In-memory representation of a stored character. Used by read handlers and the
    /// Play lifecycle. Mirrors the persistent Aoc.Store.Character but with raw byte fields.
    /// </summary>
    public sealed class StoredCharacter
    {
        // Unique character ID (32-byte hex string).
        public string CharacterId = "";

        // Character display name.
        public string CharacterName = "";

        // World ID this character belongs to.
        public string WorldId = "";

        // Raw protobuf create info blob from the CreateCharacterRequest.
        public byte[] CreateInfoRaw = Array.Empty<byte>();

        // Creation timestamp in Unix milliseconds.
        public ulong CreatedAtMs;

        // Last time the player entered the world with this character (Unix ms; 0 = never).
        // Drives the character-select preselect ordering (round 36).
        public ulong LastPlayedMs;

        // Computed archetype ID (ArchetypeBase + class enum value).
        public ulong ArchetypeId;

        // Race ID extracted from CreateInfoRaw field 4.
        public ulong RaceId;

        // The game has exactly two genders; the wire encoding is 1 = male, 2 = female.
        public bool IsFemale;

        // Character level (default: 1).
        public uint Level = 1;

        // (round 37: the class/race/gender display names moved to the Archetypes/Races
        // lookup tables; the wire ids + the gender bit live here.)
    }
}
