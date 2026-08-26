// ReSharper disable MemberHidesStaticFromOuterClass
// ReSharper disable IdentifierTypo

namespace Aoc.Services
{
    /// <summary>
    /// Centralized string constants for server ↔ client traffic.
    /// Covers tether message types, gRPC MessageTypeName values, f-tag identifiers,
    /// tether reply tag keys, stub tokens/magic values, and JWT payload strings.
    /// Excludes config/address strings (endpoints, game addresses, file paths).
    /// </summary>
    public static class ProtocolStrings
    {
        // ─── Stub token / magic values ────────────────────────────────────────────
        public const string StubAuthToken        = "emulator-ics-token-intrepidsucks";
        public const string StubRefreshToken     = "emulator-refresh-intrepidsucks";
        public const string StubAuth0AccessToken = "emulator-auth0-intrepidsucks";
        public const string UserAgentPrefix      = "AOC/1.0";
        public const string GrpcMetadataMagicVal = "emulator-magic";
        public const string EacDeploymentId      = "aoc-emulator";
        public const string EacSandboxId         = "emulator-sandbox";
        public const string TetherMagicKey       = "x-ics-auth";

        // ─── JWT payload strings ──────────────────────────────────────────────────
        public static class JwtStrings
        {
            public const string EmuTag              = "emu";
            public const string JwtTokenTypeAuth    = "auth";
            public const string JwtTokenTypeRefresh = "refresh";
        }
    
        // ─── Tether ───────────────
        #region TetherStrings
        public const string LauncherIdTrailer   = "launcher-id-101";

        /// <summary>
        /// Provides string constants for tether message types used
        /// in session management and communication between components.
        /// </summary>
        public static class TetherMessageTypes
        {
            public const string TetherRequestOpenSession    = "request_open_session";
            public const string TetherReplyOpenSession      = "reply_open_session";
            public const string TetherRequestCloseSession   = "request_close_session";
            public const string TetherReplyCloseSession     = "reply_close_session";
            public const string TetherRequestEcho           = "request_echo";
            public const string TetherReplyEcho             = "reply_echo";
            public const string TetherRequestConnectionInfo = "request_game_client_connection_info";
            public const string TetherReplyConnectionInfo   = "reply_game_client_connection_info";
        }

        /// <summary>
        /// Keys used in tether reply message Tags dictionaries.
        /// </summary>
        public static class TetherTagKeys
        {
            public const string MessageTypeName = "message_type_name";
            public const string Type            = "type";
            public const string Result          = "result";

            // Auth tags (applied via TetherAuthTags)
            public const string AuthEndpoint         = "auth_endpoint";
            public const string AuthToken            = "auth_token";
            public const string RefreshToken         = "refresh_token";
            public const string Auth0AccessToken     = "auth0_accesstoken";
            public const string UserAgentPrefix      = "user_agent_prefix";
            public const string GrpcMetadataMagicKey = "grpc_metadata_magic_key";
            public const string GrpcMetadataMagicVal = "grpc_metadata_magic_val";
            public const string EacDeploymentId      = "eac_deployment_id";
            public const string EacSandboxId         = "eac_sandbox_id";

            // Connection info tags
            public const string IcsHost           = "ics_host";
            public const string IcsPort           = "ics_port";
            public const string IcsEndpoint       = "ics_endpoint";
            public const string IcsAddress        = "ics_address";
            public const string ConnectionAddress = "connection_address";
            public const string ConnectionHost    = "connection_host";
            public const string ConnectionPort    = "connection_port";

            // XClient data map keys
            public const string PingClientConfigJson = "ics_ping_client_config.json";
            public const string PlayerSessionState   = "player_session_state";
        }
        #endregion

        // ─── gRPC ──────────────────────────
        #region gRPCStrings
        /// <summary>
        /// ics_common message types used across Auth, Launcher, and XClient services.
        /// </summary>
        public static class GrpcCommon
        {
            public const string SessionRequest  = "ics_common.SessionRequest";
            public const string SessionReply    = "ics_common.SessionReply";
            public const string KeepAlive       = "ics_common.KeepAliveMessage";
        }

        /// <summary>
        /// Provides constant string values for gRPC feature tags.
        /// </summary>
        public static class GrpcFTag
        {
            public const string FtagSession       = "ics_session";
            public const string FtagKeepAlive     = "ics_keep_alive";
            public const string FtagLobby         = "ics_lobby";
            public const string FtagPlayCharacter = "ics_play_character";
        }
        #endregion

        #region XClientStrings
        /// <summary>
        /// ics_x-client message types used by the XClient service.
        /// </summary>
        public static class GrpcXClient
        {
            // StampTags
            public const string FTag            = "ftag";
            public const string ServerId        = "server_id";
            public const string MessageUuid     = "msg_uuid";
            public const string ServerSessionId = "server_session_id";
            public const string ServerEpoch     = "server_epoch_nanosec";

            // Misc
            public const string StubAuthRefreshed    = "emu-auth-refreshed";
            public const string StubRefreshRefreshed = "emu-refresh-refreshed";
            public const string StubShopHandoffCode  = "emu-shop-code-000";

            // Request types
            public const string CheckGameVersionRequest   = "ics_xclient.CheckGameVersionRequest";
            public const string AuthRefreshRequest        = "ics_xclient.AuthRefreshRequest";
            public const string GetWorldsRequest          = "ics_xclient.GetWorldsRequest";
            public const string GameClientInterestEvent   = "ics_xclient.GameClientInterestEvent";
            public const string GetCharactersRequest      = "ics_xclient.GetCharactersRequest";
            public const string CheckCharacterNameRequest = "ics_xclient.CheckCharacterNameRequest";
            public const string CreateCharacterRequest    = "ics_xclient.CreateCharacterRequest";
            public const string SelectCharacterRequest    = "ics_xclient.SelectCharacterRequest";
            public const string CanDeleteCharacterRequest = "ics_xclient.CanDeleteCharacterRequest";
            public const string DeleteCharacterRequest    = "ics_xclient.DeleteCharacterRequest";
            public const string PlayRequest               = "ics_xclient.PlayRequest";
            public const string PlayEndRequest            = "ics_xclient.PlayEndRequest";
            public const string GetShopHandoffCodeRequest = "ics_xclient.GetShopHandoffCodeRequest";

            // Reply types
            public const string CheckGameVersionReply   = "ics_xclient.CheckGameVersionReply";
            public const string AuthRefreshReply        = "ics_xclient.AuthRefreshReply";
            public const string GetWorldsReply          = "ics_xclient.GetWorldsReply";
            public const string WorldStatusEvent        = "ics_xclient.WorldStatusEvent";
            public const string GetCharactersReply      = "ics_xclient.GetCharactersReply";
            public const string CheckCharacterNameReply = "ics_xclient.CheckCharacterNameReply";
            public const string CreateCharacterReply    = "ics_xclient.CreateCharacterReply";
            public const string SelectCharacterReply    = "ics_xclient.SelectCharacterReply";
            public const string CanDeleteCharacterReply = "ics_xclient.CanDeleteCharacterReply";
            public const string DeleteCharacterReply    = "ics_xclient.DeleteCharacterReply";
            public const string PlayReply               = "ics_xclient.PlayReply";
            public const string PlayRequestStatusReport = "ics_xclient.PlayRequestStatusReport";
            public const string PlayEndReply            = "ics_xclient.PlayEndReply";
            public const string GetShopHandoffCodeReply = "ics_xclient.GetShopHandoffCodeReply";
        }
        #endregion
    }
}