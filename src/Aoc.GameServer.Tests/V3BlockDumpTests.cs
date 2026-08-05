using Aoc.GameServer.Replay;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

/// <summary>
/// Tests for the V3BlockDump replay walker against the captured PC spawn fixture
/// (captured_pc_spawn_reassembled.bin: V3 @bit 4011, clean end @bit 4372).
/// Verifies the walker reproduces the same 11-block profile the client-side capture
/// documents, and that payload hex matches the raw payload bits.
/// </summary>
public class V3BlockDumpTests
{
    private readonly ITestOutputHelper _output;

    public V3BlockDumpTests(ITestOutputHelper output) => _output = output;

    private static byte[] LoadFixture() =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Resources", "captured_pc_spawn_reassembled.bin"));

    /// <summary>
    /// Walk the fixture's V3 content-block region (bits 4011..4372, 361 bits) exactly as
    /// the replay dump would, and assert the verified 11-block profile:
    /// consumed 13/13/13/13/11/13/13/13/13/140/106 — closing exactly at 4372.
    /// </summary>
    [Fact]
    public void WalkContentBlocks_FixtureV3Region_MatchesVerifiedProfile()
    {
        byte[] fixture = LoadFixture();
        const int v3StartBit = 4011;
        const int v3EndBit = 4372;

        var records = V3BlockDump.WalkContentBlocks(fixture, v3StartBit, v3EndBit - v3StartBit, startIndex: 0, bunchSeq: 0);

        Assert.Equal(11, records.Count);

        int[] expectedConsumed = [13, 13, 13, 13, 11, 13, 13, 13, 13, 140, 106];
        int expectedEnd = v3StartBit + expectedConsumed.Sum();
        Assert.Equal(4372, expectedEnd);

        for (int i = 0; i < records.Count; i++)
        {
            _output.WriteLine($"  Block {i,2}: type={records[i].Type,-26} consumed={records[i].ConsumedBits,4}b payload={records[i].PayloadBits,4}b hex={records[i].PayloadHex}");
            Assert.Equal(i, records[i].Index);
            Assert.Equal(expectedConsumed[i], records[i].ConsumedBits);
        }

        // Blocks 0-9 are [0][0] dynamic sub-objects, block 10 is the [0][1] actor-root.
        for (int i = 0; i < 10; i++)
            Assert.Equal("DynamicSubObject", records[i].Type);
        Assert.Equal("ActorRootNoRepLayout", records[10].Type);
    }

    /// <summary>
    /// Block 10's raw payload (88 bits) must be captured exactly — the same 11 bytes the
    /// generator writes (00 00 00 04 EE 9E 04 03 00 00 80), so the reader-side hex equals
    /// the emit-side hex for a byte-faithful block.
    /// </summary>
    [Fact]
    public void WalkContentBlocks_Block10_PayloadHexMatchesGeneratorBytes()
    {
        byte[] fixture = LoadFixture();
        var records = V3BlockDump.WalkContentBlocks(fixture, 4011, 4372 - 4011, startIndex: 0, bunchSeq: 0);

        var block10 = records[10];
        Assert.Equal(88, block10.PayloadBits);
        Assert.Equal("00000004EE9E0403000080", block10.PayloadHex);
    }
}
