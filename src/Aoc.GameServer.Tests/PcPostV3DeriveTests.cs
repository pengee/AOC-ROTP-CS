using System.Text;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Derives AoCPlayerControllerBP_C's real RepLayout handle sequence from the GENUINE
    /// capture's post-V3 property substream, using the IDA-confirmed property-change grammar
    /// (sub_3F2DC60): per property = [SerializeInt(handle, maxHandle)] [SIP(NumPayloadBits)]
    /// [value bits], loop terminates on block exhaustion (handle >= maxHandle).
    ///
    /// The genuine capture's GUID space differs from ours (archetype 13744679131130547402 vs
    /// our PcArchetypeObj 3503756484819958835), so we only recover the HANDLE SEQUENCE and
    /// value widths — the wire-truth RepLayout — not the literal GUID values.
    /// </summary>
    public class PcPostV3DeriveTests
    {
        private readonly ITestOutputHelper _output;
        public PcPostV3DeriveTests(ITestOutputHelper output) => _output = output;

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
        public void ParseGenuinePostV3_SipGrammar()
        {
            string bin = Path.Combine(AppContext.BaseDirectory, "genuine_pc_actoropen_content.bin");
            Assert.True(File.Exists(bin), $"missing {bin}");
            byte[] data = File.ReadAllBytes(bin);
            int totalBits = data.Length * 8;

            var result = PcSpawnDecoderTests.FullDecode(data);
            var schema = PcSchema.Build();
            int maxHandle = schema.RootProperties.Count + 1; // 37

            // Post-V3 substream starts right after the last content block.
            int postStart = result.Blocks[^1].EndBit;
            int postBits = totalBits - postStart;

            var r = new Ue5BitReader(data, totalBits);
            r.Position = postStart;

            var sb = new StringBuilder();
            sb.AppendLine("=== GENUINE PC post-V3 property substream (IDA SIP grammar) ===");
            sb.AppendLine($"postStart={postStart} postBits={postBits} maxHandle={maxHandle}");
            sb.AppendLine($"(genuine archetype={result.Archetype.ObjectId} ; our PcArchetypeObj={SpawnEmitters.PcArchetypeObj})");

            int n = 0;
            while (r.Position < totalBits - 1 && !r.Overflowed)
            {
                int hPos = r.Position;
                uint handle = r.ReadSerializeInt((uint)maxHandle);
                int afterH = r.Position;
                if (handle == 0 || handle > (uint)schema.RootProperties.Count)
                {
                    sb.AppendLine($"  prop[{n}]: handle={handle} TERMINATOR (handleBits={afterH - hPos})");
                    break;
                }
                ulong? sip = r.ReadSip();
                int payloadBits = sip == null ? 0 : (int)sip.Value;
                var ps = schema.RootProperties.FirstOrDefault(p => p.Handle == handle);
                string name = ps?.Name ?? $"?h{handle}";
                string tname = ps?.Type.ToString() ?? "?";
                int avail = totalBits - r.Position;
                int consume = Math.Min(payloadBits, avail);
                r.ReadBits(consume);
                sb.AppendLine($"  prop[{n}]: handle={handle} ({name}/{tname}) hBits={afterH - hPos} sip={sip} payBits={payloadBits} consumed={consume}");
                n++;
                if (n > 80) { sb.AppendLine("  SAFETY"); break; }
            }
            sb.AppendLine($"  end pos={r.Position} remaining={totalBits - r.Position} overflow={r.Overflowed}");
            sb.AppendLine("EOF");

            string dump = Path.Combine(AppContext.BaseDirectory, "genuine_pc_postv3_sip.txt");
            File.WriteAllText(dump, sb.ToString());
            _output.WriteLine(sb.ToString());
        }

        [Fact]
        public void ParseGenuineFullBunch_AllCh3Opens()
        {
            // Survey EVERY ch3 ActorOpen in replay_data.bin to see if the 608B/2-block or the
            // 444B/8-block topology is the real spawn. Reports size + block count + post-V3 bits.
            string fixture = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            Assert.True(File.Exists(fixture), $"missing {fixture}");
            ReplayData? replay = ReplayData.TryLoad(fixture);
            Assert.NotNull(replay);

            var sb = new StringBuilder();
            sb.AppendLine("=== All ch3 ActorOpens in replay_data.bin ===");
            int count = 0;
            for (int p = 0; p < replay.Packets.Count; p++)
            {
                ReplayPacket pkt = replay.Packets[p];
                if (pkt.BunchBits == 0) continue;
                List<BunchChunk> chunks = BunchFramingWalker.FramePacket(pkt);
                foreach (BunchChunk c in chunks)
                {
                    if (c.Channel != 3 || c.Kind != BunchType.ActorOpen) continue;
                    count++;
                    byte[] content = ExtractBits(pkt.Raw, c.ContentStartBit, c.ContentBitCount);
                    var res = PcSpawnDecoderTests.FullDecode(content);
                    if (res.Blocks.Count == 0) continue;
                    int postStart = res.Blocks[^1].EndBit;
                    int postBits = content.Length * 8 - postStart;
                    sb.AppendLine($"  pkt#{p} ch3open bits={content.Length * 8} blocks={res.Blocks.Count} postV3Bits={postBits} arch={res.Archetype.ObjectId}");
                }
            }
            sb.AppendLine($"total ch3 actor-opens={count}");
            sb.AppendLine("EOF");
            string dump = Path.Combine(AppContext.BaseDirectory, "genuine_pc_all_opens.txt");
            File.WriteAllText(dump, sb.ToString());
            _output.WriteLine(sb.ToString());
        }
    }
}
