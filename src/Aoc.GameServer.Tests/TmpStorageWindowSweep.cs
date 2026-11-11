// P4 KICKOFF SWEEP (r75, scratch instrument) - the ch3 post-init conversation (168,668b):
//   3 storage windows (W1 Backpack / W2 Equipment / W3 QuestStorage; sacrificed pInit heads
//   513/521/545 per the r28b byte-alignment law - the client PROCESSES [pInit..)),
//   17 plains (chSeq 1011-1023 + wrapped 0/1/2/6), 2 wrapped-seq partial windows.
// Goal: name the head grammar per window (exports? RPC call? PostV3?), locate every known
// component triple, the 0x013B995x family ids, the design-id family (0x5429E4xx), the
// ASCII name runs in the plains, and the record period. Scratch: prints, asserts nothing.
using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

public class TmpStorageWindowSweep(ITestOutputHelper output)
{
    private static readonly (string Name, byte[] C, int Bits, int PInit)[] Windows =
    [
        ("W1 Backpack", PcPostInitWindowProbe.Window1Content, 13854, 513),
        ("W2 Equipment", PcPostInitWindowProbe.Window2Content, 30427, 521),
        ("W3 QuestStorage", PcPostInitWindowProbe.Window3Content, 19242, 545),
    ];

    private static readonly (ulong Obj, string What)[] KnownObjs =
    [
        (10341538UL, "pawn"), (10341546UL, "BackpackComponent"), (10341548UL, "EquipmentComponent"),
        (10341550UL, "QuestStorageComponent"), (10341556UL, "ResourceStorageComponent"),
        (10341558UL, "CollisionCylinder"), (10341578UL, "XPTracker(captured)"), (10341534UL, "QuestConsumer(captured)"),
        (20683092UL, "0x013B9954 W1-head"), (20683096UL, "0x013B9958 W2-head"), (20683100UL, "0x013B995C W3-head"),
    ];

    [Fact]
    public void Sweep1_WindowHeads_Exports_Blocks()
    {
        foreach ((string name, byte[] c, int bits, int pInit) in Windows)
        {
            output.WriteLine($"==== {name} total={bits} pInit={pInit} processed=[{pInit}..{bits})");
            DumpBits(c, bits, "  head@0", 0, 40);
            DumpBits(c, bits, $"  head@{pInit}", pInit, 40);

            foreach (int start in new[] { 0, pInit })
            {
                int? expEnd = TryExports(c, bits, start, $"@{start}");
                if (expEnd is null) continue;
                output.WriteLine($"  {name}: EXPORTS @{start} end={expEnd}");
                foreach (bool fg in new[] { true, false })
                {
                    var (blocks, end) = Walk(c, bits, expEnd.Value, fg);
                    output.WriteLine($"    walk(forceGuid={fg}) -> {blocks.Count} block(s), consumed to {end}" +
                        (end == bits ? " [FLUSH]" : $" [residual {bits - end}]"));
                    foreach (var b in blocks)
                        output.WriteLine($"      {b.Type} sub={b.SubGuid.ObjectId}|{b.SubGuid.ServerId}|{b.SubGuid.Randomizer} stably={b.StablyNamed} payloadBits={b.PayloadBits} start={b.StartBit} overflow={b.HardOverflow}");
                }
            }
        }
    }

    [Fact]
    public void Sweep2_GuidAndFamilyScans()
    {
        var streams = new List<(string, byte[], int)>
        {
            ("W1", PcPostInitWindowProbe.Window1Content, 13854),
            ("W2", PcPostInitWindowProbe.Window2Content, 30427),
            ("W3", PcPostInitWindowProbe.Window3Content, 19242),
            ("PLAINS", PcPostInitWindowProbe.PlainContent, 68535),
            ("WRAP1", PcPostInitWindowProbe.Wrapped1Content, 19013),
            ("WRAP2", PcPostInitWindowProbe.Wrapped2Content, 17597),
        };
        foreach ((string name, byte[] c, int bits) in streams)
        {
            var hits = new List<string>();
            for (int i = 0; i + 128 <= bits; i++)
            {
                var r = new Ue5BitReader(c, bits) { Position = i };
                ulong oLo = r.ReadUInt32(), oHi = r.ReadUInt32();
                ulong obj = oLo | (oHi << 32);
                foreach ((ulong known, string what) in KnownObjs)
                    if (obj == known)
                        hits.Add($"{what}@{i} srv={r.ReadUInt32()} rnd={r.ReadUInt32()}");
            }
            // srv=60 triple occurrences (any obj)
            int srv60 = 0;
            for (int i = 0; i + 64 <= bits; i++)
            {
                var r = new Ue5BitReader(c, bits) { Position = i };
                r.ReadBits(64);
                if (r.ReadUInt32() == 60) srv60++;
            }
            output.WriteLine($"{name}: triples: {(hits.Count == 0 ? "none" : string.Join(" | ", hits))}; srv60-at-any-obj occurrences={srv60}");
        }
    }

    [Fact]
    public void Sweep3_PlainStructure_Period_And_Names()
    {
        byte[] p = PcPostInitWindowProbe.PlainContent;
        int off = 0;
        for (int idx = 0; idx < PcPostInitWindowProbe.PlainBits.Length; idx++)
        {
            int len = PcPostInitWindowProbe.PlainBits[idx];
            output.WriteLine($"---- plain #{idx} chSeqBits={len} @{off}");
            DumpBits(p, 68535, "  first 48B", off, 48);
            // autocorrelation period on the plain's bytes
            int bytes = (len + 7) / 8;
            int bestP = -1, bestScore = 0;
            for (int per = 32; per < bytes; per++)
            {
                int score = 0, comp = 0;
                for (int j = 0; j < bytes - per; j += 1)
                {
                    comp++;
                    if (p[(off >> 3) + j] == p[(off >> 3) + j + per]) score++;
                }
                if (comp > 0 && score * 100 / comp > bestScore) { bestScore = score * 100 / comp; bestP = per; }
            }
            output.WriteLine($"  best byte-period={bestP} ({bestScore}% match)");
            off += len;
        }
        output.WriteLine("==== ASCII runs >= 8 across PLAINS");
        DumpAsciiRuns(p, 68535, 8);
    }

    [Fact]
    public void Sweep4_WrappedWindows_And_StorageStrings()
    {
        foreach ((string name, byte[] c, int bits) in new[]
        {
            ("WRAP1", PcPostInitWindowProbe.Wrapped1Content, 19013),
            ("WRAP2", PcPostInitWindowProbe.Wrapped2Content, 17597),
        })
        {
            output.WriteLine($"==== {name} total={bits} (byte-aligned pInit - FULL content merges)");
            DumpBits(c, bits, "  head@0", 0, 40);
            int? expEnd = TryExports(c, bits, 0, "@0");
            if (expEnd is not null)
            {
                foreach (bool fg in new[] { true, false })
                {
                    var (blocks, end) = Walk(c, bits, expEnd.Value, fg);
                    output.WriteLine($"  walk(forceGuid={fg}) -> {blocks.Count} blocks to {end}{(end == bits ? " [FLUSH]" : "")}");
                    foreach (var b in blocks)
                        output.WriteLine($"    {b.Type} sub={b.SubGuid.ObjectId}|{b.SubGuid.ServerId}|{b.SubGuid.Randomizer} stably={b.StablyNamed} payloadBits={b.PayloadBits} start={b.StartBit} overflow={b.HardOverflow}");
                }
            }
            DumpAsciiRuns(c, bits, 8);
        }

        // shift-1-encoded name scan (storage vocabulary) across all streams
        string[] needles = ["ItemStorage", "Storage", "Equipment", "Backpack", "Quest", "Payload", "Receive"];
        foreach ((string name, byte[] c, int bits) in new[]
        {
            ("W1", Windows[0].C, 13854), ("W2", Windows[1].C, 30427), ("W3", Windows[2].C, 19242),
            ("PLAINS", PcPostInitWindowProbe.PlainContent, 68535),
            ("WRAP1", PcPostInitWindowProbe.Wrapped1Content, 19013), ("WRAP2", PcPostInitWindowProbe.Wrapped2Content, 17597),
        })
        {
            var found = new List<string>();
            for (int i = 0; i + 8 <= bits; i++)
            {
                var r = new Ue5BitReader(c, bits) { Position = i };
                // shift-1 ASCII: chars are code<<1 -> decode byte>>1; require 4+ leading chars
                int n = 0;
                var sb = new System.Text.StringBuilder();
                var rr = r;
                while (i + (n + 1) * 8 <= bits)
                {
                    byte b = rr.ReadUInt8();
                    char ch = (char)(b >> 1);
                    if (ch is < (char)0x20 or > (char)0x7E) break;
                    sb.Append(ch); n++;
                }
                if (n >= 6) found.Add($"shift1@{i}:{sb}");
            }
            output.WriteLine($"{name}: shift1 runs>=6: {string.Join(" | ", found.Take(40))}{(found.Count > 40 ? " ..." : "")}");
            foreach (string needle in needles)
            {
                // raw ASCII search (byte-aligned only for speed)
                var pat = System.Text.Encoding.ASCII.GetBytes(needle);
                for (int j = 0; j + pat.Length <= bits / 8; j++)
                {
                    bool ok = true;
                    for (int k = 0; k < pat.Length; k++) if (c[j + k] != pat[k]) { ok = false; break; }
                    if (ok) { output.WriteLine($"  {name}: raw '{needle}' @{j * 8}"); break; }
                }
            }
        }
    }

    // ============================ helpers ============================

    private void DumpBits(byte[] buf, int total, string label, int start, int bytes)
    {
        var sb = new System.Text.StringBuilder(label + " ");
        int end = Math.Min(start + bytes * 8, total);
        for (int i = start; i < end; i += 8)
            sb.Append($"{buf[i >> 3]:X2} ");
        output.WriteLine(sb.ToString());
    }

    /// <summary>Soft export-section parse at <paramref name="start"/>; null on any surprise.</summary>
    private int? TryExports(byte[] win, int bits, int start, string where)
    {
        try
        {
            var r = new Ue5BitReader(win, bits);
            r.SetBunchEnd(bits);
            r.Position = start;
            int repLayout = r.ReadBit();
            uint count = r.ReadUInt32();
            if (repLayout != 0 || count is 0 or > 40) return null;
            for (int i = 0; i < count; i++)
            {
                ulong oLo = r.ReadUInt32(), oHi = r.ReadUInt32(), srv = r.ReadUInt32(), rnd = r.ReadUInt32();
                ulong obj = oLo | (oHi << 32);
                output.WriteLine($"  exports{where} entry[{i}] {obj}|{srv}|{rnd}" + (obj == 0 ? " (null)" : ""));
                if (obj == 0) continue;
                byte flags = r.ReadUInt8();
                output.WriteLine($"      flags={flags}");
                if ((flags & 0x01) == 0) continue;
                int mark = r.Position;
                ulong ooLo = r.ReadUInt32(), ooHi = r.ReadUInt32();
                r.Position = mark;
                if ((ooLo | ooHi) == 0) r.Position = mark + 128;
                else
                {
                    // outer sub-entry: recurse one level (mirror ReadExportEntry)
                    ulong so = r.ReadUInt32() | ((ulong)r.ReadUInt32() << 32);
                    r.ReadUInt32(); r.ReadUInt32();
                    byte sf = r.ReadUInt8();
                    if ((sf & 1) != 0)
                    {
                        int m2 = r.Position;
                        ulong o2Lo = r.ReadUInt32(), o2Hi = r.ReadUInt32();
                        r.Position = m2;
                        if ((o2Lo | o2Hi) == 0) r.Position = m2 + 128;
                    }
                    int sn = (int)r.ReadUInt32();
                    if (sn is > 0 and < 256) r.ReadBits(sn * 8); else return null;
                    if ((sf & 4) != 0) r.ReadUInt32();
                }
                int saveNum = (int)r.ReadUInt32();
                if (saveNum is <= 0 or >= 256) return null;
                var pathBits = r.ReadBits(saveNum * 8);
                // decode ANSI path LSB-first
                var tmp = new byte[saveNum];
                var pr = new Ue5BitReader(win, bits) { Position = r.Position - saveNum * 8 };
                for (int k = 0; k < saveNum; k++) tmp[k] = (byte)pr.ReadBits(8);
                string path = System.Text.Encoding.ASCII.GetString(tmp).TrimEnd('\0');
                output.WriteLine($"      path='{path}' saveNum={saveNum}");
                if ((flags & 0x04) != 0)
                    output.WriteLine($"      checksum={r.ReadUInt32()}");
            }
            return r.Position;
        }
        catch (Exception e)
        {
            output.WriteLine($"  exports{where}: parse fail: {e.GetType().Name}: {e.Message}");
            return null;
        }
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
            if (blk is null) break;
            blocks.Add(blk.Value);
            if (blk.Value.HardOverflow || w.Position <= from) break;
        }
        return (blocks, w.Position);
    }

    private void DumpAsciiRuns(byte[] c, int bits, int minLen)
    {
        var runs = new List<string>();
        for (int j = 0; j < c.Length;)
        {
            if (c[j] is >= 0x20 and <= 0x7E)
            {
                int s = j;
                while (j < c.Length && c[j] is >= 0x20 and <= 0x7E) j++;
                if (j - s >= minLen) runs.Add($"{s * 8}:{System.Text.Encoding.ASCII.GetString(c, s, j - s)}");
            }
            else j++;
        }
        output.WriteLine($"ASCII runs>={minLen}: {runs.Count}");
        foreach (string run in runs.Take(60)) output.WriteLine("  " + run);
    }
}
