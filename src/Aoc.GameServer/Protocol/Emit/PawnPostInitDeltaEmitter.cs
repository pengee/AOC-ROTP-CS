// ROUND 29 (2026-10-21d): the pawn channel's post-init deltas. The 2026-10-21 live run
// proved the action bar POPULATES from the ch3 storage/equipment push (one spell
// visible), but the spell press blocked CLIENT-LOCALLY - ServerSetHoverTargetGuid /
// ServerSetActiveTarget went out, NO activation RPC followed: the client's ability gate
// lacks the activation-ready runtime state. The genuine's pawn channel (ch19 in the
// fixture) sends exactly three plain deltas after our chSeq-983 tail (67b/5150b/1508b)
// which we never replayed - the 5150-bit one is the prime suspect for the granted-
// ability state. This emitter ships all three verbatim (NO remaps - no capture-family
// guids), as plain reliable bunches on ch19, after the ch3 post-init windows.
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

public static class PawnPostInitDeltaEmitter
{
    public const uint Channel = PawnPostInitDeltaProbe.Channel;

    /// <summary>Build the three deltas as plain reliable bunches on ch19, sequenced
    /// from <paramref name="baseSeq"/> (one chSeq per bunch), verbatim.
    /// <paramref name="generative"/> (r101, AOC_PAWN_DELTAS_GENERATIVE) OMITS all three -
    /// each is an omit-class stream (v81c live decode, Debugging/output/v81c_ch3_registry_tables.md):
    /// 984 = the ReliableClientMoveResponsePacked RPC (not the h12 NetDormancy the r29 note
    /// guessed; pre-r29 sessions ran without it); 985 = a BYTE-EXACT DUPLICATE of the
    /// ch19-tail chSeq-971 storage push (zero byte diff vs AppearanceChainTailProbe 971 -
    /// the genuine re-pushed the same empty ResourceStorage payload, and our 971 has been
    /// generative since r85, so the content already ships); 986 = ClientReceiveRequestedActiveWars +
    /// ClientReceiveOrgWarStats = per-session war display (the P4b sparse-omit law).
    /// Omission is chSeq-clean: pdSeq continues from the tail range and nothing downstream
    /// consumes the skipped numbers. The proof test pins the 985/971 duplicate.</summary>
    public static List<byte[]> Build(ushort baseSeq, bool generative = false)
    {
        if (generative)
        {
            return new List<byte[]>(0);   // r101: omit-class trio, see the doc comment
        }
        var bunches = new List<byte[]>(3);
        int offset = 0;
        for (int i = 0; i < PawnPostInitDeltaProbe.Bits.Length; i++)
        {
            int bits = PawnPostInitDeltaProbe.Bits[i];
            byte[] frag = new byte[(bits + 7) / 8];
            for (int b = 0; b < bits; b++)
            {
                if ((PawnPostInitDeltaProbe.Content[(offset + b) >> 3] >> ((offset + b) & 7) & 1) != 0)
                {
                    frag[b >> 3] |= (byte)(1 << (b & 7));
                }
            }
            bunches.Add(BuildPlainFragment((ushort)((baseSeq + i) & 0x3FF), frag, bits));
            offset += bits;
        }
        if (offset != PawnPostInitDeltaProbe.TotalBits)
        {
            throw new InvalidOperationException($"the deltas must cover the probe stream: {offset} != {PawnPostInitDeltaProbe.TotalBits}");
        }
        // G1c conversion target (CLOSED at r101 by omission - see Build's doc comment):
        // the replay path tags captured; the generative path ships zero bunches and tags none.
        EmissionProvenance.AddCaptured(EmissionProvenance.Regions.Ch19PawnDelta, PawnPostInitDeltaProbe.TotalBits);
        EmissionProvenance.AddGenerated(EmissionProvenance.Regions.Ch19PawnDelta, 3 * 46);
        return bunches;
    }

    /// <summary>A plain reliable bunch on the open ch19 (non-partial).</summary>
    private static byte[] BuildPlainFragment(ushort chSeq, byte[] frag, int bits)
    {
        EmitContext context = new()
        {
            Channel = Channel,
            ChSequence = chSeq,
            IsReliable = true,
            IsControl = false,
            BOpen = false,
            BClose = false,
            IsPartial = false,
            PartialInitial = false,
            PartialCustomExportsFinal = false,
            PartialFinal = false,
            ChNameIsHardcoded = true,
            ChNameENameIdx = 102, // Actor
            ExplicitHasPme = true,
            HasPmeValue = false,
            PackageMapExports = [],
        };

        Ue5BitWriter writer = new((bits + 7) / 8 + 64);
        ActorBuilder.WriteBunchHeader(writer, context, (uint)bits);
        for (int i = 0; i < bits; i++)
        {
            writer.WriteBit((frag[i >> 3] >> (i & 7)) & 1);
        }
        return writer.ToArray();
    }
}
