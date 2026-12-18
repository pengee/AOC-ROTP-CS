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
    /// law, unconditional at G5). r108/r110 (AOC_WORLD_STATE_FIDELITY, _WAR FLIPPED DEFAULT ON
    /// AT r110b after the r110 LIVE PASS — the sequencer passes this flag; the emitter default
    /// stays false so callers opt in explicitly): when <paramref name="worldStateWar"/> is set,
    /// ONE plain reliable ch19 bunch carries the GENERATIVE war/org answer records
    /// (WorldStateRpcEmitter.WriteWarRecords, the cracked r110 law form) at the genuine pd986
    /// position — our own zero-war/zero-org state, zero captured bits.
    /// chSeqs continue from the tail range exactly as before (the caller seeds after).
    /// r109 TRACE (Bundle A): <paramref name="traceControl"/> = the genuine pd986 record pair
    /// loaded at runtime from an EXTERNAL file (TraceWarControl, AOC_TRACE_WAR_CONTROL=&lt;path&gt;;
    /// production embeds nothing). When present it rides as ONE extra plain ch19 bunch
    /// BEFORE the generative one — the x64dbg HDR-ENUM log then holds a clean genuine read
    /// and our FATAL re-encode side by side. DIAGNOSTIC-ONLY replay, accounted CAPTURED.
    /// Control-only (trace set, war false) is legal: it arbitrates the BUNCH FORM before the
    /// record bits.</summary>
    public static List<byte[]> Build(ushort baseSeq, bool worldStateWar = false, (byte[] Content, int Bits)? traceControl = null)
    {
        var bunches = new List<byte[]>(2);
        ushort seq = baseSeq;
        if (traceControl is { } tc)
        {
            bunches.Add(BuildPlainFragment(seq, tc.Content, tc.Bits));
            EmissionProvenance.AddCaptured(EmissionProvenance.Regions.Ch19PawnDelta, tc.Bits);   // honest ledger: trace replay = captured bits
            seq = (ushort)((seq + 1) & 0x3FF);
        }
        if (worldStateWar)
        {
            Ue5BitWriter content = new(64);
            WorldStateRpcEmitter.WriteWarRecords(content);
            bunches.Add(BuildPlainFragment(seq, content.ToArray(), content.BitPosition));
            EmissionProvenance.AddGenerated(EmissionProvenance.Regions.Ch19PawnDelta, content.BitPosition + 46);   // + the writer-built bunch header (approx)
        }
        return bunches;
    }

    /// <summary>The r135 (2026-12-18) STORAGE DATA REPLY: one PLAIN reliable ch19 bunch carrying
    /// the ResourceStorage window verbatim (StoragePayloadEmitter.BuildCh19ResourceWindow, the
    /// 971 content). THE LAW: the genuine server answers the client's ServerRequestStorageData
    /// RPC (PlayerCharacter, sent once per session ~1.4 s after spawn while its storage
    /// components race the push - "TargetStorage does not exist on client yet!" in the genuine
    /// log) with exactly ONE re-push of the pawn's ResourceStorage window - capture chSeq 985
    /// at t=+7268 ms (pkt 773), byte-exact equal to the tail's 971 push (r101 oracle proof).
    /// Pre-r101 this bunch rode the spawn burst unconditionally (pd985) and its bind guid
    /// resolved NULL then (r32); the bind is registered since the generative ch19 open, so the
    /// client's dispatch now lands - and it is REACTIVE now, at the request, not a spliced
    /// spawn-burst duplicate (the r101 sparse-omit stays the bootstrap baseline).</summary>
    public static byte[] BuildStorageReplyBunch(ushort chSeq)
    {
        byte[] content = StoragePayloadEmitter.BuildCh19ResourceWindow(out int bits);
        byte[] bunch = BuildPlainFragment(chSeq, content, bits);
        EmissionProvenance.AddGenerated(EmissionProvenance.Regions.Ch19PawnDelta, bits + 46);   // + the bunch header (approx, pd986 law)
        return bunch;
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
