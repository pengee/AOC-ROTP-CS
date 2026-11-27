using System.Text;
using Google.Protobuf;
using IcsCommon;

namespace Aoc.Services.XClient
{
    /// <summary>
    /// r107d shared session-state gate. Three gRPC surfaces answer SessionRequest
    /// (ics_common.SessionRequest): Auth, Launcher, and XClient - and which one the game
    /// client opens its session on was never verified. When the gate is armed, EVERY surface
    /// answers SessionOpen with the player_session_state payload (exact protobuf bytes for
    /// "raw", base64 for "b64") in BOTH the tags(3) and data_map(4) homes; the genuine wire
    /// format was never captured, so one live run discriminates format x home in one shot.
    /// Mode resolution is CALL-TIME (env AOC_SESSION_STATE) unless an instance property
    /// overrides - the r107c construction-time read produced an off/raw split in the host
    /// console, so timing must not be part of the gate.
    /// </summary>
    public static class SessionStateGate
    {
        // Ping configuration JSON - advertised in SessionOpen replies on every surface
        // (moved from XClientEmulator r107d so Auth/Launcher arm identically).
        public const string PingConfigJson = "{\"log_level\":\"info\",\"ping_hosts\":[{\"host\":\"ping-eunorth1.ashesofcreation.com\",\"name\":\"eunorth1\"},{\"host\":\"ping-uswest0.ashesofcreation.com\",\"name\":\"uswest0\"}],\"ping_period_msec\":2000,\"version\":\"0.2.13\"}";

        /// <summary>
        /// Resolves the effective mode for an emulator instance. Precedence: explicit override
        /// &gt; app command-line args (the StartServer.bat %* habit: "AOC_SESSION_STATE raw" pair
        /// or "AOC_SESSION_STATE=raw" single-token) &gt; environment &gt; off. The r107c+d gate
        /// read env only, so bat-arg launches showed [HOST] AOC_SESSION_STATE -> raw (via
        /// GameServerHost.GetCommandLineArg's args-first echo) while the session surfaces
        /// silently stayed off - exactly this function's job is to make both spellings agree.
        /// Unknown values degrade to off.
        /// </summary>
        /// <param name="instanceOverride">The per-emulator SessionStateMode (null/empty = auto-detect).</param>
        /// <returns>"off" | "raw" | "b64" (lowercased, trimmed; unknown values = "off").</returns>
        public static string EffectiveMode(string? instanceOverride)
        {
            if (!string.IsNullOrWhiteSpace(instanceOverride))
            {
                return Normalize(instanceOverride);
            }

            string[] args = Environment.GetCommandLineArgs();
            for (int i = 1; i < args.Length; i++)
            {
                if (string.Equals(args[i], "AOC_SESSION_STATE", StringComparison.OrdinalIgnoreCase))
                {
                    if (i + 1 < args.Length) { return Normalize(args[i + 1]); }
                    return "off";
                }

                if (args[i].StartsWith("AOC_SESSION_STATE=", StringComparison.OrdinalIgnoreCase))
                {
                    return Normalize(args[i]["AOC_SESSION_STATE=".Length..]);
                }
            }

            return Normalize(Environment.GetEnvironmentVariable("AOC_SESSION_STATE"));
        }

        // Trim + lowercase + whitelist; anything unrecognized (including null) = "off".
        private static string Normalize(string? raw)
        {
            string mode = (raw ?? "off").Trim().ToLowerInvariant();
            return mode is "raw" or "b64" ? mode : "off";
        }

        /// <summary>
        /// Hand-encodes a SessionReply that carries the session-state payload as EXACT bytes
        /// (a .NET string map value cannot hold invalid UTF-8 - the typed emitter corrupts
        /// them with U+FFFD). Fields: 1 result_code (varint, non-zero only), 2 request_type
        /// (varint, non-zero only), 3 tags (map entry submessages), 4 data_map (map entry
        /// submessages). Field 5 (data_string) is deliberately unused.
        /// </summary>
        /// <param name="resultCode">Status code from the typed reply.</param>
        /// <param name="requestType">The echoed request type.</param>
        /// <param name="pingConfigJson">The ping config JSON (advertised like the off-path).</param>
        /// <param name="sessionStateValueBytes">player_session_state payload: raw protobuf bytes ("raw") or base64 ("b64").</param>
        /// <returns>The serialized SessionReply message bytes.</returns>
        public static byte[] BuildArmedReplyBytes(IcsStatusCode resultCode, SessionRequestType requestType,
            string pingConfigJson, byte[] sessionStateValueBytes)
        {
            List<byte> outer = [];
            if (resultCode != IcsStatusCode.Success)
            {
                RawProtoCodec.EncodeTag(outer, 1, 0);
                RawProtoCodec.EncodeVarint(outer, (ulong) resultCode);
            }

            if (requestType != SessionRequestType.Invalid)
            {
                RawProtoCodec.EncodeTag(outer, 2, 0);
                RawProtoCodec.EncodeVarint(outer, (ulong) requestType);
            }

            byte[] pingBytes = Encoding.UTF8.GetBytes(pingConfigJson);
            AppendMapEntry(outer, 3, ProtocolStrings.TetherTagKeys.PingClientConfigJson, pingBytes);
            AppendMapEntry(outer, 3, ProtocolStrings.TetherTagKeys.PlayerSessionState, sessionStateValueBytes);
            AppendMapEntry(outer, 4, ProtocolStrings.TetherTagKeys.PingClientConfigJson, pingBytes);
            AppendMapEntry(outer, 4, ProtocolStrings.TetherTagKeys.PlayerSessionState, sessionStateValueBytes);
            return [.. outer];
        }

        /// <summary>
        /// Appends one map&lt;string,string&gt; entry as a length-delimited submessage at the
        /// given field number: key = field 1 (string), value = field 2 (RAW bytes, no UTF-8
        /// re-encode - that byte smuggling is the entire point of the hand-encoder).
        /// </summary>
        /// <param name="outer">The message bytes being built.</param>
        /// <param name="field">The repeated map-entry field number.</param>
        /// <param name="key">The map key.</param>
        /// <param name="value">The map value bytes.</param>
        private static void AppendMapEntry(List<byte> outer, uint field, string key, byte[] value)
        {
            List<byte> entry = [];
            RawProtoCodec.EncodeString(entry, 1, key);
            RawProtoCodec.EncodeBytes(entry, 2, value);
            RawProtoCodec.EncodeBytes(outer, field, [.. entry]);
        }
    }
}
