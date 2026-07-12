// Pure emulator logic for the XClient gRPC service. Faithful port of the
// emulation paths in src/services/xclient/xclient_service.h (proxy-mode
// forwarding is intentionally NOT ported — this host is emulation-only).
//
// Every reply is deterministic canned data, mirroring the C++ handlers.

using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using Google.Protobuf;
using IcsCommon;
using IcsXClient;
using Aoc.Store;

namespace Aoc.Services.XClient;

public sealed class XClientEmulator
{
    private const ulong ArchetypeBase = 17747;

    private const string PingConfigJson =
        "{\"log_level\":\"info\",\"ping_hosts\":[{\"host\":\"ping-eunorth1.ashesofcreation.com\",\"name\":\"eunorth1\"},{\"host\":\"ping-useast2.ashesofcreation.com\",\"name\":\"useast2\"}],\"ping_period_msec\":2000,\"version\":\"0.2.13\"}";

    private static readonly WorldConfig DefaultWorld = new()
    {
        WorldId = "aoc-emu-uswest0-local",
        WorldDisplayName = "[EMU] Ashes of Mismanagement",
        Available = true,
        CharacterCount = 0,
    };

    private readonly List<WorldConfig> _worlds;
    private readonly object _worldsLock = new();
    private readonly List<StoredCharacter> _characters = new();
    private readonly object _charactersLock = new();
    private string _gameAddress = "127.0.0.1:7777";
    private uint _sessionId;
    private int _nextSession = 10000;
    private string _currentPlayCharacterId = "";
    private readonly string? _charactersPath;
    private readonly IEmulatorStore? _store;

    public XClientEmulator(string? charactersPath = "data/characters.json", IEmulatorStore? store = null)
    {
        _charactersPath = charactersPath;
        _store = store;
        _worlds = new List<WorldConfig> { DefaultWorld };

        if (_store != null)
        {
            // DB is the source of truth when a store is present. Import any
            // existing JSON fixtures on first run, then load the authoritative
            // roster from the DB into the in-memory list used by read handlers.
            _store.Initialize();
            if (!_store.HasAnyCharacter() && _charactersPath != null && File.Exists(_charactersPath))
                LoadCharacters();
            foreach (var sc in _characters)
                _store.UpsertCharacter(ToCharacter(sc));
            _characters.Clear();
            foreach (var c in _store.GetAllCharacters())
                _characters.Add(ToStoredCharacter(c));
            foreach (var w in _worlds)
                w.CharacterCount = CountInWorld(w.WorldId);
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
                var c = FindActive();
                return c?.CharacterName ?? (_characters.Count == 0 ? "" : _characters[^1].CharacterName);
            }
        }
    }

    public ulong LastCharacterArchetypeId
    {
        get
        {
            lock (_charactersLock)
            {
                var c = FindActive();
                return c?.ArchetypeId ?? (_characters.Count == 0 ? 0 : _characters[^1].ArchetypeId);
            }
        }
    }

    public string LastCharacterCustomizationJson
    {
        get
        {
            lock (_charactersLock)
            {
                var c = FindActive() ?? (_characters.Count == 0 ? null : _characters[^1]);
                return c == null ? "" : RawProtoCodec.ExtractCustomizationJson(c.CreateInfoRaw);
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

    private StoredCharacter? FindActive()
    {
        if (_currentPlayCharacterId.Length == 0) return null;
        foreach (var c in _characters)
            if (c.CharacterId == _currentPlayCharacterId) return c;
        return null;
    }

    // ── Wrapper builders (echo system_data, stamp server tags) ──

    public MessageWrapper MakeResponse(string typeName, byte[] payload, MessageWrapper request,
        string? ftag = null, IcsStatusCode status = IcsStatusCode.Success)
    {
        var w = new MessageWrapper();
        if (request?.SystemData != null) w.SystemData = new SystemData(request.SystemData);
        w.StatusCode = status;
        w.MessageTypeName = typeName;
        w.MessageData = ByteString.CopyFrom(payload ?? Array.Empty<byte>());
        StampTags(w, ftag);
        return w;
    }

    public MessageWrapper MakePush(string typeName, byte[] payload, string? ftag = null)
    {
        var w = new MessageWrapper
        {
            StatusCode = IcsStatusCode.Success,
            MessageTypeName = typeName,
            MessageData = ByteString.CopyFrom(payload ?? Array.Empty<byte>()),
        };
        StampTags(w, ftag);
        return w;
    }

    private void StampTags(MessageWrapper w, string? ftag)
    {
        if (w.SystemData == null) w.SystemData = new SystemData();
        var tags = w.SystemData.Tags;
        if (ftag != null) tags["ftag"] = ftag;
        tags["server_id"] = "aoc-emu-local";
        tags["msg_uuid"] = RandomHex(32);
        tags["server_session_id"] = _sessionId.ToString();
        tags["server_epoch_nanosec"] =
            ((DateTime.UtcNow.Ticks - 621355968000000000L) * 100L).ToString();
    }

    public static string RandomHex(int count)
    {
        var bytes = new byte[(count + 1) / 2];
        RandomNumberGenerator.Fill(bytes);
        var sb = new StringBuilder(count);
        foreach (var b in bytes) sb.Append(b.ToString("x2"));
        return sb.ToString();
    }

    // ── Handlers (each returns the reply MessageWrapper) ──

    public MessageWrapper BuildSessionReply(MessageWrapper request)
    {
        var req = SessionRequest.Parser.ParseFrom(request.MessageData);
        if (req.RequestType == SessionRequestType.Open)
            _sessionId = (uint)Interlocked.Increment(ref _nextSession);

        var rep = new SessionReply
        {
            ResultCode = IcsStatusCode.Success,
            RequestType = req.RequestType,
        };

        if (req.RequestType == SessionRequestType.Open)
        {
            rep.DataMap["ics_ping_client_config.json"] = PingConfigJson;

            var state = new PlayerSessionState();
            lock (_charactersLock)
            {
                foreach (var c in _characters)
                    state.CharacterMiniRecords.Add(new PlayerCharacterMiniRecord
                    {
                        CharacterId = c.CharacterId,
                        CharacterName = c.CharacterName,
                        WorldId = c.WorldId,
                    });
            }
            rep.DataMap["player_session_state"] = Encoding.UTF8.GetString(state.ToByteArray());
        }

        return MakeResponse("ics_common.SessionReply", rep.ToByteArray(), request, "ics_session");
    }

    public MessageWrapper BuildKeepAlive(MessageWrapper request)
    {
        var ka = new KeepAliveMessage { TimestampMsec = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() };
        return MakeResponse("ics_common.KeepAliveMessage", ka.ToByteArray(), request, "ics_keep_alive");
    }

    public MessageWrapper BuildCheckGameVersion(MessageWrapper request)
    {
        var req = CheckGameVersionRequest.Parser.ParseFrom(request.MessageData);
        var rep = new CheckGameVersionReply { Supported = true, Message = "" };
        return MakeResponse("ics_xclient.CheckGameVersionReply", rep.ToByteArray(), request, "ics_lobby");
    }

    public MessageWrapper BuildAuthRefresh(MessageWrapper request)
    {
        var rep = new AuthRefreshReply
        {
            AuthToken = "emu-auth-refreshed",
            RefreshToken = "emu-refresh-refreshed",
        };
        return MakeResponse("ics_xclient.AuthRefreshReply", rep.ToByteArray(), request);
    }

    public MessageWrapper BuildGetWorlds(MessageWrapper request)
    {
        var rep = new GetWorldsReply();
        lock (_worldsLock)
            foreach (var w in _worlds) rep.Worlds.Add(FillWorld(w));
        return MakeResponse("ics_xclient.GetWorldsReply", rep.ToByteArray(), request, "ics_lobby");
    }

    public MessageWrapper BuildWorldStatusEvent()
    {
        var evt = new WorldStatusEvent();
        lock (_worldsLock)
            foreach (var w in _worlds) evt.Worlds.Add(FillWorld(w));
        return MakePush("ics_xclient.WorldStatusEvent", evt.ToByteArray(), "ics_lobby");
    }

    public MessageWrapper BuildGetCharacters(MessageWrapper request)
    {
        var req = GetCharactersRequest.Parser.ParseFrom(request.MessageData);
        var rep = new GetCharactersReply();
        lock (_charactersLock)
        {
            foreach (var c in _characters)
                if (c.WorldId == req.WorldId)
                    rep.CharactersRaw.Add(ByteString.CopyFrom(BuildCharacterProto(c)));
        }
        return MakeResponse("ics_xclient.GetCharactersReply", rep.ToByteArray(), request);
    }

    public MessageWrapper BuildCheckCharacterName(MessageWrapper request)
    {
        var req = CheckCharacterNameRequest.Parser.ParseFrom(request.MessageData);
        var rep = new CheckCharacterNameReply
        {
            CharacterName = req.CharacterName,
            Available = true,
        };
        return MakeResponse("ics_xclient.CheckCharacterNameReply", rep.ToByteArray(), request);
    }

    public MessageWrapper BuildCreateCharacter(MessageWrapper request)
    {
        var req = CreateCharacterRequest.Parser.ParseFrom(request.MessageData);
        var charId = RandomHex(32);

        var sc = new StoredCharacter
        {
            CharacterId = charId,
            CharacterName = req.CharacterName,
            WorldId = req.WorldId,
            CreateInfoRaw = req.CreateCharacterInfoRaw.ToByteArray(),
            CreatedAtMs = (ulong)DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            Level = 1,
        };

        ExtractCreateInfo(sc);

        lock (_charactersLock)
        {
            _characters.Add(sc);
            SaveCharacters();
        }

        _store?.UpsertCharacter(ToCharacter(sc));

        lock (_worldsLock)
            foreach (var w in _worlds)
                if (w.WorldId == req.WorldId)
                    w.CharacterCount = CountInWorld(req.WorldId);

        var rep = new CreateCharacterReply
        {
            CharacterId = charId,
            CharacterName = req.CharacterName,
            WorldId = req.WorldId,
            CharacterInfoRaw = ByteString.CopyFrom(BuildCreateReplyInfo(sc)),
        };
        return MakeResponse("ics_xclient.CreateCharacterReply", rep.ToByteArray(), request);
    }

    public MessageWrapper BuildSelectCharacter(MessageWrapper request)
    {
        var req = SelectCharacterRequest.Parser.ParseFrom(request.MessageData);
        var rep = new SelectCharacterReply { CharacterId = req.CharacterId };
        return MakeResponse("ics_xclient.SelectCharacterReply", rep.ToByteArray(), request);
    }

    public MessageWrapper BuildCanDeleteCharacter(MessageWrapper request)
    {
        var req = CanDeleteCharacterRequest.Parser.ParseFrom(request.MessageData);
        var rep = new CanDeleteCharacterReply
        {
            CharacterId = req.CharacterId,
            CanDelete = true,
        };
        return MakeResponse("ics_xclient.CanDeleteCharacterReply", rep.ToByteArray(), request);
    }

    public MessageWrapper BuildDeleteCharacter(MessageWrapper request)
    {
        var req = DeleteCharacterRequest.Parser.ParseFrom(request.MessageData);
        lock (_charactersLock)
        {
            _characters.RemoveAll(c => c.CharacterId == req.CharacterId);
            SaveCharacters();
        }

        _store?.DeleteCharacter(req.CharacterId);
        lock (_worldsLock)
            foreach (var w in _worlds)
                if (w.WorldId == req.WorldId)
                    w.CharacterCount = CountInWorld(req.WorldId);

        var rep = new DeleteCharacterReply { CharacterId = req.CharacterId };
        return MakeResponse("ics_xclient.DeleteCharacterReply", rep.ToByteArray(), request);
    }

    public MessageWrapper BuildPlayReplyAcknowledged(MessageWrapper request)
    {
        var req = PlayRequest.Parser.ParseFrom(request.MessageData);
        lock (_charactersLock) { _currentPlayCharacterId = req.CharacterId; }
        return MakeResponse("ics_xclient.PlayReply", Array.Empty<byte>(), request,
            "ics_play_character", IcsStatusCode.Acknowledged);
    }

    public MessageWrapper BuildPlayStatusReport()
    {
        var rep = new PlayRequestStatusReport { QueuePosition = 0 };
        return MakePush("ics_xclient.PlayRequestStatusReport", rep.ToByteArray(), "ics_play_character");
    }

    public MessageWrapper BuildPlayReplyFinal(MessageWrapper request)
    {
        var req = PlayRequest.Parser.ParseFrom(request.MessageData);
        string token = RandomHex(32);
        var rep = new PlayReply
        {
            GameConnectionToken = token,
            GameConnectionString = _gameAddress,
        };
        _store?.AddSelection(req.CharacterId, token);
        return MakeResponse("ics_xclient.PlayReply", rep.ToByteArray(), request, "ics_play_character");
    }

    public MessageWrapper BuildPlayEnd(MessageWrapper request)
    {
        var rep = new PlayEndReply();
        return MakeResponse("ics_xclient.PlayEndReply", rep.ToByteArray(), request);
    }

    public MessageWrapper BuildShopHandoff(MessageWrapper request)
    {
        var rep = new GetShopHandoffCodeReply { ShopHandoffCode = "emu-shop-code-000" };
        return MakeResponse("ics_xclient.GetShopHandoffCodeReply", rep.ToByteArray(), request);
    }

    public MessageWrapper BuildEcho(MessageWrapper request)
        => MakeResponse(request.MessageTypeName, Array.Empty<byte>(), request);

    // ── Character proto builders ──

    private byte[] BuildCreateReplyInfo(StoredCharacter c)
    {
        var result = new List<byte>();
        if (c.CreateInfoRaw.Length != 0)
        {
            var cust = RawProtoCodec.ExtractFieldRaw(c.CreateInfoRaw, 1);
            if (cust != null) RawProtoCodec.EncodeBytes(result, 1, cust);
        }
        RawProtoCodec.EncodeUint64(result, 2, c.GenderName == "Female" ? 2u : 1u);
        RawProtoCodec.EncodeUint64(result, 6, ExtractRaceId(c));
        RawProtoCodec.EncodeUint64(result, 9, 1);
        RawProtoCodec.EncodeUint64(result, 14, 2);
        return result.ToArray();
    }

    private byte[] BuildCharacterProto(StoredCharacter c)
    {
        var result = new List<byte>();
        RawProtoCodec.EncodeUint64(result, 2, c.Level);
        RawProtoCodec.EncodeString(result, 5, c.CharacterId);
        RawProtoCodec.EncodeString(result, 6, c.CharacterName);
        RawProtoCodec.EncodeString(result, 7, c.WorldId);
        RawProtoCodec.EncodeUint64(result, 10, c.CreatedAtMs);
        RawProtoCodec.EncodeUint64(result, 11, c.CreatedAtMs);

        var f100 = new List<byte>();
        if (c.CreateInfoRaw.Length != 0)
        {
            var cust = RawProtoCodec.ExtractFieldRaw(c.CreateInfoRaw, 1);
            if (cust != null) RawProtoCodec.EncodeBytes(f100, 1, cust);
        }
        RawProtoCodec.EncodeUint64(f100, 2, c.Level);
        if (c.ArchetypeId > 0) RawProtoCodec.EncodeUint64(f100, 5, c.ArchetypeId);
        RawProtoCodec.EncodeUint64(f100, 6, ExtractRaceId(c));
        RawProtoCodec.EncodeUint64(f100, 9, 1);
        RawProtoCodec.EncodeUint64(f100, 12, 30);
        RawProtoCodec.EncodeUint64(f100, 14, 2);
        RawProtoCodec.EncodeBytes(result, 100, f100.ToArray());

        var f101 = new List<byte>();
        RawProtoCodec.EncodeString(f101, 1, c.CharacterId);
        RawProtoCodec.EncodeBytes(result, 101, f101.ToArray());

        return result.ToArray();
    }

    private static ulong ExtractRaceId(StoredCharacter c)
    {
        if (c.CreateInfoRaw.Length == 0) return 2;
        foreach (var f in RawProtoCodec.Decode(c.CreateInfoRaw))
            if (f.FieldNum == 4 && f.WireType == 0) return f.Varint;
        return 2;
    }

    private static void ExtractCreateInfo(StoredCharacter sc)
    {
        var json = RawProtoCodec.ExtractCustomizationJson(sc.CreateInfoRaw);
        if (json.Length == 0) return;
        sc.ClassName = RawProtoCodec.ExtractJsonString(json, "class");
        sc.RaceName = RawProtoCodec.ExtractJsonString(json, "race");
        sc.GenderName = RawProtoCodec.ExtractJsonString(json, "gender");
        if (sc.ClassName.Length != 0) sc.ArchetypeId = ArchetypeNameToId(sc.ClassName);
    }

    private static ulong ArchetypeNameToId(string name) => name switch
    {
        "Bard" => ArchetypeBase + 0,
        "Cleric" => ArchetypeBase + 1,
        "Fighter" => ArchetypeBase + 2,
        "Mage" => ArchetypeBase + 3,
        "Ranger" => ArchetypeBase + 4,
        "Rogue" => ArchetypeBase + 5,
        "Summoner" => ArchetypeBase + 6,
        "Tank" => ArchetypeBase + 7,
        _ => ArchetypeBase + 2,
    };

    private static WorldInfo FillWorld(WorldConfig c)
    {
        return new WorldInfo
        {
            WorldId = c.WorldId,
            WorldDisplayName = c.WorldDisplayName,
            Available = c.Available,
            Fullness = c.Fullness,
            QueueJobCountHi = c.QueueJobCountHi,
            CharacterCount = c.CharacterCount,
        };
    }

    private int CountInWorld(string worldId)
    {
        int n = 0;
        foreach (var c in _characters)
            if (c.WorldId == worldId) ++n;
        return n;
    }

    // ── Store mapping (StoredCharacter <-> Aoc.Store.Character) ──

    private static Character ToCharacter(StoredCharacter sc) => new()
    {
        CharacterId = sc.CharacterId,
        Name = sc.CharacterName,
        WorldId = sc.WorldId,
        ArchetypeId = sc.ArchetypeId,
        RaceId = sc.RaceId,
        GenderId = sc.GenderId,
        Level = sc.Level,
        ClassName = sc.ClassName,
        RaceName = sc.RaceName,
        GenderName = sc.GenderName,
        CreatedAtMs = sc.CreatedAtMs,
        CustomizationJson = RawProtoCodec.ExtractCustomizationJson(sc.CreateInfoRaw),
        RawProfileBytes = sc.CreateInfoRaw,
    };

    private static StoredCharacter ToStoredCharacter(Character c) => new()
    {
        CharacterId = c.CharacterId,
        CharacterName = c.Name,
        WorldId = c.WorldId,
        CreateInfoRaw = c.RawProfileBytes ?? Array.Empty<byte>(),
        CreatedAtMs = c.CreatedAtMs,
        ArchetypeId = c.ArchetypeId,
        RaceId = c.RaceId,
        GenderId = c.GenderId,
        Level = c.Level,
        ClassName = c.ClassName,
        RaceName = c.RaceName,
        GenderName = c.GenderName,
    };

    // ── Persistence (data/characters.json) ──

    private void SaveCharacters()
    {
        if (_charactersPath == null) return;
        try
        {
            var dir = Path.GetDirectoryName(_charactersPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var arr = new JsonArray();
            foreach (var c in _characters)
            {
                var e = new JsonObject
                {
                    ["character_id"] = c.CharacterId,
                    ["character_name"] = c.CharacterName,
                    ["world_id"] = c.WorldId,
                    ["create_info_hex"] = Convert.ToHexString(c.CreateInfoRaw),
                    ["created_at_ms"] = c.CreatedAtMs,
                    ["archetype_id"] = c.ArchetypeId,
                    ["race_id"] = c.RaceId,
                    ["gender_id"] = c.GenderId,
                    ["level"] = c.Level,
                    ["class_name"] = c.ClassName,
                    ["race_name"] = c.RaceName,
                    ["gender_name"] = c.GenderName,
                };
                arr.Add(e);
            }
            File.WriteAllText(_charactersPath, arr.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            // Persistence failures must not crash the emulator.
        }
    }

    private void LoadCharacters()
    {
        if (_charactersPath == null || !File.Exists(_charactersPath)) return;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(_charactersPath));
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return;
            lock (_charactersLock)
            {
                _characters.Clear();
                foreach (var e in doc.RootElement.EnumerateArray())
                {
                    var c = new StoredCharacter
                    {
                        CharacterId = e.GetProperty("character_id").GetString() ?? "",
                        CharacterName = e.GetProperty("character_name").GetString() ?? "",
                        WorldId = e.GetProperty("world_id").GetString() ?? "",
                        CreateInfoRaw = e.TryGetProperty("create_info_hex", out var h) ? Convert.FromHexString(h.GetString() ?? "") : Array.Empty<byte>(),
                        CreatedAtMs = e.TryGetProperty("created_at_ms", out var m) ? m.GetUInt64() : 0,
                        ArchetypeId = e.TryGetProperty("archetype_id", out var a) ? a.GetUInt64() : 0,
                        RaceId = e.TryGetProperty("race_id", out var r) ? r.GetUInt64() : 0,
                        GenderId = e.TryGetProperty("gender_id", out var g) ? g.GetUInt64() : 0,
                        Level = e.TryGetProperty("level", out var l) ? l.GetUInt32() : 1,
                        ClassName = e.TryGetProperty("class_name", out var cn) ? cn.GetString() ?? "" : "",
                        RaceName = e.TryGetProperty("race_name", out var rn) ? rn.GetString() ?? "" : "",
                        GenderName = e.TryGetProperty("gender_name", out var gn) ? gn.GetString() ?? "" : "",
                    };
                    _characters.Add(c);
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
