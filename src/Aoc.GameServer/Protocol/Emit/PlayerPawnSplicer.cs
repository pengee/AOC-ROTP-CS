// Phase D — assembles the full PC + Pawn + PlayerState spawn sequence, the
// inline PackageMap export, and the Name-update bunch into one ordered list of
// bunch payloads. RepLayout tails not yet reverse-engineered are spliced in
// verbatim from the captured fixtures.

using System.Collections.Generic;
using Aoc.GameServer.Wire;

namespace Aoc.GameServer.Protocol.Emit;

public sealed class PlayerPawnSequence
{
    public byte[] PcSpawn = System.Array.Empty<byte>();
    public byte[] PawnSpawn = System.Array.Empty<byte>();
    public byte[] PlayerStateSpawn = System.Array.Empty<byte>();
    public byte[] NameUpdate = System.Array.Empty<byte>();

    public List<byte[]> AllBunches()
        => new() { PcSpawn, PawnSpawn, PlayerStateSpawn, NameUpdate };
}

public static class PlayerPawnSplicer
{
    /// <summary>
    /// Build the full Session G bootstrap sequence for one player. The captured
    /// RepLayout tails (PC / Pawn / PlayerState) are spliced verbatim where the
    /// property stream is not yet understood. Returns the ordered bunches;
    /// callers frame each into a game packet via GamePacketBuilder.
    /// </summary>
    public static PlayerPawnSequence Assemble(
        PlayerNetGuidBlock block,
        SpawnProfile profile,
        byte[]? pcTailBits = null, int pcTailBitsCount = 0,
        byte[]? pawnTailBits = null, int pawnTailBitsCount = 0,
        byte[]? psTailBits = null, int psTailBitsCount = 0)
    {
        var seq = new PlayerPawnSequence();

        // PC spawns first on its own channel (opens the channel).
        ulong pcObj = block.PlayerController;
        seq.PcSpawn = SpawnEmitters.BuildPcSpawn(
            pcObj, profile.ServerId, SpawnEmitters.RndFor(pcObj), profile,
            pcTailBits, pcTailBitsCount);

        // Pawn opens on the next channel, references the same ServerId.
        seq.PawnSpawn = SpawnEmitters.BuildPawnSpawn(block, profile, pawnTailBits, pawnTailBitsCount);

        // PlayerState follows.
        seq.PlayerStateSpawn = SpawnEmitters.BuildPlayerStateSpawn(block, profile, psTailBits, psTailBitsCount);

        // Name-update bunch on the PC channel (single-fragment delta).
        // TODO: V2 cmd_index is the observed 0x6A; live client acceptance TBD.
        seq.NameUpdate = NameUpdateBunch.BuildBunchV2(profile.PcChannel, profile.PcChSequence + 1, profile.CharacterName, 0x6A);

        return seq;
    }
}
