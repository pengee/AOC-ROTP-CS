// CAPTURED BYTES (round 36, 2026-10-23d) - the genuine's PAWN stat-array delta,
// carved from the ch4 seq-955 open-window final via our FastArrayDeltaReader
// (located at bit 3,424; the client-log ground-truth keys). THE FIRST REAL STAT
// VALUES: [u32 cnt=31][u64 zero][u32 nc=9][9 x 128b]:
//   key17/19 = 56.36576, key18/20 = 140.75, key21 = 1.05, key22/23/24 = 1.0,
//   key25 = -1.0 (f32 bit patterns in ValueRaw).
// The stat-write record form (the r30-31 BackwardsCompatible_r grammar):
// [the 18-bit property-record block header (the genuine ch19-986's first 18 bits)]
// [packed handle (1-based)][packed sublen][the delta as the leaf window].
// The handle = the pawn's export-table index for AoCStatsComponent.StatRepInt32Owner -
// CLI-tunable (AOC_STAT_HANDLE) because the frame arithmetic has one unpinned
// component (the middle components' net counts); the default 59 = 36 class chain
// + Alignment 2 + the middle (CharacterCombatInfo 15) + AoCAbility 4 + the stats
// frame's 2nd prop, 1-based. A wrong handle = the client's LogRep error log NAMES
// it ("Property not found... NetFieldExportHandle: N") - one run calibrates.
namespace Aoc.GameServer.Protocol.Emit;

public static class StatArrayWriteProbe
{
    public const int DeltaBits = 1280;

    public static readonly byte[] Ch4Int32Delta = Convert.FromBase64String(
        "HwAAAAAAAAAAAAAACQAAABEAAAB4VtZcH2MAAIp2YUITAAAAeVYSXR9jAACKdmFCEgAAAHhWRUhNYwAAAMAMQxQAAAB5Vm1ITWMA" +
        "AADADEMVAAAAeVaawFdjAABmZoY/FgAAANBWdn5yYwAAAACAPxcAAADiVnd+cmMAAAAAgD8YAAAAjgEvVsDnKVQAAIA/GQAAAHkA" +
        "m0OU5SlUAACAvw==");
}
