namespace Aoc.DocTests
{
    /// <summary>
    /// Governance backstop for the milestone/plan roadmap (docs/DOX_AGENTS.md milestone-governance
    /// rule): the roadmap is the single owner of "current milestone/phase". These tests fail the build
    /// if the roadmap drifts out of the required shape, mirroring DocPathTests / RegressionGuards.
    /// </summary>
    public class RoadmapInvariants
    {
        private static string RoadmapPath =>
            Path.Combine(DocRepo.DocsDir, "plans", "PLAN - Roadmap.md");

        [Fact]
        public void RoadmapExists()
        {
            Assert.True(File.Exists(RoadmapPath),
                $"docs/plans/PLAN - Roadmap.md must exist (milestone source-of-truth). Missing: {RoadmapPath}");
        }

        [Fact]
        public void RoadmapHasStatusHeader()
        {
            string text = File.ReadAllText(RoadmapPath);
            Assert.True(text.Contains("> **Status:**"),
                "Roadmap must carry a DOX status header (ACTIVE|BLOCKED|DONE).");
        }

        [Fact]
        public void RoadmapHasUnifiedMilestoneTable()
        {
            string[] lines = File.ReadAllLines(RoadmapPath);
            int headerIdx = -1;
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].StartsWith("|") &&
                    lines[i].Contains("ID") &&
                    lines[i].Contains("Status") &&
                    lines[i].Contains("DoD"))
                {
                    headerIdx = i;
                    break;
                }
            }

            Assert.True(headerIdx >= 0,
                "Roadmap must contain a unified milestone table whose header row has ID, Status, and DoD columns.");

            // Collect data rows (consecutive '| ... |' lines after the header, skipping the separator).
            int rows = 0;
            for (int i = headerIdx + 1; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (!line.StartsWith("|")) break;
                if (line.Replace(" ", "").Replace("-", "").StartsWith("||")) continue; // separator row
                string[] cells = line.Split('|').Skip(1).Where(c => c.Trim().Length > 0).ToArray();
                Assert.True(cells.Length >= 6,
                    $"Milestone row must have at least 6 columns (ID, Title, Legacy, Status, Depends, DoD): '{line}'");
                rows++;
            }

            Assert.True(rows >= 1, "Unified milestone table must list at least one milestone row.");
        }

        [Fact]
        public void RoadmapReconcilesLegacyLabels()
        {
            string text = File.ReadAllText(RoadmapPath);
            bool hasMappingSection = text.Split('\n')
                .Any(l => l.StartsWith("##") &&
                          (l.Contains("Legacy") || l.Contains("Mapping") || l.Contains("alias") || l.Contains("Alias")));
            Assert.True(hasMappingSection,
                "Roadmap must reconcile the Phase vs M naming schemes in a dedicated legacy-labels/mapping section.");
        }
    }
}
