/// <summary>
/// Phase D — assembles the full PC + Pawn + PlayerState spawn sequence, the inline PackageMap export,
/// and the Name-update bunch into one ordered list of bunch payloads. RepLayout tails not yet reverse-engineered
/// are spliced in verbatim from the captured fixtures.
/// </summary>

using System.Collections.Generic;
using Aoc.GameServer.Wire;

namespace Aoc.GameServer.Protocol.Emit;

/// <summary>
/// Ordered sequence of spawn bunch payloads for one player: PC spawn, Pawn spawn, PlayerState spawn, Name update.
/// Produced by PlayerPawnSplicer.Assemble() and consumed by NativeConnectSequencer.
/// </summary>
public sealed class PlayerPawnSequence
{
    // The PC spawn bunch bytes.
    public byte[] PcSpawn = System.Array.Empty<byte>();
    // The Pawn spawn bunch bytes.
    public byte[] PawnSpawn = System.Array.Empty<byte>();
    // The PlayerState spawn bunch bytes.
    public byte[] PlayerStateSpawn = System.Array.Empty<byte>();
    // The Name-update bunch bytes.
    public byte[] NameUpdate = System.Array.Empty<byte>();
    // The Possession bunch bytes (ClientRestart RPC + CIC + PC.PlayerState link).
    public byte[] Possession = System.Array.Empty<byte>();

    /// <summary>
    /// Return all bunches in the correct spawn order. The Possession bunch (chSeq
    /// PcChSequence+1 = 955 on the PC channel) must be emitted BEFORE the Name-update
    /// bunch (chSeq PcChSequence+2 = 956 on the same channel) so the PC channel's
    /// reliable sequence stays strictly increasing (954 → 955 → 956). Sending them in
    /// the wrong order makes the client drop the out-of-order Possession bunch — which
    /// is what raises the HUD — so the player falls back to a level spawn at V(0).
    /// </summary>
    /// <returns>A list of byte arrays in spawn order.</returns>
    public List<byte[]> AllBunches()
        => new() { PcSpawn, PawnSpawn, PlayerStateSpawn, Possession, NameUpdate };
}

/// <summary>
/// Assembles the full Session G bootstrap sequence for one player: PC spawn (with substituted GUIDs),
/// Pawn spawn, PlayerState spawn, and Name-update bunch. Remaps captured NetGUIDs to per-player minted block.
/// </summary>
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
        // The captured PC tail references the CAPTURED session's dynamic NetGUIDs
        // (PC/Pawn/PlayerState, 103415xx range). Remap them to our per-player minted
        // block so PC.Pawn / PC.PlayerState point at the actors we actually open —
        // otherwise the client never possesses our pawn (no HUD) and falls back to a
        // level spawn that ignores our actor-open locations. Port of the C++
        // substitute_pc_tail_guids.py step that the verbatim splice omitted.
        byte[]? substPcTail = pcTailBits;
        if (pcTailBits != null && pcTailBitsCount > 0)
            substPcTail = SubstitutePcTailGuids(pcTailBits, pcTailBitsCount, block);
        seq.PcSpawn = SpawnEmitters.BuildPcSpawn(
            pcObj, profile.ServerId, SpawnEmitters.RndFor(pcObj), profile,
            substPcTail, pcTailBitsCount);

        // Pawn opens on the next channel, references the same ServerId.
        seq.PawnSpawn = SpawnEmitters.BuildPawnSpawn(block, profile, pawnTailBits, pawnTailBitsCount);

        // PlayerState follows.
        seq.PlayerStateSpawn = SpawnEmitters.BuildPlayerStateSpawn(block, profile, psTailBits, psTailBitsCount);

        // Name-update bunch on the PC channel (single-fragment delta).
        // TODO: V2 cmd_index is the observed 0x6A; live client acceptance TBD.
        // Name-update bunch on the PC channel (single-fragment delta). Sent AFTER
        // the possession bunch (chSeq 955) so a possible ContentBlockFail on this
        // V2 bunch cannot stall the reliable window and block possession (chSeq 956
        // vs the proven 955). The C++ proven config skips this entirely.
        seq.NameUpdate = NameUpdateBunch.BuildBunchV2(profile.PcChannel, profile.PcChSequence + 2, profile.CharacterName, 0x6A);

        // Possession bunch (ClientRestart RPC) — AOC requires this explicit RPC to
        // possess our pawn (raise HUD + use the pawn's actor-open location as spawn).
        seq.Possession = PossessionBunch.Build(profile, block);

        return seq;
    }

    /// <summary>
    /// Remap the captured session's dynamic NetGUIDs inside the PC RepLayout tail
    /// to our per-player minted block. FIntrepidNetworkGUID is a fixed 128-bit
    /// field (ObjLo, ObjHi, ServerId, Randomizer — 4× u32 LSB-first), so a
    /// bit-level overwrite is byte/bit-safe. Only ServerId==60 fields in the
    /// captured 103415xx range are touched; static archetype GUIDs are left alone.
    /// </summary>
    private static byte[] SubstitutePcTailGuids(byte[] tail, int bitCount, PlayerNetGuidBlock block)
    {
        var result = (byte[])tail.Clone();
        for (int off = 0; off + 128 <= bitCount; off++)
        {
            ulong obj = ReadU32Le(result, off) | ((ulong)ReadU32Le(result, off + 32) << 32);
            uint srv = ReadU32Le(result, off + 64);
            if (srv != 60) continue;
            if (obj < 10341500 || obj > 10341600) continue;

            ulong target = obj == 10341532 ? block.Pawn           // captured Pawn
                : obj == 10341528 ? block.PlayerState             // captured PlayerState
                : block.PlayerController;                         // captured PC (outer/subobject)
            uint targetRnd = SpawnEmitters.RndFor(target);
            WriteU32Le(result, off, (uint)(target & 0xFFFFFFFFUL));
            WriteU32Le(result, off + 32, (uint)(target >> 32));
            WriteU32Le(result, off + 64, 60);
            WriteU32Le(result, off + 96, targetRnd);
        }
        return result;
    }

    /// <summary>
    /// Read a 32-bit little-endian unsigned integer from the byte array at the given bit offset.
    /// </summary>
    /// <param name="b">The byte array.</param>
    /// <param name="bitOff">The starting bit offset (LSB-first).</param>
    /// <returns>The 32-bit value read from the array.</returns>
    private static uint ReadU32Le(byte[] b, int bitOff)
    {
        uint v = 0;
        for (int i = 0; i < 32; i++)
        {
            int bp = bitOff + i;
            if (((b[bp >> 3] >> (bp & 7)) & 1) != 0) v |= (uint)1 << i;
        }
        return v;
    }

    /// <summary>
    /// Write a 32-bit little-endian unsigned integer to the byte array at the given bit offset.
    /// </summary>
    /// <param name="b">The byte array to write to.</param>
    /// <param name="bitOff">The starting bit offset (LSB-first).</param>
    /// <param name="val">The 32-bit value to write.</param>
    private static void WriteU32Le(byte[] b, int bitOff, uint val)
    {
        for (int i = 0; i < 32; i++)
        {
            int bp = bitOff + i;
            if (((val >> i) & 1) != 0) b[bp >> 3] |= (byte)(1 << (bp & 7));
            else b[bp >> 3] &= (byte)~(1 << (bp & 7));
        }
    }
}
