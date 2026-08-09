using Aoc.GameServer.Replay;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

/// <summary>
/// Tests for the V3BlockDump replay walker against the captured PC spawn fixture
/// (captured_pc_spawn_reassembled.bin).
///
/// PROVENANCE: T2.5 — block grammar from IDA of AOCClient-Win64-Shipping.exe
/// (sub_3F2C340 / sub_3F2DA40); bit offsets from T0 (the capture). Write-up:
/// Debugging/output/T2.5_content_block_region.md.
///
/// The V3 content-block region is bits <b>4126..4372</b> and holds exactly two blocks.
/// The historical "11 blocks from 4011" profile was a misparse — 4011 lands inside the
/// 197-bit spawn-info tail (3929..4126), and the old reader's missing payload SIPs let it
/// chew through that tail as nine 13-bit pseudo-blocks. Under the client grammar the
/// smallest legal block is 20 bits, so nine cannot fit in 115 bits.
/// </summary>
public class V3BlockDumpTests
{
    /// <summary>First bit of the fixture's V3 content-block region.</summary>
    private const int V3StartBit = 4126;

    /// <summary>One past the last bit of the region (the bunch's content end).</summary>
    private const int V3EndBit = 4372;

    private readonly ITestOutputHelper _output;

    public V3BlockDumpTests(ITestOutputHelper output) => _output = output;

    private static byte[] LoadFixture() =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Resources", "captured_pc_spawn_reassembled.bin"));

    /// <summary>
    /// Walk the fixture's V3 content-block region exactly as the replay dump would, and
    /// assert the re-derived profile: a 140-bit dynamic sub-object destroy followed by a
    /// 106-bit actor root — closing exactly on 4372.
    /// </summary>
    [Fact]
    public void WalkContentBlocks_FixtureV3Region_MatchesVerifiedProfile()
    {
        byte[] fixture = LoadFixture();

        var records = V3BlockDump.WalkContentBlocks(fixture, V3StartBit, V3EndBit - V3StartBit, startIndex: 0, bunchSeq: 0);

        Assert.Equal(2, records.Count);

        int[] expectedConsumed = [140, 106];
        Assert.Equal(V3EndBit, V3StartBit + expectedConsumed.Sum());

        for (int i = 0; i < records.Count; i++)
        {
            _output.WriteLine($"  Block {i,2}: type={records[i].Type,-26} consumed={records[i].ConsumedBits,4}b payload={records[i].PayloadBits,4}b hex={records[i].PayloadHex}");
            Assert.Equal(i, records[i].Index);
            Assert.Equal(expectedConsumed[i], records[i].ConsumedBits);
        }

        // Block 0 is the [0][0] sub-object destroy (full 128-bit GUID, bDeleted=1,
        // CloseReason=0xEE, no payload); block 1 is the [0][1] actor root.
        Assert.Equal("DynamicSubObject", records[0].Type);
        Assert.Equal(0, records[0].PayloadBits);
        Assert.Equal("ActorRootNoRepLayout", records[1].Type);
    }

    /// <summary>
    /// The actor root's raw payload (88 bits) must be captured exactly — the same 11 bytes
    /// the generator writes (00 00 00 04 EE 9E 04 03 00 00 80), so the reader-side hex
    /// equals the emit-side hex for a byte-faithful block. This value is unchanged by the
    /// region-start correction; only the block index moved (10 -> 1).
    /// </summary>
    [Fact]
    public void WalkContentBlocks_ActorRoot_PayloadHexMatchesGeneratorBytes()
    {
        byte[] fixture = LoadFixture();
        var records = V3BlockDump.WalkContentBlocks(fixture, V3StartBit, V3EndBit - V3StartBit, startIndex: 0, bunchSeq: 0);

        var actorRoot = records[1];
        Assert.Equal(88, actorRoot.PayloadBits);
        Assert.Equal("00000004EE9E0403000080", actorRoot.PayloadHex);
    }
}
