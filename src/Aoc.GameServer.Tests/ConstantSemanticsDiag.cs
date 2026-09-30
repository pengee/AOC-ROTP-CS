using System.Text;
using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Phase 5 item 6 (2026-09-22): decode the semantics of the capture-derived constant
    /// regions (PLAN - Grammar Completion.md item 6). Offline only — no live re-run.
    ///
    /// Targets:
    ///  1. The pawn opens' post-SNA region (Standard619 ch78 "residual 127b"; Variant646 ch90
    ///     "residual 136b") — walked and decoded under both grammars to reconcile the
    ///     595-vs-807 V3-start question and the residual mechanism.
    ///  2. The small-tail channels from the regenerated genuine_tail_sweep (ch80 48-bit
    ///     zero-run, PS-family 3-bit runs) — real tails or walk artifacts.
    ///  3. The PC 40-bit post-transform tail's decomposition (five packed-zero fields?).
    ///
    /// IDA context (sessions 78482e2a + 1680ff11, 2026-09-22): sub_4285F10 = the SNA reader
    /// (nothing reads the bunch after the velocity read); sub_3F2A2A0 = UActorChannel::
    /// ProcessBunch (log strings); the UActorChannel vtable base = 0xA60DE80 (slot 112 =
    /// sub_3F30430, the bunch dispatcher that calls ProcessBunch); slot 125 (+1000) =
    /// sub_3F1C7D0 = a flag-setter (clears channel-flag bits 8-9 at +0x50, sets bit 3,
    /// tail-calls slot 106 = a return-minus-one stub) — reads ZERO bunch bits, OVERTURNING
    /// the prior "+40 reader = vtable+1000" suspect. The +40 reader remains unattributed
    /// (all direct-window suspects now ruled out: the SNA tail, SetChannelActor, the +1000,
    /// the actor-creation path — sub_41957A0's callees are all transform/actor machinery).
    /// </summary>
    public class ConstantSemanticsDiag
    {
        private readonly ITestOutputHelper _output;
        public ConstantSemanticsDiag(ITestOutputHelper output) => _output = output;

        private static readonly string FixturePath =
            Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");

        private static string OutputDir
        {
            get
            {
                foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                    for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                        if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                            return Path.Combine(d.FullName, "Debugging", "output");
                return Path.Combine(Path.GetTempPath(), "constant-semantics");
            }
        }

        internal sealed record OpenData(
            CompletedRegion Region,
            NetGuidExportTracker Tracker,
            List<ContentBlockReader.NetworkGuid> Exports);

        internal static OpenData? ExtractOpen(ReplayData replay, int channel)
        {
            var chunks = new List<(BunchChunk chunk, byte[] raw)>();
            foreach (var pkt in replay.Packets)
                foreach (var chunk in BunchFramingWalker.FramePacket(pkt))
                    if (chunk.Channel == channel)
                        chunks.Add((chunk, pkt.Raw));
            int openIdx = chunks.FindIndex(x => x.chunk.IsOpen);
            if (openIdx < 0) return null;
            var chain = new List<(BunchChunk, byte[])>();
            for (int i = openIdx; i < chunks.Count; i++)
            {
                chain.Add(chunks[i]);
                if (chunks[i].chunk.PartialFinal) break;
            }

            CompletedRegion? region = null;
            var tracker = new NetGuidExportTracker();
            var exports = new List<ContentBlockReader.NetworkGuid>();
            var reasm = new PartialReassembler(
                r => region = r,
                filterNonActorChannels: false,
                onExport: (ch, g) =>
                {
                    if (ch == channel) { exports.Add(g); tracker.RegisterGuid(ch, g); }
                });
            foreach (var (c, raw) in chain)
                reasm.Feed(c, raw);
            reasm.AbandonAll();
            return region.HasValue ? new OpenData(region.Value, tracker, exports) : null;
        }

        private static ActorSchema Schema(int propCount) => new()
        {
            ClassName = "ConstSemanticsActor",
            RootProperties = Enumerable.Range(1, propCount)
                .Select(i => new PropertySchema { Handle = (uint)i, Name = $"p{i}", Type = PropType.Int32 })
                .ToList(),
        };

        /// <summary>Count the consecutive zero bits starting at <paramref name="startBit"/>.</summary>
        private static int ZeroRun(byte[] content, int contentBits, int startBit)
        {
            int n = 0;
            while (startBit + n < contentBits && n < 4096
                   && (content[(startBit + n) >> 3] >> ((startBit + n) & 7) & 1) == 0)
                n++;
            return n;
        }

        /// <summary>Walk V3 content blocks from a fixed offset, stopping at the V3 terminator
        /// (zero-payload actor-root), <2 bits, or the post-V3 zero-fill. Returns the blocks
        /// and the reader's final position.</summary>
        internal static (List<ContentBlockReader.ContentBlock> Blocks, int EndPos) WalkFrom(
            byte[] content, int contentBits, int start, bool force, NetGuidExportTracker? tracker = null)
        {
            var reader = new Ue5BitReader(content, content.Length * 8);
            reader.SetBunchEnd(contentBits);
            reader.Position = start;
            reader.ClearOverflow();
            var blocks = new List<ContentBlockReader.ContentBlock>();
            for (int i = 0; i < 64; i++)
            {
                var b = ContentBlockReader.ReadBlock(ref reader, capturePayload: true,
                    tracker: tracker, channel: 0, forceUnconditionalGuid: force);
                if (b is null) break;
                bool zero = b.Value.SubGuid.ObjectId == 0 && b.Value.ClassGuid.ObjectId == 0 &&
                            b.Value.PayloadBits == 0 &&
                            b.Value.Type != ContentBlockReader.BlockType.ActorRootNoRepLayout &&
                            b.Value.Type != ContentBlockReader.BlockType.ActorRootRepLayout;
                blocks.Add(b.Value);
                if (zero && blocks.Count > 1) break;
            }
            return (blocks, reader.Position);
        }

        private static string ShortType(ContentBlockReader.BlockType t) => t switch
        {
            ContentBlockReader.BlockType.DynamicSubObject => "D",
            ContentBlockReader.BlockType.StablyNamedSubObject => "S",
            ContentBlockReader.BlockType.ActorRootNoRepLayout => "A0",
            ContentBlockReader.BlockType.ActorRootRepLayout => "A1",
            _ => "?"
        };

        private static void DumpWalk(StringBuilder sb, List<ContentBlockReader.ContentBlock> walk, int startBit, int endPos)
        {
            sb.AppendLine($"    blocks={walk.Count}  endPos={endPos}  " +
                          $"types: {string.Join(" ", walk.Select(b => ShortType(b.Type)))}");
            for (int i = 0; i < Math.Min(walk.Count, 14); i++)
            {
                var b = walk[i];
                string sub = b.SubGuid.ObjectId == 0 && b.SubGuid.ServerId == 0 && b.SubGuid.Randomizer == 0
                    ? "0" : $"{b.SubGuid.ObjectId}|{b.SubGuid.ServerId}|{b.SubGuid.Randomizer}";
                string cls = b.ClassGuid.ObjectId == 0 && b.ClassGuid.ServerId == 0 && b.ClassGuid.Randomizer == 0
                    ? "-" : $"{b.ClassGuid.ObjectId}|{b.ClassGuid.ServerId}|{b.ClassGuid.Randomizer}";
                string hex = b.PayloadBytes is null || b.PayloadBytes.Length == 0
                    ? "" : " " + BitConverter.ToString(b.PayloadBytes, 0, Math.Min(b.PayloadBytes.Length, 20)).Replace("-", "");
                sb.AppendLine($"  [{i}] {b.Type} sub={sub} stably={b.StablyNamed} " +
                              $"deleted={b.ObjectDeleted}({b.CloseReason}) class={cls} payloadBits={b.PayloadBits}{hex}");
            }
        }

        /// <summary>Decode a bit window under both candidate grammars (cmd-tree + property-loop).</summary>
        private static void DecodeWindow(StringBuilder sb, byte[] content, int contentBits, int start, int width)
        {
            sb.AppendLine($"--- decode [{start}..{start + width}) ({width} bits) ---");
            {
                var r = new Ue5BitReader(content, contentBits) { Position = start };
                try
                {
                    var entries = ActorRootReader.Decode(ref r, maxPropertyCount: 1024);
                    sb.AppendLine($"  cmd-tree: consumed={r.Position - start} overflow={r.Overflowed} " +
                                  $"entries=[{string.Join(",", entries.Take(8).Select(e => $"{e.CmdIndex}/{e.ValueBits}b"))}]");
                }
                catch (Exception ex) { sb.AppendLine($"  cmd-tree EXC: {ex.Message}"); }
            }
            {
                var r = new Ue5BitReader(content, contentBits) { Position = start };
                try
                {
                    var props = PropertyValueDecoder.DecodeRepLayout(ref r, Schema(64), start + width);
                    sb.AppendLine(props is null
                        ? "  property-loop: null (boundary guard)"
                        : $"  property-loop: consumed={r.Position - start} n={props.Count} " +
                          $"handles=[{string.Join(",", props.Take(8).Select(p => p.Handle))}]");
                }
                catch (Exception ex) { sb.AppendLine($"  property-loop EXC: {ex.Message}"); }
            }
        }

        /// <summary>
        /// Target 1: the pawn opens' post-SNA region. For ch78 (Standard619, residual 127) and
        /// ch90 (Variant646, residual 136): parse the SNA, then walk + decode from T and from
        /// T+residual to reconcile the residual mechanism (V3 block vs separate field).
        /// </summary>
        [Fact]
        public void PawnOpens_PostSnaRegion()
        {
            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);

            var sb = new StringBuilder();
            foreach (int channel in new[] { 78, 90 })
            {
                var open = ExtractOpen(replay!, channel);
                if (open is null) { sb.AppendLine($"ch{channel}: no open chain"); continue; }
                byte[] content = open.Region.Content;
                int contentBits = open.Region.ContentBits;

                var snaReader = new Ue5BitReader(content, content.Length * 8);
                snaReader.SetBunchEnd(contentBits);
                var sna = SpawnHeaderReader.ReadSerializeNewActor(ref snaReader);
                int t = snaReader.Position;
                int residualBits = channel == 78 ? 127 : 136;

                sb.AppendLine($"=== ch{channel} (residualBits={residualBits}) contentBits={contentBits} " +
                              $"exportBits={open.Region.ExportBits} exports={open.Exports.Count} ===");
                sb.AppendLine($"SNA: arch={sna.Archetype.ObjectId:X16} level={sna.Level.ObjectId:X16} " +
                              $"loc=({sna.Transform.Location.X:F1},{sna.Transform.Location.Y:F1},{sna.Transform.Location.Z:F1}) " +
                              $"hasRot={sna.Transform.Rotation.Has} hasScale={sna.Transform.Scale.Has} hasVel={sna.Transform.Velocity.Has} " +
                              $"-> T={t}");
                int run = ZeroRun(content, contentBits, t);
                sb.AppendLine($"zero-run at T = {run}");
                sb.AppendLine();

                sb.AppendLine($"--- residual region [{t}..{t + residualBits}) raw bits ---");
                DumpBitWindow(sb, content, t, residualBits);
                sb.AppendLine();
                DecodeWindow(sb, content, contentBits, t, residualBits);
                sb.AppendLine();

                var wT = WalkFrom(content, contentBits, t, force: true);
                var wR = WalkFrom(content, contentBits, t + residualBits, force: true);
                sb.AppendLine($"=== walk @{t} (force128, from transform end) ===");
                DumpWalk(sb, wT.Blocks, t, wT.EndPos);
                sb.AppendLine($"=== walk @{t + residualBits} (force128, from T+residual) ===");
                DumpWalk(sb, wR.Blocks, t + residualBits, wR.EndPos);
                sb.AppendLine();
            }

            string path = Path.Combine(OutputDir, "constant_semantics_pawn.txt");
            File.WriteAllText(path, sb.ToString());
            _output.WriteLine(sb.ToString());
        }

        /// <summary>
        /// Target 2: the small-tail channels from the regenerated genuine_tail_sweep — ch80
        /// (48-bit zero-run at T=388) and the PS-family representatives (ch125, ch130: 3-bit
        /// runs at T=197). Real tails or walk artifacts?
        /// </summary>
        [Fact]
        public void SmallTailChannels_TailDecode()
        {
            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);

            var sb = new StringBuilder();
            foreach (int channel in new[] { 80, 125, 130 })
            {
                var open = ExtractOpen(replay!, channel);
                if (open is null) { sb.AppendLine($"ch{channel}: no open chain"); continue; }
                byte[] content = open.Region.Content;
                int contentBits = open.Region.ContentBits;

                int t;
                string snaReport;
                var snaReader = new Ue5BitReader(content, content.Length * 8);
                snaReader.SetBunchEnd(contentBits);
                try
                {
                    var sna = SpawnHeaderReader.ReadSerializeNewActor(ref snaReader);
                    t = snaReader.Position;
                    snaReport = $"arch={sna.Archetype.ObjectId:X16} " +
                                $"loc=({sna.Transform.Location.X:F1},{sna.Transform.Location.Y:F1},{sna.Transform.Location.Z:F1}) " +
                                $"hasRot={sna.Transform.Rotation.Has} hasScale={sna.Transform.Scale.Has} hasVel={sna.Transform.Velocity.Has}";
                }
                catch (Exception ex)
                {
                    t = -1;
                    snaReport = $"SNA parse threw: {ex.Message}";
                }

                sb.AppendLine($"=== ch{channel} contentBits={contentBits} exportBits={open.Region.ExportBits} ===");
                sb.AppendLine($"SNA: {snaReport} -> T={t}");
                if (t < 0) { sb.AppendLine(); continue; }
                int run = ZeroRun(content, contentBits, t);
                sb.AppendLine($"zero-run at T = {run}");
                sb.AppendLine();

                int width = Math.Min(run > 0 ? run : 24, 64);
                sb.AppendLine($"--- tail region [{t}..{t + width}) raw bits ---");
                DumpBitWindow(sb, content, t, width);
                sb.AppendLine();
                DecodeWindow(sb, content, contentBits, t, width);
                sb.AppendLine();

                var wA = WalkFrom(content, contentBits, t, force: true);
                var wB = WalkFrom(content, contentBits, t + run, force: true);
                sb.AppendLine($"=== walk @{t} (force128) ===");
                DumpWalk(sb, wA.Blocks, t, wA.EndPos);
                sb.AppendLine($"=== walk @{t + run} (force128, from T+run) ===");
                DumpWalk(sb, wB.Blocks, t + run, wB.EndPos);
                sb.AppendLine();
            }

            string path = Path.Combine(OutputDir, "constant_semantics_smalltail.txt");
            File.WriteAllText(path, sb.ToString());
            _output.WriteLine(sb.ToString());
        }

        /// <summary>
        /// Target 3: the PC 40-bit post-transform tail's decomposition. The genuine open
        /// (ch3, ChSeq 954) carries 40 all-zero bits between the transform (T=468) and the
        /// first content block (508); the live client consumed exactly those 40 bits
        /// (2026-08-24 x64dbg). Decode the window under both grammars + check byte alignment.
        /// </summary>
        [Fact]
        public void PcTail_Decomposition()
        {
            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);
            var open = ExtractOpen(replay!, 3);
            Assert.True(open is not null, "no channel-3 open chain");
            byte[] content = open!.Region.Content;
            int contentBits = open.Region.ContentBits;

            var snaReader = new Ue5BitReader(content, content.Length * 8);
            snaReader.SetBunchEnd(contentBits);
            var sna = SpawnHeaderReader.ReadSerializeNewActor(ref snaReader);
            int t = snaReader.Position;

            var sb = new StringBuilder();
            sb.AppendLine($"ch3 PC open: contentBits={contentBits} exportBits={open.Region.ExportBits} T={t}");
            int run = ZeroRun(content, contentBits, t);
            bool byteAligned = t % 8 == 0 && run % 8 == 0;
            sb.AppendLine($"zero-run at T = {run} (byteAligned={byteAligned}); window [{t}..{t + run})");
            sb.AppendLine();

            sb.AppendLine($"--- tail region [{t}..{t + run}) raw bits ---");
            DumpBitWindow(sb, content, t, run);
            sb.AppendLine();
            DecodeWindow(sb, content, contentBits, t, run);
            sb.AppendLine();

            var wA = WalkFrom(content, contentBits, t, force: true);
            var wB = WalkFrom(content, contentBits, t + run, force: true);
            sb.AppendLine($"=== walk @{t} (force128) ===");
            DumpWalk(sb, wA.Blocks, t, wA.EndPos);
            sb.AppendLine($"=== walk @{t + run} (force128) ===");
            DumpWalk(sb, wB.Blocks, t + run, wB.EndPos);

            string path = Path.Combine(OutputDir, "constant_semantics_pc_tail.txt");
            File.WriteAllText(path, sb.ToString());
            _output.WriteLine(sb.ToString());
        }

        private static void DumpBitWindow(StringBuilder sb, byte[] data, int startBit, int bitCount)
        {
            var bin = new StringBuilder();
            for (int i = 0; i < bitCount; i++)
                bin.Append((data[(startBit + i) >> 3] >> ((startBit + i) & 7) & 1) != 0 ? '1' : '0');
            for (int i = 0; i < bin.Length; i += 64)
                sb.AppendLine("  " + bin.ToString().Substring(i, Math.Min(64, bin.Length - i)));
        }
    }
}
