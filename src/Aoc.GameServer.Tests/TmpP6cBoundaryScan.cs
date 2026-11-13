// P6-c sweep 2 (scratch): where does the 972 window's content really live? Sweep 1: block0
// ActorRootRepLayout 17,574b @4209 (pawn condensed rep-cache - the P5-class blob) + block1
// ActorRootNoRepLayout 11,784b @21809, then the walk derails at @33611 (bogus sids, OVERFLOW
// payloads) - the remaining 48,833 bits (the Stats ~57.5k zone) do NOT header-parse where the
// chain landed. This probe: (a) dump the raw 40-bit window at each candidate header position
// +/-64 of 33611 and try ContentBlockReader at EVERY bit offset in [33540..33680], reporting
// candidates with a plausible header (known type code, sid in {0,60}, payload 24..48833); (b) same
// scan across a coarse sweep of the whole post-33611 zone for the next plausible header; (c) print
// the 983-final's LAST 200 bits (terminator shape). Scratch: prints.
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

public class TmpP6cBoundaryScan(ITestOutputHelper output)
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
    public void Scan_Next_Header_After_33611()
    {
        byte[] buf = MergeTail(13, 12);
        int bits = 82444;
        int found = 0;
        for (int pos = 33540; pos <= 33680; pos++)
        {
            var w = new Ue5BitReader(buf, bits) { Position = pos };
            w.SetBunchEnd(bits);
            ContentBlockReader.ContentBlock? blk;
            try { blk = ContentBlockReader.ReadBlock(ref w, capturePayload: false, forceUnconditionalGuid: true); }
            catch { continue; }
            if (blk is null) continue;
            var sg = blk.Value.SubGuid;
            bool plausible = !blk.Value.HardOverflow && blk.Value.PayloadBits is > 24 and < 48834
                && (sg.ServerId == 0 || sg.ServerId == 60);
            if (plausible)
            {
                found++;
                output.WriteLine($"  CANDIDATE @{pos}: {blk.Value.Type} sub={sg.ObjectId}|{sg.ServerId}|{sg.Randomizer} "
                    + $"stably={blk.Value.StablyNamed} payload={blk.Value.PayloadBits}b end@{w.Position}");
            }
        }
        output.WriteLine($"  => {found} plausible headers in [33540..33680]");

        // (b) coarse sweep of the whole post zone for plausible headers (report first 20)
        output.WriteLine("---- coarse sweep [33611..82443] step 1 ----");
        int printed = 0;
        for (int pos = 33611; pos < 82443 && printed < 20; pos++)
        {
            var w = new Ue5BitReader(buf, bits) { Position = pos };
            w.SetBunchEnd(bits);
            ContentBlockReader.ContentBlock? blk;
            try { blk = ContentBlockReader.ReadBlock(ref w, capturePayload: false, forceUnconditionalGuid: true); }
            catch { continue; }
            if (blk is null) continue;
            var sg = blk.Value.SubGuid;
            if (!blk.Value.HardOverflow && blk.Value.PayloadBits is > 24 and < 48834
                && (sg.ServerId == 0 || sg.ServerId == 60)
                && (sg.ObjectId == 0 || sg.ObjectId is >= 10341538 and <= 10341570
                    || sg.ObjectId > 0x5000000000000000))
            {
                printed++;
                output.WriteLine($"  @{pos}: {blk.Value.Type} sub={sg.ObjectId}|{sg.ServerId} payload={blk.Value.PayloadBits}b end@{w.Position}");
            }
        }

        // (c) last 200 bits of the window (983 final's tail shape)
        var t = new Ue5BitReader(buf, bits) { Position = bits - 200 };
        string s = "";
        for (int i = 0; i < 200; i++) s += t.ReadBit();
        output.WriteLine($"  LAST 200 BITS: {s}");
        // first 60 bits at 33611 raw
        var t2 = new Ue5BitReader(buf, bits) { Position = 33611 };
        string s2 = ""; for (int i = 0; i < 80; i++) s2 += t2.ReadBit();
        output.WriteLine($"  RAW @33611 (80b): {s2}");
    }
}
