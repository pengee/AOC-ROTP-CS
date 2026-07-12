// Port of TetherServiceImpl auth-tag logic (services/tether/tether_service.h,
// handle_open_session ~791). The real tether is a custom UDP protocol
// (udp_tether_server.h); this captures the emulator auth tags that get stamped
// onto the tether response delivered to AOCClient.exe — the meaningful,
// testable part of the service.

namespace Aoc.Services.Tether;

/// <summary>Emulator auth tag values stamped onto tether replies.</summary>
public sealed class TetherAuthTags
{
    // https://release-global.ashesofcreation.com
    public string AuthEndpoint { get; set; } = "https://127.0.0.1:5001";
    public string AuthToken { get; set; } = "emulator-ics-token-deadbeef";
    public string RefreshToken { get; set; } = "emulator-refresh-deadbeef";
    public string Auth0AccessToken { get; set; } = "emulator-auth0-deadbeef";
    public string UserAgentPrefix { get; set; } = "AOC/1.0";
    public string GrpcMetadataMagicKey { get; set; } = "x-ics-auth";
    public string GrpcMetadataMagicVal { get; set; } = "emulator-magic";
    public string EacDeploymentId { get; set; } = "aoc-emulator";
    public string EacSandboxId { get; set; } = "emulator-sandbox";

    /// <summary>Apply the shared auth tags to a tag map (matches C++ handle_open_session).</summary>
    public void ApplyTo(IDictionary<string, string> tags)
    {
        tags["auth_endpoint"] = AuthEndpoint;
        tags["auth_token"] = AuthToken;
        tags["refresh_token"] = RefreshToken;
        tags["auth0_accesstoken"] = Auth0AccessToken;
        tags["user_agent_prefix"] = UserAgentPrefix;
        tags["grpc_metadata_magic_key"] = GrpcMetadataMagicKey;
        tags["grpc_metadata_magic_val"] = GrpcMetadataMagicVal;
        tags["eac_deployment_id"] = EacDeploymentId;
        tags["eac_sandbox_id"] = EacSandboxId;
    }
}

/// <summary>Builds the tether message tag maps for each message type.</summary>
public sealed class TetherSession
{
    private readonly TetherAuthTags _tags;

    public TetherSession(TetherAuthTags? tags = null) => _tags = tags ?? new TetherAuthTags();

    /// <summary>seq=0 echo: mirror client tags, then stamp auth tags.</summary>
    public Dictionary<string, string> BuildEchoTags(IReadOnlyDictionary<string, string> clientTags)
    {
        var tags = new Dictionary<string, string>(clientTags);
        _tags.ApplyTo(tags);
        return tags;
    }

    /// <summary>seq=1 reply_open_session: the packet the client waits for.</summary>
    public Dictionary<string, string> BuildOpenSessionReplyTags()
    {
        var tags = new Dictionary<string, string>
        {
            ["message_type_name"] = "reply_open_session",
            ["type"] = "reply_open_session",
            ["result"] = "ok",
        };
        _tags.ApplyTo(tags);
        return tags;
    }

    /// <summary>reply_close_session: acknowledge and disconnect.</summary>
    public Dictionary<string, string> BuildCloseSessionReplyTags()
    {
        return new Dictionary<string, string>
        {
            ["message_type_name"] = "reply_close_session",
            ["type"] = "reply_close_session",
        };
    }
}
