using Microsoft.Extensions.Logging;
using IcsXClient;
using Grpc.Core;
using IcsCommon;

namespace Aoc.Services.XClient
{
    /// <summary>
    /// gRPC service implementation for the XClient service — receives bidi stream messages,
    /// dispatches to XClientEmulator handlers, and writes responses back to the client.
    /// </summary>
    public sealed class XClientServiceImpl : XClientService.XClientServiceBase
    {
        // The pure XClient emulator that handles all message logic without gRPC types.
        private readonly XClientEmulator _emulator;

        // Logger for diagnostic output (not used — console logging is kept for simplicity).
        private readonly ILogger<XClientServiceImpl> _logger;

        /// <summary>
        /// Creates a new XClientServiceImpl with the given emulator and logger.
        /// </summary>
        /// <param name="emulator">The pure XClientEmulator that handles message processing.</param>
        /// <param name="logger">Optional logger for diagnostic output.</param>
        public XClientServiceImpl(XClientEmulator emulator, ILogger<XClientServiceImpl> logger)
        {
            _emulator = emulator;
            _logger = logger;
        }

        /// <summary>
        /// Handles the bidi streaming RPC: reads messages from the client stream and dispatches
        /// each one to the appropriate XClientEmulator handler, writing responses back to the server stream.
        /// </summary>
        /// <param name="requestStream">The incoming stream of MessageWrapper requests from the gRPC client.</param>
        /// <param name="responseStream">The outgoing stream for writing response MessageWrappers back to the client.</param>
        /// <param name="context">The gRPC server call context providing peer info and cancellation token.</param>
        public override async Task ProcessXClientMessage(IAsyncStreamReader<MessageWrapper> requestStream, IServerStreamWriter<MessageWrapper> responseStream, ServerCallContext context)
        {
            await Console.Error.WriteLineAsync($"[XClient] << >> Stream Opened (Peer={context.Peer})");

            while (await requestStream.MoveNext(context.CancellationToken))
            {
                MessageWrapper input = requestStream.Current;
                string? messageType = input.MessageTypeName;
                await Console.Error.WriteLineAsync($"[XClient] << {messageType} (Status={(int) input.StatusCode} Data={input.MessageData.Length}B)");

                switch (messageType)
                {
                    // Session open/close/refresh — ping config and player session state.
                    case ProtocolStrings.GrpcCommon.SessionRequest:
                        await Write(responseStream, _emulator.BuildSessionReply(input));
                        break;

                    // Heartbeat — returns a timestamped keep-alive message.
                    case ProtocolStrings.GrpcCommon.KeepAlive:
                        await Write(responseStream, _emulator.BuildKeepAlive(input));
                        break;
                    // Version check — always returns supported for the emulator.
                    case ProtocolStrings.GrpcXClient.CheckGameVersionRequest:
                        await Write(responseStream, _emulator.BuildCheckGameVersion(input));
                        break;
                    // Auth token refresh — returns emulator stub tokens.
                    case ProtocolStrings.GrpcXClient.AuthRefreshRequest:
                        await Write(responseStream, _emulator.BuildAuthRefresh(input));
                        break;
                    // World list — returns the single emulator world.
                    case ProtocolStrings.GrpcXClient.GetWorldsRequest:
                        await Write(responseStream, _emulator.BuildGetWorlds(input));
                        break;
                    // Client interest event — pushes a world status event if StartInterestBitmask is non-zero.
                    case ProtocolStrings.GrpcXClient.GameClientInterestEvent:
                    {
                        GameClientInterestEvent? clientEvent = GameClientInterestEvent.Parser.ParseFrom(input.MessageData);
                        if (clientEvent.StartInterestBitmask != 0)
                        {
                            await Write(responseStream, _emulator.BuildWorldStatusEvent());
                        }
                        break;
                    }
                    // Character roster — returns all characters for the requested world.
                    case ProtocolStrings.GrpcXClient.GetCharactersRequest:
                        await Write(responseStream, _emulator.BuildGetCharacters(input));
                        break;
                    // Name availability check — always returns available for the emulator.
                    case ProtocolStrings.GrpcXClient.CheckCharacterNameRequest:
                        await Write(responseStream, _emulator.BuildCheckCharacterName(input));
                        break;
                    // Create a new character with a 32-byte random ID and raw protobuf info blob.
                    case ProtocolStrings.GrpcXClient.CreateCharacterRequest:
                        await Write(responseStream, _emulator.BuildCreateCharacter(input));
                        break;
                    // Select a character — echoes back the character ID.
                    case ProtocolStrings.GrpcXClient.SelectCharacterRequest:
                        // This does not seem to get raised -> happens via GameClientInterestEvent
                        await Write(responseStream, _emulator.BuildSelectCharacter(input));
                        break;
                    // Can delete check — always returns true for the emulator.
                    case ProtocolStrings.GrpcXClient.CanDeleteCharacterRequest:
                        await Write(responseStream, _emulator.BuildCanDeleteCharacter(input));
                        break;
                    // Delete a character by ID from the emulator's in-memory list.
                    case ProtocolStrings.GrpcXClient.DeleteCharacterRequest:
                        await Write(responseStream, _emulator.BuildDeleteCharacter(input));
                        break;
                    // Play request — 3-phase exchange (acknowledged, status report, final).
                    case ProtocolStrings.GrpcXClient.PlayRequest:
                        await Play(input, responseStream);
                        break;
                    // Play end — returns an empty reply.
                    case ProtocolStrings.GrpcXClient.PlayEndRequest:
                        await Write(responseStream, _emulator.BuildPlayEnd(input));
                        break;
                    // Shop handoff — returns a stub shop handoff code.
                    case ProtocolStrings.GrpcXClient.GetShopHandoffCodeRequest:
                        await Write(responseStream, _emulator.BuildShopHandoff(input));
                        break;
                    // Unhandled message type — echoes the type name back to the client.
                    default:
                        await Console.Error.WriteLineAsync($"[XClient] !! UNHANDLED '{messageType}'");
                        await Write(responseStream, _emulator.BuildEcho(input));
                        break;
                }
            }

            await Console.Error.WriteLineAsync("[XClient] << >> Stream closed");
        }

        /// <summary>
        /// Executes the 3-phase Play exchange: acknowledged reply, status report, and final reply,
        /// each separated by a 400ms delay to mirror the C++ on_play timing.
        /// </summary>
        /// <param name="input">The incoming PlayRequest message wrapper.</param>
        /// <param name="responseStream">The server stream to write each phase response to.</param>
        private async Task Play(MessageWrapper input, IServerStreamWriter<MessageWrapper> responseStream)
        {
            // Phase 1: acknowledged — tells the client the request is being processed.
            await Write(responseStream, _emulator.BuildPlayReplyAcknowledged(input));
            await Task.Delay(400, CancellationToken.None);

            // Phase 2: status report — provides queue position and play status.
            await Write(responseStream, _emulator.BuildPlayStatusReport());
            await Task.Delay(400, CancellationToken.None);

            // Phase 3: final reply — provides the game connection token and string.
            await Write(responseStream, _emulator.BuildPlayReplyFinal(input));
        }

        /// <summary>
        /// Writes a single MessageWrapper to the gRPC server stream asynchronously.
        /// </summary>
        /// <param name="stream">The server writer to write to.</param>
        /// <param name="message">The MessageWrapper response to send.</param>
        private static async Task Write(IServerStreamWriter<MessageWrapper> stream, MessageWrapper message)
        {
            await stream.WriteAsync(message);
            await Console.Error.WriteLineAsync($"[XClient] >> {message.MessageTypeName} (Status={(int) message.StatusCode})");
        }
    }
}
