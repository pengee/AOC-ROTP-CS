// P6 TRIAGE SWEEP (r81, scratch) - decompose the ch19 appearance TAIL probe (151,108b) into its
// block inventory + exact sizes (the ledger has never been broken past region level), and the REGION
// probe (29,350b) likewise. Goal: classify what is (a) already-owned (synthesized morph / minted
// exports / static markers), (b) session-state needing a decode (the Ability/Stats/other component
// flag-1 delta payloads), (c) droppable (the storage pushes now superseded by P4 + the ch77 stats
// route) - so the next bet is grounded in real sizes, not region-level guesses. Scratch: prints.
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

public class TmpCh19TailTriage(ITestOutputHelper output)
{
    // ---------- T1: fragment-level inventory of the tail ----------
    [Fact]
    public void T1_Tail_Fragment_Inventory()
    {
        var frags = AppearanceChainTailProbe.Fragments;
        output.WriteLine($"==== T1 tail fragments: {frags.Length} bunches, total content {frags.Sum(f => f.ContentBits)} bits");
        output.WriteLine("chSeq rel open close part pInit pFinal exports contentBits");
        foreach (var f in frags)
            output.WriteLine("{0,5} {1,3} {2,4} {3,5} {4,5} {5,5} {6,6} {7,7} {8,8}",
                f.ChSeq, B(f.Reliable), B(f.Open), B(f.Close), B(f.Partial),
                B(f.PartialInitial), B(f.PartialFinal), B(f.HasExports), f.ContentBits);
    }

    // ---------- T2: reassemble each tail window and walk its content blocks ----------
    [Fact]
    public void T2_Tail_Window_Blocks()
    {
        var frags = AppearanceChainTailProbe.Fragments;
        // A window = a maximal run of Partial bunches from pInit..pFinal (non-partial bunches stand alone).
        int i = 0;
        while (i < frags.Length)
        {
            var f = frags[i];
            if (!f.Partial)
            {
                output.WriteLine($"---- standalone {f.ChSeq} (rel={B(f.Reliable)} contentBits={f.ContentBits})");
                if (f.ContentBits > 0) WalkBlocks(f.Content, f.ContentBits, $"[frag {f.ChSeq}]");
                i++; continue;
            }
            // gather a partial window
            var parts = new List<byte[]> { f.Content };
            int chStart = f.ChSeq, bits = f.ContentBits;
            int j = i + 1;
            while (j < frags.Length && frags[j].Partial && !frags[j].PartialInitial)
            { parts.Add(frags[j].Content); bits += frags[j].ContentBits; j++; }
            byte[] merged = MergeBits(parts, bits);
            output.WriteLine($"---- window chSeq {chStart}..{frags[j - 1].ChSeq} ({j - i} bunches, {bits} bits)");
            // does the window open with an export section (GUIDExport partial-initial)?
            bool hasExports = f.HasExports;
            int startPos = 0;
            if (hasExports)
            {
                int? expEnd = TryExports(merged, bits, 0);
                output.WriteLine($"     exports? {(expEnd is null ? "no-parse" : $"end@{expEnd}")}");
                if (expEnd is not null) startPos = expEnd.Value;
            }
            WalkBlocks(merged, bits, $"[win {chStart}]", startPos);
            i = j;
        }
    }

    // ---------- T3: region probe block inventory ----------
    [Fact]
    public void T3_Region_Blocks()
    {
        byte[] c = AppearanceChainRegionProbe.Content;
        int bits = AppearanceChainRegionProbe.ContentBits;
        output.WriteLine($"==== T3 region 955 content: {bits} bits");
        // region = SNA + 9 blocks. Skip the SNA via SpawnHeaderReader.
        var r = new Ue5BitReader(c, bits);
        int? expEnd = TryExports(c, bits, 0);   // region 955 opens with the pawn SNA's export section? probe
        int start = 0;
        try
        {
            var rr = new Ue5BitReader(c, bits);
            var sna = SpawnHeaderReader.ReadSerializeNewActor(ref rr);
            output.WriteLine($"  SNA actor={sna.Actor.ObjectId:X}|{sna.Actor.ServerId} arch={sna.Archetype.ObjectId:X} -> {rr.Position}");
            start = rr.Position;
        }
        catch (System.Exception e) { output.WriteLine($"  SNA parse fail ({e.GetType().Name}); walking from 0"); }
        WalkBlocks(c, bits, "[region955]", start);
    }

    // ---------- T4: guid census across the tail (which components / session-family) ----------
    [Fact]
    public void T4_Tail_Guid_Census()
    {
        var frags = AppearanceChainTailProbe.Fragments;
        int total = frags.Sum(f => f.ContentBits);
        byte[] all = new byte[(total + 7) / 8];
        int pos = 0;
        foreach (var f in frags)
        {
            for (int b = 0; b < f.ContentBits; b++)
                if (((f.Content[(b) >> 3] >> (b & 7)) & 1) != 0)
                    all[(pos + b) >> 3] |= (byte)(1 << ((pos + b) & 7));
            pos += f.ContentBits;
        }
        var objs = new SortedDictionary<ulong, int>();
        for (int i = 0; i + 128 <= total; i++)
        {
            var r = new Ue5BitReader(all, total) { Position = i };
            ulong obj = r.ReadUInt32() | ((ulong)r.ReadUInt32() << 32);
            uint srv = r.ReadUInt32();
            if (srv != 60 || obj == 0) continue;
            objs[obj] = objs.GetValueOrDefault(obj) + 1;
        }
        output.WriteLine($"==== T4 tail srv=60 distinct objs: {objs.Count} (session-family >= 0x01000000)");
        foreach ((ulong o, int n) in objs.OrderByDescending(kv => kv.Value).Take(40))
            output.WriteLine($"  obj={o} (0x{o:X}) x{n}{(o >= 0x01000000 ? " [session]" : "")}");
    }

    // ============================ helpers ============================

    private static string B(bool x) => x ? "1" : "0";

    private static byte[] MergeBits(List<byte[]> parts, int totalBits)
    {
        var dst = new byte[(totalBits + 7) / 8];
        int bit = 0;
        foreach (byte[] p in parts)
            for (int i = 0; i * 8 < p.Length * 8 && bit < totalBits; i++)
                for (int k = 0; k < 8 && bit < totalBits; k++, bit++)
                {
                    int srcBit = i * 8 + k;
                    if (srcBit >= p.Length * 8) break;
                    if (((p[srcBit >> 3] >> (srcBit & 7)) & 1) != 0)
                        dst[bit >> 3] |= (byte)(1 << (bit & 7));
                }
        return dst;
    }

    private void WalkBlocks(byte[] buf, int bits, string tag, int start = 0)
    {
        var w = new Ue5BitReader(buf, bits);
        w.SetBunchEnd(bits);
        w.Position = start;
        int count = 0, totalPayload = 0;
        while (w.Position < bits && count < 80)
        {
            int from = w.Position;
            ContentBlockReader.ContentBlock? blk =
                ContentBlockReader.ReadBlock(ref w, capturePayload: false, forceUnconditionalGuid: true);
            if (blk is null) break;
            count++;
            totalPayload += blk.Value.PayloadBits;
            output.WriteLine($"   {tag} {blk.Value.Type} sub={blk.Value.SubGuid.ObjectId}|{blk.Value.SubGuid.ServerId}|{blk.Value.SubGuid.Randomizer} stably={blk.Value.StablyNamed} payload={blk.Value.PayloadBits}b @{blk.Value.StartBit}{(blk.Value.HardOverflow ? " OVERFLOW" : "")}");
            if (blk.Value.HardOverflow || w.Position <= from) break;
        }
        output.WriteLine($"   {tag} => {count} blocks, sumPayload={totalPayload}b, consumed to {w.Position}/{bits}");
    }

    private int? TryExports(byte[] win, int bits, int start)
    {
        try
        {
            var r = new Ue5BitReader(win, bits);
            r.SetBunchEnd(bits);
            r.Position = start;
            int repLayout = r.ReadBit();
            uint count = r.ReadUInt32();
            if (repLayout != 0 || count is 0 or > 40) return null;
            for (uint i = 0; i < count; i++)
            {
                var guid = IntrepidNetGuid.Read(ref r);
                if (guid.ObjectId == 0) continue;
                byte flags = r.ReadUInt8();
                if ((flags & 0x01) != 0)
                {
                    // outer chain + path - reuse the same recursion shape as the GS sweep via a mini walk
                    if (!SkipExportOuter(ref r)) return null;
                    int sn = (int)r.ReadUInt32();
                    if (sn is <= 0 or >= 512) return null;
                    r.ReadBits(sn * 8);
                }
                if ((flags & 0x04) != 0) r.ReadUInt32();
            }
            return r.Position;
        }
        catch { return null; }
    }

    private static bool SkipExportOuter(ref Ue5BitReader r)
    {
        int depth = 0;
        while (depth++ < 16)
        {
            var g = IntrepidNetGuid.Read(ref r);
            if (g.ObjectId == 0) return true;
            byte fl = r.ReadUInt8();
            if ((fl & 0x01) == 0) return true;
            // nested outer recurses; consume its guid chain the same way (bounded)
        }
        return false;
    }
}
