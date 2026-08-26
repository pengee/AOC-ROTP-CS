namespace Aoc.Store
{
    /// <summary>
    /// Persistent entity: a game world advertised by GetWorlds. Seeded with the
    /// default [EMU] Local Server so the XClient flow has something to return.
    /// </summary>
    public sealed class World
    {
        // EF Core primary key (not used in wire protocol).
        public int Id { get; set; }

        // Unique world ID (e.g., "aoc-emu-uswest0-local").
        public string WorldId { get; set; } = string.Empty;

        // Human-readable display name (e.g., "[EMU] Local Server").
        public string DisplayName { get; set; } = string.Empty;

        // Whether this world is available for players to select.
        public bool Available { get; set; }

        // Current fullness metric (server-specific).
        public int Fullness { get; set; }

        // Number of players in the queue for this world.
        public int QueueCount { get; set; }

        // Cached count of characters belonging to this world.
        public int CharacterCount { get; set; }
    }
}
