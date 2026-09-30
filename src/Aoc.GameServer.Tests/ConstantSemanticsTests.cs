using Aoc.GameServer.Replay;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Phase 5 item 6 (2026-09-22): asserted snapshots of the capture-derived constant-region
    /// verdicts (the decode evidence in Debugging/output/constant_semantics_*.txt, produced by
    /// <see cref="ConstantSemanticsDiag"/>).
    ///
    /// Verdicts snapshot here:
    ///  1. The pawn opens carry NO post-SNA residual — the walk from the transform end
    ///     (T=680: GUIDs 384 + the full 296-bit transform loc+rot+scale) consumes the whole
    ///     region exactly as 7 V3 blocks (A1 root + 5×S + D). The old "residual 127b +
    ///     V3 at 807" interpretation (PawnSpawnTopologyTests, 2026-08-16) is overturned: a
    ///     walk from T+127 lands on garbage. The pawn V3 topology = the same shape as the
    ///     PC open (A1 root property block + sub-objects from the transform end).
    ///  2. A valid PlayerState open (ch130, the real PS archetype 0xC3E8EE6168429C0D) has
    ///     zero-run=0 at T and an exact 2-block walk — the PS-family 3-bit runs in the
    ///     regenerated genuine_tail_sweep are misparse artifacts, not real tails.
    ///  3. The PC 40-bit post-transform tail is REAL and required: the walk from T+40 is
    ///     exact (A1 519 + D), the walk from T is garbage, and the live client consumed
    ///     exactly those 40 bits (2026-08-24 x64dbg, 2026-08-23_postSNA_trace.md). The
    ///     reader is unattributed (the vtable+1000 suspect sub_3F1C7D0 = a flag-setter,
    ///     zero bunch reads — overturned 2026-09-22). PostTransformTailBits=40 stays;
    ///     retirement is NOT safe.
    /// </summary>
    public class ConstantSemanticsTests
    {
        private static readonly string FixturePath =
            Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");

        [Fact]
        public void PawnV3_Ch78_WalkFromTransformEnd_ExactSevenBlocks()
        {
            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);
            var open = ConstantSemanticsDiag.ExtractOpen(replay!, 78);
            Assert.True(open is not null, "no ch78 open chain");

            byte[] content = open!.Region.Content;
            int contentBits = open.Region.ContentBits;
            var snaReader = new Ue5BitReader(content, content.Length * 8);
            snaReader.SetBunchEnd(contentBits);
            var sna = SpawnHeaderReader.ReadSerializeNewActor(ref snaReader);
            Assert.True(sna.Transform.Rotation.Has, "pawn SNA transform must carry rot");
            Assert.True(sna.Transform.Scale.Has, "pawn SNA transform must carry scale");
            Assert.Equal(680, snaReader.Position); // 384 GUIDs + 296-bit transform, no residual

            var (blocks, endPos) = ConstantSemanticsDiag.WalkFrom(content, contentBits, 680, force: true);
            Assert.Equal(7, blocks.Count);
            Assert.Equal(contentBits, endPos); // the walk consumes the region exactly
            Assert.Equal(ContentBlockReader.BlockType.ActorRootRepLayout, blocks[0].Type);
            // the 6 sub-object blocks share the pawn-relative stride-2 GUID pattern
            for (int i = 1; i < blocks.Count; i++)
                Assert.NotEqual(0UL, blocks[i].SubGuid.ObjectId);
        }

        [Fact]
        public void PawnState_Ch130_WalkFromTransformEnd_ExactTwoBlocks()
        {
            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);
            var open = ConstantSemanticsDiag.ExtractOpen(replay!, 130);
            Assert.True(open is not null, "no ch130 open chain");

            byte[] content = open!.Region.Content;
            int contentBits = open.Region.ContentBits;
            var snaReader = new Ue5BitReader(content, content.Length * 8);
            snaReader.SetBunchEnd(contentBits);
            var sna = SpawnHeaderReader.ReadSerializeNewActor(ref snaReader);
            Assert.Equal(0xC3E8EE6168429C0DUL, sna.Archetype.ObjectId); // the real PS archetype
            Assert.Equal(487, snaReader.Position);

            var (blocks, endPos) = ConstantSemanticsDiag.WalkFrom(content, contentBits, 487, force: true);
            Assert.Equal(2, blocks.Count);
            Assert.Equal(contentBits, endPos); // zero-run=0; the walk consumes the region exactly
            Assert.Equal(ContentBlockReader.BlockType.ActorRootRepLayout, blocks[0].Type);
        }

        [Fact]
        public void Pc_Ch3_WalkFromTransformEndPlus40_ExactTwoBlocks()
        {
            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);
            var open = ConstantSemanticsDiag.ExtractOpen(replay!, 3);
            Assert.True(open is not null, "no ch3 open chain");

            byte[] content = open!.Region.Content;
            int contentBits = open.Region.ContentBits;
            var snaReader = new Ue5BitReader(content, content.Length * 8);
            snaReader.SetBunchEnd(contentBits);
            _ = SpawnHeaderReader.ReadSerializeNewActor(ref snaReader);
            Assert.Equal(468, snaReader.Position); // 384 GUIDs + 84-bit transform

            // from T: garbage — from T+40 (the 40-bit tail): the exact 2-block walk
            var (bad, _) = ConstantSemanticsDiag.WalkFrom(content, contentBits, 468, force: true);
            Assert.NotEqual(2, bad.Count);
            var (blocks, endPos) = ConstantSemanticsDiag.WalkFrom(content, contentBits, 508, force: true);
            Assert.Equal(2, blocks.Count);
            Assert.Equal(contentBits, endPos);
            Assert.Equal(ContentBlockReader.BlockType.ActorRootRepLayout, blocks[0].Type);
        }
    }
}
