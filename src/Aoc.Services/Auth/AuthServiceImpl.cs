// gRPC wrapper for the Auth emulation service. Delegates to AuthEmulator.
// Port of AuthServiceImpl (services/auth/auth_service.h) emulation mode.

using Grpc.Core;
using IcsCommon;
using IcsAuth;

namespace Aoc.Services.Auth;

public sealed class AuthServiceImpl : AuthService.AuthServiceBase
{
    private readonly AuthEmulator emulator;

    public AuthServiceImpl(AuthEmulator? emu = null)
    {
        emulator = emu ?? new AuthEmulator();
    }

    public override Task<UnaryAuthBeginReply> ProcessUnaryAuthBeginRequest(UnaryAuthBeginRequest request, ServerCallContext context)
    {
        return Task.FromResult(emulator.BuildAuthBeginReply());
    }

    public override Task<UnaryAuthBeginSteamReply> ProcessUnaryAuthBeginSteamRequest(UnaryAuthBeginSteamRequest request, ServerCallContext context)
    {
        return Task.FromResult(emulator.BuildSteamReply());
    }

    public override Task<UnaryAuthRefreshReply> ProcessUnaryAuthRefreshRequest(UnaryAuthRefreshRequest request, ServerCallContext context)
    {
        return Task.FromResult(emulator.BuildRefreshReply());
    }

    public override async Task ProcessAuthMessage(IAsyncStreamReader<MessageWrapper> requestStream, IServerStreamWriter<MessageWrapper> responseStream, ServerCallContext context)
    {
        while (await requestStream.MoveNext(context.CancellationToken))
        {
            MessageWrapper incoming = requestStream.Current;
            MessageWrapper? reply = incoming.MessageTypeName switch
            {
                AuthEmulator.SessionRequestMessage => TrySessionReply(incoming) ?? emulator.BuildEchoReply(incoming),
                AuthEmulator.KeepAliveMessage => emulator.BuildKeepAliveReply(),
                _ => emulator.BuildEchoReply(incoming),
            };
            await responseStream.WriteAsync(reply);
        }
    }

    private MessageWrapper? TrySessionReply(MessageWrapper incoming)
    {
        if (incoming.MessageData.IsEmpty) { return null; }
        try
        {
            SessionRequest? request = SessionRequest.Parser.ParseFrom(incoming.MessageData);
            return emulator.BuildSessionReply(request);
        }
        catch
        {
            return null;
        }
    }
}
