// Pure emulator logic for the XClient gRPC service. Faithful port of the
// emulation paths in src/services/xclient/xclient_service.h (proxy-mode
// forwarding is intentionally NOT ported — this host is emulation-only).
//
// Every reply is deterministic canned data, mirroring the C++ handlers.

using System.Security.Cryptography;
using Google.Protobuf.Collections;
using System.Text.Json.Nodes;
using System.Text.Json;
using Google.Protobuf;
using System.Text;
using IcsCommon;
using IcsXClient;
using Aoc.Store;

namespace Aoc.Services.XClient;

public enum Archetypes : ulong
{
    Bard = 0,
    Cleric = 1,
    Fighter = 2,
    Mage = 3,
    Ranger = 4,
    Rogue = 5,
    Summoner = 6,
    Tank = 7
}

public sealed class XClientEmulator
{
    private const ulong ArchetypeBase = 17747;

    public static ulong GetArchetypeId(Archetypes archetype) => ArchetypeBase + (ulong) archetype;

    private const string PingConfigJson =
        "{\"log_level\":\"info\",\"ping_hosts\":[{\"host\":\"ping-eunorth1.ashesofcreation.com\",\"name\":\"eunorth1\"},{\"host\":\"ping-uswest0.ashesofcreation.com\",\"name\":\"uswest0\"}],\"ping_period_msec\":2000,\"version\":\"0.2.13\"}";

    private static readonly WorldConfig DefaultWorld = new()
    {
        WorldId = "aoc-emu-uswest0-local",
        WorldDisplayName = "[EMU] Ashes of Mismanagement",
        Available = true,
        CharacterCount = 0,
    };

    private readonly List<WorldConfig> _worlds;
    private readonly object _worldsLock = new();
    private readonly List<StoredCharacter> _characters = [];
    private readonly object _charactersLock = new();
    private string _gameAddress = "127.0.0.1:7777";
    private uint _sessionId;
    private int _nextSession = 10000;
    private string _currentPlayCharacterId = "";
    private readonly string? _charactersPath;
    private readonly IEmulatorStore? _store;

    /// <summary>
    /// DB is the source of truth when a store is present. Import any
    /// existing JSON fixtures on first run, then load the authoritative
    /// roster from the DB into the in-memory list used by read handlers.
    /// </summary>
    /// <param name="charactersPath"></param>
    /// <param name="store"></param>
    public XClientEmulator(string? charactersPath = "data/characters.json", IEmulatorStore? store = null)
    {
        _charactersPath = charactersPath;
        _store = store;
        _worlds = new List<WorldConfig> { DefaultWorld };

        if (_store != null)
        {
            _store.Initialize();
            if (!_store.HasAnyCharacter() && _charactersPath != null && File.Exists(_charactersPath))
            {
                LoadCharacters();
            }

            foreach (StoredCharacter sc in _characters)
            {
                _store.UpsertCharacter(ToCharacter(sc));
            }
            
            _characters.Clear();
            
            foreach (Character c in _store.GetAllCharacters())
            {
                _characters.Add(ToStoredCharacter(c));
            }

            foreach (WorldConfig w in _worlds)
            {
                w.CharacterCount = CountInWorld(w.WorldId);
            }
        }
        else
        {
            LoadCharacters();
        }
    }

    // ── Configuration / accessors (also used by a future game-world coupling) ──

    public void SetGameAddress(string ip, int port) => _gameAddress = $"{ip}:{port}";
    
    public string GameAddress => _gameAddress;

    public string LastCharacterName
    {
        get
        {
            lock (_charactersLock)
            {
                StoredCharacter? c = FindActive();
                return c?.CharacterName ?? (_characters.Count == 0 ? string.Empty : _characters[^1].CharacterName);
            }
        }
    }

    public ulong LastCharacterArchetypeId
    {
        get
        {
            lock (_charactersLock)
            {
                StoredCharacter? character = FindActive();
                return character?.ArchetypeId ?? (_characters.Count == 0 ? 0 : _characters[^1].ArchetypeId);
            }
        }
    }

    public string LastCharacterCustomizationJson
    {
        get
        {
            lock (_charactersLock)
            {
                StoredCharacter? character = FindActive() ?? (_characters.Count == 0 ? null : _characters[^1]);
                return character == null ? string.Empty : RawProtoCodec.ExtractCustomizationJson(character.CreateInfoRaw);
            }
        }
    }

    public IReadOnlyList<WorldConfig> Worlds
    {
        get
        {
            lock (_worldsLock) return new List<WorldConfig>(_worlds);
        }
    }

    private StoredCharacter? FindActive() => _currentPlayCharacterId.Length == 0 ? null : _characters.FirstOrDefault(character => character.CharacterId == _currentPlayCharacterId);

    // ── Wrapper builders (echo system_data, stamp server tags) ──

    public MessageWrapper MakeResponse(string typeName, byte[] payload, MessageWrapper request, string? stringTags = null, IcsStatusCode status = IcsStatusCode.Success)
    {
        MessageWrapper wrapper = new MessageWrapper();
        if (request?.SystemData != null)
        {
            wrapper.SystemData = new SystemData(request.SystemData);
        }
        wrapper.StatusCode = status;
        wrapper.MessageTypeName = typeName;
        wrapper.MessageData = ByteString.CopyFrom(payload ?? Array.Empty<byte>());
        StampTags(wrapper, stringTags);
        return wrapper;
    }

    public MessageWrapper MakePush(string typeName, byte[] payload, string? stringTags = null)
    {
        MessageWrapper wrapper = new MessageWrapper
        {
            StatusCode = IcsStatusCode.Success,
            MessageTypeName = typeName,
            MessageData = ByteString.CopyFrom(payload ?? Array.Empty<byte>()),
        };
        StampTags(wrapper, stringTags);
        return wrapper;
    }

    private void StampTags(MessageWrapper wrapper, string? stringTags)
    {
        wrapper.SystemData ??= new SystemData();
        MapField<string, string>? tags = wrapper.SystemData.Tags;
        if (stringTags != null)
        {
            tags["ftag"] = stringTags;
        }
        tags["server_id"] = "aoc-emu-local";
        tags["msg_uuid"] = RandomHex(32);
        tags["server_session_id"] = _sessionId.ToString();
        tags["server_epoch_nanosec"] = ((DateTime.UtcNow.Ticks - 621355968000000000L) * 100L).ToString();
    }

    public static string RandomHex(int count)
    {
        byte[] bytes = new byte[(count + 1) / 2];
        RandomNumberGenerator.Fill(bytes);
        StringBuilder builder = new StringBuilder(count);
        foreach (byte stringByte in bytes)
        {
            builder.Append(stringByte.ToString("x2"));
        }
        return builder.ToString();
    }

    // ── Handlers (each returns the reply MessageWrapper) ──

    public MessageWrapper BuildSessionReply(MessageWrapper request)
    {
        SessionRequest? sessionRequest = SessionRequest.Parser.ParseFrom(request.MessageData);
        
        if (sessionRequest.RequestType == SessionRequestType.Open)
        {
            _sessionId = (uint) Interlocked.Increment(ref _nextSession);
        }

        SessionReply reply = new SessionReply
        {
            ResultCode = IcsStatusCode.Success,
            RequestType = sessionRequest.RequestType,
        };

        if (sessionRequest.RequestType == SessionRequestType.Open)
        {
            reply.DataMap["ics_ping_client_config.json"] = PingConfigJson;

            PlayerSessionState state = new PlayerSessionState();
            lock (_charactersLock)
            {
                foreach (StoredCharacter c in _characters)
                    state.CharacterMiniRecords.Add(new PlayerCharacterMiniRecord
                    {
                        CharacterId = c.CharacterId,
                        CharacterName = c.CharacterName,
                        WorldId = c.WorldId,
                    });
            }
            reply.DataMap["player_session_state"] = Encoding.UTF8.GetString(state.ToByteArray());
        }

        return MakeResponse("ics_common.SessionReply", reply.ToByteArray(), request, "ics_session");
    }

    public MessageWrapper BuildKeepAlive(MessageWrapper request)
    {
        KeepAliveMessage keepAliveMessage = new KeepAliveMessage { TimestampMsec = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() };
        return MakeResponse("ics_common.KeepAliveMessage", keepAliveMessage.ToByteArray(), request, "ics_keep_alive");
    }

    public MessageWrapper BuildCheckGameVersion(MessageWrapper request)
    {
        CheckGameVersionRequest? versionRequest = CheckGameVersionRequest.Parser.ParseFrom(request.MessageData);
        CheckGameVersionReply reply = new CheckGameVersionReply { Supported = true, Message = "" };
        return MakeResponse("ics_xclient.CheckGameVersionReply", reply.ToByteArray(), request, "ics_lobby");
    }

    public MessageWrapper BuildAuthRefresh(MessageWrapper request)
    {
        AuthRefreshReply reply = new AuthRefreshReply
        {
            AuthToken = "emu-auth-refreshed",
            RefreshToken = "emu-refresh-refreshed",
        };
        return MakeResponse("ics_xclient.AuthRefreshReply", reply.ToByteArray(), request);
    }

    public MessageWrapper BuildGetWorlds(MessageWrapper request)
    {
        GetWorldsReply reply = new GetWorldsReply();
        lock (_worldsLock)
        {
            foreach (WorldConfig config in _worlds)
            {
                reply.Worlds.Add(FillWorld(config));
            }
        }
        return MakeResponse("ics_xclient.GetWorldsReply", reply.ToByteArray(), request, "ics_lobby");
    }

    public MessageWrapper BuildWorldStatusEvent()
    {
        WorldStatusEvent statusEvent = new WorldStatusEvent();
        lock (_worldsLock)
        {
            foreach (WorldConfig config in _worlds)
            {
                statusEvent.Worlds.Add(FillWorld(config));
            }
        }
        return MakePush("ics_xclient.WorldStatusEvent", statusEvent.ToByteArray(), "ics_lobby");
    }

    public MessageWrapper BuildGetCharacters(MessageWrapper request)
    {
        GetCharactersRequest? charactersRequest = GetCharactersRequest.Parser.ParseFrom(request.MessageData);
        GetCharactersReply reply = new GetCharactersReply();
        lock (_charactersLock)
        {
            foreach (StoredCharacter character in _characters.Where(c => c.WorldId == charactersRequest.WorldId))
            {
                reply.CharactersRaw.Add(ByteString.CopyFrom(BuildCharacterProto(character)));
            }
        }
        return MakeResponse("ics_xclient.GetCharactersReply", reply.ToByteArray(), request);
    }

    public MessageWrapper BuildCheckCharacterName(MessageWrapper request)
    {
        CheckCharacterNameRequest? characterRequest = CheckCharacterNameRequest.Parser.ParseFrom(request.MessageData);
        CheckCharacterNameReply reply = new CheckCharacterNameReply
        {
            CharacterName = characterRequest.CharacterName,
            Available = true,
        };
        return MakeResponse("ics_xclient.CheckCharacterNameReply", reply.ToByteArray(), request);
    }

    public MessageWrapper BuildCreateCharacter(MessageWrapper request)
    {
        CreateCharacterRequest? characterRequest = CreateCharacterRequest.Parser.ParseFrom(request.MessageData);
        string charId = RandomHex(32);

        StoredCharacter character = new StoredCharacter
        {
            CharacterId = charId,
            CharacterName = characterRequest.CharacterName,
            WorldId = characterRequest.WorldId,
            CreateInfoRaw = characterRequest.CreateCharacterInfoRaw.ToByteArray(),
            CreatedAtMs = (ulong) DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            Level = 1,
        };

        ExtractCreateInfo(character);

        lock (_charactersLock)
        {
            _characters.Add(character);
            SaveCharacters();
        }

        _store?.UpsertCharacter(ToCharacter(character));

        lock (_worldsLock)
        {
            foreach (WorldConfig config in _worlds.Where(config => config.WorldId == characterRequest.WorldId))
            {
                config.CharacterCount = CountInWorld(characterRequest.WorldId);
            }
        }

        CreateCharacterReply reply = new CreateCharacterReply
        {
            CharacterId = charId,
            CharacterName = characterRequest.CharacterName,
            WorldId = characterRequest.WorldId,
            CharacterInfoRaw = ByteString.CopyFrom(BuildCreateReplyInfo(character)),
        };
        return MakeResponse("ics_xclient.CreateCharacterReply", reply.ToByteArray(), request);
    }

    public MessageWrapper BuildSelectCharacter(MessageWrapper request)
    {
        SelectCharacterRequest? characterRequest = SelectCharacterRequest.Parser.ParseFrom(request.MessageData);
        SelectCharacterReply reply = new SelectCharacterReply { CharacterId = characterRequest.CharacterId };
        return MakeResponse("ics_xclient.SelectCharacterReply", reply.ToByteArray(), request);
    }

    public MessageWrapper BuildCanDeleteCharacter(MessageWrapper request)
    {
        CanDeleteCharacterRequest? characterRequest = CanDeleteCharacterRequest.Parser.ParseFrom(request.MessageData);
        CanDeleteCharacterReply reply = new CanDeleteCharacterReply
        {
            CharacterId = characterRequest.CharacterId,
            CanDelete = true,
        };
        return MakeResponse("ics_xclient.CanDeleteCharacterReply", reply.ToByteArray(), request);
    }

    public MessageWrapper BuildDeleteCharacter(MessageWrapper request)
    {
        DeleteCharacterRequest? characterRequest = DeleteCharacterRequest.Parser.ParseFrom(request.MessageData);
        lock (_charactersLock)
        {
            _characters.RemoveAll(c => c.CharacterId == characterRequest.CharacterId);
            SaveCharacters();
        }

        _store?.DeleteCharacter(characterRequest.CharacterId);
        lock (_worldsLock)
        {
            foreach (WorldConfig config in _worlds.Where(w => w.WorldId == characterRequest.WorldId))
            {
                config.CharacterCount = CountInWorld(characterRequest.WorldId);
            }
        }

        DeleteCharacterReply reply = new DeleteCharacterReply { CharacterId = characterRequest.CharacterId };
        return MakeResponse("ics_xclient.DeleteCharacterReply", reply.ToByteArray(), request);
    }

    public MessageWrapper BuildPlayReplyAcknowledged(MessageWrapper request)
    {
        PlayRequest? playRequest = PlayRequest.Parser.ParseFrom(request.MessageData);
        lock (_charactersLock) { _currentPlayCharacterId = playRequest.CharacterId; }
        return MakeResponse("ics_xclient.PlayReply", Array.Empty<byte>(), request, "ics_play_character", IcsStatusCode.Acknowledged);
    }

    public MessageWrapper BuildPlayStatusReport()
    {
        PlayRequestStatusReport requestStatusReport = new PlayRequestStatusReport { QueuePosition = 0 };
        return MakePush("ics_xclient.PlayRequestStatusReport", requestStatusReport.ToByteArray(), "ics_play_character");
    }

    public MessageWrapper BuildPlayReplyFinal(MessageWrapper request)
    {
        PlayRequest? playRequest = PlayRequest.Parser.ParseFrom(request.MessageData);
        string token = RandomHex(32);
        
        PlayReply reply = new PlayReply
        {
            GameConnectionToken = token,
            GameConnectionString = _gameAddress,
        };
        
        _store?.AddSelection(playRequest.CharacterId, token);
        return MakeResponse("ics_xclient.PlayReply", reply.ToByteArray(), request, "ics_play_character");
    }

    public MessageWrapper BuildPlayEnd(MessageWrapper request)
    {
        PlayEndReply reply = new PlayEndReply();
        return MakeResponse("ics_xclient.PlayEndReply", reply.ToByteArray(), request);
    }

    public MessageWrapper BuildShopHandoff(MessageWrapper request)
    {
        GetShopHandoffCodeReply reply = new GetShopHandoffCodeReply { ShopHandoffCode = "emu-shop-code-000" };
        return MakeResponse("ics_xclient.GetShopHandoffCodeReply", reply.ToByteArray(), request);
    }

    public MessageWrapper BuildEcho(MessageWrapper request) => MakeResponse(request.MessageTypeName, Array.Empty<byte>(), request);

    // ── Character proto builders ──

    private static byte[] BuildCreateReplyInfo(StoredCharacter character)
    {
        List<byte> result = [];
        
        if (character.CreateInfoRaw.Length != 0)
        {
            byte[]? bytes = RawProtoCodec.ExtractFieldRaw(character.CreateInfoRaw, 1);
            if (bytes != null)
            {
                RawProtoCodec.EncodeBytes(result, 1, bytes);
            }
        }
        
        RawProtoCodec.EncodeUint64(result, 2, character.GenderName == "Female" ? 2u : 1u);
        RawProtoCodec.EncodeUint64(result, 6, ExtractRaceId(character));
        RawProtoCodec.EncodeUint64(result, 9, 1);
        RawProtoCodec.EncodeUint64(result, 14, 2);
        
        return result.ToArray();
    }

    private static byte[] BuildCharacterProto(StoredCharacter character)
    {
        List<byte> result = [];
        
        RawProtoCodec.EncodeUint64(result, 2, character.Level);
        RawProtoCodec.EncodeString(result, 5, character.CharacterId);
        RawProtoCodec.EncodeString(result, 6, character.CharacterName);
        RawProtoCodec.EncodeString(result, 7, character.WorldId);
        RawProtoCodec.EncodeUint64(result, 10, character.CreatedAtMs);
        RawProtoCodec.EncodeUint64(result, 11, character.CreatedAtMs);

        List<byte> bytes = [];
        
        if (character.CreateInfoRaw.Length != 0)
        {
            byte[]? raw = RawProtoCodec.ExtractFieldRaw(character.CreateInfoRaw, 1);
            if (raw != null)
            {
                RawProtoCodec.EncodeBytes(bytes, 1, raw);
            }
        }
        
        RawProtoCodec.EncodeUint64(bytes, 2, character.Level);

        if (character.ArchetypeId > 0)
        {
            RawProtoCodec.EncodeUint64(bytes, 5, character.ArchetypeId);
        }
        
        RawProtoCodec.EncodeUint64(bytes, 6, ExtractRaceId(character));
        RawProtoCodec.EncodeUint64(bytes, 9, 1);
        RawProtoCodec.EncodeUint64(bytes, 12, 30);
        RawProtoCodec.EncodeUint64(bytes, 14, 2);
        RawProtoCodec.EncodeBytes(result, 100, bytes.ToArray());

        List<byte> list = [];
        
        RawProtoCodec.EncodeString(list, 1, character.CharacterId);
        RawProtoCodec.EncodeBytes(result, 101, list.ToArray());

        return result.ToArray();
    }

    private static ulong ExtractRaceId(StoredCharacter character)
    {
        if (character.CreateInfoRaw.Length == 0)
        {
            return 2;
        }

        foreach (RawProtoCodec.Field field in RawProtoCodec.Decode(character.CreateInfoRaw))
        {
            if (field is { FieldNum: 4, WireType: 0 })
            {
                return field.Varint;
            }
        }
        
        return 2;
    }

    private static void ExtractCreateInfo(StoredCharacter character)
    {
        string json = RawProtoCodec.ExtractCustomizationJson(character.CreateInfoRaw);
        
        if (json.Length == 0) { return; }
        
        character.ClassName = RawProtoCodec.ExtractJsonString(json, "class");
        character.RaceName = RawProtoCodec.ExtractJsonString(json, "race");
        character.GenderName = RawProtoCodec.ExtractJsonString(json, "gender");
        
        if (character.ClassName.Length != 0)
        {
            character.ArchetypeId = ArchetypeNameToId(character.ClassName);
        }
    }

    private static ulong ArchetypeNameToId(string name) => Enum.TryParse(typeof(Archetypes), name, out var archetype) ? GetArchetypeId((Archetypes) archetype) : GetArchetypeId(Archetypes.Fighter);

    private static WorldInfo FillWorld(WorldConfig config) => new WorldInfo
    {
        WorldId = config.WorldId,
        WorldDisplayName = config.WorldDisplayName,
        Available = config.Available,
        Fullness = config.Fullness,
        QueueJobCountHi = config.QueueJobCountHi,
        CharacterCount = config.CharacterCount,
    };

    private int CountInWorld(string worldId)
    {
        int index = 0;
        foreach (StoredCharacter character in _characters)
        {
            if (character.WorldId == worldId)
            {
                ++index;
            }
        }
        return index;
    }

    // ── Store mapping (StoredCharacter <-> Aoc.Store.Character) ──

    private static Character ToCharacter(StoredCharacter character) => new()
    {
        CharacterId = character.CharacterId,
        Name = character.CharacterName,
        WorldId = character.WorldId,
        ArchetypeId = character.ArchetypeId,
        RaceId = character.RaceId,
        GenderId = character.GenderId,
        Level = character.Level,
        ClassName = character.ClassName,
        RaceName = character.RaceName,
        GenderName = character.GenderName,
        CreatedAtMs = character.CreatedAtMs,
        CustomizationJson = RawProtoCodec.ExtractCustomizationJson(character.CreateInfoRaw),
        RawProfileBytes = character.CreateInfoRaw,
    };

    private static StoredCharacter ToStoredCharacter(Character character) => new()
    {
        CharacterId = character.CharacterId,
        CharacterName = character.Name,
        WorldId = character.WorldId,
        CreateInfoRaw = character.RawProfileBytes ?? Array.Empty<byte>(),
        CreatedAtMs = character.CreatedAtMs,
        ArchetypeId = character.ArchetypeId,
        RaceId = character.RaceId,
        GenderId = character.GenderId,
        Level = character.Level,
        ClassName = character.ClassName,
        RaceName = character.RaceName,
        GenderName = character.GenderName,
    };

    // ── Persistence (data/characters.json) ──

    private void SaveCharacters()
    {
        if (_charactersPath == null) { return; }
        try
        {
            string? dir = Path.GetDirectoryName(_charactersPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }
            JsonArray array = new JsonArray();
            foreach (StoredCharacter character in _characters)
            {
                JsonObject jsonObject = new JsonObject
                {
                    ["character_id"] = character.CharacterId,
                    ["character_name"] = character.CharacterName,
                    ["world_id"] = character.WorldId,
                    ["create_info_hex"] = Convert.ToHexString(character.CreateInfoRaw),
                    ["created_at_ms"] = character.CreatedAtMs,
                    ["archetype_id"] = character.ArchetypeId,
                    ["race_id"] = character.RaceId,
                    ["gender_id"] = character.GenderId,
                    ["level"] = character.Level,
                    ["class_name"] = character.ClassName,
                    ["race_name"] = character.RaceName,
                    ["gender_name"] = character.GenderName,
                };
                array.Add(jsonObject);
            }
            File.WriteAllText(_charactersPath, array.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            // Persistence failures must not crash the emulator.
        }
    }

    private void LoadCharacters()
    {
        if (_charactersPath == null || !File.Exists(_charactersPath)) { return; }
        try
        {
            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(_charactersPath));
            if (document.RootElement.ValueKind != JsonValueKind.Array) { return; }
            lock (_charactersLock)
            {
                _characters.Clear();
                foreach (JsonElement element in document.RootElement.EnumerateArray())
                {
                    StoredCharacter character = new StoredCharacter
                    {
                        CharacterId = element.GetProperty("character_id").GetString() ?? "",
                        CharacterName = element.GetProperty("character_name").GetString() ?? "",
                        WorldId = element.GetProperty("world_id").GetString() ?? "",
                        CreateInfoRaw = element.TryGetProperty("create_info_hex", out JsonElement h) ? Convert.FromHexString(h.GetString() ?? "") : Array.Empty<byte>(),
                        CreatedAtMs = element.TryGetProperty("created_at_ms", out JsonElement m) ? m.GetUInt64() : 0,
                        ArchetypeId = element.TryGetProperty("archetype_id", out JsonElement a) ? a.GetUInt64() : 0,
                        RaceId = element.TryGetProperty("race_id", out JsonElement r) ? r.GetUInt64() : 0,
                        GenderId = element.TryGetProperty("gender_id", out JsonElement g) ? g.GetUInt64() : 0,
                        Level = element.TryGetProperty("level", out JsonElement l) ? l.GetUInt32() : 1,
                        ClassName = element.TryGetProperty("class_name", out JsonElement cn) ? cn.GetString() ?? "" : "",
                        RaceName = element.TryGetProperty("race_name", out JsonElement rn) ? rn.GetString() ?? "" : "",
                        GenderName = element.TryGetProperty("gender_name", out JsonElement gn) ? gn.GetString() ?? "" : "",
                    };
                    _characters.Add(character);
                }
            }
        }
        catch
        {
            // Corrupt file — start empty.
        }
    }
}

public sealed class WorldConfig
{
    public string WorldId { get; set; } = "aoc-emu-uswest1-local";
    public string WorldDisplayName { get; set; } = "[EMU] Ashes of Mismanagement";
    public bool Available { get; set; } = true;
    public int Fullness { get; set; }
    public int QueueJobCountHi { get; set; }
    public int CharacterCount { get; set; }
}

public sealed class StoredCharacter
{
    public string CharacterId = "";
    public string CharacterName = "";
    public string WorldId = "";
    public byte[] CreateInfoRaw = Array.Empty<byte>();
    public ulong CreatedAtMs;
    public ulong ArchetypeId;
    public ulong RaceId;
    public ulong GenderId;
    public uint Level = 1;
    public string ClassName = "";
    public string RaceName = "";
    public string GenderName = "";
}
