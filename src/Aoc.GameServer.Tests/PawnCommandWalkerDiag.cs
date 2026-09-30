using Aoc.GameServer.Replay;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Phase 6 P6.2a — the A1/channel-actor + stably-named block payload grammar test
    /// (exploratory, never hard-fails). Hypothesis (ReplicationGrammar.md, PreInit):
    /// the block payload = [discard 1 bit]{ [SIP cmd; 0 = clean END][SIP nBits][nBits bits] }*
    /// (the sub_44E55B0 command-table walker; fa-changelist memory: "[SIP handle][SIP
    /// subLen][sub-reader] pairs, 0=end"). Runs the walker over each pawn spawn block's
    /// payload, with and without the leading discard bit, and reports exhaustion behavior.
    ///
    /// Output: Debugging/output/pawn_command_walker.txt.
    /// </summary>
    [Collection("FullCorpus")]
    public class PawnCommandWalkerDiag
    {
        private readonly ITestOutputHelper _output;
        private readonly FullCorpusFixture _fixture;

        public PawnCommandWalkerDiag(FullCorpusFixture fixture, ITestOutputHelper output)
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

        /// <summary>Walk [SIP cmd; 0=end][SIP nBits][nBits bits] pairs; returns the element log.</summary>
        private static (int End, bool Overflow, List<string> Elements) WalkCommands(
            byte[] pay, int startBit, int declaredEnd, bool discardFirst)
        {
            var r = new Ue5BitReader(pay, pay.Length * 8);
            r.SetBunchEnd(pay.Length * 8);
            r.Position = startBit;
            var elements = new List<string>();
            if (discardFirst)
            {
                if (r.RemainingBits < 1) return (r.Position, r.Overflowed, elements);
                r.ReadBit();
            }
            int guard = 0;
            while (!r.Overflowed && r.Position < declaredEnd && guard++ < 64)
            {
                int elStart = r.Position;
                ulong? cmd = r.ReadSip();
                if (cmd is null) return (r.Position, r.Overflowed, elements);
                if (cmd.Value == 0)
                {
                    elements.Add($"END cmd=0 @{elStart}");
                    return (r.Position, r.Overflowed, elements);
                }
                ulong? nBits = r.ReadSip();
                if (nBits is null) return (r.Position, r.Overflowed, elements);
                if (nBits.Value > (ulong)r.RemainingBits)
                {
                    elements.Add($"cmd={cmd} nBits={nBits} OVERRUN @{elStart}");
                    return (r.Position, r.Overflowed, elements);
                }
                // first 16 bits of the element body, hex, for shape recognition
                int take = (int)Math.Min(nBits.Value, 32);
                ulong body = r.ReadBits(take);
                r.Position -= take;
                elements.Add($"cmd={cmd} nBits={nBits} @{elStart} body~{body:X}");
                r.Position += (int)nBits.Value;
            }
            return (r.Position, r.Overflowed, elements);
        }

        [Fact]
        public void Diag_PawnBlocks_CommandWalker()
        {
            ReplayData replay = _fixture.Replay;
            var mergedResult = new GtContentPath.GtMergedResult();
            GtContentPath.WalkReplay(replay, mergedResult);

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("=== Pawn blocks vs the command-table walker (P6.2a) ===");
            sb.AppendLine("grammar: [discard 1?]{ [SIP cmd; 0=END][SIP nBits][nBits bits] }* to declared end");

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
                    foreach (bool discard in new[] { true, false })
                    {
                        var (end, ovf, elements) = WalkCommands(pay, 0, declared, discard);
                        sb.AppendLine($"    discard={discard}: end={end}/{declared} overflow={ovf} elements={elements.Count}");
                        foreach (string e in elements.Take(10))
                            sb.AppendLine($"      {e}");
                    }
                }
            }

            string outPath = Path.Combine(RepoRoot, "Debugging", "output", "pawn_command_walker.txt");
            File.WriteAllText(outPath, sb.ToString());
            _output.WriteLine($"report: {outPath}");
            foreach (string line in sb.ToString().Split('\n').Take(40)) _output.WriteLine(line.TrimEnd());
            Assert.True(true);
        }
    }
}
