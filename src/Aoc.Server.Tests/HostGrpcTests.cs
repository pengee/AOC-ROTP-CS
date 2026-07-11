// In-process integration test: boots the emulator host via WebApplicationFactory
// and calls the gRPC services end-to-end (no socket). This is the closest
// verification that the host wiring is correct without a real network client.

using System.Threading.Tasks;
using Grpc.Net.Client;
using IcsAuth;
using IcsLauncher;
using IcsTether;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Aoc.Server.Tests;

public class HostGrpcTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public HostGrpcTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private GrpcChannel CreateChannel()
    {
        var handler = _factory.Server.CreateHandler();
        return GrpcChannel.ForAddress(
            _factory.Server.BaseAddress,
            new GrpcChannelOptions { HttpHandler = handler });
    }

    [Fact]
    public async Task Auth_begin_returns_success_with_emu_tag()
    {
        using var channel = CreateChannel();
        var client = new AuthService.AuthServiceClient(channel);

        var reply = await client.ProcessUnaryAuthBeginRequestAsync(new UnaryAuthBeginRequest());

        Assert.Equal(AuthResultCode.Success, reply.ResultCode);
        Assert.True(reply.SystemData.Tags.TryGetValue("emu", out var tag));
        Assert.Equal("true", tag);
    }

    [Fact]
    public async Task Launcher_connection_infos_points_at_local_emulator()
    {
        using var channel = CreateChannel();
        var client = new LauncherService.LauncherServiceClient(channel);

        var reply = await client.GetGameClientConnectionInfosAsync(
            new GetGameClientConnectionInfosRequest());

        Assert.Contains("127.0.0.1:7229", reply.Infos.Arguments);
    }

    [Fact]
    public async Task Tether_open_session_reply_carries_auth_tags()
    {
        using var channel = CreateChannel();
        var client = new TetherService.TetherServiceClient(channel);

        using var call = client.ProcessTetherMessage();

        await call.RequestStream.WriteAsync(new IcsCommon.MessageWrapper
        {
            MessageTypeName = "ics_common.request_open_session",
            SystemData = new IcsCommon.SystemData
            {
                Tags = { ["message_type_name"] = "request_open_session" },
            },
        });
        await call.RequestStream.CompleteAsync();

        Assert.True(await call.ResponseStream.MoveNext(System.Threading.CancellationToken.None));
        var reply = call.ResponseStream.Current;

        Assert.True(reply.SystemData.Tags.TryGetValue("message_type_name", out var mt));
        Assert.Equal("reply_open_session", mt);
        Assert.True(reply.SystemData.Tags.TryGetValue("auth_token", out _));
        Assert.True(reply.SystemData.Tags.TryGetValue("grpc_metadata_magic_val", out _));
    }
}
