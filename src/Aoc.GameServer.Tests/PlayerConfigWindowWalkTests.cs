using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

/// <summary>
/// G4 (2026-11-08): the ch3 CONFIG-WINDOW walk regression - the two genuine windows
/// (PlayerConfigWindowProbe) reassembled bit-contiguous, their pInit inline export section
/// parsed, and the content-block stream walked EXACTLY to the last bit with the production
/// <see cref="ContentBlockReader"/>. This is the window-level oracle for the generative
/// rebuild (plan G4 item 1): if a re-emission walks to a different end/shape, the framing is
/// wrong. Window A (960-964) = the quest/objectives; window B (993-996) = the progression
/// (the design-map chain host). The export table paths here are ANSI (unlike the ch77
/// FNAME-indexed law); the walk is the forceGuid (raw-128 sub-guid) form the client uses.
/// </summary>
public class PlayerConfigWindowWalkTests(ITestOutputHelper output)
{
    [Fact]
    public void WindowB_DesignMapStream_WalksExact_AndHostsTheChainFlushAtThePayloadEnd()
    {
        byte[] win = MergeFragments(out int bits, 993, 996);
        Assert.Equal(23271, bits);   // 1449 + 7616 + 7616 + 6590

        int exportsEnd = ParseExportSection(win, bits);
        Assert.Equal(1449, exportsEnd);   // 3 entries: CollisionCylinder/XPTracker/QuestConsumerComponent

        // The forceGuid walk = the true 3-block topology, exact to 23271.
        (List<ContentBlockReader.ContentBlock> blocks, int end) = Walk(win, bits, exportsEnd, forceGuid: true);
        Assert.Equal(3, blocks.Count);
        Assert.Equal(bits, end);

        // Block 1 = the XPTracker (ULevelingComponent) dynamic sub-object carrying the maps.
        // Its payload runs to block 2's start bit (the walk chains the three exactly).
        ContentBlockReader.ContentBlock xpTracker = blocks[1];
        Assert.Equal(10341578UL, xpTracker.SubGuid.ObjectId);
        int payloadEnd = blocks[1].StartBit + blocks[1].ConsumedBits;   // == blocks[2].StartBit
        Assert.Equal(blocks[2].StartBit, payloadEnd);
        Assert.Equal(11199, payloadEnd);
        int payloadStart = payloadEnd - xpTracker.PayloadBits;
        Assert.Equal(3148, payloadStart);
        Assert.Equal(8051, xpTracker.PayloadBits);

        // The 16-entry chain (6 A + 5 B32 + 5 key-only) terminates FLUSH with the payload.
        List<DesignMapEntry> chain = MapEntryWriter.ReadChain(win, 8751, payloadEnd);
        Assert.Equal(16, chain.Count);
        Assert.Equal(payloadEnd, 8751 + MapEntryWriter.ChainBits(chain));
        output.WriteLine($"window B: exports {exportsEnd}, blocks {blocks.Count}, " +
                         $"chain {chain.Count} entries flush at {payloadEnd} (payload {payloadStart}..{payloadEnd})");
    }

    [Fact]
    public void WindowB_SipGuidMode_StillConsumesTheWholeWindow()
    {
        // The oracle-comparison mode (SIP-peek/rewind) also consumes the window to the last
        // bit (the sub-objects self-realign on their payload SIPs) - a different, larger block
        // count but the SAME end. Guards the walk against a mid-window desync regression.
        byte[] win = MergeFragments(out int bits, 993, 996);
        int exportsEnd = ParseExportSection(win, bits);
        (List<ContentBlockReader.ContentBlock> blocks, int end) = Walk(win, bits, exportsEnd, forceGuid: false);
        Assert.NotEmpty(blocks);
        Assert.Equal(bits, end);
        // The sip mode's garbage-lead blocks may hard-overflow ONLY as the final snapped
        // block (the Stage-2.5 snap law); an overflow before the last block = a real desync.
        Assert.False(blocks.Take(blocks.Count - 1).Any(b => b.HardOverflow));
    }

    [Fact]
    public void WindowA_QuestStream_WalksExact()
    {
        byte[] win = MergeFragments(out int bits, 960, 964);
        Assert.Equal(26842, bits);   // 1009 + 7616*3 + 2985
        int exportsEnd = ParseExportSection(win, bits);
        Assert.Equal(1009, exportsEnd);   // 2 pInit export entries
        (List<ContentBlockReader.ContentBlock> blocks, int end) = Walk(win, bits, exportsEnd, forceGuid: true);
        Assert.Equal(3, blocks.Count);
        Assert.Equal(bits, end);
        Assert.Equal(ContentBlockReader.BlockType.ActorRootRepLayout, blocks[0].Type);   // PC root
        // Block 1 = the QuestConsumerComponent (sub 10341534 - the SAME object window B registers
        // in its pInit) carrying the 24,361-bit objective array; block 2 = the 10341536 stable.
        Assert.Equal(ContentBlockReader.BlockType.DynamicSubObject, blocks[1].Type);
        Assert.Equal(10341534UL, blocks[1].SubGuid.ObjectId);
        Assert.Equal(24361, blocks[1].PayloadBits);
        Assert.Equal(ContentBlockReader.BlockType.StablyNamedSubObject, blocks[2].Type);
        Assert.Equal(10341536UL, blocks[2].SubGuid.ObjectId);
        Assert.False(blocks.Take(blocks.Count - 1).Any(b => b.HardOverflow));
        output.WriteLine($"window A: exports {exportsEnd}, blocks {blocks.Count} " +
                         $"(PC root + QuestConsumer 10341534 obj-array + 10341536), exact to {bits}");
    }

    /// <summary>Merge the probe fragments whose ChSeq is in [lo,hi], bit-contiguous over each
    /// fragment's ContentBits (the probe-extraction byte-pad law).</summary>
    private static byte[] MergeFragments(out int totalBits, int lo, int hi)
    {
        PlayerConfigWindowProbe.Fragment[] frags =
            [.. PlayerConfigWindowProbe.Fragments.Where(f => f.ChSeq >= lo && f.ChSeq <= hi)];
        Assert.NotEmpty(frags);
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

    /// <summary>The inverse of PackageMapExporter.WriteExportSection; returns the end bit
    /// (the content-block stream start). Asserts the ANSI path form (r56 FNAME-index law is
    /// ch77-specific, not the ch3 config windows).</summary>
    private static int ParseExportSection(byte[] win, int bits)
    {
        var r = new Ue5BitReader(win, bits);
        r.SetBunchEnd(bits);
        int repLayout = r.ReadBit();
        uint count = r.ReadUInt32();
        Assert.Equal(0, repLayout);
        for (int i = 0; i < count; i++)
        {
            ReadExportEntry(ref r);
        }
        return r.Position;
    }

    private static void ReadExportEntry(ref Ue5BitReader r)
    {
        ulong oLo = r.ReadUInt32(), oHi = r.ReadUInt32(), srv = r.ReadUInt32(), rnd = r.ReadUInt32();
        ulong obj = oLo | (oHi << 32);
        if (obj == 0) { return; }
        byte flags = r.ReadUInt8();
        if ((flags & 0x01) == 0) { return; }
        // outer sub-entry (zero guid = null terminator)
        int mark = r.Position;
        ulong ooLo = r.ReadUInt32(), ooHi = r.ReadUInt32();
        r.Position = mark;
        if ((ooLo | ooHi) == 0)
        {
            r.Position = mark + 128;
        }
        else
        {
            ReadExportEntry(ref r);
        }
        int saveNum = (int)r.ReadUInt32();
        Assert.True(saveNum is > 0 and < 256, $"export path not ANSI (saveNum={saveNum})");
        r.ReadBits(saveNum * 8);
        if ((flags & 0x04) != 0) { r.ReadUInt32(); }
    }

    /// <summary>Walk the content-block stream from <paramref name="start"/>; returns the
    /// blocks AND the reader's final cursor (the authoritative consumed-end - a hard-overflow
    /// block's StartBit+ConsumedBits is the PRE-snap position, so callers must assert the end
    /// against this, not a reconstruction). Breaks on a null block, no-progress, or the
    /// Stage-2.5 overflow snap.</summary>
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
