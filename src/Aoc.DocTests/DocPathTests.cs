using System.Text.RegularExpressions;

namespace Aoc.DocTests
{
    /// <summary>
    /// Dangling references are a build failure (docs/INDEX.md convention 5, docs/DOX_AGENTS.md
    /// local contract): every backticked repo-relative path in non-archive docs must resolve
    /// against the repo root, docs/, src/, or some src/&lt;project&gt;/ directory.
    /// </summary>
    public class DocPathTests
    {
        // Tokens that look like paths but are not repo-relative files that must exist.
        private static readonly string[] ExactWhitelist =
        {
            // Outside this repo (parent repo / absolute path on the analysis machine):
            "AOC/AGENTS.md",
            "D:/DEV/AOC/GameFiles/Game/AOC/Binaries/Win64/AOCClient-Win64-Shipping.exe",
            // Runtime-generated (created by Aoc.Server on startup, not committed):
            "data/emulator.db",
            "src/Aoc.Server/certs/server.pem",
            // Prose shorthand, not paths:
            "idx/cnt",
            "Verra_World_Master/PersistentLevel",
            // Forward references: declared NEW by archive/PLAN - Emit Character Appearance.md;
            // remove these entries once the files land.
            "src/Aoc.Server/Resources/pawn_appearance_payload.bin",
            "src/Aoc.GameServer.Tests/PawnV3BlockGeneratorTests.cs",
        };

        private static readonly string[] PrefixWhitelist =
        {
            "ClientLogs/",          // live client log dumps (external, session-dependent)
            "AOC-ROTP/",            // legacy C++ tree (outside this repo)
            "src/protocol/tools/",  // legacy C++ tool paths
            "fixtures/",            // legacy C++ fixtures
            "Debugging/output/",    // regenerable tool output (gitignored)
            // Parent-workspace (D:\DEV\AOC) analysis artifacts referenced by RE plan docs —
            // siblings of this repo, present only on the analysis machine:
            "Decompile/",           // decompiled launcher/Patcher C#
            "SDK/",                 // Dumper-7 class/struct/enum dumps
            "Extracted/",           // cooked-asset / config exports + the client DMP
            "GameFiles/",           // the shipped game tree (exe, paks)
            "work/",                // scratch (IDB copies, parsed idmap) — not committed
        };

        [Fact]
        public void AllBacktickedPathTokensResolve()
        {
            var bases = DocRepo.ResolutionBases();
            var failures = new List<string>();

            foreach (var file in DocRepo.NonArchiveMdFiles())
            {
                var rel = DocRepo.RelativeToRepo(file);
                var lines = File.ReadAllLines(file);
                foreach (var (lineNo, token) in ExtractTokens(lines))
                {
                    var path = Normalize(token);
                    if (path is null) continue;
                    if (ExactWhitelist.Contains(path)) continue;
                    if (PrefixWhitelist.Any(p => path.StartsWith(p, StringComparison.OrdinalIgnoreCase))) continue;
                    if (!Resolves(bases, path))
                        failures.Add($"{rel}:{lineNo}: `{token}`");
                }
            }

            Assert.True(failures.Count == 0,
                "Dangling doc path references (must resolve from repo root, docs/, src/, or src/<project>/):\n" +
                string.Join('\n', failures));
        }

        /// <summary>
        /// docs/INDEX.md promises to list every file under docs/ (docs/DOX_AGENTS.md local contract).
        /// A file is listed when its file name appears in INDEX.md, or when a backticked glob in
        /// INDEX.md (e.g. `ida/sub_*.txt`) matches its docs/-relative path.
        /// </summary>
        [Fact]
        public void EveryDocsFileIsListedInIndex()
        {
            var indexFile = Path.Combine(DocRepo.DocsDir, "INDEX.md");
            var index = File.ReadAllText(indexFile);

            var globs = Regex.Matches(index, @"`([^`]*[*?][^`]*)`")
                .Select(m => m.Groups[1].Value)
                .ToList();

            var missing = new List<string>();
            foreach (var file in Directory.EnumerateFiles(DocRepo.DocsDir, "*", SearchOption.AllDirectories))
            {
                if (string.Equals(Path.GetFileName(file), "INDEX.md", StringComparison.OrdinalIgnoreCase))
                    continue; // the index does not list itself
                var name = Path.GetFileName(file);
                var rel = Path.GetRelativePath(DocRepo.DocsDir, file).Replace('\\', '/');
                if (index.Contains(name, StringComparison.OrdinalIgnoreCase)) continue;
                if (globs.Any(g => GlobMatches(g, rel))) continue;
                missing.Add(rel);
            }

            Assert.True(missing.Count == 0,
                "Files under docs/ not listed in docs/INDEX.md:\n" + string.Join('\n', missing));
        }

        // --- helpers ---

        /// <summary>Backticked tokens on prose (non-fenced) lines, with 1-based line numbers.</summary>
        private static IEnumerable<(int Line, string Token)> ExtractTokens(string[] lines)
        {
            var inFence = false;
            for (var i = 0; i < lines.Length; i++)
            {
                if (lines[i].TrimStart().StartsWith("```"))
                {
                    inFence = !inFence;
                    continue;
                }
                if (inFence) continue;
                foreach (Match m in Regex.Matches(lines[i], @"`([^`\n]+)`"))
                    yield return (i + 1, m.Groups[1].Value);
            }
        }

        /// <summary>
        /// Reduces a token to a repo-relative path, or null when the token is not a checkable path:
        /// skips non-path prose (no separator, absolute, quoted, digit-leading, brace/percent/ellipsis
        /// content) and strips a <c>:Symbol</c>/<c>:NNN</c> suffix from the last segment only.
        /// </summary>
        private static string? Normalize(string token)
        {
            var t = token;

            var lastSep = Math.Max(t.LastIndexOf('/'), t.LastIndexOf('\\'));
            if (lastSep >= 0)
            {
                var colon = t.IndexOf(':', lastSep + 1);
                if (colon >= 0) t = t[..colon];
            }

            if (string.IsNullOrWhiteSpace(t)) return null;
            if (t.Contains("**")) return null;
            if (t.Contains(' ') || t.Contains('{') || t.Contains('<') || t.Contains('%') || t.Contains('…')) return null;
            if (t[0] is '/' or '"' or (>= '0' and <= '9')) return null;
            if (!t.Contains('/') && !t.Contains('\\')) return null;
            return t.Replace('\\', '/');
        }

        private static bool Resolves(string[] bases, string token)
        {
            if (token.Contains('*') || token.Contains('?'))
            {
                var idx = token.LastIndexOf('/');
                var dirPart = idx >= 0 ? token[..idx] : "";
                var filePart = idx >= 0 ? token[(idx + 1)..] : token;
                return bases.Any(b =>
                {
                    var dir = Path.Combine(b, dirPart);
                    return Directory.Exists(dir) && Directory.EnumerateFiles(dir, filePart).Any();
                });
            }
            return bases.Any(b => Path.Exists(Path.Combine(b, token)));
        }

        private static bool GlobMatches(string glob, string relativePath)
        {
            var pattern = "^" + Regex.Escape(glob).Replace("\\*", ".*").Replace("\\?", ".") + "$";
            return Regex.IsMatch(relativePath, pattern, RegexOptions.IgnoreCase);
        }
    }
}
