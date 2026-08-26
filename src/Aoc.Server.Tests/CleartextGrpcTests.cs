using Grpc.Net.Client;
using Google.Protobuf;
using Aoc.Services;
using IcsXClient;
using Grpc.Core;
using IcsCommon;
using Xunit;

namespace Aoc.Server.Tests
{
    /// <summary>
    /// Integration test for clear-text HTTP/2 (h2c) gRPC connectivity — verifies the UE5 client's
    /// gRPC path over http://127.0.0.1:5001 with a SessionRequest + GetWorldsRequest flow.
    /// Requires a live Aoc.Server instance running on port 5001.
    /// </summary>
    public class ClearTextGrpcTests
    {
        /// <summary>
        /// Verifies that the XClient service responds correctly over clear-text HTTP/2:
        /// sends SessionRequest(Open) then GetWorldsRequest, reads both replies, and asserts
        /// success status codes and correct message type names. Requires a live server.
        /// </summary>
        [Fact]
        public async Task XClient_GetWorlds_works_over_clear_text_HTTP2()
        {
            // Connect to port 5001 with insecure (clear-text) credentials — same as UE5 client.
            GrpcChannel channel = GrpcChannel.ForAddress("http://127.0.0.1:5001");

            XClientService.XClientServiceClient client = new XClientService.XClientServiceClient(channel);

            // Open the bidi stream for XClient messages.
            AsyncDuplexStreamingCall<MessageWrapper, MessageWrapper>? call = client.ProcessXClientMessage();

            // Send SessionRequest (Open) to initialize the session and get ping config + player state.
            await call.RequestStream.WriteAsync(new MessageWrapper
            {
                SystemData = new SystemData { Tags = { [ProtocolStrings.TetherTagKeys.MessageTypeName] = ProtocolStrings.GrpcCommon.SessionRequest } },
                MessageTypeName = ProtocolStrings.GrpcCommon.SessionRequest,
                MessageData = ByteString.CopyFrom(new SessionRequest { RequestType = SessionRequestType.Open }.ToByteArray()),
            });

            // Send GetWorldsRequest to retrieve the world list.
            await call.RequestStream.WriteAsync(new MessageWrapper
            {
                SystemData = new SystemData { Tags = { [ProtocolStrings.TetherTagKeys.MessageTypeName] = ProtocolStrings.GrpcXClient.GetWorldsRequest } },
                MessageTypeName = ProtocolStrings.GrpcXClient.GetWorldsRequest,
                MessageData = ByteString.CopyFrom(new GetWorldsRequest().ToByteArray()),
            });

            // Signal that no more requests will be sent.
            await call.RequestStream.CompleteAsync();

            // Read and verify the SessionReply response.
            Assert.True(await call.ResponseStream.MoveNext(CancellationToken.None));
            MessageWrapper sessionReply = call.ResponseStream.Current;
            Assert.Equal(ProtocolStrings.GrpcCommon.SessionReply, sessionReply.MessageTypeName);
            Assert.Equal(IcsStatusCode.Success, sessionReply.StatusCode);

            // Read and verify the GetWorldsReply response.
            Assert.True(await call.ResponseStream.MoveNext(CancellationToken.None));
            MessageWrapper worldsReply = call.ResponseStream.Current;
            Assert.Equal(ProtocolStrings.GrpcXClient.GetWorldsReply, worldsReply.MessageTypeName);
            Assert.Equal(IcsStatusCode.Success, worldsReply.StatusCode);

            // Clean up the gRPC channel.
            channel.Dispose();
        }
    }
}
