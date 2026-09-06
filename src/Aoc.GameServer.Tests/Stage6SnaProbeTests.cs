// Stage 6 (2026-09-06) — SNA-prelude hypothesis probe.
//
// The desync population (bucket B, 219/224 regions) shows the client's first
// content-block Pos is non-zero (508..680 bits observed) in bunches with NO
// export bits, and ±span shifts never match (framing drift ruled out).
//
// Hypothesis: actor-OPEN bunches carry a SerializeNewActor (SNA) prelude at
// the head of the bunch data span — 3x 128-bit IntrepidNetGUIDs (actor /
// archetype / level) + the spawn-transform tail (loc/rot/scale/vel via the
// sub_4285F10 / sub_1D30010 vector codec). The client's channel
// actor-resolution path (sub_3F2A2A0, before the ReadContentBlockPayload
// loop) consumes it; the client's reader Pos at the first block entry is
// therefore the SNA length. The GT walk currently starts its block walk at
// the span head and parses the SNA bits as blocks → the 30% BdbOverflow.
//
// Grammar source: SpawnHeaderReader (IDA-grounded, byte-faithful on the
// genuine PC capture; NO residual after the transform).
//
// This probe measures, offline (no trace needed), for every open actor-channel
// bunch: SNA parse success + length, and the block-walk FailCount/overflow
// when the walk starts at the SNA end instead of the span head.
// Diagnostic by repo convention: writes a report, never hard-fails.

using System.Text;
using Aoc.GameServer.Replay;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using ParsedOuterHeader = Aoc.Protocol.Wire.PacketParser.ParsedOuterHeader;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class Stage6SnaProbeTests(ITestOutputHelper output)
    {
        private static readonly string FixturePath =
            Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");

        [Fact]
        public void Probe_SnaPrelude()
        {
            Assert.True(File.Exists(FixturePath), $"fixture missing: {FixturePath}");
            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);

            int closed = 0, ctrlOpen = 0;
            int open = 0, snaOk = 0, snaFail = 0;
            var lenHist = new Dictionary<int, int>();
            int oldFailBunches = 0, newFailBunches = 0;
            long oldOverflow = 0, newOverflow = 0;
            long oldBlocks = 0, newBlocks = 0;
            var examples = new List<string>();
            var failExamples = new List<string>();
            var openDump = new List<string>();
            var targetedDump = new List<string>();
            // Targeted bunches from the desync probe examples (client first pos > 0, no exports):
            //   pkt22 b1 (client [508,1045]), pkt237 b1 ([680,…]), pkt136 b1 ([519]),
            //   pkt258 b1 ([680,…]), pkt421 b1 ([680,…]).
            var targeted = new (int Pkt, int Bunch)[] { (22, 1), (237, 1), (136, 1), (258, 1), (421, 1) };
            // Overflow totals over the SNA-ok open bunches (to correct the corpus numbers).
            long fixedOldOverflow = 0, fixedNewOverflow = 0;

            // Corpus-wide overflow totals over all walked bunches.
            long corpusOverflowOld = 0;
            long corpusBlocksOld = 0;

            foreach (int i in Enumerable.Range(0, replay!.Packets.Count))
            {
                ReplayPacket rp = replay.Packets[i];
                if (rp.BunchBits == 0) continue;
                ParsedOuterHeader outer = PacketParser.ParseOuterHeader(rp.Raw, PacketDirection.ServerToClient);
                if (!outer.Ok) continue;
                int walkEnd = Math.Min(outer.BunchStreamStartBit + rp.BunchBits, outer.TotalBits);

                var hdrs = new List<(int Ch, int CS, int BDB, bool Exp, bool Open)>();
                Ue5BitReader hr = new Ue5BitReader(rp.Raw, outer.TotalBits) { Position = outer.BunchStreamStartBit };
                while (hr.Position < walkEnd)
                {
                    ParsedBunch? b = PacketParser.ParseBunchHeader(ref hr, walkEnd, enforceChannelCap: false);
                    if (b is null) break;
                    if (b.Channel > GtPacketPath.SaneChannelMax) break;
                    hdrs.Add(((int)b.Channel, b.DataStartBit, (int)b.BunchDataBits, b.HasPackageMapExports, b.IsOpen));
                    int next = b.DataStartBit + (int)b.BunchDataBits;
                    if (next > walkEnd) break;
                    hr.Position = next;
                }

                // Current GT walk (blocks start at span head, post export strip).
                var (bunches, blocks) = GtContentPath.WalkPacket(rp);

                for (int bi = 0; bi < hdrs.Count && bi < bunches.Count; bi++)
                {
                    (int ch, int cs, int bdb, bool exp, bool isOpen) = hdrs[bi];
                    if (bdb <= 0) continue;

                    GtBunchRecord oldRec = bunches[bi];
                    long bOldOverflow = blocks
                        .Where(x => x.BunchIdx == bi && x.FailReason == GtBlockFailReason.BdbOverflow)
                        .Count();
                    corpusOverflowOld += bOldOverflow;
                    corpusBlocksOld += oldRec.BlockCount;

                    // Targeted desync examples (may be open or closed).
                    if (targeted.Any(t => t.Pkt == i && t.Bunch == bi))
                    {
                        int bound0 = Math.Min(cs + bdb, walkEnd);
                        int st0 = cs;
                        int strip0 = exp ? PartialReassembler.StripExportSection(rp.Raw, cs, cs + bdb, null, ch) : 0;
                        if (strip0 > 0) st0 += strip0;
                        (bool Ok, int End, string? Desc) th = TrySna(rp.Raw, outer.TotalBits, cs, bound0);
                        (bool Ok, int End, string? Desc) ts = strip0 > 0
                            ? TrySna(rp.Raw, outer.TotalBits, st0, bound0)
                            : (Ok: false, End: -1, Desc: null);

                        // Detailed GT block walk for targeted bunches.
                        var detailBlocks = new List<string>();
                        {
                            Ue5BitReader dr = new Ue5BitReader(rp.Raw, outer.TotalBits) { Position = st0 };
                            dr.SetBunchEnd(bound0);
                            int dbIdx = 0;
                            while (dr.Position < bound0 && dbIdx < 25)
                            {
                                int dbBefore = dr.Position;
                                ContentBlockReader.ContentBlock? dbn = ContentBlockReader.ReadBlock(
                                    ref dr, capturePayload: true, forceUnconditionalGuid: true);
                                if (dbn is null)
                                {
                                    detailBlocks.Add($"  GTblock[{dbIdx}] NULL@{dbBefore}");
                                    break;
                                }
                                var dbv = dbn.Value;
                                detailBlocks.Add(
                                    $"  GTblock[{dbIdx}] {dbv.Type} sn={dbv.StablyNamed} del={dbv.ObjectDeleted} " +
                                    $"subG={dbv.SubGuid.ObjectId:X16} payload={dbv.PayloadBits} " +
                                    $"consumed={dbv.ConsumedBits} start={dbBefore}({(dbBefore - cs)} rel) end={dr.Position}");
                                dbIdx++;
                            }
                        }

                        // Hex head of the bunch data span (first 80 bytes).
                        int headBytes = Math.Min(80, (bdb + 7) / 8);
                        byte[] head = new byte[headBytes];
                        Array.Copy(rp.Raw, cs / 8, head, 0, headBytes);
                        string hexHead = BitConverter.ToString(head).Replace("-", " ");

                        targetedDump.Add(
                            $"  pkt{i} b{bi} ch{ch} open={isOpen} bdb={bdb} exp={exp} stripped={strip0} " +
                            $"snaHead={(th.Ok ? (th.End - cs) + "b" : "-")} " +
                            $"snaPost={(ts.Ok ? (ts.End - cs) + "b" : "-")} " +
                            $"oldFails={oldRec.FailCount} oldBlocks={oldRec.BlockCount}\n" +
                            $"    head[{headBytes}B]={hexHead}\n" +
                            string.Join("\n", detailBlocks));
                    }

                    if (!isOpen) { closed++; continue; }
                    if (ch < 3) { ctrlOpen++; continue; }
                    open++;

                    int bound = Math.Min(cs + bdb, walkEnd);

                    // SNA parse from span head (post export strip, if any).
                    int start = cs;
                    int stripped = 0;
                    if (exp)
                    {
                        stripped = PartialReassembler.StripExportSection(rp.Raw, cs, cs + bdb, null, ch);
                        if (stripped > 0) start += stripped;
                    }
                    int snaEnd = -1;
                    string? desc = null;
                    (bool Ok, int End, string? Desc) headTry = TrySna(rp.Raw, outer.TotalBits, cs, bound);
                    (bool Ok, int End, string? Desc) stripTry = (stripped > 0)
                        ? TrySna(rp.Raw, outer.TotalBits, start, bound)
                        : (false, -1, null);
                    if (headTry.Ok) { snaEnd = headTry.End; desc = headTry.Desc; }
                    else if (stripTry.Ok) { snaEnd = stripTry.End; desc = stripTry.Desc + " [post-strip]"; }

                    openDump.Add($"  pkt{i} b{bi} ch{ch} bdb={bdb} exp={exp} stripped={stripped} " +
                                 $"snaHead={(headTry.Ok ? headTry.End - cs + "b" : "-")} " +
                                 $"snaPost={(stripTry.Ok ? stripTry.End - cs + "b" : "-")} " +
                                 $"oldFails={oldRec.FailCount}");

                    if (snaEnd < 0)
                    {
                        snaFail++;
                        if (failExamples.Count < 15)
                            failExamples.Add($"  pkt{i} b{bi} ch{ch} bdb={bdb} exp={exp} stripped={stripped} SNA-FAIL (old fails={oldRec.FailCount})");
                        continue;
                    }
                    snaOk++;
                    int len = snaEnd - cs;
                    lenHist[len] = lenHist.GetValueOrDefault(len) + 1;
                    if (oldRec.FailCount > 0) oldFailBunches++;

                    // New walk: blocks start at the SNA end.
                    (int nBlocks, int nFails, long nOverflow) = WalkFrom(rp.Raw, outer.TotalBits, snaEnd, bound);
                    newBlocks += nBlocks;
                    oldBlocks += oldRec.BlockCount;
                    newOverflow += nOverflow;
                    fixedOldOverflow += bOldOverflow;
                    fixedNewOverflow += nOverflow;
                    if (nFails > 0) newFailBunches++;

                    if (examples.Count < 15)
                        examples.Add($"  pkt{i} b{bi} ch{ch} bdb={bdb} exp={exp} sna={len}b " +
                                     $"old(fails={oldRec.FailCount},blocks={oldRec.BlockCount}) " +
                                     $"new(fails={nFails},blocks={nBlocks}) :: {desc}");
                }
            }

            var sb = new StringBuilder();
            sb.AppendLine("=== Stage 6 — SNA-prelude probe (2026-09-06) ===");
            sb.AppendLine();
            sb.AppendLine($"bunches (BDB>0): open(actor ch)={open}  closed={closed}  open(ctrl ch<3)={ctrlOpen}");
            sb.AppendLine($"  SNA parse ok   : {snaOk}");
            sb.AppendLine($"  SNA parse FAIL : {snaFail}");
            sb.AppendLine("  SNA length histogram (bits, span-head relative):");
            foreach (var kv in lenHist.OrderByDescending(kv => kv.Value).Take(15))
                sb.AppendLine($"    {kv.Key,6}b : x{kv.Value}");
            sb.AppendLine();
            sb.AppendLine($"open bunches with fails:  old walk={oldFailBunches}  new walk (from SNA end)={newFailBunches}");
            sb.AppendLine($"blocks walked (open):      old={oldBlocks}  new={newBlocks}");
            sb.AppendLine($"BdbOverflow blocks (open): old={oldOverflow}  new={newOverflow}");
            sb.AppendLine();
            long corpusNew = corpusOverflowOld - fixedOldOverflow + fixedNewOverflow;
            double pct = (double)corpusNew / Math.Max(1, corpusBlocksOld) * 100;
            sb.AppendLine($"CORPUS BdbOverflow blocks: old={corpusOverflowOld}  new (SNA-skip applied)={corpusNew} ({pct:F2}% of {corpusBlocksOld} walked blocks)");
            sb.AppendLine();
            sb.AppendLine("targeted desync examples:");
            sb.AppendLine(string.Join("\n", targetedDump));
            sb.AppendLine();
            sb.AppendLine("all open actor-channel bunches:");
            sb.AppendLine(string.Join("\n", openDump));
            sb.AppendLine();
            sb.AppendLine("SNA parse failures (first 15):");
            sb.AppendLine(string.Join("\n", failExamples));

            string report = sb.ToString();
            File.WriteAllText(ResolveRepoOutput("stage6_sna_probe.txt"), report);
            output.WriteLine(report);
            Assert.True(true);
        }

        /// <summary>Try to parse the SNA prelude (3x 128b GUID + transform tail) at
        /// <paramref name="start"/>; Ok only when the full grammar parses within
        /// <paramref name="bound"/>. End is the absolute bit where the transform ends
        /// (= the content-block start, per the genuine-capture grammar).</summary>
        private static (bool Ok, int End, string? Desc) TrySna(
            byte[] raw, int totalBits, int start, int bound)
        {
            try
            {
                var r = new Ue5BitReader(raw, totalBits) { Position = start };
                r.SetBunchEnd(bound);
                SerializeNewActorHeader s = SpawnHeaderReader.ReadSerializeNewActor(ref r);
                if (!r.Overflowed && r.Position <= bound)
                {
                    string desc = $"{s.Actor.ObjectId:X16}/{s.Archetype.ObjectId:X16}/{s.Level.ObjectId:X16} " +
                                  $"loc=({s.Transform.Location.X:F1},{s.Transform.Location.Y:F1},{s.Transform.Location.Z:F1}) " +
                                  $"hasRot={s.Transform.Rotation.Has} hasScale={s.Transform.Scale.Has} hasVel={s.Transform.Velocity.Has}";
                    return (true, r.Position, desc);
                }
            }
            catch { /* parse failure */ }
            return (false, -1, null);
        }

        /// <summary>Walk content blocks from <paramref name="start"/> to <paramref name="bound"/>;
        /// returns (block count, fail count, BdbOverflow block count).</summary>
        private static (int Blocks, int Fails, long Overflow) WalkFrom(
            byte[] raw, int totalBits, int start, int bound)
        {
            var r = new Ue5BitReader(raw, totalBits) { Position = start };
            r.SetBunchEnd(bound);
            int n = 0, fails = 0; long overflow = 0;
            while (r.Position < bound && n < GtContentPath.SafetyMaxBlocks)
            {
                ContentBlockReader.ContentBlock? bn = ContentBlockReader.ReadBlock(
                    ref r, capturePayload: false, forceUnconditionalGuid: true);
                if (bn is null) break;
                if (bn.Value.HardOverflow) overflow++;
                // Fail classification mirrors GtContentPath (any non-clean block).
                bool fail = bn.Value.HardOverflow
                    || (bn.Value.PayloadBits == 0 && bn.Value.Type is not ContentBlockReader.BlockType.ActorRootRepLayout
                        and not ContentBlockReader.BlockType.ActorRootNoRepLayout && !bn.Value.ObjectDeleted);
                if (fail) fails++;
                n++;
            }
            return (n, fails, overflow);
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
    }
}
