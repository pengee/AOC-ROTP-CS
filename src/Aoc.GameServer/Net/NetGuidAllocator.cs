using System.Collections.Concurrent;

namespace Aoc.GameServer.Wire
{
    /// <summary>
    /// Per-player NetGUID block. Stride-by-2 keeps ObjectId bit 0 = 0 (bare-dynamic reference flag).
    /// Each player gets a unique 256-GUID block starting at kDynamicBase + slot * kBlockSize.
    /// </summary>
    public struct PlayerNetGuidBlock
    {
        // The base GUID for this player's block.
        public ulong Base;
    
        // PlayerController actor NetGUID.
        public ulong PlayerController;
    
        // Pawn actor NetGUID.
        public ulong Pawn;
    
        // PlayerState actor NetGUID.
        public ulong PlayerState;
    
        // AbilityComponent actor NetGUID.
        public ulong AbilityComponent;
    
        // StatsComponent actor NetGUID.
        public ulong StatsComponent;
    
        // AlignmentComponent actor NetGUID.
        public ulong AlignmentComponent;
    
        // CombatComponent actor NetGUID.
        public ulong CombatComponent;
    
        // BaseCharacterInfo actor NetGUID.
        public ulong BaseCharacterInfo;
    
        // InteractInfo actor NetGUID.
        public ulong InteractInfo;

        // CharacterAppearanceComponent sub-object NetGUID (stably-named 'Character Appearance'
        // sub-object of the pawn; F3 appearance block, see PawnV3BlockGenerator).
        public ulong Appearance;

        // r76 (P4a): the three item-storage containers (stably-named sub-objects of the pawn,
        // registered by AppearanceChainEmitter.Ch19StorageExports, addressed by the ch3
        // ClientReceiveStoragePayload windows - StoragePayloadEmitter).
        public ulong BackpackComponent;
        public ulong EquipmentComponent;
        public ulong QuestStorageComponent;

        // r111 (ch77 GAMEPLAY REPLY, G2-1): the design-actor family — the server-authoritative
        // gameplay entity of the genuine's channel 77 (design actor + its OWN six replicated
        // components). DISTINCT object set from the pawn's same-named sub-objects above: one
        // NetGUID resolves to one client object, so the ch77 actor's StatsComponent (the delta
        // target of the per-cast writes) needs its own ids. Owner + law: World/GameplayActorRegistry.cs.
        // Slots +26..+38 continue the stride-2 layout (+0..+24 live; block = 256 slots).
        public ulong GameplayActor;
        public ulong GameplayAlignmentComponent;
        public ulong GameplayInteractInfo;
        public ulong GameplayBaseCharacterInfo;
        public ulong GameplayCombatInfo;
        public ulong GameplayAbilityComponent;
        public ulong GameplayStatsComponent;

        // Check if this block has been allocated
        public bool IsValid => Base != 0;
    }

    /// <summary>
    /// Allocates per-player dynamic NetGUID blocks. STATIC GUIDs are shared (hardcoded in actor
    /// builders); DYNAMIC GUIDs are allocated per-player so actors don't collide. Stride-by-2
    /// keeps ObjectId bit 0 = 0 (bare-dynamic reference flag).
    /// </summary>
    public sealed class NetGuidAllocator
    {
        // Dynamic block base, clearly above any captured (low-thousands) NetGUID.
        public const ulong KDynamicBase = 0x01000000UL;

        // GUIDs reserved per player block.
        public const ulong KBlockSize = 256;

        // The next slot index (atomically incremented).
        private long _nextSlot;

        // Next slot for single-actor (NPC / world-object) dynamic GUIDs.
        private long _nextNpc;

        // Base for single dynamic actor GUIDs — distinct from the per-player block range
        // (KDynamicBase = 0x01000000) so they never collide.
        public const ulong KNpcBase = 0x03000000UL;
    
        // Mapping from player key to their NetGUID block.
        private readonly ConcurrentDictionary<string, PlayerNetGuidBlock> _playerToBlock = new();

        /// <summary>
        /// Allocate a fresh NetGUID block for a newly-connected player. Uses atomic increment
        /// to assign a unique slot, then builds the per-actor GUIDs with stride-by-2 offsets.
        /// </summary>
        /// <param name="playerKey">The unique player session key.</param>
        /// <returns>A PlayerNetGuidBlock with all actor GUIDs populated.</returns>
        public PlayerNetGuidBlock AllocatePlayerBlock(string playerKey)
        {
            long slot = Interlocked.Increment(ref _nextSlot) - 1;
            ulong baseGuid = KDynamicBase + (ulong)slot * KBlockSize;

            PlayerNetGuidBlock block = new PlayerNetGuidBlock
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
                Appearance = baseGuid + 18,
                BackpackComponent = baseGuid + 20,
                EquipmentComponent = baseGuid + 22,
                QuestStorageComponent = baseGuid + 24,
                GameplayActor = baseGuid + 26,
                GameplayAlignmentComponent = baseGuid + 28,
                GameplayInteractInfo = baseGuid + 30,
                GameplayBaseCharacterInfo = baseGuid + 32,
                GameplayCombatInfo = baseGuid + 34,
                GameplayAbilityComponent = baseGuid + 36,
                GameplayStatsComponent = baseGuid + 38,
            };

            _playerToBlock[playerKey] = block;
            return block;
        }

        /// <summary>
        /// Allocate a single dynamic NetGUID for a non-player actor (NPC / world object).
        /// Uses an even stride above <see cref="KNpcBase"/> so it never collides with player
        /// blocks or static GUIDs.
        /// </summary>
        public ulong AllocateNpcGuid()
        {
            long slot = Interlocked.Increment(ref _nextNpc) - 1;
            return KNpcBase + (ulong)slot * KBlockSize;
        }

        // Get the NetGUID block for a player. Returns default (uninitialized) if not found.
        public PlayerNetGuidBlock GetBlock(string playerKey) => _playerToBlock.TryGetValue(playerKey, out PlayerNetGuidBlock guidBlock) ? guidBlock : default;

        // Release a player's NetGUID block from the dictionary.
        public void ReleasePlayerBlock(string playerKey) => _playerToBlock.TryRemove(playerKey, out _);

        // Get the number of currently allocated player blocks.
        public int LiveBlockCount => _playerToBlock.Count;

        // Get the total number of slots issued since this allocator was created.
        public ulong TotalSlotsIssued => (ulong)Interlocked.Read(ref _nextSlot);
    }
}
