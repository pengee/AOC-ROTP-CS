using Google.Protobuf;
using IcsCommon;
using IcsLauncher;

namespace Aoc.Services.Launcher
{
    
    /// <summary>
    /// Pure Launcher emulator: handles NDA signed/signed, connection infos, patching,
    /// session, keep-alive, and echo messages with deterministic stub data.
    /// </summary>
    public sealed class LauncherEmulator
    {
        /// <summary>
        /// Configuration for the LauncherEmulator: game server address, branch ID, executable path,
        /// and extra command-line arguments appended to the launch string.
        /// </summary>
        public sealed class Config
        {
            // Game server IP address (default: 127.0.0.1).
            public string GameServerIp { get; set; } = "127.0.0.1";

            // Game server port (default: 7777, reconciled to 7229 by the host).
            public int GameServerPort { get; set; } = 7777;

            // Branch ID for patching (default: "main").
            public string BranchId { get; set; } = "main";

            // Relative path to the game client executable.
            public string Executable { get; set; } = @"AOC\Binaries\Win64\AOCClient-Win64-Shipping.exe";

            // Extra command-line arguments appended to the launch string.
            public string Arguments { get; set; }

            // File storage location (unused in emulator mode).
            public string FileStorage { get; set; } = "";
        }
        
        // Launcher configuration — used by BuildConnectionInfosReply and other methods.
        private readonly Config _config;

        /// <summary>
        /// UDP tether port the game client must connect to. Appended to the launch
        /// args as LauncherTetherPort=&lt;port. Reads tether_port from config
        /// and stamps it onto the AOCClient command line.
        /// </summary>
        public int TetherPort { get; set; } = 19021;

        /// <summary>
        /// Game server IP:port advertised to the client as launch args.
        /// Defaults to 7777 but must be reconciled to the real UDP game-server port
        /// (7229) by the host before the client can connect.
        /// </summary>
        public int GameServerPort
        {
            get => _config.GameServerPort;
            set => _config.GameServerPort = value;
        }

        /// <summary>
        /// Creates a new LauncherEmulator with the given configuration (or default config if null).
        /// </summary>
        /// <param name="config">Optional LauncherEmulator.Config; defaults to new Config if null.</param>
        public LauncherEmulator(Config? config = null) => _config = config ?? new Config();

        /// <summary>
        /// Builds an IsNdaSignedReply: always returns success with IsSigned=true in emulator mode.
        /// </summary>
        /// <returns>An IsNdaSignedReply with success status and an "emu" tag.</returns>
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

        /// <summary>
        /// Builds a SignNdaReply: always returns success in emulator mode (NDA is pre-signed).
        /// </summary>
        /// <returns>A SignNdaReply with success status and an "emu" tag.</returns>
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

        /// <summary>
        /// Builds GetGameClientConnectionInfosReply: the key RPC that tells the client where to connect.
        /// Constructs the launch args string from IP:port + custom arguments + tether port, then returns
        /// the executable path, branch ID, and full command line.
        /// </summary>
        /// <returns>A GetGameClientConnectionInfosReply with the launch command string.</returns>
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

        /// <summary>
        /// Builds GetUrlFromTokenReply: returns a stub resource URL with a 1-hour expiry.
        /// </summary>
        /// <returns>A GetUrlFromTokenReply with a stub HTTPS URL and an "emu" tag.</returns>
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

        /// <summary>
        /// Builds GetGamePatchToLatestVersionReply (v1): returns ErrorNoPatchToTargetVersion
        /// since the emulator has no patching infrastructure.
        /// </summary>
        /// <returns>A GetGamePatchToLatestVersionReply with ErrorNoPatchToTargetVersion status.</returns>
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

        /// <summary>
        /// Builds GetGamePatchToLatestVersionReply (v2): returns ErrorNoPatchToTargetVersion
        /// since the emulator has no patching infrastructure.
        /// </summary>
        /// <returns>A GetGamePatchToLatestVersionReply_v2 with ErrorNoPatchToTargetVersion status.</returns>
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

        /// <summary>
        /// Builds a KeepAliveReply MessageWrapper with the current Unix millisecond timestamp.
        /// </summary>
        /// <returns>A MessageWrapper with KeepAliveMessage containing the timestamp.</returns>
        public MessageWrapper BuildKeepAliveReply()
        {
            KeepAliveMessage message = new KeepAliveMessage { TimestampMsec = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() };
            return new MessageWrapper
            {
                StatusCode = IcsStatusCode.Success,
                MessageTypeName = ProtocolStrings.GrpcCommon.KeepAlive,
                MessageData = message.ToByteString(),
                SystemData = new SystemData { Tags = { ["emu"] = "true" } },
            };
        }

        /// <summary>
        /// r107d AOC_SESSION_STATE gate override for this surface (null/empty = env at call
        /// time; see <see cref="XClient.SessionStateGate"/>).
        /// </summary>
        public string? SessionStateMode { get; set; }

        /// <summary>
        /// r107d: roster provider for the armed player_session_state payload (wired to
        /// XClientEmulator.BuildArmedPlayerSessionState by the host). Null = empty records.
        /// </summary>
        public Func<IcsXClient.PlayerSessionState>? StateProvider { get; set; }

        // One-shot armed line per surface (stale-host law).
        private bool _sessionStateArmedLogged;

        /// <summary>
        /// Builds a SessionReply MessageWrapper: echoes the request type and returns success.
        /// With the session-state gate armed, SessionOpen rides the hand-encoded payload
        /// instead (raw|b64 in BOTH tags and data_map; bare echo for everything else).
        /// </summary>
        /// <param name="req">The incoming SessionRequest containing the request type.</param>
        /// <returns>A MessageWrapper with SessionReply echoing the request type.</returns>
        public MessageWrapper BuildSessionReply(SessionRequest req)
        {
            string mode = XClient.SessionStateGate.EffectiveMode(SessionStateMode);
            Console.WriteLine($"[ICS/Launcher] << SessionRequest type={req.RequestType} mode={mode}");

            SessionReply message = new SessionReply
            {
                ResultCode = IcsStatusCode.Success,
                RequestType = req.RequestType,
            };

            ByteString messageData = message.ToByteString();
            if (req.RequestType == SessionRequestType.Open && mode != "off")
            {
                IcsXClient.PlayerSessionState state = StateProvider?.Invoke() ?? new IcsXClient.PlayerSessionState();
                byte[] stateBytes = state.ToByteArray();
                byte[] valueBytes = mode == "b64"
                    ? System.Text.Encoding.ASCII.GetBytes(Convert.ToBase64String(stateBytes))
                    : stateBytes;
                messageData = ByteString.CopyFrom(XClient.SessionStateGate.BuildArmedReplyBytes(
                    IcsStatusCode.Success, req.RequestType, XClient.SessionStateGate.PingConfigJson, valueBytes));
                if (!_sessionStateArmedLogged)
                {
                    _sessionStateArmedLogged = true;
                    Console.WriteLine($"[ICS/Launcher] >> AOC_SESSION_STATE armed ({mode}): player_session_state = {stateBytes.Length} raw bytes into tags+data_map ({state.CharacterMiniRecords.Count} mini-record(s) from provider)");
                }
            }

            return new MessageWrapper
            {
                StatusCode = IcsStatusCode.Success,
                MessageTypeName = ProtocolStrings.GrpcCommon.SessionReply,
                MessageData = messageData,
                SystemData = new SystemData { Tags = { ["emu"] = "true" } },
            };
        }

        /// <summary>
        /// Builds an EchoReply MessageWrapper: echoes the incoming message type name with success status.
        /// </summary>
        /// <param name="incoming">The incoming MessageWrapper whose type name is echoed back.</param>
        /// <returns>A MessageWrapper echoing the original type name.</returns>
        public MessageWrapper BuildEchoReply(MessageWrapper incoming) => new()
        {
            StatusCode = IcsStatusCode.Success,
            MessageTypeName = incoming.MessageTypeName,
            SystemData = new SystemData { Tags = { ["emu"] = "true" } },
        };
    }
}