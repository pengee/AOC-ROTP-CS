// THE GENERATED-VS-CAPTURED METRIC v1 (2026-10-20i, the user's explicit directive: "we
// are supposed to be targeting full generated emission" - make the ratio measurable so
// the replay-first unblocking strategy pays its conversion debt visibly, round by round).
// Accounting model: every bit the emitters copy out of a fixture PROBE (the captured
// byte arrays) tags as CAPTURED at the copy site; bits the writers build from grammar
// tag as GENERATED. The denominator = the tagged total, so an untagged emitter is a
// bug in the metric, not a free win - new emitters MUST tag their sources. The known
// captured sources today: GameStateChainRegionProbe (the ch6 window) + the ch19
// AppearanceChainRegionProbe region + the AppearanceChainTailProbe fragments + the
// rung-2 GenuineStructBits slice inside MorphBlockSynthesizer. Everything else on the
// spawn route is writer-built (generated). Reset per session; the sequencer prints the
// summary after the send route.
namespace Aoc.GameServer.Protocol.Emit;

public static class EmissionProvenance
{
    private static long _capturedBits;
    private static long _generatedBits;

    public static void Reset()
    {
        Interlocked.Exchange(ref _capturedBits, 0);
        Interlocked.Exchange(ref _generatedBits, 0);
    }

    /// <summary>Bits copied verbatim from a fixture probe (captured bytes on the wire).</summary>
    public static void AddCaptured(long bits)
    {
        if (bits > 0) { Interlocked.Add(ref _capturedBits, bits); }
    }

    /// <summary>Bits built by the writers from the decoded grammar (generated emission).</summary>
    public static void AddGenerated(long bits)
    {
        if (bits > 0) { Interlocked.Add(ref _generatedBits, bits); }
    }

    /// <summary>The one-line ratio. The conversion target = captured trending to 0.</summary>
    public static string Summary()
    {
        long captured = Interlocked.Read(ref _capturedBits);
        long generated = Interlocked.Read(ref _generatedBits);
        long total = captured + generated;
        return total == 0
            ? "[Provenance] no tagged emission bits"
            : $"[Provenance] tagged {total} bits: GENERATED {generated} ({100.0 * generated / total:0.0}%) / CAPTURED {captured} ({100.0 * captured / total:0.0}%)";
    }
}
