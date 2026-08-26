using System.Text;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Extracts every player-pawn actor-open bunch from the full 7.7 MB replay
    /// (<c>replay_data.bin</c>) and writes each as a reassembled fixture
    /// (<c>captured_pawn_spawn_reassembled_ch&lt;NN&gt;.bin</c>) into Debugging/output.
    ///
    /// The slice is pawn-TYPE-AGNOSTIC: a channel is selected purely by its SNA
    /// archetype GUID (here 0x6D5B8B6E7A3DDD97 = APlayerPawn_C). To extract goblins,
    /// service buildings, or any other pawn class, only the target archetype GUID
    /// changes — the slicing pipeline is identical (see memory pawn-is-generic-apawn-emit-all).
    ///
    /// Each slice is the <see cref="PartialReassembler"/> export-stripped region:
    /// SNA (3x IntrepidNetGUID) + V3 content blocks + post-V3 property substream —
    /// exactly the layout of the committed the reassembled PC spawn capture, so it is
    /// directly comparable to emitter output once GUIDs are remapped to emulator values.
    ///
    /// A manifest (captured_pawn_spawn_manifest.txt) records, per channel: actor /
    /// archetype / level GUID, export paths, v3StartBit, and V3 block count — the data
    /// needed to later (a) pick the LOCAL pawn (via the verified Pawn wire handle map)
    /// and (b) pin the PlayerState channel (archetype hunt / handle-map cross-ref).
    /// </summary>
    public sealed class ReplayPawnExtractor
    {
        private readonly ITestOutputHelper _output;
        public ReplayPawnExtractor(ITestOutputHelper output) => _output = output;

        private const ulong PawnArchetype = 0x6D5B8B6E7A3DDD97;

        private static string OutDir
        {
            get
            {
                foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                    for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                        if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                            return Path.Combine(d.FullName, "Debugging", "output");
                return Path.GetTempPath();
            }
        }

        private sealed class PawnInfo
        {
            public int Channel;
            public ulong ActorGuid;
            public ulong ArchetypeGuid;
            public ulong LevelGuid;
            public int V3StartBit;
            public int BlockCount = -1;
            public int ContentBits;
            public readonly HashSet<string> Paths = new();
            public byte[]? Content;
        }

        [Fact]
        public void ExtractAllPawns()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            var replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);
            string outDir = OutDir;
            Directory.CreateDirectory(outDir);

            var infos = new Dictionary<int, PawnInfo>();
            var decoded = new HashSet<int>();

            var reasm = new PartialReassembler(
                OnRegion,
                filterNonActorChannels: true,
                onExport: (ch, guid) =>
                {
                    if (guid.Path is not null && infos.TryGetValue(ch, out var pi))
                        pi.Paths.Add(guid.Path);
                });

            void OnRegion(CompletedRegion region)
            {
                if (!infos.TryGetValue(region.Channel, out var pi)) return;
                if (decoded.Contains(region.Channel)) return;
                if (region.ContentBits < 384) return;

                var r = new Ue5BitReader(region.Content, region.ContentBits);
                r.SetBunchEnd(region.ContentBits);
                pi.ActorGuid = IntrepidNetGuid.Read(ref r).ObjectId;
                pi.ArchetypeGuid = IntrepidNetGuid.Read(ref r).ObjectId;
                pi.LevelGuid = IntrepidNetGuid.Read(ref r).ObjectId;
                if (pi.ArchetypeGuid != PawnArchetype) { decoded.Add(region.Channel); return; }

                // Pawn channel: capture content + walk V3 blocks for the manifest.
                pi.ContentBits = region.ContentBits;
                pi.Content = region.Content.ToArray();
                SpawnHeaderReader.ReadSpawnTransformTail(ref r);
                pi.V3StartBit = r.Position;
                var v3r = new Ue5BitReader(region.Content, region.ContentBits);
                v3r.Position = pi.V3StartBit;
                int blocks = 0;
                while (true)
                {
                    var block = ContentBlockReader.ReadBlock(ref v3r, forceUnconditionalGuid: true);
                    if (block is null) break;
                    if (++blocks > 64) { pi.BlockCount = -2; break; }
                }
                pi.BlockCount = blocks;
                decoded.Add(region.Channel);
            }

            foreach (var rpkt in replay!.Packets)
            {
                if (rpkt.BunchBits == 0) continue;
                foreach (var chunk in BunchFramingWalker.FramePacket(rpkt))
                {
                    if (chunk.Kind == BunchType.ActorOpen && !infos.ContainsKey(chunk.Channel))
                        infos[chunk.Channel] = new PawnInfo { Channel = chunk.Channel };
                    reasm.Feed(chunk, rpkt.Raw);
                }
            }
            reasm.AbandonAll();

            var pawns = infos.Values.Where(p => p.ArchetypeGuid == PawnArchetype && p.Content is not null)
                .OrderBy(p => p.Channel).ToList();

            var sb = new StringBuilder();
            sb.AppendLine($"Pawn channels extracted: {pawns.Count} (archetype 0x{PawnArchetype:X16})");
            sb.AppendLine($"Total actor-open channels seen: {infos.Count}");
            sb.AppendLine();

            foreach (var pi in pawns)
            {
                string file = Path.Combine(outDir, $"captured_pawn_spawn_reassembled_ch{pi.Channel}.bin");
                File.WriteAllBytes(file, pi.Content!);
                long bytes = new FileInfo(file).Length;
                sb.AppendLine($"ch={pi.Channel,-4} actor=0x{pi.ActorGuid:X16} lvl=0x{pi.LevelGuid:X16} " +
                              $"v3Start={pi.V3StartBit} blocks={pi.BlockCount} bits={pi.ContentBits} -> {bytes}B");
                foreach (string p in pi.Paths.Take(8)) sb.AppendLine($"      path: {p}");
            }

            string manifest = Path.Combine(outDir, "captured_pawn_spawn_manifest.txt");
            File.WriteAllText(manifest, sb.ToString());
            _output.WriteLine(sb.ToString());
            Assert.True(pawns.Count >= 12, $"expected >=12 pawn channels, got {pawns.Count}");
        }
    }
}
