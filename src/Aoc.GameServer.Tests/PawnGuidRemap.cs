using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;

namespace Aoc.GameServer.Tests;

/// <summary>
/// T2: value-based GUID remap of a raw capture fixture (capture → emulator GUIDs).
///
/// Deliberately INDEPENDENT of the emitter: substitutes full 128-bit GUID values by
/// scanning every bit offset of the raw bytes — it never re-serializes the stream. The
/// BitDiff gate is meaningful only because the emit path (PawnV3BlockGenerator, by
/// construction) and this substitution path (raw byte patch) share no code.
///
/// A 128-bit match at any offset is astronomically unlikely by chance, so value matching
/// is position-safe: multiple sites referencing the same GUID (e.g. the pawn self
/// reference in SNA + B2, and the twice-referenced +2 sub-object) all remap by value.
/// </summary>
public static class PawnGuidRemap
{
    /// <summary>Remap every occurrence of each <c>From</c> GUID (full 128-bit match) to <c>To</c>.</summary>
    public static byte[] Remap(byte[] capture, IReadOnlyList<(FIntrepidNetworkGUID From, FIntrepidNetworkGUID To)> map)
    {
        byte[] result = (byte[])capture.Clone();
        foreach ((FIntrepidNetworkGUID from, FIntrepidNetworkGUID _) in map)
        {
            int totalBits = capture.Length * 8;
            for (int pos = 0; pos + 128 <= totalBits; pos++)
            {
                if (!GuidEquals(capture, pos, from)) { continue; }
                
                FIntrepidNetworkGUID to = map.First(m => GuidEquals(capture, pos, m.From)).To;
                WriteGuid(result, pos, to);
            }
        }
        return result;
    }

    /// <summary>
    /// The ch78-session real GUID set: SNA actor {actor, srv, rnd} plus the eight
    /// sub-object GUIDs at stride-2 offsets (capture deltas +0/+2/+6/+8/+10/+12/+14/+16),
    /// mapped to a deterministic emulator PlayerNetGuidBlock by offset role.
    /// Randomizers are minted with SpawnEmitters.RndFor so the emit path (which uses the
    /// same minting) and the remapped capture agree bit-for-bit.
    /// </summary>
    public static List<(FIntrepidNetworkGUID From, FIntrepidNetworkGUID To)> BuildCh78Map(byte[] capture, PlayerNetGuidBlock block, uint emulatorServerId)
    {
        // Frame-independent actor location: the SNA archetype GUID (class constant
        // 0x6D5B8B6E7A3DDD97, srv=0, rnd=0) always sits 128 bits AFTER the actor GUID —
        // true in both the export-stripped frame (bit 128) and the full-bunch frame (2793+128).
        FIntrepidNetworkGUID actor = LocateActorByArchetype(capture);
        // Name-aligned mapping (per the export table, 2026-08-16): real pawn+6=Alignment,
        // +8=InteractInfo, +10=BaseCharacterInfo, +12=CombatInfo, +14=Ability, +16=Stats;
        // +0 = pawn self, +2 = unknown role (not exported).
        ulong[] realOffsets = [0, 2, 6, 8, 10, 12, 14, 16];
        ulong[] emulatorSlots =
        [
            block.Pawn, block.PlayerState,
            block.AlignmentComponent, block.InteractInfo, block.BaseCharacterInfo,
            block.CombatComponent, block.AbilityComponent, block.StatsComponent,
        ];

        List<(FIntrepidNetworkGUID, FIntrepidNetworkGUID)> map = [];
        
        for (int i = 0; i < realOffsets.Length; i++)
        {
            FIntrepidNetworkGUID from = new FIntrepidNetworkGUID
            {
                ObjectId = actor.ObjectId + realOffsets[i],
                ServerId = actor.ServerId,
                Randomizer = actor.Randomizer,
            };
            
            FIntrepidNetworkGUID to = new FIntrepidNetworkGUID
            {
                ObjectId = emulatorSlots[i],
                ServerId = emulatorServerId,
                Randomizer = SpawnEmitters.RndFor(emulatorSlots[i]),
            };
            
            map.Add((from, to));
        }
        
        return map;
    }

    private const ulong PawnArchetypeObj = 0x6D5B8B6E7A3DDD97UL;

    private static FIntrepidNetworkGUID LocateActorByArchetype(byte[] d)
    {
        int totalBits = d.Length * 8;
        for (int pos = 128; pos + 128 <= totalBits; pos++)
        {
            if (ReadBits(d, pos, 64) == PawnArchetypeObj
                && (uint)ReadBits(d, pos + 64, 32) == 0
                && (uint)ReadBits(d, pos + 96, 32) == 0)
            {
                return ReadGuid(d, pos - 128);
            }
        }
        throw new InvalidOperationException("pawn archetype GUID not found — not a pawn capture?");
    }

    private static bool GuidEquals(byte[] d, int pos, FIntrepidNetworkGUID g)
        => ReadBits(d, pos, 64) == g.ObjectId
        && (uint)ReadBits(d, pos + 64, 32) == g.ServerId
        && (uint)ReadBits(d, pos + 96, 32) == g.Randomizer;

    private static FIntrepidNetworkGUID ReadGuid(byte[] d, int pos) => new()
    {
        ObjectId = ReadBits(d, pos, 64),
        ServerId = (uint)ReadBits(d, pos + 64, 32),
        Randomizer = (uint)ReadBits(d, pos + 96, 32),
    };

    private static ulong ReadBits(byte[] d, int pos, int n)
    {
        ulong v = 0;
        for (int i = 0; i < n; i++)
        {
            if ((d[(pos + i) >> 3] >> ((pos + i) & 7) & 1) != 0)
            {
                v |= 1UL << i;
            }
        }
        return v;
    }

    private static void WriteGuid(byte[] d, int pos, FIntrepidNetworkGUID g)
    {
        WriteBits(d, pos, g.ObjectId, 64);
        WriteBits(d, pos + 64, g.ServerId, 32);
        WriteBits(d, pos + 96, g.Randomizer, 32);
    }

    private static void WriteBits(byte[] d, int pos, ulong value, int n)
    {
        for (int i = 0; i < n; i++)
        {
            int bit = (int)((value >> i) & 1);
            int p = pos + i;
            d[p >> 3] = (byte)((d[p >> 3] & ~(1 << (p & 7))) | (bit << (p & 7)));
        }
    }
}
