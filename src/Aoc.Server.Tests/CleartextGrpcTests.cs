// Tests cleartext (h2c) gRPC connectivity on port 5001 — the path the UE5 client uses.
// Run this against a live Aoc.Server instance to verify cleartext gRPC works.
// If the server isn't running, expect a connection error (also informative).

using Grpc.Net.Client;
using Google.Protobuf;
using IcsCommon;
using IcsXClient;
using Xunit;

namespace Aoc.Server.Tests;

public class CleartextGrpcTests
{
    [Fact]
    public async Task XClient_GetWorlds_works_over_cleartext_HTTP2()
    {
        // Connect to port 5001 with insecure (cleartext) credentials — same as UE5 client.
        var channel = GrpcChannel.ForAddress("http://127.0.0.1:5001");

        var client = new XClientService.XClientServiceClient(channel);

        // Open the bidi stream
        var call = client.ProcessXClientMessage();

        // Send SessionRequest (Open) to initialize
        await call.RequestStream.WriteAsync(new MessageWrapper
        {
            SystemData = new SystemData { Tags = { ["message_type_name"] = "ics_common.SessionRequest" } },
            MessageTypeName = "ics_common.SessionRequest",
            MessageData = ByteString.CopyFrom(
                new SessionRequest { RequestType = SessionRequestType.Open }.ToByteArray()),
        });

        // Send GetWorldsRequest
        await call.RequestStream.WriteAsync(new MessageWrapper
        {
            SystemData = new SystemData { Tags = { ["message_type_name"] = "ics_xclient.GetWorldsRequest" } },
            MessageTypeName = "ics_xclient.GetWorldsRequest",
            MessageData = ByteString.CopyFrom(
                new GetWorldsRequest { }.ToByteArray()),
        });

        await call.RequestStream.CompleteAsync();

        // Read the SessionReply
        Assert.True(await call.ResponseStream.MoveNext(System.Threading.CancellationToken.None));
        var sessionReply = call.ResponseStream.Current;
        Assert.Equal("ics_common.SessionReply", sessionReply.MessageTypeName);
        Assert.Equal(IcsStatusCode.Success, sessionReply.StatusCode);

        // Read the GetWorldsReply
        Assert.True(await call.ResponseStream.MoveNext(System.Threading.CancellationToken.None));
        var worldsReply = call.ResponseStream.Current;
        Assert.Equal("ics_xclient.GetWorldsReply", worldsReply.MessageTypeName);
        Assert.Equal(IcsStatusCode.Success, worldsReply.StatusCode);

        channel.Dispose();
    }
}
