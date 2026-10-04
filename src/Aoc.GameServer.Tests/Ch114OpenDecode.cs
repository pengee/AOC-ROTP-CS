// Phase A of the ch114 terrain-cell emitter (2026-10-04, plan-approved): carve the genuine
// capture's ch114 (LandscapeStreamingProxy terrain cell) bunches and decode the OPEN bunch
// entry-by-entry so the emitter can carry capture-derived VALUES (Option-2: no captured bytes).
// Report -> Debugging/output/ch114_open_decode.txt. Never hard-fails on decode surprises; the
// census numbers are the ground truth for WorldStreamingEmitter.BuildCh114OpenBunch.

using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class Ch114OpenDecode(ITestOutputHelper output)
    {
        private const int TerrainChannel = 114;

        private static readonly string FixturePath =
            Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");

        [Fact]
        public void Dump_Ch114_Bunches()
        {
            Assert.True(File.Exists(FixturePath));
            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);

            var lines = new List<string>();
            var kindCounts = new SortedDictionary<string, int>();
            var opens = new List<(int Pkt, BunchChunk Chunk)>();
            var exports = new List<(int Pkt, BunchChunk Chunk)>();
            var updateBits = new List<int>();

            for (int i = 0; i < replay!.Packets.Count; i++)
            {
                ReplayPacket pkt = replay.Packets[i];
                if (pkt.BunchBits == 0) { continue; }
                foreach (BunchChunk chunk in BunchFramingWalker.FramePacket(pkt))
                {
                    if (chunk.Channel != TerrainChannel) { continue; }
                    string kind = chunk.Kind.ToString();
                    kindCounts[kind] = kindCounts.GetValueOrDefault(kind) + 1;
                    switch (chunk.Kind)
                    {
                        case BunchType.ActorOpen:
                            opens.Add((i, chunk));
                            break;
                        case BunchType.GUIDExport:
                            exports.Add((i, chunk));
                            break;
                        case BunchType.ActorUpdate:
                            updateBits.Add((int)chunk.ContentBitCount);
                            break;
                    }
                }
            }

            lines.Add("=== ch114 census ===");
            foreach ((string kind, int n) in kindCounts)
            {
                lines.Add($"  {kind}: {n}");
            }
            lines.Add($"  opens: {opens.Count}, first at pkt#{(opens.Count > 0 ? opens[0].Pkt : -1)}");
            lines.Add($"  updates: {updateBits.Count} bunches, totalBits={updateBits.Sum():N0}, " +
                      $"min={updateBits.DefaultIfEmpty(0).Min()}, max={updateBits.DefaultIfEmpty(0).Max()}");
            lines.Add(string.Empty);

            // Decode EVERY open (the cell re-opens as the player moves - compare them for a
            // shared static template vs per-cell values).
            for (int oi = 0; oi < opens.Count; oi++)
            {
                (int pktIdx, BunchChunk chunk) = opens[oi];
                lines.Add($"=== open #{oi} pkt#{pktIdx} chSeq={chunk.ChSeq} " +
                          $"content=[{chunk.ContentStartBit}, +{chunk.ContentBitCount}) " +
                          $"partialInitial={chunk.PartialInitial} partialFinal={chunk.PartialFinal} ===");
                DecodeOpen(replay.Packets[pktIdx], chunk, lines);
                lines.Add(string.Empty);
            }

            // One GUIDExport decode (the first).
            if (exports.Count > 0)
            {
                (int pktIdx, BunchChunk chunk) = exports[0];
                lines.Add($"=== GUIDExport pkt#{pktIdx} chSeq={chunk.ChSeq} " +
                          $"content=[{chunk.ContentStartBit}, +{chunk.ContentBitCount}) ===");
                Ue5BitReader r = new(replay.Packets[pktIdx].Raw, replay.Packets[pktIdx].Raw.Length * 8)
                { Position = chunk.ContentStartBit };
                ReadExportSection(ref r, chunk.ContentStartBit + (int)chunk.ContentBitCount, lines, "  ");
                lines.Add(string.Empty);
            }

            string outPath = RepoOutputPath("ch114_open_decode.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
            File.WriteAllLines(outPath, lines);
            foreach (string line in lines)
            {
                output.WriteLine(line);
            }
        }

        private static void DecodeOpen(ReplayPacket pkt, BunchChunk chunk, List<string> lines)
        {
            Ue5BitReader r = new(pkt.Raw, pkt.Raw.Length * 8) { Position = chunk.ContentStartBit };
            int end = chunk.ContentStartBit + (int)chunk.ContentBitCount;

            lines.Add($"  header: rel={chunk.IsReliable} open={chunk.IsOpen} partial={chunk.IsPartial} " +
                      $"initial={chunk.PartialInitial} final={chunk.PartialFinal} pme={chunk.HasExports} " +
                      $"name={chunk.ChannelName}");

            if (chunk.HasExports)
            {
                ReadExportSection(ref r, end, lines, "  ");
            }
            else
            {
                lines.Add("  (no pme bit - no export section)");
            }

            // The SNA follows the exports.
            try
            {
                int snaStart = r.Position;
                SerializeNewActorHeader sna = SpawnHeaderReader.ReadSerializeNewActor(ref r);
                lines.Add($"  SNA @bit{snaStart} ({r.Position - snaStart} bits): " +
                          $"actor=[obj 0x{sna.Actor.ObjectId:X} sid={sna.Actor.ServerId} rnd={sna.Actor.Randomizer}] " +
                          $"archetype=[obj 0x{sna.Archetype.ObjectId:X} sid={sna.Archetype.ServerId}] " +
                          $"level=[obj 0x{sna.Level.ObjectId:X}]");
                lines.Add($"    transform: hasLoc={sna.Transform.Location.Has} hasRot={sna.Transform.Rotation.Has} " +
                          $"hasScale={sna.Transform.Scale.Has} hasVel={sna.Transform.Velocity.Has}");
                if (sna.Transform.Location.Has)
                {
                    lines.Add($"    loc=({sna.Transform.Location.X:F1}, {sna.Transform.Location.Y:F1}, {sna.Transform.Location.Z:F1})");
                }
            }
            catch (Exception ex)
            {
                lines.Add($"  SNA decode FAILED at bit{r.Position}: {ex.Message}");
            }

            int leftover = end - r.Position;
            lines.Add($"  leftover after SNA: {leftover} bits (end={end}, pos={r.Position})");
        }

        /// <summary>
        /// The export section: [bHasRepLayoutExport 1][NumGUIDs u32][entries]. Mirrors
        /// PackageMapExporter.WriteExportEntry's wire form: [GUID 128b][flags byte]
        /// [if hasPath: recursive outer FIRST, then path FString][if hasChecksum: u32].
        /// ObjectId==0 = the null-outer terminator (no flags byte).
        /// </summary>
        private static void ReadExportSection(ref Ue5BitReader r, int end, List<string> lines, string indent)
        {
            int hasRepLayout = r.ReadBit();
            uint count = r.ReadUInt32();
            lines.Add($"{indent}exports: bHasRepLayoutExport={hasRepLayout} count={count} @bit{r.Position}");
            for (uint i = 0; i < count && r.Position < end; i++)
            {
                int entryStart = r.Position;
                try
                {
                    ExportEntry e = ReadExportEntry(ref r, 0);
                    string chain = DescribeChain(e);
                    lines.Add($"{indent}  [{i}] @bit{entryStart} ({r.Position - entryStart} bits) flags=" +
                              $"[path={e.HasPath} noLoad={e.NoLoad} ck={e.HasChecksum}] {chain}");
                }
                catch (Exception ex)
                {
                    lines.Add($"{indent}  [{i}] @bit{entryStart} DECODE FAILED: {ex.Message}");
                    return;
                }
            }
        }

        private static ExportEntry ReadExportEntry(ref Ue5BitReader r, int depth)
        {
            FIntrepidNetworkGUID guid = IntrepidNetGuid.Read(ref r);
            var e = new ExportEntry { Guid = guid };
            if (guid.ObjectId == 0 || depth > 16)
            {
                return e; // null-outer terminator
            }
            byte flags = r.ReadUInt8();
            e.HasPath = (flags & 0x01) != 0;
            e.NoLoad = (flags & 0x02) != 0;
            e.HasChecksum = (flags & 0x04) != 0;
            if (!e.HasPath)
            {
                return e;
            }
            e.Outer = ReadExportEntry(ref r, depth + 1);
            e.Path = r.ReadFString();
            if (e.HasChecksum)
            {
                e.Checksum = r.ReadUInt32();
            }
            return e;
        }

        private static string DescribeChain(ExportEntry e)
        {
            if (e.Guid.ObjectId == 0)
            {
                return "NULL";
            }
            string self = $"guid=[obj 0x{e.Guid.ObjectId:X} sid={e.Guid.ServerId} rnd={e.Guid.Randomizer}] " +
                          $"flags=[path={e.HasPath} noLoad={e.NoLoad} ck={e.HasChecksum}]";
            if (!e.HasPath)
            {
                return self + " (no path)";
            }
            string outer = e.Outer is null ? "outer=<absent!>" : "outer<-" + DescribeChain(e.Outer);
            return $"{self} path=\"{e.Path}\"" + (e.HasChecksum ? $" ck=0x{e.Checksum:X}" : "") + " " + outer;
        }

        // Debugging/output sits next to the repo root (Debugging/output rule), not under bin/.
        private static string RepoOutputPath(string fileName)
        {
            DirectoryInfo? dir = new(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.sln")) &&
                   !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.slnx")))
            {
                dir = dir.Parent;
            }
            string root = dir is null ? AppContext.BaseDirectory : dir.FullName;
            return Path.Combine(root, "Debugging", "output", fileName);
        }

        /// <summary>
        /// Phase A2 (2026-10-04, user-approved): decode the genuine capture's 6,926 ch114
        /// ActorUpdate bunches. Attempt 1 (the bare post-V3 field loop) produced no-props for
        /// 98% — the updates are CONTENT-BLOCK streams (the same family as the possession
        /// delta: [hasRepLayout][bIsActor][blocks...]). This pass walks each update with the
        /// production <see cref="Aoc.Protocol.Replication.ContentBlockReader.ReadBlock"/>,
        /// histograms the block types and sub-GUIDs, and captures payload samples. Report ->
        /// Debugging/output/ch114_updates_decode.txt. Never hard-fails.
        /// </summary>
        [Fact]
        public void Decode_Ch114_Updates()
        {
            Assert.True(File.Exists(FixturePath));
            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);

            var lines = new List<string>();
            var updates = new List<(int Pkt, BunchChunk Chunk)>();
            for (int i = 0; i < replay!.Packets.Count; i++)
            {
                ReplayPacket pkt = replay.Packets[i];
                if (pkt.BunchBits == 0) { continue; }
                foreach (BunchChunk chunk in BunchFramingWalker.FramePacket(pkt))
                {
                    if (chunk.Channel == TerrainChannel && chunk.Kind == BunchType.ActorUpdate)
                    {
                        updates.Add((i, chunk));
                    }
                }
            }
            lines.Add($"ch114 ActorUpdate bunches: {updates.Count}");

            var blockTypeCounts = new SortedDictionary<string, int>();
            var guidCounts = new SortedDictionary<string, int>();
            var payloadSizeHist = new SortedDictionary<int, int>();
            int blocksTotal = 0;
            int bunchesWithBlocks = 0;
            var payloadSamples = new List<string>();
            int fullWalks = 0;   // the walk consumed to the bunch end
            int partialWalks = 0;

            for (int u = 0; u < updates.Count; u++)
            {
                (int pktIdx, BunchChunk chunk) = updates[u];
                ReplayPacket pkt = replay.Packets[pktIdx];
                int start = chunk.ContentStartBit + chunk.ContentShift;
                int bits = (int)chunk.ContentBitCount;
                byte[] payload;
                try
                {
                    payload = new Ue5BitReader(pkt.Raw, pkt.Raw.Length * 8).GetBytesAt(start, bits);
                }
                catch
                {
                    continue;
                }

                var reader = new Ue5BitReader(payload, payload.Length * 8);
                reader.SetBunchEnd(payload.Length * 8);
                int blocksInBunch = 0;
                int consumedAtEnd;
                while (reader.RemainingBunchBits > 1 && blocksInBunch < 64)
                {
                    Aoc.Protocol.Replication.ContentBlockReader.ContentBlock? blk;
                    try
                    {
                        blk = Aoc.Protocol.Replication.ContentBlockReader.ReadBlock(
                            ref reader, capturePayload: true, channel: TerrainChannel);
                    }
                    catch
                    {
                        break;
                    }
                    if (blk is null) { break; }
                    blocksInBunch++;
                    blocksTotal++;
                    string typeName = blk.Value.Type.ToString();
                    blockTypeCounts[typeName] = blockTypeCounts.GetValueOrDefault(typeName) + 1;
                    if (blk.Value.SubGuid.IsValid)
                    {
                        string g = $"obj 0x{blk.Value.SubGuid.ObjectId:X} sid={blk.Value.SubGuid.ServerId}";
                        guidCounts[g] = guidCounts.GetValueOrDefault(g) + 1;
                    }
                    if (blk.Value.PayloadBits > 0)
                    {
                        int bucket = blk.Value.PayloadBits switch
                        {
                            <= 16 => 16, <= 64 => 64, <= 256 => 256, <= 1024 => 1024,
                            <= 4096 => 4096, <= 16384 => 16384, _ => 65536,
                        };
                        payloadSizeHist[bucket] = payloadSizeHist.GetValueOrDefault(bucket) + 1;
                        if (payloadSamples.Count < 25 && blk.Value.PayloadBits is > 0 and <= 2048)
                        {
                            var pb = blk.Value.PayloadBytes ?? Array.Empty<byte>();
                            var hex = Convert.ToHexString(pb, 0, Math.Min(pb.Length, 24)).ToLowerInvariant();
                            payloadSamples.Add($"pkt#{pktIdx} blk{blk.Value.Index} {typeName} " +
                                               $"payload={blk.Value.PayloadBits}b head={hex}");
                        }
                    }
                }
                consumedAtEnd = reader.Position;
                if (blocksInBunch > 0) { bunchesWithBlocks++; }
                if (consumedAtEnd >= payload.Length * 8 - 8) { fullWalks++; } else { partialWalks++; }
            }

            lines.Add($"blocks total: {blocksTotal}; bunches with blocks: {bunchesWithBlocks}/{updates.Count}");
            lines.Add($"walk outcomes: full-to-end={fullWalks}, partial={partialWalks}");
            lines.Add("=== block types ===");
            foreach ((string t, int n) in blockTypeCounts.OrderByDescending(kv => kv.Value))
            {
                lines.Add($"  {t}: {n}");
            }
            lines.Add("=== sub-GUIDs (top 15) ===");
            foreach ((string g, int n) in guidCounts.OrderByDescending(kv => kv.Value).Take(15))
            {
                lines.Add($"  {g}: {n}");
            }
            lines.Add("=== payload size buckets (bits) ===");
            foreach ((int b, int n) in payloadSizeHist)
            {
                lines.Add($"  <= {b}: {n}");
            }
            lines.Add("=== payload samples (up to 25, small payloads) ===");
            foreach (string s in payloadSamples)
            {
                lines.Add("  " + s);
            }

            string outPath = RepoOutputPath("ch114_updates_decode.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
            File.WriteAllLines(outPath, lines);
            foreach (string line in lines.Take(40))
            {
                output.WriteLine(line);
            }
        }
    }
}
