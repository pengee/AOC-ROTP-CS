// Tmp diagnostic (round 27c): the 16-bit-mask hypothesis. The slice's first 16 bits =
// 0x16BA = a presence mask with members {1,3,4,5,7,9,10,12} set; the 8 present scalars
// then ride in SDK order - with EITHER 32-bit floats (the naive form) or the 64-bit
// chain-form doubles (WriteScalarValue's documented kind "f" = the double reinterpreted).
// After the 8 scalars, dump the next fields as u32/SIP/u64 candidates to identify what
// fills the remaining ~26.3K bits (the containers).
using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class TmpStructMaskWalk(ITestOutputHelper output)
    {
        [Fact]
        public void Walk_The_16Bit_Mask_Forms()
        {
            byte[] data = MorphBlockSynthesizer.ExtractGenuineStructBits(out int len);
            output.WriteLine($"genuine struct slice: {len} bits");

            foreach (int floatBits in new[] { 32, 64 })
            {
                try
                {
                    Ue5BitReader r = new(data, len);
                    r.SetBunchEnd(len);
                    int mask = (int)r.ReadBits(16);
                    var sb = new System.Text.StringBuilder();
                    sb.Append($"floats={floatBits}: mask16=0x{mask:X} present={{");
                    for (int i = 0; i < 16; i++) { if ((mask >> i & 1) == 1) { sb.Append(i).Append(','); } }
                    sb.Append("} ");
                    // The present scalars in SDK order: 1(RandomSeed i32), 3,4,5(floats), 7(EyeColor i64),
                    // 9(Sclera i64), 10(Eyebrows i64), 12(HeadHairRootColor i64).
                    sb.Append($"seed={r.ReadBits(32)} ");
                    for (int f = 0; f < 3; f++)
                    {
                        if (floatBits == 32)
                        {
                            sb.Append($"f{f}={BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32)):0.####} ");
                        }
                        else
                        {
                            sb.Append($"f{f}={BitConverter.Int64BitsToDouble((long)r.ReadBits(64)):0.######} ");
                        }
                    }
                    sb.Append($"eyeC=0x{r.ReadBits(64):X} sclera=0x{r.ReadBits(64):X} brows=0x{r.ReadBits(64):X} hhRoot=0x{r.ReadBits(64):X}");
                    output.WriteLine(sb.ToString());

                    int after = r.Position;
                    output.WriteLine($"   after the 8 scalars @bit {after} (residual {len - after}):");
                    for (int w = 0; w < 6; w++)
                    {
                        int at = after + w * 32;
                        if (at + 64 > len) { break; }
                        r.Position = at;
                        uint u32 = (uint)r.ReadBits(32);
                        r.Position = at;
                        ulong? sip = r.ReadSip();
                        r.Position = at;
                        long v64 = (long)r.ReadBits(64);
                        output.WriteLine($"   @{at}: u32={u32} sip={sip} u64=0x{v64:X}");
                    }
                }
                catch (Exception ex) { output.WriteLine($"floats={floatBits} THREW: {ex.Message}"); }
            }
        }
    }
}
