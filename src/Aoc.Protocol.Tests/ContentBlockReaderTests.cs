using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.Protocol.Tests
{
    /// <summary>
    /// Tests for <see cref="ContentBlockReader"/> against the captured PC spawn fixture
    /// (<c>captured_pc_spawn_reassembled.bin</c>, 608 B = 4864 bits, true bunch length 4859).
    ///
    /// PROVENANCE: T2.5 — grammar from IDA of AOCClient-Win64-Shipping.exe
    /// (<c>sub_3F2C340</c> ReadContentBlockHeader, <c>sub_3F2DA40</c> ReadContentBlockPayload);
    /// bit offsets from T0 (the capture itself). Full write-up:
    /// <c>Debugging/output/T2.5_content_block_region.md</c>.
    ///
    /// The V3 content-block region of this fixture runs <b>4126..4372</b> and holds exactly
    /// TWO blocks. The historical "11 blocks from bit 4011" profile was a misparse: the old
    /// reader skipped the payload SIP on stably-named / bNew / no-payload blocks, which let it
    /// consume the tail of the un-modelled 197-bit spawn-info section (3929..4126) as nine
    /// 13-bit pseudo-blocks. Under the client grammar the minimum block is 20 bits, so nine
    /// blocks cannot fit in those 115 bits at all.
    ///
    /// 4126 is not a fitted constant: sweeping every start bit in 3929..4300 under the client
    /// grammar, it is the unique non-trivial start whose walk closes exactly on 4372 and ends
    /// on the independently verified actor-root block.
    /// </summary>
    public class ContentBlockReaderTests
    {
        /// <summary>First bit of the fixture's V3 content-block region (see class remarks).</summary>
        private const int V3RegionStart = 4126;

        /// <summary>One past the last bit of the region — the bunch's content end.</summary>
        private const int V3RegionEnd = 4372;

        /// <summary>Bit where the export section + the three 128-bit spawn NetGUIDs end.</summary>
        private const int SpawnInfoStart = 3929;

        private readonly ITestOutputHelper _output;

        public ContentBlockReaderTests(ITestOutputHelper output) => _output = output;

        private static byte[] LoadFixture() =>
            File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Resources", "captured_pc_spawn_reassembled.bin"));

        private static Ue5BitReader OpenRegion(byte[] payload)
        {
            var r = new Ue5BitReader(payload, payload.Length * 8) { Position = V3RegionStart };
            r.SetBunchEnd(V3RegionEnd);
            return r;
        }

        /// <summary>
        /// The region walks as exactly two blocks and closes on 4372 with no overflow.
        /// </summary>
        [Fact]
        public void FixtureV3Region_WalksAsTwoBlocks_ClosingExactlyOnRegionEnd()
        {
            var r = OpenRegion(LoadFixture());

            var blocks = new List<ContentBlockReader.ContentBlock>();
            while (ContentBlockReader.ReadBlock(ref r, capturePayload: true) is { } b)
            {
                _output.WriteLine($"  block {blocks.Count}: @{b.StartBit} {b.Type} consumed={b.ConsumedBits}b " +
                                  $"deleted={b.ObjectDeleted} payload={b.PayloadBits}b");
                blocks.Add(b);
            }

            Assert.False(r.Overflowed);
            Assert.Equal(2, blocks.Count);
            Assert.Equal([140, 106], blocks.Select(b => b.ConsumedBits));
            Assert.Equal(V3RegionEnd, r.Position);
        }

        /// <summary>
        /// Block 0 is a dynamic sub-object DESTROY: full 128-bit IntrepidNetGuid, bStablyNamed=0,
        /// bDeleted=1, then a raw CloseReason byte — and nothing else, because
        /// ReadContentBlockPayload short-circuits to SetData(0) for a deleted object.
        /// 2 + 128 + 1 + 1 + 8 = 140 bits.
        ///
        /// The old reader consumed the same 140 bits as bNew=1 + a class-GUID SIP byte
        /// (0xEE -> 119). Identical width, different meaning — which is why the old walk still
        /// happened to land on the actor-root block.
        /// </summary>
        [Fact]
        public void FixtureBlock0_IsSubObjectDestroy_WithFullGuidAndCloseReason()
        {
            var r = OpenRegion(LoadFixture());

            var block = ContentBlockReader.ReadBlock(ref r, capturePayload: true);

            Assert.NotNull(block);
            var b = block.Value;
            Assert.Equal(ContentBlockReader.BlockType.DynamicSubObject, b.Type);
            Assert.Equal(V3RegionStart, b.StartBit);
            Assert.Equal(140, b.ConsumedBits);

            Assert.Equal(169435597217UL, b.SubGuid.ObjectId);
            Assert.Equal(983040u, b.SubGuid.ServerId);
            Assert.Equal(532217856u, b.SubGuid.Randomizer);

            Assert.False(b.StablyNamed);
            Assert.True(b.ObjectDeleted);
            Assert.Equal(0xEE, b.CloseReason);

            // A deleted object carries no class/outer GUID and no payload size.
            Assert.Equal(0UL, b.ClassGuid.ObjectId);
            Assert.Equal(0UL, b.OuterGuid.ObjectId);
            Assert.Equal(0, b.PayloadBits);
            Assert.Null(b.PayloadBytes);
        }

        /// <summary>
        /// Block 1 is the actor root: [bHasRepLayout=0][bIsActor=1] + SIP(88) (two bytes,
        /// 0xB1 0x00) + 88 payload bits, closing exactly on the region end.
        /// The payload hex is unchanged from the historical profile — only the number of
        /// blocks preceding it changed.
        /// </summary>
        [Fact]
        public void FixtureBlock1_IsActorRoot_With88BitPayload()
        {
            var r = OpenRegion(LoadFixture());

            Assert.NotNull(ContentBlockReader.ReadBlock(ref r, capturePayload: true));
            var block = ContentBlockReader.ReadBlock(ref r, capturePayload: true);

            Assert.NotNull(block);
            var b = block.Value;
            Assert.Equal(ContentBlockReader.BlockType.ActorRootNoRepLayout, b.Type);
            Assert.Equal(4266, b.StartBit);
            Assert.Equal(106, b.ConsumedBits);
            Assert.Equal(88, b.PayloadBits);

            byte[] expected = [0x00, 0x00, 0x00, 0x04, 0xEE, 0x9E, 0x04, 0x03, 0x00, 0x00, 0x80];
            Assert.Equal(expected, b.PayloadBytes);

            // 4266 + 2 header + 16 SIP + 88 payload = 4372.
            Assert.Equal(V3RegionEnd, r.Position);
        }

        /// <summary>
        /// Regression guard for the misparse this profile replaced: starting the walk at the
        /// historical 4011 lands inside the spawn-info section, and the client grammar desyncs
        /// there — it decodes a nonsense payload size far larger than the whole region.
        /// If a future change makes 4011 walk cleanly, the region-start analysis in
        /// Debugging/output/T2.5_content_block_region.md needs revisiting.
        /// </summary>
        [Fact]
        public void LegacyStart4011_IsInsideSpawnInfo_AndDesyncsUnderClientGrammar()
        {
            byte[] payload = LoadFixture();
            var r = new Ue5BitReader(payload, payload.Length * 8) { Position = 4011 };
            r.SetBunchEnd(V3RegionEnd);

            bool sawImpossiblePayload = false;
            while (ContentBlockReader.ReadBlock(ref r, capturePayload: true) is { } b)
            {
                if (b.PayloadBits > V3RegionEnd - 4011) sawImpossiblePayload = true;
                if (b.ConsumedBits == 0) break;
            }

            Assert.True(sawImpossiblePayload,
                "expected the 4011 walk to decode a payload size larger than the entire region");
        }

        /// <summary>
        /// ReadBlock returns null once fewer than 2 bits remain in the bunch.
        /// </summary>
        [Fact]
        public void ReadBlock_ReturnsNullAtStreamEnd()
        {
            var r = OpenRegion(LoadFixture());

            while (ContentBlockReader.ReadBlock(ref r) != null) { }

            Assert.Null(ContentBlockReader.ReadBlock(ref r));
            Assert.Equal(V3RegionEnd, r.Position);
        }

        /// <summary>
        /// Documents the prologue accounting behind <see cref="V3RegionStart"/>: the export
        /// section plus the three 128-bit spawn NetGUIDs end at bit 3929, leaving a 197-bit
        /// spawn-info tail (transform / velocity, layout not yet recovered) before the blocks.
        /// The old <c>SkipToV3Start</c> helper modelled that tail as 82 bits, which is where
        /// the bogus 4011 start came from.
        /// </summary>
        [Fact]
        public void Prologue_ExportsAndSpawnGuids_EndAt3929()
        {
            byte[] payload = LoadFixture();
            var r = new Ue5BitReader(payload, payload.Length * 8);

            Assert.Equal(0, r.ReadBit());          // bHasRepLayoutExport
            Assert.Equal(3u, r.ReadUInt32());      // NumGuids
            for (int i = 0; i < 3; i++) SkipExport(ref r);
            Assert.Equal(3545, r.Position);

            var actorGuid = ReadFullGuid(ref r);
            ReadFullGuid(ref r);                   // archetype
            ReadFullGuid(ref r);                   // level

            Assert.Equal(10341530UL, actorGuid.ObjectId);
            Assert.Equal(SpawnInfoStart, r.Position);
            Assert.Equal(197, V3RegionStart - r.Position);
        }

        // ─── Helpers ───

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
}
