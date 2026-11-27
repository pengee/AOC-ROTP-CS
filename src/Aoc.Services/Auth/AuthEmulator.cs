using System.Security.Cryptography;
using Google.Protobuf;
using System.Text;
using IcsCommon;
using IcsAuth;

namespace Aoc.Services.Auth
{
    /// <summary>
    /// Pure Auth emulator: mints fake HS256 JWTs, builds auth begin/steam/refresh replies,
    /// and handles session/keep-alive/echo stream messages with deterministic stub data.
    /// </summary>
    public sealed class AuthEmulator
    {
        // JWT lifetime: 20 minutes (matches C++ generate_jwt exp = now + 1200s).
        public const int JwtLifetimeSeconds = 1200;

        // Cryptographically secure random number generator for token/hex generation.
        private readonly RandomNumberGenerator _numberGenerator = RandomNumberGenerator.Create();

        // Message type name constants for stream dispatch in AuthServiceImpl.
        public const string SessionRequestMessage = ProtocolStrings.GrpcCommon.SessionRequest;
        public const string SessionReplyMessage = ProtocolStrings.GrpcCommon.SessionReply;
        public const string KeepAliveMessage = ProtocolStrings.GrpcCommon.KeepAlive;
    
        /// <summary>
        /// Generates a random hex string of the specified character length using a cryptographically
        /// secure random number generator. Each hex pair comes from one random byte.
        /// </summary>
        /// <param name="chars">The number of hex characters to produce (must be positive).</param>
        /// <returns>A lowercase hex string of exactly `chars` characters.</returns>
        public string RandomHex(int chars)
        {
            byte[] bytes = new byte[(chars + 1) / 2];
            _numberGenerator.GetBytes(bytes);
            StringBuilder builder = new StringBuilder(chars);
            for (int i = 0; i < chars; i++)
            {
                builder.Append("0123456789abcdef"[(bytes[i / 2] >> ((i % 2) * 4)) & 0xF]);
            }
            return builder.ToString();
        }

        /// <summary>
        /// Mints a fake but structurally valid HS256 JWT with header (alg=HS256, typ=JWT),
        /// payload (iss, sub, exp, iat, jti, User with token_type/username/account_id),
        /// and a 32-byte random signature. Tokens are URL-safe base64 encoded.
        /// </summary>
        /// <param name="tokenType">The token type to embed in the JWT User payload (e.g., "auth", "refresh").</param>
        /// <returns>A three-part HS256 JWT string (header.payload.signature).</returns>
        public string GenerateJwt(string tokenType)
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            long expiration = now + JwtLifetimeSeconds;
            string jti = RandomHex(32);
            string accountId = RandomHex(32);
            string username = RandomHex(32); //"emu_player";

            const string header = "{\"alg\":\"HS256\",\"typ\":\"JWT\"}";
            string payload = $"{{\"iss\":\"ics_go\",\"sub\":\"auth\",\"exp\":{expiration},\"iat\":{now}," +
                             $"\"jti\":\"{jti}\",\"User\":{{\"token_type\":\"{tokenType}\"," +
                             $"\"username\":\"{username}\",\"account_id\":\"{accountId}\"," +
                             $"\"auth0_access_token\":\"\",\"auth0_refresh_token\":\"\"," +
                             $"\"auth0_expire_time\":{expiration},\"is_steam_login\":true}}}}";

            // 32-byte fake signature.
            byte[] signature = new byte[32];
            _numberGenerator.GetBytes(signature);
        
            return $"{Base64Url(header)}.{Base64Url(payload)}.{Base64Url(signature)}";
        }

        /// <summary>
        /// Builds a UnaryAuthBeginReply for username/password auth: generates fresh JWT tokens
        /// for both auth and refresh, returns success with an "emu" tag.
        /// </summary>
        /// <returns>A UnaryAuthBeginReply with success status and freshly minted JWT tokens.</returns>
        public UnaryAuthBeginReply BuildAuthBeginReply() => new()
        {
            ResultCode = AuthResultCode.Success,
            AuthToken = GenerateJwt(ProtocolStrings.JwtStrings.JwtTokenTypeAuth),
            RefreshToken = GenerateJwt(ProtocolStrings.JwtStrings.JwtTokenTypeRefresh),
            SystemData = new SystemData
            {
                Tags = { [ProtocolStrings.JwtStrings.EmuTag] = "true" }
            }
        };

        /// <summary>
        /// Builds a UnaryAuthBeginSteamReply for Steam-ticket auth (primary flow): generates fresh JWT
        /// tokens for auth, refresh, and OAuth variants, returns success with an "emu" tag.
        /// </summary>
        /// <returns>A UnaryAuthBeginSteamReply with success status and freshly minted JWT tokens.</returns>
        public UnaryAuthBeginSteamReply BuildSteamReply() => new()
        {
            ResultCode = AuthResultCode.Success,
            AuthToken = GenerateJwt(ProtocolStrings.JwtStrings.JwtTokenTypeAuth),
            RefreshToken = GenerateJwt(ProtocolStrings.JwtStrings.JwtTokenTypeRefresh),
            OauthAuthToken = GenerateJwt(ProtocolStrings.JwtStrings.JwtTokenTypeAuth),
            OauthRefreshToken = GenerateJwt(ProtocolStrings.JwtStrings.JwtTokenTypeRefresh),
            SystemData = new SystemData
            {
                Tags = { [ProtocolStrings.JwtStrings.EmuTag] = "true" }
            }
        };

        /// <summary>
        /// Builds a UnaryAuthRefreshReply: generates fresh JWT tokens for auth and refresh,
        /// returns success with an "emu" tag. Mirrors the C++ token refresh flow.
        /// </summary>
        /// <returns>A UnaryAuthRefreshReply with success status and freshly minted JWT tokens.</returns>
        public UnaryAuthRefreshReply BuildRefreshReply() => new()
        {
            ResultCode = AuthResultCode.Success,
            AuthToken = GenerateJwt(ProtocolStrings.JwtStrings.JwtTokenTypeAuth),
            RefreshToken = GenerateJwt(ProtocolStrings.JwtStrings.JwtTokenTypeRefresh),
            SystemData = new SystemData
            {
                Tags = { [ProtocolStrings.JwtStrings.EmuTag] = "true" }
            }
        };

        /// <summary>
        /// Builds a KeepAlive response MessageWrapper with the current Unix millisecond timestamp,
        /// success status code, and an "emu" tag in SystemData.
        /// </summary>
        /// <returns>A MessageWrapper with KeepAliveMessage containing the timestamp.</returns>
        public MessageWrapper BuildKeepAliveReply()
        {
            KeepAliveMessage message = new KeepAliveMessage { TimestampMsec = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() };
            return new MessageWrapper
            {
                StatusCode = IcsStatusCode.Success,
                MessageTypeName = KeepAliveMessage,
                MessageData = message.ToByteString(),
                SystemData = new SystemData { Tags = { [ProtocolStrings.JwtStrings.EmuTag] = "true" } },
            };
        }

        /// <summary>
        /// r107d AOC_SESSION_STATE gate override for this surface (null/empty = env at call
        /// time; see <see cref="XClient.SessionStateGate"/>). The game client's session-open
        /// surface was never verified - all three surfaces arm so one run covers them.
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
        /// Builds a SessionReply MessageWrapper for an incoming SessionRequest: echoes the request
        /// type, sets success status, and adds an "emu" tag in SystemData. With the session-state
        /// gate armed, SessionOpen rides the hand-encoded payload instead (raw|b64 in BOTH
        /// tags and data_map; the bare echo stays for every other request type and for mode off).
        /// </summary>
        /// <param name="request">The incoming SessionRequest containing the request type to echo.</param>
        /// <returns>A MessageWrapper with SessionReply echoing the request type.</returns>
        public MessageWrapper BuildSessionReply(SessionRequest request)
        {
            string mode = XClient.SessionStateGate.EffectiveMode(SessionStateMode);
            Console.WriteLine($"[ICS/Auth] << SessionRequest type={request.RequestType} mode={mode}");

            SessionReply reply = new SessionReply
            {
                ResultCode = IcsStatusCode.Success,
                RequestType = request.RequestType,
            };

            ByteString messageData = reply.ToByteString();
            if (request.RequestType == SessionRequestType.Open && mode != "off")
            {
                IcsXClient.PlayerSessionState state = StateProvider?.Invoke() ?? new IcsXClient.PlayerSessionState();
                byte[] stateBytes = state.ToByteArray();
                byte[] valueBytes = mode == "b64"
                    ? Encoding.ASCII.GetBytes(Convert.ToBase64String(stateBytes))
                    : stateBytes;
                messageData = ByteString.CopyFrom(XClient.SessionStateGate.BuildArmedReplyBytes(
                    IcsStatusCode.Success, request.RequestType, XClient.SessionStateGate.PingConfigJson, valueBytes));
                if (!_sessionStateArmedLogged)
                {
                    _sessionStateArmedLogged = true;
                    Console.WriteLine($"[ICS/Auth] >> AOC_SESSION_STATE armed ({mode}): player_session_state = {stateBytes.Length} raw bytes into tags+data_map ({state.CharacterMiniRecords.Count} mini-record(s) from provider)");
                }
            }

            return new MessageWrapper
            {
                StatusCode = IcsStatusCode.Success,
                MessageTypeName = SessionReplyMessage,
                MessageData = messageData,
                SystemData = new SystemData { Tags = { [ProtocolStrings.JwtStrings.EmuTag] = "true" } },
            };
        }

        /// <summary>
        /// Echo an unknown message type back with success: copies the original type name,
        /// sets success status, and adds an "emu" tag in SystemData.
        /// </summary>
        /// <param name="message">The incoming MessageWrapper whose type name is echoed back.</param>
        /// <returns>A MessageWrapper echoing the original type name with success status.</returns>
        public MessageWrapper BuildEchoReply(MessageWrapper message) => new()
        {
            StatusCode = IcsStatusCode.Success,
            MessageTypeName = message.MessageTypeName,
            SystemData = new SystemData { Tags = { [ProtocolStrings.JwtStrings.EmuTag] = "true" } },
        };

        /// <summary>
        /// Overload that converts a string to UTF-8 bytes before URL-safe base64 encoding.
        /// </summary>
        /// <param name="stringValue">The string to encode.</param>
        /// <returns>A URL-safe base64-encoded string without padding.</returns>
        private static string Base64Url(string stringValue) => Base64Url(Encoding.UTF8.GetBytes(stringValue));

        /// <summary>
        /// Encodes a byte array as URL-safe base64 (replaces + with -, / with _), stripping padding (=).
        /// Used for JWT header/payload/signature encoding.
        /// </summary>
        /// <param name="data">The byte array to encode.</param>
        /// <returns>A URL-safe base64-encoded string without trailing padding characters.</returns>
        private static string Base64Url(byte[] data) => Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}