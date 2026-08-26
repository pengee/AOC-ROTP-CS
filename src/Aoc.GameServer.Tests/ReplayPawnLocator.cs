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
    /// Structural locator for the player-pawn and PlayerState actor-open channels in the full
    /// 7.7 MB replay. Class names are NOT on the wire (0 occurrences of "Pawn"/"PlayerState"/
    /// "PlayerController"/"AoCPlayer" in the whole bin), so channels are identified by their SNA
    /// archetype GUID (grouped — the player pawn / PlayerState each share ONE archetype GUID across
    /// all spawned players) plus their export-section sub-object path signatures.
    ///
    /// For every actor-open channel we record: actor GUID, archetype GUID, and the export paths
    /// observed on that channel (component / sub-object names). Output -> Debugging/output/pawn_locator.txt
    /// </summary>
    public sealed class ReplayPawnLocator
    {
        private readonly ITestOutputHelper _output;
        public ReplayPawnLocator(ITestOutputHelper output) => _output = output;

        private static string ReportPath
        {
            get
            {
                foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                    for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                        if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                            return Path.Combine(d.FullName, "Debugging", "output", "pawn_locator.txt");
                return Path.Combine(Path.GetTempPath(), "pawn_locator.txt");
            }
        }

        private sealed class ChannelInfo
        {
            public int Channel;
            public ulong ActorGuid;
            public ulong ArchetypeGuid;
            public ulong LevelGuid;
            public readonly HashSet<string> Paths = new();
            public int RegionCount;
        }

        [Fact]
        public void LocatePawnAndPlayerState()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            var replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            var infos = new Dictionary<int, ChannelInfo>();
            var decoded = new HashSet<int>();

            var reasm = new PartialReassembler(
                OnRegion,
                filterNonActorChannels: true,
                onExport: (ch, guid) =>
                {
                    if (guid.Path is not null && infos.TryGetValue(ch, out var ci))
                        ci.Paths.Add(guid.Path);
                });

            void OnRegion(CompletedRegion region)
            {
                if (!infos.TryGetValue(region.Channel, out var ci)) return;
                if (decoded.Contains(region.Channel)) return;      // only the first (open) region
                if (region.ContentBits < 384) return;
                var r = new Ue5BitReader(region.Content, region.ContentBits);
                r.SetBunchEnd(region.ContentBits);
                ci.ActorGuid = IntrepidNetGuid.Read(ref r).ObjectId;
                ci.ArchetypeGuid = IntrepidNetGuid.Read(ref r).ObjectId;
                ci.LevelGuid = IntrepidNetGuid.Read(ref r).ObjectId;
                ci.RegionCount++;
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
                        if (!infos.TryGetValue(chunk.Channel, out var ci))
                            infos[chunk.Channel] = ci = new ChannelInfo { Channel = chunk.Channel };
                    }
                    reasm.Feed(chunk, rpkt.Raw);
                }
                pktIdx++;
            }
            reasm.AbandonAll();

            var sb = new StringBuilder();
            sb.AppendLine($"Actor-open channels found: {infos.Count}");
            sb.AppendLine();

            var byArch = new Dictionary<ulong, List<ChannelInfo>>();
            foreach (var ci in infos.Values)
            {
                if (!byArch.TryGetValue(ci.ArchetypeGuid, out var list))
                    byArch[ci.ArchetypeGuid] = list = new();
                list.Add(ci);
            }

            sb.AppendLine("=== Archetype GUID clusters (player pawn / PlayerState share one GUID each) ===");
            foreach (var (arch, list) in byArch.OrderByDescending(kv => kv.Value.Count))
            {
                sb.AppendLine($"arch=0x{arch:X16}  channels={list.Count}  samplePaths=[{string.Join(", ", list.First().Paths.Take(6))}]");
            }
            sb.AppendLine();

            sb.AppendLine("=== Per open channel: ch, actorGuid, archGuid, #paths, paths ===");
            foreach (var ci in infos.Values.OrderBy(c => c.Channel))
            {
                sb.AppendLine($"ch={ci.Channel,-5} actor=0x{ci.ActorGuid:X16} arch=0x{ci.ArchetypeGuid:X16} paths={ci.Paths.Count}");
                foreach (string p in ci.Paths.Take(12))
                    sb.AppendLine($"      {p}");
            }

            File.WriteAllText(ReportPath, sb.ToString());
            _output.WriteLine(sb.ToString());
            Assert.True(true);
        }
    }
}
