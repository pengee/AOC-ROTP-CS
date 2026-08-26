using System.Collections.Generic;
using Aoc.Services.Tether;
using Xunit;

namespace Aoc.Services.Tests.Tether
{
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

            Assert.Equal(ProtocolStrings.TetherMessageTypes.TetherReplyOpenSession, tags[ProtocolStrings.TetherTagKeys.MessageTypeName]);
            Assert.Equal("ok", tags[ProtocolStrings.TetherTagKeys.Result]);
            Assert.Equal(ProtocolStrings.StubAuthToken, tags[ProtocolStrings.TetherTagKeys.AuthToken]);
            Assert.Equal(ProtocolStrings.GrpcMetadataMagicVal, tags[ProtocolStrings.TetherTagKeys.GrpcMetadataMagicVal]);
            Assert.Equal(ProtocolStrings.EacSandboxId, tags[ProtocolStrings.TetherTagKeys.EacSandboxId]);
            Assert.True(tags.ContainsKey(ProtocolStrings.TetherTagKeys.AuthEndpoint));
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
            Assert.Equal(ProtocolStrings.GrpcMetadataMagicVal, tags[ProtocolStrings.TetherTagKeys.GrpcMetadataMagicVal]);
        }

        /// <summary>
        /// Verifies that BuildCloseSessionReplyTags produces an ack-style reply with message_type_name = "reply_close_session".
        /// </summary>
        [Fact]
        public void BuildCloseSessionReplyTags_IsAck()
        {
            TetherSession session = new TetherSession();
            Dictionary<string, string> tags = session.BuildCloseSessionReplyTags();
            Assert.Equal(ProtocolStrings.TetherMessageTypes.TetherReplyCloseSession, tags[ProtocolStrings.TetherTagKeys.MessageTypeName]);
        }
    }
}
