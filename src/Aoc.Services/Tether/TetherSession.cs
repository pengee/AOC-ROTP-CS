namespace Aoc.Services.Tether;

/// <summary>
/// Emulator auth tag values stamped onto tether replies. Mirrors C++ handle_open_session
/// which sets auth_endpoint, auth_token, refresh_token, grpc_metadata_magic_val, etc.
/// </summary>
public sealed class TetherAuthTags
{
    // The gRPC/HTTPS endpoint the client uses for auth and ICS services (5001).
    public string AuthEndpoint { get; set; } = "https://127.0.0.1:5001";

    // Stub ICS auth token delivered to AOCClient.exe via tether reply_open_session.
    public string AuthToken { get; set; } = "emulator-ics-token-deadbeef";

    // Stub refresh token paired with AuthToken.
    public string RefreshToken { get; set; } = "emulator-refresh-deadbeef";

    // Stub Auth0 access token for the gRPC metadata chain.
    public string Auth0AccessToken { get; set; } = "emulator-auth0-deadbeef";

    // User-agent prefix stamped on auth metadata (AOC/1.0).
    public string UserAgentPrefix { get; set; } = "AOC/1.0";

    // Key name for the magic auth value in gRPC metadata (x-ics-auth).
    public string GrpcMetadataMagicKey { get; set; } = "x-ics-auth";

    // Magic auth value stamped on tether replies for emulator identification.
    public string GrpcMetadataMagicVal { get; set; } = "emulator-magic";

    // EAC deployment ID used by Easy Anti-Cheat for server identification.
    public string EacDeploymentId { get; set; } = "aoc-emulator";

    // EAC sandbox ID — the emulator runs in its own sandbox.
    public string EacSandboxId { get; set; } = "emulator-sandbox";

    /// <summary>
    /// Applies all shared auth tags to the given tag map, matching the C++ handle_open_session behavior.
    /// </summary>
    /// <param name="tags">The dictionary to populate with auth endpoint, tokens, and metadata values.</param>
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

/// <summary>
/// Builds the tether message tag maps for each message type: echo, open session, and close session.
/// Delegates to TetherAuthTags for the shared auth tag values.
/// </summary>
public sealed class TetherSession
{
    // Shared auth tag values applied to open/echo replies.
    private readonly TetherAuthTags _tags;

    /// <summary>
    /// Creates a new TetherSession with the given auth tags (or default tags if null).
    /// </summary>
    /// <param name="tags">Optional TetherAuthTags instance; defaults to new TetherAuthTags if null.</param>
    public TetherSession(TetherAuthTags? tags = null) => _tags = tags ?? new TetherAuthTags();

    /// <summary>
    /// Builds echo reply tags by copying all client-provided tags then stamping the shared auth tags on top.
    /// Mirrors the C++ seq=0 echo behavior where client metadata is preserved and auth values are added.
    /// </summary>
    /// <param name="clientTags">The dictionary of tags provided by the client in the request.</param>
    /// <returns>A new dictionary with client tags plus all auth tag values applied.</returns>
    public Dictionary<string, string> BuildEchoTags(IReadOnlyDictionary<string, string> clientTags)
    {
        Dictionary<string, string> tags = new Dictionary<string, string>(clientTags);
        _tags.ApplyTo(tags);
        return tags;
    }

    /// <summary>
    /// Builds reply_open_session tags — the packet the client waits for to complete tether handshake.
    /// Sets message_type_name, type, result="ok", then applies all auth tags (endpoint, tokens, metadata).
    /// </summary>
    /// <returns>A dictionary with session reply type, success status, and all auth tag values.</returns>
    public Dictionary<string, string> BuildOpenSessionReplyTags()
    {
        Dictionary<string, string> tags = new Dictionary<string, string>
        {
            ["message_type_name"] = "reply_open_session",
            ["type"] = "reply_open_session",
            ["result"] = "ok",
        };
        _tags.ApplyTo(tags);
        return tags;
    }

    /// <summary>
    /// Builds reply_close_session tags — a simple ack-style reply that signals session closure.
    /// Does not include auth tags; only sets message_type_name and type to "reply_close_session".
    /// </summary>
    /// <returns>A dictionary with close session type identifiers.</returns>
    public Dictionary<string, string> BuildCloseSessionReplyTags() => new()
    {
        ["message_type_name"] = "reply_close_session",
        ["type"] = "reply_close_session",
    };
}
