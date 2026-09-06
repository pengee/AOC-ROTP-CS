using Aoc.GameServer.Replay;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Tier 2 root-cause probe: for every routed actor channel, peek the first 2 bits of every
    /// ActorUpdate / ActorReliable bunch and classify as:
    ///   - "[1][1]" → looks like ActorRootRepLayout (a post-V3 property stream) — the V3 walker
    ///     will read this as the channel-actor block and try to parse a property stream from the rest.
    ///   - "[0][0]" → looks like DynamicSubObject stub (the V3 walker reads 128b sub-GUID + stably
    ///     + class + outer bits BEFORE the actual content; will desync the stream).
    ///   - "[0][1]" or "[1][0]" → other V3 block types.
    /// The 79% ActorUpdate MALFORMED count is expected to cluster on the "[0][0]" pattern (V3 walker
    /// misreads the property stream as a sub-object stub).
    /// </summary>
    public sealed class ActorUpdateFirstBitsProbeTests
    {
        private readonly ITestOutputHelper _output;
        public ActorUpdateFirstBitsProbeTests(ITestOutputHelper output) => _output = output;

        [Fact]
        public void Probe_FirstTwoBits_OfEveryActorUpdateBunch()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            if (!File.Exists(fx)) { _output.WriteLine("fixture missing"); return; }
            var replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            int total = 0;
            var byPattern = new Dictionary<string, int> { ["[0][0]"]=0, ["[0][1]"]=0, ["[1][0]"]=0, ["[1][1]"]=0, ["<2b"]=0 };
            var byChannelPattern = new Dictionary<(int, string), int>();
            foreach (var rpkt in replay!.Packets)
            {
                if (rpkt.BunchBits == 0) continue;
                foreach (var c in BunchFramingWalker.FramePacket(rpkt))
                {
                    if (c.Kind is not (BunchType.ActorUpdate or BunchType.ActorReliable)) continue;
                    if (c.ContentBitCount < 2) { byPattern["<2b"]++; total++; continue; }

                    int b0 = (rpkt.Raw[(c.ContentStartBit + 0) / 8] >> ((c.ContentStartBit + 0) & 7)) & 1;
                    int b1 = (rpkt.Raw[(c.ContentStartBit + 1) / 8] >> ((c.ContentStartBit + 1) & 7)) & 1;
                    string pattern = $"[{b0}][{b1}]";
                    byPattern[pattern]++;
                    var key = (c.Channel, pattern);
                    byChannelPattern.TryGetValue(key, out var n);
                    byChannelPattern[key] = n + 1;
                    total++;
                }
            }
            _output.WriteLine($"[Probe] total ActorUpdate/Reliable bunches: {total}");
            foreach (var (p, n) in byPattern.OrderByDescending(kv => kv.Value))
                _output.WriteLine($"  {p}: {n} ({100.0*n/total:F1}%)");

            // Per-channel breakdown for the top channels
            var topChannels = byChannelPattern.GroupBy(kv => kv.Key.Item1)
                .Select(g => new { Ch = g.Key, Total = g.Sum(kv => kv.Value), By00 = g.Where(kv => kv.Key.Item2 == "[0][0]").Sum(kv => kv.Value) })
                .OrderByDescending(x => x.Total).Take(10);
            _output.WriteLine("[Probe] top 10 channels by ActorUpdate count:");
            foreach (var c in topChannels)
                _output.WriteLine($"  ch={c.Ch}: total={c.Total} [0][0]={c.By00} ({100.0*c.By00/c.Total:F1}%)");
        }
    }
}