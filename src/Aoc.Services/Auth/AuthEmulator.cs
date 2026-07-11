// Port of AuthServiceImpl (services/auth/auth_service.h) emulation-mode logic.
// This is the testable core: JWT minting, reply builders, and stream
// (session/keepalive) message handling. The gRPC wrapper lives in
// AuthServiceImpl.cs.

using System.Security.Cryptography;
using Google.Protobuf;
using System.Text;
using IcsCommon;
using IcsAuth;

namespace Aoc.Services.Auth;

public sealed class AuthEmulator
{
    // JWT lifetime: 20 minutes (matches C++ generate_jwt exp = now + 1200s).
    public const int JwtLifetimeSeconds = 1200;

    private readonly RandomNumberGenerator _numberGenerator = RandomNumberGenerator.Create();

    private const string AuthString = "auth";
    private const string EmuString = "emu";
    private const string RefreshString = "refresh";

    public const string SessionRequestMessage = "ics_common.SessionRequest";
    public const string SessionReplyMessage = "ics_common.SessionReply";
    public const string KeepAliveMessage = "ics_common.KeepAliveMessage";
    
    /// <summary>
    /// Generate a random hex string of the given length (chars).
    /// </summary>
    /// <param name="chars"></param>
    /// <returns></returns>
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
    /// Mint a fake but structurally valid HS256 JWT (header.payload.sig).
    /// </summary>
    /// <param name="tokenType"></param>
    /// <returns></returns>
    public string GenerateJwt(string tokenType)
    {
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        long expiration = now + JwtLifetimeSeconds;
        string jti = RandomHex(32);
        string accountId = RandomHex(32);

        const string header = "{\"alg\":\"HS256\",\"typ\":\"JWT\"}";
        string payload = $"{{\"iss\":\"ics_go\",\"sub\":\"auth\",\"exp\":{expiration},\"iat\":{now}," +
                         $"\"jti\":\"{jti}\",\"User\":{{\"token_type\":\"{tokenType}\"," +
                         $"\"username\":\"emu_player\",\"account_id\":\"{accountId}\"," +
                         $"\"auth0_access_token\":\"\",\"auth0_refresh_token\":\"\"," +
                         $"\"auth0_expire_time\":{expiration},\"is_steam_login\":true}}}}";

        // 32-byte fake signature.
        byte[] signature = new byte[32];
        _numberGenerator.GetBytes(signature);

        return Base64Url(header) + "." + Base64Url(payload) + "." + Base64Url(signature);
    }

    /// <summary>
    /// Emulation username/password auth reply.
    /// </summary>
    /// <returns></returns>
    public UnaryAuthBeginReply BuildAuthBeginReply()
    {
        UnaryAuthBeginReply reply = new UnaryAuthBeginReply
        {
            ResultCode = AuthResultCode.Success,
            AuthToken = GenerateJwt(AuthString),
            RefreshToken = GenerateJwt(RefreshString),
            SystemData = new SystemData
            {
                Tags = { [EmuString] = "true" }
            }
        };
        return reply;
    }

    /// <summary>
    /// Emulation Steam-ticket auth reply (primary flow).
    /// </summary>
    /// <returns></returns>
    public UnaryAuthBeginSteamReply BuildSteamReply()
    {
        UnaryAuthBeginSteamReply reply = new UnaryAuthBeginSteamReply
        {
            ResultCode = AuthResultCode.Success,
            AuthToken = GenerateJwt(AuthString),
            RefreshToken = GenerateJwt(RefreshString),
            OauthAuthToken = GenerateJwt(AuthString),
            OauthRefreshToken = GenerateJwt(RefreshString),
            SystemData = new SystemData
            {
                Tags = { [EmuString] = "true" }
            }
        };
        return reply;
    }

    /// <summary>
    /// Emulation token-refresh reply.
    /// </summary>
    /// <returns></returns>
    public UnaryAuthRefreshReply BuildRefreshReply()
    {
        UnaryAuthRefreshReply reply = new UnaryAuthRefreshReply
        {
            ResultCode = AuthResultCode.Success,
            AuthToken = GenerateJwt(AuthString),
            RefreshToken = GenerateJwt(RefreshString),
            SystemData = new SystemData
            {
                Tags = { [EmuString] = "true" }
            }
        };
        return reply;
    }

    /// <summary>
    /// Build a KeepAlive response wrapper.
    /// </summary>
    /// <returns></returns>
    public MessageWrapper BuildKeepAliveReply()
    {
        KeepAliveMessage message = new KeepAliveMessage { TimestampMsec = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() };
        return new MessageWrapper
        {
            StatusCode = IcsStatusCode.Success,
            MessageTypeName = KeepAliveMessage,
            MessageData = message.ToByteString(),
            SystemData = new SystemData { Tags = { [EmuString] = "true" } },
        };
    }

    /// <summary>
    /// Build a SessionReply wrapper for an incoming SessionRequest.
    /// </summary>
    /// <param name="req"></param>
    /// <returns></returns>
    public MessageWrapper BuildSessionReply(SessionRequest req)
    {
        SessionReply reply = new SessionReply
        {
            ResultCode = IcsStatusCode.Success,
            RequestType = req.RequestType,
        };
        
        return new MessageWrapper
        {
            StatusCode = IcsStatusCode.Success,
            MessageTypeName = SessionReplyMessage,
            MessageData = reply.ToByteString(),
            SystemData = new SystemData { Tags = { [EmuString] = "true" } },
        };
    }

    /// <summary>
    /// Echo an unknown message type back with success.
    /// </summary>
    /// <param name="incoming"></param>
    /// <returns></returns>
    public MessageWrapper BuildEchoReply(MessageWrapper incoming)
    {
        return new MessageWrapper
        {
            StatusCode = IcsStatusCode.Success,
            MessageTypeName = incoming.MessageTypeName,
            SystemData = new SystemData { Tags = { [EmuString] = "true" } },
        };
    }

    private static string Base64Url(string stringValue) => Base64Url(Encoding.UTF8.GetBytes(stringValue));

    /// <summary>
    /// URL-safe base64, no padding.
    /// </summary>
    /// <param name="data"></param>
    /// <returns></returns>
    private static string Base64Url(byte[] data) => Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
