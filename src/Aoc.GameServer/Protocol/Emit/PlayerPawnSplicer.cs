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
        // The PC spawn bunch bytes (round 38: the PARTIAL-INITIAL open — the client's
        // begin-play path only fires when the open window closes with a partial-final).
        public byte[] PcSpawn = Array.Empty<byte>();

        // The PC open's partial-cont FINAL continuation (round 38, the genuine 954/955 form).
        public byte[] PcSpawnFinal = Array.Empty<byte>();
    
        // The Pawn spawn bunches (P6.4 run-2: TWO partial fragments — exports-only
        // partial-initial + content partial-final; the capture's own over-cap open shape).
        public List<byte[]> PawnSpawnBunches = new();
    
        // The PlayerState spawn bunch bytes (round 38: the partial-INITIAL open).
        public byte[] PlayerStateSpawn = Array.Empty<byte>();

        // The PlayerState open's partial-cont FINAL continuation (round 38).
        public byte[] PlayerStateFinal = Array.Empty<byte>();
    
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
        public List<byte[]> AllBunches() => [PcSpawn, PcSpawnFinal, ..PawnSpawnBunches, PlayerStateSpawn, PlayerStateFinal, Possession, NameUpdate];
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
        public static PlayerPawnSequence Assemble(PlayerNetGuidBlock block, SpawnProfile profile, bool includeAppearance = false, bool includePcInitChain = false, bool sendPcRootState = true)
        {
            // Optional V3 block dump for the synthetic PC spawn (no-op unless AOC_SPAWN_V3_DUMP).
            Action<V3BlockDumpRecord>? blockDump = V3BlockDump.Enabled ? V3BlockDump.WriteSpawn : null;

            // includePcInitChain (AOC_SEND_PC_INIT_CHAIN, 2026-10-12): append the genuine
            // open's GlobalGMCommands class chain to the export section + the [0][0]
            // instantiation block right after the root (the round-30/31 findings — the PC's
            // sub-object ecosystem is what our ch3 never sent).
            // sendPcRootState (AOC_SEND_PC_ROOT_STATE, 2026-10-12 Phase A): the root block
            // carries the genuine walk chain ([ord 19][PlayerState guid][ord 22][SpawnLocation]
            // [terminator]) instead of the empty changelist — the delivery of PC.PlayerState.
            byte[] pcPayload = PcV3BlockGenerator.Build(block.PlayerController, profile.ServerId, SpawnEmitters.RandomHash(block.PlayerController), profile, block, out int payloadBits, profile.IsGm || includePcInitChain, blockDump, sendPcRootState);
            byte[] pcBunch = PcV3BlockGenerator.BuildBunch(pcPayload, payloadBits, profile);

            // r47 (2026-10-24f): the BAKED-SEQ LAW — the bunch header's ChSequence is written
            // into the bytes at build time and the CLIENT reads THAT, not the route's seq. With
            // the r46 archetype warm-up occupying pc+2, the possession must bake pc+3 (a stale
            // pc+2 = the client drops the bunch as "outdated" — the r47 live proof: the
            // possession arrived carrying the warm-up's seq and the whole ch3 stream gapped).
            // The NameUpdate follows the same shift when it rides (AOC_SPAWN_MINIMAL).
            bool warmupRides = GameServerHost.GetCommandLineArg(CommandLineArgs.AOC_SEND_ARCHETYPE_WARMUP, true);
            int possSlot = warmupRides ? 3 : 2;

            return new PlayerPawnSequence
            {
                PcSpawn = pcBunch,
                PcSpawnFinal = PcV3BlockGenerator.BuildOpenFinalBunch(pcPayload, payloadBits, profile),
                PawnSpawnBunches = SpawnEmitters.BuildPawnSpawnFragments(block, profile, includeAppearance),
                PlayerStateSpawn = SpawnEmitters.BuildPlayerStateSpawn(block, profile),
                PlayerStateFinal = SpawnEmitters.BuildPlayerStateFinal(block, profile),
                NameUpdate = NameUpdateBunch.BuildBunchV2(profile.PcChannel, (ushort)((profile.PcChSequence + possSlot + 1) & 0x3FF), profile.CharacterName, 0x6A),

                // Possession (2026-08-28, round 38: after the open's partial window closes at
                // +1; r47: +3 when the warm-up rides — see the BAKED-SEQ LAW above): replicate
                // PC.Pawn (wire handle 90) with the pawn's 129-bit NetGUID on ch3.
                Possession = PossessionEmitter.Build(block, profile, (ushort)((profile.PcChSequence + possSlot) & 0x3FF)),
            };
        }
    }
}

