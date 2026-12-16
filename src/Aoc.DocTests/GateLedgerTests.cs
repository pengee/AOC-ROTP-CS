using System.Text.RegularExpressions;

namespace Aoc.DocTests
{
    /// <summary>
    /// `docs/STATUS.md` "## Env-var gates (single owner)" is the declared single owner of the gate
    /// ledger (docs/DOX_AGENTS.md), so the ledger must not drift from the gates the binary actually
    /// reads. The gate universe is discovered FROM THE SOURCE - the CommandLineArgs enum in
    /// src/Aoc.GameServer/GameServerHost.cs plus every pure-name "AOC_*" string literal in src/
    /// (the direct Environment.GetEnvironmentVariable reads and the consts holding those names) -
    /// and checked in both directions: no undocumented gate, no live row naming a gate the source
    /// no longer has. Retired gates stay readable as struck-through/removed rows.
    /// </summary>
    public class GateLedgerTests
    {
        /// <summary>Source literals that look like gates but are not.</summary>
        private static readonly string[] NotGates =
        {
            "AOC_KNOB", // AbilityCatalogTests.cs - a synthetic argv name, never read by the host
        };

        private static string StatusPath => Path.Combine(DocRepo.DocsDir, "STATUS.md");

        [Fact]
        public void EveryGateIsDocumentedInStatus()
        {
            var section = GateSection();
            var missing = AllGates()
                .Where(g => !section.Contains(g, StringComparison.Ordinal))
                .OrderBy(g => g, StringComparer.Ordinal)
                .ToList();

            Assert.True(missing.Count == 0,
                "Undocumented operator gates - add a row to docs/STATUS.md '## Env-var gates (single owner)':\n" +
                string.Join('\n', missing));
        }

        [Fact]
        public void EveryLiveGateRowNamesAGateThatExists()
        {
            var gates = AllGates();
            var failures = new List<string>();

            foreach (var line in GateSection().Split('\n'))
            {
                var trimmed = line.Trim();
                if (!trimmed.StartsWith("|")) continue;

                var cells = trimmed.Split('|');
                if (cells.Length < 4) continue;                       // not a data row
                var first = cells[1];
                if (first.Contains("Var", StringComparison.Ordinal)) continue;   // header row
                if (first.Replace("-", "").Replace(" ", "").Length == 0) continue; // separator row

                var rowIsRetired =
                    trimmed.Contains("~~", StringComparison.Ordinal) ||
                    trimmed.Contains("removed", StringComparison.OrdinalIgnoreCase) ||
                    trimmed.Contains("retired", StringComparison.OrdinalIgnoreCase);

                foreach (Match m in Regex.Matches(first, @"\b(AOC_[A-Za-z0-9_]+|SPAWN_REPLAY)\b"))
                {
                    var name = m.Groups[1].Value;
                    if (gates.Contains(name) || rowIsRetired) continue;
                    failures.Add($"{name} (row: {first.Trim()})");
                }
            }

            Assert.True(failures.Count == 0,
                "docs/STATUS.md gate rows naming a gate that no longer exists in the source " +
                "(delete the row, or mark it removed/retired):\n" + string.Join('\n', failures));
        }

        // --- helpers ---

        /// <summary>The "## Env-var gates (single owner)" section of docs/STATUS.md (up to the next H2).</summary>
        private static string GateSection()
        {
            var lines = File.ReadAllLines(StatusPath);
            var start = Array.FindIndex(lines, l => l.StartsWith("## Env-var gates", StringComparison.Ordinal));
            Assert.True(start >= 0, "docs/STATUS.md must keep a '## Env-var gates (single owner)' section.");
            var end = Array.FindIndex(lines, start + 1, l => l.StartsWith("## ", StringComparison.Ordinal));
            if (end < 0) end = lines.Length;
            return string.Join('\n', lines[start..end]);
        }

        private static HashSet<string> AllGates()
        {
            var gates = new HashSet<string>(StringComparer.Ordinal);
            foreach (var name in EnumGates()) gates.Add(name);
            foreach (var name in LiteralGates()) gates.Add(name);
            foreach (var not in NotGates) gates.Remove(not);
            return gates;
        }

        /// <summary>Members of GameServerHost.CommandLineArgs - the CLI-first gate registry.</summary>
        private static IEnumerable<string> EnumGates()
        {
            var host = Path.Combine(DocRepo.RepoRoot, "src", "Aoc.GameServer", "GameServerHost.cs");
            var lines = File.ReadAllLines(host);
            var start = Array.FindIndex(lines, l => l.Contains("enum CommandLineArgs", StringComparison.Ordinal));
            Assert.True(start >= 0, "GameServerHost.cs must keep the CommandLineArgs gate enum.");
            var end = Array.FindIndex(lines, start + 1, l => l.Trim() == "}");
            Assert.True(end > start, "Unterminated CommandLineArgs enum in GameServerHost.cs.");

            foreach (var line in lines[(start + 1)..end])
            {
                var code = line.Split("//")[0];
                foreach (var token in code.Split(','))
                {
                    var t = token.Trim();
                    if (Regex.IsMatch(t, "^[A-Za-z_][A-Za-z0-9_]*$")) yield return t;
                }
            }
        }

        /// <summary>
        /// Pure-name "AOC_*" string literals anywhere in src/ - the gates read straight from the
        /// environment (Environment.GetEnvironmentVariable, or a const holding the name).
        /// </summary>
        private static IEnumerable<string> LiteralGates()
        {
            var src = Path.Combine(DocRepo.RepoRoot, "src");
            var names = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var file in Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories))
            {
                var rel = file[src.Length..];
                if (rel.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") ||
                    rel.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")) continue;

                foreach (Match m in Regex.Matches(File.ReadAllText(file), "\"(AOC_[A-Za-z0-9_]+)\""))
                    names.Add(m.Groups[1].Value);
            }
            return names;
        }
    }
}
