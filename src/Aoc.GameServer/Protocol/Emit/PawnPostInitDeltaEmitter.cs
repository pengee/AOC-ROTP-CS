// ROUND 29 (2026-10-21d) -> r101 OMIT -> G5 (2026-11-21): the pawn channel's post-init deltas are
// the SPARSE-OMIT trio, and the captured replay is DELETED (the bytes live only in the test oracle
// Oracle/PawnPostInitDeltaProbe.cs now). The v81c live decode (Debugging/output/v81c_ch3_registry_tables.md)
// proved each of the three is omit-class: 984 = the ReliableClientMoveResponsePacked RPC (pre-r29
// sessions ran without it), 985 = a BYTE-EXACT DUPLICATE of the ch19-tail chSeq-971 storage push
// (that content has been generative since r85; the duplicate proof rides the oracle test), and
// 986 = ClientReceiveRequestedActiveWars + ClientReceiveOrgWarStats = per-session war display
// (the P4b sparse-omit law). Omission is chSeq-clean: pdSeq continues from the tail range.
using System.Collections.Generic;

namespace Aoc.GameServer.Protocol.Emit;

public static class PawnPostInitDeltaEmitter
{
    /// <summary>The pawn channel (the fixture's ch19).</summary>
    public const uint Channel = 19;

    /// <summary>The post-init delta track: nothing is sent (the r101 sparse-omit, made
    /// unconditional at G5). Kept as the sequencer's route marker + the doc of WHY.</summary>
    public static List<byte[]> Build(ushort baseSeq) => [];
}
