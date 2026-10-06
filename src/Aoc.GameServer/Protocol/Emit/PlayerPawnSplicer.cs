using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;

namespace Aoc.GameServer.Protocol.Emit
{
    /// <summary>
    /// Ordered sequence of spawn bunch payloads for one player: PC spawn, Pawn spawn, PlayerState spawn, Name update.
    /// Produced by PlayerPawnSplicer.Assemble() and consumed by NativeConnectSequencer.
    /// </summary>
    public sealed class PlayerPawnSequence
    {
        // The PC spawn bunch bytes.
        public byte[] PcSpawn = Array.Empty<byte>();
    
        // The Pawn spawn bunches (P6.4 run-2: TWO partial fragments — exports-only
        // partial-initial + content partial-final; the capture's own over-cap open shape).
        public List<byte[]> PawnSpawnBunches = new();
    
        // The PlayerState spawn bunch bytes.
        public byte[] PlayerStateSpawn = Array.Empty<byte>();
    
        // The Name-update bunch bytes.
        public byte[] NameUpdate = Array.Empty<byte>();
    
        // The Possession bunch bytes (PC.Pawn property change at wire handle 90, 129-bit NetGUID).
        public byte[] Possession = Array.Empty<byte>();

        /// <summary>
        /// Return all bunches in the correct spawn order. The Possession bunch (chSeq
        /// PcChSequence+1 = 955 on the PC channel) must be emitted BEFORE the Name-update
        /// bunch (chSeq PcChSequence+2 = 956 on the same channel) so the PC channel's
        /// reliable sequence stays strictly increasing (954 â†’ 955 â†’ 956). Sending them in
        /// the wrong order makes the client drop the out-of-order Possession bunch â€” which
        /// is what raises the HUD â€” so the player falls back to a level spawn at V(0).
        /// </summary>
        /// <returns>A list of byte arrays in spawn order.</returns>
        public List<byte[]> AllBunches() => [PcSpawn, ..PawnSpawnBunches, PlayerStateSpawn, Possession, NameUpdate];
    }

    /// <summary>
    /// Assembles the full Session G bootstrap sequence for one player using template-based
    /// generation: PC spawn, Pawn spawn, PlayerState spawn, Name-update bunch, and
    /// Possession bunch (via <c>Build</c> â€” aoc-intrepid field-loop encoding).
    /// Uses minted per-player NetGUIDs throughout.
    /// </summary>
    public static class PlayerPawnSplicer
    {
        /// <summary>
        /// Build the full Session G bootstrap sequence for one player using
        /// first-principles generation (no captured fixtures read at runtime):
        ///   - PC ActorOpen via <c>PcV3BlockGenerator</c> — genuine 7-block topology
        ///     (Blk0 CaravanLaunchNode, sub-objects, Blk5 root props, Blk7 terminator),
        ///     synthesized GUIDs + component-class exports.
        ///   - Pawn ActorOpen via <c>SpawnEmitters.BuildPawnSpawn</c> (PawnV3BlockGenerator).
        ///   - PlayerState ActorOpen via <c>SpawnEmitters.BuildPlayerStateSpawn</c>
        ///     (PlayerStateV3BlockGenerator — currently a placeholder stub, see P1).
        ///   - Possession via <c>PossessionEmitter.Build</c> (PC.Pawn property change at
        ///     wire handle 90 with the pawn's 129-bit NetGUID, on the PC channel).
        ///   - NameUpdate via <c>NameUpdateBunch.BuildBunchV2</c>.
        ///
        /// Returns the ordered bunches; callers frame each into a game packet via GamePacketBuilder.
        /// The live host (<c>NativeConnectSequencer</c>) calls this as the sole spawn path.
        /// </summary>
        public static PlayerPawnSequence Assemble(PlayerNetGuidBlock block, SpawnProfile profile, bool includeAppearance = false)
        {
            // Optional V3 block dump for the synthetic PC spawn (no-op unless AOC_SPAWN_V3_DUMP).
            Action<V3BlockDumpRecord>? blockDump = V3BlockDump.Enabled ? V3BlockDump.WriteSpawn : null;

            byte[] pcPayload = PcV3BlockGenerator.Build(block.PlayerController, profile.ServerId, SpawnEmitters.RandomHash(block.PlayerController), profile, block, out int payloadBits, profile.IsGm, blockDump);
            byte[] pcBunch = PcV3BlockGenerator.BuildBunch(pcPayload, payloadBits, profile);

            return new PlayerPawnSequence
            {
                PcSpawn = pcBunch,
                PawnSpawnBunches = SpawnEmitters.BuildPawnSpawnFragments(block, profile, includeAppearance),
                PlayerStateSpawn = SpawnEmitters.BuildPlayerStateSpawn(block, profile),
                NameUpdate = NameUpdateBunch.BuildBunchV2(profile.PcChannel, profile.PcChSequence + 2, profile.CharacterName, 0x6A),

                // Possession (2026-08-28): replicate PC.Pawn (wire handle 90) with the pawn's
                // 129-bit NetGUID on ch3. This is what makes the live client possess the pawn
                // (the retired ClientRestart-RPC model in PossessionBunch is wrong). Sent as a
                // delta bunch immediately after the PC actor-open (PcChSequence + 1).
                Possession = PossessionEmitter.Build(block, profile),
            };
        }
    }
}

