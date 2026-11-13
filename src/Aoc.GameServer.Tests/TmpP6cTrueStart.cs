// P6-c sweep 4 (scratch): locate the TRUE block[0] of the 972 window with production readers only.
// (a) scan [4000..4400] for tag=11 with production-ReadSip()==477 (r75's block[0]);
// (b) from that start walk the 9-block chain (r75's expected consumes 495/1124/3015/157/14038/
//     57706/613/796/291 summing to 78,235) and compare per block;
// (c) report what our ContentBlockReader does at the true start (where does 17,574 come from?).
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

public class TmpP6cTrueStart(ITestOutputHelper output)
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

    [Fact]
    public void Find_And_Walk_From_True_Start()
    {
        byte[] buf = MergeTail(13, 12);
        int bits = 82444;

        // (a) production-Semantics scan: tag 11 then ReadSip == 477.
        var hits = new List<int>();
        for (int p = 4000; p <= 4400; p++)
        {
            var r = new Ue5BitReader(buf, bits) { Position = p };
            int b0 = r.ReadBit(), b1 = r.ReadBit();
            if (b0 != 1 || b1 != 1) continue;
            ulong? sip = r.ReadSip();
            if (sip == 477) hits.Add(p);
        }
        output.WriteLine($"(a) tag=11 & SIP=477 hits in [4000..4400]: [{string.Join(",", hits)}]");
        if (hits.Count == 0)
        {
            // widen + report the SIP values seen at 4209 and near for diagnosis
            foreach (int p in new[] { 4193, 4201, 4205, 4207, 4209, 4211, 4215, 4219 })
            {
                var r = new Ue5BitReader(buf, bits) { Position = p };
                int b0 = r.ReadBit(), b1 = r.ReadBit();
                ulong? sip = r.ReadSip();
                output.WriteLine($"    @{p}: tag={b0}{b1} sip={sip}");
            }
            return;
        }

        // (b) chain-walk from the first hit with r75's expectation.
        int[] expect = [495, 1124, 3015, 157, 14038, 57706, 613, 796, 291];
        string[] expectName = ["root-chain", "Alignment", "BaseCharInfo", "CombatInfo", "Ability", "Stats", "OwnerInfo", "Appearance", "Resource"];
        int start = hits[0];
        var w = new Ue5BitReader(buf, bits) { Position = start };
        w.SetBunchEnd(bits);
        for (int k = 0; k < 12 && w.Position < bits; k++)
        {
            int from = w.Position;
            ContentBlockReader.ContentBlock? blk;
            try { blk = ContentBlockReader.ReadBlock(ref w, capturePayload: false, forceUnconditionalGuid: true); }
            catch (System.Exception e) { output.WriteLine($"  [{k}] @{from} FAIL {e.GetType().Name}"); break; }
            if (blk is null) { output.WriteLine($"  [{k}] @{from} null-stream-end"); break; }
            var sg = blk.Value.SubGuid;
            string exp = k < 9 ? $" (r75 {expectName[k]} {expect[k]}b)" : "";
            output.WriteLine($"  [{k}] {blk.Value.Type} sub={sg.ObjectId:X}|{sg.ServerId}|{sg.Randomizer} stably={blk.Value.StablyNamed} "
                + $"payload={blk.Value.PayloadBits} consumed={blk.Value.ConsumedBits} @{from}->{w.Position}{exp}");
        }
        output.WriteLine($"  chain end @ {w.Position} (window 82444; delta {82444 - w.Position})");

        // (c) what does a NON-forced walk give (the heuristic guid branch was the default historically)?
        w = new Ue5BitReader(buf, bits) { Position = start };
        w.SetBunchEnd(bits);
        var blk2 = ContentBlockReader.ReadBlock(ref w, capturePayload: false, forceUnconditionalGuid: false);
        output.WriteLine($"(c) heuristic-mode block[0] at {start}: type={blk2?.Type} payload={blk2?.PayloadBits} end={w.Position}");
    }

    [Fact]
    public void Heuristic_Chain_From_Processed_Start()
    {
        // The 972-983 content references ALREADY-REGISTERED guids -> the object serializer writes the
        // compact INDEX form; forceUnconditionalGuid (full 128-bit) is the wrong lens here. Walk in
        // the production reader's NATIVE heuristic mode from the processed start (4209).
        byte[] buf = MergeTail(13, 12);
        int bits = 82444;
        var w = new Ue5BitReader(buf, bits) { Position = 4209 };
        w.SetBunchEnd(bits);
        for (int k = 0; k < 30 && w.Position < bits; k++)
        {
            int from = w.Position;
            ContentBlockReader.ContentBlock? blk;
            try { blk = ContentBlockReader.ReadBlock(ref w, capturePayload: false, tracker: null, channel: 19, forceUnconditionalGuid: false); }
            catch (System.Exception e) { output.WriteLine($"  [{k}] @{from} FAIL {e.GetType().Name}"); break; }
            if (blk is null) { output.WriteLine($"  [{k}] @{from} null (stream end)"); break; }
            var sg = blk.Value.SubGuid;
            output.WriteLine($"  [{k}] {blk.Value.Type} sub={sg.ObjectId}|{sg.ServerId}|{sg.Randomizer} stably={blk.Value.StablyNamed} "
                + $"del={blk.Value.ObjectDeleted} payload={blk.Value.PayloadBits} @{from}->{w.Position}{(blk.Value.HardOverflow ? " OVERFLOW" : "")}");
            if (w.Position <= from) break;
        }
        output.WriteLine($"  heuristic chain end @{w.Position}/{bits}");
    }
}
