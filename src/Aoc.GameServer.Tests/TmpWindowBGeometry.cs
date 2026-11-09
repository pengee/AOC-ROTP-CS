using System.Text;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

// G4 (2026-11-08): the ch3 WINDOW B geometry for the generative rebuild - SOLVED this unit.
// Merged stream = fragments 993..996 bit-contiguous (1449+7616+7616+6590 = 23271 bits; 993
// is the pInit carrying the INLINE export SECTION at the stream head). RESOLVED topology
// (ANSI export paths, NOT FName-indexed here; forceGuid walk = the true one, exactly 3
// blocks to 23271): [exports 0..1449][ActorRootRepLayout PC root 1449..3001][DynamicSubObject
// XPTracker=10341578 (ULevelingComponent instance) 3001..11199, payload 3148..11199 = the
// DESIGN-MAP CHAIN 8751..11199 flush at the payload end][DynamicSubObject
// QuestConsumerComponent=10341534 11199..23271]. KEY FIX: the chain's 16th entry is KEY-ONLY
// (the "41366136" value = 10341534<<2 = the next block's header bits, swallowed pre-region-law).
// XPTracker payload head = the [0][SIP ord]... walk-chain prelude (r47 grammar) whose map-node
// ordinal + FFMap initial-write form = the remaining live-probe blocker. Scratch - one-shot.
public class TmpWindowBGeometry(ITestOutputHelper output)
{
    private const int ChainStart = 8751;
    private const int ChainEnd = 11199;   // the XPTracker payload's flush end (NOT 11231)

    [Fact]
    public void Decode()
    {
        var sb = new StringBuilder();
        byte[] win = LoadWindowB(out int bits);
        Assert.Equal(23271, bits);

        // (1) the export section at the stream head (the inverse of WriteExportSection).
        int exportsEnd = -1;
        try
        {
            exportsEnd = ParseExports(sb, win, bits);
            sb.AppendLine($"exports end bit: {exportsEnd}");
        }
        catch (Exception ex)
        {
            sb.AppendLine($"EXPORT PARSE DIED: {ex.Message}");
        }

        // (2) block walk from the exports' end, both guid modes; plus a max-survival start
        // scan (0..900) as the geometry arbiter if the manual parse disagrees.
        if (exportsEnd >= 0)
        {
            foreach (bool forceGuid in new[] { false, true })
            {
                Walk(sb, forceGuid ? "WALK forceGuid" : "WALK sip", win, bits, exportsEnd, forceGuid);
            }
        }
        foreach (bool forceGuid in new[] { false, true })
        {
            int bestS = -1, bestEnd = -1;
            for (int s = 0; s < 1449; s++)   // the pInit fragment's full width bounds the block-stream start
            {
                int e = WalkToEnd(win, bits, s, forceGuid);
                if (e > bestEnd) { bestEnd = e; bestS = s; }
            }
            sb.AppendLine($"max-survival start ({(forceGuid ? "forceGuid" : "sip")}): {bestS} (walks to {bestEnd})");
            if (bestS >= 0 && bestS != exportsEnd) { Walk(sb, $"SCAN-WALK {(forceGuid ? "forceGuid" : "sip")}", win, bits, bestS, forceGuid); }
        }

        // (3) the boundary verification: the 16th chain entry is KEY-ONLY - its supposed
        // "value" 41366136 @11199 = 10341534 << 2 = the NEXT block's [2 type bits][guid lo30].
        sb.AppendLine("chain-end check: u32 @11199 = " + ReadU32At(win, 11199) + " (10341534*4 = " + (10341534UL * 4) + ")");
        Assert.Equal(10341534UL * 4, ReadU32At(win, 11199));

        // (4) the XPTracker payload interior: property-group walk (r62 grammar) from the
        // payload start (3148) toward the chain at 8751 - the map-node ordinal = the last
        // group handle before the entry chain; plus the raw bits right before 8751.
        sb.AppendLine("==== XPTracker payload head (3148..8751) ====");
        DecodePropertyGroup(sb, win, 3148, 8751);
        sb.AppendLine("raw bits 8600..8751: " + BitString(win, 8600, 8751));
        var ones = new List<int>();
        for (int i = 3157; i < 8751; i++) { var q = new Ue5BitReader(win) { Position = i }; if (q.ReadBit() == 1) { ones.Add(i); } }
        sb.AppendLine($"XPTracker head 1-bits (3157..8750): count={ones.Count}: {string.Join(",", ones.Take(60))}");
        sb.AppendLine($"exact bits 8718..8751 ({8751 - 8718}b): {BitString(win, 8718, 8751)}");
        // The entry-16 boundary law check: ReadChain with the TRUE region end (11199) must
        // return 16 entries ending flush; the old open-ended read fabricated the 32-bit value.
        List<DesignMapEntry> bounded = MapEntryWriter.ReadChain(win, ChainStart, 11199);
        sb.AppendLine($"ReadChain(8751, 11199): {bounded.Count} entries, ends at " +
                      $"{ChainStart + MapEntryWriter.ChainBits(bounded)}; entry16 = {bounded[^1]}");

        // (5) the PC root payload (1467..3001) + the QuestConsumer payload head (11346..).
        sb.AppendLine("==== PC root payload head (1467..3001) ====");
        DecodePropertyGroup(sb, win, 1467, 3001);
        sb.AppendLine("==== QuestConsumer payload head (11346..23271) ====");
        DecodePropertyGroup(sb, win, 11346, 23271);

        output.WriteLine(sb.ToString());
    }

    private static ulong ReadU32At(byte[] buf, int bit)
    {
        var r = new Ue5BitReader(buf) { Position = bit };
        return r.ReadUInt32();
    }

    private static string BitString(byte[] buf, int from, int to)
    {
        var r = new Ue5BitReader(buf);
        var sb = new StringBuilder();
        for (int i = from; i < to; i++) { r.Position = i; sb.Append(r.ReadBit()); }
        return sb.ToString();
    }

    /// <summary>The r62 property-group walk over the ABSOLUTE stream region [from,to):
    /// [1 prefix][SIP handle chain (1-based, 0=end)]; each property's payload is dumped
    /// raw-headed (width unknown until the map chain is reached).</summary>
    private static void DecodePropertyGroup(StringBuilder sb, byte[] win, int from, int to)
    {
        var r = new Ue5BitReader(win, to);
        r.SetBunchEnd(to);
        int p = from;
        int guard = 0;
        while (p < to && guard++ < 60)
        {
            r.Position = p;
            int prefix = r.ReadBit();
            if (prefix == 0)
            {
                sb.AppendLine($"  +{p - from} (@{p}): [0] terminator; next 48b: {BitString(win, p, Math.Min(p + 48, to))}");
                return;
            }
            ulong? handle = r.ReadSip();
            if (handle is null) { sb.AppendLine($"  +{p - from} (@{p}): [1] SIP-null"); return; }
            if (handle.Value == 0)
            {
                sb.AppendLine($"  +{p - from} (@{p}): [1][0] CHAIN END at +{r.Position - from} (@{r.Position}); " +
                              $"next 64b: {BitString(win, r.Position, Math.Min(r.Position + 64, to))}");
                return; // handle chain ends; the per-property value runs follow (widths = schema)
            }
            sb.AppendLine($"  +{p - from} (@{p}): [1] handle={handle.Value}");
            p = r.Position;
        }
    }

    private static byte[] LoadWindowB(out int totalBits)
    {
        PlayerConfigWindowProbe.Fragment[] frags =
            [.. PlayerConfigWindowProbe.Fragments.Where(f => f.ChSeq is >= 993 and <= 996)];
        totalBits = frags.Sum(f => f.ContentBits);
        byte[] buf = new byte[(totalBits + 7) / 8];
        int dst = 0;
        foreach (var f in frags)
        {
            for (int i = 0; i < f.ContentBits; i++)
            {
                if (((f.Content[i >> 3] >> (i & 7)) & 1) != 0)
                {
                    buf[dst >> 3] |= (byte)(1 << (dst & 7));
                }
                dst++;
            }
        }
        return buf;
    }

    /// <summary>Inverse of PackageMapExporter.WriteExportSection: [repbit][u32 count] then per
    /// entry: guid(4xu32); if obj!=0: u8 flags; if hasPath: (outer entry | 128 zero bits) +
    /// FString(ANSI i32 len incl NUL + bytes); if hasChecksum: u32. Reports any entry whose
    /// ANSI form looks instead like an FName index (r56 ch77 law).</summary>
    private static int ParseExports(StringBuilder sb, byte[] win, int bits)
    {
        var r = new Ue5BitReader(win, bits);
        r.SetBunchEnd(bits);
        int repLayout = r.ReadBit();
        uint count = r.ReadUInt32();
        sb.AppendLine($"exports: repLayout={repLayout} count={count} (head u32 read at bit 1)");
        for (int i = 0; i < count; i++)
        {
            ReadEntry(sb, ref r, i, depth: 0);
        }
        return r.Position;
    }

    /// <summary>Exact inverse of PackageMapExporter.WriteExportEntry: guid(4xu32); obj==0 =
    /// terminator with NO further fields; else u8 flags; if hasPath: OUTER ENTRY RECURSIVELY
    /// then ANSI FString (i32 save_num incl NUL); if hasChecksum: u32.</summary>
    private static void ReadEntry(StringBuilder sb, ref Ue5BitReader r, int idx, int depth)
    {
        int at = r.Position;
        ulong objLo = r.ReadUInt32(), objHi = r.ReadUInt32(), srv = r.ReadUInt32(), rnd = r.ReadUInt32();
        ulong obj = objLo | (objHi << 32);
        string pad = new string(' ', depth * 4);
        if (obj == 0)
        {
            sb.AppendLine($"  {pad}[{idx}] @{at}: NULL terminator");
            return;
        }
        byte flags = r.ReadUInt8();
        var line = new StringBuilder($"  {pad}[{idx}] @{at}: guid 0x{obj:X}|{srv}|0x{rnd:X} flags=0x{flags:X2}");
        if ((flags & 0x01) != 0)
        {
            // outer sub-entry first (recursion; a zero guid = the explicit null terminator)
            int mark = r.Position;
            ulong oLo = r.ReadUInt32(), oHi = r.ReadUInt32();
            r.Position = mark;
            if ((oLo | oHi) == 0)
            {
                r.Position = mark + 128;
                line.Append(" outer=NULL");
            }
            else
            {
                line.Append(" outer=[");
                ReadEntry(sb, ref r, idx, depth + 1);
                line.Append("]");
            }
            int atLen = r.Position;
            int saveNum = (int)r.ReadUInt32();
            if (saveNum is > 0 and < 256)
            {
                var chars = new char[saveNum];
                for (int q = 0; q < saveNum; q++) { chars[q] = (char)r.ReadUInt8(); }
                line.Append($" path=\"{new string(chars, 0, saveNum - 1)}\"");
            }
            else
            {
                r.Position = atLen;
                var head = new StringBuilder();
                for (int q = 0; q < 8; q++) { head.Append($" {r.ReadUInt8():X2}"); }
                line.Append($" PATH-NOT-ANSI saveNum={saveNum} raw:{head}");
                throw new InvalidOperationException("export path not ANSI - r56 FName-indexed form?");
            }
            if ((flags & 0x04) != 0)
            {
                line.Append($" chk=0x{r.ReadUInt32():X}");
            }
        }
        line.Append($" -> ends @{r.Position}");
        sb.AppendLine(line.ToString());
    }

    private static void Walk(StringBuilder sb, string label, byte[] win, int bits, int start, bool forceGuid)
    {
        sb.AppendLine($"==== {label} from {start} ====");
        var w = new Ue5BitReader(win, bits);
        w.SetBunchEnd(bits);
        w.Position = start;
        int idx = 0;
        while (w.Position < bits)
        {
            int from = w.Position;
            ContentBlockReader.ContentBlock? blk;
            try
            {
                blk = ContentBlockReader.ReadBlock(ref w, capturePayload: true, forceUnconditionalGuid: forceGuid);
            }
            catch (Exception ex)
            {
                sb.AppendLine($"[{idx}] @{from} THROW {ex.GetType().Name}: {ex.Message}");
                break;
            }
            if (blk is null) { sb.AppendLine($"[{idx}] @{from} null"); break; }
            var b = blk.Value;
            var d = new StringBuilder($"[{idx}] @{from}..{w.Position} ({b.ConsumedBits}b) type={b.Type}");
            if (b.SubGuid.ObjectId != 0 || b.SubGuid.ServerId != 0) d.Append($" sub={b.SubGuid.ObjectId}|{b.SubGuid.ServerId}|0x{b.SubGuid.Randomizer:X}");
            if (b.ClassGuid.ObjectId != 0) d.Append($" class=0x{b.ClassGuid.ObjectId:X}");
            if (b.OuterGuid.ObjectId != 0) d.Append($" outer={b.OuterGuid.ObjectId}|{b.OuterGuid.ServerId}");
            if (b.PayloadBits > 0) d.Append($" payload={b.PayloadBits}b @{w.Position - b.PayloadBits}");
            if (w.Position - b.PayloadBits <= ChainStart && w.Position >= ChainEnd)
            {
                d.Append("  <<< HOSTS the design-map chain");
            }
            sb.AppendLine(d.ToString());
            if (blk.Value.HardOverflow) { sb.AppendLine("  HARD OVERFLOW"); break; }
            if (w.Position <= from) { sb.AppendLine("no progress - stop"); break; }
            idx++;
        }
        sb.AppendLine($"end at {w.Position}/{bits} (clean={w.Position == bits})");
    }

    /// <summary>Walk blocks from start; return the end bit when the walk is clean to the
    /// stream end, else the furthest clean position (so a partial survivor still beats -1).</summary>
    private static int WalkToEnd(byte[] content, int bits, int start, bool forceGuid)
    {
        var w = new Ue5BitReader(content, bits);
        w.SetBunchEnd(bits);
        w.Position = start;
        int blocks = 0;
        while (w.Position < bits)
        {
            int from = w.Position;
            try
            {
                var blk = ContentBlockReader.ReadBlock(ref w, capturePayload: false, forceUnconditionalGuid: forceGuid);
                if (blk is null || blk.Value.HardOverflow) { break; }
                if (w.Position <= from) { break; }
                blocks++;
            }
            catch { break; }
        }
        return blocks >= 1 && w.Position == bits ? bits : blocks >= 1 ? w.Position : -1;
    }
}
