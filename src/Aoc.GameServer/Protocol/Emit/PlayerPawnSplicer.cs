using System.IO;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

/// <summary>
/// Resource names for captured spawn payloads used by the structural re-emitter.
/// </summary>
public static class CapturedSpawnResources
{
    public const string PcActorOpen = "captured_pc_spawn_reassembled.bin";
    public const string PawnActorOpen = "captured_pawn_actor_open.bin";
    public const string PossessionTail = "captured_pc_tail_bytes.bin";
}

/// <summary>
/// Ordered sequence of spawn bunch payloads for one player: PC spawn, Pawn spawn, PlayerState spawn, Name update.
/// Produced by PlayerPawnSplicer.Assemble() and consumed by NativeConnectSequencer.
/// </summary>
public sealed class PlayerPawnSequence
{
    // The PC spawn bunch bytes.
    public byte[] PcSpawn = Array.Empty<byte>();
    
    // The Pawn spawn bunch bytes.
    public byte[] PawnSpawn = Array.Empty<byte>();
    
    // The PlayerState spawn bunch bytes.
    public byte[] PlayerStateSpawn = Array.Empty<byte>();
    
    // The Name-update bunch bytes.
    public byte[] NameUpdate = Array.Empty<byte>();
    
    // The Possession bunch bytes (ClientRestart RPC + CIC + PC.PlayerState link).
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
    public List<byte[]> AllBunches() => [PcSpawn, PawnSpawn, PlayerStateSpawn, Possession, NameUpdate];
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
    /// first-principles generation:
    ///   - PC ActorOpen via <c>PcV3BlockGenerator</c> (16 V3 content blocks with
    ///     flat RepLayout properties for PlayerState/Pawn at handles 14/15)
    ///   - Pawn ActorOpen via <c>SpawnEmitters.BuildPawnSpawn</c>
    ///   - PlayerState ActorOpen via <c>SpawnEmitters.BuildPlayerStateSpawn</c>
    ///   - Possession via <c>PossessionBunch.Build</c> (ClientRestart RPC as
    ///     separate bunch on PC channel)
    ///   - NameUpdate via <c>NameUpdateBunch.BuildBunchV2</c>
    ///
    /// No captured fixtures are read at runtime â€” all bunches are fully synthetic.
    /// Returns the ordered bunches; callers frame each into a game packet via GamePacketBuilder.
    /// </summary>
    public static PlayerPawnSequence Assemble(PlayerNetGuidBlock block, SpawnProfile profile)
    {
        string? verbatimPath = Environment.GetCommandLineArgs().Any(c=> c =="SPAWN_REPLAY")
            ? Path.Combine(AppContext.BaseDirectory, "Resources", CapturedSpawnResources.PcActorOpen)
            : null;

        // Optional V3 block dump for the synthetic PC spawn (no-op unless AOC_SPAWN_V3_DUMP).
        Action<V3BlockDumpRecord>? blockDump = V3BlockDump.Enabled ? V3BlockDump.WriteSpawn : null;

        byte[] pcPayload = PcV3BlockGenerator.Build(block.PlayerController, profile.ServerId, SpawnEmitters.RndFor(block.PlayerController), profile, block, out int payloadBits, verbatimPath, blockDump);
        byte[] pcBunch = PcV3BlockGenerator.BuildBunch(pcPayload, payloadBits, profile);

        return new PlayerPawnSequence
        {
            PcSpawn = pcBunch,
            PawnSpawn = SpawnEmitters.BuildPawnSpawn(block, profile),
            PlayerStateSpawn = SpawnEmitters.BuildPlayerStateSpawn(block, profile),
            NameUpdate = NameUpdateBunch.BuildBunchV2(profile.PcChannel, profile.PcChSequence + 2, profile.CharacterName, 0x6A),
            Possession = PossessionBunch.Build(profile, block),
        };
    }

    /// <summary>
    /// Build the full Session G bootstrap sequence using captured payloads with
    /// structural V3 block re-emission. Loads the captured PC, Pawn, and possession
    /// tail binaries, substitutes per-session GUIDs, and builds actor-open bunches
    /// using our generated export+SNA + substituted V3 blocks.
    /// PlayerState and NameUpdate are fully generated (no captured tail needed).
    /// </summary>
    public static PlayerPawnSequence AssembleWithCapturedTail(
        string resourcesDir, PlayerNetGuidBlock block, SpawnProfile profile)
    {
        byte[] pcPayload = File.ReadAllBytes(Path.Combine(resourcesDir, CapturedSpawnResources.PcActorOpen));
        byte[] pawnPayload = File.ReadAllBytes(Path.Combine(resourcesDir, CapturedSpawnResources.PawnActorOpen));
        byte[] possessionTail = File.ReadAllBytes(Path.Combine(resourcesDir, CapturedSpawnResources.PossessionTail));

        return new PlayerPawnSequence
        {
            PcSpawn = SpawnEmitters.BuildPcSpawnFromCaptured(pcPayload, block, profile),
            PawnSpawn = SpawnEmitters.BuildPawnSpawnFromCaptured(pawnPayload, block, profile),
            PlayerStateSpawn = SpawnEmitters.BuildPlayerStateSpawn(block, profile),
            NameUpdate = NameUpdateBunch.BuildBunchV2(profile.PcChannel, profile.PcChSequence + 2, profile.CharacterName, 0x6A),
            Possession = PossessionBunch.BuildFromCaptured(possessionTail, block, profile),
        };
    }
}

