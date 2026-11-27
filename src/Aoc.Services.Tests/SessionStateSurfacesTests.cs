using System;
using Aoc.Services.Auth;
using Aoc.Services.Launcher;
using Aoc.Services.XClient;
using Google.Protobuf;
using IcsCommon;
using IcsXClient;
using Xunit;

namespace Aoc.Services.Tests
{
    /// <summary>
    /// Serializes every test that touches AOC_SESSION_STATE (env reads at call time vs the
    /// one test that sets/clears the env var) - xUnit parallelizes test CLASSES otherwise.
    /// </summary>
    [CollectionDefinition("SessionStateGate")]
    public class SessionStateGateCollection
    {
    }

    /// <summary>
    /// r107d: the player_session_state gate must arm on EVERY SessionRequest surface
    /// (Auth, Launcher, XClient) - the r107c XClient-only wiring missed the surface the
    /// game client actually opens its session on (armed line never fired in either live run).
    /// These tests pin the off-path (bare echo byte-identity) and the armed payload on the
    /// two surfaces that previously ignored the gate.
    /// </summary>
    [Collection("SessionStateGate")]
    public class SessionStateSurfacesTests
    {
        private static SessionRequest OpenReq() => new() { RequestType = SessionRequestType.Open };

        private static Func<PlayerSessionState> RosterProvider() => () => new PlayerSessionState
        {
            CharacterMiniRecords =
            {
                new PlayerCharacterMiniRecord { CharacterId = "id-1", CharacterName = "Hero", WorldId = "w-1" },
            },
        };

        /// <summary>
        /// Wire-level map-entry extractor: finds the map&lt;string,string&gt; entry with the
        /// given key at the given repeated-entry field number; returns the RAW value bytes.
        /// </summary>
        private static byte[]? MapValue(byte[] message, uint mapField, string key)
        {
            foreach (RawProtoCodec.Field entry in RawProtoCodec.Decode(message))
            {
                if (entry.FieldNum != mapField || entry.WireType != 2) { continue; }
                string? entryKey = null;
                byte[]? entryValue = null;
                foreach (RawProtoCodec.Field f in RawProtoCodec.Decode(entry.Bytes))
                {
                    if (f.FieldNum == 1 && f.WireType == 2) { entryKey = System.Text.Encoding.UTF8.GetString(f.Bytes); }
                    if (f.FieldNum == 2 && f.WireType == 2) { entryValue = f.Bytes; }
                }

                if (entryKey == key) { return entryValue; }
            }

            return null;
        }

        /// <summary>
        /// Auth surface, gate off (default): reply stays the bare typed echo - byte-identical.
        /// </summary>
        [Fact]
        public void Auth_OffMode_BareEchoUnchanged()
        {
            AuthEmulator emulator = new();
            SessionReply reply = SessionReply.Parser.ParseFrom(emulator.BuildSessionReply(OpenReq()).MessageData);
            Assert.Equal(IcsStatusCode.Success, reply.ResultCode);
            Assert.Equal(SessionRequestType.Open, reply.RequestType);
            Assert.Empty(reply.DataMap);
            Assert.Empty(reply.Tags);
        }

        /// <summary>
        /// Auth surface, raw mode: the exact protobuf bytes land in BOTH homes and parse back
        /// to the provider's roster.
        /// </summary>
        [Fact]
        public void Auth_RawMode_CarriesExactBytesInBothHomes()
        {
            AuthEmulator emulator = new() { SessionStateMode = "raw", StateProvider = RosterProvider() };
            byte[] message = emulator.BuildSessionReply(OpenReq()).MessageData.ToByteArray();

            byte[] rawTags = MapValue(message, 3, ProtocolStrings.TetherTagKeys.PlayerSessionState)!;
            byte[] rawMap = MapValue(message, 4, ProtocolStrings.TetherTagKeys.PlayerSessionState)!;
            Assert.NotNull(rawTags);
            Assert.Equal(rawTags, rawMap);
            PlayerSessionState state = PlayerSessionState.Parser.ParseFrom(rawTags);
            Assert.Single(state.CharacterMiniRecords, r => r.CharacterId == "id-1" && r.CharacterName == "Hero" && r.WorldId == "w-1");
        }

        /// <summary>
        /// Launcher surface, b64 mode: typed parse works and the value is base64 of the state.
        /// </summary>
        [Fact]
        public void Launcher_B64Mode_CarriesBase64InBothHomes()
        {
            LauncherEmulator emulator = new() { SessionStateMode = "b64", StateProvider = RosterProvider() };
            byte[] message = emulator.BuildSessionReply(OpenReq()).MessageData.ToByteArray();

            SessionReply reply = SessionReply.Parser.ParseFrom(message);
            Assert.Equal(
                reply.Tags[ProtocolStrings.TetherTagKeys.PlayerSessionState],
                reply.DataMap[ProtocolStrings.TetherTagKeys.PlayerSessionState]);
            PlayerSessionState state = PlayerSessionState.Parser.ParseFrom(
                Convert.FromBase64String(reply.DataMap[ProtocolStrings.TetherTagKeys.PlayerSessionState]));
            Assert.Single(state.CharacterMiniRecords, r => r.CharacterName == "Hero");
        }

        /// <summary>
        /// Gate helper: explicit instance override beats the environment; unknown values
        /// degrade to off (never crash a session reply path).
        /// </summary>
        [Fact]
        public void Gate_EffectiveMode_PreferOverrideAndDegradeUnknown()
        {
            Environment.SetEnvironmentVariable("AOC_SESSION_STATE", "b64");
            try
            {
                Assert.Equal("raw", SessionStateGate.EffectiveMode("RAW"));
                Assert.Equal("b64", SessionStateGate.EffectiveMode(null));
                Assert.Equal("off", SessionStateGate.EffectiveMode("nonsense"));
            }
            finally
            {
                Environment.SetEnvironmentVariable("AOC_SESSION_STATE", null);
            }
        }
    }
}
