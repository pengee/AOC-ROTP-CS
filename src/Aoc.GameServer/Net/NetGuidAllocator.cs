// Port of protocol/net_guid_allocator.h — server-side dynamic NetGUID allocator.
// Stride-by-2 so ObjectId bit 0 stays 0 (bare-dynamic reference flag).

using System.Collections.Concurrent;

namespace Aoc.GameServer.Wire;

/// <summary>Per-player NetGUID block. Stride-by-2 keeps ObjectId bit 0 = 0.</summary>
public struct PlayerNetGuidBlock
{
    public ulong Base;
    public ulong PlayerController;
    public ulong Pawn;
    public ulong PlayerState;
    public ulong AbilityComponent;
    public ulong StatsComponent;
    public ulong AlignmentComponent;
    public ulong CombatComponent;
    public ulong BaseCharacterInfo;
    public ulong InteractInfo;

    public bool IsValid => Base != 0;
}

/// <summary>
/// Allocates per-player dynamic NetGUID blocks. STATIC GUIDs are shared (hardcoded
/// in actor builders); DYNAMIC GUIDs are allocated per-player so actors don't collide.
/// </summary>
public sealed class NetGuidAllocator
{
    /// <summary>Dynamic block base, clearly above any captured (low-thousands) NetGUID.</summary>
    public const ulong kDynamicBase = 0x01000000UL;

    /// <summary>GUIDs reserved per player.</summary>
    public const ulong kBlockSize = 256;

    private long _nextSlot;
    private readonly ConcurrentDictionary<string, PlayerNetGuidBlock> _playerToBlock = new();

    /// <summary>Allocate a fresh block for a newly-connected player.</summary>
    public PlayerNetGuidBlock AllocatePlayerBlock(string playerKey)
    {
        long slot = Interlocked.Increment(ref _nextSlot) - 1;
        ulong baseGuid = kDynamicBase + (ulong)slot * kBlockSize;

        var block = new PlayerNetGuidBlock
        {
            Base = baseGuid,
            PlayerController = baseGuid + 0,
            Pawn = baseGuid + 2,
            PlayerState = baseGuid + 4,
            AbilityComponent = baseGuid + 6,
            StatsComponent = baseGuid + 8,
            AlignmentComponent = baseGuid + 10,
            CombatComponent = baseGuid + 12,
            BaseCharacterInfo = baseGuid + 14,
            InteractInfo = baseGuid + 16,
        };

        _playerToBlock[playerKey] = block;
        return block;
    }

    public PlayerNetGuidBlock GetBlock(string playerKey) =>
        _playerToBlock.TryGetValue(playerKey, out var b) ? b : default;

    public void ReleasePlayerBlock(string playerKey) => _playerToBlock.TryRemove(playerKey, out _);

    public int LiveBlockCount => _playerToBlock.Count;
    public ulong TotalSlotsIssued => (ulong)Interlocked.Read(ref _nextSlot);
}
