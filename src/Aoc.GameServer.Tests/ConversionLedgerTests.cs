// THE CONVERSION RATCHET (r63, 2026-11-08 - docs/plans/PLAN - Generative Emission
// Conversion.md). The first source-scanning test kind in this repo, and the enforcement
// the no-splicing directive never had: the r58-r62 arc shipped gate-ON splices the
// aggregated metric did not name, so governance moved from prose to these facts:
//   1. every embedded capture array in production emission source is DECLARED in the
//      ConversionLedger (and every ledger line still points at a real file);
//   2. the default-path captured-bit total only SHRINKS (one-way ratchet);
//   3. every file copying probe bytes TAGS them through EmissionProvenance (or is a
//      still-needed proxy exemption).
// Together: a new splice cannot land without an explicit, named, counted ledger change.
using System.Reflection;
using Aoc.GameServer.Protocol.Emit;
using Xunit;

namespace Aoc.GameServer.Tests;

public class ConversionLedgerTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.sln")))
        {
            dir = dir.Parent;
        }
        return dir?.FullName ?? throw new DirectoryNotFoundException("AOC-ROTP-CS.sln not found walking up from " + AppContext.BaseDirectory);
    }

    private static string EmitDir => Path.Combine(RepoRoot(), "src", "Aoc.GameServer", "Protocol", "Emit");

    /// <summary>Files holding embedded capture payloads. Three storage forms exist in the
    /// wild (base64/hex decode sites, hex byte initializers, and plain DECIMAL byte
    /// initializers - the ch19 probes): flag any of them, plus any typed byte[] with
    /// >= 16 byte literals (the NameUpdateBunch 16-byte prefix).</summary>
    private static List<string> CaptureBearingFiles()
    {
        var hits = new List<string>();
        var hexBytes = new System.Text.RegularExpressions.Regex(@"0x[0-9A-Fa-f]{2}\s*(,|\))");
        var typedArrays = new System.Text.RegularExpressions.Regex(@"byte\[\]\s*\w+\s*=\s*[\[{]([^\]}]+)[\]}]");
        foreach (string file in Directory.EnumerateFiles(EmitDir, "*.cs"))
        {
            string src = File.ReadAllText(file);
            bool flagged = src.Contains("FromBase64String", StringComparison.Ordinal)
                || src.Contains("FromHexString", StringComparison.Ordinal)
                || hexBytes.Matches(src).Count >= 16;
            if (!flagged)
            {
                foreach (System.Text.RegularExpressions.Match m in typedArrays.Matches(src))
                {
                    int count = m.Groups[1].Value.Split(',')
                        .Count(item => IsByteLiteral(item.Trim()));
                    if (count >= 16) { flagged = true; break; }
                }
            }
            if (flagged) { hits.Add(Path.GetFileName(file)); }
        }
        return hits;
    }

    private static bool IsByteLiteral(string s)
    {
        if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            return byte.TryParse(s[2..], System.Globalization.NumberStyles.HexNumber, null, out _);
        }
        return byte.TryParse(s, out _);
    }

    private static HashSet<string> DeclaredSources()
    {
        // Ledger Source values are type names; capture files are named <Type>.cs -
        // PcPostOpenPropertyEmitter.cs / NameUpdateBunch.cs carry embedded values in the
        // emitter itself, which the ledger names the same way.
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (LedgerEntry e in ConversionLedger.DefaultPath.Concat(ConversionLedger.GateOffOrDead))
        {
            set.Add(e.Source + ".cs");
        }
        return set;
    }

    [Fact]
    public void EveryCaptureBearingEmitFile_IsDeclaredInLedger()
    {
        var declared = DeclaredSources();
        var undeclared = CaptureBearingFiles().Where(f => !declared.Contains(f)).ToList();
        Assert.True(
            undeclared.Count == 0,
            $"UNDECLARED captured-bytes sources in Protocol/Emit: {string.Join(", ", undeclared)}. "
            + "A new splice must NOT ship without a ConversionLedger entry + a conversion phase. "
            + "If this is a conversion, delete the probe instead of declaring it.");
    }

    [Fact]
    public void EveryLedgerEntry_StillPointsAtARealCaptureSource()
    {
        var existing = CaptureBearingFiles();
        var stale = DeclaredSources().Where(f => !existing.Contains(f)).ToList();
        Assert.True(
            stale.Count == 0,
            $"ConversionLedger entries no longer match capture-bearing files: {string.Join(", ", stale)}. "
            + "A conversion deleted the bytes - remove the ledger entry in the SAME commit (the baseline may drop too).");
    }

    [Fact]
    public void DefaultPathDebt_NeverGrows()
    {
        long current = ConversionLedger.DefaultPathDebtBits();
        Assert.True(
            current <= ConversionLedger.BaselineDefaultPathDebtBits,
            $"default-path captured debt grew: {current} > baseline {ConversionLedger.BaselineDefaultPathDebtBits}. "
            + "The ratchet only moves DOWN. Raising the baseline requires an explicit user decision.");
    }

    [Fact]
    public void Baseline_IsPinned_AtZero_TheG5ClosedForm()
    {
        // G5 (round 106, 2026-11-21): the conversion program CLOSED - the r63 audit measured
        // 536,875 default-path captured bits; the r63-r105b arc converted every region
        // live-proven and the G5 deletions moved the probes to reader-side test oracles, so
        // BOTH lists are EMPTY and the pair is pinned at ZERO. Restoring any nonzero value is
        // an explicit user decision (the ratchet is one-way; PLAN governance).
        long current = ConversionLedger.DefaultPathDebtBits();
        Assert.True(
            current <= ConversionLedger.BaselineDefaultPathDebtBits,
            $"debt ({current}) vs baseline ({ConversionLedger.BaselineDefaultPathDebtBits}): the closed ledger must read ZERO.");
        Assert.Equal(0, ConversionLedger.DefaultPathDebtBits());
        Assert.Equal(0, ConversionLedger.BaselineDefaultPathDebtBits);
    }

    [Fact]
    public void DefaultPath_Regions_AreNamedProvenanceRegions()
    {
        var regionConsts = typeof(EmissionProvenance.Regions)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Select(f => (string?)f.GetValue(null))
            .Where(v => v is not null)
            .ToHashSet(StringComparer.Ordinal);
        var unknown = ConversionLedger.DefaultPath.Where(e => !regionConsts.Contains(e.Region)).Select(e => e.Region).ToList();
        Assert.True(unknown.Count == 0, $"DefaultPath ledger regions outside EmissionProvenance.Regions: {string.Join(", ", unknown)}");
    }

    [Fact]
    public void NoConvertedEntry_RidesTheDefaultPathList()
    {
        // A Converted region ships generative bytes: the entry leaves the ledger with the
        // probe. Its lingering here would hide the win from the completeness scan.
        var converted = ConversionLedger.DefaultPath.Where(e => e.State == LedgerState.Converted).ToList();
        Assert.True(converted.Count == 0, $"Converted entries must be REMOVED with their probes: {string.Join(", ", converted.Select(e => e.Region))}");
    }

    [Fact]
    public void EveryProbeCopyingFile_TagsProvenance_OrHasAStillNeededExemption()
    {
        var probeUsage = new System.Text.RegularExpressions.Regex(@"\w+Probe\.");
        var violations = new List<string>();
        var exemptions = new HashSet<string>(ConversionLedger.ProxyTagExemptions, StringComparer.Ordinal);
        var usedExemptions = new List<string>();
        foreach (string file in Directory.EnumerateFiles(EmitDir, "*.cs"))
        {
            string name = Path.GetFileName(file);
            if (name.EndsWith("Probe.cs", StringComparison.Ordinal)) { continue; }   // the stores, not the copiers
            string src = File.ReadAllText(file);
            // G5: comment mentions of oracle probes (the moved-capture provenance notes) are
            // not byte-copies - scan CODE only for the probe-reference shape.
            string codeOnly = string.Join("\n", src.Split('\n')
                .Select(l => { int c = l.IndexOf("//", StringComparison.Ordinal); return c >= 0 ? l[..c] : l; }));
            if (!probeUsage.IsMatch(codeOnly)) { continue; }
            if (src.Contains("EmissionProvenance", StringComparison.Ordinal)) { continue; }
            if (exemptions.Contains(name)) { usedExemptions.Add(name); continue; }
            violations.Add(name);
        }
        var staleExemptions = exemptions.Except(usedExemptions).ToList();
        Assert.True(
            violations.Count == 0 && staleExemptions.Count == 0,
            $"probe-copying files without provenance tags: [{string.Join(", ", violations)}]; "
            + $"stale proxy exemptions (the file no longer references a probe - remove it from the ledger): [{string.Join(", ", staleExemptions)}].");
    }
}
