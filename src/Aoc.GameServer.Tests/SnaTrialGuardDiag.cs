// Stage 1 (2026-09-20, SNA-false-positive-fix plan) — SNA trial validation evidence.
//
// The unconditional SNA trial (GtContentPath.WalkMerged) false-positives on groups
// whose content does NOT start with an SNA (ch13 ord4: the client's applies read
// blocks from bit 0, NO SNA entry; the trial consumed 581 bits and broke 16 oracle
// windows, oracle 904/904 → 888/904). This diag dumps the trial's
// ReadSerializeNewActor values (actor/archetype/level/transform) for the 16
// regressed windows' groups + the ch117 seq955 group (the real SNA), and checks
// the guard's discrimination: the real SNAs' archetypes ∈ the capture's surveyed
// archetype set (actor_archetype_survey.tsv); the false SNAs' archetypes = garbage.
// Also: trial outcomes + archetypes for ALL merged groups (the survey-completeness
// check).
//
// Output → Debugging/output/sna_trial_guard_diag.txt (never hard-fails).

using Aoc.GameServer.Replay;
using Aoc.GameServer.Tracing;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    [Collection("FullCorpus")]
    public class SnaTrialGuardDiag(ITestOutputHelper output, FullCorpusFixture corpus)
    {
        private static readonly string RealTracePath = ResolveRealTracePath();

        private static string ResolveRealTracePath()
        {
            foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
            {
                for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                {
                    if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                    {
                        return Path.Combine(d.FullName, "ClientLogs", "x64dbg_TraceExecLogger.txt");
                    }
                }
            }
            return Path.Combine(Path.GetTempPath(), "x64dbg_TraceExecLogger.txt");
        }

        private static string ResolveRepoOutput(string fileName)
        {
            foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
            {
                for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                {
                    if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                    {
                        string outDir = Path.Combine(d.FullName, "Debugging", "output");
                        Directory.CreateDirectory(outDir);
                        return Path.Combine(d.FullName, outDir, fileName);
                    }
                }
            }
            return Path.Combine(Path.GetTempPath(), fileName);
        }

        /// <summary>The capture's surveyed archetype set: distinct archetypes from the
        /// survey's REAL actor channels (ch ≥ 3 — ch0/1/2 rows are misaligned ASCII
        /// fragments). TSV columns: channel bits exportBits actor srv rnd archetype level
        /// — the archetype is cols[6]. This is the guard's known-set candidate.</summary>
        private static HashSet<string> SurveyedArchetypes(string surveyPath, int minChannel)
        {
            var set = new HashSet<string>();
            foreach (string line in File.ReadAllLines(surveyPath).Skip(1))
            {
                var cols = line.Split('\t');
                if (cols.Length < 7) continue;
                if (!int.TryParse(cols[0], out int ch) || ch < minChannel) continue;
                if (cols[6].StartsWith("0x")) set.Add(cols[6]);
            }
            return set;
        }

        /// <summary>The capture's surveyed LEVEL GUIDs: distinct nonzero levels from the
        /// survey's REAL actor channels (ch ≥ 3). The real level dominates (269/274 reads =
        /// 0xE42F6AFE6AC5E219). The widened guard's second signal.</summary>
        private static HashSet<string> SurveyedLevels(string surveyPath, int minChannel)
        {
            var set = new HashSet<string>();
            foreach (string line in File.ReadAllLines(surveyPath).Skip(1))
            {
                var cols = line.Split('\t');
                if (cols.Length < 8) continue;
                if (!int.TryParse(cols[0], out int ch) || ch < minChannel) continue;
                if (cols[7].StartsWith("0x") && cols[7] != "0x0000000000000000") set.Add(cols[7]);
            }
            return set;
        }

        /// <summary>The widened guard: archetype ∈ surveyed set OR level ∈ surveyed level
        /// set, plus all three GUIDs valid (ObjectId != 0).</summary>
        private static bool WidenedGuard(SerializeNewActorHeader sna, HashSet<string> archs, HashSet<string> levels)
        {
            string arch = $"0x{sna.Archetype.ObjectId:X16}";
            string lvl = $"0x{sna.Level.ObjectId:X16}";
            return sna.Actor.ObjectId != 0 && sna.Archetype.ObjectId != 0 && sna.Level.ObjectId != 0
                && (archs.Contains(arch) || levels.Contains(lvl));
        }

        [Fact]
        public void Dump_SnaTrial_ValidationEvidence()
        {
            // The trace is archived when absent (the P6.0a convention); the re-capture (P6.3)
            // restores the fixed path and this diag un-skips automatically.
            if (!File.Exists(RealTracePath))
            {
                output.WriteLine($"SKIP: real trace missing (archived per the P6.0a convention): {RealTracePath}");
                return;
            }
            ReplayData replay = corpus.Replay;

            var (events, _) = ClientTraceReader.ParseFileWithStats(RealTracePath);
            List<ClientTraceEvent> evList = events.ToList();
            ClientTraceAlignment alignment = ClientTraceAligner.Align(replay, evList, corpus.Walks);

            GtContentPath.GtMergedResult mergedResult = new();
            GtContentPath.WalkReplay(replay, mergedResult);
            var mergedByEnd = new Dictionary<(int, int), GtContentPath.GtMergedBunch>();
            foreach (var m in mergedResult.Merged)
                if (!mergedByEnd.ContainsKey((m.FinalPktIdx, m.FinalBunchIdx)))
                    mergedByEnd[(m.FinalPktIdx, m.FinalBunchIdx)] = m;

            string repoRoot = Path.GetDirectoryName(ResolveRepoOutput("probe"))!;
            var knownSet = SurveyedArchetypes(Path.Combine(repoRoot, "actor_archetype_survey.tsv"), 3);
            var knownAny = SurveyedArchetypes(Path.Combine(repoRoot, "actor_archetype_survey.tsv"), 0);

            var lines = new List<string>();
            lines.Add("SNA trial validation evidence (2026-09-20, SNA-false-positive-fix plan)");
            lines.Add($"merged groups: {mergedResult.Merged.Count}; surveyed archetypes: ch>=3 {knownSet.Count}, any ch {knownAny.Count}");
            lines.Add("");

            // The 16 regressed windows (fh oracle 888/904) + the ch117 seq955 real-SNA group.
            var targets = new List<(int Ch, int Ord, int Pkt)>
            {
                (3, 3, -1), (13, 4, -1), (20, 6, -1), (13, 9, -1), (157, 5, -1), (13, 11, -1),
                (138, 5, -1), (226, 3, -1), (174, 3, -1), (175, 3, -1), (201, 3, -1), (196, 3, -1),
                (270, 3, -1), (258, 3, -1), (262, 3, -1), (13, 15, -1), (117, -1, 687),
                // The 13 remaining gt-block-missing windows (oracle 891/904 post-guard).
                (121, 30, -1), (343, 1, -1), (122, 38, -1), (123, 24, -1), (127, 17, -1),
                (121, 36, -1), (143, 18, -1), (125, 32, -1), (122, 49, -1), (123, 36, -1),
                (121, 48, -1), (123, 39, -1),
            };

            foreach (var (ch, ord, pkt) in targets)
            {
                lines.Add($"════════ ch{ch} ord{ord} pkt{pkt} ════════");
                var rows = pkt >= 0
                    ? alignment.Bunches.Where(r => r.Channel == ch && r.ReplayPktIdx == pkt).ToList()
                    : alignment.Bunches.Where(r => r.Channel == ch && r.Ordinal == ord).ToList();
                if (rows.Count == 0) { lines.Add("NO ALIGNMENT ROW"); lines.Add(""); continue; }
                ClientBunchAlignment row = rows[0];
                if (!mergedByEnd.TryGetValue((row.ReplayPktIdx, row.ReplayBunchIdx), out var mb))
                {
                    lines.Add("NO MERGED BUNCH for (pkt, bunchIdx)");
                    lines.Add("");
                    continue;
                }
                lines.Add($"merged: ch{mb.Ch} pkt{mb.FinalPktIdx} seq{mb.ChSeq} totalBits={mb.TotalBits} " +
                    $"snaAttempted={mb.SnaSkipAttempted} snaAccepted={mb.SnaSkipAccepted} snaBits={mb.SnaBits} failCount={mb.FailCount} blocks={mb.Blocks.Count}");

                // The trial's SNA read on the merged content (what the trial would consume).
                if (mb.MergedBytes is not null)
                {
                    var r = new Ue5BitReader(mb.MergedBytes, mb.TotalBits);
                    r.SetBunchEnd(mb.TotalBits);
                    try
                    {
                        SerializeNewActorHeader sna = SpawnHeaderReader.ReadSerializeNewActor(ref r);
                        string arch = $"0x{sna.Archetype.ObjectId:X16}";
                        bool inSet = knownSet.Contains(arch) || knownAny.Contains(arch);
                        lines.Add($"  trial SNA: end={r.Position}/{mb.TotalBits} actor=0x{sna.Actor.ObjectId:X16} " +
                            $"archetype={arch} level=0x{sna.Level.ObjectId:X16} " +
                            $"loc={sna.Transform.Location.Has} rot={sna.Transform.Rotation.Has} " +
                            $"scale={sna.Transform.Scale.Has} vel={sna.Transform.Velocity.Has} " +
                            $"archetypeInSurveySet={inSet} overflowed={r.Overflowed}");
                    }
                    catch (Exception ex)
                    {
                        lines.Add($"  trial SNA: EXCEPTION {ex.GetType().Name}: {ex.Message}");
                    }
                }
                lines.Add("");
            }

            // ALL merged groups: trial outcome + archetype membership (survey completeness).
            lines.Add("════════ ALL merged groups: trial archetype vs surveyed set ════════");
            var outcomeByArch = new Dictionary<(string Arch, bool InSet), (int Accepted, int Rejected, int NotAttempted)>();
            var archValues = new Dictionary<string, int>();
            foreach (GtContentPath.GtMergedBunch m in mergedResult.Merged)
            {
                string arch = "(no-bytes)";
                if (m.MergedBytes is not null)
                {
                    var r = new Ue5BitReader(m.MergedBytes, m.TotalBits);
                    r.SetBunchEnd(m.TotalBits);
                    try
                    {
                        SerializeNewActorHeader sna = SpawnHeaderReader.ReadSerializeNewActor(ref r);
                        arch = $"0x{sna.Archetype.ObjectId:X16}";
                    }
                    catch { arch = "(exception)"; }
                }
                bool inSet = knownAny.Contains(arch);
                archValues[arch] = archValues.GetValueOrDefault(arch) + 1;
                var key = (arch, inSet);
                var cur = outcomeByArch.GetValueOrDefault(key);
                if (!m.SnaSkipAttempted) cur.NotAttempted++;
                else if (m.SnaSkipAccepted) cur.Accepted++;
                else cur.Rejected++;
                outcomeByArch[key] = cur;
            }
            lines.Add("archetype (16-hex, low-64 of the trial's 2nd GUID) → groups by trial outcome:");
            foreach (var kv in outcomeByArch.OrderByDescending(k => k.Value.Accepted + k.Value.Rejected + k.Value.NotAttempted).Take(20))
            {
                lines.Add($"  {kv.Key.Arch} inSet={kv.Key.InSet}: accepted={kv.Value.Accepted} rejected={kv.Value.Rejected} notAttempted={kv.Value.NotAttempted}");
            }
            lines.Add($"distinct trial archetypes: {archValues.Count}; in-survey-set groups: {archValues.Where(kv => knownAny.Contains(kv.Key)).Sum(kv => kv.Value)}");

            // Guard simulation: how many of the 16 regressed windows would the guard fix?
            lines.Add("");
            lines.Add("guard simulation (accept only when archetype ∈ surveyed set):");
            int wouldFix = 0, wouldBreak = 0;
            foreach (var (ch, ord, pkt) in targets)
            {
                var rows = pkt >= 0
                    ? alignment.Bunches.Where(r => r.Channel == ch && r.ReplayPktIdx == pkt).ToList()
                    : alignment.Bunches.Where(r => r.Channel == ch && r.Ordinal == ord).ToList();
                if (rows.Count == 0) continue;
                ClientBunchAlignment row = rows[0];
                if (!mergedByEnd.TryGetValue((row.ReplayPktIdx, row.ReplayBunchIdx), out var mb)) continue;
                if (mb.MergedBytes is null) continue;
                var r = new Ue5BitReader(mb.MergedBytes, mb.TotalBits);
                r.SetBunchEnd(mb.TotalBits);
                try
                {
                    SerializeNewActorHeader sna = SpawnHeaderReader.ReadSerializeNewActor(ref r);
                    string arch = $"0x{sna.Archetype.ObjectId:X16}";
                    bool inSet = knownSet.Contains(arch) || knownAny.Contains(arch);
                    // The oracle-verified labels: ch117 seq955 = REAL (SNA entry in trace);
                    // the 16 others = FALSE POSITIVES (no SNA entry, client reads from bit 0);
                    // the 13 post-guard windows = REAL (the client's RCP starts at 468 = the
                    // SNA's size — ch123 ord24 verified; the same family).
                    bool isReal = (pkt == 687 && ch == 117) ||
                        ch is 121 or 122 or 123 or 125 or 127 or 143 or 343;
                    if (!isReal && inSet) wouldBreak++;
                    if (isReal && inSet) wouldFix++;
                    lines.Add($"  ch{ch} pkt{pkt}: arch={arch} inSet={inSet} label={(isReal ? "REAL" : "false-positive")} → guard {(inSet ? "ACCEPTS" : "rejects")}");
                }
                catch (Exception ex)
                {
                    lines.Add($"  ch{ch} pkt{pkt}: EXCEPTION {ex.GetType().Name}");
                }
            }
            lines.Add($"guard discrimination: REAL accepted={wouldFix}, false-positives still accepted={wouldBreak}");
            lines.Add(wouldBreak == 0
                ? "  → the archetype set DISCRIMINATES: all 16 false-positive SNAs rejected, the real SNA accepted"
                : "  → the archetype set does NOT discriminate: widen with the ServerId signal");

            // Widened-guard simulation over ALL merged groups: verdict (arch ∈ set OR
            // level ∈ level-set, + all GUIDs valid) vs the actual trial outcome.
            var levelSet = SurveyedLevels(Path.Combine(repoRoot, "actor_archetype_survey.tsv"), 3);
            lines.Add($"surveyed levels (ch>=3): {levelSet.Count}");
            int wAcceptActualAccept = 0, wRejectActualAccept = 0, wAcceptActualReject = 0, wRejectActualReject = 0;
            foreach (GtContentPath.GtMergedBunch m in mergedResult.Merged)
            {
                if (m.MergedBytes is null) continue;
                var r = new Ue5BitReader(m.MergedBytes, m.TotalBits);
                r.SetBunchEnd(m.TotalBits);
                bool guard;
                try
                {
                    SerializeNewActorHeader sna = SpawnHeaderReader.ReadSerializeNewActor(ref r);
                    guard = WidenedGuard(sna, knownSet, levelSet);
                }
                catch { guard = false; }
                bool actual = m.SnaSkipAccepted;
                if (guard && actual) wAcceptActualAccept++;
                else if (!guard && actual) wRejectActualAccept++;
                else if (guard && !actual) wAcceptActualReject++;
                else wRejectActualReject++;
            }
            lines.Add("widened-guard simulation (all merged groups):");
            lines.Add($"  guard=accept & actual=accept: {wAcceptActualAccept}");
            lines.Add($"  guard=reject & actual=accept (remaining false positives): {wRejectActualAccept}");
            lines.Add($"  guard=accept & actual=reject (false negatives to fix): {wAcceptActualReject}");
            lines.Add($"  guard=reject & actual=reject: {wRejectActualReject}");

            string outPath = ResolveRepoOutput("sna_trial_guard_diag.txt");
            File.WriteAllLines(outPath, lines);
            foreach (string l in lines.Take(50)) output.WriteLine(l);
            Assert.True(true);
        }
    }
}
