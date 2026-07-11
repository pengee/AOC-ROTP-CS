// Phase B — tests for the NMT bunch-building layer (wire-faithful round-trips).

using Aoc.Protocol.Wire;
using Aoc.GameServer.Net;
using Aoc.GameServer.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

public class NmtBuilderTests
{
    // Returns a reader positioned at the opcode byte (after the header), plus the
    // decoded header. Reuses the dispatcher's authoritative header skip.
    private static Ue5BitReader ReaderAtPayload(byte[] bytes, out NmtBunchHeader hdr)
    {
        var d = new NmtDispatcher();
        return d.ParseToPayload(bytes, out hdr);
    }

    [Fact]
    public void Welcome_Contains_Level_And_GameMode_And_RedirectUrl()
    {
        const string level = "/Game/Levels/Verra_World_Master";
        const string gameMode = "/Game/Blueprints/GameModes/BP_AoCGameMode";
        const string redirect = "https://ashesofcreation.com";

        var w = NmtBuilder.BuildWelcome(level, gameMode, redirect);
        var bytes = w.ToArray();

        var r = ReaderAtPayload(bytes, out _);
        Assert.Equal((byte)NmtOpcode.Welcome, r.ReadUInt8());
        Assert.Equal(level, r.ReadFString());
        Assert.Equal(gameMode, r.ReadFString());
        Assert.Equal(redirect, r.ReadFString());
    }

    [Fact]
    public void Challenge_RoundTrips()
    {
        const string challenge = "50995344";

        var w = NmtBuilder.BuildChallenge(challenge);
        var bytes = w.ToArray();

        var r = ReaderAtPayload(bytes, out _);
        Assert.Equal((byte)NmtOpcode.Challenge, r.ReadUInt8());
        Assert.Equal(challenge, r.ReadFString());
    }

    [Fact]
    public void NetGuidAssign_RoundTrips()
    {
        const uint netGuid = 0x1234ABCD;
        const string path = "/Game/Characters/Hero/Hero_C";

        var w = NmtBuilder.BuildNetGuidAssign(netGuid, path);
        var bytes = w.ToArray();

        var r = ReaderAtPayload(bytes, out _);
        Assert.Equal((byte)NmtOpcode.NetGUIDAssign, r.ReadUInt8());
        ulong? readGuid = r.ReadSip();
        Assert.True(readGuid.HasValue);
        Assert.Equal(netGuid, (uint)readGuid.Value);
        Assert.Equal(path, r.ReadFString());
    }

    [Fact]
    public void BunchHeader_Encodes_ControlOpenReliable()
    {
        // Build a Welcome that OPENS the channel (control=1, open=1) to verify
        // the header encodes control/open/reliable and a SIP chIndex of 0.
        var ctx = new NmtBunchContext { OpensChannel = true, ChSequence = 955 };
        var w = NmtBuilder.BuildWelcome(ctx, "L", "G", "R");
        var bytes = w.ToArray();

        var d = new NmtDispatcher();
        var hdr = d.Parse(bytes);
        Assert.NotNull(hdr);
        Assert.True(hdr!.Control);
        Assert.True(hdr.Open);
        Assert.True(hdr.Reliable);
        Assert.Equal(0u, hdr.ChIndex);   // chIndex written via SerializeIntPacked (SIP present)
        Assert.Equal(955, hdr.ChSequence);
    }

    [Fact]
    public void BunchDataBits_Patched()
    {
        const string level = "LEVEL";
        const string gameMode = "MODE";
        const string redirect = "REDIR";

        var w = NmtBuilder.BuildWelcome(level, gameMode, redirect);
        var bytes = w.ToArray();

        var d = new NmtDispatcher();
        var hdr = d.Parse(bytes);
        Assert.NotNull(hdr);

        // Expected payload = opcode(8) + 3 ANSI FStrings.
        int expected = 8;
        foreach (var s in new[] { level, gameMode, redirect })
            expected += 32 + (s.Length * 8) + 8; // int32 len + chars + NUL

        Assert.Equal(expected, hdr!.BunchDataBits);
    }

    [Fact]
    public void Dispatcher_Identify_Returns_Opcode()
    {
        var chal = NmtBuilder.BuildChallenge("abc123");
        var d = new NmtDispatcher();
        Assert.Equal(NmtOpcode.Challenge, d.Identify(chal.ToArray()));

        var assign = NmtBuilder.BuildNetGuidAssign(42, "/Game/X");
        Assert.Equal(NmtOpcode.NetGUIDAssign, d.Identify(assign.ToArray()));
    }
}
