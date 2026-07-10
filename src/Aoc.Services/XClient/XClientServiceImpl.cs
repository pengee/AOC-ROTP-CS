// gRPC server for the XClient service. Faithful port of
// XClientServiceImpl::ProcessXClientMessage in src/services/xclient/xclient_service.h.
// Dispatches on MessageWrapper.message_type_name and drives the XClientEmulator.

using System.Threading.Tasks;
using Google.Protobuf;
using Grpc.Core;
using IcsCommon;
using IcsXClient;
using Microsoft.Extensions.Logging;

namespace Aoc.Services.XClient;

public sealed class XClientServiceImpl : XClientService.XClientServiceBase
{
    private readonly XClientEmulator _emulator;
    private readonly ILogger<XClientServiceImpl> _logger;

    public XClientServiceImpl(XClientEmulator emulator, ILogger<XClientServiceImpl> logger)
    {
        _emulator = emulator;
        _logger = logger;
    }

    public override async Task ProcessXClientMessage(
        IAsyncStreamReader<MessageWrapper> requestStream,
        IServerStreamWriter<MessageWrapper> responseStream,
        ServerCallContext context)
    {
        _logger.LogInformation("[XClient] Stream opened from {Peer}", context.Peer);

        while (await requestStream.MoveNext(context.CancellationToken))
        {
            var input = requestStream.Current;
            var type = input.MessageTypeName;
            _logger.LogInformation("[XClient] << {Type} (status={Status} data={Bytes}B)",
                type, (int)input.StatusCode, input.MessageData.Length);

            switch (type)
            {
                case "ics_common.SessionRequest":
                    await Write(responseStream, _emulator.BuildSessionReply(input));
                    break;
                case "ics_common.KeepAliveMessage":
                    await Write(responseStream, _emulator.BuildKeepAlive(input));
                    break;
                case "ics_xclient.CheckGameVersionRequest":
                    await Write(responseStream, _emulator.BuildCheckGameVersion(input));
                    break;
                case "ics_xclient.AuthRefreshRequest":
                    await Write(responseStream, _emulator.BuildAuthRefresh(input));
                    break;
                case "ics_xclient.GetWorldsRequest":
                    await Write(responseStream, _emulator.BuildGetWorlds(input));
                    break;
                case "ics_xclient.GameClientInterestEvent":
                    {
                        var evt = GameClientInterestEvent.Parser.ParseFrom(input.MessageData);
                        if (evt.StartInterestBitmask != 0)
                            await Write(responseStream, _emulator.BuildWorldStatusEvent());
                        break;
                    }
                case "ics_xclient.GetCharactersRequest":
                    await Write(responseStream, _emulator.BuildGetCharacters(input));
                    break;
                case "ics_xclient.CheckCharacterNameRequest":
                    await Write(responseStream, _emulator.BuildCheckCharacterName(input));
                    break;
                case "ics_xclient.CreateCharacterRequest":
                    await Write(responseStream, _emulator.BuildCreateCharacter(input));
                    break;
                case "ics_xclient.SelectCharacterRequest":
                    await Write(responseStream, _emulator.BuildSelectCharacter(input));
                    break;
                case "ics_xclient.CanDeleteCharacterRequest":
                    await Write(responseStream, _emulator.BuildCanDeleteCharacter(input));
                    break;
                case "ics_xclient.DeleteCharacterRequest":
                    await Write(responseStream, _emulator.BuildDeleteCharacter(input));
                    break;
                case "ics_xclient.PlayRequest":
                    await Play(input, responseStream);
                    break;
                case "ics_xclient.PlayEndRequest":
                    await Write(responseStream, _emulator.BuildPlayEnd(input));
                    break;
                case "ics_xclient.GetShopHandoffCodeRequest":
                    await Write(responseStream, _emulator.BuildShopHandoff(input));
                    break;
                default:
                    _logger.LogWarning("[XClient] !! UNHANDLED '{Type}'", type);
                    await Write(responseStream, _emulator.BuildEcho(input));
                    break;
            }
        }

        _logger.LogInformation("[XClient] Stream closed");
    }

    // Play is a 3-phase exchange (mirrors the C++ on_play timing).
    private async Task Play(MessageWrapper input, IServerStreamWriter<MessageWrapper> responseStream)
    {
        await Write(responseStream, _emulator.BuildPlayReplyAcknowledged(input));
        await Task.Delay(400, CancellationToken.None);
        await Write(responseStream, _emulator.BuildPlayStatusReport());
        await Task.Delay(400, CancellationToken.None);
        await Write(responseStream, _emulator.BuildPlayReplyFinal(input));
    }

    private static async Task Write(IServerStreamWriter<MessageWrapper> stream, MessageWrapper message)
    {
        await stream.WriteAsync(message);
    }
}
