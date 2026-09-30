using System.Text;
using Aoc.GameServer.Replay;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Phase 5 items 3+7 (A.1 + C.5): corpus-wide sweep of the genuine no-rep actor-root
    /// ([0][1] / A0) command-tree blocks in replay_data.bin, under the CURRENT export-tracker
    /// walk model (genuine small export indices, forceUnconditionalGuid:false — the same model
    /// that produced Debugging/output/genuine_pc_v3_topology.txt).
    ///
    /// For every A0 block: channel / region / payload bits / raw bytes, plus an immediate
    /// ActorRootReader.Decode (the sub_144E55B0 port) with a clean-decode oracle: no exception,
    /// no overflow, and the consumed-bit count recorded (exact-consumption vs terminator-stop
    /// are both clean; the output distinguishes them). Zero-payload A0 blocks are the V3
    /// content-block-walk terminators ([0][1] 0b) and end the walk — they are recorded but not
    /// decoded. The earlier dump_postv3_diag.txt cmd-tree attempt targeted the post-V3 tail,
    /// not the A0 blocks; this sweep is the corrected per-block decode.
    ///
    /// Output → Debugging/output/command_tree_sweep.txt (never hard-fails on decode misses).
    /// </summary>
    public class CommandTreeSweepDiag
    {
        private readonly ITestOutputHelper _out;
        public CommandTreeSweepDiag(ITestOutputHelper o) => _out = o;

        private static string OutputDir
        {
            get
            {
                foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                    for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                        if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                            return Path.Combine(d.FullName, "Debugging", "output");
                return Path.Combine(Path.GetTempPath(), "cmdtree-sweep");
            }
        }

        [Fact]
        public void SweepActorRootNoRepBlocks()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            ReplayData? replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            // 1. Feed every packet through the reassembler; collect ALL completed regions and
            //    register the per-channel export GUIDs (wire order) so the walk resolves the
            //    genuine small export indices the way the client does.
            var regions = new List<CompletedRegion>();
            var trackers = new Dictionary<int, NetGuidExportTracker>();
            var reasm = new PartialReassembler(
                r => regions.Add(r),
                filterNonActorChannels: false,
                onExport: (ch, g) =>
                {
                    if (!trackers.TryGetValue(ch, out NetGuidExportTracker? t))
                    {
                        t = new NetGuidExportTracker();
                        trackers[ch] = t;
                    }
                    t.RegisterGuid(ch, g);
                },
                preserveExports: false);
            foreach (var rpkt in replay!.Packets)
            {
                if (rpkt.BunchBits == 0) continue;
                foreach (var chunk in BunchFramingWalker.FramePacket(rpkt))
                    reasm.Feed(chunk, rpkt.Raw);
            }
            reasm.AbandonAll();

            var sb = new StringBuilder();
            sb.AppendLine($"regions={regions.Count}  (A0 = no-rep actor-root command-tree blocks; A0 payloadBits=0 = V3 terminator)");
            sb.AppendLine("channel\tchSeq\tregion\tv3Start\tblkIdx\tpayloadBits\tconsumed\tclean\tcmds\tentries\thex");

            int a0Total = 0, a0Clean = 0, a0Exact = 0, a0Terminators = 0;
            var perChannel = new SortedDictionary<int, (int Blocks, int Clean)>();
            var cmdHistogram = new SortedDictionary<uint, int>();

            foreach (var region in regions)
            {
                // v3 start: SNA end for open regions; ExportBits for delta regions (their
                // content starts directly at the first content block).
                int v3;
                string kind;
                Ue5BitReader snaReader = new(region.Content, region.Content.Length * 8);
                snaReader.SetBunchEnd(region.ContentBits);
                try
                {
                    SpawnHeaderReader.ReadSerializeNewActor(ref snaReader);
                    v3 = snaReader.Position;
                    kind = "open";
                }
                catch
                {
                    v3 = region.ExportBits;
                    kind = "delta";
                }

                trackers.TryGetValue(region.Channel, out NetGuidExportTracker? tracker);
                Ue5BitReader reader = new(region.Content, region.Content.Length * 8);
                reader.SetBunchEnd(region.ContentBits);
                reader.Position = v3;
                reader.ClearOverflow();

                for (int i = 0; i < 256; i++)
                {
                    ContentBlockReader.ContentBlock? b;
                    try
                    {
                        b = ContentBlockReader.ReadBlock(ref reader, capturePayload: true,
                            tracker: tracker, channel: region.Channel, forceUnconditionalGuid: false);
                    }
                    catch
                    {
                        break;
                    }
                    if (b is null) break;
                    ContentBlockReader.ContentBlock blk = b.Value;

                    if (blk.PayloadBits == 0 &&
                        blk.Type is ContentBlockReader.BlockType.ActorRootNoRepLayout
                            or ContentBlockReader.BlockType.ActorRootRepLayout)
                    {
                        // V3 content-block-walk terminator.
                        if (blk.Type == ContentBlockReader.BlockType.ActorRootNoRepLayout) a0Terminators++;
                        break;
                    }
                    if (blk.Type != ContentBlockReader.BlockType.ActorRootNoRepLayout) continue;

                    // A0 command-tree block: record + decode inline.
                    a0Total++;
                    byte[] payload = blk.PayloadBytes ?? Array.Empty<byte>();
                    int pb = blk.PayloadBits;
                    Ue5BitReader cr = new(payload, pb);
                    List<ActorRootReader.ActorRootEntry> entries;
                    string decodeErr = "-";
                    try
                    {
                        entries = ActorRootReader.Decode(ref cr, maxPropertyCount: 1024);
                    }
                    catch (Exception ex)
                    {
                        entries = new List<ActorRootReader.ActorRootEntry>();
                        decodeErr = ex.Message;
                    }
                    bool clean = decodeErr == "-" && !cr.Overflowed && cr.Position <= pb;
                    bool exact = clean && cr.Position == pb;
                    if (clean) a0Clean++;
                    if (exact) a0Exact++;
                    int blocks, cleanCh;
                    if (perChannel.TryGetValue(region.Channel, out var v0))
                    {
                        blocks = v0.Blocks + 1;
                        cleanCh = v0.Clean + (clean ? 1 : 0);
                    }
                    else
                    {
                        blocks = 1;
                        cleanCh = clean ? 1 : 0;
                    }
                    perChannel[region.Channel] = (blocks, cleanCh);

                    string cmds = string.Join(",", entries.ConvertAll(e => e.CmdIndex.ToString()));
                    string entryDesc = string.Join(";", entries.ConvertAll(e =>
                        $"c{e.CmdIndex}(vb={e.ValueBits},ec={e.ElementCount}{(e.IsLeaf ? ",leaf" : ",nest")},n={e.NestedEntries?.Count ?? 0})"));
                    string hex = payload.Length == 0 ? "-" : BitConverter.ToString(payload).Replace("-", "");
                    sb.AppendLine($"{region.Channel}\t{region.ChSeq}\t{region.RegionIndex}\t{v3}\t{i}\t{pb}\t{cr.Position}\t{(clean ? (exact ? "exact" : "term") : $"NO({decodeErr})")}\t{cmds}\t{entryDesc}\t{hex}");
                    foreach (ActorRootReader.ActorRootEntry e in entries)
                        cmdHistogram[e.CmdIndex] = cmdHistogram.TryGetValue(e.CmdIndex, out int c0) ? c0 + 1 : 1;
                }
            }

            sb.AppendLine();
            sb.AppendLine("=== summary ===");
            sb.AppendLine($"A0 command-tree blocks: {a0Total}  clean: {a0Clean}  (exact-consumption: {a0Exact}, terminator-stop: {a0Clean - a0Exact})");
            sb.AppendLine($"A0 V3 terminators ([0][1] 0b): {a0Terminators}");
            sb.AppendLine("per-channel (channel: blocks/clean):");
            foreach (var kv in perChannel)
                sb.AppendLine($"  ch{kv.Key}: {kv.Value.Blocks}/{kv.Value.Clean}");
            sb.AppendLine("cmd histogram (CmdIndex: count):");
            foreach (var kv in cmdHistogram)
                sb.AppendLine($"  cmd {kv.Key}: {kv.Value}");

            string outPath = Path.Combine(OutputDir, "command_tree_sweep.txt");
            Directory.CreateDirectory(OutputDir);
            File.WriteAllText(outPath, sb.ToString());
            _out.WriteLine(sb.ToString());
            _out.WriteLine($"[CommandTreeSweep] written to {outPath}");
        }
    }
}
