// ROUND 29 (2026-10-21d) -> r101 OMIT -> G5 (2026-11-21): the pawn channel's post-init deltas are
// the SPARSE-OMIT trio, and the captured replay is DELETED (the bytes live only in the test oracle
// Oracle/PawnPostInitDeltaProbe.cs now). The v81c live decode (Debugging/output/v81c_ch3_registry_tables.md)
// proved each of the three is omit-class: 984 = the ReliableClientMoveResponsePacked RPC (pre-r29
// sessions ran without it), 985 = a BYTE-EXACT DUPLICATE of the ch19-tail chSeq-971 storage push
// (that content has been generative since r85; the duplicate proof rides the oracle test), and
// 986 = ClientReceiveRequestedActiveWars + ClientReceiveOrgWarStats = per-session war display
// (the P4b sparse-omit law). Omission is chSeq-clean: pdSeq continues from the tail range.
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

public static class PawnPostInitDeltaEmitter
{
    /// <summary>The pawn channel (the fixture's ch19).</summary>
    public const uint Channel = 19;

    /// <summary>The post-init delta track: the 984/985 deltas stay sparse-omitted (the r101
    /// law, unconditional at G5). r108 (AOC_WORLD_STATE_FIDELITY, default OFF): when
    /// <paramref name="worldStateWar"/> is set, ONE plain reliable ch19 bunch carries the
    /// GENERATIVE war/org answer records (WorldStateRpcEmitter.WriteWarRecords) at the
    /// genuine pd986 position — our own zero-war/zero-org state, zero captured bits.
    /// chSeqs continue from the tail range exactly as before (the caller seeds after).</summary>
    public static List<byte[]> Build(ushort baseSeq, bool worldStateWar = false)
    {
        var bunches = new List<byte[]>(worldStateWar ? 1 : 0);
        if (worldStateWar)
        {
            Ue5BitWriter content = new(64);
            WorldStateRpcEmitter.WriteWarRecords(content);
            bunches.Add(BuildPlainFragment(baseSeq, content.ToArray(), content.BitPosition));
            EmissionProvenance.AddGenerated(EmissionProvenance.Regions.Ch19PawnDelta, content.BitPosition + 46);   // + the writer-built bunch header (approx)
        }
        return bunches;
    }

    /// <summary>A PLAIN reliable bunch on the open pawn channel (the pd986 bunch form:
    /// r29/r33 era, live-proven grammar — the pre-r101 pd985 replay dispatched its RPC).</summary>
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
