// P6-c sweep 1 (scratch): the ch19 972-983 COMPONENT WINDOW - the last remaining tail capture
// (82,444b content / 78,235b processed). Structure known: 972 = the 4,209-bit GUIDExport pInit (25
// re-registration entries + the ResourceStorageComponent class path) then the content stream.
// This probe: (1) walk the CONTENT after the export section with the production ContentBlockReader -
// the block inventory (type / SubGuid component / payload bits); (2) for each ActorRoot* block,
// tile its payload as changelist records [SerializeInt(h, max)][SIP(len)][value...] deriving the
// handle-space max by uniqueness (the T16 method) - the per-component property-change inventory
// (the Ability ~13.9k + Stats ~57.5k + the 983 AppearanceIDs equip delta). Scratch: prints.
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

public class TmpP6cComponentSweep(ITestOutputHelper output)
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

    // The component family + a few known statics for labeling.
    private static string Label(ulong obj) => obj switch
    {
        10341538 => "PAWN", 10341540 => "BaseCharacterInfo", 10341542 => "CombatInfo",
        10341544 => "OwnerInfo", 10341546 => "Backpack", 10341548 => "Equipment",
        10341550 => "QuestStorage", 10341552 => "RewardStorage", 10341554 => "Appearance",
        10341556 => "ResourceStorage", 10341560 => "Alignment", 10341564 => "Ability",
        10341566 => "Stats", 0x9AA9372C55719A2DUL => "ResourceStorageComponent(class-mint)",
        _ => obj >= 0x01000000 && obj <= 0x02000000 ? "[session]" : "",
    };

    [Fact]
    public void Block_Inventory()
    {
        byte[] buf = MergeTail(13, 12);                     // probe frags 13..24 = chSeq 972..983
        int bits = 82444;
        var w = new Ue5BitReader(buf, bits);
        w.SetBunchEnd(bits);

        // The pInit export section at 0 (4,209 bits per the r75 decode) - skip via the known end,
        // then walk the content blocks.
        w.Position = 4209;
        int count = 0;
        output.WriteLine("==== 972-983 block inventory (content after the 4,209b export pInit) ====");
        while (w.Position < bits && count < 40)
        {
            int from = w.Position;
            ContentBlockReader.ContentBlock? blk;
            try
            {
                blk = ContentBlockReader.ReadBlock(ref w, capturePayload: false, forceUnconditionalGuid: true);
            }
            catch (System.Exception e)
            {
                output.WriteLine($"  [{count}] @{from} WALK-FAIL {e.GetType().Name}");
                break;
            }
            if (blk is null) { output.WriteLine($"  [{count}] @{from} null end"); break; }
            count++;
            output.WriteLine($"  [{count - 1}] {blk.Value.Type} sub={blk.Value.SubGuid.ObjectId}|{blk.Value.SubGuid.ServerId} "
                + $"({Label(blk.Value.SubGuid.ObjectId)}) stably={blk.Value.StablyNamed} "
                + $"payload={blk.Value.PayloadBits}b @{blk.Value.StartBit}{(blk.Value.HardOverflow ? " OVERFLOW" : "")}");
            if (blk.Value.HardOverflow || w.Position <= from) break;
        }
        output.WriteLine($"  => {count} blocks, consumed to {w.Position}/{bits}");
    }

    [Fact]
    public void Changelist_Tiles_Per_Block()
    {
        // For every block payload, try to tile it as changelist property records
        // [SerializeInt(h,max)][SIP(len)][len bits value]... for a UNIQUE max; print the (h,len)
        // sequence. The property-space max per component is what T16 pinned for the PC (1040).
        byte[] buf = MergeTail(13, 12);
        int bits = 82444;
        var w = new Ue5BitReader(buf, bits);
        w.SetBunchEnd(bits);
        w.Position = 4209;
        var blocks = new List<(ContentBlockReader.ContentBlock blk, int payloadStart)>();
        while (w.Position < bits && blocks.Count < 40)
        {
            int from = w.Position;
            ContentBlockReader.ContentBlock? blk;
            try { blk = ContentBlockReader.ReadBlock(ref w, capturePayload: true, forceUnconditionalGuid: true); }
            catch { break; }
            if (blk is null) break;
            if (blk.Value.PayloadBits > 32 && !blk.Value.HardOverflow)
            {
                // ReadBlock(capturePayload) consumed the block; find its payload start = StartBit + header
                blocks.Add((blk.Value, 0));                  // we re-derive from StartBit below
            }
            if (w.Position <= from) break;
        }
        output.WriteLine($"==== changelist tiling for {blocks.Count} payload-bearing blocks ====");
        foreach ((var blk, _) in blocks)
        {
            // payload start = block start + 26-bit-classic header: recompute by reading the header again
            var h = new Ue5BitReader(buf, bits) { Position = blk.StartBit };
            h.SetBunchEnd(bits);
            ContentBlockReader.ReadBlock(ref h, capturePayload: false, forceUnconditionalGuid: true);
            int pStart = h.Position;
            int pLen = blk.PayloadBits;

            int? bestMax = null; int bestRecords = 0; int ambiguity = 0;
            for (uint max = 4; max <= 4096; max++)
            {
                var r = new Ue5BitReader(buf, bits) { Position = pStart };
                r.SetBunchEnd(pStart + pLen);
                int records = 0; bool ok = true;
                try
                {
                    while (r.Position < pStart + pLen && records < 200)
                    {
                        uint hv = r.ReadSerializeInt(max);
                        if (hv >= max) { ok = false; break; }              // out-of-space handle
                        ulong len = r.ReadSip() ?? 0xFFFF_FFFF;
                        if (r.Position + (long)len > pStart + pLen) { ok = false; break; }
                        r.Position += (int)len;
                        records++;
                    }
                }
                catch { ok = false; }
                if (ok && r.RemainingBunchBits == 0 && records > 0)
                {
                    if (bestMax is null) { bestMax = (int)max; bestRecords = records; }
                    else ambiguity++;
                }
            }
            if (bestMax is null) { output.WriteLine($"  {blk.Type} {Label(blk.SubGuid.ObjectId)} payload={pLen}b: NO tiling max"); continue; }
            // dump the records at bestMax
            var rr = new Ue5BitReader(buf, bits) { Position = pStart };
            rr.SetBunchEnd(pStart + pLen);
            var sb = new System.Text.StringBuilder();
            int rc = 0;
            try
            {
                while (rr.Position < pStart + pLen && rc < 200)
                {
                    uint hv = rr.ReadSerializeInt((uint)bestMax);
                    ulong len = rr.ReadSip() ?? 0xFFFF_FFFF;
                    sb.Append($"[{hv}:{len}]");
                    rr.Position += (int)len;
                    rc++;
                }
            }
            catch { sb.Append("(tail-fail)"); }
            output.WriteLine($"  {blk.Type} {Label(blk.SubGuid.ObjectId)} payload={pLen}b: max={bestMax} records={rc}"
                + (ambiguity > 0 ? $" ({ambiguity} other maxes tile)" : " (unique)") + $" {sb}");
        }
    }
}
