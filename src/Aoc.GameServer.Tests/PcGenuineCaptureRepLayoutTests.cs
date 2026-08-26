using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Replay;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Extract the GENUINE PC actor-open bunch directly from the real capture
    /// (replay_data.bin) instead of the reassembled fixture, and decode it with the
    /// existing full decoder. This derives AoCPlayerControllerBP_C's real RepLayout
    /// handle map from the wire rather than from the hand-written PcSchema.
    /// </summary>
    public class PcGenuineCaptureRepLayoutTests
    {
        private readonly ITestOutputHelper _output;
        public PcGenuineCaptureRepLayoutTests(ITestOutputHelper output) => _output = output;

        private static byte[] ExtractBits(byte[] data, int startBit, int bits)
        {
            int bytes = (bits + 7) / 8;
            var result = new byte[bytes];
            for (int i = 0; i < bits; i++)
            {
                int srcByte = (startBit + i) >> 3;
                int srcBit = (startBit + i) & 7;
                if (srcByte < data.Length && ((data[srcByte] >> srcBit) & 1) != 0)
                    result[i >> 3] |= (byte)(1 << (i & 7));
            }
            return result;
        }

        [Fact]
        public void ExtractAndDecodeGenuinePcActorOpen()
        {
            string fixture = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            Assert.True(File.Exists(fixture), $"missing {fixture}");
            ReplayData? replay = ReplayData.TryLoad(fixture);
            Assert.NotNull(replay);

            int openCount = 0, totalCh3 = 0;
            byte[]? firstOpen = null;
            int firstOpenPkt = -1;

            for (int p = 0; p < replay.Packets.Count; p++)
            {
                ReplayPacket pkt = replay.Packets[p];
                if (pkt.BunchBits == 0) continue;
                List<BunchChunk> chunks = BunchFramingWalker.FramePacket(pkt);
                foreach (BunchChunk c in chunks)
                {
                    if (c.Channel != 3) continue;
                    totalCh3++;
                    if (c.Kind != BunchType.ActorOpen) continue;
                    openCount++;
                    if (firstOpen == null && c.ContentBitCount > 200)
                    {
                        firstOpen = ExtractBits(pkt.Raw, c.ContentStartBit, c.ContentBitCount);
                        firstOpenPkt = p;
                    }
                }
                if (firstOpen != null) break;
            }

            _output.WriteLine($"[genuine] packets={replay.Packets.Count} ch3_bunches={totalCh3} ch3_actoropens={openCount}");
            Assert.NotNull(firstOpen);
            _output.WriteLine($"[genuine] first PC actor-open: packet#{firstOpenPkt} bits={firstOpen.Length * 8}");

            string outBin = Path.Combine(AppContext.BaseDirectory, "genuine_pc_actoropen_content.bin");
            File.WriteAllBytes(outBin, firstOpen);
            _output.WriteLine($"[genuine] wrote {outBin}");

            var result = PcSpawnDecoderTests.FullDecode(firstOpen);
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("=== GENUINE PC actor-open from replay_data.bin ===");
            sb.AppendLine($"bits={firstOpen.Length * 8} exports={result.Exports.Count} afterExports={result.AfterExports} afterSna={result.AfterSna}");
            sb.AppendLine($"SNA actor Obj={result.Actor.ObjectId} arch={result.Archetype.ObjectId} lvl={result.Level.ObjectId}");
            if (result.SnaLocation != null)
                sb.AppendLine($"SNA loc has={result.SnaLocation.HasLocation} q={result.SnaLocation.Quantized} bits={result.SnaLocation.Bits}");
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
                string extra = b.IsActor ? "" : $" subGuid={b.SubGuid} stably={b.StablyNamed} cls={b.ClassObjId} del={b.BDeleted} close={b.CloseReason}";
                sb.AppendLine($"  Blk{b.Index} {tag} @{b.StartBit}-{b.EndBit} dec={b.DeclaredBits} act={b.ConsumedBits}{extra}");
                if (b.Properties != null)
                    foreach (var p in b.Properties)
                        sb.AppendLine($"      [{p.Handle}] {p.Name} ({p.TypeName}) = {p.Value}");
            }
            sb.AppendLine("EOF");
            string dump = Path.Combine(AppContext.BaseDirectory, "genuine_pc_ground_truth.txt");
            File.WriteAllText(dump, sb.ToString());
            _output.WriteLine(sb.ToString());
        }
    }
}
