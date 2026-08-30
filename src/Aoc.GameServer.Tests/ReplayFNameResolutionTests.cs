using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Step 1 of "decode the entire replay capture": the replay decode surfaces resolve FName
    /// indices to human-readable names via <see cref="FNameResolver"/>. The channel name carried
    /// by a bunch is an <c>EName[n]</c> token (from <see cref="PacketParser.ParseStaticName"/>);
    /// <see cref="ParsedBunch.ChannelNameResolved"/> resolves it, and the replay transcript
    /// (<see cref="FullReplayReader"/> -> <c>actor_class</c>) consumes that resolved form.
    /// </summary>
    public sealed class ReplayFNameResolutionTests
    {
        [Fact]
        public void ParsedBunch_ChannelNameResolved_MapsENameTokenToName()
        {
            // Lazy-loads the dictionary on first use.
            var b = new ParsedBunch { ChannelName = "EName[102]" };
            Assert.Equal("Actor", b.ChannelNameResolved);
        }

        [Fact]
        public void ParsedBunch_ChannelNameResolved_PassesThroughRealName()
        {
            // Non-hardcoded channel names are already real names; resolve passes them through.
            var b = new ParsedBunch { ChannelName = "AoCPlayerControllerBP_C" };
            Assert.Equal("AoCPlayerControllerBP_C", b.ChannelNameResolved);
        }

        [Fact]
        public void ParsedBunch_ChannelName_KeepsRawToken()
        {
            // The raw token is preserved so header-only assertions stay valid.
            var b = new ParsedBunch { ChannelName = "EName[102]" };
            Assert.Equal("EName[102]", b.ChannelName);
        }
    }
}
