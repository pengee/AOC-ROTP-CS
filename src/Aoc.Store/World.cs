// Persistent entity: a game world advertised by GetWorlds. Seeded with the
// default [EMU] Local Server so the XClient flow has something to return.

namespace Aoc.Store;

public sealed class World
{
    public int Id { get; set; }
    public string WorldId { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public bool Available { get; set; }
    public int Fullness { get; set; }
    public int QueueCount { get; set; }
    public int CharacterCount { get; set; }
}
