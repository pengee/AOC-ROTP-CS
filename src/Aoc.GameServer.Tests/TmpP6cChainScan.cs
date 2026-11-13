// P6-c sweep 3 (scratch): the 972 window's true layout via CHAIN-TO-END search (the r75 method
// that pinned 955's block start at 487): try every export-section length candidate, walk the block
// chain, score by (reaches 82,444 exactly, block count, no overflow). exportEnd=4,209 was r75's
// APPROXIMATE export parse - sweep 1+2 proved the chain derails at the position it implies
// (r53 also says the FIRST block is a 477-bit [1][1] root-chain, not 17,574b). Prints the winning
// chain's full inventory. Scratch.
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

public class TmpP6cChainScan(ITestOutputHelper output)
{
    private static byte[] MergeTail(int fragStart, int fragCount)
    {
        var frags = AppearanceChainTailProbe.Fragments;
        int total = 0; for (int i = fragStart; i < fragStart + fragCount; i++) total += frags[i].ContentBits;
        var dst = new byte[(total + 7) / 8]; int bit = 0;
        for (int i = fragStart; i < fragStart + fragCount; i++)
            for (int b = 0; b < frags[i].ContentBits; b++, bit++)
                if (((frags[i].Content[b >> 3] >> (b & 7)) & 1) != 0)
                    dst[bit >> 3] |= (byte)(1 << (b & 7));
        return dst;
    }

    private static (int blocks, int end, bool clean, int overflowAt) Walk(byte[] buf, int bits, int start)
    {
        var w = new Ue5BitReader(buf, bits) { Position = start };
        w.SetBunchEnd(bits);
        int count = 0;
        while (w.Position < bits && count < 60)
        {
            int from = w.Position;
            ContentBlockReader.ContentBlock? blk;
            try { blk = ContentBlockReader.ReadBlock(ref w, capturePayload: false, forceUnconditionalGuid: true); }
            catch { return (count, from, false, -1); }
            if (blk is null) return (count, from, false, -1);
            count++;
            if (blk.Value.HardOverflow) return (count, w.Position, false, from);
            if (w.Position <= from) return (count, from, false, -1);
        }
        return (count, w.Position, w.Position == bits, -1);
    }

    [Fact]
    public void Find_True_Block_Start()
    {
        byte[] buf = MergeTail(13, 12);
        int bits = 82444;
        (int start, int blocks, bool clean) best = (0, 0, false);
        int bestDist = int.MaxValue;
        for (int start = 3900; start <= 4500; start++)
        {
            (int blocks, int end, bool clean, int _) = Walk(buf, bits, start);
            int dist = Math.Abs(bits - end);
            bool exact = end == bits;
            if (blocks >= 2)
            {
                bool better = (exact && (!best.clean || (best.clean && dist < bestDist && blocks > best.blocks / 2)))
                           || (!exact && !best.clean && (dist < bestDist || (dist == bestDist && blocks > best.blocks)));
                if (better) { best = (start, blocks, exact); bestDist = dist; }
            }
        }
        output.WriteLine($"BEST: start={best.start} blocks={best.blocks} exact-end={best.clean} dist={bestDist}");

        // Print the top 15 candidates with exact end
        output.WriteLine("---- exact-end chains ----");
        int shown = 0;
        for (int start = 3900; start <= 4500 && shown < 15; start++)
        {
            (int blocks, int end, bool clean, int _) = Walk(buf, bits, start);
            if (end == bits && blocks >= 3)
            {
                shown++;
                output.WriteLine($"  start={start}: {blocks} blocks clean={clean}");
            }
        }

        // Full inventory of the best start (prefer exact-end with the most blocks)
        int bs = 0, bb = 0;
        for (int start = 3900; start <= 4500; start++)
        {
            (int blocks, int end, bool clean, int _) = Walk(buf, bits, start);
            if (end == bits && blocks > bb) { bb = blocks; bs = start; }
        }
        if (bs == 0) { output.WriteLine("(no exact-end chain in range)"); return; }
        output.WriteLine($"==== FULL INVENTORY start={bs} ({bb} blocks) ====");
        var w = new Ue5BitReader(buf, bits) { Position = bs };
        w.SetBunchEnd(bits);
        for (int k = 0; k < bb && w.Position < bits; k++)
        {
            int from = w.Position;
            var blk = ContentBlockReader.ReadBlock(ref w, capturePayload: false, forceUnconditionalGuid: true);
            if (blk is null) break;
            var sg = blk.Value.SubGuid;
            output.WriteLine($"  [{k}] {blk.Value.Type} sub={sg.ObjectId}|{sg.ServerId}|{sg.Randomizer} stably={blk.Value.StablyNamed} "
                + $"payload={blk.Value.PayloadBits}b @{from} -> {w.Position}");
        }
    }
}
