using Aoc.GameServer.Replay;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Phase 6 P6.2a — Mode-A decode sweep (exploratory, never hard-fails).
    ///
    /// Trace ground truth (pawn_block_trailing.txt): the client's property loop consumed
    /// EVERY pawn spawn block to exhaustion (FieldHeader pos==total per block) and only
    /// blk6 emitted Mode-B FH events — so A1 + blk1-5 are the MODE-A path: fixed-width
    /// SI(handle, max(2,TableCount)) + chunked SIP(NumPayloadBits) + value, terminate on
    /// reader exhaustion, unmappable handles' values consumed-and-dropped.
    ///
    /// This diag sweeps the fixed handle width over each block payload and reports which
    /// width yields an exhaustion-clean decode (end == declared, no overrun), with the
    /// property list (handle, NPB) for the winning widths.
    ///
    /// Output: Debugging/output/pawn_mode_a_sweep.txt.
    /// </summary>
    [Collection("FullCorpus")]
    public class PawnModeADecodeDiag
    {
        private readonly ITestOutputHelper _output;
        private readonly FullCorpusFixture _fixture;

        public PawnModeADecodeDiag(FullCorpusFixture fixture, ITestOutputHelper output)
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

        private static (int End, bool Overrun, List<(uint H, int Npb)> Props) DecodeModeA(
            byte[] pay, int declared, int width)
        {
            var r = new Ue5BitReader(pay, pay.Length * 8);
            r.SetBunchEnd(pay.Length * 8);
            var props = new List<(uint, int)>();
            int guard = 0;
            while (!r.Overflowed && r.RemainingBits >= width && r.Position < declared && guard++ < 512)
            {
                uint h = (uint)r.ReadBits(width);
                ulong? npb = r.ReadSip();
                if (npb is null) return (r.Position, true, props);
                if (npb.Value > (ulong)r.RemainingBits) return (r.Position, true, props);
                props.Add((h, (int)npb.Value));
                r.Position += (int)npb.Value;
            }
            return (r.Position, r.Position != declared, props);
        }

        [Fact]
        public void Diag_PawnBlocks_ModeASweep()
        {
            ReplayData replay = _fixture.Replay;
            var mergedResult = new GtContentPath.GtMergedResult();
            GtContentPath.WalkReplay(replay, mergedResult);

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("=== Pawn blocks: Mode-A fixed-width handle sweep (P6.2a) ===");
            sb.AppendLine("grammar per entry: [w-bit handle][chunked SIP nBits][nBits bits] to exhaustion");

            foreach (int ch in new[] { 78, 94, 111 })
            {
                var spawn = mergedResult.Merged.Where(m => m.Ch == ch).OrderBy(m => m.ChSeq).FirstOrDefault();
                if (spawn is null) { sb.AppendLine($"--- ch{ch}: none"); continue; }
                sb.AppendLine($"--- ch{ch}: spawn ChSeq={spawn.ChSeq}");
                foreach (var b in spawn.Blocks)
                {
                    if (spawn.BlockPayloads.Count <= b.BlockIdx || spawn.BlockPayloads[b.BlockIdx] is not byte[] pay)
                        continue;
                    int declared = b.PayloadBits;
                    sb.AppendLine($"  blk{b.BlockIdx} {b.Type} declared={declared}");
                    for (int w = 1; w <= 12; w++)
                    {
                        var (end, overrun, props) = DecodeModeA(pay, declared, w);
                        bool clean = end == declared && !overrun;
                        string mark = clean ? " <== CLEAN" : "";
                        sb.AppendLine($"    w={w}: end={end}/{declared} overrun={overrun} props={props.Count}{mark}");
                        if (clean && props.Count > 0 && props.Count <= 24)
                        {
                            foreach (var (h, npb) in props)
                                sb.AppendLine($"      H{h} npb={npb}");
                        }
                    }
                }
            }

            string outPath = Path.Combine(RepoRoot, "Debugging", "output", "pawn_mode_a_sweep.txt");
            File.WriteAllText(outPath, sb.ToString());
            _output.WriteLine($"report: {outPath}");
            foreach (string line in sb.ToString().Split('\n').Take(45)) _output.WriteLine(line.TrimEnd());
            Assert.True(true);
        }
    }
}
