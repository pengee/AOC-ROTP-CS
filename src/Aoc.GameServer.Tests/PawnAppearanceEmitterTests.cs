// P2 Phase C (2026-10-05/06): the appearance emitter tests. The appearance block =
// [1][0] + full128 SubGUID + [bStablyNamed=1] + SIP(payloadBits) + the IDA-pinned
// terminator-envelope property section (v2, 2026-10-06: [1][SIP 65][4B][u16 32][32 zeros]
// [SIP 0][4B]; the v1 raw morph array caused the live Handle=20 disconnect). Tests: the
// 7th export leaf, the 8th/final block round-trip through the verified parser +
// ContentBlockReader + the client-grammar self-decode, and the multi-fragment split
// (each fragment <= the BunchDataBits cap; the OFF path = the proven 2-fragment run-16 shape).
using Aoc.GameServer.Net;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class PawnAppearanceEmitterTests(ITestOutputHelper output)
    {
        private static (PlayerNetGuidBlock Block, SpawnProfile Profile) MakeSpawn()
        {
            NetGuidAllocator allocator = new NetGuidAllocator();
            PlayerNetGuidBlock block = allocator.AllocatePlayerBlock("appearance-test");
            SpawnProfile profile = new()
            {
                PcChSequence = 954,
                CharacterName = "AppearanceTest",
            };
            return (block, profile);
        }

        private static List<ContentBlockReader.ContentBlock> WalkContent(byte[] content, int contentBits, out int endPos)
        {
            List<ContentBlockReader.ContentBlock> blocks = new List<ContentBlockReader.ContentBlock>();
            Ue5BitReader reader = new Ue5BitReader(content, contentBits);
            reader.SetBunchEnd(contentBits);
            // The content = SNA (384 + 296 transform bits) + the block stream; skip the SNA.
            reader.ReadBits(PawnV3BlockGenerator.SnaBits);
            while (reader.RemainingBunchBits > 1 && blocks.Count < 32)
            {
                ContentBlockReader.ContentBlock? blk;
                try
                {
                    blk = ContentBlockReader.ReadBlock(ref reader, capturePayload: true, forceUnconditionalGuid: true);
                }
                catch
                {
                    break;
                }
                if (blk is null) { break; }
                blocks.Add(blk.Value);
                if (blk.Value.HardOverflow) { break; }
            }
            endPos = reader.Position;
            return blocks;
        }

        [Fact]
        public void ExportEntries_WithAppearance_HaveCharacterAppearanceLeaf()
        {
            (PlayerNetGuidBlock block, _) = MakeSpawn();
            FIntrepidNetworkGUID pawnGuid = new()
            {
                ObjectId = block.Pawn,
                ServerId = 60,
                Randomizer = SpawnEmitters.RandomHash(block.Pawn),
            };

            List<ExportEntry> without = SpawnEmitters.BuildPawnExportEntries(pawnGuid, block, 60);
            List<ExportEntry> with = SpawnEmitters.BuildPawnExportEntries(pawnGuid, block, 60, includeAppearance: true);

            Assert.Equal(8, without.Count);
            Assert.Equal(9, with.Count);
            ExportEntry leaf = with[^1];
            Assert.True(leaf.HasPath);
            Assert.True(leaf.NoLoad);
            Assert.True(leaf.HasChecksum);
            Assert.Equal("Character Appearance", leaf.Path);
            Assert.Equal(block.Appearance, leaf.Guid.ObjectId);
            Assert.Equal(60u, leaf.Guid.ServerId);
            // The leaf's outer = the pawn actor reference (the run-6 component-leaf form).
            Assert.NotNull(leaf.Outer);
            Assert.Equal(block.Pawn, leaf.Outer.Guid.ObjectId);
            Assert.False(leaf.Outer.HasPath);
        }

        [Fact]
        public void AppearanceBlock_RoundTrips_WithTerminatorEnvelope()
        {
            (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
            (_, _, byte[] content, int contentBits) = PawnV3BlockGenerator.BuildSplit(
                block.Pawn, profile.ServerId, SpawnEmitters.RandomHash(block.Pawn), profile, block,
                includeAppearance: true);

            List<ContentBlockReader.ContentBlock> blocks = WalkContent(content, contentBits, out int endPos);

            // The 8-block stream: the A1 + 5 stably + D + the appearance block, consumed clean.
            Assert.Equal(8, blocks.Count);
            Assert.Equal(contentBits, endPos);
            ContentBlockReader.ContentBlock appearance = blocks[^1];
            Assert.Equal(ContentBlockReader.BlockType.StablyNamedSubObject, appearance.Type);
            Assert.True(appearance.StablyNamed);
            Assert.Equal(block.Appearance, appearance.SubGuid.ObjectId);
            Assert.Equal(PawnV3BlockGenerator.AppearancePayloadBits, appearance.PayloadBits);
            Assert.NotNull(appearance.PayloadBytes);

            // The payload self-decode under the IDA-pinned client grammar
            // (sub_44E4A40/sub_44E6570): [1 bit v30][SIP handle0][4B if v30]
            // [u16 pb][value][SIP next][4B if v30]... [SIP 0][4B if v30].
            byte[] pb = appearance.PayloadBytes!;
            Ue5BitReader r = new Ue5BitReader(pb, pb.Length * 8);
            r.SetBunchEnd(pb.Length * 8);
            Assert.Equal(1, r.ReadBit());
            ulong? handle = r.ReadSip();
            Assert.Equal(65ul, handle);
            Assert.Equal(0u, r.ReadUInt32());      // the discarded 4-byte word
            ushort valueBits = r.ReadUInt16();
            Assert.Equal(32u, valueBits);
            Assert.Equal(0u, r.ReadUInt32());      // the property's 32-bit zero value
            Assert.Equal(0ul, r.ReadSip());        // the terminator
            Assert.Equal(0u, r.ReadUInt32());      // the discarded post-terminator word
            Assert.True(r.RemainingBits < 8, $"payload consumed exactly, leftover={r.RemainingBits}");
        }

        [Fact]
        public void Fragments_WithAppearance_SplitUnderCap_AndMergeToSameContent()
        {
            (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();

            // The single-content build for the merge comparison.
            (_, _, byte[] content, int contentBits) = PawnV3BlockGenerator.BuildSplit(
                block.Pawn, profile.ServerId, SpawnEmitters.RandomHash(block.Pawn), profile, block,
                includeAppearance: true);

            List<byte[]> fragments = SpawnEmitters.BuildPawnSpawnFragments(block, profile, includeAppearance: true);

            // The v2 envelope (129-bit property section) adds too little to force an extra
            // fragment: the shape stays the run-16 exports-initial + content-final pair.
            Assert.Equal(2, fragments.Count);

            // Every content fragment <= the BunchDataBits cap; fragment A = the exports only.
            int mergedBits = 0;
            for (int i = 0; i < fragments.Count; i++)
            {
                byte[] bunch = fragments[i];
                Ue5BitReader reader = new Ue5BitReader(bunch, bunch.Length * 8);
                ParsedBunch? parsed = PacketParser.ParseBunchHeader(ref reader, bunch.Length * 8, enforceChannelCap: false);
                Assert.NotNull(parsed);
                Assert.True(parsed!.IsReliable);
                Assert.True(parsed.IsPartial);
                Assert.Equal(4u, parsed.Channel);
                Assert.Equal((ushort)(954 + i), parsed.CheckSequence);
                Assert.Equal("EName[102]", parsed.ChannelName);
                if (i == 0)
                {
                    Assert.True(parsed.IsControl);
                    Assert.True(parsed.IsOpen);
                    Assert.True(parsed.PartialInitial);
                    Assert.False(parsed.PartialFinal);
                }
                else
                {
                    Assert.False(parsed.IsControl);
                    Assert.False(parsed.PartialInitial);
                    Assert.Equal(i == fragments.Count - 1, parsed.PartialFinal);
                }
                Assert.True(parsed.BunchDataBits <= 7616, $"fragment {i} BDB {parsed.BunchDataBits} > 7616");
                if (i > 0)
                {
                    mergedBits += (int)parsed.BunchDataBits;
                }
            }

            // The content fragments reassemble to exactly the single-content build.
            Assert.Equal(contentBits, mergedBits);

            // The merged content still round-trips: skip the SNA, walk the reassembled blocks.
            byte[] merged = new byte[(contentBits + 7) / 8];
            int dst = 0;
            for (int i = 1; i < fragments.Count; i++)
            {
                byte[] bunch = fragments[i];
                Ue5BitReader reader = new Ue5BitReader(bunch, bunch.Length * 8);
                PacketParser.ParseBunchHeader(ref reader, bunch.Length * 8, enforceChannelCap: false);
                int bdb = (int)(i == fragments.Count - 1 ? contentBits - dst : 7616);
                for (int b = 0; b < bdb; b++)
                {
                    if (reader.ReadBit() != 0) { merged[(dst + b) >> 3] |= (byte)(1 << ((dst + b) & 7)); }
                }
                dst += bdb;
            }
            List<ContentBlockReader.ContentBlock> blocks = WalkContent(merged, contentBits, out int endPos);
            Assert.Equal(8, blocks.Count);
            Assert.Equal(contentBits, endPos);
        }

        [Fact]
        public void Fragments_WithoutAppearance_KeepRun16_TwoFragmentShape()
        {
            (PlayerNetGuidBlock block, SpawnProfile profile) = MakeSpawn();
            List<byte[]> fragments = SpawnEmitters.BuildPawnSpawnFragments(block, profile, includeAppearance: false);

            // AOC_SEND_PAWN_APPEARANCE = the proven run-16 shape: the exports-only initial +
            // the single content final (both under the cap).
            Assert.Equal(2, fragments.Count);

            Ue5BitReader reader0 = new Ue5BitReader(fragments[0], fragments[0].Length * 8);
            ParsedBunch? a = PacketParser.ParseBunchHeader(ref reader0, fragments[0].Length * 8, enforceChannelCap: false);
            Assert.NotNull(a);
            Assert.True(a!.PartialInitial);
            Assert.False(a.PartialFinal);

            Ue5BitReader reader1 = new Ue5BitReader(fragments[1], fragments[1].Length * 8);
            ParsedBunch? b = PacketParser.ParseBunchHeader(ref reader1, fragments[1].Length * 8, enforceChannelCap: false);
            Assert.NotNull(b);
            Assert.False(b!.PartialInitial);
            Assert.True(b.PartialFinal);
        }
    }
}
