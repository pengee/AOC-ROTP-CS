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
    /// r71 INTEGRATION ARBITRATION (gate AOC_WINDOW_B_GENERATIVE full scope): BOTH windows convert.
    /// wA = [gen exports 1009 (QC+FTUE, minted ids + verified class checksums)][spliced PC root
    /// 841][gen sparse QC 139][gen FTUE header 147 + spliced 329 payload]; wB = [gen exports
    /// 1449 (Cylinder+XPTracker+QC)][spliced PC root 1552 (pawn triple remains - BuildCh3 remaps
    /// it; the CollisionCylinder triple already remapped in-swap)][gen XPTracker 2775][gen sparse
    /// QC 139]. The converted streams walk through the PRODUCTION readers to the last bit; the
    /// kept regions are bit-exact vs the capture (modulo the in-swap cylinder remap); the
    /// generative export tables reproduce the captured sizes; and ZERO captured component ids
    /// remain in either window.
    /// </summary>
    [Fact]
    public void Windows_GenerativeSwap_r71_BothWindows_WalkExact_NoCapturedComponentIds()
    {
        const ulong SessionPawn = 0x5100_0001UL, SessionPc = 0x5200_0002UL;
        var (frags, genBits) = PlayerConfigEmitter.ReplaceWindowsWithGenerativeBlock(
            PlayerConfigWindowProbe.Fragments, SessionPawn, SessionPc);
        Assert.Equal(4, frags.Length);
        Assert.Equal(new[] { 1009, 286, 1449, 2914 }, genBits);   // per-fragment generative bits

        byte[] wa = MergeMany(frags.Take(2), out int waBits);
        byte[] wb = MergeMany(frags.Skip(2), out int wbBits);
        Assert.Equal(2465, waBits);
        Assert.Equal(5915, wbBits);

        ulong cyl = PlayerConfigEmitter.CylinderObjId(SessionPawn), xp = PlayerConfigEmitter.XpTrackerObjId(SessionPc),
            qc = PlayerConfigEmitter.QuestConsumerObjId(SessionPc), ftue = PlayerConfigEmitter.FtueObjId(SessionPc);

        // no captured component/old ids survive ANYWHERE in the converted streams
        ulong[] capturedObjs = [10341578UL, 10341534UL, 10341536UL, 10341558UL];
        foreach ((byte[] buf, int total) in new[] { (wa, waBits), (wb, wbBits) })
        {
            foreach (ulong obj in capturedObjs)
            {
                Assert.False(ContainsGuidTriple(buf, total, obj, 60, 1860730596),
                    $"captured component id {obj} survived the conversion");
            }
        }

        // ---- window B ----
        Assert.Equal(1449, ParseExportSection(wb, wbBits));   // generative table, SAME captured size
        (List<ContentBlockReader.ContentBlock> blocksB, int endB) = Walk(wb, wbBits, 1449, forceGuid: true);
        Assert.Equal(wbBits, endB);
        Assert.Equal(3, blocksB.Count);
        Assert.Equal(ContentBlockReader.BlockType.ActorRootRepLayout, blocksB[0].Type);
        Assert.Equal(xp, blocksB[1].SubGuid.ObjectId);
        Assert.True(blocksB[1].StablyNamed);
        Assert.Equal(2628, blocksB[1].PayloadBits);
        Assert.Equal(3001, blocksB[1].StartBit);
        Assert.Equal(qc, blocksB[2].SubGuid.ObjectId);
        Assert.Equal(0, blocksB[2].PayloadBits);
        Assert.Equal(139, blocksB[2].ConsumedBits);

        // generative XPTracker payload: one ord-6 flush entry + 25/0/12/0/1 header + 16-row chain
        int payloadStartB = blocksB[1].StartBit + blocksB[1].ConsumedBits - blocksB[1].PayloadBits;
        var r = new Ue5BitReader(wb, wbBits) { Position = payloadStartB };
        Assert.Equal(6u, r.ReadSerializeInt(13));
        Assert.Equal(2609UL, r.ReadSip()!.Value);
        Assert.Equal(25UL, r.ReadUInt32());
        Assert.Equal(0UL, r.ReadUInt64());
        Assert.Equal(12UL, r.ReadUInt32());
        Assert.Equal(0, r.ReadBit());
        Assert.Equal(1UL, r.ReadUInt32());
        int chainStart = r.Position;
        List<DesignMapEntry> chain = MapEntryWriter.ReadChain(wb, chainStart, payloadStartB + 2628);
        Assert.Equal(16, chain.Count);
        Assert.Equal(payloadStartB + 2628, chainStart + MapEntryWriter.ChainBits(chain));

        // spliced root kept bit-exact [1449..3001) EXCEPT the in-swap cylinder remap at [1651..1779)
        byte[] capB = MergeFragments(out int capBBits, 993, 996);
        for (int i = 1449; i < 3001; i++)
        {
            if (i is >= 1651 and < 1779) { continue; }
            Assert.Equal(BitAt(capB, i), BitAt(wb, i));   // wB root bit drift guard
        }
        AssertCylRemapped(wb, 1651, cyl);

        // ---- window A ----
        Assert.Equal(1009, ParseExportSection(wa, waBits));   // generative table, SAME captured size
        (List<ContentBlockReader.ContentBlock> blocksA, int endA) = Walk(wa, waBits, 1009, forceGuid: true);
        Assert.Equal(waBits, endA);
        Assert.Equal(3, blocksA.Count);
        Assert.Equal(ContentBlockReader.BlockType.ActorRootRepLayout, blocksA[0].Type);
        Assert.Equal(1850, blocksA[1].StartBit);
        Assert.Equal(qc, blocksA[1].SubGuid.ObjectId);
        Assert.Equal(0, blocksA[1].PayloadBits);
        Assert.Equal(1989, blocksA[2].StartBit);
        Assert.Equal(ContentBlockReader.BlockType.StablyNamedSubObject, blocksA[2].Type);
        Assert.Equal(ftue, blocksA[2].SubGuid.ObjectId);
        Assert.Equal(329, blocksA[2].PayloadBits);

        byte[] capA = MergeFragments(out int capABits, 960, 964);
        for (int i = 1009; i < 1850; i++) { Assert.Equal(BitAt(capA, i), BitAt(wa, i)); }   // wA root drift guard
        for (int i = 0; i < capABits - (26366 + 147); i++)
        {
            Assert.Equal(BitAt(capA, 26366 + 147 + i), BitAt(wa, 1989 + 147 + i));   // FTUE payload drift guard
        }
        output.WriteLine($"generative windows r71: wA {waBits}b (was 26,842), wB {wbBits}b (was 23,271); " +
            $"walks exact; gen bits {genBits.Sum()}");
    }

    /// <summary>The sequencer-facing end-to-end shape: the BuildCh3 generative bunch set (4 fragments)
    /// carries ZERO captured triples anywhere (components + pawn + PC all gone/rebound) and the
    /// design-data name rewrite still lands (the UI tag).</summary>
    [Fact]
    public void Windows_GenerativeBuildCh3_NoCapturedTriples_DesignNameRewritten()
    {
        const ulong SessionPawn = 0x5100_0001UL, SessionPc = 0x5200_0002UL;
        List<byte[]> bunches = PlayerConfigEmitter.BuildCh3(100, SessionPawn, SessionPc, "TestChar",
            generativeWindowB: true);
        Assert.Equal(4, bunches.Count);
        int allBits = bunches.Sum(b => b.Length * 8);
        byte[] all = new byte[(allBits + 7) / 8];
        int dst = 0;
        foreach (byte[] b in bunches)
        {
            int bits = b.Length * 8;
            foreach (ulong obj in new ulong[] { 10341578, 10341534, 10341536, 10341558, 10341538, 10341530 })
            {
                Assert.False(ContainsGuidTriple(b, bits, obj, 60, 1860730596),
                    $"captured triple {obj} survived BuildCh3 generative");
            }
            // the captured design-name FString is gone from EVERY bunch (bit-level: the 46-bit
            // bunch headers shift every subsequent byte boundary)
            Assert.False(ContainsBits(b, bits,
                [0x0B, 0, 0, 0, (byte)'R', (byte)'a', (byte)'n', (byte)'d', (byte)'o', (byte)'m', (byte)'C', (byte)'h', (byte)'a', (byte)'r', 0]),
                "captured RandomChar design-name survived");
            for (int i = 0; i < bits; i++)
            {
                if (((b[i >> 3] >> (i & 7)) & 1) != 0) { all[(dst + i) >> 3] |= (byte)(1 << ((dst + i) & 7)); }
            }
            dst += bits;
        }
        // the rewrite landed on the single root-carrying fragment (space-padded, r51)
        Assert.True(ContainsBits(all, allBits,
            [(byte)'T', (byte)'e', (byte)'s', (byte)'t', (byte)'C', (byte)'h', (byte)'a', (byte)'r', 0x20, 0x20]),
            "design-name rewrite missing");
    }

    /// <summary>
    /// r72 INTEGRATION ARBITRATION (AOC_PC_ROOTS_GENERATIVE path): with roots generative the LAST
    /// captured regions are gone - wB = [gen exports 1449][gen root 18+257][gen XP 2775][gen QC 139]
    /// = 4,638b and wA = [gen exports 1009][gen root 10+9][gen QC 139][gen FTUE hdr 139 + empty
    /// chain 9] = 1,315b, EVERY fragment bit generative. The wB root chain re-reads as
    /// flag0/[SIP 9][session pawn triple]/[SIP 53]["TestChar" FString]/[SIP 0] flush; wA root and
    /// the FTUE payload re-read as the 9b empty chain; zero captured triples anywhere.
    /// </summary>
    [Fact]
    public void Windows_GenerativeRoots_r72_WindowsAreFullyGenerative()
    {
        const ulong SessionPawn = 0x5100_0001UL, SessionPc = 0x5200_0002UL;
        var (frags, genBits) = PlayerConfigEmitter.ReplaceWindowsWithGenerativeBlock(
            PlayerConfigWindowProbe.Fragments, SessionPawn, SessionPc, "TestChar", rootsGenerative: true);
        Assert.Equal(4, frags.Length);
        Assert.Equal(frags.Select(f => f.ContentBits).ToArray(), genBits);   // 100% generative

        byte[] wa = MergeMany(frags.Take(2), out int waBits);
        byte[] wb = MergeMany(frags.Skip(2), out int wbBits);
        Assert.Equal(1315, waBits);
        Assert.Equal(4638, wbBits);   // "TestChar" = 8 chars -> FString 104b -> root chain 257b

        ulong xp = PlayerConfigEmitter.XpTrackerObjId(SessionPc),
            qc = PlayerConfigEmitter.QuestConsumerObjId(SessionPc),
            ftue = PlayerConfigEmitter.FtueObjId(SessionPc);

        // ---- wB: generative root chain re-read + blocks ----
        Assert.Equal(1449, ParseExportSection(wb, wbBits));
        var (blocksB, endB) = Walk(wb, wbBits, 1449, forceGuid: true);
        Assert.Equal(wbBits, endB);
        Assert.Equal(3, blocksB.Count);
        Assert.Equal(ContentBlockReader.BlockType.ActorRootRepLayout, blocksB[0].Type);
        Assert.Equal(257, blocksB[0].PayloadBits);
        var rr = new Ue5BitReader(wb, wbBits) { Position = blocksB[0].StartBit + 18 };   // [1][1]+SIP(257)=18
        Assert.Equal(0, rr.ReadBit());
        Assert.Equal(9UL, rr.ReadSip()!.Value);                       // visit 9 = pawn ref
        Assert.Equal(SessionPawn & 0xFFFFFFFFUL, rr.ReadUInt32());
        Assert.Equal(SessionPawn >> 32, rr.ReadUInt32());
        Assert.Equal(60UL, rr.ReadUInt32());
        Assert.Equal((ulong)SpawnEmitters.RandomHash(SessionPawn), rr.ReadUInt32());
        Assert.Equal(53UL, rr.ReadSip()!.Value);                      // visit 53 = design name
        Assert.Equal(9UL, rr.ReadUInt32());                           // "TestChar" + NUL
        var nameBytes = new byte[9];
        for (int q = 0; q < 9; q++)
        {
            int c = 0;
            for (int r2 = 0; r2 < 8; r2++) { if (rr.ReadBit() != 0) { c |= 1 << r2; } }
            nameBytes[q] = (byte)c;
        }
        Assert.Equal("TestChar", System.Text.Encoding.ASCII.GetString(nameBytes).TrimEnd('\0'));
        Assert.Equal(0UL, rr.ReadSip()!.Value);                       // terminator
        Assert.Equal(blocksB[0].StartBit + blocksB[0].ConsumedBits, rr.Position);
        Assert.Equal(xp, blocksB[1].SubGuid.ObjectId);
        Assert.Equal(2628, blocksB[1].PayloadBits);
        Assert.Equal(qc, blocksB[2].SubGuid.ObjectId);
        Assert.Equal(0, blocksB[2].PayloadBits);

        // ---- wA: empty chains ----
        Assert.Equal(1009, ParseExportSection(wa, waBits));
        var (blocksA, endA) = Walk(wa, waBits, 1009, forceGuid: true);
        Assert.Equal(waBits, endA);
        Assert.Equal(3, blocksA.Count);
        Assert.Equal(9, blocksA[0].PayloadBits);
        var ar = new Ue5BitReader(wa, waBits) { Position = blocksA[0].StartBit + 10 };   // [1][1]+SIP(9)=10
        Assert.Equal(0, ar.ReadBit());
        Assert.Equal(0UL, ar.ReadSip()!.Value);                       // empty chain
        Assert.Equal(qc, blocksA[1].SubGuid.ObjectId);
        Assert.Equal(0, blocksA[1].PayloadBits);
        Assert.Equal(ftue, blocksA[2].SubGuid.ObjectId);
        Assert.Equal(9, blocksA[2].PayloadBits);

        foreach ((byte[] buf, int total) in new[] { (wa, waBits), (wb, wbBits) })
        {
            foreach (ulong obj in new ulong[] { 10341578, 10341534, 10341536, 10341558, 10341538, 10341530 })
            {
                Assert.False(ContainsGuidTriple(buf, total, obj, 60, 1860730596),
                    $"captured triple {obj} survived the generative roots");
            }
        }
        output.WriteLine($"generative roots r72: wA {waBits}b / wB {wbBits}b fully generative, " +
            "wB chain flag/9/pawn/53/name/0 re-reads flush");
    }

    private static void AssertCylRemapped(byte[] buf, int at, ulong cyl)
    {
        ulong[] exp = [cyl & 0xFFFFFFFFUL, cyl >> 32, 60UL, SpawnEmitters.RandomHash(cyl)];
        for (int q = 0; q < 128; q++)
        {
            Assert.Equal((int)((exp[q >> 5] >> (q & 31)) & 1), BitAt(buf, at + q));   // cylinder triple bit
        }
    }

    private static int BitAt(byte[] buf, int i) => (buf[i >> 3] >> (i & 7)) & 1;

    private static bool ContainsBits(byte[] buf, int totalBits, byte[] pat)
    {
        int patBits = pat.Length * 8;
        for (int start = 0; start + patBits <= totalBits; start++)
        {
            bool m = true;
            for (int q = 0; q < patBits && m; q++)
            {
                m = ((buf[(start + q) >> 3] >> ((start + q) & 7)) & 1) == ((pat[q >> 3] >> (q & 7)) & 1);
            }
            if (m) { return true; }
        }
        return false;
    }

    private static bool ContainsGuidTriple(byte[] buf, int totalBits, ulong obj, uint srv, uint rnd)
    {
        ulong[] g = [obj & 0xFFFFFFFFUL, obj >> 32, srv, rnd];
        for (int start = 0; start + 128 <= totalBits; start++)
        {
            bool m = true;
            for (int q = 0; q < 128 && m; q++)
            {
                m = ((buf[(start + q) >> 3] >> ((start + q) & 7)) & 1) == (int)((g[q >> 5] >> (q & 31)) & 1);
            }
            if (m) { return true; }
        }
        return false;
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
