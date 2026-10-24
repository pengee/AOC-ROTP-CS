// Tmp diagnostic (round 27, the rung-3 blocker): pin the 0x202-interior grammar of the
// genuine ord-7 struct slice (26,861b). The flat native-order walk failed (round 26), and
// the Build comments name the changelist-record emitters "the [slot-50 handle][slot-51
// NumPayloadBits][payload] form" - so the interior is presumably a per-member RECORD
// CHAIN, each record = [handle][SIP payloadBits][the member's native value bits]. Test
// BOTH known handle forms against the slice:
//   A: the changelist form  [SIP handle][SIP subLen][subLen bits], handle 0 = end
//   B: the property-loop form [SerializeInt handle (Max M)][SIP subLen][bits], handle >= M = end
// The winner: sane handle sequence (small, likely member-indexed), sane lens, and the
// walk landing at (or extremely near) the slice end.
using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class TmpStructChainWalk(ITestOutputHelper output)
    {
        [Fact]
        public void Walk_Both_Handle_Forms()
        {
            byte[] data = MorphBlockSynthesizer.ExtractGenuineStructBits(out int len);
            output.WriteLine($"genuine struct slice: {len} bits");

            // ---- Form A: [SIP handle][SIP subLen][value], handle 0 = end.
            try
            {
                Ue5BitReader r = new(data, len);
                r.SetBunchEnd(len);
                var sb = new System.Text.StringBuilder();
                int records = 0;
                long totalValueBits = 0;
                while (r.RemainingBunchBits > 16 && records < 60)
                {
                    int at = r.Position;
                    ulong h = r.ReadSip() ?? ulong.MaxValue;
                    if (h == 0) { sb.Append($"END@{r.Position} "); break; }
                    ulong l = r.ReadSip() ?? ulong.MaxValue;
                    if (l > (ulong)r.RemainingBunchBits) { sb.Append($"BADLEN h={h} l={l}@{r.Position} "); break; }
                    long v0 = (long)r.ReadBits(64);
                    sb.Append($"[{h}:{l} v0=0x{v0:X12}] ");
                    r.Position += (int)l;
                    totalValueBits += (long)l;
                    records++;
                }
                output.WriteLine($"A: {sb}");
                output.WriteLine($"A: {records} records, consumed {r.Position} of {len}");
            }
            catch (Exception ex) { output.WriteLine($"A THREW at: {ex.Message}"); }

            // ---- Form B: [SerializeInt handle (Max)][SIP subLen][value], handle >= Max = end.
            foreach (uint max in new uint[] { 32, 38, 40, 43, 44, 48, 64 })
            {
                try
                {
                    Ue5BitReader r = new(data, len);
                    r.SetBunchEnd(len);
                    var sb = new System.Text.StringBuilder();
                    int records = 0;
                    while (r.RemainingBunchBits > 16 && records < 60)
                    {
                        uint h = r.ReadSerializeInt(max);
                        if (h >= max) { sb.Append($"TERM({h})@{r.Position} "); break; }
                        ulong l = r.ReadSip() ?? ulong.MaxValue;
                        if (l > (ulong)r.RemainingBunchBits) { sb.Append($"BADLEN h={h} l={l}@{r.Position} "); break; }
                        long v0 = (long)r.ReadBits(64);
                        sb.Append($"[{h}:{l} v0=0x{v0:X12}] ");
                        r.Position += (int)l;
                        records++;
                    }
                    output.WriteLine($"B(Max={max}): {sb}");
                    output.WriteLine($"B(Max={max}): {records} records, consumed {r.Position} of {len}");
                }
                catch (Exception ex) { output.WriteLine($"B(Max={max}) THREW: {ex.Message}"); }
            }

            // The raw head for eyeballing: the first 128 bits.
            var head = new System.Text.StringBuilder();
            for (int i = 0; i < 128; i++) { head.Append((data[i >> 3] >> (i & 7)) & 1); }
            output.WriteLine($"head[0..128]: {head}");
        }
    }
}
