using Aoc.Services;
using Grpc.Core;
using Grpc.Net.Client;
using IcsAuth;
using IcsCommon;
using IcsLauncher;
using IcsTether;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Aoc.Server.Tests
{
    /// <summary>
    /// Integration tests that verify the full emulator host wiring: Auth, Launcher, and Tether
    /// gRPC services are correctly registered and respond through WebApplicationFactory.
    /// </summary>
    public class HostGrpcTests : IClassFixture<WebApplicationFactory<Program>>
    {
        // The WebApplicationFactory that boots the emulator host for in-process testing.
        private readonly WebApplicationFactory<Program> _factory;

        /// <summary>
        /// Creates a HostGrpcTests with the given WebApplicationFactory host.
        /// </summary>
        /// <param name="factory">The WebApplicationFactory Program that provides the test host server.</param>
        public HostGrpcTests(WebApplicationFactory<Program> factory) => _factory = factory;

        /// <summary>
        /// Creates a GrpcChannel connected to the test host server, using the factory's
        /// custom HTTP handler to route requests in-process without a real socket.
        /// </summary>
        /// <returns>A GrpcChannel configured to connect to the test host's base address.</returns>
        private GrpcChannel CreateChannel() => GrpcChannel.ForAddress(_factory.Server.BaseAddress, new GrpcChannelOptions { HttpHandler = _factory.Server.CreateHandler()});

        /// <summary>
        /// Verifies that the Auth service's ProcessUnaryAuthBeginRequest returns success
        /// with an "emu" tag in SystemData when called through the full host wiring.
        /// </summary>
        [Fact]
        public async Task Auth_begin_returns_success_with_emu_tag()
        {
            using GrpcChannel channel = CreateChannel();
            AuthService.AuthServiceClient client = new AuthService.AuthServiceClient(channel);

            UnaryAuthBeginReply? reply = await client.ProcessUnaryAuthBeginRequestAsync(new UnaryAuthBeginRequest());

            Assert.Equal(AuthResultCode.Success, reply.ResultCode);
            Assert.True(reply.SystemData.Tags.TryGetValue("emu", out string? tag));
            Assert.Equal("true", tag);
        }

        /// <summary>
        /// Verifies that the Launcher service's GetGameClientConnectionInfos returns a launch
        /// args string containing the local emulator address (127.0.0.1:7229) through the full host wiring.
        /// </summary>
        [Fact]
        public async Task Launcher_connection_infos_points_at_local_emulator()
        {
            using GrpcChannel channel = CreateChannel();
            LauncherService.LauncherServiceClient client = new LauncherService.LauncherServiceClient(channel);

            GetGameClientConnectionInfosReply? reply = await client.GetGameClientConnectionInfosAsync(new GetGameClientConnectionInfosRequest());

            Assert.Contains("127.0.0.1:7229", reply.Infos.Arguments);
        }

        /// <summary>
        /// Verifies that the Tether service's ProcessTetherMessage bidi RPC returns a reply_open_session
        /// with auth tags (auth_token, grpc_metadata_magic_val) when sent a request_open_session message.
        /// </summary>
        [Fact]
        public async Task Tether_open_session_reply_carries_auth_tags()
        {
            using GrpcChannel channel = CreateChannel();
            TetherService.TetherServiceClient client = new TetherService.TetherServiceClient(channel);

            // Open a bidi stream and send a request_open_session message.
            using AsyncDuplexStreamingCall<MessageWrapper, MessageWrapper>? call = client.ProcessTetherMessage();

            await call.RequestStream.WriteAsync(new MessageWrapper
            {
                MessageTypeName = "ics_common.request_open_session",
                SystemData = new IcsCommon.SystemData
                {
                    Tags = { [ProtocolStrings.TetherTagKeys.MessageTypeName] = ProtocolStrings.TetherMessageTypes.TetherRequestOpenSession },
                },
            });
        
            await call.RequestStream.CompleteAsync();

            // Read the response and verify it contains the expected auth tags.
            Assert.True(await call.ResponseStream.MoveNext(CancellationToken.None));
            MessageWrapper reply = call.ResponseStream.Current;

            Assert.True(reply.SystemData.Tags.TryGetValue(ProtocolStrings.TetherTagKeys.MessageTypeName, out string? tag));
            Assert.Equal(ProtocolStrings.TetherMessageTypes.TetherReplyOpenSession, tag);
            Assert.True(reply.SystemData.Tags.TryGetValue(ProtocolStrings.TetherTagKeys.AuthToken, out _));
            Assert.True(reply.SystemData.Tags.TryGetValue(ProtocolStrings.TetherTagKeys.GrpcMetadataMagicVal, out _));
        }
    }
}
