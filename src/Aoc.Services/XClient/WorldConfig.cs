namespace Aoc.Services.XClient
{
    /// <summary>
    /// Configuration for a game world advertised by GetWorlds and WorldStatusEvent.
    /// </summary>
    public sealed class WorldConfig
    {
        // Unique world ID (e.g., "aoc-emu-uswest1-local").
        public string WorldId { get; set; } = "aoc-emu-uswest1-local";

        // Display name shown in the client world list (e.g., "[EMU] Ashes of Mismanagement").
        public string WorldDisplayName { get; set; } = "[EMU] Ashes of Mismanagement";

        // Whether the world is available for players to enter.
        public bool Available { get; set; } = true;

        // Current fullness metric (0 = empty, higher = more populated).
        public int Fullness { get; set; }

        // High-order queue job count (used for display in the client world list).
        public int QueueJobCountHi { get; set; }

        // Current character count in this world.
        public int CharacterCount { get; set; }
    }
}