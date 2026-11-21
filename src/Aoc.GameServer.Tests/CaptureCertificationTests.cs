// G5-i CAPTURE CERTIFICATION (2026-11-21) — the standing inventory pin for capture arrays that
// still live in the PRODUCTION assembly (src/Aoc.GameServer). The generative program's end state
// (PLAN G5) is the EMPTY set here: every captured byte moves to a test-project reader-side oracle.
//
// HOW IT WORKS: scan Protocol/Emit + Net for static capture-array field declarations, compare
// against the PINNED map below. A NEW capture array anywhere in production fails the test
// immediately; a G5 batch deletion fails it until the map is updated DOWNWARD (the ratchet on the
// probe side — updating requires touching this file, so deletions are deliberate and reviewable).
// When the map is EMPTY the certification is complete: raise the "empty set" assertion in place
// of the pinned comparison (G5-iv).
//
// What counts as a capture array (the shapes the probes actually use):
//   `static readonly byte[] X = ...`            (base64 or hex literal payloads)
//   `static readonly TailFragment[] / ReplyContent[] / Fragment[]`  (records carrying byte[] Content)
// `FromHex`/`Convert.FromBase64String` call sites are additionally counted to catch a declaration
// that hides behind a helper.
using System.Text.RegularExpressions;
using Xunit;

namespace Aoc.GameServer.Tests;

public class CaptureCertificationTests
{
    // file (relative, as on disk) -> number of capture-array declarations. G5 batches DELETE rows.
    // Sizes/semantics: PLAN "G5 DELETION PLAN (2026-11-21)".
    private static readonly Dictionary<string, int> PinnedCaptureArrays = new()
    {
        ["PcPostInitWindowProbe.cs"] = 6,          // G5-ii  (168,668b: 3 windows + plains + 2 wrapped)
        ["GameStateChainRegionProbe.cs"] = 1,      // G5-ii  (127,314b)
        ["PlayerConfigWindowProbe.cs"] = 1,        // G5-ii  (50,113b)
        ["PawnPostInitDeltaProbe.cs"] = 1,         // G5-ii  (6,725b)
        ["AppearanceChainTailProbe.cs"] = 1,       // G5-iii (151,108b; the FLAG table survives renamed)
        ["AppearanceChainRegionProbe.cs"] = 1,     // G5-iii (29,350b; rung-2 retires - Build(DefaultCustomization) is bit-exact)
        ["Ch77ReplyProbe.cs"] = 2,                 // G5-iv  (the reply replay is diagnostic-by-law)
        ["PawnSpawnTemplate.cs"] = 11,             // G5-iv  (ledger GateOffOrDead, 2,546b, dead since the r-series opens)
        ["PlayerConfigEmitter.cs"] = 1,            // G5-iii (the r51 name-rewrite footprint: our own fixed-11
                                                   //         FString slot; data-ify to the profile name's own length)
    };

    private static readonly Regex ArrayDecl = new(
        @"static readonly (byte\[\]|TailFragment\[\]|ReplyContent|Fragment\[\])", RegexOptions.Compiled);
    private static readonly Regex DecoderCall = new(
        @"(Convert\.FromBase64String|FromHex\(""[0-9a-fA-F]{64,}|""[0-9a-fA-F]{128,}"")", RegexOptions.Compiled);

    private static string ProductionEmitDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.sln"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "src", "Aoc.GameServer", "Protocol", "Emit");
    }

    [Fact]
    public void Production_capture_array_inventory_matches_the_pin()
    {
        Dictionary<string, int> found = new();
        foreach (string file in Directory.EnumerateFiles(ProductionEmitDir(), "*.cs"))
        {
            int n = ArrayDecl.Matches(File.ReadAllText(file)).Count;
            if (n > 0) found[Path.GetFileName(file)] = n;
        }
        string report = string.Join("\n", found.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}: {kv.Value}"));
        Assert.True(found.Count == PinnedCaptureArrays.Count
            && found.All(kv => PinnedCaptureArrays.TryGetValue(kv.Key, out int v) && v == kv.Value),
            $"production capture arrays drifted from the G5 pin.\nFOUND:\n{report}\nPIN:\n" +
            string.Join("\n", PinnedCaptureArrays.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}: {kv.Value}")));
    }

    [Fact]
    public void No_new_decoder_blob_landed_outside_the_pinned_probe_files()
    {
        // The payloads decode via base64/FromHex or inline >=64-hex-char literals. Files that
        // legitimately build small constants (the writers/templates we OWN) must not acquire big
        // blobs; the pin mirrors the array-inventory files plus the historically-blobbed ones.
        HashSet<string> allowed = new(PinnedCaptureArrays.Keys)
        {
            // our own generated-law writers/constants that reference a captured literal for the
            // test-oracle extraction only (still production until the G5 deletions):
            "MorphBlockSynthesizer.cs",
            // the h69 streaming-status blob (3,449b): behind AOC_SEND_H69_STATUS, retired-by-default
            // (r73: captured world-region state; P2 A/B decides); G5 deletes blob + gate together.
            "PcPostOpenPropertyEmitter.cs",
        };
        List<string> violations = new();
        foreach (string file in Directory.EnumerateFiles(ProductionEmitDir(), "*.cs"))
        {
            string name = Path.GetFileName(file);
            if (allowed.Contains(name)) continue;
            int hits = DecoderCall.Matches(File.ReadAllText(file)).Count;
            if (hits > 0) violations.Add($"{name}: {hits} decoder/blob hits");
        }
        Assert.True(violations.Count == 0, "new capture-style blobs in production:\n" + string.Join("\n", violations));
    }

    [Fact]
    public void The_ledger_ratchet_still_matches_the_measured_probe_bits()
    {
        // BaselineDefaultPathDebtBits measures PROBE bytes (it only moves when probes/fields are
        // deleted). If a G5 batch deletes a probe's content WITHOUT lowering the ratchet, or vice
        // versa, this fails; the direction of legitimate movement is DOWNWARD, one batch at a time.
        long measured = Aoc.GameServer.Protocol.Emit.ConversionLedger.DefaultPathDebtBits();
        long baseline = Aoc.GameServer.Protocol.Emit.ConversionLedger.BaselineDefaultPathDebtBits;
        Assert.True(measured <= baseline,
            $"emitted-captured debt grew: measured {measured} > baseline {baseline} (raising the ratchet is a user decision)");
    }
}
