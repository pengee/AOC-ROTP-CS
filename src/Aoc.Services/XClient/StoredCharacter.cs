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

        // Computed archetype ID (ArchetypeBase + class enum value).
        public ulong ArchetypeId;

        // Race ID extracted from CreateInfoRaw field 4.
        public ulong RaceId;

        // Gender ID (1=Male, 2=Female).
        public ulong GenderId;

        // Character level (default: 1).
        public uint Level = 1;

        // Class name extracted from CreateInfoRaw JSON (e.g., "Tank", "Mage").
        public string ClassName = "";

        // Race name extracted from CreateInfoRaw JSON (e.g., "Kaelar", "Vellum").
        public string RaceName = "";

        // Gender name extracted from CreateInfoRaw JSON ("Male" or "Female").
        public string GenderName = "";
    }
}
