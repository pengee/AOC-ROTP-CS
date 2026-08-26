using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replay;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Extract the GENUINE PlayerState actor-open from the real capture (replay_data.bin) to
    /// derive AoCPlayerStateBP_C's real V3 block topology + root-prop handle set, mirroring the
    /// P0 PC derivation (PcGenuineCaptureRepLayoutTests). The PlayerState archetype CDO GUID is
    /// 0xC3E8EE6168429C0D; the first ActorOpen on a channel with that archetype is extracted and
    /// decoded. The handle NUMBERS in the dump are genuine (wire SerializeInt values); property
    /// names/types are labeled via PcSchema (wrong for PlayerState) and are ignored — the SDK
    /// header for AoCPlayerStateBP_C supplies the real type map.
    /// </summary>
    public class PlayerStateGenuineStructureTests
    {
        private readonly ITestOutputHelper _output;
        public PlayerStateGenuineStructureTests(ITestOutputHelper output) => _output = output;

        private const ulong PlayerStateArchetype = 0xC3E8EE6168429C0DUL;

        private static ulong ReadBits(byte[] d, int pos, int n)
        {
            ulong v = 0;
            for (int i = 0; i < n; i++)
                if ((d[(pos + i) >> 3] >> ((pos + i) & 7) & 1) != 0) v |= 1UL << i;
            return v;
        }

        [Fact]
        public void ExtractAndDecodeGenuinePlayerStateActorOpen()
        {
            string fixture = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            Assert.True(File.Exists(fixture), $"missing {fixture}");
            ReplayData? replay = ReplayData.TryLoad(fixture);
            Assert.NotNull(replay);

            byte[]? psContent = null;
            int psChannel = -1;

            var reasm = new PartialReassembler(OnRegion, filterNonActorChannels: false, preserveExports: true);
            void OnRegion(CompletedRegion region)
            {
                if (psContent != null) return;
                int s = region.ExportBits;
                if (s + 384 > region.ContentBits) return;
                ulong arch = ReadBits(region.Content, s + 128, 64);
                if (arch != PlayerStateArchetype) return;
                if (region.ContentBits < 200) return;
                psContent = region.Content;
                psChannel = region.Channel;
            }

            foreach (var rpkt in replay!.Packets)
            {
                if (rpkt.BunchBits == 0) continue;
                foreach (var chunk in BunchFramingWalker.FramePacket(rpkt))
                    reasm.Feed(chunk, rpkt.Raw);
            }
            reasm.AbandonAll();

            Assert.NotNull(psContent);
            _output.WriteLine($"[genuine PS] channel={psChannel} bits={psContent.Length * 8}");

            string outBin = Path.Combine(AppContext.BaseDirectory, "genuine_ps_actoropen_content.bin");
            File.WriteAllBytes(outBin, psContent);
            _output.WriteLine($"[genuine PS] wrote {outBin}");

            var result = PcSpawnDecoderTests.FullDecode(psContent);
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("=== GENUINE PlayerState actor-open from replay_data.bin ===");
            sb.AppendLine($"channel={psChannel} bits={psContent.Length * 8} exports={result.Exports.Count} afterExports={result.AfterExports} afterSna={result.AfterSna}");
            sb.AppendLine($"SNA actor Obj={result.Actor.ObjectId} arch={result.Archetype.ObjectId} lvl={result.Level.ObjectId}");
            sb.AppendLine($"blocks={result.Blocks.Count} overflow={result.Overflow} remaining={result.RemainingBits}");
            sb.AppendLine("EXPORTS:");
            for (int i = 0; i < result.Exports.Count; i++)
            {
                var e = result.Exports[i];
                sb.AppendLine($"  [{i}] obj={e.Guid.ObjectId} flags=0x{e.Flags:X2} hasPath={e.HasPath} outer={e.OuterObj} chk={e.Checksum} path=\"{e.Path}\"");
            }
            foreach (var b in result.Blocks)
            {
                string tag = $"[{(b.HasRep ? '1' : '0')}{(b.IsActor ? '1' : '0')}]";
                string extra = b.IsActor ? "" : $" subGuid={b.SubGuid} stably={b.StablyNamed} cls={b.ClassObjId} del={b.BDeleted} close={""}";
                sb.AppendLine($"  Blk{b.Index} {tag} @{b.StartBit}-{b.EndBit} dec={b.DeclaredBits} act={b.ConsumedBits}{extra}");
                if (b.Properties != null)
                    foreach (var p in b.Properties)
                        sb.AppendLine($"      [{p.Handle}] {p.Name} ({p.TypeName}) = {p.Value}");
            }
            sb.AppendLine("EOF");
            string dump = Path.Combine(AppContext.BaseDirectory, "genuine_ps_ground_truth.txt");
            File.WriteAllText(dump, sb.ToString());
            _output.WriteLine(sb.ToString());
        }
    }
}
