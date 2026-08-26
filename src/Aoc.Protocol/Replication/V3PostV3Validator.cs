using Aoc.Protocol.Wire;

namespace Aoc.Protocol.Replication
{
    public readonly record struct V3PostV3Result
    {
        public int V3StartBit { get; init; }
        public int V3EndBit { get; init; }
        public int BlockCount { get; init; }
        public int FirstPostV3Handle { get; init; }
        public int PostV3BitsConsumed { get; init; }
        public bool HasError { get; init; }
        public bool Overflowed { get; init; }
    }

    public static class V3PostV3Validator
    {
        public static V3PostV3Result Validate(
            byte[] bunch,
            int v3StartBit,
            int maxHandle,
            int? bunchEndBit = null)
        {
            Ue5BitReader reader = new Ue5BitReader(bunch, bunch.Length * 8)
            {
                Position = v3StartBit
            };

            int blockCount = 0;
            int lastEndBit = v3StartBit;

            while (true)
            {
                ContentBlockReader.ContentBlock? block = ContentBlockReader.ReadBlock(ref reader, forceUnconditionalGuid: true);
                if (block is null)
                {
                    break;
                }
            
                blockCount++;
                lastEndBit = reader.Position;

                // The channel-actor root content block ([x][1]) is always the LAST V3 content block
                // in a SerializeNewActor bunch. UE5's actor-open handler (sub_44E4A40 via
                // sub_3F2F820) consumes the RepLayout property substream that immediately follows it
                // on the wire — those trailing bits are NOT further content blocks. Stop the
                // content-block walk here; postV3Start derives from this block's end (bit 4372 for
                // the PC spawn). This matches the client's content-block loop, which exits once the
                // channel actor's open handler has consumed the rest of the bunch.
                if (block.Value.Type == ContentBlockReader.BlockType.ActorRootNoRepLayout
                    || block.Value.Type == ContentBlockReader.BlockType.ActorRootRepLayout)
                {
                    break;
                }

                if (reader.Overflowed)
                    return new V3PostV3Result
                    {
                        V3StartBit = v3StartBit,
                        V3EndBit = lastEndBit,
                        BlockCount = blockCount,
                        HasError = true,
                        Overflowed = true
                    };
            }

            // Reader position is now after the V3 termination marker (which was consumed by ReadBlock before returning null).
            // Use current position as start of post-V3 stream.
            lastEndBit = reader.Position;
            int postV3Start = lastEndBit;
            Ue5BitReader postReader = new Ue5BitReader(bunch, bunch.Length * 8)
            {
                Position = postV3Start
            };
        
            if (bunchEndBit.HasValue)
            {
                postReader.SetBunchEnd(bunchEndBit.Value);
            }

            int firstHandle = -1;
            try
            {
                List<ActorRootReader.PropertyChange> props = ActorRootReader.DecodeProperties(ref postReader, maxHandle);
                firstHandle = props.Count > 0 ? (int)props[0].Handle : -1;
            }
            catch
            {
                // Decode failure
            }

            return new V3PostV3Result
            {
                V3StartBit = v3StartBit,
                V3EndBit = lastEndBit,
                BlockCount = blockCount,
                FirstPostV3Handle = firstHandle,
                PostV3BitsConsumed = postReader.Position - postV3Start,
                HasError = postReader.Overflowed,
                Overflowed = postReader.Overflowed
            };
        }
    }
}
