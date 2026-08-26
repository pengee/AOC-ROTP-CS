using System.Text.RegularExpressions;

namespace Aoc.DocTests
{
    /// <summary>
    /// Guards the regression cases documented in docs/STATUS.md (audit 2026-08, C1–C3): a
    /// corrected/superseded claim may not reappear as current prose without a supersession
    /// marker nearby. See docs/INDEX.md conventions 2 and 4.
    /// </summary>
    public class RegressionGuards
    {
        // Words that mark a line (or its ±3-line neighborhood) as supersession context.
        private static readonly string[] Markers =
            { "supersed", "wrong", "corrected", "resolved", "conflict", "retired" };

        /// <summary>
        /// C1: the "7 bytes" custom-field claim is corrected (<c>ScCustomFieldBits = 48</c>);
        /// only prose within ±3 lines of a supersession marker may mention it.
        /// </summary>
        [Fact]
        public void GamePacket_SevenByteClaimOnlyNearSupersessionMarkers()
        {
            var lines = File.ReadAllLines(Path.Combine(DocRepo.DocsDir, "wire", "Game_Packet_Wire_Format.md"));
            Assert.Contains(lines, l => l.Contains("ScCustomFieldBits = 48"));

            var prose = ProseMask(lines);
            var failures = new List<string>();
            for (var i = 0; i < lines.Length; i++)
            {
                if (!prose[i]) continue;
                if (!lines[i].Contains("7 bytes")) continue;
                if (WindowHasMarker(lines, i)) continue;
                failures.Add((i + 1).ToString());
            }

            Assert.True(failures.Count == 0,
                "Game_Packet_Wire_Format.md mentions '7 bytes' without a supersession marker within ±3 lines at line(s): " +
                string.Join(", ", failures));
        }

        /// <summary>
        /// C2: the dual V3 anchors (4140 client-exact / 4126 fixture-walker) and their arithmetic
        /// (4140 − 14) stay documented in the canonical grammar.
        /// </summary>
        [Fact]
        public void ReplicationGrammar_DualV3AnchorsWithArithmetic()
        {
            var text = File.ReadAllText(Path.Combine(DocRepo.DocsDir, "wire", "ReplicationGrammar.md"));
            Assert.Contains("4140", text);
            Assert.Contains("4126", text);

            var line = text.Split('\n').FirstOrDefault(l =>
                Regex.IsMatch(l, @"4126.*4140") &&
                Regex.IsMatch(l, @"4140\s*[-−–—]\s*14"));
            Assert.NotNull(line);
        }

        /// <summary>
        /// C3: "No block-level SIP" (any case) may appear in non-archive prose only inside a
        /// <c>## Superseded</c> section or within ±3 lines of a supersession marker.
        /// </summary>
        [Fact]
        public void NoBlockLevelSipOnlyInSupersessionContext()
        {
            foreach (var file in DocRepo.NonArchiveMdFiles())
            {
                var rel = DocRepo.RelativeToRepo(file);
                var lines = File.ReadAllLines(file);
                var prose = ProseMask(lines);
                var h2 = CurrentH2(lines);
                var failures = new List<string>();
                for (var i = 0; i < lines.Length; i++)
                {
                    if (!prose[i]) continue;
                    if (!lines[i].Contains("No block-level SIP", StringComparison.OrdinalIgnoreCase)) continue;
                    var inSuperseded = h2[i].StartsWith("## Superseded", StringComparison.OrdinalIgnoreCase);
                    if (inSuperseded || WindowHasMarker(lines, i)) continue;
                    failures.Add((i + 1).ToString());
                }
                Assert.True(failures.Count == 0,
                    $"{rel} asserts 'No block-level SIP' outside supersession context at line(s): " +
                    string.Join(", ", failures));
            }
        }

        // --- helpers ---

        private static bool HasMarker(string line) =>
            Markers.Any(m => line.Contains(m, StringComparison.OrdinalIgnoreCase));

        private static bool WindowHasMarker(string[] lines, int i)
        {
            for (var j = Math.Max(0, i - 3); j <= Math.Min(lines.Length - 1, i + 3); j++)
                if (HasMarker(lines[j])) return true;
            return false;
        }

        /// <summary>True per line for prose (outside ``` fences); fence delimiter lines are not prose.</summary>
        private static bool[] ProseMask(string[] lines)
        {
            var mask = new bool[lines.Length];
            var inFence = false;
            for (var i = 0; i < lines.Length; i++)
            {
                if (lines[i].TrimStart().StartsWith("```"))
                    inFence = !inFence;
                else
                    mask[i] = !inFence;
            }
            return mask;
        }

        /// <summary>The current H2 heading (exact text, e.g. "## Superseded") in effect at each line.</summary>
        private static string[] CurrentH2(string[] lines)
        {
            var h2 = new string[lines.Length];
            var inFence = false;
            var current = "";
            for (var i = 0; i < lines.Length; i++)
            {
                var trimmed = lines[i].TrimStart();
                if (trimmed.StartsWith("```"))
                    inFence = !inFence;
                else if (!inFence && trimmed.StartsWith("## "))
                    current = trimmed;
                h2[i] = current;
            }
            return h2;
        }
    }
}
