// Tmp diagnostic (round 24): dump the region-955 block walk + locate the exact bit
// position of the captured name field [i32 11]["RandomChar\0] inside the probe content,
// so ReplaceCharacterName anchors on the measured structure instead of an assumption.
using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class TmpCharNameAnchorDump(ITestOutputHelper output)
    {
        [Fact]
        public void Dump_Blocks_And_Name_Anchor()
        {
            byte[] content = AppearanceChainRegionProbe.Content;
            int bits = AppearanceChainRegionProbe.ContentBits;
            output.WriteLine($"region: {bits} bits ({content.Length}B)");

            // The full-region scan for the [i32 11]["RandomChar\0] bit pattern.
            byte[] want = new byte[4 + 11];
            want[0] = 11;
            byte[] nameBytes = System.Text.Encoding.ASCII.GetBytes("RandomChar\0");
            nameBytes.AsSpan().CopyTo(want.AsSpan(4));
            for (int shift = 0; shift < bits - 32 - 88; shift++)
            {
                bool match = true;
                for (int i = 0; i < want.Length * 8; i++)
                {
                    int w = (want[i >> 3] >> (i & 7)) & 1;
                    int a = (content[(shift + i) >> 3] >> ((shift + i) & 7)) & 1;
                    if (w != a) { match = false; break; }
                }
                if (match) { output.WriteLine($"NAME PATTERN at region bit {shift} (byte-aligned: {shift % 8 == 0})"); }
            }

            // The block walk from the 487-bit SNA.
            Ue5BitReader reader = new(content, bits);
            reader.SetBunchEnd(bits);
            reader.Position = 487;
            int index = 0;
            while (reader.RemainingBunchBits > 1 && index < 32)
            {
                int start = reader.Position;
                ContentBlockReader.ContentBlock? blk;
                try { blk = ContentBlockReader.ReadBlock(ref reader, capturePayload: true, forceUnconditionalGuid: true); }
                catch (Exception ex) { output.WriteLine($"block[{index}] @bit{start}: READ THREW: {ex.Message}"); break; }
                if (blk is null) { output.WriteLine($"block[{index}] @bit{start}: null"); break; }
                ContentBlockReader.ContentBlock b = blk.Value;
                int payloadStart = start + b.ConsumedBits - b.PayloadBits;
                bool hasName = false;
                if (b.PayloadBits >= 120)
                {
                    for (int shift = payloadStart; shift + 120 <= payloadStart + b.PayloadBits; shift++)
                    {
                        bool match = true;
                        for (int i = 0; i < want.Length * 8; i++)
                        {
                            int w = (want[i >> 3] >> (i & 7)) & 1;
                            int a = (content[(shift + i) >> 3] >> ((shift + i) & 7)) & 1;
                            if (w != a) { match = false; break; }
                        }
                        if (match) { output.WriteLine($"  >>> NAME inside this block at region bit {shift} = payload+{shift - payloadStart}"); hasName = true; break; }
                    }
                }
                output.WriteLine(
                    $"block[{index}] @bit{start}: type={b.Type} sub=({b.SubGuid.ObjectId}|{b.SubGuid.ServerId}|{b.SubGuid.Randomizer}) " +
                    $"stably={b.StablyNamed} payload={b.PayloadBits}b consumed={b.ConsumedBits}b payloadStart={payloadStart}" +
                    (hasName ? " [HAS NAME]" : ""));
                if (b.HardOverflow) { output.WriteLine("  HARD OVERFLOW - walk stops"); break; }
                index++;
            }
            output.WriteLine($"walk ended at bit {reader.Position} of {bits}");
        }
    }
}
