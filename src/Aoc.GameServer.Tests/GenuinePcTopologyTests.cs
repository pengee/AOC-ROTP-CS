// Deterministic extraction of the genuine PC ActorOpen (channel 3) V3 content-block
// topology from the real replay (replay_data.bin). Per the standing "no splicing"
// rule this file ONLY extracts topology so the emitter can be aligned
// first-principles — it does not copy captured bytes into the emitter.
//
// Method (deterministic, tool-driven):
//   1. Load replay_data.bin (YLPR), frame every packet via BunchFramingWalker.
//   2. Isolate the channel-3 actor-open partial chain (first IsOpen chunk on ch3 and
//      the fragments that complete it), feed ONLY those to a fresh PartialReassembler
//      (which strips the per-bunch NetGUID export section and merges the chain into
//      one region that begins at the SerializeNewActor header).
//   3. Walk the reassembled open with ContentBlockReader (the IDA-grounded client
//      oracle, sub_143F2C340) under forceUnconditionalGuid:true (client truth,
//      sub_141E960: object refs are 128-bit unconditionally), scanning V3-start
//      offsets, and dump the genuine topology.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class GenuinePcTopologyTests
    {
        private readonly ITestOutputHelper _out;
        public GenuinePcTopologyTests(ITestOutputHelper o) => _out = o;

        private static readonly string FixturePath =
            Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");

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
        public void GenuinePcCapture_ExtractV3Topology()
        {
            Assert.True(File.Exists(FixturePath), $"fixture missing: {FixturePath}");
            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);

            // 1. Frame every packet; collect channel-3 chunks in stream order with their raw bytes.
            var ch3 = new List<(BunchChunk chunk, byte[] raw)>();
            foreach (var pkt in replay.Packets)
            {
                foreach (var chunk in BunchFramingWalker.FramePacket(pkt))
                    if (chunk.Channel == 3)
                        ch3.Add((chunk, pkt.Raw));
            }
            Assert.NotEmpty(ch3);

            // 2. Diagnose the chain: print first 30 channel-3 chunk frames.
            int diag = 0;
            foreach (var (c, _) in ch3)
            {
                _out.WriteLine($"[ch3] ChSeq={c.ChSeq} IsOpen={c.IsOpen} IsPartial={c.IsPartial} " +
                               $"PInit={c.PartialInitial} PFinal={c.PartialFinal} HasExports={c.HasExports} " +
                               $"contentBits={c.ContentBitCount}");
                if (++diag >= 30) break;
            }

            // 3. Isolate the actor-open chain: first IsOpen chunk + fragments to PartialFinal.
            int openIdx = ch3.FindIndex(x => x.chunk.IsOpen);
            Assert.True(openIdx >= 0, "no channel-3 actor-open chunk found");
            var openChunk = ch3[openIdx].chunk;
            _out.WriteLine($"[GenuinePc] OPEN at index {openIdx} ChSeq={openChunk.ChSeq} " +
                           $"IsPartial={openChunk.IsPartial} PInit={openChunk.PartialInitial} PFinal={openChunk.PartialFinal}");

            var chain = new List<(BunchChunk, byte[])>();
            for (int i = openIdx; i < ch3.Count; i++)
            {
                chain.Add(ch3[i]);
                if (ch3[i].chunk.PartialFinal) break;
            }
            _out.WriteLine($"[GenuinePc] chain length={chain.Count} " +
                           $"(ChSeq {string.Join(",", chain.Select(x => x.Item1.ChSeq))})");

            // 4. Reassemble ONLY the open chain via a fresh PartialReassembler, also
            //    capturing the export-section GUIDs (wire order) into a per-channel
            //    NetGuidExportTracker so we can resolve small sub-object indices.
            CompletedRegion? openRegion = null;
            var exportTracker = new NetGuidExportTracker();
            var exportList = new List<ContentBlockReader.NetworkGuid>();
            var reasm = new PartialReassembler(
                r => openRegion = r,
                filterNonActorChannels: false,
                onExport: (ch, g) =>
                {
                    if (ch == 3) { exportList.Add(g); exportTracker.RegisterGuid(ch, g); }
                });
            foreach (var (c, raw) in chain)
                reasm.Feed(c, raw);
            reasm.AbandonAll();
            Assert.True(openRegion.HasValue, "open partial chain did not complete into a region");
            _out.WriteLine($"[GenuinePc] export count={exportList.Count} (channel 3)");
            for (int i = 0; i < exportList.Count; i++)
                _out.WriteLine($"[GenuinePc]   export[{i}] = {exportList[i].ObjectId}|{exportList[i].ServerId}|{exportList[i].Randomizer} path={exportList[i].Path ?? "-"}");

            _out.WriteLine($"[GenuinePc] reassembled open: contentBits={openRegion.Value.ContentBits} " +
                           $"exportBits={openRegion.Value.ExportBits}");

            // 5. Parse the SNA (SerializeNewActor) to locate the true V3 content-block start.
            var snaReader = new Ue5BitReader(openRegion.Value.Content, openRegion.Value.Content.Length * 8);
            snaReader.SetBunchEnd(openRegion.Value.ContentBits);
            string snaReport;
            int v3FromSna;
            try
            {
                var sna = SpawnHeaderReader.ReadSerializeNewActor(ref snaReader);
                v3FromSna = snaReader.Position;
                snaReport = $"actor={Fmt(sna.Actor)} archetype={Fmt(sna.Archetype)} level={Fmt(sna.Level)} " +
                            $"loc=({sna.Transform.Location.X:F1},{sna.Transform.Location.Y:F1},{sna.Transform.Location.Z:F1}) " +
                            $"hasRot={sna.Transform.Rotation.Has} hasScale={sna.Transform.Scale.Has} hasVel={sna.Transform.Velocity.Has} " +
                            $"-> v3Start={v3FromSna}";
            }
            catch (Exception ex)
            {
                v3FromSna = -1;
                snaReport = $"SNA parse threw: {ex.Message}";
            }
            _out.WriteLine($"[GenuinePc] SNA: {snaReport}");

            // 6. Walk from the SNA-derived V3 start (deterministic) under BOTH models:
            //    - force:true  -> client reads raw 128-bit IntrepidNetGuid (emitter reality)
            //    - force:false + tracker -> genuine references small export-section indices
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"Genuine PC ActorOpen V3 topology (ChSeq={openChunk.ChSeq})");
            sb.AppendLine($"chain fragments={chain.Count} reassembled contentBits={openRegion.Value.ContentBits} " +
                          $"exportBits={openRegion.Value.ExportBits} exportCount={exportList.Count}");
            sb.AppendLine($"SNA: {snaReport}");
            sb.AppendLine();

            int v3 = v3FromSna >= 0 ? v3FromSna : 595;
            sb.AppendLine($"=== model forceUnconditionalGuid:TRUE (128-bit raw) @ v3={v3} ===");
            DumpWalk(sb, WalkFrom(openRegion.Value.Content, openRegion.Value.ContentBits, v3, force: true));
            sb.AppendLine();
            sb.AppendLine($"=== model forceUnconditionalGuid:FALSE + export tracker @ v3={v3} ===");
            DumpWalk(sb, WalkFrom(openRegion.Value.Content, openRegion.Value.ContentBits, v3, force: false, exportTracker));
            sb.AppendLine();

            // Raw V3 region hex for manual cross-check.
            int v3ByteStart = v3 / 8;
            int v3ByteLen = Math.Min(openRegion.Value.Content.Length - v3ByteStart, 64);
            sb.AppendLine($"--- raw content bytes [{v3ByteStart}..+{v3ByteLen}] (V3 region) ---");
            sb.AppendLine("   " + BitConverter.ToString(openRegion.Value.Content, v3ByteStart, v3ByteLen).Replace("-", " "));

            string outPath = Path.Combine(RepoRoot, "Debugging", "output", "genuine_pc_v3_topology.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
            File.WriteAllText(outPath, sb.ToString());
            _out.WriteLine(sb.ToString());
            _out.WriteLine($"[GenuinePc] topology written to {outPath}");
        }

        private static string Fmt(FIntrepidNetworkGUID g) => $"{g.ObjectId}|{g.ServerId}|{g.Randomizer}";

        /// <summary>Walk V3 content blocks from a fixed offset, stopping at the real V3 end
        /// (actor-root terminator, &lt;2 bits, or post-V3 zero-garbage).</summary>
        private static List<ContentBlockReader.ContentBlock> WalkFrom(byte[] content, int contentBits, int start,
            bool force, NetGuidExportTracker? tracker = null)
        {
            var reader = new Ue5BitReader(content, content.Length * 8);
            reader.SetBunchEnd(contentBits);
            reader.Position = start;
            reader.ClearOverflow();
            var blocks = new List<ContentBlockReader.ContentBlock>();
            for (int i = 0; i < 64; i++)
            {
                var b = ContentBlockReader.ReadBlock(ref reader, capturePayload: true,
                    tracker: tracker, channel: 3, forceUnconditionalGuid: force);
                if (b is null) break;
                bool zero = b.Value.SubGuid.ObjectId == 0 && b.Value.ClassGuid.ObjectId == 0 &&
                            b.Value.PayloadBits == 0 &&
                            b.Value.Type != ContentBlockReader.BlockType.ActorRootNoRepLayout &&
                            b.Value.Type != ContentBlockReader.BlockType.ActorRootRepLayout;
                blocks.Add(b.Value);
                if (zero && blocks.Count > 1) break; // entered post-V3 zero-fill
            }
            return blocks;
        }

        private static void DumpWalk(System.Text.StringBuilder sb, List<ContentBlockReader.ContentBlock> walk)
        {
            sb.AppendLine($"    blocks={walk.Count}  type sequence: {string.Join(" ", walk.Select(b => ShortType(b.Type)))}");
            for (int i = 0; i < walk.Count; i++)
            {
                var b = walk[i];
                string sub = b.SubGuid.ObjectId == 0 && b.SubGuid.ServerId == 0 && b.SubGuid.Randomizer == 0
                    ? "0" : $"{b.SubGuid.ObjectId}|{b.SubGuid.ServerId}|{b.SubGuid.Randomizer}";
                string cls = b.ClassGuid.ObjectId == 0 && b.ClassGuid.ServerId == 0 && b.ClassGuid.Randomizer == 0
                    ? "-" : $"{b.ClassGuid.ObjectId}|{b.ClassGuid.ServerId}|{b.ClassGuid.Randomizer}";
                string outr = b.OuterGuid.ObjectId == 0 && b.OuterGuid.ServerId == 0 && b.OuterGuid.Randomizer == 0
                    ? "" : $" outer={b.OuterGuid.ObjectId}|{b.OuterGuid.ServerId}|{b.OuterGuid.Randomizer}";
                string hex = b.PayloadBytes is null || b.PayloadBytes.Length == 0
                    ? "" : " " + BitConverter.ToString(b.PayloadBytes, 0, Math.Min(b.PayloadBytes.Length, 24)).Replace("-", "");
                sb.AppendLine($"  [{i}] {b.Type} sub={sub} stably={b.StablyNamed} " +
                              $"deleted={b.ObjectDeleted}({b.CloseReason}) class={cls}{outr} payloadBits={b.PayloadBits}{hex}");
            }
        }

        /// <summary>Scan V3-start offsets; return the candidate whose walk consumes the most of the
        /// remaining region (the true V3 start consumes the whole tail) among non-misparsed walks with
        /// >=4 real dynamic GUIDs and >=5 blocks.</summary>
        private static bool ScanBest(byte[] content, int contentBits, bool force,
            out int bestV3, out List<ContentBlockReader.ContentBlock> bestBlocks)
        {
            bestV3 = -1;
            bestBlocks = new List<ContentBlockReader.ContentBlock>();

            var reader = new Ue5BitReader(content, content.Length * 8);
            reader.SetBunchEnd(contentBits);

            int maxV3 = contentBits - 64;
            if (maxV3 < 0) return false;

            int bestConsumed = -1, bestReal = -1;
            for (int v3 = 0; v3 <= maxV3; v3++)
            {
                reader.Position = v3;
                reader.ClearOverflow();
                var blocks = new List<ContentBlockReader.ContentBlock>();
                bool misparse = false;
                for (int i = 0; i < 256; i++)
                {
                    var b = ContentBlockReader.ReadBlock(ref reader, capturePayload: true, forceUnconditionalGuid: force);
                    if (b is null) break;
                    if (b.Value.PayloadBits > 0 && (b.Value.PayloadBytes is null || b.Value.PayloadBytes.Length == 0))
                        misparse = true;
                    blocks.Add(b.Value);
                }
                if (reader.Overflowed || misparse) continue;
                int consumed = reader.Position - v3;
                int real = blocks.Count(x =>
                    x.Type == ContentBlockReader.BlockType.DynamicSubObject && x.SubGuid.ObjectId != 0);
                if (blocks.Count < 5 || real < 4) continue;
                // Prefer the walk that consumes the most bits (true V3 start reaches the region end).
                if (consumed > bestConsumed || (consumed == bestConsumed && real > bestReal))
                {
                    bestConsumed = consumed;
                    bestReal = real;
                    bestV3 = v3;
                    bestBlocks = blocks;
                }
            }
            return bestV3 >= 0;
        }

        private static string ShortType(ContentBlockReader.BlockType t) => t switch
        {
            ContentBlockReader.BlockType.DynamicSubObject => "D",
            ContentBlockReader.BlockType.StablyNamedSubObject => "S",
            ContentBlockReader.BlockType.ActorRootNoRepLayout => "A0",
            ContentBlockReader.BlockType.ActorRootRepLayout => "A1",
            _ => "?"
        };
    }
}
