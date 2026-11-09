using System.Text;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

// G4 (2026-11-08): the ch3 WINDOW A geometry (the quest/objectives window) for the
// generative rebuild. A fresh character has NO quests, so window A's generative form is an
// EMPTY objective set - the conversion reduces captured bits directly (unlike window B, whose
// progression state must carry real data). This scratch mirrors TmpWindowBGeometry: merge the
// 960..964 fragments bit-contiguous, parse the pInit inline export section, walk the content
// blocks (forceGuid = the client's raw-128 sub-guid form) and dump each payload's head to see
// whether an empty-state re-emission is expressible offline or rides the same walk-chain head
// blocker as window B. Scratch - one-shot.
public class TmpWindowAGeometry(ITestOutputHelper output)
{
    [Fact]
    public void Decode()
    {
        var sb = new StringBuilder();
        byte[] win = Merge(out int bits);
        sb.AppendLine($"window A merged bits: {bits} (frags 960=1009 pInit + 961-963 conts 7616 + 964 final 2985)");

        int exportsEnd = ParseExports(sb, win, bits);
        sb.AppendLine($"exports end bit: {exportsEnd}");

        // The 3-block stream (PlayerConfigWindowWalkTests pins the count + exact end).
        var w = new Ue5BitReader(win, bits);
        w.SetBunchEnd(bits);
        w.Position = exportsEnd;
        var blocks = new List<ContentBlockReader.ContentBlock>();
        while (w.Position < bits && blocks.Count < 8)
        {
            int from = w.Position;
            ContentBlockReader.ContentBlock? blk =
                ContentBlockReader.ReadBlock(ref w, capturePayload: true, forceUnconditionalGuid: true);
            if (blk is null) { sb.AppendLine($"[{blocks.Count}] @{from} null"); break; }
            var b = blk.Value;
            var d = new StringBuilder($"[{blocks.Count}] @{from}..{w.Position} ({b.ConsumedBits}b) type={b.Type}");
            if (b.SubGuid.ObjectId != 0 || b.SubGuid.ServerId != 0)
                d.Append($" sub={b.SubGuid.ObjectId}|{b.SubGuid.ServerId}|0x{b.SubGuid.Randomizer:X}");
            if (b.ClassGuid.ObjectId != 0) d.Append($" class=0x{b.ClassGuid.ObjectId:X}");
            if (b.OuterGuid.ObjectId != 0) d.Append($" outer={b.OuterGuid.ObjectId}|{b.OuterGuid.ServerId}");
            if (b.PayloadBits > 0) d.Append($" payload={b.PayloadBits}b @{w.Position - b.PayloadBits}");
            sb.AppendLine(d.ToString());
            if (b.PayloadBits > 0 && b.PayloadBytes is not null)
            {
                DumpPayloadHead(sb, blocks.Count, b.PayloadBytes, b.PayloadBits, w.Position - b.PayloadBits);
            }
            if (b.HardOverflow || w.Position <= from) { break; }
        }
        sb.AppendLine($"walk end at {w.Position}/{bits}");
        output.WriteLine(sb.ToString());
    }

    private static byte[] Merge(out int totalBits)
    {
        PlayerConfigWindowProbe.Fragment[] frags =
            [.. PlayerConfigWindowProbe.Fragments.Where(f => f.ChSeq is >= 960 and <= 964)];
        totalBits = frags.Sum(f => f.ContentBits);
        byte[] buf = new byte[(totalBits + 7) / 8];
        int dst = 0;
        foreach (var f in frags)
        {
            for (int i = 0; i < f.ContentBits; i++)
            {
                if (((f.Content[i >> 3] >> (i & 7)) & 1) != 0) { buf[dst >> 3] |= (byte)(1 << (dst & 7)); }
                dst++;
            }
        }
        return buf;
    }

    private static int ParseExports(StringBuilder sb, byte[] win, int bits)
    {
        var r = new Ue5BitReader(win, bits);
        r.SetBunchEnd(bits);
        int repLayout = r.ReadBit();
        uint count = r.ReadUInt32();
        sb.AppendLine($"exports: repLayout={repLayout} count={count}");
        for (int i = 0; i < count; i++)
        {
            int at = r.Position;
            ulong oLo = r.ReadUInt32(), oHi = r.ReadUInt32(), srv = r.ReadUInt32(), rnd = r.ReadUInt32();
            ulong obj = oLo | (oHi << 32);
            if (obj == 0) { sb.AppendLine($"  [{i}] @{at}: NULL terminator"); continue; }
            byte flags = r.ReadUInt8();
            string path = "";
            if ((flags & 0x01) != 0)
            {
                int mark = r.Position;
                ulong x = r.ReadUInt32(), y = r.ReadUInt32();
                r.Position = mark;
                if ((x | y) == 0) { r.Position = mark + 128; }
                else { SkipEntry(ref r); }
                int saveNum = (int)r.ReadUInt32();
                if (saveNum is > 0 and < 256)
                {
                    var chars = new char[saveNum];
                    for (int q = 0; q < saveNum; q++) { chars[q] = (char)r.ReadUInt8(); }
                    path = $" path=\"{new string(chars, 0, saveNum - 1)}\"";
                }
                else { r.Position = mark; }
                if ((flags & 0x04) != 0) { r.ReadUInt32(); }
            }
            sb.AppendLine($"  [{i}] @{at}: guid 0x{obj:X}|{srv}|0x{rnd:X} flags=0x{flags:X2}{path} -> @{r.Position}");
        }
        return r.Position;
    }

    private static void SkipEntry(ref Ue5BitReader r)
    {
        ulong oLo = r.ReadUInt32(), oHi = r.ReadUInt32(), srv = r.ReadUInt32(), rnd = r.ReadUInt32();
        ulong obj = oLo | (oHi << 32);
        if (obj == 0) { return; }
        byte flags = r.ReadUInt8();
        if ((flags & 0x01) != 0)
        {
            int mark = r.Position;
            ulong x = r.ReadUInt32(), y = r.ReadUInt32();
            r.Position = mark;
            if ((x | y) == 0) { r.Position = mark + 128; }
            else { SkipEntry(ref r); }
            int saveNum = (int)r.ReadUInt32();
            if (saveNum is > 0 and < 256) { r.ReadBits(saveNum * 8); }
            else { r.Position = mark; return; }
            if ((flags & 0x04) != 0) { r.ReadUInt32(); }
        }
    }

    /// <summary>The payload head: is it the walk-chain [0][SIP(ord)]... or changelist
    /// [1][SIP handle]? Print the first SIP tokens to see the node-ordinal spine.</summary>
    private static void DumpPayloadHead(StringBuilder sb, int blk, byte[] payload, int bits, int absStart)
    {
        var r = new Ue5BitReader(payload, bits);
        r.SetBunchEnd(bits);
        int flag = r.ReadBit();
        var line = new StringBuilder($"    payload[{blk}] head: [{flag}]");
        if (flag == 0)
        {
            // walk-chain: repeated SIP(ord) until 0; can't skip values (unknown widths) so
            // just show the first ordinal + the next-64 raw bits.
            ulong? ord = r.ReadSip();
            line.Append($" SIP(ord)={ord} raw+64: ");
            for (int i = 0; i < 64; i++) { line.Append(r.ReadBit()); }
        }
        else
        {
            ulong? h = r.ReadSip();
            line.Append($" changelist handle={h} raw+48: ");
            for (int i = 0; i < 48; i++) { line.Append(r.ReadBit()); }
        }
        sb.AppendLine(line.ToString());
        _ = absStart;
    }
}
