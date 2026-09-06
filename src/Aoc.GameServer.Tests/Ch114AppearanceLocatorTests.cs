using Aoc.GameServer.Replay;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Tier 1 work — locate the player pawn appearance sub-object in the current capture.
    /// Per the 2026-08-31 cross-language check (see PawnAppearanceExtractorTests doc), the
    /// plan's ch19 + CRC 0x3AD26874 offsets are wrong for this capture. ch=114 is the strongest
    /// multi-partial candidate (5 partial bunches at ChSeq 954/958/962/968/986), but the
    /// existing extractor fails because the first chunk it picks is the GUIDExport (2793b)
    /// rather than the actual open. This test enumerates ch=114 in order so we can see the
    /// full bunch chain and identify the open's true start.
    /// </summary>
    public sealed class Ch114AppearanceLocatorTests
    {
        private readonly ITestOutputHelper _output;
        public Ch114AppearanceLocatorTests(ITestOutputHelper output) => _output = output;

        [Fact]
        public void Enumerate_Ch114_FirstTwentyBunches()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            if (!File.Exists(fx)) { _output.WriteLine("fixture missing"); return; }
            var replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            int count = 0;
            int totalBits = 0;
            int firstOpenChSeq = -1;
            int firstOpenBits = 0;
            var chain = new List<(ushort PktSeq, int ChSeq, int Bits, bool IsOpen, bool IsPartial, string Kind)>();
            foreach (var rpkt in replay!.Packets)
            {
                if (rpkt.BunchBits == 0) continue;
                foreach (var c in BunchFramingWalker.FramePacket(rpkt))
                {
                    if (c.Channel != 114) continue;
                    chain.Add((rpkt.OriginalSeq, c.ChSeq, c.ContentBitCount, c.IsOpen, c.IsPartial, c.Kind.ToString()));
                    count++;
                    if (count >= 20) break;
                }
                if (count >= 20) break;
            }
            _output.WriteLine($"[Ch114] first {chain.Count} bunches:");
            int openCount = 0;
            foreach (var (pkt, cs, bits, isOpen, isPartial, kind) in chain)
            {
                totalBits += bits;
                if (isOpen)
                {
                    openCount++;
                    if (firstOpenChSeq < 0) { firstOpenChSeq = cs; firstOpenBits = bits; }
                }
                _output.WriteLine($"  pkt_seq={pkt} chSeq={cs} kind={kind} bits={bits} isOpen={isOpen} isPartial={isPartial}");
            }
            _output.WriteLine($"[Ch114] total bits: {totalBits}; open count: {openCount}; first open: ChSeq={firstOpenChSeq} bits={firstOpenBits}");
        }
    }
}