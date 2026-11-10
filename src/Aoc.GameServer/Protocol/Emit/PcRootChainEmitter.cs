using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

/// <summary>
/// Generative emitters for the config-window PC-root blocks' WALK-CHAIN payloads (plan G4/P1,
/// 2026-11-10 round 72; gate AOC_PC_ROOTS_GENERATIVE, ships OFF until live-proven).
///
/// GRAMMAR (r47 + v56): a bHasRepLayout block payload is the walk chain
/// [flag/magic 0][SIP visit-ordinal][FProperty::SerializeItem value][SIP ord][value]...[SIP 0]
/// — values sized by the client's runtime RepLayout (no per-entry lengths; no SerializeInt bound
/// tiles them and MAP-H never fires — TmpPcRootChainSolver/TmpQuestConsumerHeadDecode). v56 CH-W
/// fires ONCE per chain at the walker entry and confirmed the wB root's first visit = 9.
///
/// STRATEGY — MINIMAL CHAIN, PROVEN ANCHORS ONLY (the r47 precedent: the live-proven OPEN chain
/// [flag0][SIP19][PS guid][SIP22][FVector][SIP0] skips ordinals 1/24/52 — "the chain may start at
/// any ordinal, skipped state is default-able"): emit ONLY the entries whose values we can build
/// correctly from session state, omit the rest. The captured wB chain's 1,534b carried the
/// captured session's re-asserted state (pawn refs x3 @1476/1787/1923, the CollisionCylinder ref
/// @1651, the design-name FString @2873 under visit 53, plus ~15 more property re-asserts); the
/// session's true values ride the possession route + the exports; the UI tag needs visit 53.
///
/// A live finding that would REFUTE the minimal-chain model (a property the windows must deliver
/// that no other route covers) is a v57 target: fix the CH-A prelude stack slot (v32's
/// {p:[rsp+0x30]} reads Total correctly where v56's +0x28 read garbage) and log per-entry
/// positions there; the per-entry value path never hits MAP-H, so the position log has to come
/// from inside sub_44E4A40's loop.
/// </summary>
public static class PcRootChainEmitter
{
    /// <summary>wB root chain visit 9 = the pawn reference (fixture: 128-bit session-pawn-family
    /// guid at bit 1476; v56 CH-W first Key = 9 for the window root chain).</summary>
    public const uint VisitPawnReference = 9;

    /// <summary>wB root chain visit 53 = the design-data NAME FString (fixture: SIP 53 @2865,
    /// [i32 11]['RandomChar\0'] @2873 — the r49 UI nametag source).</summary>
    public const uint VisitDesignName = 53;

    /// <summary>The wB root chain: pawn reference + design-data name + terminator (273 bits for a
    /// 10-char name; self-describing for any length). Every other captured visit is omitted —
    /// CDO-default for a fresh session (the r47 sparse-chain precedent).</summary>
    public static void WritePawnAndNameChain(Ue5BitWriter w, ulong pawnObjectId, uint serverId,
        uint randomizer, string characterName)
    {
        w.WriteBit(0);                                        // PreInit magic / chain flag
        w.WriteSip(VisitPawnReference);
        w.WriteUInt32((uint)(pawnObjectId & 0xFFFFFFFF));     // raw 128-bit session pawn triple
        w.WriteUInt32((uint)(pawnObjectId >> 32));
        w.WriteUInt32(serverId);
        w.WriteUInt32(randomizer);
        w.WriteSip(VisitDesignName);
        PackageMapExporter.WriteFString(w, characterName);    // [i32 len incl NUL][ascii NUL]
        w.WriteSip(0);                                        // walk terminator
    }

    /// <summary>The empty chain (9 bits = [flag0][SIP 0]): walks zero data nodes, succeeds, exits
    /// clean — the r40 A1 law, live-proven on the actor-open roots; used for the wA root and the
    /// FTUE Component payloads (a fresh character: no session state to re-assert, CDO tutorial
    /// flags stand).</summary>
    public static void WriteEmptyChain(Ue5BitWriter w)
    {
        w.WriteBit(0);
        w.WriteSip(0);
    }
}
