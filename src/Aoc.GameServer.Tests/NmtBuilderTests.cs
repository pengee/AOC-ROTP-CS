// Phase B — tests for the NMT bunch-building layer (wire-faithful round-trips).

using Aoc.Protocol.Wire;
using Aoc.GameServer.Net;
using Aoc.GameServer.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    public class NmtBuilderTests
    {
        // Returns a reader positioned at the opcode byte (after the header), plus the
        // decoded header. Reuses the dispatcher's authoritative header skip.
        private static Ue5BitReader ReaderAtPayload(byte[] bytes, out NmtBunchHeader header) =>  new NmtDispatcher().ParseToPayload(bytes, out header);

        [Fact]
        public void Welcome_Contains_Level_And_GameMode_And_RedirectUrl()
        {
            const string level = "/Game/Levels/Verra_World_Master";
            const string gameMode = "/Game/Blueprints/GameModes/BP_AoCGameMode";
            const string redirect = "https://ashesofcreation.com";

            Ue5BitWriter bitWriter = NmtBuilder.BuildWelcome(level, gameMode, redirect);
            byte[] bytes = bitWriter.ToArray();

            Ue5BitReader reader = ReaderAtPayload(bytes, out _);
            Assert.Equal((byte)NmtOpcode.Welcome, reader.ReadUInt8());
            Assert.Equal(level, reader.ReadFString());
            Assert.Equal(gameMode, reader.ReadFString());
            Assert.Equal(redirect, reader.ReadFString());
        }

        [Fact]
        public void ChallengeRoundTrips()
        {
            const string challenge = "50995344";

            Ue5BitWriter writer = NmtBuilder.BuildChallenge(challenge);
            byte[] bytes = writer.ToArray();

            Ue5BitReader reader = ReaderAtPayload(bytes, out _);
            Assert.Equal((byte)NmtOpcode.Challenge, reader.ReadUInt8());
            Assert.Equal(challenge, reader.ReadFString());
        }

        [Fact]
        public void NetGuidAssignRoundTrips()
        {
            var netGuid = new FIntrepidNetworkGUID { ObjectId = 0x1234ABCD, ServerId = 0x5678, Randomizer = 0x9ABCDEF0 };
            const string path = "/Game/Characters/Hero/Hero_C";

            Ue5BitWriter writer = NmtBuilder.BuildNetGuidAssign(netGuid, path);
            byte[] bytes = writer.ToArray();

            Ue5BitReader reader = ReaderAtPayload(bytes, out _);
            Assert.Equal((byte)NmtOpcode.NetGUIDAssign, reader.ReadUInt8());
            var readGuid = IntrepidNetGuid.Read(ref reader);
            Assert.Equal(netGuid.ObjectId, readGuid.ObjectId);
            Assert.Equal(netGuid.ServerId, readGuid.ServerId);
            Assert.Equal(netGuid.Randomizer, readGuid.Randomizer);
            Assert.Equal(path, reader.ReadFString());
        }

        [Fact]
        public void BunchHeaderEncodesControlOpenReliable()
        {
            // Build a Welcome that OPENS the channel (control=1, open=1) to verify
            // the header encodes control/open/reliable and a SIP chIndex of 0.
            NmtBunchContext context = new NmtBunchContext { OpensChannel = true, ChSequence = 955 };
            Ue5BitWriter writer = NmtBuilder.BuildWelcome(context, "L", "G", "R");
            byte[] bytes = writer.ToArray();

            NmtDispatcher dispatcher = new NmtDispatcher();
            NmtBunchHeader? header = dispatcher.Parse(bytes);
            Assert.NotNull(header);
            Assert.True(header!.Control);
            Assert.True(header.Open);
            Assert.True(header.Reliable);
            Assert.Equal(0u, header.ChIndex);   // chIndex written via SerializeIntPacked (SIP present)
            Assert.Equal(955, header.ChSequence);
        }

        [Fact]
        public void BunchDataBitsPatched()
        {
            const string level = "LEVEL";
            const string gameMode = "MODE";
            const string redirect = "REDIR";

            Ue5BitWriter writer = NmtBuilder.BuildWelcome(level, gameMode, redirect);
            byte[] bytes = writer.ToArray();

            NmtDispatcher dispatcher = new NmtDispatcher();
            NmtBunchHeader? header = dispatcher.Parse(bytes);
            Assert.NotNull(header);

            // Expected payload = opcode(8) + 3 ANSI FStrings.
            int expected = 8;
            foreach (string s in new[] { level, gameMode, redirect })
            {
                // int32 len + chars + NUL
                expected += 32 + (s.Length * 8) + 8;
            }

            Assert.Equal(expected, header!.BunchDataBits);
        }

        [Fact]
        public void DispatcherIdentifyReturnsOpcode()
        {
            Ue5BitWriter challenge = NmtBuilder.BuildChallenge("abc123");
            NmtDispatcher dispatcher = new NmtDispatcher();
            Assert.Equal(NmtOpcode.Challenge, dispatcher.Identify(challenge.ToArray()));

            Ue5BitWriter assign = NmtBuilder.BuildNetGuidAssign(new FIntrepidNetworkGUID { ObjectId = 42 }, "/Game/X");
            Assert.Equal(NmtOpcode.NetGUIDAssign, dispatcher.Identify(assign.ToArray()));
        }
    }
}
