// Persistent entity: a player character. Source of truth for the roster;
// the game server reads the selected character from here at spawn time.

namespace Aoc.Store;

public sealed class Character
{
    public int Id { get; set; }
    public string CharacterId { get; set; } = "";
    public string Name { get; set; } = "";
    public string WorldId { get; set; } = "";
    public ulong ArchetypeId { get; set; }
    public ulong RaceId { get; set; }
    public ulong GenderId { get; set; }
    public uint Level { get; set; } = 1;
    public string ClassName { get; set; } = "";
    public string RaceName { get; set; } = "";
    public string GenderName { get; set; } = "";
    public ulong CreatedAtMs { get; set; }
    public string CustomizationJson { get; set; } = "";
    public byte[]? RawProfileBytes { get; set; }
}
