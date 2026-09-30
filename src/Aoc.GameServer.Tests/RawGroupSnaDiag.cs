using Aoc.GameServer.Replay;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Phase 6 P6.1c diagnostic (exploratory — never hard-fails): the 113 failing raw-group
    /// walks (SNA trial rejected + the V3 walk BdbOverflow) — decode the SNA prelude at bit 0
    /// of each group's merged content and dump the 3 GUIDs + validity.
    ///
    /// Hypothesis: the raw groups = secondary/sub-object actor-opens whose archetypes are not
    /// in the SNA survey's 63-value set (the same mechanism as the 85-false-negative recovery
    /// via the level signal, 2026-09-20) — if their archetype GUIDs are real (the component
    /// classes' CDOs), extending KnownArchetypeObjectIds lets the trial accept them and the
    /// V3 walk runs; garbage archetypes stay rejected (the 2026-09-20 SNA-false-positive rule).
    ///
    /// Output: Debugging/output/raw_group_sna.txt.
    /// </summary>
    [Collection("FullCorpus")]
    public class RawGroupSnaDiag
    {
        private readonly ITestOutputHelper _output;
        private readonly FullCorpusFixture _fixture;

        public RawGroupSnaDiag(FullCorpusFixture fixture, ITestOutputHelper output)
        {
            _fixture = fixture;
            _output = output;
        }

        private static string RepoRoot
        {
            get
            {
                foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                {
                    for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                    {
                        if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                            return d.FullName;
                    }
                }

                return AppContext.BaseDirectory;
            }
        }

        [Fact]
        public void Diag_RawGroupSnaGuids()
        {
            ReplayData replay = _fixture.Replay;
            var mergedResult = new GtContentPath.GtMergedResult();
            GtContentPath.WalkReplay(replay, mergedResult);

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("=== Raw-group SNA GUID decode (Phase 6 P6.1c) ===");

            var archetypeHistogram = new SortedDictionary<string, int>();
            int valid = 0, invalid = 0, dumped = 0;
            foreach (var mb in mergedResult.Merged)
            {
                if (mb.SnaSkipAccepted || mb.FailCount == 0 || mb.MergedBytes is null)
                    continue; // only the failing RAW (trial-rejected) groups

                var reader = new Ue5BitReader(mb.MergedBytes, mb.TotalBits);
                var sna = SpawnHeaderReader.ReadSerializeNewActor(ref reader);
                bool ok = SpawnHeaderReader.IsValidSpawnHeader(sna);
                if (ok) valid++; else invalid++;

                string archKey = $"{sna.Archetype.ObjectId:x8}";
                archetypeHistogram[archKey] = archetypeHistogram.TryGetValue(archKey, out int v) ? v + 1 : 1;

                if (dumped < 20)
                {
                    dumped++;
                    sb.AppendLine($"  ch{mb.Ch} seq{mb.ChSeq} bits={mb.TotalBits} frags={mb.Fragments.Count} blocks={mb.Blocks.Count} fails={mb.FailCount} valid={ok}");
                    sb.AppendLine($"    actor=0x{sna.Actor.ObjectId:x16} (srv={sna.Actor.ServerId} rnd={sna.Actor.Randomizer})");
                    sb.AppendLine($"    arch =0x{sna.Archetype.ObjectId:x16} (srv={sna.Archetype.ServerId} rnd={sna.Archetype.Randomizer})");
                    sb.AppendLine($"    level=0x{sna.Level.ObjectId:x16} (srv={sna.Level.ServerId} rnd={sna.Level.Randomizer})");
                    sb.AppendLine($"    archGuidValid={sna.Archetype.IsValid} levelGuidValid={sna.Level.IsValid} actorGuidValid={sna.Actor.IsValid}");
                    sb.AppendLine($"    sna reader end={reader.Position}/{mb.TotalBits} overflow={reader.Overflowed}");

                    // For the valid-GUID sub-family (real SNAs the trial rejected): dump the
                    // FULL content so the SNA end + confirming-block failure can be hand-decoded.
                    if (ok && mb.TotalBits <= 3200)
                    {
                        sb.AppendLine($"    full content: {Convert.ToHexString(mb.MergedBytes)}");
                    }
                    else if (mb.TotalBits <= 400)
                    {
                        // The 209-bit family: dump the whole content (tiny) for hand-decoding.
                        sb.AppendLine($"    full content: {Convert.ToHexString(mb.MergedBytes)}");
                    }
                }
            }

            sb.AppendLine();
            sb.AppendLine($"failing raw groups decoded: {valid + invalid} (valid={valid}, invalid={invalid})");
            sb.AppendLine("archetype ObjectId histogram (low 64): " +
                string.Join(", ", archetypeHistogram.OrderByDescending(kv => kv.Value).Select(kv => $"0x{kv.Key} x{kv.Value}")));

            string outPath = Path.Combine(RepoRoot, "Debugging", "output", "raw_group_sna.txt");
            File.WriteAllText(outPath, sb.ToString());
            _output.WriteLine($"report: {outPath}");
            _output.WriteLine(sb.ToString());

            Assert.True(true);
        }
    }
}
