// THE GENERATED-VS-CAPTURED METRIC v2 (2026-11-08, r63 - the generative-emission
// conversion program, docs/archive/PLAN - Generative Emission Conversion.md).
// v1 (2026-10-20i) aggregated one ratio. The r58-r62 rounds proved that a single
// aggregate hides new splices: Ch77ReplyEmitter and the login-response value constants
// shipped gate-ON without ever calling AddCaptured, so the printed ratio flattered the
// wire. v2 keys every counter by a NAMED REGION (the same region names the conversion
// ledger uses) and prints one line per region + the total. The accounting law is
// unchanged: every bit the emitters copy out of a fixture tags CAPTURED at the copy
// site; bits the writers build from grammar tag GENERATED; an emitter that tags nothing
// is a metric bug - and ConversionLedgerTests now fails the build on it. The conversion
// target: every region's captured line trending to zero, then the region leaves the ledger.
namespace Aoc.GameServer.Protocol.Emit;

public static class EmissionProvenance
{
    /// <summary>The named debt regions. One constant per spliced region on the live
    /// path; <see cref="ConversionLedger"/> maps each to its probe + conversion phase.
    /// A new splice must add a region here AND a ledger entry - the ratchet tests
    /// assert no capture array exists outside a declared region.</summary>
    public static class Regions
    {
        public const string Ch6GameState = "ch6-gamestate";                   // G4 (was: the r23 begin-play fix)
        public const string Ch3PostInit = "ch3-postinit";                     // G4 (storage windows + plains)
        public const string Ch3Config = "ch3-config";                         // G4 (quest + design-map windows)
        public const string Ch3LoginConstants = "ch3-login-constants";        // G1b (h69 blob + time/camera values)
        public const string Ch19AppearanceRegion = "ch19-appearance-region";  // G3 (the 955 open region)
        public const string Ch19AppearanceTail = "ch19-appearance-tail";      // G3 (the 959-983 tail)
        public const string Ch19PawnDelta = "ch19-pawn-delta";                // G1c (the 984-986 post-init deltas)
        public const string Ch77AbilityReply = "ch77-ability-reply";          // G2 (DEAD 2026-11-08 calibration - default OFF)
        public const string Ch77GameplayActor = "ch77-gameplay-actor";        // G2 (r111 GENERATIVE identity window - 100% generated, no probe/ledger entry)
    }

    private static readonly object Gate = new();
    private static readonly Dictionary<string, long> Captured = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, long> Generated = new(StringComparer.Ordinal);

    public static void Reset()
    {
        lock (Gate)
        {
            Captured.Clear();
            Generated.Clear();
        }
    }

    /// <summary>Bits copied verbatim from a fixture probe (captured bytes on the wire).</summary>
    public static void AddCaptured(string region, long bits)
    {
        if (bits <= 0) { return; }
        lock (Gate) { Captured[region] = (Captured.TryGetValue(region, out long v) ? v : 0) + bits; }
    }

    /// <summary>Bits built by the writers from the decoded grammar (generated emission).</summary>
    public static void AddGenerated(string region, long bits)
    {
        if (bits <= 0) { return; }
        lock (Gate) { Generated[region] = (Generated.TryGetValue(region, out long v) ? v : 0) + bits; }
    }

    public static long CapturedBits(string region)
    {
        lock (Gate) { return Captured.TryGetValue(region, out long v) ? v : 0; }
    }

    public static long GeneratedBits(string region)
    {
        lock (Gate) { return Generated.TryGetValue(region, out long v) ? v : 0; }
    }

    /// <summary>One line per touched region (captured-first ordering) + the grand total.
    /// The conversion program's scoreboard: the debt regions must shrink, round by round.</summary>
    public static string Summary()
    {
        Dictionary<string, long> captured, generated;
        lock (Gate)
        {
            captured = new Dictionary<string, long>(Captured, StringComparer.Ordinal);
            generated = new Dictionary<string, long>(Generated, StringComparer.Ordinal);
        }
        if (captured.Count == 0 && generated.Count == 0) { return "[Provenance] no tagged emission bits"; }

        var lines = new List<string>();
        long totalCaptured = 0, totalGenerated = 0;
        foreach ((string region, long c) in captured.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Value == 0).ThenBy(kv => kv.Key, StringComparer.Ordinal))
        {
            long g = generated.TryGetValue(region, out long gv) ? gv : 0;
            totalCaptured += c;
            totalGenerated += g;
            lines.Add($"[Provenance] {region}: CAPTURED {c} / GENERATED {g}");
        }
        foreach ((string region, long g) in generated.Where(kv => !captured.ContainsKey(kv.Key)).OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            totalGenerated += g;
            lines.Add($"[Provenance] {region}: CAPTURED 0 / GENERATED {g}");
        }
        long total = totalCaptured + totalGenerated;
        lines.Add($"[Provenance] TOTAL tagged {total} bits: GENERATED {totalGenerated} ({(total == 0 ? 0.0 : 100.0 * totalGenerated / total):0.0}%) / CAPTURED {totalCaptured} ({(total == 0 ? 0.0 : 100.0 * totalCaptured / total):0.0}%)");
        return string.Join(Environment.NewLine, lines);
    }
}
