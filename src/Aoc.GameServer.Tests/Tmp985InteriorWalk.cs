// Tmp diagnostic (round 29g): the ch19-985 interior walk with the WIDE handle space.
// The r26 walk failed with Max 31-64 - but the pawn's full field space (the root
// properties + the COMPONENT property paths, the r46-style flattened space) is much
// larger (the PC's = 1032). The 985 payload (5,132 bits, the ActorRootNoRepLayout
// block) = the ability component's own property-write stream - the handle template for
// the Cooldowns/ActiveAbilities reply. Walk [SerializeInt(max)][SIP len][len bits]
// for Max 128..4096; the winner = sane handles + lens consuming exactly the payload.
using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class Tmp985InteriorWalk(ITestOutputHelper output)
    {
        [Fact]
        public void Walk_The_985_Payload_With_Wide_Max()
        {
            byte[] data = MorphBlockSynthesizer.ExtractGenuineStructBits(out _); // warm
            byte[] content = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "Debugging", "output", "ch19_postinit_985.bin"));
            output.WriteLine($"985 bunch bytes: {content.Length}");

            // The block header: ActorRootNoRepLayout, 18 bits -> the payload at bit 18.
            foreach (uint max in new uint[] { 128, 256, 512, 1024, 2048, 4096 })
            {
                try
                {
                    Ue5BitReader r = new(content, 5150);
                    r.SetBunchEnd(5150);
                    r.Position = 18;
                    var sb = new System.Text.StringBuilder();
                    int records = 0;
                    long valueBits = 0;
                    while (r.RemainingBunchBits > 16 && records < 40)
                    {
                        int at = r.Position;
                        uint h = r.ReadSerializeInt(max);
                        if (h >= max) { sb.Append($"TERM({h})@{r.Position} "); break; }
                        ulong len = r.ReadSip() ?? ulong.MaxValue;
                        if (len > (ulong)r.RemainingBunchBits) { sb.Append($"BADLEN h={h} l={len}@{r.Position} "); break; }
                        sb.Append($"[{h}:{len}] ");
                        r.Position += (int)len;
                        valueBits += (long)len;
                        records++;
                    }
                    output.WriteLine($"Max={max}: {sb}");
                    output.WriteLine($"   records={records} valueBits={valueBits} consumed={r.Position} of 5150 (residual {5150 - r.Position})");
                }
                catch (Exception ex) { output.WriteLine($"Max={max} THREW: {ex.Message}"); }
            }

            // The raw payload head for eyeballing.
            string head = string.Concat(Enumerable.Range(18, 96).Select(i => (content[i >> 3] >> (i & 7)) & 1));
            output.WriteLine($"payload@18 head: {head}");
        }
    }
}
