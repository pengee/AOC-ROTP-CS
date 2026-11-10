using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

/// <summary>
/// SCRATCH (r71): decode of the two remaining captured window regions (plan G4 REMAINING):
/// (1) the QuestConsumerComponent h3 payload = the client-named "FastArrayDeltaSerialize for
/// ObjectiveMarkerItem" (AOC.log r70 run) — header fields + element geometry; the window A
/// h2/h4 siblings for context; (2) the window B HEAD = pInit inline export section (per-entry
/// fields/paths) + the PC root block property-stream (handles at bound 13, payload hex).
/// Print-only; asserts nothing beyond the known walk geometry.
/// </summary>
public class TmpQuestConsumerHeadDecode(ITestOutputHelper output)
{
    [Fact]
    public void Decode_WindowB_HeadAndQuestConsumerArray()
    {
        byte[] win = Merge(out int bits, 993, 996);
        Assert.Equal(23271, bits);
        output.WriteLine($"=== WINDOW B merged {bits}b ===");

        // ---- head: inline export section ----
        var r = new Ue5BitReader(win, bits);
        r.SetBunchEnd(bits);
        int repLayout = r.ReadBit();
        uint count = r.ReadUInt32();
        output.WriteLine($"exports: repLayout={repLayout} count={count}");
        for (int i = 0; i < count; i++) DumpExport(ref r, $"export[{i}]");
        int exportsEnd = r.Position;
        output.WriteLine($"exports end = {exportsEnd}");
        Assert.Equal(1449, exportsEnd);

        // ---- blocks ----
        (List<ContentBlockReader.ContentBlock> blocks, int end) = Walk(win, bits, exportsEnd, forceGuid: true);
        Assert.Equal(bits, end);
        for (int i = 0; i < blocks.Count; i++)
        {
            var b = blocks[i];
            output.WriteLine($"block {i}: type={b.Type} start={b.StartBit} consumed={b.ConsumedBits} " +
                $"payload={b.PayloadBits} guid={b.SubGuid.ObjectId}/{b.SubGuid.ServerId}/{b.SubGuid.Randomizer} " +
                $"stably={b.StablyNamed}");
        }

        // ---- PC root payload property-stream walk (blocks[0]) ----
        var pc = blocks[0];
        int pcPayloadStart = pc.StartBit + pc.ConsumedBits - pc.PayloadBits;
        output.WriteLine($"--- PC root payload {pcPayloadStart}..{pc.StartBit + pc.ConsumedBits} ({pc.PayloadBits}b) ---");
        DumpPropertyStream(win, bits, pcPayloadStart, pc.StartBit + pc.ConsumedBits, "PCroot");

        // ---- QuestConsumer h3 array (blocks[2]) ----
        var q = blocks[2];
        Assert.Equal(10341534UL, q.SubGuid.ObjectId);
        int qPayloadStart = q.StartBit + q.ConsumedBits - q.PayloadBits;
        var qr = new Ue5BitReader(win, bits);
        qr.SetBunchEnd(bits);
        qr.Position = qPayloadStart;
        uint h3 = qr.ReadSerializeInt(13);
        ulong sip3 = qr.ReadSip()!.Value;
        int arrayStart = qr.Position;
        output.WriteLine($"--- QuestConsumer h{h3} sip={sip3} array {arrayStart}..{qPayloadStart + q.PayloadBits} ---");
        DumpFastArrayHeader(win, bits, arrayStart, "h3/ObjectiveMarkerItem");

        // ---- window A siblings ----
        byte[] winA = Merge(out int bitsA, 960, 964);
        Assert.Equal(26842, bitsA);
        output.WriteLine($"=== WINDOW A merged {bitsA}b ===");
        var ra = new Ue5BitReader(winA, bitsA);
        ra.SetBunchEnd(bitsA);
        output.WriteLine($"exports: repLayout={ra.ReadBit()} count={ra.ReadUInt32()}");
        for (int i = 0; i < 2; i++) DumpExport(ref ra, $"wA-export[{i}]");
        int exportsA = ra.Position;
        (List<ContentBlockReader.ContentBlock> blocksA, int endA) = Walk(winA, bitsA, exportsA, forceGuid: true);
        Assert.Equal(bitsA, endA);
        for (int i = 0; i < blocksA.Count; i++)
        {
            var b = blocksA[i];
            output.WriteLine($"block {i}: type={b.Type} start={b.StartBit} consumed={b.ConsumedBits} " +
                $"payload={b.PayloadBits} guid={b.SubGuid.ObjectId}/{b.SubGuid.ServerId}/{b.SubGuid.Randomizer} " +
                $"stably={b.StablyNamed}");
        }
        var qa = blocksA[1];
        int qaStart = qa.StartBit + qa.ConsumedBits - qa.PayloadBits;
        var qar = new Ue5BitReader(winA, bitsA);
        qar.SetBunchEnd(bitsA);
        qar.Position = qaStart;
        while (qar.Position < qaStart + qa.PayloadBits)
        {
            uint hh = qar.ReadSerializeInt(13);
            ulong ss = qar.ReadSip()!.Value;
            output.WriteLine($"window A QC entry: h{hh} sip={ss} payload {qar.Position}..{qar.Position + (int)ss}");
            if (hh is 2 or 4) { DumpFastArrayHeader(winA, bitsA, qar.Position, $"h{hh}"); DumpBits(winA, bitsA, qar.Position, 40, $"h{hh} head bytes"); }
            qar.ReadBits((int)ss);
        }
        Assert.Equal(qaStart + qa.PayloadBits, qar.Position);
        // the trailing stable block payload head
        var st = blocksA[2];
        int stPs = st.StartBit + st.ConsumedBits - st.PayloadBits;
        DumpBits(winA, bitsA, stPs, 64, $"block {blocksA.Count - 1} (stable {st.SubGuid.ObjectId}) payload head");
    }

    /// <summary>UE FastArray delta header, our pinned form: [u32 AllocCount][u64 Num??][u32
    /// NumChanged][1b][u32]. Prints the five fields + the resulting position.</summary>
    private void DumpFastArrayHeader(byte[] win, int bits, int start, string tag)
    {
        var r = new Ue5BitReader(win, bits);
        r.SetBunchEnd(bits);
        r.Position = start;
        ulong alloc = r.ReadUInt32();
        ulong q64 = r.ReadUInt64();
        ulong changed = r.ReadUInt32();
        int b1 = r.ReadBit();
        ulong tail = r.ReadUInt32();
        output.WriteLine($"{tag} hdr: alloc={alloc} u64={q64} changed={changed} bit={b1} tail={tail} " +
            $"-> elements at {r.Position} (hdr {(r.Position - start)}b, tail-room {bits - r.Position})");
    }

    private void DumpPropertyStream(byte[] win, int bits, int start, int end, string tag)
    {
        var r = new Ue5BitReader(win, bits);
        r.SetBunchEnd(bits);
        r.Position = start;
        int guard = 0;
        while (r.Position < end && guard++ < 64)
        {
            int before = r.Position;
            uint h = r.ReadSerializeInt(13);
            if (r.Position >= end)
            {
                output.WriteLine($"{tag}: h{h} read at {before}, reader now {r.Position} (end {end})");
                break;
            }
            ulong? sip = r.ReadSip();
            output.WriteLine($"{tag}: @{before} h{h} sip={sip?.ToString() ?? "NULL"}");
            if (sip is null || r.Position + (int)sip.Value > end) { break; }
            DumpBits(win, bits, r.Position, Math.Min(32, (int)sip.Value), $"{tag} h{h} payload head");
            r.ReadBits((int)sip.Value);
        }
        output.WriteLine($"{tag}: stream walk ends at {r.Position} (target {end})");
    }

    /// <summary>Exactly the PlayerConfigWindowWalkTests.ReadExportEntry grammar (the inverse of
    /// PackageMapExporter.WriteExportSection) with field prints; the outer sub-entry RECURSES
    /// (null guid = a bare 128-bit terminator).</summary>
    private void DumpExport(ref Ue5BitReader r, string tag)
    {
        int start = r.Position;
        ulong oLo = r.ReadUInt32(), oHi = r.ReadUInt32(), srv = r.ReadUInt32(), rnd = r.ReadUInt32();
        ulong obj = oLo | (oHi << 32);
        if (obj == 0)
        {
            output.WriteLine($"{tag} @{start}: NULL entry ({r.Position - start}b)");
            return;
        }
        byte flags = r.ReadUInt8();
        if ((flags & 0x01) == 0)
        {
            output.WriteLine($"{tag} @{start}..{r.Position}: obj={obj}/{srv}/{rnd} flags={flags} (no path)");
            return;
        }
        int mark = r.Position;
        ulong ooLo = r.ReadUInt32(), ooHi = r.ReadUInt32();
        r.Position = mark;
        if ((ooLo | ooHi) == 0)
        {
            r.Position = mark + 128;
            output.WriteLine($"{tag}: outer = null (128b)");
        }
        else
        {
            DumpExport(ref r, tag + ".outer");
        }
        int sn = (int)r.ReadUInt32();
        Assert.True(sn is > 0 and < 256, $"{tag} saveNum={sn} not ANSI");
        string path = ReadAscii(ref r, sn);
        uint extra = (flags & 0x04) != 0 ? r.ReadUInt32() : 0u;
        output.WriteLine($"{tag} @{start}..{r.Position}: obj={obj}/{srv}/{rnd} flags={flags} path='{path}' extra={extra}");
    }

    private static string ReadAscii(ref Ue5BitReader r, int nBytes)
    {
        byte[] b = new byte[nBytes];
        for (int i = 0; i < nBytes; i++)
        {
            for (int q = 0; q < 8; q++)
            {
                if (r.ReadBit() != 0) { b[i] |= (byte)(1 << q); }
            }
        }
        return System.Text.Encoding.ASCII.GetString(b).TrimEnd('\0');
    }

    private void DumpBits(byte[] win, int bits, int start, int len, string tag)
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < len; i++)
        {
            int v = new Ue5BitReader(win, bits) { Position = start + i }.ReadBit();
            sb.Append(v);
            if (i % 8 == 7) { sb.Append(' '); }
        }
        output.WriteLine($"{tag} [{start}..{start + len}): {sb}");
    }

    [Fact]
    public void Decode_PcRoot_FormDiscrimination()
    {
        byte[] win = Merge(out int bits, 993, 996);
        // (1) design-data name FString pattern location in both windows.
        byte[] pat = [0x0B, 0, 0, 0, (byte)'R', (byte)'a', (byte)'n', (byte)'d', (byte)'o', (byte)'m', (byte)'C', (byte)'h', (byte)'a', (byte)'r', 0];
        foreach ((int lo, int hi) in new[] { (993, 996), (960, 964) })
        {
            byte[] w = Merge(out int wb, lo, hi);
            // bit-granular search (LSB-first)
            for (int start = 0; start + 120 <= wb; start++)
            {
                bool m3 = true;
                for (int i = 0; i < 120 && m3; i++)
                {
                    m3 = ((w[(start + i) >> 3] >> ((start + i) & 7)) & 1) == ((pat[i >> 3] >> (i & 7)) & 1);
                }
                if (m3) { output.WriteLine($"design-name pattern at {lo}-{hi} BIT {start}"); }
            }
        }

        // (2) PC root payload @1467..3001: raw head + bound brute force.
        var sb = new System.Text.StringBuilder();
        for (int i = 1467; i < 1531; i++)
        {
            sb.Append(new Ue5BitReader(win, bits) { Position = i }.ReadBit());
            if ((i - 1466) % 8 == 0) { sb.Append(' '); }
        }
        output.WriteLine($"root payload first 64 bits: {sb}");
        int tiles = 0;
        for (uint bound = 13; bound <= 8192; bound++)
        {
            var r = new Ue5BitReader(win, bits);
            r.SetBunchEnd(bits);
            r.Position = 1467;
            int entries = 0;
            bool ok = true;
            while (r.Position < 3001)
            {
                uint h = r.ReadSerializeInt(bound);
                ulong? s = r.ReadSip();
                if (s is null || h == 0 || r.Position + (int)s.Value > 3001) { ok = false; break; }
                r.ReadBits((int)s.Value);
                if (++entries > 64) { ok = false; break; }
            }
            if (ok && r.Position == 3001) { tiles++; output.WriteLine($"BOUND {bound} TILES root payload flush ({entries} entries)"); }
        }
        output.WriteLine($"bound brute force done, tiles={tiles}");

        // (3) walk-chain reading: flag + [SIP ord][SIP len]* — decode the ordinal sequence.
        var c = new Ue5BitReader(win, bits);
        c.SetBunchEnd(bits);
        c.Position = 1467;
        output.WriteLine($"chain: flag={c.ReadBit()} firstSIP={c.ReadSip()}");
    }

    [Fact]
    public void Decode_RootGuidReferences_AndNameOrdinal()
    {
        ulong[] ids = [10341558UL, 10341578UL, 10341534UL, 10341536UL, 10341538UL, 10341530UL,
                       17747UL, 0x1CB486316E8BBB21UL];
        foreach ((int lo, int hi, int rootStart, int rootEnd, string tag) in new[]
        { (993, 996, 1467, 3001, "wB root"), (960, 964, 1027, 1850, "wA root"), (993, 996, 0, 1449, "wB exports"), (960, 964, 0, 1009, "wA exports"),
          (960, 964, 26513, 26842, "wA FTUE payload"), (993, 996, 3148, 11199, "wB XPTracker payload") })
        {
            byte[] w = Merge(out int wb, lo, hi);
            foreach (ulong obj in ids)
            {
                ulong[] g32 = [obj & 0xFFFFFFFFUL, obj >> 32, 60UL, 1860730596UL];
                for (int start = rootStart; start + 128 <= rootEnd; start++)
                {
                    bool m = true;
                    for (int i = 0; i < 128 && m; i++)
                    {
                        m = ((w[(start + i) >> 3] >> ((start + i) & 7)) & 1) ==
                            (int)((g32[i >> 5] >> (i & 31)) & 1);
                    }
                    if (m) { output.WriteLine($"{tag}: guid {obj} at bit {start}"); }
                }
            }
        }
        // the ordinal byte preceding the design FString at wB bit 2873
        byte[] win = Merge(out int bits, 993, 996);
        var r = new Ue5BitReader(win, bits);
        r.SetBunchEnd(bits);
        r.Position = 2865;
        output.WriteLine($"name-visit ord SIP@2865 = {r.ReadSip()}  (FString follows at {r.Position})");
    }

    private static byte[] Merge(out int totalBits, int lo, int hi)
    {
        PlayerConfigWindowProbe.Fragment[] frags =
            [.. PlayerConfigWindowProbe.Fragments.Where(f => f.ChSeq >= lo && f.ChSeq <= hi)];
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

    private static (List<ContentBlockReader.ContentBlock> Blocks, int End) Walk(
        byte[] win, int bits, int start, bool forceGuid)
    {
        var w = new Ue5BitReader(win, bits);
        w.SetBunchEnd(bits);
        w.Position = start;
        var blocks = new List<ContentBlockReader.ContentBlock>();
        while (w.Position < bits && blocks.Count < 64)
        {
            int from = w.Position;
            ContentBlockReader.ContentBlock? blk =
                ContentBlockReader.ReadBlock(ref w, capturePayload: false, forceUnconditionalGuid: forceGuid);
            if (blk is null) { break; }
            blocks.Add(blk.Value);
            if (blk.Value.HardOverflow || w.Position <= from) { break; }
        }
        return (blocks, w.Position);
    }
}
