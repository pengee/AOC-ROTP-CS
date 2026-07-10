using System.Collections.Generic;
using Xunit;

namespace Aoc.Services.Tests.Tether;

public sealed class TetherSessionTests
{
    [Fact]
    public void BuildOpenSessionReplyTags_ContainsAuthTags()
    {
        var session = new Aoc.Services.Tether.TetherSession();
        var tags = session.BuildOpenSessionReplyTags();

        Assert.Equal("reply_open_session", tags["message_type_name"]);
        Assert.Equal("ok", tags["result"]);
        Assert.Equal("emulator-ics-token-deadbeef", tags["auth_token"]);
        Assert.Equal("emulator-magic", tags["grpc_metadata_magic_val"]);
        Assert.Equal("emulator-sandbox", tags["eac_sandbox_id"]);
        Assert.True(tags.ContainsKey("auth_endpoint"));
    }

    [Fact]
    public void BuildEchoTags_MirrorsClient_ThenStampsAuth()
    {
        var session = new Aoc.Services.Tether.TetherSession();
        var client = new Dictionary<string, string> { ["client_id"] = "abc" };
        var tags = session.BuildEchoTags(client);

        Assert.Equal("abc", tags["client_id"]);
        Assert.Equal("emulator-magic", tags["grpc_metadata_magic_val"]);
    }

    [Fact]
    public void BuildCloseSessionReplyTags_IsAck()
    {
        var session = new Aoc.Services.Tether.TetherSession();
        var tags = session.BuildCloseSessionReplyTags();
        Assert.Equal("reply_close_session", tags["message_type_name"]);
    }
}
