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

    /// <summary>
    /// v55 CAPTURE VERDICT (2026-11-09, round 69): the client's RepLayout builder node for the
    /// XPTracker (ULevelingComponent) == the wire head pointer of its block, and it assigned its
    /// FIVE Net properties (exactly the five *FastMap members, SDK declaration order) handles
    /// 2..6: Experience=2, SkillPoint=3, ExperienceDebt=4, LevelingCertifications=5,
    /// <b>SkillTreePurchases=6</b>. The block payload is the PostV3PropertyStream grammar
    /// ([SerializeInt(handle,bound)][SIP(payloadBits)][payload], NO terminator - the stream ends
    /// flush at the block payload end; bound 13 reproduces every captured width: 2->4b,3->4b,
    /// 4->4b,5->3b,6->3b). The map delta payload header =
    /// [u32 AllocCount][u64 0][u32 NumChanged][1b][u32].
    /// </summary>
    [Fact]
    public void WindowB_XpTrackerStream_V55OrdinalsGrammar_WalksFlushToChain()
    {
        byte[] win = MergeFragments(out int bits, 993, 996);
        int exportsEnd = ParseExportSection(win, bits);
        (List<ContentBlockReader.ContentBlock> blocks, int end) = Walk(win, bits, exportsEnd, forceGuid: true);
        Assert.Equal(bits, end);
        ContentBlockReader.ContentBlock xp = blocks[1];
        Assert.Equal(10341578UL, xp.SubGuid.ObjectId);
        int payloadEnd = blocks[2].StartBit;
        int payloadStart = payloadEnd - xp.PayloadBits;   // 3148

        var r = new Ue5BitReader(win, bits);
        r.SetBunchEnd(bits);
        r.Position = payloadStart;
        (uint Handle, uint Bits)[] expected = [(2, 129), (5, 5255), (6, 2609)];
        foreach ((uint h, uint p) in expected)
        {
            uint gotHandle = r.ReadSerializeInt(13);
            ulong gotBits = r.ReadSip()!.Value;
            Assert.Equal(h, gotHandle);
            Assert.Equal(p, gotBits);
            r.ReadBits((int)p);
        }
        Assert.Equal(payloadEnd, r.Position);   // 11199 - flush, no terminator entry

        // The SkillTreePurchases (h6) delta header: [u32 alloc=25][u64 0][u32 changed=12][1b=0][u32=1]
        // lands the cursor exactly on the named 16-entry chain, which flushes to the payload end.
        int h6Start = (int)(payloadEnd - 2609);           // 8590
        var m = new Ue5BitReader(win, bits) { Position = h6Start };
        Assert.Equal(25UL, m.ReadUInt32());
        Assert.Equal(0UL, m.ReadUInt64());
        Assert.Equal(12UL, m.ReadUInt32());
        Assert.Equal(0, m.ReadBit());
        Assert.Equal(1UL, m.ReadUInt32());
        Assert.Equal(8751, m.Position);
        List<DesignMapEntry> chain = MapEntryWriter.ReadChain(win, 8751, payloadEnd);
        Assert.Equal(16, chain.Count);
        Assert.Equal(payloadEnd, 8751 + MapEntryWriter.ChainBits(chain));
        output.WriteLine($"XPTracker stream: entries 2/5/6 flush {payloadStart}..{payloadEnd}; " +
                         $"h6 header 25/0/12/0/1 lands chain@8751 ({chain.Count} entries flush)");
    }

    /// <summary>The companion v55 verdict for the QuestConsumerComponent (builder node == wire
    /// head, 7 replicated handles 2..8): window A payload = [h2:5643][h3:11905][h4:6753] flush;
    /// window B carries only [h3:11905] for the SAME object. h3 = the objective array.</summary>
    [Fact]
    public void WindowA_B_QuestConsumerStream_V55Ordinals_WalkFlush()
    {
        byte[] winA = MergeFragments(out int bitsA, 960, 964);
        int exportsA = ParseExportSection(winA, bitsA);
        (List<ContentBlockReader.ContentBlock> blocksA, int endA) = Walk(winA, bitsA, exportsA, forceGuid: true);
        Assert.Equal(bitsA, endA);
        Assert.Equal(10341534UL, blocksA[1].SubGuid.ObjectId);
        Assert.Equal(24361, blocksA[1].PayloadBits);
        int qaEnd = blocksA[2].StartBit;
        int qaStart = qaEnd - 24361;
        var r = new Ue5BitReader(winA, bitsA);
        r.SetBunchEnd(bitsA);
        r.Position = qaStart;
        (uint, uint)[] expectedA = [(2, 5643), (3, 11905), (4, 6753)];
        foreach ((uint h, uint p) in expectedA)
        {
            Assert.Equal(h, r.ReadSerializeInt(13));
            Assert.Equal(p, r.ReadSip()!.Value);
            r.ReadBits((int)p);
        }
        Assert.Equal(qaEnd, r.Position);

        byte[] winB = MergeFragments(out int bitsB, 993, 996);
        int exportsB = ParseExportSection(winB, bitsB);
        (List<ContentBlockReader.ContentBlock> blocksB, int endB) = Walk(winB, bitsB, exportsB, forceGuid: true);
        Assert.Equal(bitsB, endB);
        Assert.Equal(10341534UL, blocksB[2].SubGuid.ObjectId);
        Assert.Equal(11925, blocksB[2].PayloadBits);
        var rb = new Ue5BitReader(winB, bitsB);
        rb.SetBunchEnd(bitsB);
        rb.Position = bitsB - 11925;
        Assert.Equal(3u, rb.ReadSerializeInt(13));
        Assert.Equal(11905UL, rb.ReadSip()!.Value);
        rb.ReadBits(11905);
        Assert.Equal(bitsB, rb.Position);
        output.WriteLine($"QuestConsumer: A=[2:5643][3:11905][4:6753] flush; B=[3:11905] flush");
    }

    /// <summary>
    /// r70 INTEGRATION ARBITRATION (gate AOC_WINDOW_B_GENERATIVE path): the PlayerConfigEmitter
    /// window-B swap must (a) keep the captured head (pInit exports + PC root) and the captured
    /// QuestConsumer tail BIT-EXACT, (b) splice the generative XPTracker block in place of the
    /// captured 8,198b one, and (c) walk through the PRODUCTION readers to the last bit with the
    /// generative block parsing as [Dynamic][guid 10341578][stably][payload 2,628 = 3+16+2,609]
    /// carrying the single ord-6 flush entry + the 25/0/12/0/1 delta header + the 16-row chain.
    /// (Guid/name remaps are identity here — this isolates the swap+re-fragment geometry.)
    /// </summary>
    [Fact]
    public void WindowB_GenerativeXpTrackerSwap_WalksWithGenerativeBlock_HeadTailBitExact()
    {
        var (frags, genBits) = PlayerConfigEmitter.ReplaceWindowBWithGenerativeBlock(PlayerConfigWindowProbe.Fragments);
        Assert.Equal(PlayerConfigWindowProbe.Fragments.Length, frags.Length);
        Assert.Equal(2775, genBits.Sum());
        Assert.Equal(2775, genBits[6]);   // all generative bits land in the second window-B fragment
        for (int i = 0; i < 9; i++) if (i != 6) { Assert.Equal(0, genBits[i]); }

        byte[] nw = MergeMany(frags.Skip(5), out int nwBits);
        byte[] cap = MergeFragments(out int capBits, 993, 996);
        Assert.Equal(23271, capBits);
        Assert.Equal(3001 + 2775 + (23271 - 11199), nwBits);   // 17,848

        // (a) head + tail bit-exactness: new[0..3001) == cap[0..3001); new[5776..] == cap[11199..].
        for (int i = 0; i < 3001; i++)
        {
            Assert.Equal(new Ue5BitReader(cap, capBits) { Position = i }.ReadBit(),
                         new Ue5BitReader(nw, nwBits) { Position = i }.ReadBit());
        }
        for (int i = 3001 + 2775; i < nwBits; i++)
        {
            Assert.Equal(new Ue5BitReader(cap, capBits) { Position = i + (11199 - 3001 - 2775) }.ReadBit(),
                         new Ue5BitReader(nw, nwBits) { Position = i }.ReadBit());
        }

        // (b)+(c) full-stream walk: 3 blocks, exact to the last bit, generative middle parses.
        int exportsEnd = ParseExportSection(nw, nwBits);
        Assert.Equal(1449, exportsEnd);
        (List<ContentBlockReader.ContentBlock> blocks, int end) = Walk(nw, nwBits, exportsEnd, forceGuid: true);
        Assert.Equal(3, blocks.Count);
        Assert.Equal(nwBits, end);
        Assert.Equal(ContentBlockReader.BlockType.ActorRootRepLayout, blocks[0].Type);   // PC root (captured head)
        ContentBlockReader.ContentBlock xp = blocks[1];
        Assert.Equal(10341578UL, xp.SubGuid.ObjectId);
        Assert.True(xp.StablyNamed);
        Assert.Equal(2628, xp.PayloadBits);
        Assert.Equal(10341534UL, blocks[2].SubGuid.ObjectId);
        Assert.Equal(11925, blocks[2].PayloadBits);

        // The generative payload: ONE flush entry at ordinal 6 + delta header + 16-row chain.
        int payloadStart = xp.StartBit + xp.ConsumedBits - xp.PayloadBits;
        var r = new Ue5BitReader(nw, nwBits) { Position = payloadStart };
        Assert.Equal(6u, r.ReadSerializeInt(13));
        Assert.Equal(2609UL, r.ReadSip()!.Value);
        Assert.Equal(25UL, r.ReadUInt32());
        Assert.Equal(0UL, r.ReadUInt64());
        Assert.Equal(12UL, r.ReadUInt32());
        Assert.Equal(0, r.ReadBit());
        Assert.Equal(1UL, r.ReadUInt32());
        int chainStart = r.Position;
        List<DesignMapEntry> chain = MapEntryWriter.ReadChain(nw, chainStart, payloadStart + 2628);
        Assert.Equal(16, chain.Count);
        Assert.Equal(payloadStart + 2628, chainStart + MapEntryWriter.ChainBits(chain));
        output.WriteLine($"generative window B: {nwBits}b walk exact, XPTracker block {xp.ConsumedBits}b " +
                         $"(payload {xp.PayloadBits}), chain {chain.Count} flush at {chainStart + MapEntryWriter.ChainBits(chain)}");
    }

    /// <summary>Merge an arbitrary fragment sequence bit-contiguous over ContentBits.</summary>
    private static byte[] MergeMany(IEnumerable<PlayerConfigWindowProbe.Fragment> fragsIn, out int totalBits)
    {
        PlayerConfigWindowProbe.Fragment[] frags = [.. fragsIn];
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
