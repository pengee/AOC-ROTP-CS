namespace Aoc.DocTests
{
    /// <summary>Locates the repo and enumerates docs/ for the documentation tests.</summary>
    internal static class DocRepo
    {
        public static string RepoRoot { get; } = FindRepoRoot();

        public static string DocsDir => Path.Combine(RepoRoot, "docs");

        /// <summary>Walks up from CWD and the test binary location until AOC-ROTP-CS.sln is found.</summary>
        private static string FindRepoRoot()
        {
            foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            {
                for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
                {
                    if (File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.sln")))
                        return dir.FullName;
                }
            }
            throw new InvalidOperationException(
                "AOC-ROTP-CS.sln not found walking up from CWD or the test binary location.");
        }

        /// <summary>
        /// Resolution bases for backticked path tokens: repo root, docs/, src/, and each
        /// src/&lt;project&gt;/ directory — docs write paths repo-relative, docs-relative,
        /// src-relative, or project-relative.
        /// </summary>
        public static string[] ResolutionBases()
        {
            var bases = new List<string> { RepoRoot, DocsDir, Path.Combine(RepoRoot, "src") };
            var src = Path.Combine(RepoRoot, "src");
            if (Directory.Exists(src))
                foreach (var project in Directory.GetDirectories(src))
                    bases.Add(project);
            return bases.ToArray();
        }

        /// <summary>All markdown files under docs/ except docs/archive/ (read-only history).</summary>
        public static IEnumerable<string> NonArchiveMdFiles()
        {
            var archive = Path.Combine(DocsDir, "archive") + Path.DirectorySeparatorChar;
            return Directory.EnumerateFiles(DocsDir, "*.md", SearchOption.AllDirectories)
                .Where(f => !f.StartsWith(archive, StringComparison.OrdinalIgnoreCase))
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase);
        }

        public static string RelativeToRepo(string path) =>
            Path.GetRelativePath(RepoRoot, path).Replace('\\', '/');
    }
}
