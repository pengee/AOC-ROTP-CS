using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

// r40 (2026-10-24): THE RESOURCESTORAGE BIND. The r32 smoking gun - the 971/985
// ClientReceiveStoragePayload(TargetStorage = 10341556|60|1860730596) drops live
// because NOTHING constructible registers that guid (the whole-fixture bit search:
// every occurrence is a params-form reference; the genuine allocated it right after
// the pawn's 8 sub-object guids and never exported it). The bind = the GmCommands-form
// class-carrying creation block spliced after the five storage markers + the fragA
// class chain for UResourceStorageComponent ("/Script/GameSystemsPlugin.ResourceStorage
// Component", the SDK class at GameSystemsPlugin_classes.hpp:17033).
public class ResourceStorageBindTests(ITestOutputHelper output)
{
    private const int SnaBits = 487;             // the region's SNA precedes the block stream
    private const ulong FifthMarker = 10341552;  // 0x9DCCB0 = the RewardStorage marker (blk7)

    private static List<(int Start, ContentBlockReader.ContentBlock Block)> WalkBlocks(byte[] content, int bits)
    {
        Ue5BitReader r = new(content, bits);
        r.SetBunchEnd(bits);
        r.Position = SnaBits;
        var blocks = new List<(int, ContentBlockReader.ContentBlock)>();
        while (r.Position < bits && blocks.Count < 32)
        {
            int s = r.Position;
            ContentBlockReader.ContentBlock? nb = ContentBlockReader.ReadBlock(ref r, capturePayload: false, forceUnconditionalGuid: true);
            if (nb is null || nb.Value.HardOverflow) { break; }
            blocks.Add((s, nb.Value));
        }
        return blocks;
    }

    [Fact]
    public void Splice_Inserts_The_Creation_Block_Between_The_Markers_And_The_Morph()
    {
        byte[] content = (byte[])AppearanceChainRegionProbe.Content.Clone();
        int bits = AppearanceChainRegionProbe.ContentBits;
        byte[] spliced = ResourceStorageBind.Splice(content, bits, out int added);

        // The creation block = [00][guid 128][stably=0][deleted=0][class 128][outer=actor][SIP 0] = 269 bits.
        Assert.Equal(269, added);

        var blocks = WalkBlocks(spliced, bits + added);
        var ids = blocks.Select(b => b.Block.SubGuid.ObjectId).ToArray();
        output.WriteLine("blocks: " + string.Join(", ", ids));
        Assert.Equal(
            [0UL, 10341540, 10341542, 10341544, 10341546, 10341548, 10341550, FifthMarker,
             ResourceStorageBind.CapturedObjId, 10341554],
            ids);

        // The bind block: a DYNAMIC (not stably-named) creation carrying the class guid,
        // outer = the channel actor (no OuterGuid), empty payload.
        (int start, ContentBlockReader.ContentBlock bind) = blocks[8];
        Assert.Equal(ContentBlockReader.BlockType.DynamicSubObject, bind.Type);
        Assert.False(bind.StablyNamed);
        Assert.False(bind.ObjectDeleted);
        Assert.Equal(ResourceStorageBind.CapturedObjId, bind.SubGuid.ObjectId);
        Assert.Equal(60u, bind.SubGuid.ServerId);
        Assert.Equal(1860730596u, bind.SubGuid.Randomizer);
        Assert.Equal(ResourceStorageBind.ClientClassObjId, bind.ClassGuid.ObjectId);
        Assert.Equal(0u, bind.ClassGuid.ServerId);   // v3: the CLIENT'S deterministic guid for
        Assert.Equal(0u, bind.ClassGuid.Randomizer); // the class (11144499416456600109|0|0, stable
                                                     // across the r41+r42 live runs) - the entry,
                                                     // the client's registration, and the block
                                                     // all carry the one value
        Assert.Equal(0u, (uint)bind.OuterGuid.ObjectId); // bOuterIsActor=1 -> no OuterGuid read
        Assert.Equal(0, bind.PayloadBits);

        // The five markers stay stably-named empties; the morph block still carries its
        // full 26950-bit payload after the +269 shift.
        Assert.All(blocks.Where((b, i) => i is >= 3 and <= 7), b => Assert.True(b.Block.StablyNamed));
        Assert.Equal(26950, blocks[9].Block.PayloadBits);
    }

    [Fact]
    public void Splice_Is_BitExact_Outside_The_Inserted_Block()
    {
        byte[] content = (byte[])AppearanceChainRegionProbe.Content.Clone();
        int bits = AppearanceChainRegionProbe.ContentBits;
        byte[] spliced = ResourceStorageBind.Splice(content, bits, out int added);

        // The seam = the end of the fifth marker block (walk-located, 2245 in the raw region).
        var origWalk = WalkBlocks(content, bits);
        int seam = origWalk.First(b => b.Block.SubGuid.ObjectId == FifthMarker).Start + origWalk.First(b => b.Block.SubGuid.ObjectId == FifthMarker).Block.ConsumedBits;
        output.WriteLine($"seam = {seam}, added = {added}");

        static int BitAt(byte[] d, int i) => (d[i >> 3] >> (i & 7)) & 1;
        for (int i = 0; i < seam; i++) { Assert.Equal(BitAt(content, i), BitAt(spliced, i)); }
        for (int i = 0; i < bits - seam; i++) { Assert.Equal(BitAt(content, seam + i), BitAt(spliced, seam + added + i)); }
    }

    [Fact]
    public void Bind_Guid_Is_Exactly_The_985s_TargetStorage()
    {
        // The 985's params carry TargetStorage in the 1-bit-shifted per-u32 RPC form
        // ((ObjectId<<1)|1) - the r30 decode. The bind's guid must match it verbatim, so
        // the payload's own bytes tie the two together: the shifted pattern rides the
        // post-init probe content bit-wise.
        uint want = (uint)((ResourceStorageBind.CapturedObjId << 1) | 1);
        byte[] probe = PawnPostInitDeltaProbe.Content;
        bool found = false;
        for (int bit = 0; bit + 32 <= probe.Length * 8 && !found; bit++)
        {
            uint v = 0;
            for (int i = 0; i < 32; i++) { v |= (uint)((probe[(bit + i) >> 3] >> ((bit + i) & 7)) & 1) << i; }
            found = v == want;
        }
        Assert.True(found, "the 985's TargetStorage (shifted f=1) must ride PawnPostInitDeltaProbe");
    }

    [Fact]
    public void ClassExportEntries_Carry_The_ClientClass_Guid()
    {
        // v3 (r42): the client's RegisterNetGUIDFromPath assigns the class path its OWN
        // deterministic guid regardless of the entry's guid value (byte-identical across
        // two independent live runs), so the entry carries THAT value - making the entry,
        // the client's registration, and the creation block's ClassGuid one identity.
        ExportEntry[] entries = ResourceStorageBind.ClassExportEntries();
        Assert.Equal(2, entries.Length);

        // The module re-export: the package path, NoLoad (resident UPackage, never an
        // eager asset load - the r42 corruption race).
        Assert.Equal(SpawnEmitters.GameSystemsPluginModuleObj, entries[0].Guid.ObjectId);
        Assert.True(entries[0].HasPath);
        Assert.Equal("/Script/GameSystemsPlugin", entries[0].Path);
        Assert.True(entries[0].NoLoad);
        Assert.True(entries[0].HasChecksum);
        Assert.Equal(0u, entries[0].Checksum);

        // The class leaf: the client's guid, NoLoad=false (a /Script class is always
        // resident - safe to bind eagerly, unlike asset paths), pathed onto the module.
        Assert.Equal(ResourceStorageBind.ClientClassObjId, entries[1].Guid.ObjectId);
        Assert.Equal(0u, entries[1].Guid.ServerId);
        Assert.Equal(0u, entries[1].Guid.Randomizer);
        Assert.True(entries[1].HasPath);
        Assert.Equal("ResourceStorageComponent", entries[1].Path);
        Assert.False(entries[1].NoLoad);
        Assert.True(entries[1].HasChecksum);
        Assert.Equal(0u, entries[1].Checksum);
        Assert.Same(entries[0], entries[1].Outer);

        // THE CROSS-CONSISTENCY LAW: the block's ClassGuid and the export entry's guid
        // must be the SAME wire value, or the block's reference becomes an unreceived
        // dependency (the r40/r41 failure mode).
        Assert.Equal(ResourceStorageBind.ClassGuid().ObjectId, entries[1].Guid.ObjectId);
        Assert.Equal(ResourceStorageBind.ClassGuid().ServerId, entries[1].Guid.ServerId);
        Assert.Equal(ResourceStorageBind.ClassGuid().Randomizer, entries[1].Guid.Randomizer);
    }
}
