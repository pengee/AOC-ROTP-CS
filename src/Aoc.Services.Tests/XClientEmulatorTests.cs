using System;
using System.Collections.Generic;
using System.IO;
using Aoc.Services.XClient;
using Aoc.Store;
using Google.Protobuf;
using System.Text;
using IcsXClient;
using IcsCommon;
using Xunit;

namespace Aoc.Services.Tests
{
    /// <summary>
    /// xUnit tests for the XClient emulator pure logic. Covers session, worlds, characters,
    /// play lifecycle, shop handoff, echo, epoch timing, and RawProtoCodec parsing.
    /// Shares the SessionStateGate collection with SessionStateSurfacesTests (the call-time
    /// env reads must not race the one env-mutating test).
    /// </summary>
    [Collection("SessionStateGate")]
    public class XClientEmulatorTests
    {
        /// <summary>
        /// Creates a fresh XClientEmulator with no persistent character storage.
        /// </summary>
        private static XClientEmulator NewEmulator() => new(charactersPath: null);

        /// <summary>
        /// Constructs a MessageWrapper with the given type name and protobuf payload,
        /// tagging it with client="test" in SystemData.
        /// </summary>
        /// <param name="typeName">The protobuf message type name (e.g., "ics_xclient.PlayRequest").</param>
        /// <param name="inner">The serialized protobuf message payload.</param>
        /// <returns>A ready-to-send MessageWrapper for the XClient emulator.</returns>
        private static MessageWrapper Request(string typeName, IMessage inner) => new()
        {
            SystemData = new SystemData { Tags = { ["client"] = "test" } },
            MessageTypeName = typeName,
            MessageData = inner.ToByteString(),
        };

        /// <summary>
        /// Verifies that a SessionRequest with Open type returns success and includes
        /// both the ping config JSON and player session state in the DataMap.
        /// </summary>
        [Fact]
        public void SessionReply_Open_CarriesPingConfigAndSessionState()
        {
            XClientEmulator emulator = NewEmulator();
            MessageWrapper request = Request(ProtocolStrings.GrpcCommon.SessionRequest, new SessionRequest { RequestType = SessionRequestType.Open });
            SessionReply? reply = SessionReply.Parser.ParseFrom(emulator.BuildSessionReply(request).MessageData);

            Assert.Equal(IcsStatusCode.Success, reply.ResultCode);
            Assert.True(reply.DataMap.ContainsKey(ProtocolStrings.TetherTagKeys.PingClientConfigJson));
            Assert.True(reply.DataMap.ContainsKey(ProtocolStrings.TetherTagKeys.PlayerSessionState));
        }

        /// <summary>
        /// Verifies that BuildSessionReply echoes the request's SystemData tags and stamps
        /// server-side tags (server_id, ftag, msg_uuid) on the MessageWrapper.
        /// </summary>
        [Fact]
        public void SessionReply_EchoesSystemDataAndStampsServerTags()
        {
            XClientEmulator emulator = NewEmulator();
            MessageWrapper request = Request(ProtocolStrings.GrpcCommon.SessionRequest, new SessionRequest { RequestType = SessionRequestType.Open });
            MessageWrapper wrapper = emulator.BuildSessionReply(request);

            Assert.Equal(ProtocolStrings.GrpcCommon.SessionReply, wrapper.MessageTypeName);
            Assert.Equal("test", wrapper.SystemData.Tags["client"]);
            Assert.Equal("aoc-emu-local", wrapper.SystemData.Tags["server_id"]);
            Assert.Equal(ProtocolStrings.GrpcFTag.FtagSession, wrapper.SystemData.Tags["ftag"]);
            Assert.False(string.IsNullOrEmpty(wrapper.SystemData.Tags["msg_uuid"]));
        }

        /// <summary>
        /// Verifies that the KeepAlive response carries a positive Unix millisecond timestamp.
        /// </summary>
        [Fact]
        public void KeepAlive_HasTimestamp()
        {
            XClientEmulator emulator = NewEmulator();
            MessageWrapper wrapper = emulator.BuildKeepAlive(Request(ProtocolStrings.GrpcCommon.KeepAlive, new KeepAliveMessage()));
            KeepAliveMessage? keepAliveMessage = KeepAliveMessage.Parser.ParseFrom(wrapper.MessageData);
            Assert.True(keepAliveMessage.TimestampMsec > 0);
        }

        /// <summary>
        /// Verifies that a CheckGameVersionRequest with version "1.0.0" is marked as supported.
        /// </summary>
        [Fact]
        public void CheckGameVersion_Supported()
        {
            XClientEmulator emulator = NewEmulator();
            MessageWrapper wrapper = emulator.BuildCheckGameVersion(Request(ProtocolStrings.GrpcXClient.CheckGameVersionRequest, new CheckGameVersionRequest { GameVersion = "1.0.0" }));
            CheckGameVersionReply? reply = CheckGameVersionReply.Parser.ParseFrom(wrapper.MessageData);
            Assert.True(reply.Supported);
            Assert.Equal("", reply.Message);
        }

        /// <summary>
        /// Verifies that AuthRefresh returns the expected emulator-stub auth tokens.
        /// </summary>
        [Fact]
        public void AuthRefresh_ReturnsEmulatorTokens()
        {
            XClientEmulator emulator = NewEmulator();
            MessageWrapper wrapper = emulator.BuildAuthRefresh(Request(ProtocolStrings.GrpcXClient.AuthRefreshRequest, new AuthRefreshRequest { AuthToken = "x", RefreshToken = "y" }));
            AuthRefreshReply? reply = AuthRefreshReply.Parser.ParseFrom(wrapper.MessageData);
            Assert.Equal(ProtocolStrings.GrpcXClient.StubAuthRefreshed, reply.AuthToken);
            Assert.Equal(ProtocolStrings.GrpcXClient.StubRefreshRefreshed, reply.RefreshToken);
        }

        /// <summary>
        /// Verifies that GetWorlds returns exactly one emulator world with the expected ID and availability.
        /// </summary>
        [Fact]
        public void GetWorlds_ReturnsOneEmuWorld()
        {
            XClientEmulator emulator = NewEmulator();
            MessageWrapper wrapper = emulator.BuildGetWorlds(Request(ProtocolStrings.GrpcXClient.GetWorldsRequest, new GetWorldsRequest()));
            GetWorldsReply? reply = GetWorldsReply.Parser.ParseFrom(wrapper.MessageData);
            Assert.Single(reply.Worlds);
            Assert.Equal("aoc-emu-uswest0-local", reply.Worlds[0].WorldId);
            Assert.True(reply.Worlds[0].Available);
        }

        /// <summary>
        /// Verifies that BuildWorldStatusEvent produces a correctly typed message with at least one world entry.
        /// </summary>
        [Fact]
        public void WorldStatusEvent_PushedOnInterest()
        {
            XClientEmulator emulator = NewEmulator();
            MessageWrapper wrapper = emulator.BuildWorldStatusEvent();
            WorldStatusEvent? statusEvent = WorldStatusEvent.Parser.ParseFrom(wrapper.MessageData);
            Assert.Equal(ProtocolStrings.GrpcXClient.WorldStatusEvent, wrapper.MessageTypeName);
            Assert.Single(statusEvent.Worlds);
        }

        /// <summary>
        /// Creates a character named "Hero", then retrieves it — verifies the round-trip preserves
        /// the 32-character ID, name, and non-empty raw protobuf info blob.
        /// </summary>
        [Fact]
        public void CreateThenGetCharacters_RoundTrips()
        {
            XClientEmulator emulator = NewEmulator();
            const string world = "aoc-emu-uswest0-local";
            MessageWrapper wrapper = Request(ProtocolStrings.GrpcXClient.CreateCharacterRequest, new CreateCharacterRequest { CharacterName = "Hero", WorldId = world });
            CreateCharacterReply? reply = CreateCharacterReply.Parser.ParseFrom(emulator.BuildCreateCharacter(wrapper).MessageData);
            Assert.Equal(32, reply.CharacterId.Length);
            Assert.Equal("Hero", reply.CharacterName);
            Assert.NotEmpty(reply.CharacterInfoRaw);

            MessageWrapper messageWrapper = Request(ProtocolStrings.GrpcXClient.GetCharactersRequest, new GetCharactersRequest { WorldId = world });
            GetCharactersReply? charactersReply = GetCharactersReply.Parser.ParseFrom(emulator.BuildGetCharacters(messageWrapper).MessageData);
            Assert.Single(charactersReply.CharactersRaw);
        }

        /// <summary>
        /// Creates a character with presetGuid class="Tank" and verifies the archetype value
        /// extracted from the raw protobuf is ARCHETYPE_BASE + 7 (17754 for Tank).
        /// </summary>
        [Fact]
        public void CharacterProto_CarriesArchetypeFromClass()
        {
            XClientEmulator emulator = NewEmulator();
            const string world = "aoc-emu-uswest0-local";
            // Encode a JSON presetGuid with class="Tank", race="Kaelar", gender="Male".
            byte[] json = "{\"presetGuid\":{\"class\":\"Tank\",\"race\":\"Kaelar\",\"gender\":\"Male\"}}"u8.ToArray();
            MessageWrapper request = Request(ProtocolStrings.GrpcXClient.CreateCharacterRequest, new CreateCharacterRequest { CharacterName = "Tanky", WorldId = world, CreateCharacterInfoRaw = ByteString.CopyFrom(json) });
            emulator.BuildCreateCharacter(request);

            // Retrieve the character and extract field 100 from the raw protobuf blob.
            GetCharactersReply? charactersReply = GetCharactersReply.Parser.ParseFrom(emulator.BuildGetCharacters(Request(ProtocolStrings.GrpcXClient.GetCharactersRequest, new GetCharactersRequest { WorldId = world })).MessageData);

            byte[]? charProto = charactersReply.CharactersRaw[0].ToByteArray();
            byte[]? extractFieldRaw = RawProtoCodec.ExtractFieldRaw(charProto, 100);
            Assert.NotNull(extractFieldRaw);
            ulong archetype = 0UL;
        
            // Decode the varint fields from field 100 and extract field 5 (archetype).
            foreach (RawProtoCodec.Field f in RawProtoCodec.Decode(extractFieldRaw!))
            {
                if (f is { FieldNum: 5, WireType: 0 })
                {
                    archetype = f.Varint;
                }
            }
            Assert.Equal(17754UL, archetype); // Tank = ARCHETYPE_BASE + 7
        }

        /// <summary>THE r122d IDENTITY-THREADING PIN (run-B2 verdict 2026-12-09): the client's
        /// class identity is the character record's field-5 archetype id (NOT the game wire),
        /// so a forced game-side class must drive the record RESPONSES too. Override =
        /// response-only: field 5 answers Mage while the stored record stays Bard; the key map
        /// is strict (no silent Fighter fallback).</summary>
        [Fact]
        public void ResponseArchetypeOverride_DrivesField5_StoreUntouched()
        {
            XClientEmulator emulator = NewEmulator();
            const string world = "aoc-emu-uswest0-local";
            byte[] json = "{\"presetGuid\":{\"class\":\"Bard\",\"race\":\"Kaelar\",\"gender\":\"Male\"}}"u8.ToArray();
            emulator.BuildCreateCharacter(Request(ProtocolStrings.GrpcXClient.CreateCharacterRequest,
                new CreateCharacterRequest { CharacterName = "myhero", WorldId = world, CreateCharacterInfoRaw = ByteString.CopyFrom(json) }));

            static ulong ReadArchetype(XClientEmulator em, string world)
            {
                GetCharactersReply reply = GetCharactersReply.Parser.ParseFrom(em.BuildGetCharacters(
                    Request(ProtocolStrings.GrpcXClient.GetCharactersRequest, new GetCharactersRequest { WorldId = world })).MessageData);
                byte[] nested = RawProtoCodec.ExtractFieldRaw(reply.CharactersRaw[0].ToByteArray(), 100)!;
                ulong id = 0;
                foreach (RawProtoCodec.Field f in RawProtoCodec.Decode(nested))
                {
                    if (f is { FieldNum: 5, WireType: 0 }) { id = f.Varint; }
                }
                return id;
            }

            Assert.Equal(17747UL, ReadArchetype(emulator, world));   // Bard = BASE + 0 baseline

            Assert.True(emulator.TrySetResponseArchetype("mage", out ulong mageId));   // case-insensitive knob UX
            Assert.Equal(17750UL, mageId);                                             // BASE + 3 (wire-verified domain)
            Assert.Equal(17750UL, ReadArchetype(emulator, world));                      // response carries Mage
            Assert.Equal(17747UL, emulator.LastCharacterArchetypeId);                  // RECORD untouched (profile-selection input intact)

            Assert.False(emulator.TrySetResponseArchetype("Necromancer", out ulong unknown));  // strict, NO Fighter fallback
            Assert.Equal(0UL, unknown);
            Assert.Equal(17750UL, ReadArchetype(emulator, world));                     // failed set is inert
        }

        /// <summary>THE r122e PIN (run-B3 falsification of field 5): the client's class carrier
        /// is the CREATION PAYLOAD's embedded JSON - CreateInfoRaw = {1:{2:{1:"CustomizationDataKey",
        /// 2:JSON}}} with "class":"Bard" inside (boonthug's genuine 5,542-byte blob shape). The
        /// forced class must rewrite THAT TEXT in the response. The rebuild is bottom-up, so a
        /// different-length name (Summoner) keeps every enclosing LEN framing valid. The stored
        /// record stays verbatim Bard.</summary>
        [Fact]
        public void ResponseArchetypeOverride_PatchesCreationPayloadClass()
        {
            XClientEmulator emulator = NewEmulator();
            const string world = "aoc-emu-uswest0-local";
            string json = "{\"presetGuid\":\"0\",\"race\":\"Renkai\",\"class\":\"Bard\",\"faceMorphWeightMaps\":{\"forehead_Round\":0.49427276849746704}}";
            List<byte> inner = [];
            RawProtoCodec.EncodeBytes(inner, 1, System.Text.Encoding.UTF8.GetBytes("CustomizationDataKey"));
            RawProtoCodec.EncodeBytes(inner, 2, System.Text.Encoding.UTF8.GetBytes(json));
            List<byte> mid = [];
            RawProtoCodec.EncodeBytes(mid, 2, inner.ToArray());
            List<byte> createRaw = [];
            RawProtoCodec.EncodeBytes(createRaw, 1, mid.ToArray());
            emulator.BuildCreateCharacter(Request(ProtocolStrings.GrpcXClient.CreateCharacterRequest,
                new CreateCharacterRequest { CharacterName = "boonthug", WorldId = world,
                    CreateCharacterInfoRaw = ByteString.CopyFrom(createRaw.ToArray()) }));

            static string ReadClass(XClientEmulator em, string world)
            {
                GetCharactersReply reply = GetCharactersReply.Parser.ParseFrom(em.BuildGetCharacters(
                    Request(ProtocolStrings.GrpcXClient.GetCharactersRequest, new GetCharactersRequest { WorldId = world })).MessageData);
                byte[] f1 = RawProtoCodec.ExtractFieldRaw(reply.CharactersRaw[0].ToByteArray(), 100)!;   // the nested record block
                byte[] payload = RawProtoCodec.ExtractFieldRaw(f1, 1)!;                                  // the creation payload copy
                byte[] inner2 = RawProtoCodec.ExtractFieldRaw(payload, 2)!;
                byte[] jsonRaw = RawProtoCodec.ExtractFieldRaw(inner2, 2)!;
                return RawProtoCodec.ExtractJsonString(System.Text.Encoding.UTF8.GetString(jsonRaw), "class");
            }

            Assert.Equal("Bard", ReadClass(emulator, world));            // baseline verbatim

            Assert.True(emulator.TrySetResponseArchetype("mage", out _));
            Assert.Equal("Mage", ReadClass(emulator, world));            // patched, same-length name
            Assert.Equal(17747UL, emulator.LastCharacterArchetypeId);    // RECORD untouched

            Assert.True(emulator.TrySetResponseArchetype("Summoner", out _));   // +4 chars: LEN reframing
            Assert.Equal("Summoner", ReadClass(emulator, world));
            Assert.Equal(17753UL, ReadArchetypeViaNested(emulator, world));     // both sites agree

            static ulong ReadArchetypeViaNested(XClientEmulator em, string world)
            {
                GetCharactersReply reply = GetCharactersReply.Parser.ParseFrom(em.BuildGetCharacters(
                    Request(ProtocolStrings.GrpcXClient.GetCharactersRequest, new GetCharactersRequest { WorldId = world })).MessageData);
                byte[] nested = RawProtoCodec.ExtractFieldRaw(reply.CharactersRaw[0].ToByteArray(), 100)!;
                ulong id = 0;
                foreach (RawProtoCodec.Field f in RawProtoCodec.Decode(nested))
                {
                    if (f is { FieldNum: 5, WireType: 0 }) { id = f.Varint; }
                }
                return id;
            }
        }

        /// <summary>
        /// Verifies that an unused character name is reported as available.
        /// </summary>
        [Fact]
        public void CheckCharacterName_Available()
        {
            XClientEmulator emulator = NewEmulator();
            MessageWrapper wrapper = emulator.BuildCheckCharacterName(Request(ProtocolStrings.GrpcXClient.CheckCharacterNameRequest, new CheckCharacterNameRequest { CharacterName = "Bob" }));
            CheckCharacterNameReply? nameReply = CheckCharacterNameReply.Parser.ParseFrom(wrapper.MessageData);
            Assert.Equal("Bob", nameReply.CharacterName);
            Assert.True(nameReply.Available);
        }

        /// <summary>
        /// Verifies that SelectCharacter echoes back the provided character ID.
        /// </summary>
        [Fact]
        public void SelectCharacter_EchoesId()
        {
            XClientEmulator emulator = NewEmulator();
            MessageWrapper wrapper = emulator.BuildSelectCharacter(Request(ProtocolStrings.GrpcXClient.SelectCharacterRequest, new SelectCharacterRequest { CharacterId = "abc" }));
            Assert.Equal("abc", SelectCharacterReply.Parser.ParseFrom(wrapper.MessageData).CharacterId);
        }

        /// <summary>
        /// Verifies that CanDeleteCharacter returns true for any character ID in the emulator.
        /// </summary>
        [Fact]
        public void CanDelete_True()
        {
            XClientEmulator emulator = NewEmulator();
            MessageWrapper wrapper = emulator.BuildCanDeleteCharacter(Request(ProtocolStrings.GrpcXClient.CanDeleteCharacterRequest, new CanDeleteCharacterRequest { CharacterId = "abc" }));
            CanDeleteCharacterReply? reply = CanDeleteCharacterReply.Parser.ParseFrom(wrapper.MessageData);
            Assert.Equal("abc", reply.CharacterId);
            Assert.True(reply.CanDelete);
        }

        /// <summary>
        /// Creates a character named "Tmp", verifies it exists, deletes it, then confirms
        /// the character list is empty afterward.
        /// </summary>
        [Fact]
        public void DeleteCharacter_RemovesStored()
        {
            XClientEmulator emulator = NewEmulator();
            const string world = "aoc-emu-uswest0-local";
            string? created = CreateCharacterReply.Parser.ParseFrom(emulator.BuildCreateCharacter(Request(ProtocolStrings.GrpcXClient.CreateCharacterRequest, new CreateCharacterRequest { CharacterName = "Tmp", WorldId = world })).MessageData).CharacterId;

            // Verify the character exists before deletion.
            int before = GetCharactersReply.Parser.ParseFrom(emulator.BuildGetCharacters(Request(ProtocolStrings.GrpcXClient.GetCharactersRequest, new GetCharactersRequest { WorldId = world })).MessageData).CharactersRaw.Count;
            Assert.Equal(1, before);

            // Delete the character and verify the list is empty.
            emulator.BuildDeleteCharacter(Request(ProtocolStrings.GrpcXClient.DeleteCharacterRequest, new DeleteCharacterRequest { CharacterId = created, WorldId = world }));
            int after = GetCharactersReply.Parser.ParseFrom(emulator.BuildGetCharacters(Request(ProtocolStrings.GrpcXClient.GetCharactersRequest, new GetCharactersRequest { WorldId = world })).MessageData).CharactersRaw.Count;
            Assert.Equal(0, after);
        }

        /// <summary>
        /// Verifies the three-phase Play lifecycle: acknowledged phase returns status code,
        /// status report shows queue position 0, and final reply provides a 32-byte token
        /// plus the game connection string. Also checks LastCharacterName is set.
        /// </summary>
        [Fact]
        public void Play_ThreePhase_ReturnsConnection()
        {
            XClientEmulator emulator = NewEmulator();
            const string world = "aoc-emu-uswest0-local";
            string? id = CreateCharacterReply.Parser.ParseFrom(emulator.BuildCreateCharacter(Request(ProtocolStrings.GrpcXClient.CreateCharacterRequest, new CreateCharacterRequest { CharacterName = "Player", WorldId = world })).MessageData).CharacterId;

            // Phase 1: acknowledged reply.
            MessageWrapper ack = emulator.BuildPlayReplyAcknowledged(Request(ProtocolStrings.GrpcXClient.PlayRequest, new PlayRequest { CharacterId = id, WorldId = world }));
            Assert.Equal(IcsStatusCode.Acknowledged, ack.StatusCode);

            // Phase 2: status report shows zero queue position.
            PlayRequestStatusReport? status = PlayRequestStatusReport.Parser.ParseFrom(emulator.BuildPlayStatusReport().MessageData);
            Assert.Equal(0, status.QueuePosition);

            // Phase 3: final reply with connection token and string.
            PlayReply? final = PlayReply.Parser.ParseFrom(emulator.BuildPlayReplyFinal(Request(ProtocolStrings.GrpcXClient.PlayRequest, new PlayRequest { CharacterId = id, WorldId = world })).MessageData);
            Assert.Equal(32, final.GameConnectionToken.Length);
            Assert.Equal("127.0.0.1:7777", final.GameConnectionString);
            Assert.Equal("Player", emulator.LastCharacterName);
        }

        /// <summary>
        /// Verifies that PlayEnd returns a MessageWrapper with the correct type name but empty payload.
        /// </summary>
        [Fact]
        public void PlayEnd_EmptyReply()
        {
            XClientEmulator emulator = NewEmulator();
            MessageWrapper wrapper = emulator.BuildPlayEnd(Request(ProtocolStrings.GrpcXClient.PlayEndRequest, new PlayEndRequest()));
            Assert.Equal(ProtocolStrings.GrpcXClient.PlayEndReply, wrapper.MessageTypeName);
            Assert.Equal(0, wrapper.MessageData.Length);
        }

        /// <summary>
        /// Verifies that ShopHandoff returns the expected emulator-stub shop code.
        /// </summary>
        [Fact]
        public void ShopHandoff_Code()
        {
            XClientEmulator emulator = NewEmulator();
            MessageWrapper wrapper = emulator.BuildShopHandoff(Request(ProtocolStrings.GrpcXClient.GetShopHandoffCodeRequest, new GetShopHandoffCodeRequest()));
            Assert.Equal(ProtocolStrings.GrpcXClient.StubShopHandoffCode, GetShopHandoffCodeReply.Parser.ParseFrom(wrapper.MessageData).ShopHandoffCode);
        }

        /// <summary>
        /// Verifies that an unhandled message type is echoed back with the original type name intact.
        /// </summary>
        [Fact]
        public void Echo_Unhandled_EchoesTypeName()
        {
            XClientEmulator emulator = NewEmulator();
            MessageWrapper wrapper = emulator.BuildEcho(Request("ics_xclient.CustomThing", new PlayEndRequest()));
            Assert.Equal("ics_xclient.CustomThing", wrapper.MessageTypeName);
        }

        /// <summary>
        /// Verifies that the server_epoch_nanosec tag uses true Unix epoch nanoseconds (1.7e18+ for 2024+),
        /// not DateTime.Ticks which would produce ~6.2e18.
        /// </summary>
        [Fact]
        public void ServerEpochTag_UsesUnixEpochNanoseconds()
        {
            XClientEmulator emulator = NewEmulator();
            MessageWrapper wrapper = emulator.BuildSessionReply(Request(ProtocolStrings.GrpcCommon.SessionRequest, new SessionRequest { RequestType = SessionRequestType.Open }));

            Assert.True(wrapper.SystemData.Tags.TryGetValue("server_epoch_nanosec", out string? raw));
            Assert.True(long.TryParse(raw, out long nanos));
        
            // Unix-epoch nanoseconds for 2024+ must be well above 1.7e18.
            // (Pre-fix value used DateTime.Ticks = year-1 epoch, ~6.2e18 ticks*100.)
            Assert.InRange(nanos, 1_700_000_000_000_000_000L, 2_000_000_000_000_000_000L);
        }

        /// <summary>
        /// Verifies that the acknowledged phase of Play sets LastCharacterName — mirroring the C++
        /// behavior where current_play_character_id_ is set at the start of on_play(), not only in
        /// the phase-3 final reply.
        /// </summary>
        [Fact]
        public void Play_AcknowledgedPhase_SetsActiveCharacter()
        {
            XClientEmulator emulator = NewEmulator();
            const string world = "aoc-emu-uswest0-local";
            string? id = CreateCharacterReply.Parser.ParseFrom(emulator.BuildCreateCharacter(Request(ProtocolStrings.GrpcXClient.CreateCharacterRequest, new CreateCharacterRequest { CharacterName = "Player", WorldId = world })).MessageData).CharacterId;

            // C++ sets current_play_character_id_ at the start of on_play(), before
            // the phase-1 acknowledged reply — not only in the phase-3 final reply.
            emulator.BuildPlayReplyAcknowledged(Request(ProtocolStrings.GrpcXClient.PlayRequest, new PlayRequest { CharacterId = id, WorldId = world }));
            Assert.Equal("Player", emulator.LastCharacterName);
        }

        /// <summary>
        /// Verifies that RawProtoCodec correctly skips fixed64 (wire type 1, 8 bytes) and
        /// fixed32 (wire type 5, 4 bytes) fields to reach the target field.
        /// </summary>
        [Fact]
        public void RawProtoCodec_SkipsFixed64AndFixed32BeforeTarget()
        {
            // field 1: fixed64 (wire type 1) -> 8 bytes, then field 2: length-delimited "abc".
            byte[] data = new byte[] { 0x09, 1, 2, 3, 4, 5, 6, 7, 8, 0x12, 0x03, (byte)'a', (byte)'b', (byte)'c' };
            byte[]? target = RawProtoCodec.ExtractFieldRaw(data, 2);
            Assert.NotNull(target);
            Assert.Equal("abc", Encoding.UTF8.GetString(target!));

            // field 1: fixed32 (wire type 5) -> 4 bytes, then field 2: length-delimited "xyz".
            byte[] data2 = new byte[] { 0x0D, 9, 9, 9, 9, 0x12, 0x03, (byte)'x', (byte)'y', (byte)'z' };
            byte[]? target2 = RawProtoCodec.ExtractFieldRaw(data2, 2);
            Assert.NotNull(target2);
            Assert.Equal("xyz", Encoding.UTF8.GetString(target2!));
        }

        /// <summary>
        /// Verifies that RandomHex produces strings of the exact requested even length.
        /// </summary>
        [Fact]
        public void RandomHex_ProducesExactEvenLength()
        {
            Assert.Equal(32, XClientEmulator.RandomHex(32).Length);
            Assert.Equal(2, XClientEmulator.RandomHex(2).Length);
            Assert.Equal(0, XClientEmulator.RandomHex(0).Length);
        }
    /// <summary>
    /// The last-played-character feature (round 36): Characters.LastPlayedMs (written at
    /// world entry via MarkPlayed) orders the GetCharacters roster with the most recently
    /// played FIRST, surviving an emulator restart through the store; the Play flow
    /// registers the token -> character pair for the game-server handshake.
    /// </summary>
    [Fact]
    public void PlayFlow_RegistersToken_And_LastPlayed_Orders_Roster()
    {
        string dir = Path.Combine(Path.GetTempPath(), "xclient-lastsel-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string dbFile = Path.Combine(dir, "emulator.db");
        try
        {
            const string world = "aoc-emu-uswest0-local";
            CharacterStore store = new CharacterStore($"Data Source={dbFile}");
            XClientEmulator emulator = new(charactersPath: null, store: store);
            string heroId = CreateCharacterReply.Parser.ParseFrom(emulator.BuildCreateCharacter(Request(
                ProtocolStrings.GrpcXClient.CreateCharacterRequest,
                new CreateCharacterRequest { CharacterName = "Hero", WorldId = world })).MessageData).CharacterId;
            string tankId = CreateCharacterReply.Parser.ParseFrom(emulator.BuildCreateCharacter(Request(
                ProtocolStrings.GrpcXClient.CreateCharacterRequest,
                new CreateCharacterRequest { CharacterName = "Tanky", WorldId = world })).MessageData).CharacterId;

            // The Play flow registers the token -> character pair for the handshake.
            PlayReply? play = PlayReply.Parser.ParseFrom(emulator.BuildPlayReplyFinal(Request(
                ProtocolStrings.GrpcXClient.PlayRequest,
                new PlayRequest { CharacterId = tankId, WorldId = world })).MessageData);
            Assert.True(emulator.TryGetCharacterIdByToken(play.GameConnectionToken, out string? mapped));
            Assert.Equal(tankId, mapped);

            // The Play stamps LastPlayedMs (round 38: at the PlayRequest receipt) - the
            // roster is ASCENDING by it, so the most recently played lands LAST and the
            // client's last-entry preselect picks it.
            GetCharactersReply roster = GetCharactersReply.Parser.ParseFrom(
                emulator.BuildGetCharacters(Request(ProtocolStrings.GrpcXClient.GetCharactersRequest,
                    new GetCharactersRequest { WorldId = world })).MessageData);
            Assert.True(BlobCarriesName(roster.CharactersRaw[^1], "Tanky"), "after Tanky's Play the roster should END with Tanky (the client preselects the last entry)");

            // Hero's Play -> the roster flips (Hero to the tail).
            emulator.BuildPlayReplyFinal(Request(ProtocolStrings.GrpcXClient.PlayRequest,
                new PlayRequest { CharacterId = heroId, WorldId = world }));
            roster = GetCharactersReply.Parser.ParseFrom(
                emulator.BuildGetCharacters(Request(ProtocolStrings.GrpcXClient.GetCharactersRequest,
                    new GetCharactersRequest { WorldId = world })).MessageData);
            Assert.True(BlobCarriesName(roster.CharactersRaw[^1], "Hero"), "after Hero's Play the roster should END with Hero");

            // The character blob's updated-timestamp field (field 11) = the last-played time.
            Assert.True(store.GetCharacter(heroId)!.LastPlayedMs > 0);

            // The restart: a fresh store + emulator on the SAME database keeps the order.
            CharacterStore reopenedStore = new CharacterStore($"Data Source={dbFile}");
            XClientEmulator restarted = new(charactersPath: null, store: reopenedStore);
            roster = GetCharactersReply.Parser.ParseFrom(
                restarted.BuildGetCharacters(Request(ProtocolStrings.GrpcXClient.GetCharactersRequest,
                    new GetCharactersRequest { WorldId = world })).MessageData);
            Assert.True(BlobCarriesName(roster.CharactersRaw[^1], "Hero"), "the restarted emulator keeps the Hero preselect (the last entry)");
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* best effort */ }
        }
    }

        // ─── r107c AOC_SESSION_STATE gate (the player_session_state wire form) ─────────
        // Context: the self-nametag A/B settled the PS-open replicated write LANDS while the
        // local tag ignores it; the genuine capture has the name in ZERO game-wire encodings,
        // and the client binary holds a live "player_session_state" tag registry. Our legacy
        // emitter forced the protobuf bytes through Encoding.UTF8.GetString (U+FFFD mojibake).
        // These tests pin: off = byte-identical legacy; raw = the EXACT protobuf bytes on the
        // wire in BOTH the tags(3) and data_map(4) homes; b64 = ASCII base64 of those bytes.

        /// <summary>
        /// Verifies the off-mode (default vs explicit) emits byte-identical SessionReply
        /// streams - every pre-r107c run stays reproducible.
        /// </summary>
        [Fact]
        public void SessionState_OffMode_ByteIdenticalToLegacy()
        {
            XClientEmulator emulator = NewEmulator();
            const string world = "aoc-emu-uswest0-local";
            emulator.BuildCreateCharacter(Request(ProtocolStrings.GrpcXClient.CreateCharacterRequest,
                new CreateCharacterRequest { CharacterName = "Hero", WorldId = world }));

            MessageWrapper openReq = Request(ProtocolStrings.GrpcCommon.SessionRequest,
                new SessionRequest { RequestType = SessionRequestType.Open });
            byte[] defaultBytes = emulator.BuildSessionReply(openReq).MessageData.ToByteArray();
            emulator.SessionStateMode = "OFF";
            byte[] offBytes = emulator.BuildSessionReply(openReq).MessageData.ToByteArray();
            Assert.Equal(defaultBytes, offBytes);
        }

        /// <summary>
        /// Verifies raw mode: the player_session_state value arrives as the EXACT protobuf
        /// bytes (parses back to the roster mini-records with the 32-char id + name) in BOTH
        /// SessionReply.tags and SessionReply.data_map - no UTF-8 replacement corruption.
        /// </summary>
        [Fact]
        public void SessionState_RawMode_CarriesExactProtobufBytesInBothHomes()
        {
            XClientEmulator emulator = NewEmulator();
            const string world = "aoc-emu-uswest0-local";
            string heroId = CreateCharacterReply.Parser.ParseFrom(emulator.BuildCreateCharacter(Request(
                ProtocolStrings.GrpcXClient.CreateCharacterRequest,
                new CreateCharacterRequest { CharacterName = "Hero", WorldId = world })).MessageData).CharacterId;
            emulator.SessionStateMode = "raw";

            byte[] replyBytes = emulator.BuildSessionReply(Request(ProtocolStrings.GrpcCommon.SessionRequest,
                new SessionRequest { RequestType = SessionRequestType.Open })).MessageData.ToByteArray();

            byte[] rawFromTags = ExtractMapValueFromWire(replyBytes, 3, ProtocolStrings.TetherTagKeys.PlayerSessionState)!;
            byte[] rawFromDataMap = ExtractMapValueFromWire(replyBytes, 4, ProtocolStrings.TetherTagKeys.PlayerSessionState)!;
            Assert.NotNull(rawFromTags);
            Assert.NotNull(rawFromDataMap);
            Assert.Equal(rawFromTags, rawFromDataMap);

            PlayerSessionState state = PlayerSessionState.Parser.ParseFrom(rawFromTags);
            PlayerCharacterMiniRecord hero = Assert.Single(state.CharacterMiniRecords,
                r => r.CharacterId == heroId && r.CharacterName == "Hero" && r.WorldId == world);
            Assert.Equal(heroId, hero.CharacterId);

            // The ping config must still ride data_map in this mode.
            Assert.NotNull(ExtractMapValueFromWire(replyBytes, 4, ProtocolStrings.TetherTagKeys.PingClientConfigJson));
        }

        /// <summary>
        /// Verifies b64 mode: the typed parser accepts the reply (ASCII value) and
        /// DataMap/Tags both hold base64 of the exact PlayerSessionState protobuf bytes.
        /// </summary>
        [Fact]
        public void SessionState_B64Mode_ValueIsBase64InBothHomes()
        {
            XClientEmulator emulator = NewEmulator();
            const string world = "aoc-emu-uswest0-local";
            string heroId = CreateCharacterReply.Parser.ParseFrom(emulator.BuildCreateCharacter(Request(
                ProtocolStrings.GrpcXClient.CreateCharacterRequest,
                new CreateCharacterRequest { CharacterName = "Hero", WorldId = world })).MessageData).CharacterId;
            emulator.SessionStateMode = "b64";

            byte[] replyBytes = emulator.BuildSessionReply(Request(ProtocolStrings.GrpcCommon.SessionRequest,
                new SessionRequest { RequestType = SessionRequestType.Open })).MessageData.ToByteArray();

            SessionReply reply = SessionReply.Parser.ParseFrom(replyBytes);
            Assert.True(reply.DataMap.ContainsKey(ProtocolStrings.TetherTagKeys.PlayerSessionState));
            Assert.True(reply.Tags.ContainsKey(ProtocolStrings.TetherTagKeys.PlayerSessionState));
            Assert.Equal(reply.DataMap[ProtocolStrings.TetherTagKeys.PlayerSessionState],
                reply.Tags[ProtocolStrings.TetherTagKeys.PlayerSessionState]);

            byte[] stateBytes = Convert.FromBase64String(reply.DataMap[ProtocolStrings.TetherTagKeys.PlayerSessionState]);
            PlayerSessionState state = PlayerSessionState.Parser.ParseFrom(stateBytes);
            Assert.Single(state.CharacterMiniRecords, r => r.CharacterId == heroId && r.CharacterName == "Hero");
        }

        /// <summary>
        /// r107f pin: the ARMED state stamps the ACTIVE character_id/world_id (the client logged
        /// CharacterId:"" for the r107e run - the cached-roster lookup key), while the plain
        /// builder and the OFF-mode payload keep the ids EMPTY (baseline wire untouched).
        /// Ties on LastPlayedMs resolve to the LAST roster entry (the r38 ascending/preselect law).
        /// </summary>
        [Fact]
        public void SessionState_ArmedBuilder_StampsActiveCharacterIds()
        {
            XClientEmulator emulator = NewEmulator();
            const string world = "aoc-emu-uswest0-local";
            Assert.Equal("", emulator.BuildArmedPlayerSessionState().CharacterId); // empty roster = empty ids

            string firstId = CreateCharacterReply.Parser.ParseFrom(emulator.BuildCreateCharacter(Request(
                ProtocolStrings.GrpcXClient.CreateCharacterRequest,
                new CreateCharacterRequest { CharacterName = "Hero", WorldId = world })).MessageData).CharacterId;

            PlayerSessionState armed = emulator.BuildArmedPlayerSessionState();
            Assert.Equal(firstId, armed.CharacterId);
            Assert.Equal(world, armed.WorldId);
            Assert.Equal("", emulator.BuildPlayerSessionState().CharacterId);

            string secondId = CreateCharacterReply.Parser.ParseFrom(emulator.BuildCreateCharacter(Request(
                ProtocolStrings.GrpcXClient.CreateCharacterRequest,
                new CreateCharacterRequest { CharacterName = "Second", WorldId = world })).MessageData).CharacterId;

            // No play stamps LastPlayedMs - both zero: the LAST roster entry wins (ascending law).
            PlayerSessionState armed2 = emulator.BuildArmedPlayerSessionState();
            Assert.Equal(secondId, armed2.CharacterId);
            Assert.Equal(2, armed2.CharacterMiniRecords.Count);

            // The raw wire carries the stamped ids in BOTH homes (the r107f value bytes).
            emulator.SessionStateMode = "raw";
            byte[] replyBytes = emulator.BuildSessionReply(Request(ProtocolStrings.GrpcCommon.SessionRequest,
                new SessionRequest { RequestType = SessionRequestType.Open })).MessageData.ToByteArray();
            byte[] rawFromTags = ExtractMapValueFromWire(replyBytes, 3, ProtocolStrings.TetherTagKeys.PlayerSessionState)!;
            PlayerSessionState fromWire = PlayerSessionState.Parser.ParseFrom(rawFromTags);
            Assert.Equal(secondId, fromWire.CharacterId);
            Assert.Equal(world, fromWire.WorldId);
        }

        /// <summary>
        /// Wire-level map-entry extractor for the hand-encoded r107c replies: finds the
        /// map&lt;string,string&gt; entry whose key matches at the given repeated-entry field
        /// number and returns its RAW value bytes (no typed-string UTF-8 mangling).
        /// </summary>
        private static byte[]? ExtractMapValueFromWire(byte[] message, uint mapField, string key)
        {
            foreach (RawProtoCodec.Field entry in RawProtoCodec.Decode(message))
            {
                if (entry.FieldNum != mapField || entry.WireType != 2) { continue; }
                string? entryKey = null;
                byte[]? entryValue = null;
                foreach (RawProtoCodec.Field f in RawProtoCodec.Decode(entry.Bytes))
                {
                    if (f.FieldNum == 1 && f.WireType == 2) { entryKey = Encoding.UTF8.GetString(f.Bytes); }
                    if (f.FieldNum == 2 && f.WireType == 2) { entryValue = f.Bytes; }
                }

                if (entryKey == key) { return entryValue; }
            }

            return null;
        }

    /// <summary>True when the raw character proto blob carries the given name (the blobs embed the character name, so the entry identity check = a byte search).</summary>
    private static bool BlobCarriesName(ByteString raw, string name)
    {
        return raw.ToByteArray().AsSpan().IndexOf(Encoding.UTF8.GetBytes(name)) >= 0;
    }
}

}
