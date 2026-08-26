using Grpc.Core;
using IcsCommon;
using IcsTether;

namespace Aoc.Services.Tether
{
    /// <summary>
    /// gRPC service implementation for the Tether service — handles session open/close and echo
    /// messages by delegating to TetherSession for tag-building.
    /// </summary>
    public sealed class TetherServiceImpl : TetherService.TetherServiceBase
    {
        // The TetherSession that builds auth tags for open/close/echo replies.
        private readonly TetherSession _session;

        /// <summary>
        /// Creates a new TetherServiceImpl with the given TetherSession (or a default one if null).
        /// </summary>
        /// <param name="session">Optional TetherSession instance; defaults to a new instance if null.</param>
        public TetherServiceImpl(TetherSession? session = null) => _session = session ?? new TetherSession();

        /// <summary>
        /// Handles the bidi streaming RPC for tether messages: reads each incoming MessageWrapper,
        /// dispatches to BuildReply based on message_type_name, and writes the response back.
        /// </summary>
        /// <param name="requestStream">The incoming stream of MessageWrapper requests from the gRPC client.</param>
        /// <param name="responseStream">The outgoing stream for writing response MessageWrappers back to the client.</param>
        /// <param name="context">The gRPC server call context providing cancellation token.</param>
        public override async Task ProcessTetherMessage(IAsyncStreamReader<MessageWrapper> requestStream, IServerStreamWriter<MessageWrapper> responseStream, ServerCallContext context)
        {
            while (await requestStream.MoveNext(context.CancellationToken))
            {
                MessageWrapper incoming = requestStream.Current;
                await responseStream.WriteAsync(BuildReply(incoming));
            }
        }

        /// <summary>
        /// Dispatches an incoming tether message to the appropriate TetherSession handler based on
        /// message_type_name, building a reply MessageWrapper with the correct type and tags.
        /// </summary>
        /// <param name="incoming">The incoming MessageWrapper containing the tether request.</param>
        /// <returns>A MessageWrapper response with the appropriate type name and auth tags.</returns>
        private MessageWrapper BuildReply(MessageWrapper incoming)
        {
            // Copy client tags to build the reply, falling back to MessageTypeName if message_type_name is absent.
            Dictionary<string, string> clientTags = new Dictionary<string, string>(incoming.SystemData.Tags);
            string? type = incoming.SystemData.Tags.TryGetValue(ProtocolStrings.TetherTagKeys.MessageTypeName, out string? messageType)
                ? messageType
                : incoming.MessageTypeName;

            // Dispatch based on request type: open session, close session, or echo.
            Dictionary<string, string> replyTags = type switch
            {
                ProtocolStrings.TetherMessageTypes.TetherRequestOpenSession => _session.BuildOpenSessionReplyTags(),
                ProtocolStrings.TetherMessageTypes.TetherRequestCloseSession => _session.BuildCloseSessionReplyTags(),
                _ => _session.BuildEchoTags(clientTags),
            };

            return new MessageWrapper
            {
                MessageTypeName = $"ics_common.{replyTags.GetValueOrDefault(ProtocolStrings.TetherTagKeys.MessageTypeName, "echo")}",
                SystemData = new SystemData { Tags = { replyTags } },
            };
        }
    }
}
