// Probe: what sits between the spawn transform end and the first V3 content block in the
// GENUINE PC actor-open (replay_data.bin pkt#22, ChSeq=954 chain)?
//
// Live-client evidence (2026-08-24 x64dbg session, docs/evidence/2026-08-23_postSNA_trace.md):
// on OUR emitted bunch the client consumed the full transform (loc/rot/scale/vel = 84 bits,
// ending at SNA+468) and then read 40 MORE bits before entering the content-block loop
// (first loop call site at SNA+508), swallowing component block[0]'s leading bits ->
// ContentBlockFail. Our walker/parser claims content blocks begin at SNA+468.
//
// This probe answers, from the real server's bytes: does the genuine stream carry those
// ~40 bits too (=> explicit tail field our emitter must reproduce), or do genuine content
// blocks really start at 468 (=> our transform encoding is short/different)?

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class GenuinePostTransformProbe
    {
        private readonly ITestOutputHelper _out;
        public GenuinePostTransformProbe(ITestOutputHelper o) => _out = o;

        private static readonly string FixturePath =
            Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");

        private static string RepoRoot
        {
            get
            {
                foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                {
                    for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                        if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                            return d.FullName;
                }
                return AppContext.BaseDirectory;
            }
        }

        [Fact]
        public void GenuinePcOpen_DecodePostTransformWindow()
        {
            Assert.True(File.Exists(FixturePath), $"fixture missing: {FixturePath}");
            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);

            // --- reassemble the channel-3 actor-open partial chain (GenuinePcTopologyTests pattern)
            var ch3 = new List<(BunchChunk chunk, byte[] raw)>();
            foreach (var pkt in replay.Packets)
                foreach (var chunk in BunchFramingWalker.FramePacket(pkt))
                    if (chunk.Channel == 3)
                        ch3.Add((chunk, pkt.Raw));
            Assert.NotEmpty(ch3);

            int openIdx = ch3.FindIndex(x => x.chunk.IsOpen);
            Assert.True(openIdx >= 0, "no channel-3 actor-open chunk found");
            var chain = new List<(BunchChunk, byte[])>();
            for (int i = openIdx; i < ch3.Count; i++)
            {
                chain.Add(ch3[i]);
                if (ch3[i].chunk.PartialFinal) break;
            }

            CompletedRegion? openRegion = null;
            var tracker = new NetGuidExportTracker();
            var exportList = new List<ContentBlockReader.NetworkGuid>();
            var reasm = new PartialReassembler(
                r => openRegion = r,
                filterNonActorChannels: false,
                onExport: (ch, g) =>
                {
                    if (ch == 3) { exportList.Add(g); tracker.RegisterGuid(ch, g); }
                });
            foreach (var (c, raw) in chain)
                reasm.Feed(c, raw);
            reasm.AbandonAll();
            Assert.True(openRegion.HasValue, "open partial chain did not complete");

            byte[] content = openRegion.Value.Content;
            int contentBits = openRegion.Value.ContentBits;

            var sb = new StringBuilder();
            sb.AppendLine($"Genuine PC open: fragments={chain.Count} contentBits={contentBits} exportBits={openRegion.Value.ExportBits} exports={exportList.Count}");
            for (int i = 0; i < exportList.Count; i++)
                sb.AppendLine($"  export[{i}] = {exportList[i].ObjectId}|{exportList[i].ServerId}|{exportList[i].Randomizer}");

            // --- parse SNA from bit 0 -> transform end T
            var snaReader = new Ue5BitReader(content, content.Length * 8);
            snaReader.SetBunchEnd(contentBits);
            var sna = SpawnHeaderReader.ReadSerializeNewActor(ref snaReader);
            int t = snaReader.Position;
            sb.AppendLine($"SNA: actor={F(sna.Actor)} arch={F(sna.Archetype)} level={F(sna.Level)} " +
                          $"loc=({sna.Transform.Location.X:F1},{sna.Transform.Location.Y:F1},{sna.Transform.Location.Z:F1}) " +
                          $"hasRot={sna.Transform.Rotation.Has} hasScale={sna.Transform.Scale.Has} hasVel={sna.Transform.Velocity.Has}");
            sb.AppendLine($"transform end T = {t}   (walker claims blocks@{t}; live client demanded blocks@{t + 40})");
            sb.AppendLine();
            sb.AppendLine();

            // --- binary dump around the window
            sb.AppendLine($"--- bits [{t - 16}..{t + 96}) (LSB-first per byte) ---");
            DumpBitWindow(sb, content, t - 16, 112);
            sb.AppendLine();

            // --- structured decode attempts of [T..T+40)
            sb.AppendLine($"--- decode attempts of window [{t}..{t + 40}) ---");
            DecodeWindow(sb, content, contentBits, t, 40);
            sb.AppendLine($"--- decode attempts of window [{t + 8}..{t + 48}) ---");
            DecodeWindow(sb, content, contentBits, t + 8, 40);
            sb.AppendLine();

            // --- content-block walks from both candidates, both ref models
            foreach (int start in new[] { t, t + 40 })
            {
                foreach (bool force in new[] { false, true })
                {
                    var walk = WalkFrom(content, contentBits, start, force, tracker);
                    string model = force ? "force128" : "exports";
                    sb.AppendLine($"=== walk @{start} ({model}): blocks={walk.Count} endPos={(walk.Count > 0 ? walk[^1].EndPos : start)} (contentBits={contentBits}) ===");
                    foreach (var b in walk.Take(20))
                        sb.AppendLine("  " + b.ToString());
                    sb.AppendLine();
                }
            }

            // --- known-GUID bit-pattern scan over the whole content region
            sb.AppendLine("--- 128-bit GUID pattern scan (LSB-first) over content region ---");
            var needles = new List<(string name, FIntrepidNetworkGUID g)>
            {
                ("actor", sna.Actor), ("arch", sna.Archetype), ("level", sna.Level),
            };
            for (int i = 0; i < exportList.Count; i++)
                needles.Add(($"export{i}", ToGuid(exportList[i])));
            foreach (var (name, g) in needles)
            {
                var hits = FindGuidBits(content, contentBits, g, 384);
                sb.AppendLine($"  {name} {F(g)}: {(hits.Count == 0 ? "no hits" : "hits @ " + string.Join(",", hits))}");
            }

            string outPath = Path.Combine(RepoRoot, "Debugging", "output", "genuine_posttransform_probe.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
            File.WriteAllText(outPath, sb.ToString());
            _out.WriteLine(sb.ToString());
            _out.WriteLine($"[probe] written to {outPath}");
        }

        /// <summary>
        /// Generalization sweep: for EVERY genuine actor-open chain in the replay, measure the
        /// zero-bit run length between the SNA transform end and the first content-block header,
        /// and check whether a walk from T+run lands exactly on the region end. If the tail is a
        /// constant field, every class should show the same width (PC measured 40).
        /// </summary>
        [Fact]
        public void AllGenuineOpens_MeasurePostTransformTail()
        {
            Assert.True(File.Exists(FixturePath), $"fixture missing: {FixturePath}");
            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);

            var sb = new StringBuilder();
            sb.AppendLine("channel | frags | contentBits | T(transformEnd) | zeroRun | walkStart=T+run | walkEnd | exactEnd | firstBlocks");
            sb.AppendLine("---");

            // collect open-chain start indices per channel, in stream order
            var byChannel = new Dictionary<int, List<(BunchChunk chunk, byte[] raw)>>();
            foreach (var pkt in replay.Packets)
                foreach (var chunk in BunchFramingWalker.FramePacket(pkt))
                {
                    if (!byChannel.TryGetValue(chunk.Channel, out var list))
                        byChannel[chunk.Channel] = list = new List<(BunchChunk, byte[])>();
                    list.Add((chunk, pkt.Raw));
                }

            int measured = 0;
            foreach (var ch in byChannel.Keys.OrderBy(c => c))
            {
                var chunks = byChannel[ch];
                int openIdx = chunks.FindIndex(x => x.chunk.IsOpen);
                if (openIdx < 0) continue;

                var chain = new List<(BunchChunk, byte[])>();
                for (int i = openIdx; i < chunks.Count; i++)
                {
                    chain.Add(chunks[i]);
                    if (chunks[i].chunk.PartialFinal || !chunks[i].chunk.IsPartial) break;
                }

                CompletedRegion? region = null;
                var tracker = new NetGuidExportTracker();
                var reasm = new PartialReassembler(
                    r => region = r,
                    filterNonActorChannels: false,
                    onExport: (c, g) => { if (c == ch) tracker.RegisterGuid(c, g); });
                try
                {
                    foreach (var (c, raw) in chain)
                        reasm.Feed(c, raw);
                    reasm.AbandonAll();
                }
                catch (Exception ex)
                {
                    sb.AppendLine($"{ch} | reassemble threw: {ex.Message}");
                    continue;
                }
                if (!region.HasValue) { sb.AppendLine($"{ch} | chain did not complete"); continue; }

                byte[] content = region.Value.Content;
                int contentBits = region.Value.ContentBits;
                int t, zeroRun;
                try
                {
                    var r = new Ue5BitReader(content, content.Length * 8);
                    r.SetBunchEnd(contentBits);
                    SpawnHeaderReader.ReadSerializeNewActor(ref r);
                    t = r.Position;
                }
                catch (Exception ex)
                {
                    sb.AppendLine($"{ch} | SNA parse threw: {ex.Message} (contentBits={contentBits})");
                    continue;
                }

                zeroRun = 0;
                while (t + zeroRun < contentBits &&
                       ((content[(t + zeroRun) / 8] >> ((t + zeroRun) % 8)) & 1) == 0)
                    zeroRun++;

                int walkStart = t + Math.Min(zeroRun, 128);
                var walk = WalkFrom(content, contentBits, walkStart, force: true, tracker);
                int walkEnd = walk.Count > 0 ? walk[^1].EndPos : walkStart;
                string heads = string.Join(" ", walk.Take(4).Select(b => ShortName(b.Type)));

                sb.AppendLine($"{ch} | {chain.Count} | {contentBits} | {t} | {zeroRun} | {walkStart} | {walkEnd} | {(walkEnd == contentBits ? "YES" : "no")} | {heads}");
                measured++;
            }

            string outPath = Path.Combine(RepoRoot, "Debugging", "output", "genuine_tail_sweep.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
            File.WriteAllText(outPath, sb.ToString());
            _out.WriteLine(sb.ToString());
            _out.WriteLine($"[sweep] {measured} opens measured -> {outPath}");
        }

        private static string ShortName(string type) => type switch
        {
            "DynamicSubObject" => "D",
            "StablyNamedSubObject" => "S",
            "ActorRootNoRepLayout" => "A0",
            "ActorRootRepLayout" => "A1",
            _ => type.Length <= 8 ? type : type[..8]
        };

        private static string ShortType(ContentBlockReader.BlockType t) => t switch
        {
            ContentBlockReader.BlockType.DynamicSubObject => "D",
            ContentBlockReader.BlockType.StablyNamedSubObject => "S",
            ContentBlockReader.BlockType.ActorRootNoRepLayout => "A0",
            ContentBlockReader.BlockType.ActorRootRepLayout => "A1",
            _ => "?"
        };

        private static string F(FIntrepidNetworkGUID g) => $"{g.ObjectId}|{g.ServerId}|{g.Randomizer}";


        private static FIntrepidNetworkGUID ToGuid(ContentBlockReader.NetworkGuid n) => new()
        {
            ObjectId = n.ObjectId,
            ServerId = n.ServerId,
            Randomizer = n.Randomizer,
        };

        private static void DumpBitWindow(StringBuilder sb, byte[] data, int startBit, int bitCount)
        {
            for (int row = 0; row < bitCount; row += 32)
            {
                int pos = startBit + row;
                if (pos < 0 || pos >= data.Length * 8) continue;
                var bits = new StringBuilder();
                for (int i = 0; i < 32 && pos + i < data.Length * 8; i++)
                {
                    int bit = (data[(pos + i) / 8] >> ((pos + i) % 8)) & 1;
                    bits.Append(bit);
                    if ((i + 1) % 8 == 0) bits.Append(' ');
                }
                sb.AppendLine($"  @{pos,5}: {bits}");
            }
        }

        /// <summary>Try several grammars over a fixed-width window without committing to one.</summary>
        private static void DecodeWindow(StringBuilder sb, byte[] data, int contentBits, int start, int width)
        {
            // raw bits as hex bytes
            int byteStart = start / 8, byteEnd = Math.Min(data.Length, (start + width + 7) / 8 + 1);
            sb.AppendLine($"  bytes[{byteStart}..{byteEnd}): {BitConverter.ToString(data, byteStart, byteEnd - byteStart).Replace("-", " ")}");

            // sequential SIP chain
            var r1 = new Ue5BitReader(data, data.Length * 8) { Position = start };
            r1.SetBunchEnd(contentBits);
            var sips = new List<string>();
            for (int i = 0; i < 6 && r1.Position < start + width + 16; i++)
            {
                ulong? v = r1.ReadSip();
                if (v is null) { sips.Add("null"); break; }
                sips.Add($"{v}@+{r1.Position - start}");
            }
            sb.AppendLine($"  SIP chain: {(sips.Count > 0 ? string.Join(" ", sips) : "(none)")}");

            // SerializeInt(128) sequence (MAIN vector prefix grammar)
            var r2 = new Ue5BitReader(data, data.Length * 8) { Position = start };
            r2.SetBunchEnd(contentBits);
            var ints = new List<string>();
            for (int i = 0; i < 6 && r2.Position < start + width + 16; i++)
            {
                uint v;
                try { v = r2.ReadSerializeInt(128); } catch { break; }
                ints.Add($"{v}(nb={v & 0x3F},sc={(v >> 6) & 1})@+{r2.Position - start}");
            }
            sb.AppendLine($"  SI(128) seq: {string.Join(" ", ints)}");

            // u32 / u64 reads
            var r3 = new Ue5BitReader(data, data.Length * 8) { Position = start };
            r3.SetBunchEnd(contentBits);
            sb.AppendLine($"  u32x2: {r3.ReadUInt32()}, {r3.ReadUInt32()}   u32@+16: {new Ue5BitReader(data, data.Length * 8) { Position = start + 16 }.ReadUInt32()}");
        }

        private sealed record WalkBlock(string Type, string Sub, string Class, int PayloadBits, int EndPos, string Hex)
        {
            public override string ToString() =>
                $"{Type} sub={Sub} class={Class} payload={PayloadBits}b end={EndPos}{(Hex.Length > 0 ? " " + Hex : "")}";
        }

        private static List<WalkBlock> WalkFrom(byte[] content, int contentBits, int start, bool force,
            NetGuidExportTracker tracker)
        {
            var reader = new Ue5BitReader(content, content.Length * 8);
            reader.SetBunchEnd(contentBits);
            reader.Position = start;
            reader.ClearOverflow();
            var blocks = new List<WalkBlock>();
            for (int i = 0; i < 64; i++)
            {
                ContentBlockReader.ContentBlock? b;
                try
                {
                    b = ContentBlockReader.ReadBlock(ref reader, capturePayload: true,
                        tracker: tracker, channel: 3, forceUnconditionalGuid: force);
                }
                catch (Exception ex)
                {
                    blocks.Add(new WalkBlock("THREW:" + ex.GetType().Name, "-", "-", 0, reader.Position, ""));
                    break;
                }
                if (b is null) break;
                var blk = b.Value;
                blocks.Add(new WalkBlock(
                    blk.Type.ToString(),
                    $"{blk.SubGuid.ObjectId}|{blk.SubGuid.ServerId}",
                    $"{blk.ClassGuid.ObjectId}|{blk.ClassGuid.ServerId}",
                    blk.PayloadBits,
                    reader.Position,
                    blk.PayloadBytes is null || blk.PayloadBytes.Length == 0
                        ? ""
                        : BitConverter.ToString(blk.PayloadBytes, 0, Math.Min(blk.PayloadBytes.Length, 12)).Replace("-", "")));
                if (reader.Position >= contentBits) break;
            }
            return blocks;
        }

        /// <summary>All bit offsets in [from, contentBits-128] whose 128 LSB-first bits equal guid.</summary>
        private static List<int> FindGuidBits(byte[] data, int contentBits, FIntrepidNetworkGUID guid, int from)
        {
            uint lo = (uint)(guid.ObjectId & 0xFFFFFFFF);
            uint hi = (uint)(guid.ObjectId >> 32);
            var hits = new List<int>();
            int max = Math.Min(contentBits, data.Length * 8) - 128;
            for (int off = Math.Max(0, from); off <= max; off++) // bit-exact: stream is not byte-aligned
            {
                if (Match32(data, off, lo) && Match32(data, off + 32, hi))
                    hits.Add(off);
            }
            return hits;
        }

        private static bool Match32(byte[] data, int bitOff, uint value)
        {
            for (int i = 0; i < 32; i++)
            {
                int bit = (data[(bitOff + i) / 8] >> ((bitOff + i) % 8)) & 1;
                if (bit != (int)((value >> i) & 1)) return false;
            }
            return true;
        }
    }
}
