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
    /// Empirical probe: for every player-pawn actor-open channel (archetype 0x6D5B8B6E7A3DDD97),
    /// decode the SNA -> V3 content blocks -> post-V3 property substream, and dump the
    /// post-V3 (handle, payloadBits, rawValueHex) for handles 0..~20, highlighting the
    /// PlayerState (handle 15) and Controller (handle 16) object references.
    ///
    /// Goal: determine empirically how object references are encoded in the post-V3 stream
    /// (full 128-bit IntrepidNetGuid vs package-map SIP index) before committing to a
    /// pinning strategy for the local pawn + PlayerState channels. Output -> Debugging/output/pawn_postv3.txt
    /// </summary>
    public sealed class ReplayPawnPostV3Probe
    {
        private readonly ITestOutputHelper _output;
        public ReplayPawnPostV3Probe(ITestOutputHelper output) => _output = output;

        private const ulong PawnArchetype = 0x6D5B8B6E7A3DDD97;

        private static string ReportPath
        {
            get
            {
                foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                    for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                        if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                            return Path.Combine(d.FullName, "Debugging", "output", "pawn_postv3.txt");
                return Path.Combine(Path.GetTempPath(), "pawn_postv3.txt");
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
            public readonly List<string> PostV3 = new();
            public readonly HashSet<string> Paths = new();
        }

        [Fact]
        public void DumpPawnPostV3()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            var replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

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

                // SNA -> position reader at V3 content-block start (after 3 GUIDs + transform + residual).
                SpawnHeaderReader.ReadSpawnTransformTail(ref r);
                pi.V3StartBit = r.Position;

                // Walk V3 content blocks until termination.
                int blocks = 0;
                var v3r = new Ue5BitReader(region.Content, region.ContentBits);
                v3r.Position = pi.V3StartBit;
                while (true)
                {
                    var block = ContentBlockReader.ReadBlock(ref v3r, forceUnconditionalGuid: true);
                    if (block is null) break;
                    blocks++;
                    if (blocks > 64) { pi.BlockCount = -2; break; }
                }
                pi.BlockCount = blocks;

                // Post-V3 property substream.
                var pv = new Ue5BitReader(region.Content, region.ContentBits);
                pv.Position = v3r.Position;
                pv.SetBunchEnd(region.ContentBits);
                var props = ActorRootReader.DecodeProperties(ref pv, 64);
                foreach (var p in props)
                {
                    if (p.Handle > 22) continue;
                    string hex = p.RawValue.Length == 0 ? "<empty>"
                        : Convert.ToHexString(p.RawValue).ToLowerInvariant();
                    string tag = p.Handle == 15 ? " <== PlayerState" : p.Handle == 16 ? " <== Controller" : "";
                    pi.PostV3.Add($"    h{p.Handle} bits={p.PayloadBits} {hex}{tag}");
                }

                decoded.Add(region.Channel);
            }

            int pktIdx = 0;
            foreach (var rpkt in replay!.Packets)
            {
                if (rpkt.BunchBits == 0) { pktIdx++; continue; }
                foreach (var chunk in BunchFramingWalker.FramePacket(rpkt))
                {
                    if (chunk.Kind == BunchType.ActorOpen)
                    {
                        if (!infos.TryGetValue(chunk.Channel, out var pi))
                            infos[chunk.Channel] = pi = new PawnInfo { Channel = chunk.Channel };
                    }
                    reasm.Feed(chunk, rpkt.Raw);
                }
                pktIdx++;
            }
            reasm.AbandonAll();

            var pawns = infos.Values.Where(p => p.ArchetypeGuid == PawnArchetype).OrderBy(p => p.Channel).ToList();
            var sb = new StringBuilder();
            sb.AppendLine($"Pawn channels (arch=0x{PawnArchetype:X16}): {pawns.Count}");
            sb.AppendLine($"Total actor-open channels: {infos.Count}");
            sb.AppendLine();

            foreach (var pi in pawns)
            {
                sb.AppendLine($"=== ch={pi.Channel} actor=0x{pi.ActorGuid:X16} arch=0x{pi.ArchetypeGuid:X16} lvl=0x{pi.LevelGuid:X16} ===");
                sb.AppendLine($"    v3StartBit={pi.V3StartBit}  blockCount={pi.BlockCount}  paths={pi.Paths.Count}");
                foreach (string p in pi.Paths.Take(8)) sb.AppendLine($"      path: {p}");
                foreach (string line in pi.PostV3) sb.AppendLine(line);
                sb.AppendLine();
            }

            File.WriteAllText(ReportPath, sb.ToString());
            _output.WriteLine(sb.ToString());
            Assert.True(pawns.Count > 0);
        }
    }
}
