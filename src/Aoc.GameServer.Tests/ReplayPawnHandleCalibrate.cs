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
    /// Calibrate the real property-handle width (maxHandle) for the pawn post-V3 stream.
    /// The existing probe used maxHandle=64 which is misaligned (produces a 7172-bit
    /// "property"). Try several candidate maxHandle values and report the handle sequence;
    /// the correct width yields small, ascending handles with plausible payloadBits (no
    /// multi-thousand-bit entries) and consumes the bunch cleanly.
    ///
    /// Output -> Debugging/output/pawn_handle_calib.txt
    /// </summary>
    public sealed class ReplayPawnHandleCalibrate
    {
        private readonly ITestOutputHelper _output;
        public ReplayPawnHandleCalibrate(ITestOutputHelper output) => _output = output;

        private const ulong PawnArchetype = 0x6D5B8B6E7A3DDD97;
        private const int TargetChannel = 78;

        private static string ReportPath
        {
            get
            {
                foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                    for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                        if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                            return Path.Combine(d.FullName, "Debugging", "output", "pawn_handle_calib.txt");
                return Path.Combine(Path.GetTempPath(), "pawn_handle_calib.txt");
            }
        }

        [Fact]
        public void Calibrate()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            var replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            byte[]? content = null;
            int contentBits = 0;

            var reasm = new PartialReassembler(OnRegion, filterNonActorChannels: false);
            void OnRegion(CompletedRegion region)
            {
                if (region.Channel != TargetChannel) return;
                if (content is not null) return;
                if (region.ContentBits < 384) return;
                content = region.Content;
                contentBits = region.ContentBits;
            }

            foreach (var rpkt in replay!.Packets)
            {
                if (rpkt.BunchBits == 0) continue;
                foreach (var chunk in BunchFramingWalker.FramePacket(rpkt))
                    reasm.Feed(chunk, rpkt.Raw);
            }
            reasm.AbandonAll();

            Assert.NotNull(content);
            var r = new Ue5BitReader(content, contentBits);
            r.SetBunchEnd(contentBits);
            // Skip SNA (3 GUIDs) + transform tail to reach post-V3.
            IntrepidNetGuid.Read(ref r); IntrepidNetGuid.Read(ref r); IntrepidNetGuid.Read(ref r);
            SpawnHeaderReader.ReadSpawnTransformTail(ref r);
            // Walk V3 blocks to reach the post-V3 property substream.
            while (true)
            {
                var block = ContentBlockReader.ReadBlock(ref r, forceUnconditionalGuid: true);
                if (block is null) break;
            }

            var sb = new StringBuilder();
            sb.AppendLine($"ch={TargetChannel} postV3 start bit={r.Position} of {contentBits}");

            foreach (uint mh in new uint[] { 16, 17, 31, 32, 33, 47, 48, 63, 64, 65, 127 })
            {
                var rv = new Ue5BitReader(content, contentBits);
                rv.Position = r.Position;
                rv.SetBunchEnd(contentBits);
                var props = ActorRootReader.DecodeProperties(ref rv, (int)mh);
                int garbage = 0;
                var head = new List<string>();
                foreach (var p in props)
                {
                    if (p.PayloadBits > 1000) garbage++;
                    if (head.Count < 18)
                        head.Add($"h{p.Handle}({p.PayloadBits})");
                }
                sb.AppendLine($"  maxHandle={mh}: props={props.Count} garbage(>1000b)={garbage}  [{string.Join(" ", head)}]");
            }

            File.WriteAllText(ReportPath, sb.ToString());
            _output.WriteLine(sb.ToString());
            Assert.True(true);
        }
    }
}
