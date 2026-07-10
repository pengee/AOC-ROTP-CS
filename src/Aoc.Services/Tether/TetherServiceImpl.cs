// gRPC wrapper for the Tether emulation service. Delegates to TetherSession.
// Port of TetherServiceImpl (services/tether/tether_service.h) emulation mode.
// The real tether is a custom UDP protocol (udp_tether_server.h); this serves
// the same auth-tag handshake over gRPC for emulator clients.

using System.Threading.Tasks;
using Grpc.Core;
using IcsCommon;
using IcsTether;

namespace Aoc.Services.Tether;

public sealed class TetherServiceImpl : TetherService.TetherServiceBase
{
    private readonly TetherSession _session;

    public TetherServiceImpl(TetherSession? session = null)
    {
        _session = session ?? new TetherSession();
    }

    public override async Task ProcessTetherMessage(
        IAsyncStreamReader<MessageWrapper> requestStream,
        IServerStreamWriter<MessageWrapper> responseStream,
        ServerCallContext context)
    {
        while (await requestStream.MoveNext(context.CancellationToken))
        {
            var incoming = requestStream.Current;
            await responseStream.WriteAsync(BuildReply(incoming));
        }
    }

    private MessageWrapper BuildReply(MessageWrapper incoming)
    {
        var clientTags = new Dictionary<string, string>(incoming.SystemData.Tags);
        var type = incoming.SystemData.Tags.TryGetValue("message_type_name", out var t)
            ? t
            : incoming.MessageTypeName;

        Dictionary<string, string> replyTags = type switch
        {
            "request_open_session" => _session.BuildOpenSessionReplyTags(),
            "request_close_session" => _session.BuildCloseSessionReplyTags(),
            _ => _session.BuildEchoTags(clientTags),
        };

        return new MessageWrapper
        {
            MessageTypeName = $"ics_common.{replyTags.GetValueOrDefault("message_type_name", "echo")}",
            SystemData = new SystemData { Tags = { replyTags } },
        };
    }
}
