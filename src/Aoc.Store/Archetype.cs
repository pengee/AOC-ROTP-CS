namespace Aoc.Store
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
