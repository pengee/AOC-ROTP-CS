// WORLD-STATE FIDELITY (r108, F1c): the generative registry pushes (docs/plans/
// PLAN - World-State Fidelity.md, model (b) B-MINIMAL). Zero captured bits (G5 holds).
// TWO ENVELOPES ON TWO NATIVE CHANNELS, both pinned dead-exact by WorldStateLawProbeTests
// (2026-11-27):
//  1. NODE SUMMARIES ride the CH3 continuation (the genuine's plain17 position) as
//     [0][1] RPC-CALL content blocks (PcPostOpenPropertyEmitter.WriteRpcBlock — live
//     since r63, r102 law-form), handle 232.
//  2. THE WAR/ORG ANSWERS ride the PAWN CHANNEL ch19 (the genuine's pd986 position: the
//     oracle comment pins "the genuine fixture's ch=19 (the PAWN's channel)" — the v81c
//     "last RECV before bracket" column is only the PRECEDING ch3 bunch, not the archive's
//     own channel; an early read misattributed this bunch to ch3 — corrected pre-wiring).
//     These use the r30/r36b RECORD grammar (refined: the r36c "18-bit head" string was
//     off-by-one — bit 17 is the handle's first bit): [17-bit header][SIP function-export
//     handle][SIP window bits][window]. NOTE THE r108 LIVE VERDICT: this path is FATAL as
//     shipped (_WAR default OFF). The fixture-record headers replicated verbatim do NOT
//     frame our 17-bit empty windows (fixture windows: 633/793 b; the pre-r101 pd985
//     live-proof covered the REPLAYED fixture bytes, not a re-encode with different window
//     sizes) - the client died with "ReadContentBlockPayload FAILED ... Channel: 19" at
//     the war bunch. The header's field order is content/size-dependent (leading
//     hypothesis; three offline samples: hdr 10374/h107/w633, 12678/h106/w793,
//     82022/h108/w5109, shared wire bits {1,2}); the crack needs the banked live-trace dig
//     on sub_4230D50 (HDR-ENUM 0x423189D). DO NOT re-enable _WAR before that law lands -
//     and the fix is a CRACKED header law, never replayed fixture bytes.
using Aoc.GameServer.World;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

public static class WorldStateRpcEmitter
{
    /// <summary>pd986 block1's 17-bit record header, bit0-first "01100001000101000"
    /// (= 2+4+128+2048+8192). Constant low byte 01100001 = the r36b RPC-CALL block type.</summary>
    public const ulong RecordHeaderA = 10374;

    /// <summary>pd986 block2's 17-bit record header, bit0-first "01100001100011000"
    /// (= 2+4+128+256+4096+8192).</summary>
    public const ulong RecordHeaderB = 12678;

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

    /// <summary>One 17-bit-header record: header + SIP handle + SIP window + window.</summary>
    private static void WriteRecord(Ue5BitWriter w, ulong header17, uint export,
                                    int windowBits, Action<Ue5BitWriter> writeWindow)
    {
        w.WriteBits(header17, 17);
        w.WriteSip(export);
        w.WriteSip((ulong)windowBits);
        writeWindow(w);
    }

    /// <summary>Total bits of the war/org answer pair as the genuine pushed it: two records
    /// of [17 + 8 + 8 + 17] = 50 b each = 100 b.</summary>
    public static int WarRecordPairBits => 2 * (17 + 8 + 8 + WorldStateRegistry.EmptyArrayParamBits);

    /// <summary>Write the zero-wars + zero-org-stats answer records for the PAWN-channel
    /// (ch19) follow-up bunch (the pd986 shape: block1 h107 then block2 h106 — the genuine
    /// send order, v81c RPCRET sequence). DORMANT since r108b: FATAL live at r108 (see the
    /// file header) — the host gates it OFF until the record-header law is cracked.</summary>
    public static void WriteWarRecords(Ue5BitWriter w)
    {
        WriteRecord(w, RecordHeaderA, WorldStateRegistry.RequestedActiveWarsExport,
                    WorldStateRegistry.EmptyArrayParamBits, WorldStateRegistry.WriteEmptyArrayParamValue);
        WriteRecord(w, RecordHeaderB, WorldStateRegistry.OrgWarStatsExport,
                    WorldStateRegistry.EmptyArrayParamBits, WorldStateRegistry.WriteEmptyArrayParamValue);
    }
}
