// xUnit tests for the XClient emulator pure logic.

using Aoc.Services.XClient;
using Google.Protobuf;
using IcsCommon;
using IcsXClient;
using System.Text;
using Xunit;

namespace Aoc.Services.Tests;

public class XClientEmulatorTests
{
    private static XClientEmulator NewEmulator() => new XClientEmulator(charactersPath: null);

    private static MessageWrapper Request(string typeName, IMessage inner)
        => new MessageWrapper
        {
            SystemData = new SystemData { Tags = { ["client"] = "test" } },
            MessageTypeName = typeName,
            MessageData = inner.ToByteString(),
        };

    [Fact]
    public void SessionReply_Open_CarriesPingConfigAndSessionState()
    {
        var emu = NewEmulator();
        var req = Request("ics_common.SessionRequest",
            new SessionRequest { RequestType = SessionRequestType.Open });
        var rep = SessionReply.Parser.ParseFrom(emu.BuildSessionReply(req).MessageData);

        Assert.Equal(IcsStatusCode.Success, rep.ResultCode);
        Assert.True(rep.DataMap.ContainsKey("ics_ping_client_config.json"));
        Assert.True(rep.DataMap.ContainsKey("player_session_state"));
    }

    [Fact]
    public void SessionReply_EchoesSystemDataAndStampsServerTags()
    {
        var emu = NewEmulator();
        var req = Request("ics_common.SessionRequest",
            new SessionRequest { RequestType = SessionRequestType.Open });
        var w = emu.BuildSessionReply(req);

        Assert.Equal("ics_common.SessionReply", w.MessageTypeName);
        Assert.Equal("test", w.SystemData.Tags["client"]);
        Assert.Equal("aoc-emu-local", w.SystemData.Tags["server_id"]);
        Assert.Equal("ics_session", w.SystemData.Tags["ftag"]);
        Assert.False(string.IsNullOrEmpty(w.SystemData.Tags["msg_uuid"]));
    }

    [Fact]
    public void KeepAlive_HasTimestamp()
    {
        var emu = NewEmulator();
        var w = emu.BuildKeepAlive(Request("ics_common.KeepAliveMessage", new KeepAliveMessage()));
        var ka = KeepAliveMessage.Parser.ParseFrom(w.MessageData);
        Assert.True(ka.TimestampMsec > 0);
    }

    [Fact]
    public void CheckGameVersion_Supported()
    {
        var emu = NewEmulator();
        var w = emu.BuildCheckGameVersion(Request("ics_xclient.CheckGameVersionRequest",
            new CheckGameVersionRequest { GameVersion = "1.0.0" }));
        var rep = CheckGameVersionReply.Parser.ParseFrom(w.MessageData);
        Assert.True(rep.Supported);
        Assert.Equal("", rep.Message);
    }

    [Fact]
    public void AuthRefresh_ReturnsEmulatorTokens()
    {
        var emu = NewEmulator();
        var w = emu.BuildAuthRefresh(Request("ics_xclient.AuthRefreshRequest",
            new AuthRefreshRequest { AuthToken = "x", RefreshToken = "y" }));
        var rep = AuthRefreshReply.Parser.ParseFrom(w.MessageData);
        Assert.Equal("emu-auth-refreshed", rep.AuthToken);
        Assert.Equal("emu-refresh-refreshed", rep.RefreshToken);
    }

    [Fact]
    public void GetWorlds_ReturnsOneEmuWorld()
    {
        var emu = NewEmulator();
        var w = emu.BuildGetWorlds(Request("ics_xclient.GetWorldsRequest", new GetWorldsRequest()));
        var rep = GetWorldsReply.Parser.ParseFrom(w.MessageData);
        Assert.Single(rep.Worlds);
        Assert.Equal("aoc-emu-useast2-local", rep.Worlds[0].WorldId);
        Assert.True(rep.Worlds[0].Available);
    }

    [Fact]
    public void WorldStatusEvent_PushedOnInterest()
    {
        var emu = NewEmulator();
        var w = emu.BuildWorldStatusEvent();
        var evt = WorldStatusEvent.Parser.ParseFrom(w.MessageData);
        Assert.Equal("ics_xclient.WorldStatusEvent", w.MessageTypeName);
        Assert.Single(evt.Worlds);
    }

    [Fact]
    public void CreateThenGetCharacters_RoundTrips()
    {
        var emu = NewEmulator();
        var world = "aoc-emu-useast2-local";
        var createReq = Request("ics_xclient.CreateCharacterRequest",
            new CreateCharacterRequest { CharacterName = "Hero", WorldId = world });
        var createRep = CreateCharacterReply.Parser.ParseFrom(emu.BuildCreateCharacter(createReq).MessageData);
        Assert.Equal(32, createRep.CharacterId.Length);
        Assert.Equal("Hero", createRep.CharacterName);
        Assert.NotEmpty(createRep.CharacterInfoRaw);

        var getReq = Request("ics_xclient.GetCharactersRequest",
            new GetCharactersRequest { WorldId = world });
        var getRep = GetCharactersReply.Parser.ParseFrom(emu.BuildGetCharacters(getReq).MessageData);
        Assert.Single(getRep.CharactersRaw);
    }

    [Fact]
    public void CharacterProto_CarriesArchetypeFromClass()
    {
        var emu = NewEmulator();
        var world = "aoc-emu-useast2-local";
        var json = Encoding.UTF8.GetBytes("{\"presetGuid\":{\"class\":\"Tank\",\"race\":\"Kaelar\",\"gender\":\"Male\"}}");
        var createReq = Request("ics_xclient.CreateCharacterRequest",
            new CreateCharacterRequest { CharacterName = "Tanky", WorldId = world,
                CreateCharacterInfoRaw = ByteString.CopyFrom(json) });
        emu.BuildCreateCharacter(createReq);

        var getRep = GetCharactersReply.Parser.ParseFrom(
            emu.BuildGetCharacters(Request("ics_xclient.GetCharactersRequest",
                new GetCharactersRequest { WorldId = world })).MessageData);

        var charProto = getRep.CharactersRaw[0].ToByteArray();
        var f100 = RawProtoCodec.ExtractFieldRaw(charProto, 100);
        Assert.NotNull(f100);
        var archetype = 0UL;
        foreach (var f in RawProtoCodec.Decode(f100!))
            if (f.FieldNum == 5 && f.WireType == 0) archetype = f.Varint;
        Assert.Equal(17754UL, archetype); // Tank = ARCHETYPE_BASE + 7
    }

    [Fact]
    public void CheckCharacterName_Available()
    {
        var emu = NewEmulator();
        var w = emu.BuildCheckCharacterName(Request("ics_xclient.CheckCharacterNameRequest",
            new CheckCharacterNameRequest { CharacterName = "Bob" }));
        var rep = CheckCharacterNameReply.Parser.ParseFrom(w.MessageData);
        Assert.Equal("Bob", rep.CharacterName);
        Assert.True(rep.Available);
    }

    [Fact]
    public void SelectCharacter_EchoesId()
    {
        var emu = NewEmulator();
        var w = emu.BuildSelectCharacter(Request("ics_xclient.SelectCharacterRequest",
            new SelectCharacterRequest { CharacterId = "abc" }));
        Assert.Equal("abc", SelectCharacterReply.Parser.ParseFrom(w.MessageData).CharacterId);
    }

    [Fact]
    public void CanDelete_True()
    {
        var emu = NewEmulator();
        var w = emu.BuildCanDeleteCharacter(Request("ics_xclient.CanDeleteCharacterRequest",
            new CanDeleteCharacterRequest { CharacterId = "abc" }));
        var rep = CanDeleteCharacterReply.Parser.ParseFrom(w.MessageData);
        Assert.Equal("abc", rep.CharacterId);
        Assert.True(rep.CanDelete);
    }

    [Fact]
    public void DeleteCharacter_RemovesStored()
    {
        var emu = NewEmulator();
        var world = "aoc-emu-useast2-local";
        var created = CreateCharacterReply.Parser.ParseFrom(
            emu.BuildCreateCharacter(Request("ics_xclient.CreateCharacterRequest",
                new CreateCharacterRequest { CharacterName = "Tmp", WorldId = world })).MessageData).CharacterId;

        var before = GetCharactersReply.Parser.ParseFrom(
            emu.BuildGetCharacters(Request("ics_xclient.GetCharactersRequest",
                new GetCharactersRequest { WorldId = world })).MessageData).CharactersRaw.Count;
        Assert.Equal(1, before);

        emu.BuildDeleteCharacter(Request("ics_xclient.DeleteCharacterRequest",
            new DeleteCharacterRequest { CharacterId = created, WorldId = world }));
        var after = GetCharactersReply.Parser.ParseFrom(
            emu.BuildGetCharacters(Request("ics_xclient.GetCharactersRequest",
                new GetCharactersRequest { WorldId = world })).MessageData).CharactersRaw.Count;
        Assert.Equal(0, after);
    }

    [Fact]
    public void Play_ThreePhase_ReturnsConnection()
    {
        var emu = NewEmulator();
        var world = "aoc-emu-useast2-local";
        var id = CreateCharacterReply.Parser.ParseFrom(
            emu.BuildCreateCharacter(Request("ics_xclient.CreateCharacterRequest",
                new CreateCharacterRequest { CharacterName = "Player", WorldId = world })).MessageData).CharacterId;

        var ack = emu.BuildPlayReplyAcknowledged(Request("ics_xclient.PlayRequest",
            new PlayRequest { CharacterId = id, WorldId = world }));
        Assert.Equal(IcsStatusCode.Acknowledged, ack.StatusCode);

        var status = PlayRequestStatusReport.Parser.ParseFrom(emu.BuildPlayStatusReport().MessageData);
        Assert.Equal(0, status.QueuePosition);

        var final = PlayReply.Parser.ParseFrom(emu.BuildPlayReplyFinal(Request("ics_xclient.PlayRequest",
            new PlayRequest { CharacterId = id, WorldId = world })).MessageData);
        Assert.Equal(32, final.GameConnectionToken.Length);
        Assert.Equal("127.0.0.1:7777", final.GameConnectionString);
        Assert.Equal("Player", emu.LastCharacterName);
    }

    [Fact]
    public void PlayEnd_EmptyReply()
    {
        var emu = NewEmulator();
        var w = emu.BuildPlayEnd(Request("ics_xclient.PlayEndRequest", new PlayEndRequest()));
        Assert.Equal("ics_xclient.PlayEndReply", w.MessageTypeName);
        Assert.Equal(0, w.MessageData.Length);
    }

    [Fact]
    public void ShopHandoff_Code()
    {
        var emu = NewEmulator();
        var w = emu.BuildShopHandoff(Request("ics_xclient.GetShopHandoffCodeRequest", new GetShopHandoffCodeRequest()));
        Assert.Equal("emu-shop-code-000",
            GetShopHandoffCodeReply.Parser.ParseFrom(w.MessageData).ShopHandoffCode);
    }

    [Fact]
    public void Echo_Unhandled_EchoesTypeName()
    {
        var emu = NewEmulator();
        var w = emu.BuildEcho(Request("ics_xclient.CustomThing", new PlayEndRequest()));
        Assert.Equal("ics_xclient.CustomThing", w.MessageTypeName);
    }

    [Fact]
    public void ServerEpochTag_UsesUnixEpochNanoseconds()
    {
        var emu = NewEmulator();
        var w = emu.BuildSessionReply(Request("ics_common.SessionRequest",
            new SessionRequest { RequestType = SessionRequestType.Open }));

        Assert.True(w.SystemData.Tags.TryGetValue("server_epoch_nanosec", out var raw));
        Assert.True(long.TryParse(raw, out var nanos));
        // Unix-epoch nanoseconds for 2024+ must be well above 1.7e18.
        // (Pre-fix value used DateTime.Ticks = year-1 epoch, ~6.2e18 ticks*100.)
        Assert.InRange(nanos, 1_700_000_000_000_000_000L, 2_000_000_000_000_000_000L);
    }

    [Fact]
    public void Play_AcknowledgedPhase_SetsActiveCharacter()
    {
        var emu = NewEmulator();
        var world = "aoc-emu-useast2-local";
        var id = CreateCharacterReply.Parser.ParseFrom(
            emu.BuildCreateCharacter(Request("ics_xclient.CreateCharacterRequest",
                new CreateCharacterRequest { CharacterName = "Player", WorldId = world })).MessageData).CharacterId;

        // C++ sets current_play_character_id_ at the start of on_play(), before
        // the phase-1 acknowledged reply — not only in the phase-3 final reply.
        emu.BuildPlayReplyAcknowledged(Request("ics_xclient.PlayRequest",
            new PlayRequest { CharacterId = id, WorldId = world }));
        Assert.Equal("Player", emu.LastCharacterName);
    }

    [Fact]
    public void RawProtoCodec_SkipsFixed64AndFixed32BeforeTarget()
    {
        // field 1: fixed64 (wire type 1) -> 8 bytes, then field 2: length-delimited "abc".
        var data = new byte[] { 0x09, 1, 2, 3, 4, 5, 6, 7, 8, 0x12, 0x03, (byte)'a', (byte)'b', (byte)'c' };
        var target = RawProtoCodec.ExtractFieldRaw(data, 2);
        Assert.NotNull(target);
        Assert.Equal("abc", Encoding.UTF8.GetString(target!));

        // field 1: fixed32 (wire type 5) -> 4 bytes, then field 2: length-delimited "xyz".
        var data2 = new byte[] { 0x0D, 9, 9, 9, 9, 0x12, 0x03, (byte)'x', (byte)'y', (byte)'z' };
        var target2 = RawProtoCodec.ExtractFieldRaw(data2, 2);
        Assert.NotNull(target2);
        Assert.Equal("xyz", Encoding.UTF8.GetString(target2!));
    }

    [Fact]
    public void RandomHex_ProducesExactEvenLength()
    {
        Assert.Equal(32, XClientEmulator.RandomHex(32).Length);
        Assert.Equal(2, XClientEmulator.RandomHex(2).Length);
        Assert.Equal(0, XClientEmulator.RandomHex(0).Length);
    }
}
