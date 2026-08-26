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
    /// Dumps EVERY (wire handle, payloadBits, rawValue) in each pawn's post-V3 stream whose
    /// payloadBits looks like an object reference (>= 40 bits, or the distinctive ~73-bit form),
    /// to a compact per-channel file. Used to crack the object-reference wire format against the
    /// known oracle GUIDs (12 pawn actor GUIDs + ch3 PC 0x4012112235D0495E).
    /// Output -> Debugging/output/pawn_objrefs.txt
    /// </summary>
    public sealed class ReplayPawnObjRefs
    {
        private readonly ITestOutputHelper _output;
        public ReplayPawnObjRefs(ITestOutputHelper output) => _output = output;

        private const ulong PawnArchetype = 0x6D5B8B6E7A3DDD97;

        private static string ReportPath
        {
            get
            {
                foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                    for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                        if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                            return Path.Combine(d.FullName, "Debugging", "output", "pawn_objrefs.txt");
                return Path.Combine(Path.GetTempPath(), "pawn_objrefs.txt");
            }
        }

        [Fact]
        public void DumpObjRefs()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            var replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            var infos = new Dictionary<int, (ulong Actor, int V3Start, byte[] Content, int ContentBits)>();
            var decoded = new HashSet<int>();

            var reasm = new PartialReassembler(
                OnRegion,
                filterNonActorChannels: true);

            void OnRegion(CompletedRegion region)
            {
                if (!infos.TryGetValue(region.Channel, out var t)) return;
                if (decoded.Contains(region.Channel)) return;
                if (region.ContentBits < 384) return;
                var r = new Ue5BitReader(region.Content, region.ContentBits);
                r.SetBunchEnd(region.ContentBits);
                ulong actor = IntrepidNetGuid.Read(ref r).ObjectId;
                IntrepidNetGuid.Read(ref r); IntrepidNetGuid.Read(ref r);
                SpawnHeaderReader.ReadSpawnTransformTail(ref r);
                infos[region.Channel] = (actor, r.Position, region.Content, region.ContentBits);
                decoded.Add(region.Channel);
            }

            foreach (var rpkt in replay!.Packets)
            {
                if (rpkt.BunchBits == 0) continue;
                foreach (var chunk in BunchFramingWalker.FramePacket(rpkt))
                {
                    if (chunk.Kind == BunchType.ActorOpen)
                    {
                        if (!infos.ContainsKey(chunk.Channel))
                            infos[chunk.Channel] = (0, 0, Array.Empty<byte>(), 0);
                    }
                    reasm.Feed(chunk, rpkt.Raw);
                }
            }
            reasm.AbandonAll();

            var sb = new StringBuilder();
            foreach (var (ch, t) in infos.Where(kv => kv.Value.ContentBits >= 384 && kv.Value.V3Start > 0)
                         .OrderBy(kv => kv.Key))
            {
                if (t.Actor == 0) continue; // not decoded as pawn/something we care about here
                var (actor, v3Start, content, cb) = t;
                var v3r = new Ue5BitReader(content, cb);
                v3r.Position = v3Start;
                while (true)
                {
                    var block = ContentBlockReader.ReadBlock(ref v3r, forceUnconditionalGuid: true);
                    if (block is null) break;
                }
                var pv = new Ue5BitReader(content, cb);
                pv.Position = v3r.Position;
                pv.SetBunchEnd(cb);
                var props = ActorRootReader.DecodeProperties(ref pv, 64);
                var objrefs = props.Where(p => p.PayloadBits >= 40).ToList();
                if (objrefs.Count == 0) continue;
                sb.AppendLine($"ch={ch} actor=0x{actor:X16} objrefs={objrefs.Count}");
                foreach (var p in objrefs)
                    sb.AppendLine($"  h{p.Handle} bits={p.PayloadBits} {Convert.ToHexString(p.RawValue).ToLowerInvariant()}");
            }

            File.WriteAllText(ReportPath, sb.ToString());
            _output.WriteLine(sb.ToString());
            Assert.True(true);
        }
    }
}
