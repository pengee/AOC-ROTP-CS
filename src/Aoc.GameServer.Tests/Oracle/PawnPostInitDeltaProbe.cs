// G5 (2026-11-21): CAPTURE ORACLES - moved verbatim out of the production assembly
// (src/Aoc.GameServer/Protocol/Emit/*Probe.cs). Reader-side test oracles only: the default live
// path no longer holds or reads any of these bytes (PLAN G5). Same namespace + type names so the
// oracle tests compile unchanged.
// CAPTURED BYTES (round 29 + round 33, 2026-10-22c) - the pawn channel's post-init
// deltas, verbatim. Source: the genuine fixture's ch=19 (the PAWN's channel) AFTER its
// 959-983 appearance TAIL (which we already replay - the tail's LAST fragment IS chSeq
// 983, the 2075b partial-final carrying the pawn's stat arrays + the held-item map, so
// the stats ALREADY RIDE in the tail replay; the round-33 attempt to prepend a 2080b
// seq-983 bunch here was a DUPLICATE and was reverted). THREE PLAIN reliable bunches
// (identities PINNED by the v81c RPC dispatch BPs, 2026-11-18):
//   chSeq 984 (67b; the ReliableClientMoveResponsePacked RPC - the r29 "h12 NetDormancy"
//     guess is OVERTURNED),
//   chSeq 985 (5150b - the ClientReceiveStoragePayload(TargetStorage, NewStorageData)
//     RPC record for the pawn's ResourceStorage, r31/r32: its guid resolves NULL live
//     and the payload DROPS - the round-32 smoking gun). r101 proof: BYTE-EXACT EQUAL to
//     the ch19-tail chSeq-971 fragment (AppearanceChainTailProbe) - the genuine pushed the
//     same empty-container payload twice; our 971 has been generative since r85,
//   chSeq 986 (1508b; two blocks = ClientReceiveRequestedActiveWars + ClientReceiveOrgWarStats,
//     per-session war display).
// The r32 proof: the fully-configured player state = the tail (983) + the ch3 windows
// + the ch3 config pair + the ch4/ch5 stat sets (PlayerConfigEmitter, round 33).
// Gated AOC_SEND_PAWN_POSTINIT (default on), sent after the ch3 post-init windows.
namespace Aoc.GameServer.Protocol.Emit;

public static class PawnPostInitDeltaProbe
{
    public const uint Channel = 19;

    // The three deltas in send order; the emitter re-splits at these boundaries.
    public static readonly int[] Bits = [67, 5150, 1508];
    public const int TotalBits = 6725;

    public static readonly byte[] Content = Convert.FromBase64String(
        "yjGpCr24jcYxA4q97pSWuRMAAAAAgAcAAIDcD90tAAAAAAAAAAAGAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
        "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAYAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
        "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
        "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
        "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
        "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
        "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
        "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
        "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAADCAAAAAAAAAIIAAAAxRWM8jDAAAAGg9nURPoQooVzBMAwAA" +
        "APj/////////z8cwTAMAAABQAAAAsEILYzsLI0trAzAAAABQeiuzCwMgAAAAGBVi1bxgOm5SzWfKrcjcszGMQT3DkAAgAQAAoClN" +
        "LoytjA4NAAAAAEAAAAAAAAAAwAAAAEDprcwuDCAAAAAgAAAAAAAAACABAADgKo2NDO5Njg4gAAAAAAAAAAAAAAAgAQAA4CrNbY6u" +
        "LIwMIAAAAAAAAAAAAAAAAA==");
}
