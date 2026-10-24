namespace Aoc.Store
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
