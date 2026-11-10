using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.World;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

/// <summary>
/// G4 (2026-11-09, round 69): the generative XPTracker (ULevelingComponent) block emitter,
/// arbitrated OFFLINE against the v55 capture facts + the capture itself (reader-side oracle:
/// walking the capture with our readers and re-emitting with our writers). The emitted block must
/// (a) parse back through the production ContentBlockReader with exact consumption, (b) carry the
/// sparse [ord 6] write whose delta header reproduces 25/0/12/0/1, and (c) for the named bard
/// grant, emit the capture's chain region BIT-EXACT (our state table == the fixture's rows),
/// proving the generative path is a faithful rebuild, not an approximation.
/// </summary>
public class LevelingComponentEmitterTests(ITestOutputHelper output)
{
    // The fixture's XPTracker instance ids (capture-side values - used here ONLY as test inputs
    // mirroring the capture; production supplies session guids).
    private const ulong XpGuidObj = 10341578UL;
    private const uint XpGuidSrv = 60, XpGuidRnd = 0x6EE87EE4;

    [Fact]
    public void XpTrackerBlock_ParsesBackThroughContentBlockReader_ExactConsumption()
    {
        IReadOnlyList<DesignMapEntry> chain = LevelingDesignMaps.ToEntries(LevelingDesignMaps.BardFixtureState);
        var w = new Ue5BitWriter(8192);
        LevelingComponentEmitter.WriteXpTrackerBlock(w, XpGuidObj, XpGuidSrv, XpGuidRnd, chain);
        int total = w.BitPosition;
        byte[] buf = w.RawBytes.ToArray();

        var r = new Ue5BitReader(buf, total);
        r.SetBunchEnd(total);
        ContentBlockReader.ContentBlock? blk =
            ContentBlockReader.ReadBlock(ref r, capturePayload: false, forceUnconditionalGuid: true);

        Assert.NotNull(blk);
        Assert.Equal(ContentBlockReader.BlockType.DynamicSubObject, blk.Value.Type);
        Assert.Equal(XpGuidObj, blk.Value.SubGuid.ObjectId);
        Assert.Equal(XpGuidSrv, blk.Value.SubGuid.ServerId);
        Assert.Equal(XpGuidRnd, blk.Value.SubGuid.Randomizer);
        Assert.True(blk.Value.StablyNamed);
        Assert.False(blk.Value.HardOverflow);
        // header 147 (2 + 128 + 1 + 16) + payload; payload = 3(handle) + 16(SIP) + 161(header) + 2448(chain) = 2628
        Assert.Equal(2628, blk.Value.PayloadBits);
        Assert.Equal(total, blk.Value.PayloadBits + 147);
        Assert.Equal(total, r.Position);   // exact consumption, flush
        output.WriteLine($"block {total}b = 147 hdr + {blk.Value.PayloadBits} payload (capture h6 parity: P=2609)");
    }

    [Fact]
    public void BardGrant_ReproducesTheCaptureChainRegionBitExact()
    {
        byte[] win = MergeWindowB(out int bits);
        // Capture: XPTracker payload ends at 11199; chain = 8751..11199 (2,448b) under the
        // h6 delta header at 8590..8751 (v55: 25/0/12/0/1).
        byte[] ourMap = LevelingComponentEmitter.RenderSkillTreePurchasesMap(
            LevelingDesignMaps.ToEntries(LevelingDesignMaps.BardFixtureState), out int mapBits);
        Assert.Equal(2609, mapBits);   // capture h6 payload P=2609

        // Bit-exact: our rendered map payload == capture bits 8590..11199.
        for (int i = 0; i < mapBits; i++)
        {
            int cap = new Ue5BitReader(win, bits) { Position = 8590 + i }.ReadBit();
            int ours = (mapBitsByte(mapBits, ourMap, i) );
            Assert.Equal(cap, ours);
        }

        // And the delta header alone lands exactly on 8751-relative 0 (161 bits) before elements.
        var h = new Ue5BitReader(ourMap, mapBits);
        Assert.Equal(25UL, h.ReadUInt32());
        Assert.Equal(0UL, h.ReadUInt64());
        Assert.Equal(12UL, h.ReadUInt32());
        Assert.Equal(0, h.ReadBit());
        Assert.Equal(1UL, h.ReadUInt32());
        Assert.Equal(161, h.Position);
    }

    [Fact]
    public void SparseStream_WalksAsOneFlushEntry_CarryingOrdinal6()
    {
        IReadOnlyList<DesignMapEntry> chain = LevelingDesignMaps.ToEntries(LevelingDesignMaps.BardFixtureState);
        var w = new Ue5BitWriter(8192);
        LevelingComponentEmitter.WriteSkillTreePurchasesProperty(w, chain);
        int total = w.BitPosition;
        byte[] buf = w.RawBytes.ToArray();

        var r = new Ue5BitReader(buf, total);
        r.SetBunchEnd(total);
        Assert.Equal(6u, r.ReadSerializeInt(LevelingComponentEmitter.OrdinalBound));
        Assert.Equal(2609UL, r.ReadSip()!.Value);
        r.ReadBits(2609);
        Assert.Equal(total, r.Position);

        // Our own chain reader round-trips the table through our own emitted bits.
        var hdr = new Ue5BitReader(buf, total) { Position = 3 + 16 };
        hdr.ReadUInt32(); hdr.ReadUInt64(); hdr.ReadUInt32(); hdr.ReadBit(); hdr.ReadUInt32();
        List<DesignMapEntry> back = MapEntryWriter.ReadChain(buf, hdr.Position, total);
        Assert.Equal(chain.Count, back.Count);
        for (int i = 0; i < chain.Count; i++)
        {
            Assert.Equal(chain[i].Guid, back[i].Guid);
            Assert.Equal(chain[i].Group, back[i].Group);
            Assert.Equal(chain[i].Value, back[i].Value);
        }
    }

    private static int mapBitsByte(int totalBits, byte[] packed, int i) => i < totalBits ? (packed[i >> 3] >> (i & 7)) & 1 : -1;

    private static byte[] MergeWindowB(out int totalBits)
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
                if (((f.Content[i >> 3] >> (i & 7)) & 1) != 0) { buf[dst >> 3] |= (byte)(1 << (dst & 7)); }
                dst++;
            }
        }
        return buf;
    }
}
