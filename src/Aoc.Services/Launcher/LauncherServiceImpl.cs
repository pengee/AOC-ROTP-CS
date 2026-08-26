using IcsLauncher;
using Grpc.Core;
using IcsCommon;

namespace Aoc.Services.Launcher
{
    /// <summary>
    /// gRPC service implementation for the Launcher service — handles unary NDA/patch/connection
    /// requests and a bidi stream for session/keep-alive/echo messages.
    /// </summary>
    public sealed class LauncherServiceImpl : LauncherService.LauncherServiceBase
    {
        // The pure Launcher emulator that handles all launcher logic without gRPC types.
        private readonly LauncherEmulator _emulator;

        /// <summary>
        /// Creates a new LauncherServiceImpl with the given LauncherEmulator (or a default one if null).
        /// </summary>
        /// <param name="emulator">Optional LauncherEmulator instance; defaults to a new instance if null.</param>
        public LauncherServiceImpl(LauncherEmulator? emulator = null) => _emulator = emulator ?? new LauncherEmulator();

        /// <summary>
        /// Handles the IsNdaSigned unary request — returns success with IsSigned=true in emulator mode.
        /// </summary>
        /// <param name="request">The incoming IsNdaSignedRequest (payload is ignored in emulator mode).</param>
        /// <param name="context">The gRPC server call context.</param>
        /// <returns>An IsNdaSignedReply with success status and IsSigned=true.</returns>
        public override Task<IsNdaSignedReply> IsNdaSigned(IsNdaSignedRequest request, ServerCallContext context) => Task.FromResult(_emulator.BuildIsNdaSignedReply());

        /// <summary>
        /// Handles the SignNda unary request — returns success in emulator mode (NDA is pre-signed).
        /// </summary>
        /// <param name="request">The incoming SignNdaRequest (payload is ignored in emulator mode).</param>
        /// <param name="context">The gRPC server call context.</param>
        /// <returns>A SignNdaReply with success status.</returns>
        public override Task<SignNdaReply> SignNda(SignNdaRequest request, ServerCallContext context) => Task.FromResult(_emulator.BuildSignNdaReply());

        /// <summary>
        /// Handles the GetGameClientConnectionInfos unary request — returns the game server address
        /// with the tether port appended as a command-line argument.
        /// </summary>
        /// <param name="request">The incoming GetGameClientConnectionInfosRequest (payload is ignored in emulator mode).</param>
        /// <param name="context">The gRPC server call context.</param>
        /// <returns>A GetGameClientConnectionInfosReply with the game server IP:port and tether port argument.</returns>
        public override Task<GetGameClientConnectionInfosReply> GetGameClientConnectionInfos(GetGameClientConnectionInfosRequest request, ServerCallContext context) => Task.FromResult(_emulator.BuildConnectionInfosReply());

        /// <summary>
        /// Handles the GetUrlFromToken unary request — returns a stub URL in emulator mode.
        /// </summary>
        /// <param name="request">The incoming GetUrlFromTokenRequest (payload is ignored in emulator mode).</param>
        /// <param name="context">The gRPC server call context.</param>
        /// <returns>A GetUrlFromTokenReply with a stub URL.</returns>
        public override Task<GetUrlFromTokenReply> GetUrlFromToken(GetUrlFromTokenRequest request, ServerCallContext context) => Task.FromResult(_emulator.BuildGetUrlFromTokenReply());

        /// <summary>
        /// Handles the GetGamePatchToLatestVersion unary request — returns ErrorNoPatchToTargetVersion
        /// since the emulator has no patching infrastructure.
        /// </summary>
        /// <param name="request">The incoming GetGamePatchToLatestVersionRequest (payload is ignored in emulator mode).</param>
        /// <param name="context">The gRPC server call context.</param>
        /// <returns>A GetGamePatchToLatestVersionReply with ErrorNoPatchToTargetVersion status.</returns>
        public override Task<GetGamePatchToLatestVersionReply> GetGamePatchToLatestVersion(GetGamePatchToLatestVersionRequest request, ServerCallContext context) => Task.FromResult(_emulator.BuildPatchReplyV1());

        /// <summary>
        /// Handles the v2 GetGamePatchToLatestVersion unary request — returns ErrorNoPatchToTargetVersion
        /// since the emulator has no patching infrastructure.
        /// </summary>
        /// <param name="request">The incoming GetGamePatchToLatestVersionRequest_v2 (payload is ignored in emulator mode).</param>
        /// <param name="context">The gRPC server call context.</param>
        /// <returns>A GetGamePatchToLatestVersionReply_v2 with ErrorNoPatchToTargetVersion status.</returns>
        public override Task<GetGamePatchToLatestVersionReply_v2> GetGamePatchToLatestVersion_v2(GetGamePatchToLatestVersionRequest_v2 request, ServerCallContext context) => Task.FromResult(_emulator.BuildPatchReplyV2());

        /// <summary>
        /// Handles the bidi streaming RPC for launcher messages: session requests, keep-alive, and echo.
        /// </summary>
        /// <param name="requestStream">The incoming stream of MessageWrapper requests from the gRPC client.</param>
        /// <param name="responseStream">The outgoing stream for writing response MessageWrappers back to the client.</param>
        /// <param name="context">The gRPC server call context providing cancellation token.</param>
        public override async Task ProcessLauncherMessage(IAsyncStreamReader<MessageWrapper> requestStream, IServerStreamWriter<MessageWrapper> responseStream, ServerCallContext context)
        {
            while (await requestStream.MoveNext(context.CancellationToken))
            {
                MessageWrapper incoming = requestStream.Current;
                // Dispatch based on message type: session, keep-alive, or echo.
                MessageWrapper reply = incoming.MessageTypeName switch
                {
                    ProtocolStrings.GrpcCommon.SessionRequest => TrySessionReply(incoming) ?? _emulator.BuildEchoReply(incoming),
                    ProtocolStrings.GrpcCommon.KeepAlive => _emulator.BuildKeepAliveReply(),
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