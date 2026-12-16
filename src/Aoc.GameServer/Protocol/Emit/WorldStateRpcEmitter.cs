// WORLD-STATE FIDELITY (r108, F1c): the generative registry pushes
// (docs/archive/PLAN - World-State Fidelity.md, model (b) B-MINIMAL). Zero captured bits (G5 holds).
// TWO ENVELOPES ON TWO NATIVE CHANNELS, both pinned dead-exact by WorldStateLawProbeTests
// (2026-11-27):
//  1. NODE SUMMARIES ride the CH3 continuation (the genuine's plain17 position) as
//     [0][1] RPC-CALL content blocks (PcPostOpenPropertyEmitter.WriteRpcBlock — live
//     since r63, r102 law-form), handle 232.
//  2. THE WAR/ORG ANSWERS ride the PAWN CHANNEL ch19 (the genuine's pd986 position: the
//     oracle comment pins "the genuine fixture's ch=19 (the PAWN's channel)" — the v81c
//     "last RECV before bracket" column is only the PRECEDING ch3 bunch, not the archive's
//     own channel; an early read misattributed this bunch to ch3 — corrected pre-wiring).
//     THE r110 CRACKED RECORD LAW (see the same-named comment in the class body): the r108
//     "17-bit header" form was a reinterpretation artifact and was FATAL live (the client died
//     with "ReadContentBlockPayload FAILED ... Channel: 19"); the r109c trace + offline tiling
//     crack landed the true framing — WriteWarRecords COMPUTES every size-dependent field.
//     LIVE PROVEN at the r110 validation run (2026-11-29) and FLIPPED DEFAULT ON at r110b.
using Aoc.GameServer.World;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

public static class WorldStateRpcEmitter
{
    // THE r110 CRACKED RECORD LAW (docs/RUNBOOK-trace-bundle-A.md, r109c trace run + offline
    // tiling crack - unique solution, both fixture anchors agree at the same offsets):
    //   record = [bit 0][bit 1][SIP N][handle: early-exit SerializeInt, 7 bits for <128]
    //            [SIP paramBits][paramBits params]        with N = 7 + sipBytes(paramBits)*8 + paramBits
    // Fixture: block1 N=656 = 7+16+633 (h107), block2 N=816 = 7+16+793 (h106) - the tiling pins
    // ReadContentBlockPayload sub_3F2DA40 (2 header bits, EARLY return at bit1=1 -> channel object,
    // then SIP NumPayloadBits) + sub_14F5CB0's payload [7-bit handle][SIP paramBits][params].
    // The OLD "17-bit record header" (RecordHeaderA/B=10374/12678) was a REINTERPRETATION artifact:
    // bits 2-16 = the N-SIP's first 15 bits, and the "constant type byte 01100001" = N=656's first
    // SIP byte. Writing those constants with a different payload size = the r108 fatal (garbage N).
    // The two header bits [0][1] and the handle width are STRUCTURAL (both fixture blocks agree);
    // everything size-dependent is now COMPUTED, never copied.

    /// <summary>Total bits of one empty-node [0][1] block (44 header + 429 value = 473;
    /// blockBits 455 = 10+16+429 -> the 8+7 two-chunk SIP -> header 2+8+7+11+16 = 44, the
    /// exact width the fixture plain17 blocks carry).</summary>
    public static int EmptyNodeBlockBits => 44 + WorldStateRegistry.EmptyNodeSummaryBits;

    /// <summary>Write the world-entry node-summary pushes (three [0][1] blocks, handle 232,
    /// each 429-bit empty summary from World/WorldStateRegistry).</summary>
    public static void WriteNodeSummaries(Ue5BitWriter w)
    {
        foreach (var seed in WorldStateRegistry.SpawnRegionNodes)
        {
            WorldStateRegistry.NodeSeed s = seed;   // stable capture for the value writer
            PcPostOpenPropertyEmitter.WriteRpcBlock(w, WorldStateRegistry.NodeSummaryHandle,
                x => WorldStateRegistry.WriteEmptyNodeSummaryValue(x, s),
                WorldStateRegistry.EmptyNodeSummaryBits);
        }
    }

    /// <summary>Number of bytes a WriteSip value occupies on the wire (1 + ceil((bits-7)/7) groups).</summary>
    private static int SipBytes(ulong value)
    {
        int n = 1;
        value >>= 7;
        while (value != 0) { n++; value >>= 7; }
        return n;
    }

    /// <summary>One RPC-record per the r110 cracked law: [0][1][SIP N][7-bit handle][SIP paramBits][params].
    /// The params are built first (into a scratch writer) so N is computed, never copied.</summary>
    private static void WriteRecord(Ue5BitWriter w, uint exportHandle,
                                    Action<Ue5BitWriter> writeParams)
    {
        Ue5BitWriter p = new(64);
        writeParams(p);
        int paramBits = p.BitPosition;
        const int handleBits = 7;                       // early-exit SerializeInt, max 128 family
        int sipFieldBits = SipBytes((ulong)paramBits) * 8;
        int n = handleBits + sipFieldBits + paramBits;  // = the fixture's N semantics (post-SIP payload span)
        w.WriteBit(0);
        w.WriteBit(1);
        w.WriteSip((ulong)n);
        w.WriteSerializeIntFull(exportHandle, 128);     // 7 bits LSB-first
        w.WriteSip((ulong)paramBits);
        w.WriteBitWindow(p.ToArray(), 0, paramBits);
    }

    /// <summary>Total bits of the war/org answer pair under the cracked law: two records of
    /// [2 + 8 + 7 + 8 + 17] = 42 b each = 84 b (empty [has 1][count 0] params -> N=32 -> 1-byte SIPs).</summary>
    public static int WarRecordPairBits => 2 * (2 + 8 + 7 + 8 + WorldStateRegistry.EmptyArrayParamBits);

    /// <summary>Write the zero-wars + zero-org-stats answer records for the PAWN-channel
    /// (ch19) follow-up bunch per the r110 cracked law (block1 h107 then block2 h106 — the
    /// genuine send order, v81c RPCRET sequence). The r108 FATAL form (copied 17-bit headers)
    /// is REPLACED by the computed framing above; LIVE PROVEN r110 validation run 2026-11-29
    /// (client consumed the records, world entry good) — _WAR FLIPPED DEFAULT ON at r110b.</summary>
    public static void WriteWarRecords(Ue5BitWriter w)
    {
        WriteRecord(w, WorldStateRegistry.RequestedActiveWarsExport, WorldStateRegistry.WriteEmptyArrayParamValue);
        WriteRecord(w, WorldStateRegistry.OrgWarStatsExport, WorldStateRegistry.WriteEmptyArrayParamValue);
    }
}
