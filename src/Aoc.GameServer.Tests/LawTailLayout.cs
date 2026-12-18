using Aoc.GameServer.Protocol.Emit;

namespace Aoc.GameServer.Tests;

/// <summary>
/// The ch19 law-tail layout, derived from the storage-window law instead of hardcoded bunch indices.
/// The tail is [the generative storage windows][the 12-bunch component region]: W1 Backpack, W2 Equipment,
/// W3 QuestStorage (each = a sacrificial pInit head bunch + 7,616-bit conts, <see
/// cref="StoragePayloadEmitter.Ch19WindowSplit"/>) and the two-bunch 971 ResourceStorage push (a 0-bit
/// initial + the 5,150-bit body). Tests that walk "the component region" skip this prefix; hardcoding 12
/// silently re-meant the region when r133/r134 put the item records in W1/W2 (W1 3 -> 4, W2 4 -> 5).
/// </summary>
internal static class LawTailLayout
{
    /// <summary>Bunches the four ch19 storage windows occupy at the head of the tail (4 + 5 + 4 + 2).</summary>
    public static int StorageBunches { get; } =
        Enumerable.Range(0, 4).Sum(k => StoragePayloadEmitter.Ch19WindowSplit(k).Length);

    /// <summary>The component region that follows: the 972 pInit export head + 11 region bunches.</summary>
    public const int ComponentBunches = 12;

    /// <summary>A bard-shaped tail: the storage prefix + the 12-bunch component region.</summary>
    public static int TailBunches => StorageBunches + ComponentBunches;

    /// <summary>The first component-region bunch in a full chain (open bunches + the storage prefix).</summary>
    public static int FirstComponentBunch(int openBunches) => openBunches + StorageBunches;

    /// <summary>Merged bit total of that component region. Unchanged by the item program: the item records
    /// live entirely inside the storage prefix, which is exactly what the swap tests assert.</summary>
    public const long ComponentRegionBits = 82_444;
}
