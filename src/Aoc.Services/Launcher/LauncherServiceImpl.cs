// gRPC wrapper for the Launcher emulation service. Delegates to LauncherEmulator.
// Port of LauncherServiceImpl (services/launcher/launcher_service.h).

using System.Threading.Tasks;
using Grpc.Core;
using IcsCommon;
using IcsLauncher;

namespace Aoc.Services.Launcher;

public sealed class LauncherServiceImpl : LauncherService.LauncherServiceBase
{
    private readonly LauncherEmulator _emu;

    public LauncherServiceImpl(LauncherEmulator? emu = null)
    {
        _emu = emu ?? new LauncherEmulator();
    }

    public override Task<IsNdaSignedReply> IsNdaSigned(
        IsNdaSignedRequest request, ServerCallContext context)
        => Task.FromResult(_emu.BuildIsNdaSignedReply());

    public override Task<SignNdaReply> SignNda(
        SignNdaRequest request, ServerCallContext context)
        => Task.FromResult(_emu.BuildSignNdaReply());

    public override Task<GetGameClientConnectionInfosReply> GetGameClientConnectionInfos(
        GetGameClientConnectionInfosRequest request, ServerCallContext context)
        => Task.FromResult(_emu.BuildConnectionInfosReply());

    public override Task<GetUrlFromTokenReply> GetUrlFromToken(
        GetUrlFromTokenRequest request, ServerCallContext context)
        => Task.FromResult(_emu.BuildGetUrlFromTokenReply());

    public override Task<GetGamePatchToLatestVersionReply> GetGamePatchToLatestVersion(
        GetGamePatchToLatestVersionRequest request, ServerCallContext context)
        => Task.FromResult(_emu.BuildPatchReplyV1());

    public override Task<GetGamePatchToLatestVersionReply_v2> GetGamePatchToLatestVersion_v2(
        GetGamePatchToLatestVersionRequest_v2 request, ServerCallContext context)
        => Task.FromResult(_emu.BuildPatchReplyV2());

    public override async Task ProcessLauncherMessage(
        IAsyncStreamReader<MessageWrapper> requestStream,
        IServerStreamWriter<MessageWrapper> responseStream,
        ServerCallContext context)
    {
        while (await requestStream.MoveNext(context.CancellationToken))
        {
            var incoming = requestStream.Current;
            MessageWrapper reply = incoming.MessageTypeName switch
            {
                "ics_common.SessionRequest" => TrySessionReply(incoming) ?? _emu.BuildEchoReply(incoming),
                "ics_common.KeepAliveMessage" => _emu.BuildKeepAliveReply(),
                _ => _emu.BuildEchoReply(incoming),
            };
            await responseStream.WriteAsync(reply);
        }
    }

    private MessageWrapper? TrySessionReply(MessageWrapper incoming)
    {
        if (incoming.MessageData.IsEmpty) return null;
        try
        {
            var req = SessionRequest.Parser.ParseFrom(incoming.MessageData);
            return _emu.BuildSessionReply(req);
        }
        catch
        {
            return null;
        }
    }
}
