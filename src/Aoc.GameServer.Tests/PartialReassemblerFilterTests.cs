// Task 2f — PartialReassembler filterNonActorChannels. The client never RCP-walks
// channels 0-2 (Control/Voice/DataStream), so when the option is on those regions must
// be skipped BEFORE a region index is assigned: RegionIndexCounter stays contiguous over
// walked actor regions, which is what the per-index diff against the client (15,247
// walked regions) aligns on.
//
// Deterministic: BunchChunk records are constructed directly over a fixed raw buffer
// (Feed copies the content bits out of raw by offset/count, so the payload bytes don't
// matter — only ContentBitCount >= 2 passes the phantom-region guards).

using Aoc.GameServer.Replay;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    public sealed class PartialReassemblerFilterTests
    {
        // 16 content bits of zeros at bit offset 0 — enough to pass the >=2 phantom guard.
        private static readonly byte[] Raw = new byte[4];

        private static BunchChunk Whole(int channel, int chSeq = 0) => new(
            channel, chSeq, Index: 0, IsReliable: true, IsOpen: false, IsClose: false,
            IsPartial: false,
            PartialInitial: false, PartialFinal: false, HasExports: false, HasMustMap: false,
            ContentStartBit: 0, ContentBitCount: 16, Kind: BunchType.ActorUpdate, ChannelName: null);

        private static BunchChunk PartialPiece(int channel, bool initial, bool final, int chSeq = 0) => new(
            channel, chSeq, Index: 0, IsReliable: true, IsOpen: false, IsClose: false,
            IsPartial: true,
            PartialInitial: initial, PartialFinal: final, HasExports: false, HasMustMap: false,
            ContentStartBit: 0, ContentBitCount: 16, Kind: BunchType.ActorReliable, ChannelName: null);

        private static List<CompletedRegion> Walk(
            bool filterNonActorChannels, params BunchChunk[] chunks)
        {
            var regions = new List<CompletedRegion>();
            var ra = new PartialReassembler(regions.Add, filterNonActorChannels);
            foreach (BunchChunk c in chunks) ra.Feed(c, Raw);
            ra.AbandonAll();
            return regions;
        }

        [Fact]
        public void Filter_SkipsChannelsBelowThree_AndKeepsRegionIndexContiguous()
        {
            var regions = Walk(
                filterNonActorChannels: true,
                Whole(0), Whole(1), Whole(2), Whole(3), Whole(5), Whole(2), Whole(7));

            // Only actor channels (>=3) emit; region indices are 0,1,2 in walk order.
            Assert.Equal(3, regions.Count);
            Assert.Equal(new[] { 3, 5, 7 }, regions.Select(r => r.Channel).ToArray());
            Assert.Equal(new[] { 0, 1, 2 }, regions.Select(r => r.RegionIndex).ToArray());
        }

        [Fact]
        public void Filter_PartialChainOnNonActorChannel_IsMergedButNotEmitted()
        {
            // A half-open chain on ch1 then a chain on ch3; both complete. The ch1 chain
            // must not consume a region index even though it was reassembled (merged).
            var regions = Walk(
                filterNonActorChannels: true,
                PartialPiece(1, initial: true, final: false),
                PartialPiece(3, initial: true, final: false),
                PartialPiece(3, initial: false, final: true),
                PartialPiece(1, initial: false, final: true),
                Whole(4));

            Assert.Equal(2, regions.Count);                    // ch3 chain + ch4 whole
            Assert.Equal(new[] { 3, 4 }, regions.Select(r => r.Channel).ToArray());
            Assert.Equal(new[] { 0, 1 }, regions.Select(r => r.RegionIndex).ToArray());
        }

        [Fact]
        public void DefaultNoFilter_KeepsAllRegionsInStreamOrder()
        {
            var regions = Walk(
                filterNonActorChannels: false,
                Whole(0), Whole(3), Whole(1), Whole(2));

            Assert.Equal(4, regions.Count);
            Assert.Equal(new[] { 0, 1, 2, 3 }, regions.Select(r => r.RegionIndex).ToArray());
            Assert.Equal(new[] { 0, 3, 1, 2 }, regions.Select(r => r.Channel).ToArray());
        }

        [Fact]
        public void Filter_WholeBunchDropsHalfOpenChainOnSameChannel()
        {
            // A whole ch3 bunch while a ch3 chain is half-open: the chain is dropped and
            // counted (protocol violation), the whole bunch still emits — filtering doesn't
            // interfere with the drop accounting.
            var regions = Walk(
                filterNonActorChannels: true,
                PartialPiece(3, initial: true, final: false),
                Whole(3));

            Assert.Single(regions);
            Assert.Equal(0, regions[0].RegionIndex);
            Assert.Equal(3, regions[0].Channel);
        }
    }
}
