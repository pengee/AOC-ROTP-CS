// G5-i/G5-iv CAPTURE CERTIFICATION (2026-11-21) - CLOSED FORM. The generative program's end
// state (docs/plans/PLAN "G5 DELETION PLAN") is the EMPTY set: src/Aoc.GameServer holds NO
// capture arrays and NO captured blobs. This test enforces that permanently:
//   1. no `static readonly byte[]` / capture-carrier record arrays anywhere in Protocol/Emit;
//   2. no decoder call sites (Convert.FromBase64String / FromHex(">=64hex") / quoted >=128-hex)
//      anywhere in Protocol/Emit;
//   3. the ConversionLedger ratchet stays pinned at ZERO (DefaultPathDebtBits <= 0).
// A NEW capture array or blob landing in production fails 1/2 on contact; a re-gated replay
// fails 3 via the ledger. The captured bytes live ONLY in reader-side test oracles
// (src/Aoc.GameServer.Tests/Oracle/) - legal as decode fixtures, illegal as emission source.
using System.Text.RegularExpressions;
using Xunit;

namespace Aoc.GameServer.Tests;

public class CaptureCertificationTests
{
    // The shapes captured payloads actually use. NOTE: `Fragment[]` (the old probe flag-table
    // shape) is deliberately ABSENT - Ch19TailTopology.Fragment carries flags + sizes only, no
    // bytes; the capture-carrier shapes are byte[] arrays and the old probe-internal types.
    private static readonly Regex ArrayDecl = new(
        @"static readonly (byte\[\]|TailFragment\[\]|ReplyContent)", RegexOptions.Compiled);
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
    public void Production_holds_no_capture_arrays()
    {
        var found = new Dictionary<string, int>();
        foreach (string file in Directory.EnumerateFiles(ProductionEmitDir(), "*.cs"))
        {
            int n = ArrayDecl.Matches(File.ReadAllText(file)).Count;
            if (n > 0) found[Path.GetFileName(file)] = n;
        }
        string report = string.Join("\n", found.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}: {kv.Value}"));
        Assert.True(found.Count == 0,
            "PRODUCTION HOLDS CAPTURE ARRAYS (G5 closed set violated - captures belong in "
            + $"src/Aoc.GameServer.Tests/Oracle/ as reader-side oracles):\n{report}");
    }

    [Fact]
    public void Production_holds_no_decoder_blobs()
    {
        var violations = new List<string>();
        foreach (string file in Directory.EnumerateFiles(ProductionEmitDir(), "*.cs"))
        {
            int hits = DecoderCall.Matches(File.ReadAllText(file)).Count;
            if (hits > 0) violations.Add($"{Path.GetFileName(file)}: {hits} decoder/blob hits");
        }
        Assert.True(violations.Count == 0,
            "CAPTURE-STYLE BLOBS IN PRODUCTION (G5 closed set violated):\n" + string.Join("\n", violations));
    }

    [Fact]
    public void The_ledger_stays_pinned_at_zero()
    {
        long measured = Aoc.GameServer.Protocol.Emit.ConversionLedger.DefaultPathDebtBits();
        long baseline = Aoc.GameServer.Protocol.Emit.ConversionLedger.BaselineDefaultPathDebtBits;
        Assert.True(measured == 0 && baseline == 0,
            $"the G5 closed ledger must read ZERO/ZERO (measured {measured}, baseline {baseline}) - "
            + "restoring captured bytes on any path is a user decision (PLAN governance)");
    }
}
