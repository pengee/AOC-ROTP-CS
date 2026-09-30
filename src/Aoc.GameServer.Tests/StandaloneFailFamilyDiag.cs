using Aoc.GameServer.Replay;
using Aoc.GameServer.Tracing;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// P6.1c follow-on (2026-09-29): the 1-GUID SNA fix drove the merged raw-group
    /// fails 113 → 1, but the standalone (non-fragment) real-fail count stayed 241.
    /// This diag names the standalone family: dump the failing bunches' identity +
    /// content, and run the fh-grammar FitDecode (the same Stage-2 decode the merged
    /// raw groups get) over each — if they are the same update-bunch (property-stream)
    /// family, the decode profile will match the merged one's signature.
    /// </summary>
    [Collection("FullCorpus")]
    public class StandaloneFailFamilyDiag
    {
        private readonly FullCorpusFixture corpus;
        private readonly ITestOutputHelper output;

        public StandaloneFailFamilyDiag(FullCorpusFixture corpus, ITestOutputHelper output)
        {
            this.corpus = corpus;
            this.output = output;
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
                        return Path.Combine(outDir, fileName);
                    }
                }
            }
            return Path.Combine(Path.GetTempPath(), fileName);
        }

        private static string ResolveTracePath()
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

        /// <summary>Stage-2 fh-grammar walk (identical to ReplayM7RedecodeScan.FitDecode).</summary>
        private static (string Outcome, string Why, int Entries, int EndBit) FitDecode(byte[] payload, int totalBits, int maxHandle)
        {
            var r = new Ue5BitReader(payload, totalBits);
            r.SetBunchEnd(totalBits);
            int entries = 0;
            while (!r.Overflowed && r.RemainingBits >= 1)
            {
                int entryStart = r.Position;
                uint handle = r.ReadSerializeInt((uint)maxHandle);
                if (r.Overflowed)
                    return ("near-fit", $"reader exhausted mid-handle @{entryStart} (entry {entries})", entries, entryStart);
                if (handle >= (uint)maxHandle)
                    return ("fail", $"terminator {handle} >= Max {maxHandle} @{entryStart}, {r.RemainingBits}b trailing (entry {entries})", entries, entryStart);
                ulong? pb = r.ReadSip();
                if (pb is null)
                    return ("near-fit", $"reader exhausted mid-NumPayloadBits @{r.Position} (entry {entries})", entries, entryStart);
                if (pb.Value > (ulong)r.RemainingBits)
                    return ("fail", $"declared payload {pb.Value} > remaining {r.RemainingBits} @{r.Position} (entry {entries}, handle {handle})", entries, entryStart);
                r.Position += (int)pb.Value;
                entries++;
            }
            return ("fit", $"exhausted cleanly, {entries} entries", entries, r.Position);
        }

        [Fact]
        public void Diag_StandaloneFailFamily_LocateAndDecode()
        {
            ReplayData replay = corpus.Replay;
            GtContentPath.GtMergedResult merged = new();
            IReadOnlyList<GtPacketWalk> walks = GtContentPath.WalkReplay(replay, merged);

            // The SNA trial gate uses actorBefore (the pre-walk actor state); replicate it
            // here to know which standalone bunches the trial skipped (established actor).
            var (traceEvents, _) = ClientTraceReader.ParseFileWithStats(ResolveTracePath());
            var chMax = new Dictionary<int, int>();
            int curTCh = -1;
            uint? curS = null, curC = null;
            foreach (var ev in traceEvents)
            {
                if (ev.Kind == ClientTraceKind.BunchHeader)
                {
                    if (curTCh >= 0 && curS is { } s && curC is { } c) chMax[curTCh] = (int)(s + 1 + c);
                    curTCh = ev.Channel.HasValue ? (int)ev.Channel.Value : -1;
                    curS = null; curC = null;
                    continue;
                }
                if (ev.Kind == ClientTraceKind.FhHandle && curTCh >= 0)
                {
                    if (ev.RangeStart is { } rs) curS = rs;
                    if (ev.RangeCount is { } rc) curC = rc;
                }
            }
            if (curTCh >= 0 && curS is { } s2 && curC is { } c2) chMax[curTCh] = (int)(s2 + 1 + c2);

            var fails = new List<(GtBunchRecord B, ReplayPacket Pkt, int ContentBits, int WktIdx)>();
            var openFragChannels = new HashSet<int>();
            foreach (GtPacketWalk w in walks)
            {
                var fragIdx = new HashSet<int>();
                foreach (GtBunchRecord gb in w.Bunches)
                {
                    if (gb.PartialInit || gb.PartialFinal) fragIdx.Add(gb.BunchIdx);
                    if (gb.PartialInit) openFragChannels.Add(gb.Channel);
                    else if (gb.PartialFinal) openFragChannels.Remove(gb.Channel);
                }
                foreach (GtBunchRecord gb in w.Bunches)
                {
                    if (fragIdx.Contains(gb.BunchIdx) || openFragChannels.Contains(gb.Channel)) continue;
                    if (gb.FailCount > 0)
                    {
                        int contentBits = gb.ContentBunchEndBit - gb.ContentStartBit - gb.ExportBits;
                        fails.Add((gb, replay.Packets[w.PktIdx], contentBits, w.PktIdx));
                    }
                }
            }

            var lines = new List<string>
            {
                "P6.1c follow-on: standalone real-fail family locate + fh-grammar decode",
                $"standalone failing bunches: {fails.Count}",
            };

            // FitDecode each failing bunch's content region with the trace-Max.
            var outcomes = new List<(GtBunchRecord B, string Outcome, string Why, int ContentBits, int WktIdx)>();
            foreach (var (b, pkt, contentBits, wkt) in fails)
            {
                if (contentBits <= 0 || contentBits > 65536 * 8)
                {
                    outcomes.Add((b, "no-content", $"contentBits={contentBits}", contentBits, wkt));
                    continue;
                }
                int contentStart = b.ContentStartBit + b.ExportBits;
                int bound = Math.Min(contentStart + contentBits, pkt.Raw.Length * 8);
                if (contentStart >= bound)
                {
                    outcomes.Add((b, "no-content", $"contentStart {contentStart} >= bound {bound}", contentBits, wkt));
                    continue;
                }
                byte[] payload = CopyBits(pkt.Raw, contentStart, bound - contentStart);
                bool hasMax = chMax.TryGetValue(b.Channel, out int mx);
                var (outcome0, why, entries, endBit) = FitDecode(payload, bound - contentStart, hasMax ? mx : 2);
                string outcome = !hasMax ? $"max-unknown/{outcome0}" : outcome0;
                outcomes.Add((b, outcome, $"{(hasMax ? $"Max={mx}" : "Max=default2")} entries={entries} end={endBit}/{bound - contentStart}: {why}", contentBits, wkt));
            }

            lines.Add("");
            lines.Add("fh-grammar FitDecode distribution (standalone failing bunches):");
            foreach (var g in outcomes.GroupBy(o => o.Outcome).OrderByDescending(g => g.Count()))
                lines.Add($"  {g.Key}: {g.Count()}");
            lines.Add("");
            lines.Add("failing bunches (first 30) — identity + decode outcome:");
            foreach (var (b, outcome, why, contentBits, wkt) in outcomes.Take(30))
            {
                lines.Add($"  ch{b.Channel} pkt{wkt} seq{b.CheckSeq} bits={contentBits} init={b.PartialInit} fin={b.PartialFinal} firstFail={b.FirstFailReason}: {outcome} — {why}");
            }
            lines.Add("");
            lines.Add("first 3 failing bunches' content hex:");
            foreach (var (b, _, _, contentBits, wkt) in outcomes.Take(3))
            {
                if (contentBits <= 0 || contentBits > 65536 * 8) continue;
                int contentStart = b.ContentStartBit + b.ExportBits;
                int bound = Math.Min(contentStart + contentBits, wkt >= 0 && wkt < replay.Packets.Count ? replay.Packets[wkt].Raw.Length * 8 : 0);
                if (contentStart >= bound) continue;
                byte[] payload = CopyBits(replay.Packets[wkt].Raw, contentStart, bound - contentStart);
                lines.Add($"  ch{b.Channel} pkt{wkt} seq{b.CheckSeq}: {Convert.ToHexString(payload)[..Math.Min(160, Convert.ToHexString(payload).Length)]}");
            }

            string outPath = ResolveRepoOutput("standalone_fail_family.txt");
            File.WriteAllLines(outPath, lines);
            foreach (string l in lines.Take(50)) output.WriteLine(l);
            Assert.True(true);
        }

        /// <summary>Copy bitCount bits starting at startBit (LSB-first packed).</summary>
        private static byte[] CopyBits(byte[] raw, int startBit, int bitCount)
        {
            if (startBit < 0) startBit = 0;
            byte[] outBytes = new byte[(bitCount + 7) >> 3];
            for (int i = 0; i < bitCount; i++)
            {
                int src = startBit + i;
                if (src >= raw.Length * 8) break;
                if ((raw[src >> 3] >> (src & 7) & 1) != 0)
                    outBytes[i >> 3] |= (byte)(1 << (i & 7));
            }
            return outBytes;
        }
    }
}
