using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Replication;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Offline oracle for the F1 possession emitter: the synthetic ch3 PC.Pawn property-change bunch
    /// must decode back to exactly one property (handle 90) carrying the emulator's pawn NetGUID in the
    /// verified 129-bit form (1 export bit + 128-bit FIntrepidNetworkGUID), and the property stream
    /// must begin at the same 17-bit offset as the genuine 2026-08-28 capture (seq=992). This mirrors
    /// how the genuine possession bunch was decoded, so the synthetic bytes are structurally faithful.
    /// </summary>
    public sealed class PossessionEmitterTests
    {
        private static (PlayerNetGuidBlock Block, SpawnProfile Profile, FIntrepidNetworkGUID ExpectedPawnGuid) MakeFixture()
        {
            PlayerNetGuidBlock block = new PlayerNetGuidBlock
            {
                Base = 0x01000000UL,
                PlayerController = 0x01000000UL,
                Pawn = 0x01000002UL,
                PlayerState = 0x01000004UL,
            };
            SpawnProfile profile = new SpawnProfile { PcChannel = 3, PcChSequence = 954, ServerId = 60, CharacterName = "TestPawn" };
            FIntrepidNetworkGUID expected = new()
            {
                ObjectId = block.Pawn,
                ServerId = profile.ServerId,
                Randomizer = SpawnEmitters.RandomHash(block.Pawn),
            };
            return (block, profile, expected);
        }

        [Fact]
        public void ContentDecodesToHandle90PawnGuid()
        {
            (PlayerNetGuidBlock block, SpawnProfile profile, FIntrepidNetworkGUID expected) = MakeFixture();
            (byte[] content, int contentBits) = PossessionEmitter.BuildContent(block, profile);
            Assert.Equal(173, contentBits); // 17 prefix + 11 handle + 16 SIP + 1 export + 128 GUID

            Ue5BitReader r = new Ue5BitReader(content, contentBits);
            r.Position = 17; // skip the 17-bit V3 property-block header
            r.SetBunchEnd(contentBits);
            List<ActorRootReader.PropertyChange> props = ActorRootReader.DecodeProperties(ref r, 2048, contentBits);

            Assert.Single(props);
            ActorRootReader.PropertyChange p = props[0];
            Assert.Equal(90u, p.Handle);
            Assert.Equal(129u, p.PayloadBits);

            Ue5BitReader gr = new Ue5BitReader(p.RawValue, p.RawValue.Length * 8);
            int exportBit = gr.ReadBit();
            Assert.Equal(1, exportBit);
            FIntrepidNetworkGUID guid = IntrepidNetGuid.Read(ref gr);
            Assert.Equal(expected.ObjectId, guid.ObjectId);
            Assert.Equal(expected.ServerId, guid.ServerId);
            Assert.Equal(expected.Randomizer, guid.Randomizer);
        }

        [Fact]
        public void PropertyStreamStartsAtOffset17LikeCapture()
        {
            // The genuine 2026-08-28 possession bunch (seq=992) has its property stream at offset 17
            // within the chunk content. The synthetic content must match that layout so the live client
            // parses it identically.
            (PlayerNetGuidBlock block, SpawnProfile profile, _) = MakeFixture();
            (byte[] content, int contentBits) = PossessionEmitter.BuildContent(block, profile);

            bool foundAt17 = false;
            for (int off = 0; off <= 32; off++)
            {
                try
                {
                    Ue5BitReader r = new Ue5BitReader(content, contentBits)
                    {
                        Position = off
                    };
                    r.SetBunchEnd(contentBits);
                    List<ActorRootReader.PropertyChange> props = ActorRootReader.DecodeProperties(ref r, 2048, contentBits);
                    if (props.Count == 1 && props[0].Handle == 90 && props[0].PayloadBits == 129)
                    {
                        foundAt17 = (off == 17);
                        break;
                    }
                }
                catch { /* skip misaligned */ }
            }
            Assert.True(foundAt17, "PC.Pawn property must be found at offset 17, matching the genuine capture");
        }

        [Fact]
        public void FullBunchParsesAsDeltaOnPcChannelWithPawnGuid()
        {
            (PlayerNetGuidBlock block, SpawnProfile profile, FIntrepidNetworkGUID expected) = MakeFixture();
            byte[] bunch = PossessionEmitter.Build(block, profile, (ushort)((profile.PcChSequence + 3) & 0x3FF));
            Assert.True(bunch.Length > 0);

            // Parse the emitted bunch's OWN header (not just the content) to confirm it is a
            // non-open, reliable, non-control delta on the PC channel sequenced right after the open.
            int totalBits = bunch.Length * 8;
            Ue5BitReader r = new Ue5BitReader(bunch, totalBits);
            ParsedBunch? parsed = PacketParser.ParseBunchHeader(ref r, totalBits);
            Assert.NotNull(parsed);
            Assert.False(parsed!.IsControl);
            Assert.False(parsed.IsOpen);          // delta, not an actor-open
            Assert.True(parsed.IsReliable);
            Assert.Equal(3u, parsed.Channel);     // PC channel
            // Round 38: the PC open now occupies [+0, +1] as a partial window; possession = +2.
            Assert.Equal((ushort)((profile.PcChSequence + 3) & 0x3FF), parsed.CheckSequence); // r47: the baked-seq law (pc+3 with the warm-up at pc+2)
            Assert.Equal("EName[102]", parsed.ChannelName); // Actor

            // Extract the bunch content and decode the property stream from the 17-bit V3 header.
            Assert.Equal(173u, parsed.BunchDataBits);
            byte[] content = new byte[(parsed.BunchDataBits + 7) / 8];
            Ue5BitReader cr = new Ue5BitReader(bunch, totalBits) { Position = parsed.DataStartBit };
            for (int i = 0; i < parsed.BunchDataBits; i++)
                content[i >> 3] |= (byte)((cr.ReadBit() & 1) << (i & 7));

            Ue5BitReader dr = new Ue5BitReader(content, (int)parsed.BunchDataBits)
            {
                Position = 17
            };
            dr.SetBunchEnd((int)parsed.BunchDataBits);
            List<ActorRootReader.PropertyChange> props = ActorRootReader.DecodeProperties(ref dr, 2048, (int)parsed.BunchDataBits);
            Assert.Single(props);
            Assert.Equal(90u, props[0].Handle);
            Assert.Equal(129u, props[0].PayloadBits);
            Ue5BitReader gr = new Ue5BitReader(props[0].RawValue, props[0].RawValue.Length * 8);
            Assert.Equal(1, gr.ReadBit());
            FIntrepidNetworkGUID guid = IntrepidNetGuid.Read(ref gr);
            Assert.Equal(expected.ObjectId, guid.ObjectId);
            Assert.Equal(expected.ServerId, guid.ServerId);
            Assert.Equal(expected.Randomizer, guid.Randomizer);
        }
    }
}
