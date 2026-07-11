// Port of LauncherServiceImpl (services/launcher/launcher_service.h) emulation
// logic. Testable core + gRPC wrapper.

using Google.Protobuf;
using IcsCommon;
using IcsLauncher;

namespace Aoc.Services.Launcher;

public sealed class LauncherEmulator
{
    public sealed class Config
    {
        public string GameServerIp { get; set; } = "127.0.0.1";
        public int GameServerPort { get; set; } = 7777;
        public string BranchId { get; set; } = "main";
        public string Executable { get; set; } = @"AOC\Binaries\Win64\AOCClient-Win64-Shipping.exe";
        public string Arguments { get; set; } = "";
        public string FileStorage { get; set; } = "";
    }

    private readonly Config _config;

    /// <summary>
    /// UDP tether port the game client must connect to (appended to the launch
    /// args as <c>-LauncherTetherPort=&lt;port&gt;</c>). Mirrors the real launcher
    /// (<c>launcher_main.cpp:237</c>), which reads <c>tether_port</c> from config
    /// and stamps it onto the AOCClient.exe command line.
    /// </summary>
    public int TetherPort { get; set; } = 19021;

    /// <summary>Game server IP:port advertised to the client as launch args.
    /// Defaults to 7777 but must be reconciled to the real UDP game-server port
    /// (7229) by the host before the client can connect.</summary>
    public int GameServerPort
    {
        get => _config.GameServerPort;
        set => _config.GameServerPort = value;
    }

    public LauncherEmulator(Config? config = null)
    {
        _config = config ?? new Config();
    }

    public IsNdaSignedReply BuildIsNdaSignedReply()
    {
        IsNdaSignedReply reply = new IsNdaSignedReply
        {
            ResultCode = LauncherResultCode.Success,
            IsSigned = true,
            SystemData = new SystemData
            {
                Tags = { ["emu"] = "true" }
            }
        };
        return reply;
    }

    public SignNdaReply BuildSignNdaReply()
    {
        SignNdaReply reply = new SignNdaReply
        {
            ResultCode = LauncherResultCode.Success,
            SystemData = new SystemData
            {
                Tags = { ["emu"] = "true" }
            }
        };
        return reply;
    }

    /// <summary>THE key RPC: tells the client where to connect.</summary>
    public GetGameClientConnectionInfosReply BuildConnectionInfosReply()
    {
        string args = $"{_config.GameServerIp}:{_config.GameServerPort}";
        if (!string.IsNullOrEmpty(_config.Arguments))
        {
            args += " " + _config.Arguments;
        }
        // Always advertise the UDP tether port so AOCClient.exe can open the tether.
        args += $" -LauncherTetherPort={TetherPort}";

        GetGameClientConnectionInfosReply reply = new GetGameClientConnectionInfosReply
        {
            ResultCode = LauncherResultCode.Success,
            Infos = new GameClientConnectionInfos
            {
                BranchId = _config.BranchId,
                Executable = _config.Executable,
                Arguments = args,
                FileStorageLocation = _config.FileStorage,
            },
            SystemData = new SystemData
            {
                Tags = { ["emu"] = "true" }
            }
        };
        return reply;
    }

    public GetUrlFromTokenReply BuildGetUrlFromTokenReply()
    {
        GetUrlFromTokenReply reply = new GetUrlFromTokenReply
        {
            ResultCode = LauncherResultCode.Success,
            ResourceUrl = new ResourceUrl
            {
                Url = "https://localhost/emu/resource",
                ExpireIn = 3600,
            },
            SystemData = new SystemData
            {
                Tags = { ["emu"] = "true" }
            }
        };
        return reply;
    }

    public GetGamePatchToLatestVersionReply BuildPatchReplyV1()
    {
        GetGamePatchToLatestVersionReply reply = new GetGamePatchToLatestVersionReply
        {
            ResultCode = LauncherResultCode.ErrorNoPatchToTargetVersion,
            SystemData = new SystemData
            {
                Tags = { ["emu"] = "true" }
            }
        };
        return reply;
    }

    public GetGamePatchToLatestVersionReply_v2 BuildPatchReplyV2()
    {
        GetGamePatchToLatestVersionReply_v2 reply = new GetGamePatchToLatestVersionReply_v2
        {
            ResultCode = LauncherResultCode.ErrorNoPatchToTargetVersion,
            SystemData = new SystemData
            {
                Tags = { ["emu"] = "true" }
            }
        };
        return reply;
    }

    public MessageWrapper BuildKeepAliveReply()
    {
        KeepAliveMessage message = new KeepAliveMessage { TimestampMsec = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() };
        return new MessageWrapper
        {
            StatusCode = IcsStatusCode.Success,
            MessageTypeName = "ics_common.KeepAliveMessage",
            MessageData = message.ToByteString(),
            SystemData = new SystemData { Tags = { ["emu"] = "true" } },
        };
    }

    public MessageWrapper BuildSessionReply(SessionRequest req)
    {
        SessionReply message = new SessionReply
        {
            ResultCode = IcsStatusCode.Success,
            RequestType = req.RequestType,
        };
        return new MessageWrapper
        {
            StatusCode = IcsStatusCode.Success,
            MessageTypeName = "ics_common.SessionReply",
            MessageData = message.ToByteString(),
            SystemData = new SystemData { Tags = { ["emu"] = "true" } },
        };
    }

    public MessageWrapper BuildEchoReply(MessageWrapper incoming) => new()
    {
        StatusCode = IcsStatusCode.Success,
        MessageTypeName = incoming.MessageTypeName,
        SystemData = new SystemData { Tags = { ["emu"] = "true" } },
    };
}
