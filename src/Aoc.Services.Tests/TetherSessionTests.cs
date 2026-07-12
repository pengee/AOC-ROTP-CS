using System.Collections.Generic;
using Aoc.Services.Tether;
using Xunit;

namespace Aoc.Services.Tests.Tether;

/// <summary>
/// Tests for TetherSession tag-building helpers: open session, echo, and close session.
/// </summary>
public sealed class TetherSessionTests
{
    /// <summary>
    /// Verifies that BuildOpenSessionReplyTags includes all expected auth tags:
    /// message_type_name, result, auth_token, grpc_metadata_magic_val, eac_sandbox_id, and auth_endpoint.
    /// </summary>
    [Fact]
    public void BuildOpenSessionReplyTags_ContainsAuthTags()
    {
        TetherSession session = new TetherSession();
        Dictionary<string, string> tags = session.BuildOpenSessionReplyTags();

        Assert.Equal("reply_open_session", tags["message_type_name"]);
        Assert.Equal("ok", tags["result"]);
        Assert.Equal("emulator-ics-token-deadbeef", tags["auth_token"]);
        Assert.Equal("emulator-magic", tags["grpc_metadata_magic_val"]);
        Assert.Equal("emulator-sandbox", tags["eac_sandbox_id"]);
        Assert.True(tags.ContainsKey("auth_endpoint"));
    }

    /// <summary>
    /// Verifies that BuildEchoTags mirrors the client-provided dictionary entries
    /// and then stamps the emulator magic value on top.
    /// </summary>
    [Fact]
    public void BuildEchoTags_MirrorsClient_ThenStampsAuth()
    {
        TetherSession session = new TetherSession();
        Dictionary<string, string> client = new Dictionary<string, string> { ["client_id"] = "abc" };
        Dictionary<string, string> tags = session.BuildEchoTags(client);

        Assert.Equal("abc", tags["client_id"]);
        Assert.Equal("emulator-magic", tags["grpc_metadata_magic_val"]);
    }

    /// <summary>
    /// Verifies that BuildCloseSessionReplyTags produces an ack-style reply with message_type_name = "reply_close_session".
    /// </summary>
    [Fact]
    public void BuildCloseSessionReplyTags_IsAck()
    {
        TetherSession session = new Aoc.Services.Tether.TetherSession();
        Dictionary<string, string> tags = session.BuildCloseSessionReplyTags();
        Assert.Equal("reply_close_session", tags["message_type_name"]);
    }
}
