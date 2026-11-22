using Aoc.GameServer.Net;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

// r48 (2026-10-24g): THE FULL-WINDOW WALK regression test. The r40 splice bug
// (contentBits not updated after ResourceStorageBind.Splice) truncated the emitted
// ch19 content by exactly the creation block's 269 bits - the morph block's payload
// lost its tail and the client died with "ReadContentBlockPayload FAILED ->
// ConnectionLost". Latent since r40: the r44-era runs never reached the block walk
// (the SNA failed first), the r41-46 runs died earlier still. This test reassembles
// the EMITTED ch19 window content from the BuildChain bunches (strip the bunch
// headers), walks every block with the production ContentBlockReader, and asserts
// the walk consumes the window EXACTLY - the morph block (26950b) intact at the end.
public class ChainWindowWalkTests(ITestOutputHelper output)
{
    [Fact]
    public void Chain_Window_Walks_Exactly_With_The_Morph_Block_Intact()
    {
        NetGuidAllocator allocator = new();
        PlayerNetGuidBlock block = allocator.AllocatePlayerBlock("window-walk-test");
        SpawnProfile profile = new() { PcChSequence = 954, CharacterName = "WalkTest" };
        (List<byte[]> openBunches, List<byte[]> tailBunches) = AppearanceChainEmitter.BuildChain(block, profile, 853);

        // Reassemble the OPEN WINDOW content: the fragA (exports-only, no content bits)
        // + the content fragments (the headers stripped, the data concatenated bit-wise).
        var fragments = new List<(byte[] Bunch, int Start, int Bits)>();
        int totalBits = 0;
        foreach (byte[] bunch in openBunches)
        {
            Ue5BitReader r = new(bunch, bunch.Length * 8);
            ParsedBunch? parsed = PacketParser.ParseBunchHeader(ref r, bunch.Length * 8, enforceChannelCap: false);
            Assert.NotNull(parsed);
            int dataBits = (int)parsed!.BunchDataBits;
            if (parsed.PartialInitial) { continue; }   // the fragA: its data = the export section (the client's content counter starts at 0)
            fragments.Add((bunch, (int)parsed.DataStartBit, dataBits));
            totalBits += dataBits;
        }
        output.WriteLine($"window content = {totalBits} bits");

        byte[] content = new byte[(totalBits + 7) / 8];
        int offset = 0;
        foreach ((byte[] bunch, int start, int dataBits) in fragments)
        {
            for (int i = 0; i < dataBits; i++)
            {
                if ((bunch[(start + i) >> 3] >> ((start + i) & 7) & 1) != 0)
                {
                    content[(offset + i) >> 3] |= (byte)(1 << ((offset + i) & 7));
                }
            }
            offset += dataBits;
        }

        // THE WALK: from the SNA end (487) to the window end - every block must parse
        // without a hard overflow and the walk must consume EXACTLY the window.
        Ue5BitReader walker = new(content, totalBits);
        walker.SetBunchEnd(totalBits);
        walker.Position = 487;
        var blocks = new List<ContentBlockReader.ContentBlock>();
        while (walker.Position < totalBits && blocks.Count < 16)
        {
            ContentBlockReader.ContentBlock? blk = ContentBlockReader.ReadBlock(ref walker, capturePayload: false, forceUnconditionalGuid: true);
            Assert.NotNull(blk);
            Assert.False(blk!.Value.HardOverflow, $"block {blocks.Count} ({blk.Value.Type}) hit a hard overflow at {walker.Position}/{totalBits}");
            blocks.Add(blk.Value);
            if (walker.Position >= totalBits) { break; }
        }
        Assert.Equal(totalBits, walker.Position);

        // The morph block = the LAST block: stably-named. G5 (r106): the json-less default
        // profile rides the SPARSE generative M1 diff (all presence bits 0 = the client's own
        // template face) - a 127-bit payload, not the captured fixture's 26,950b (that window
        // lives only in the oracle; MorphStructLawTests pins the law's bit-exactness on it).
        // The regression gate stands: the walk consumes the window exactly, no hard overflow.
        var morph = blocks[^1];
        Assert.Equal(ContentBlockReader.BlockType.StablyNamedSubObject, morph.Type);
        Assert.Equal(127, morph.PayloadBits);
        Assert.Equal(block.Appearance, morph.SubGuid.ObjectId);

        // The bind's creation block sits right before the morph: dynamic, class-carrying,
        // the captured ResourceStorage guid.
        var bind = blocks[^2];
        Assert.Equal(ContentBlockReader.BlockType.DynamicSubObject, bind.Type);
        Assert.Equal(ResourceStorageBind.CapturedObjId, bind.SubGuid.ObjectId);
        Assert.Equal(ResourceStorageBind.ClientClassObjId, bind.ClassGuid.ObjectId);
        output.WriteLine($"blocks = {blocks.Count}; the sparse-default morph (127b) + the bind block walk clean to {walker.Position}");
    }
}
