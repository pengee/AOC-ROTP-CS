using Grpc.Core;
using IcsCommon;
using IcsAuth;

namespace Aoc.Services.Auth
{
    /// <summary>
    /// gRPC service implementation for the Auth service — handles unary auth begin/refresh requests
    /// and a bidi stream for session/keep-alive/echo messages.
    /// </summary>
    public sealed class AuthServiceImpl : AuthService.AuthServiceBase
    {
        // The pure Auth emulator that handles all auth logic without gRPC types.
        private readonly AuthEmulator _emulator;

        /// <summary>
        /// Creates a new AuthServiceImpl with the given AuthEmulator (or a default one if null).
        /// </summary>
        /// <param name="emu">Optional AuthEmulator instance; defaults to a new instance if null.</param>
        public AuthServiceImpl(AuthEmulator? emu = null) => _emulator = emu ?? new AuthEmulator();

        /// <summary>
        /// Handles the unary auth begin request — returns a success reply with an emulator auth token.
        /// </summary>
        /// <param name="request">The incoming UnaryAuthBeginRequest (payload is ignored in emulator mode).</param>
        /// <param name="context">The gRPC server call context.</param>
        /// <returns>A UnaryAuthBeginReply with success status and auth token.</returns>
        public override Task<UnaryAuthBeginReply> ProcessUnaryAuthBeginRequest(UnaryAuthBeginRequest request, ServerCallContext context) => Task.FromResult(_emulator.BuildAuthBeginReply());

        /// <summary>
        /// Handles the unary Steam auth begin request — returns a success reply with auth and oauth tokens.
        /// </summary>
        /// <param name="request">The incoming UnaryAuthBeginSteamRequest (payload is ignored in emulator mode).</param>
        /// <param name="context">The gRPC server call context.</param>
        /// <returns>A UnaryAuthBeginSteamReply with success status and tokens.</returns>
        public override Task<UnaryAuthBeginSteamReply> ProcessUnaryAuthBeginSteamRequest(UnaryAuthBeginSteamRequest request, ServerCallContext context) => Task.FromResult(_emulator.BuildSteamReply());

        /// <summary>
        /// Handles the unary auth refresh request — returns refreshed emulator tokens.
        /// </summary>
        /// <param name="request">The incoming UnaryAuthRefreshRequest (payload is ignored in emulator mode).</param>
        /// <param name="context">The gRPC server call context.</param>
        /// <returns>A UnaryAuthRefreshReply with success status and refreshed tokens.</returns>
        public override Task<UnaryAuthRefreshReply> ProcessUnaryAuthRefreshRequest(UnaryAuthRefreshRequest request, ServerCallContext context) => Task.FromResult(_emulator.BuildRefreshReply());

        /// <summary>
        /// Handles the bidi streaming RPC for auth-related messages: session requests, keep-alive, and echo.
        /// </summary>
        /// <param name="requestStream">The incoming stream of MessageWrapper requests from the gRPC client.</param>
        /// <param name="responseStream">The outgoing stream for writing response MessageWrappers back to the client.</param>
        /// <param name="context">The gRPC server call context providing cancellation token.</param>
        public override async Task ProcessAuthMessage(IAsyncStreamReader<MessageWrapper> requestStream, IServerStreamWriter<MessageWrapper> responseStream, ServerCallContext context)
        {
            while (await requestStream.MoveNext(context.CancellationToken))
            {
                MessageWrapper incoming = requestStream.Current;
                // Dispatch based on message type: session, keep-alive, or echo.
                MessageWrapper? reply = incoming.MessageTypeName switch
                {
                    AuthEmulator.SessionRequestMessage => TrySessionReply(incoming) ?? _emulator.BuildEchoReply(incoming),
                    AuthEmulator.KeepAliveMessage => _emulator.BuildKeepAliveReply(),
                    _ => _emulator.BuildEchoReply(incoming),
                };
                await responseStream.WriteAsync(reply);
            }
        }

        /// <summary>
        /// Attempts to parse the incoming message as a SessionRequest and build a session reply.
        /// Returns null if the payload is empty or fails to parse, allowing the caller to fall back to echo.
        /// </summary>
        /// <param name="incoming">The incoming MessageWrapper containing the session request payload.</param>
        /// <returns>A MessageWrapper session reply on success, or null if parsing fails.</returns>
        private MessageWrapper? TrySessionReply(MessageWrapper incoming)
        {
            // Return null if there is no data — caller will fall back to echo.
            if (incoming.MessageData.IsEmpty) { return null; }
            try
            {
                SessionRequest? request = SessionRequest.Parser.ParseFrom(incoming.MessageData);
                return _emulator.BuildSessionReply(request);
            }
            catch
            {
                // Parse failed — return null so the caller falls back to echo.
                return null;
            }
        }
    }
}
