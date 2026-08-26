using System.Collections.Generic;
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
    /// Option-3 scan: pin the LOCAL player pawn + PlayerState in the CURRENT replay
    /// (replay_data.bin) by following the PC-&gt;pawn possession reference.
    ///
    /// Approach: reassemble every channel's regions (opens + later bunches). Record each
    /// player-pawn channel's full 128-bit SNA GUID. Then scan EVERY channel's regions for a
    /// 128-bit window equal to a pawn SNA GUID — the channel that references a pawn is the
    /// PlayerController (it possesses the pawn). That pawn is the local player's pawn.
    /// Repeat analogously for PlayerState archetype to pin the local PlayerState.
    ///
    /// Output -> Debugging/output/local_player_scan.txt
    /// </summary>
    public sealed class ReplayLocalPlayerScan
    {
        private readonly ITestOutputHelper _output;
        public ReplayLocalPlayerScan(ITestOutputHelper output) => _output = output;

        private const ulong PawnArchetype = 0x6D5B8B6E7A3DDD97;

        private static string ReportPath
        {
            get
            {
                foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                    for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                        if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                            return Path.Combine(d.FullName, "Debugging", "output", "local_player_scan.txt");
                return Path.Combine(Path.GetTempPath(), "local_player_scan.txt");
            }
        }

        private static (ulong obj, uint srv, uint rnd) ReadGuidAt(byte[] b, int bit)
        {
            uint Lo(byte[] d, int o) { uint v = 0; for (int i = 0; i < 32; i++) if (((d[(o + i) / 8] >> ((o + i) & 7)) & 1) != 0) v |= 1u << i; return v; }
            uint lo = Lo(b, bit), hi = Lo(b, bit + 32), srv = Lo(b, bit + 64), rnd = Lo(b, bit + 96);
            return (lo | ((ulong)hi << 32), srv, rnd);
        }

        [Fact]
        public void ScanLocalPlayer()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            var replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            var pawnGuids = new Dictionary<(ulong, uint, uint), int>();
            var channelArchetype = new Dictionary<int, ulong>();
            var actorOpens = new HashSet<int>();
            var matches = new List<string>();

            var reasm = new PartialReassembler(OnRegion, filterNonActorChannels: false);

            void OnRegion(CompletedRegion region)
            {
                if (region.ContentBits < 384) return;
                var g = ReadGuidAt(region.Content, 0);
                var arch = ReadGuidAt(region.Content, 128);
                // region.Content starts at SNA only for actor-open bunches; delta bunches begin
                // differently, so gate archetype capture on known actor-open channels.
                if (actorOpens.Contains(region.Channel))
                {
                    channelArchetype[region.Channel] = arch.obj;
                    if (arch.obj == PawnArchetype)
                        pawnGuids[(g.obj, g.srv, g.rnd)] = region.Channel;
                }

                // Scan this region for any 128-bit window matching a known pawn SNA GUID.
                for (int off = 0; off + 128 <= region.ContentBits; off++)
                {
                    var w = ReadGuidAt(region.Content, off);
                    if (pawnGuids.TryGetValue((w.obj, w.srv, w.rnd), out int pawnCh) && pawnCh != region.Channel)
                        matches.Add($"ch{region.Channel} (arch=0x{arch.obj:X16}) region#{region.RegionIndex} chSeq={region.ChSeq} bit={off} -> PAWN ch{pawnCh} (0x{g.obj:X16})");
                }
            }

            int pktIdx = 0;
            foreach (var rpkt in replay!.Packets)
            {
                if (rpkt.BunchBits == 0) { pktIdx++; continue; }
                foreach (var chunk in BunchFramingWalker.FramePacket(rpkt))
                {
                    if (chunk.Kind == BunchType.ActorOpen)
                        actorOpens.Add(chunk.Channel);
                    reasm.Feed(chunk, rpkt.Raw);
                }
                pktIdx++;
            }
            reasm.AbandonAll();

            var sb = new StringBuilder();
            sb.AppendLine($"Pawn channels (arch=0x{PawnArchetype:X16}): {pawnGuids.Count}");
            sb.AppendLine($"Total actor-open channels: {channelArchetype.Count}");
            sb.AppendLine();
            sb.AppendLine("=== Channels whose regions reference a player-pawn SNA GUID (PC-possess link) ===");
            if (matches.Count == 0)
                sb.AppendLine("  (none found via 128-bit SNA window — pawn ref may be 73-bit form)");
            foreach (var m in matches.Distinct())
                sb.AppendLine("  " + m);
            sb.AppendLine();
            sb.AppendLine("=== Top archetypes (to identify PC / PlayerState) ===");
            var archCounts = new Dictionary<ulong, int>();
            foreach (var a in channelArchetype.Values)
            {
                if (archCounts.TryGetValue(a, out int c)) archCounts[a] = c + 1;
                else archCounts[a] = 1;
            }
            foreach (var kv in archCounts.OrderByDescending(k => k.Value).Take(25))
                sb.AppendLine($"  arch=0x{kv.Key:X16}  channels={kv.Value}");

            File.WriteAllText(ReportPath, sb.ToString());
            _output.WriteLine(sb.ToString());
            Assert.True(true);
        }
    }
}
