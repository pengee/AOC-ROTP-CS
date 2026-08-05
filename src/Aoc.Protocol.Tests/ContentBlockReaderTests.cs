using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.Protocol.Tests;

/// <summary>
/// Tests for ContentBlockReader against the captured PC spawn fixture.
///
/// Verified against captured_pc_spawn_reassembled.bin (608B, V3 @bit 4011, clean end @bit 4372):
///   Blocks 0-8: [0][0] dynamic sub-object stubs (13 bits each)
///   Block 4:    [0][0] SIP(1) stably=1 (11 bits, no bNew/hasPayload)
///   Block 9:    [0][0] + full 128-bit GUID + stably=0 + bNew=1 + classByte 0xEE (140 bits)
///   Block 10:   [0][1] actor-root + SIP(88) + 88-bit payload (106 bits)
///   Total: 11 blocks, clean parse ends at bit 4372.
/// </summary>
public class ContentBlockReaderTests
{
    private readonly ITestOutputHelper _output;

    public ContentBlockReaderTests(ITestOutputHelper output) => _output = output;

    private static byte[] LoadFixture() =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Resources", "captured_pc_spawn_reassembled.bin"));

    /// <summary>
    /// Verify that ContentBlockReader parses all 11 blocks from the fixture without overflow
    /// and ends at bit 4372 (matching the verified WalkOneBlock boundaries).
    /// </summary>
    [Fact]
    public void ReadBlocks_ParsesAllBlocks()
    {
        byte[] payload = LoadFixture();
        var r = new Ue5BitReader(payload, payload.Length * 8);

        SkipToV3Start(ref r);
        int v3Start = r.Position;
        Assert.Equal(4011, v3Start);

        // Set bunch end: V3 content-block region ends at bit 4372 (clean parse)
        r.SetBunchEnd(4372);

        int blockCount = 0;
        while (true)
        {
            var block = ContentBlockReader.ReadBlock(ref r);
            if (block == null) break;
            var b = block.Value;
            _output.WriteLine($"  Block {blockCount,2}: type={b.Type,-26} @bit {b.StartBit,-5} consumed={b.ConsumedBits,4}b subGuid={b.SubGuid.ObjectId,-20} stably={b.StablyNamed,-5} bNew={b.BNew,-5} classIdx={b.ClassObjId,-5} payload={b.PayloadBits}b");
            blockCount++;
        }

        // Should parse without overflow and end at bit 4372
        Assert.False(r.Overflowed, $"Reader overflowed after {blockCount} blocks");
        Assert.Equal(11, blockCount);
        Assert.Equal(4372, r.Position);
        _output.WriteLine($"Total blocks: {blockCount}, final position: bit {r.Position}");
    }

    /// <summary>
    /// Verify block 9 has a full 128-bit GUID (Obj=169435597217, Srv=983040, Rnd=532217856).
    /// Block 9 is the only bNew=1 block in the fixture and is the only one that reads
    /// a 128-bit full GUID (the SIP value 311888 > 65535 triggers the full-GUID path).
    /// </summary>
    [Fact]
    public void Block9_HasFullGuid()
    {
        byte[] payload = LoadFixture();
        var r = new Ue5BitReader(payload, payload.Length * 8);

        SkipToV3Start(ref r);
        r.SetBunchEnd(4372);

        // Walk blocks 0-8 to reach block 9
        for (int i = 0; i < 9; i++)
        {
            var block = ContentBlockReader.ReadBlock(ref r);
            Assert.NotNull(block);
            Assert.Equal(ContentBlockReader.BlockType.DynamicSubObject, block.Value.Type);
        }

        // Block 9
        var block9 = ContentBlockReader.ReadBlock(ref r);
        Assert.NotNull(block9);
        Assert.Equal(ContentBlockReader.BlockType.DynamicSubObject, block9.Value.Type);
        Assert.False(block9.Value.StablyNamed);
        Assert.True(block9.Value.BNew);
        Assert.Equal(169435597217UL, block9.Value.SubGuid.ObjectId);
        Assert.Equal(983040u, block9.Value.SubGuid.ServerId);
        Assert.Equal(532217856u, block9.Value.SubGuid.Randomizer);
        Assert.Equal(0xEEUL, block9.Value.ClassObjId);
        Assert.Equal(140, block9.Value.ConsumedBits);
        _output.WriteLine($"  Block 9 GUID: Obj={block9.Value.SubGuid.ObjectId} Srv={block9.Value.SubGuid.ServerId} Rnd={block9.Value.SubGuid.Randomizer}");
    }

    /// <summary>
    /// Verify that ReadBlock returns null when fewer than 2 bits remain.
    /// </summary>
    [Fact]
    public void ReadBlock_ReturnsNullAtStreamEnd()
    {
        byte[] payload = LoadFixture();
        var r = new Ue5BitReader(payload, payload.Length * 8);

        SkipToV3Start(ref r);
        r.SetBunchEnd(4372);

        // Consume all blocks
        while (ContentBlockReader.ReadBlock(ref r) != null) { }

        // Next call should return null
        var block = ContentBlockReader.ReadBlock(ref r);
        Assert.Null(block);
    }

    /// <summary>
    /// Verify stub blocks 0-8 have the correct small SIP sub-guid indices.
    /// </summary>
    [Fact]
    public void StubBlocks_HaveCorrectSipIndices()
    {
        byte[] payload = LoadFixture();
        var r = new Ue5BitReader(payload, payload.Length * 8);

        SkipToV3Start(ref r);
        r.SetBunchEnd(4372);

        // Expected sub-guid indices: 0, 0, 0, 63, 1, 0, 0, 0, 33 (blocks 0-8)
        int[] expectedIndices = { 0, 0, 0, 63, 1, 0, 0, 0, 33 };
        for (int i = 0; i < 9; i++)
        {
            var block = ContentBlockReader.ReadBlock(ref r);
            Assert.NotNull(block);
            Assert.Equal(ContentBlockReader.BlockType.DynamicSubObject, block.Value.Type);
            Assert.Equal(expectedIndices[i], (int)block.Value.SubGuid.ObjectId);
            Assert.Equal(i == 4, block.Value.StablyNamed); // Block 4: stably=1, others: stably=0
            Assert.False(block.Value.BNew);
            if (i == 3) Assert.Equal(13, block.Value.ConsumedBits); // SIP(63) = 8 bits, same as SIP(0)
            else if (i == 4) Assert.Equal(11, block.Value.ConsumedBits); // stably=1, 11 bits
            else Assert.Equal(13, block.Value.ConsumedBits);
        }
    }

    /// <summary>
    /// Verify that ReadBlock(capturePayload: true) captures the raw payload bytes of
    /// the fixture's actor-root block 10 — the 88 bits written as
    /// 00 00 00 04 EE 9E 04 03 00 00 80 — and reports PayloadBits == 88.
    /// </summary>
    [Fact]
    public void ReadBlocks_CapturesActorRootPayloadBytes()
    {
        byte[] payload = LoadFixture();
        var r = new Ue5BitReader(payload, payload.Length * 8);

        SkipToV3Start(ref r);
        r.SetBunchEnd(4372);

        ContentBlockReader.ContentBlock? last = null;
        while (true)
        {
            var block = ContentBlockReader.ReadBlock(ref r, capturePayload: true);
            if (block is null) break;
            last = block;
        }

        // Block 10 (the last block in the fixture)
        Assert.NotNull(last);
        Assert.Equal(ContentBlockReader.BlockType.ActorRootNoRepLayout, last.Value.Type);
        Assert.Equal(88, last.Value.PayloadBits);
        Assert.NotNull(last.Value.PayloadBytes);
        byte[] expected = [0x00, 0x00, 0x00, 0x04, 0xEE, 0x9E, 0x04, 0x03, 0x00, 0x00, 0x80];
        Assert.Equal(expected, last.Value.PayloadBytes);
    }

    /// <summary>
    /// Verify that ReadBlock(capturePayload: true) captures payload bytes for a
    /// [0][0] dynamic sub-object with hasPayload=1 (the SIP(payloadBits)+bits path).
    /// </summary>
    [Fact]
    public void ReadBlock_CapturesDynamicSubObjectPayloadBytes()
    {
        Ue5BitWriter w = new(64);
        w.WriteBits(0b00, 2);   // [0][0] header: isChannelActor=0, hasRep=0
        w.WriteSip(5);          // sub-guid index 5
        w.WriteBit(0);          // stably=0
        w.WriteBit(0);          // bNew=0
        w.WriteBit(1);          // hasPayload=1
        w.WriteSip(16);         // payloadBits=16
        byte[] payload = [0xAB, 0xCD];
        for (int i = 0; i < 16; i++)
            w.WriteBit((payload[i >> 3] >> (i & 7)) & 1);

        var r = new Ue5BitReader(w.ToArray());
        var block = ContentBlockReader.ReadBlock(ref r, capturePayload: true);

        Assert.NotNull(block);
        Assert.Equal(ContentBlockReader.BlockType.DynamicSubObject, block.Value.Type);
        Assert.Equal(16, block.Value.PayloadBits);
        Assert.NotNull(block.Value.PayloadBytes);
        Assert.Equal(payload, block.Value.PayloadBytes);
    }

    // ─── Helpers ───

    private static void SkipToV3Start(ref Ue5BitReader r)
    {
        r.ReadBit(); // bHasRepLayoutExport
        uint numGuids = r.ReadUInt32();
        for (int i = 0; i < numGuids; i++) SkipExport(ref r);
        ReadFullGuid(ref r); ReadFullGuid(ref r); ReadFullGuid(ref r); // SNA
        if (r.ReadBit() != 0 && r.ReadBit() != 0)
        {
            uint bits = r.ReadSerializeInt(25);
            r.ReadBits((int)bits * 3);
        }
        r.ReadBit(); r.ReadBit(); r.ReadBit(); // flags
    }

    private static void SkipExport(ref Ue5BitReader r)
    {
        var g = ReadFullGuid(ref r);
        if (g.ObjectId == 0) return;
        int flags = r.ReadUInt8();
        if ((flags & 1) != 0)
        {
            SkipExport(ref r);
            r.ReadFString();
            if ((flags & 4) != 0) r.ReadUInt32();
        }
    }

    private static ContentBlockReader.NetworkGuid ReadFullGuid(ref Ue5BitReader r)
    {
        uint objLo = (uint)r.ReadBits(32);
        uint objHi = (uint)r.ReadBits(32);
        uint serverId = (uint)r.ReadBits(32);
        uint randomizer = (uint)r.ReadBits(32);
        return new ContentBlockReader.NetworkGuid
        {
            ObjectId = objLo | ((ulong)objHi << 32),
            ServerId = serverId,
            Randomizer = randomizer,
        };
    }
}
