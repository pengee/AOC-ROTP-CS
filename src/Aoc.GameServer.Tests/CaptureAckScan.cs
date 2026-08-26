using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Answers: were ACK frames present in the genuine capture, and what did the real
    /// server's FNetPacketNotify headers look like? Scans every captured S→C frame's
    /// PacketNotify (Sequence, AckSeq of the CLIENT stream, History words) and reports:
    ///   - whether AckSeq advances over the session (real server acked client continuously)
    ///   - the distinct History-word values (all-ones? 26-bit mask? multi-word?)
    ///   - AckSeq advance rate vs packet rate.
    /// Output -> Debugging/output/capture_ack_scan.txt
    /// </summary>
    public sealed class CaptureAckScan
    {
        private readonly ITestOutputHelper _output;
        public CaptureAckScan(ITestOutputHelper output) => _output = output;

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

        [Fact]
        public void ScanCaptureNotifyHeaders()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            var replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            var sb = new System.Text.StringBuilder();
            int idx = 0, parsed = 0, unparsed = 0;
            ushort prevAck = 0; int ackAdvances = 0; long ackSum = 0;
            var histValues = new Dictionary<uint, int>();
            var samples = new List<string>();

            foreach (var rpkt in replay!.Packets)
            {
                idx++;
                if (rpkt.Raw.Length < 20) continue;
                ParsedPacket? pp = null;
                try { pp = PacketParser.ParsePacket(rpkt.Raw, PacketDirection.ServerToClient); }
                catch { }
                if (pp is null) { unparsed++; continue; }
                parsed++;

                foreach (uint h in pp.History)
                    histValues[h] = histValues.GetValueOrDefault(h) + 1;

                if (prevAck != 0 && pp.AckSeq != prevAck)
                {
                    ackAdvances++;
                    ackSum += (short)(pp.AckSeq - prevAck) > 0 ? (pp.AckSeq - prevAck) : 0;
                }
                prevAck = pp.AckSeq;

                if (samples.Count < 15 || idx % 4000 == 0)
                    samples.Add($"pkt#{idx}: seq={pp.Sequence} ack={pp.AckSeq} " +
                        $"hist=[{string.Join(",", pp.History.Select(h => $"0x{h:X8}"))}] " +
                        $"bunches={pp.Bunches.Count}");
            }

            sb.AppendLine($"packets={idx} parsed={parsed} unparsed={unparsed}");
            sb.AppendLine($"distinct history words: {histValues.Count}");
            foreach (var (h, n) in histValues.OrderByDescending(kv => kv.Value).Take(10))
                sb.AppendLine($"  0x{h:X8}: popcount={System.Numerics.BitOperations.PopCount(h)} x{n}");
            sb.AppendLine($"ack advances: {ackAdvances} (last ack=0x{prevAck:X4})");
            sb.AppendLine();
            sb.AppendLine("── samples ──");
            foreach (var s in samples) sb.AppendLine(s);

            string file = Path.Combine(OutDir, "capture_ack_scan.txt");
            File.WriteAllText(file, sb.ToString());
            _output.WriteLine(string.Join('\n', sb.ToString().Split('\n').Take(24)));
            _output.WriteLine($"-> {file}");
            Assert.True(true);
        }
    }
}
