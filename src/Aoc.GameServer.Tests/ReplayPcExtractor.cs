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
    /// Extracts every AoCPlayerControllerBP_C actor-open bunch from the full 7.7 MB replay
    /// (<c>replay_data.bin</c>) and writes each as a reassembled fixture
    /// (<c>captured_pc_spawn_reassembled_ch&lt;NN&gt;.bin</c>) into Debugging/output.
    ///
    /// This is the GENUINE counterpart to the disowned hand-reassembled
    /// <c>the reassembled PC spawn capture</c>: instead of a hand-built file (which the corpus
    /// rejected as a phantom — its bytes contain none of the derived component GUIDs), we slice
    /// the real capture by the PC archetype GUID, exactly as <see cref="ReplayPawnExtractor"/>
    /// slices pawns by the pawn archetype GUID.
    ///
    /// The slice is pawn/PC-TYPE-AGNOSTIC: a channel is selected purely by its SNA archetype
    /// GUID (here 0x30A512B3... = AoCPlayerControllerBP_C, SpawnEmitters.PcArchetypeObj). The
    /// layout (SNA 3x IntrepidNetGUID + V3 content blocks + post-V3 property substream) matches
    /// the emitter output once GUIDs are remapped to emulator values, so it is a direct, genuine
    /// structure oracle.
    ///
    /// Used offline only — never fed into the running emulator (no splicing into runtime).
    /// </summary>
    public sealed class ReplayPcExtractor
    {
        private readonly ITestOutputHelper _output;
        public ReplayPcExtractor(ITestOutputHelper output) => _output = output;

        // AoCPlayerControllerBP_C SNA archetype GUID (SpawnEmitters.PcArchetypeObj).
        private const ulong PcArchetype = 3503756484819958835UL;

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

        private sealed class PcInfo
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
        public void ExtractAllPcs()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            var replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);
            string outDir = OutDir;
            Directory.CreateDirectory(outDir);

            var infos = new Dictionary<int, PcInfo>();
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
                if (pi.ArchetypeGuid != PcArchetype) { decoded.Add(region.Channel); return; }

                // PC channel: capture content + walk V3 blocks for the manifest.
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
                        infos[chunk.Channel] = new PcInfo { Channel = chunk.Channel };
                    reasm.Feed(chunk, rpkt.Raw);
                }
            }
            reasm.AbandonAll();

            var pcs = infos.Values.Where(p => p.ArchetypeGuid == PcArchetype && p.Content is not null)
                .OrderBy(p => p.Channel).ToList();

            var sb = new StringBuilder();
            sb.AppendLine($"PC channels extracted: {pcs.Count} (archetype 0x{PcArchetype:X16})");
            sb.AppendLine($"Total actor-open channels seen: {infos.Count}");
            sb.AppendLine();

            foreach (var pi in pcs)
            {
                string file = Path.Combine(outDir, $"captured_pc_spawn_reassembled_ch{pi.Channel}.bin");
                File.WriteAllBytes(file, pi.Content!);
                long bytes = new FileInfo(file).Length;
                sb.AppendLine($"ch={pi.Channel,-4} actor=0x{pi.ActorGuid:X16} lvl=0x{pi.LevelGuid:X16} " +
                              $"v3Start={pi.V3StartBit} blocks={pi.BlockCount} bits={pi.ContentBits} -> {bytes}B");
                foreach (string p in pi.Paths.Take(8)) sb.AppendLine($"      path: {p}");
            }

            string manifest = Path.Combine(outDir, "captured_pc_spawn_manifest.txt");
            File.WriteAllText(manifest, sb.ToString());
            _output.WriteLine(sb.ToString());
            Assert.True(pcs.Count >= 1, $"expected >=1 PC channel (archetype 0x{PcArchetype:X16}), got {pcs.Count}");
        }
    }
}
