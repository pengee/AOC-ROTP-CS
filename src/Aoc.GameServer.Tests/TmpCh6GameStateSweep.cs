// P5 KICKOFF SWEEP (r78, scratch instrument) - the ch6 GameState join window (127,314b captured,
// GameStateChainRegionProbe.Content = the merged stream incl. the 3,473b exports-only pInit):
//   [0..3473) exports trio (Default__AoCGameStateBP_C + Verra_World_Master level chain +
//   AoCGameModeBaseBP_C), SNA (anchor-verified at 3475, actor guid 4608|60|1860730596), then the
//   property stream = the FastArray/map deltas that drive the world-completion driver (sub_47BB130:
//   int64FGuidMapElement, int64FClientNodeDataMapElement, uint8uint8/32MapElements,
//   GlobalNarrativeInstance). LIVE-PROCESSED length = 123,841 (the pInit exports are consumed as a
//   guid bunch; the merge = conts+final).
// Goals: (1) confirm the head geometry (exports end, SNA, and whether the remainder is changelist
// form [SerializeInt handle][SIP][payload] or content-block form); (2) auto-discover the handle
// space (max) by EXACT-TILE + terminate; (3) per-entry interiors: FFMap/FastArray delta headers
// [u32 alloc][u64][u32 changed][1b][u32] + element samples; (4) guid census + ASCII/shift-1.
// Scratch: prints, asserts nothing (beyond load).
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

public class TmpCh6GameStateSweep(ITestOutputHelper output)
{
    private static byte[] Win => GameStateChainRegionProbe.Content;
    private const int Bits = GameStateChainRegionProbe.ContentBits;   // 127,314

    private static string Hex(byte[] b, int startBit, int byteCount)
    {
        var sb = new System.Text.StringBuilder();
        for (int i = startBit; i < startBit + byteCount * 8 && i + 8 <= b.Length * 8; i += 8)
            sb.Append($"{b[i >> 3]:X2} ");
        return sb.ToString();
    }

    // ============================ S1: head ============================

    [Fact]
    public void Sweep1_Head_Exports_And_Sna()
    {
        output.WriteLine($"==== ch6 merged window total={Bits} (processed=[3473..{Bits}) = {Bits - 3473})");
        DumpBits(Win, "head@0", 0, 48);
        int? expEnd = TryExports(Win, Bits, 0, "@0");
        output.WriteLine($"exports end = {expEnd}");
        if (expEnd is null) return;
        foreach (int s in new[] { expEnd.Value, expEnd.Value + 2, 3473, 3475 })
        {
            DumpBits(Win, $"bits@{s}", s, 48);
            // IntrepidNetGuid form: [u64 obj][u32 srv][u32 rnd]; SNA opens with the actor guid.
            var r = new Ue5BitReader(Win, Bits) { Position = s };
            ulong obj = r.ReadUInt32() | ((ulong)r.ReadUInt32() << 32);
            uint srv = r.ReadUInt32(), rnd = r.ReadUInt32();
            output.WriteLine($"  @{s}: guid candidate {obj}|{srv}|{rnd}" + (obj == 4608 ? "  <== GameState actor 4608" : ""));
        }
        // Where does 4608|60|1860730596 appear in the head 4096 bits?
        for (int i = 0; i + 128 <= 4096; i++)
        {
            var r = new Ue5BitReader(Win, Bits) { Position = i };
            ulong obj = r.ReadUInt32() | ((ulong)r.ReadUInt32() << 32);
            if (obj != 4608) continue;
            uint srv = r.ReadUInt32(), rnd = r.ReadUInt32();
            if (srv == 60 && rnd == 1860730596) output.WriteLine($"  guid4608|60|1860730596 at bit {i} (mod8={i % 8})");
        }
        // content-block form? walk from the export end.
        foreach (bool fg in new[] { true, false })
        {
            var (blocks, end) = Walk(Win, Bits, expEnd.Value, fg);
            output.WriteLine($"  block-walk(forceGuid={fg}) -> {blocks.Count} block(s) to {end}" + (end == Bits ? " [FLUSH]" : ""));
            foreach (var b in blocks.Take(6))
                output.WriteLine($"    {b.Type} sub={b.SubGuid.ObjectId}|{b.SubGuid.ServerId}|{b.SubGuid.Randomizer} stably={b.StablyNamed} payloadBits={b.PayloadBits} start={b.StartBit} overflow={b.HardOverflow}");
        }
    }

    // ============================ S2: changelist tile matrix ============================

    private static (List<(int pos, uint h, int bits)> entries, int end, bool terminated)? Changelist(
        byte[] buf, int total, int start, uint max)
    {
        var r = new Ue5BitReader(buf, total) { Position = start };
        r.SetBunchEnd(total);
        var list = new List<(int, uint, int)>();
        while (r.Position < total)
        {
            int p = r.Position;
            uint h = r.ReadSerializeInt(max);
            if (r.Overflowed || h >= max) return (list, r.Position, true);
            ulong? sip = r.ReadSip();
            if (sip is null || sip.Value > (ulong)r.RemainingBits) return null;
            list.Add((p, h, (int)sip.Value));
            r.ReadBits((int)sip.Value);
            if (list.Count > 512) return null;
        }
        return (list, total, false);   // exhausted without a terminator
    }

    [Fact]
    public void Sweep2_Changelist_Tile_Matrix()
    {
        int? expEnd = TryExports(Win, Bits, 0, "@0");
        if (expEnd is null) { output.WriteLine("no exports?"); return; }
        // Anchor the SNA end with the production reader (the changelist starts at its pos).
        int snaEnd = 0;
        try
        {
            var snr = new Ue5BitReader(Win, Bits) { Position = expEnd.Value };
            var sna = SpawnHeaderReader.ReadSerializeNewActor(ref snr);
            snaEnd = snr.Position;
            output.WriteLine($"SNA@{expEnd}: actor={sna.Actor.ObjectId}|{sna.Actor.ServerId}|{sna.Actor.Randomizer} " +
                $"archetype={sna.Archetype.ObjectId}|{sna.Archetype.ServerId} level={sna.Level.ObjectId}|{sna.Level.ServerId} " +
                $"-> changelist start candidate={snaEnd} (snaBits={snaEnd - expEnd.Value})");
        }
        catch (Exception e) { output.WriteLine($"SNA reader fail at {expEnd}: {e.GetType().Name}: {e.Message}"); }
        var winners = new List<(int start, uint max, int n, bool term)>();
        int lo = snaEnd > 0 ? snaEnd - 8 : expEnd.Value - 4;
        int hi = snaEnd > 0 ? snaEnd + 8 : expEnd.Value + 160;
        for (int start = lo; start <= hi; start += 1)
        {
            foreach (uint max in new uint[] { 4, 8, 13, 16, 32, 64, 128, 192, 256, 512, 640, 768, 1024, 1040, 1536, 2048, 4096, 8192, 16384, 32768, 65536 })
            {
                var w = Changelist(Win, Bits, start, max);
                if (w is null) continue;
                var (entries, end, term) = w.Value;
                // Accept BOTH the terminated form AND the no-terminator flush (r69 law: the
                // PostV3 chain consumes EXACTLY to the stream end, no trailing NULL entry).
                if ((term || end == Bits) && end >= Bits - 7 && entries.Count >= 1)
                    winners.Add((start, max, entries.Count, term));
            }
        }
        output.WriteLine($"exact-tile+terminate winners: {winners.Count}");
        foreach (var (start, max, n, term) in winners)
            output.WriteLine($"  start={start} max={max} entries={n} term={term}");
        // Detail for the winners.
        foreach (var (start, max, n, _) in winners.Take(3))
        {
            var (entries, end, _) = Changelist(Win, Bits, start, max)!.Value;
            output.WriteLine($"---- DETAIL start={start} max={max}:");
            foreach ((int p, uint h, int bits) in entries)
                output.WriteLine($"  @{p} h={h} payload={bits}  first: {Hex(Win, p, 16)}");
            output.WriteLine($"  end={end} of {Bits}");
        }
    }

    // ============================ S3: entry interiors ============================

    [Fact]
    public void Sweep3_Entry_Interiors()
    {
        // Replay the S2 winner selection for the anchor start; then dump interiors.
        int? expEnd = TryExports(Win, Bits, 0, "@0");
        if (expEnd is null) return;
        (int start, uint max, int n)? best = null;
        for (int start = expEnd.Value; start <= expEnd.Value + 8 && best is null; start += 2)
            foreach (uint max in new uint[] { 32, 64, 128, 256, 512, 1024, 1040, 2048, 4096 })
            {
                var w = Changelist(Win, Bits, start, max);
                if (w is not null && w.Value.terminated && w.Value.end >= Bits - 7 && w.Value.entries.Count >= 1)
                { best = (start, max, w.Value.entries.Count); break; }
            }
        if (best is null) { output.WriteLine("no winner - rerun S2 output"); return; }
        var (entries, _, _) = Changelist(Win, Bits, best.Value.start, best.Value.max)!.Value;
        output.WriteLine($"winner start={best.Value.start} max={best.Value.max} entries={entries.Count}");
        foreach ((int p, uint h, int bits) in entries)
        {
            var r = new Ue5BitReader(Win, Bits) { Position = p };
            r.ReadSerializeInt(best.Value.max); r.ReadSip();
            int payloadStart = r.Position;
            output.WriteLine($"-- h={h} payload={bits} @{payloadStart}");
            // FFMap delta header candidate: [u32 alloc][u64][u32 changed][1b][u32 tail?]
            var h1 = new Ue5BitReader(Win, Bits) { Position = payloadStart };
            uint alloc = h1.ReadUInt32(); ulong mid = h1.ReadUInt64(); uint changed = h1.ReadUInt32();
            output.WriteLine($"   hdr?: alloc={alloc} mid(u64)={mid} changed={changed}  (r70b form alloc/0/changed/1b)");
            output.WriteLine($"   16B: {Hex(Win, payloadStart, 16)}");
            if (bits <= 512) output.WriteLine($"   FULL: {Hex(Win, payloadStart, Math.Min(bits / 8 + 1, 64))}");
        }
        // Handle histogram.
        var hist = new SortedDictionary<uint, int>();
        foreach ((_, uint h, int bits) in entries)
        {
            hist.TryGetValue(h, out int c); hist[h] = c + 1;
            output.WriteLine($"   h={h} totalPayloadBits+{bits}");
        }
    }

    // ============ S3b: content-block walk AFTER the SNA (3861) + per-block changelist ============

    [Fact]
    public void Sweep3b_Blocks_After_Sna()
    {
        foreach (int s in new[] { 3861, 3859, 3863, 3857, 3853 })
        {
            foreach (bool fg in new[] { true, false })
            {
                var (blocks, end) = Walk(Win, Bits, s, fg);
                output.WriteLine($"walk@{s} forceGuid={fg} -> {blocks.Count} blocks to {end}{(end == Bits ? " [FLUSH]" : $" [residual {Bits - end}]")}");
                foreach (var b in blocks.Take(10))
                    output.WriteLine($"   {b.Type} sub={b.SubGuid.ObjectId}|{b.SubGuid.ServerId}|{b.SubGuid.Randomizer} stably={b.StablyNamed} payloadBits={b.PayloadBits} start={b.StartBit} overflow={b.HardOverflow}");
                if (blocks.Count > 0 && end == Bits) break;
            }
        }
        // For a clean flush at 3861: per-block interiors - changelist probe inside each block.
        var (bl, _) = Walk(Win, Bits, 3861, true);
        foreach (var b in bl)
        {
            int payloadStart = 3861;   // approximate: recompute by walking StartBit chain
            output.WriteLine($"-- block {b.Type} start={b.StartBit} payloadBits={b.PayloadBits}");
            // changelist inside the block payload (first 2048 bits of it) with several maxes:
            int pStart = b.StartBit;   // header bits before payload; probe from a few offsets
            foreach (uint max in new uint[] { 8, 13, 16, 32, 64, 128, 256, 512, 1024 })
            {
                for (int st = pStart; st <= pStart + 96; st++)
                {
                    var w = Changelist(Win, Bits, st, max);
                    if (w is not null && w.Value.entries.Count >= 2 && w.Value.terminated && w.Value.end >= Bits - 16)
                        output.WriteLine($"   CL? start={st} max={max} entries={w.Value.entries.Count} end={w.Value.end}");
                }
            }
        }
    }

    // ============ S5: block-interior changelist discovery ============

    [Fact]
    public void Sweep5_Block_Changelist_Discovery()
    {
        // The single ActorRootRepLayout: payload starts after its header.
        var w = new Ue5BitReader(Win, Bits);
        w.SetBunchEnd(Bits);
        w.Position = 3861;
        var blk = ContentBlockReader.ReadBlock(ref w, capturePayload: false, forceUnconditionalGuid: true);
        if (blk is null) { output.WriteLine("no block?"); return; }
        int payloadStart = w.Position - blk.Value.PayloadBits;
        output.WriteLine($"block {blk.Value.Type} start={blk.Value.StartBit} headerBits={payloadStart - blk.Value.StartBit} payload=[{payloadStart}..{payloadStart + blk.Value.PayloadBits})");
        foreach (uint max in new uint[] { 2, 3, 4, 6, 8, 10, 12, 13, 14, 16, 20, 24, 32, 48, 64, 96, 128, 192, 256, 384, 512, 768, 1024 })
        {
            var r = new Ue5BitReader(Win, Bits) { Position = payloadStart };
            r.SetBunchEnd(Bits);
            var ents = new List<(uint, int)>();
            bool ok = true, terminated = false;
            while (r.Position < payloadStart + blk.Value.PayloadBits)
            {
                uint h = r.ReadSerializeInt(max);
                if (r.Overflowed) { ok = false; break; }
                if (h >= max) { terminated = true; break; }
                ulong? sip = r.ReadSip();
                if (sip is null || sip.Value > (ulong)r.RemainingBunchBits) { ok = false; break; }
                ents.Add((h, (int)sip.Value));
                r.ReadBits((int)sip.Value);
                if (ents.Count > 64) break;
            }
            int endPos = r.Position;
            if (ok && (terminated || endPos >= payloadStart + blk.Value.PayloadBits - 8) && ents.Count >= 1)
                output.WriteLine($"  CL max={max}: {ents.Count} entries terminated={terminated} end={endPos} (payloadEnd={payloadStart + blk.Value.PayloadBits}) first6: {string.Join(",", ents.Take(6).Select(e => $"h{e.Item1}/{e.Item2}b"))}");
        }
        // For the best max, dump entry payloads' delta headers (alloc/0/changed candidates).
        output.WriteLine("---- payload head 64B: " + Hex(Win, payloadStart, 64));
        output.WriteLine("---- tail 32B: " + Hex(Win, Bits - 256, 32));
    }

    // ============================ S4: guid + text census ============================

    [Fact]
    public void Sweep4_Guid_And_Ascii()
    {
        var objs = new SortedDictionary<ulong, int>();
        int total4608 = 0;
        for (int i = 0; i + 128 <= Bits; i++)
        {
            var r = new Ue5BitReader(Win, Bits) { Position = i };
            ulong obj = r.ReadUInt32() | ((ulong)r.ReadUInt32() << 32);
            uint srv = r.ReadUInt32();
            if (srv != 60) continue;
            uint rnd = r.ReadUInt32();
            if (obj == 0 || obj > 0x7FFFFFFFFFFFFFFF) continue;
            objs.TryGetValue(obj, out int c); objs[obj] = c + 1;
            if (obj == 4608 && rnd == 1860730596) total4608++;
        }
        output.WriteLine($"srv=60 triples: distinct objs={objs.Count}, 4608|60|1860730596 x{total4608}");
        foreach ((ulong o, int c) in objs.OrderByDescending(kv => kv.Value).Take(40))
            output.WriteLine($"  obj={o} (0x{o:X}) x{c}" + (o >= 0x01000000 ? " [session-family]" : ""));

        output.WriteLine("==== ASCII runs >= 8");
        DumpAsciiRuns(Win, Bits, 8);
        output.WriteLine("==== shift-1 runs >= 6 (head 40,000 bits)");
        var found = new List<string>();
        for (int i = 0; i + 48 <= Math.Min(Bits, 40_000); i++)
        {
            var rr = new Ue5BitReader(Win, Bits) { Position = i };
            int n = 0; var sb = new System.Text.StringBuilder();
            while (i + (n + 1) * 8 <= Bits)
            {
                byte b = rr.ReadUInt8();
                char ch = (char)(b >> 1);
                if (ch is < (char)0x20 or > (char)0x7E) break;
                sb.Append(ch); n++;
            }
            if (n >= 6) found.Add($"shift1@{i}:{sb}");
        }
        foreach (string f in found.Take(40)) output.WriteLine("  " + f);
        output.WriteLine($"(shift1 total {found.Count})");
    }

    // ============================ helpers ============================

    private void DumpBits(byte[] buf, string label, int start, int bytes)
        => output.WriteLine(label + " " + Hex(buf, start, bytes));

    /// <summary>The verified recursive export form (GameStateCh6WindowTests.ReadExportEntry):
    /// [GUID 128b][flags][if path: outer chain, path FString][if ck: u32].</summary>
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
            output.WriteLine($"exports{where}: repLayout={repLayout} count={count}");
            for (uint i = 0; i < count; i++)
            {
                int entryStart = r.Position;
                var e = ReadExportEntry(ref r, 0);
                output.WriteLine($"  entry[{i}] @bit{entryStart} ({r.Position - entryStart}b) {DescribeChain(e)}");
            }
            return r.Position;
        }
        catch (Exception e)
        {
            output.WriteLine($"  exports{where}: parse fail: {e.GetType().Name}: {e.Message}");
            return null;
        }
    }

    private static ExportEntryLite ReadExportEntry(ref Ue5BitReader r, int depth)
    {
        var guid = IntrepidNetGuid.Read(ref r);
        var e = new ExportEntryLite { Guid = guid };
        if (guid.ObjectId == 0 || depth > 16) return e;
        byte flags = r.ReadUInt8();
        e.HasPath = (flags & 0x01) != 0;
        e.NoLoad = (flags & 0x02) != 0;
        e.HasChecksum = (flags & 0x04) != 0;
        if (!e.HasPath) return e;
        e.Outer = ReadExportEntry(ref r, depth + 1);
        e.Path = r.ReadFString();
        if (e.HasChecksum) e.Checksum = r.ReadUInt32();
        return e;
    }

    private sealed class ExportEntryLite
    {
        public FIntrepidNetworkGUID Guid; public bool HasPath, NoLoad, HasChecksum; public uint Checksum;
        public string? Path; public ExportEntryLite? Outer;
    }

    private static string DescribeChain(ExportEntryLite e)
    {
        if (e.Guid.ObjectId == 0) return "NULL";
        string self = $"guid=[{e.Guid.ObjectId}|{e.Guid.ServerId}|{e.Guid.Randomizer}] path={e.HasPath} noLoad={e.NoLoad} ck={e.HasChecksum}";
        if (!e.HasPath) return self + " (no path)";
        string outer = e.Outer is null ? "outer=<absent!>" : "outer<-" + DescribeChain(e.Outer);
        return $"{self} \"{e.Path}\"" + (e.HasChecksum ? $" ck=0x{e.Checksum:X}" : "") + " " + outer;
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
        for (int j = 0; j * 8 + 8 <= bits;)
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
        foreach (string run in runs.Take(80)) output.WriteLine("  " + run);
    }
}
