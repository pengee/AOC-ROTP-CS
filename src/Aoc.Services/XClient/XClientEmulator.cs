using System.Security.Cryptography;
using Google.Protobuf.Collections;
using System.Text.Json.Nodes;
using System.Collections.Concurrent;
using System.Text.Json;
using Google.Protobuf;
using System.Text;
using IcsCommon;
using IcsXClient;
using Aoc.Store;

namespace Aoc.Services.XClient
{
    /// <summary>
    /// Character archetypes used for class identification in the archetype system.
    /// Archetype IDs are computed as ArchetypeBase + enum value (17747 + N).
    /// </summary>
    public enum Archetypes : ulong
    {
        // Bard — support archetype
        Bard = 0,
        // Cleric — healer archetype
        Cleric = 1,
        // Fighter — melee DPS archetype
        Fighter = 2,
        // Mage — ranged magic DPS archetype
        Mage = 3,
        // Ranger — ranged physical DPS archetype
        Ranger = 4,
        // Rogue — melee stealth DPS archetype
        Rogue = 5,
        // Summoner — pet-based archetype
        Summoner = 6,
        // Tank — damage mitigation archetype
        Tank = 7
    }

    /// <summary>
    /// Pure XClient emulator: handles session, worlds, characters, play lifecycle, shop handoff, and echo.
    /// Delegates to IEmulatorStore for persistence when present; otherwise uses in-memory lists.
    /// </summary>
    public sealed class XClientEmulator
    {
        // Base ID added to archetype enum values to produce the wire protocol archetype ID.
        private const ulong ArchetypeBase = 17747;

        /// <summary>
        /// Computes the wire protocol archetype ID from an enum value by adding ArchetypeBase.
        /// </summary>
        /// <param name="archetype">The archetype enum value (e.g., Archetypes.Tank).</param>
        /// <returns>The 64-bit archetype ID (ArchetypeBase + enum value).</returns>
        public static ulong GetArchetypeId(Archetypes archetype) => ArchetypeBase + (ulong) archetype;

        // Ping configuration JSON — advertised in SessionReply during session open
        // (single copy lives in SessionStateGate since r107d so Auth/Launcher arm identically).
        private const string PingConfigJson = SessionStateGate.PingConfigJson;

        // Default world configuration — the single [EMU] world advertised by GetWorlds.
        // WorldId is the release-shaped RealmWorldId.Default: the client's realm-
        // environment classifier (sub_6454490) token-scans it case-sensitively, and the
        // "release" token resolves env=Production — the one environment where the NDA
        // watermark is not painted (docs/plans/PLAN - Realm Environment Watermark
        // Review.md F2, live-proven 2026-12-14). The store's Characters/Worlds rows are
        // re-keyed to match at startup (CharacterStore.Initialize) — one id, both places
        // (r127 consistency law).
        private static readonly WorldConfig DefaultWorld = new()
        {
            WorldId = RealmWorldId.Default,
            WorldDisplayName = "[EMU] Ashes of Mismanagement",
            Available = true,
            CharacterCount = 0,
        };

        // In-memory world list, protected by _worldsLock for concurrent access.
        private readonly List<WorldConfig> _worlds;

        // Lock object for thread-safe world list access.
        private readonly object _worldsLock = new();

        // In-memory character list, protected by _charactersLock for concurrent access.
        private readonly List<StoredCharacter> _characters = [];

        // Lock object for thread-safe character list access.
        private readonly object _charactersLock = new();

        // Game server address advertised in PlayReply (IP:port).
        private string _gameAddress = "127.0.0.1:7777";

        // Current session ID, incremented on each session open.
        private uint _sessionId;

        // Next session ID counter (starts at 10000).
        private int _nextSession = 10000;

        // Character ID of the currently playing character, set at Play phase 1.
        private string _currentPlayCharacterId = string.Empty;

        // File path for JSON character persistence (null = no file persistence).
        private readonly string? _charactersPath;

        // Optional persistent store (EF Core + SQLite); null = in-memory only.
        private readonly IEmulatorStore? _store;

        // The Play-token -> characterId map for the game-server handshake (round 36). The
        // Aoc.Server process hosts both the XClient gRPC (which issues the tokens) and the
        // UDP game server (which consumes them), so an in-memory map replaces the retired
        // Selections table. Keys = the raw token AND its handshake-swapped form.
        private readonly ConcurrentDictionary<string, string> _tokenCharacters = new();

        /// <summary>
        /// r107c/d AOC_SESSION_STATE gate override: the wire form of the player_session_state
        /// value in SessionReply. null/empty = follow the environment at CALL time (the
        /// r107c construction-time read produced an off/raw split - timing must not be part
        /// of the gate). "raw" = the EXACT protobuf bytes smuggled through the string field
        /// (hand-encoded - a .NET string map value cannot hold invalid UTF-8, so the typed
        /// emitter corrupts them with U+FFFD). "b64" = base64 of those bytes. Armed modes
        /// carry the value in BOTH SessionReply.tags (field 3) and SessionReply.data_map
        /// (field 4). r107d: the gate lives in <see cref="SessionStateGate"/> and the AUTH +
        /// LAUNCHER surfaces answer too - which service the client opens its session on was
        /// never verified, so all three arm and every reply logs its surface. Context: the
        /// self nametag arbitration (r107/H2 - the genuine never puts the character name on
        /// the game wire) leaves this client-side session cache as the prime suspect for the
        /// UNameplateComponent::SetOwningPlayersName source; the client binary's tag registry
        /// (string "player_session_state" -> tag table at ics tag index 25) proves the key
        /// is alive client-side.
        /// </summary>
        public string? SessionStateMode { get; set; }

        // One-shot armed line (the stale-host law: make the gate's presence unmistakable).
        private bool _sessionStateArmedLogged;

        /// <summary>
        /// Creates a new XClientEmulator. If a store is present, it becomes the source of truth;
        /// JSON fixtures are imported on first run, then the roster is loaded from the DB.
        /// </summary>
        /// <param name="charactersPath">Optional file path for JSON character persistence (default: "data/characters.json").</param>
        /// <param name="store">Optional IEmulatorStore for EF Core + SQLite persistence.</param>
        public XClientEmulator(string? charactersPath = "data/characters.json", IEmulatorStore? store = null)
        {
            _charactersPath = charactersPath;
            _store = store;
            _worlds = new List<WorldConfig> { DefaultWorld };

            if (_store != null)
            {
                // Initialize the persistent store and sync in-memory state from it.
                _store.Initialize();
                if (!_store.HasAnyCharacter() && _charactersPath != null && File.Exists(_charactersPath))
                {
                    LoadCharacters();
                }

                foreach (StoredCharacter storedCharacter in _characters)
                {
                    _store.UpsertCharacter(ToCharacter(storedCharacter));
                }
            
                _characters.Clear();
            
                foreach (Character character in _store.GetAllCharacters())
                {
                    _characters.Add(ToStoredCharacter(character));
                }

                foreach (WorldConfig config in _worlds)
                {
                    config.CharacterCount = CountInWorld(config.WorldId);
                }
            }
            else
            {
                // No store — load from JSON file only.
                LoadCharacters();
            }
        }

        // ── Configuration / accessors (also used by a future game-world coupling) ──

        /// <summary>
        /// Sets the game server address advertised in PlayReply.
        /// </summary>
        /// <param name="ip">The game server IP address.</param>
        /// <param name="port">The game server port number.</param>
        public void SetGameAddress(string ip, int port) => _gameAddress = $"{ip}:{port}";
    
        /// <summary>
        /// The current game server address (IP:port) advertised in PlayReply.
        /// </summary>
        public string GameAddress => _gameAddress;

        /// <summary>
        /// Returns the name of the last created or currently playing character.
        /// If a character is actively playing, returns that name; otherwise the most recently created.
        /// </summary>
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

        /// <summary>
        /// Returns the archetype ID of the last created or currently playing character.
        /// </summary>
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

        /// <summary>
        /// Returns the customization JSON (class/race/gender preset) of the last created or currently playing character.
        /// </summary>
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

        /// <summary>
        /// Returns a thread-safe snapshot of the world list.
        /// </summary>
        public IReadOnlyList<WorldConfig> Worlds
        {
            get
            {
                lock (_worldsLock) return new List<WorldConfig>(_worlds);
            }
        }

        /// <summary>
        /// Finds the currently playing character by _currentPlayCharacterId, or returns null if none is active.
        /// </summary>
        /// <returns>The StoredCharacter of the active player, or null.</returns>
        private StoredCharacter? FindActive() => _currentPlayCharacterId.Length == 0 ? null : _characters.FirstOrDefault(character => character.CharacterId == _currentPlayCharacterId);

        #region Wrappers
        /// <summary>
        /// Builds a response MessageWrapper: copies SystemData from the request, stamps server tags,
        /// sets the status code and message type name, and attaches the payload.
        /// </summary>
        /// <param name="typeName">The protobuf message type name (e.g., "ics_common.SessionReply").</param>
        /// <param name="payload">The serialized protobuf payload bytes.</param>
        /// <param name="request">The incoming request — SystemData is echoed back.</param>
        /// <param name="stringTags">Optional single tag string (e.g., "ics_session", "ics_keep_alive").</param>
        /// <param name="status">The IcsStatusCode to set (default: Success).</param>
        /// <returns>A fully formed MessageWrapper ready to send as a gRPC response.</returns>
        public MessageWrapper MakeResponse(string typeName, byte[] payload, MessageWrapper request, string? stringTags = null, IcsStatusCode status = IcsStatusCode.Success)
        {
            MessageWrapper wrapper = new MessageWrapper();
            // Echo back the request's SystemData if present.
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

        /// <summary>
        /// Builds a push MessageWrapper (no request to echo) with server tags stamped.
        /// Used for world status events and play status reports sent without a direct request.
        /// </summary>
        /// <param name="typeName">The protobuf message type name (e.g., "ics_xclient.WorldStatusEvent").</param>
        /// <param name="payload">The serialized protobuf payload bytes.</param>
        /// <param name="stringTags">Optional single tag string (e.g., "ics_lobby").</param>
        /// <returns>A MessageWrapper ready to be pushed to the client.</returns>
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

        /// <summary>
        /// Stamps server-side tags on a MessageWrapper: ftag, server_id, msg_uuid, server_session_id, and server_epoch_nanosec.
        /// </summary>
        /// <param name="wrapper">The MessageWrapper to stamp tags on.</param>
        /// <param name="stringTags">Optional single tag string (e.g., "ics_session", "ics_keep_alive").</param>
        private void StampTags(MessageWrapper wrapper, string? stringTags)
        {
            wrapper.SystemData ??= new SystemData();
            MapField<string, string>? tags = wrapper.SystemData.Tags;
            if (stringTags != null)
            {
                tags[ProtocolStrings.GrpcXClient.FTag] = stringTags;
            }
            tags[ProtocolStrings.GrpcXClient.ServerId] = "aoc-emu-local";
            tags[ProtocolStrings.GrpcXClient.MessageUuid] = RandomHex(32);
            tags[ProtocolStrings.GrpcXClient.ServerSessionId] = _sessionId.ToString();
            // Unix epoch nanoseconds — offset from .NET ticks to Unix epoch (621355968000000000 = 0001-01-01 UTC).
            tags[ProtocolStrings.GrpcXClient.ServerEpoch] = ((DateTime.UtcNow.Ticks - 621355968000000000L) * 100L).ToString();
        }

        /// <summary>
        /// Generates a random hex string of the specified even length using RandomNumberGenerator.
        /// </summary>
        /// <param name="count">The number of hex characters to produce (must be even).</param>
        /// <returns>A lowercase hex string of exactly `count` characters.</returns>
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
        #endregion
    
        #region Handlers
        /// <summary>
        /// Handles SessionRequest: on Open, increments session ID and builds player session state
        /// with character mini-records; always returns success with session type echoed back.
        /// </summary>
        /// <param name="request">The MessageWrapper containing the SessionRequest payload.</param>
        /// <returns>A MessageWrapper with SessionReply containing ping config and session state on Open.</returns>
        public MessageWrapper BuildSessionReply(MessageWrapper request)
        {
            SessionRequest? sessionRequest = SessionRequest.Parser.ParseFrom(request.MessageData);
        
            // Increment session ID on Open requests.
            if (sessionRequest.RequestType == SessionRequestType.Open)
            {
                _sessionId = (uint) Interlocked.Increment(ref _nextSession);
            }

            SessionReply reply = new SessionReply
            {
                ResultCode = IcsStatusCode.Success,
                RequestType = sessionRequest.RequestType,
            };

            // r107d/e: surface receipt line (the resolved gate mode rides along - fail-visible) -
            // which gRPC endpoint the client opens its session on was never verified.
            string mode = SessionStateGate.EffectiveMode(SessionStateMode);
            Console.WriteLine($"[ICS/XClient] << SessionRequest type={sessionRequest.RequestType} mode={mode}");

            byte[] replyBytes = reply.ToByteArray();

            if (sessionRequest.RequestType == SessionRequestType.Open)
            {
                if (mode == "off")
                {
                    // Advertise the ping configuration JSON.
                    reply.DataMap[ProtocolStrings.TetherTagKeys.PingClientConfigJson] = PingConfigJson;
                    reply.DataMap[ProtocolStrings.TetherTagKeys.PlayerSessionState] = Encoding.UTF8.GetString(BuildPlayerSessionState().ToByteArray());
                    replyBytes = reply.ToByteArray();
                }
                else
                {
                    // r107c AOC_SESSION_STATE=raw|b64: the ping entry rides the same hand-encoded
                    // stream; the session-state value is the EXACT protobuf bytes (raw) or their
                    // base64 (b64). Both the tags(3) and data_map(4) homes carry it - the genuine
                    // home was never captured, so one live run discriminates both at once.
                    // r107f: the ARMED state also stamps the ACTIVE character_id/world_id (the
                    // r107e run proved the client parses+stores our raw payload but logged
                    // CharacterId:"" - if the client-local name resolution keys the cached
                    // roster by the active id, an empty id falls through to the 'Player' default).
                    PlayerSessionState armedState = BuildArmedPlayerSessionState();
                    byte[] stateBytes = armedState.ToByteArray();
                    byte[] valueBytes = mode == "b64"
                        ? Encoding.ASCII.GetBytes(Convert.ToBase64String(stateBytes))
                        : stateBytes;
                    replyBytes = SessionStateGate.BuildArmedReplyBytes(reply.ResultCode, reply.RequestType, PingConfigJson, valueBytes);
                    if (!_sessionStateArmedLogged)
                    {
                        _sessionStateArmedLogged = true;
                        Console.WriteLine($"[ICS/XClient] >> AOC_SESSION_STATE armed ({mode}): player_session_state = {stateBytes.Length} raw bytes into tags+data_map (active id '{armedState.CharacterId}' world '{armedState.WorldId}')");
                    }
                }
            }

            return MakeResponse(ProtocolStrings.GrpcCommon.SessionReply, replyBytes, request, ProtocolStrings.GrpcFTag.FtagSession);
        }

        /// <summary>
        /// Builds the PlayerSessionState cache payload: one mini-record per roster character
        /// (character_id + character_name + world_id). Shared by all three session surfaces -
        /// Auth/Launcher arm through a StateProvider wired to this method in Program.cs.
        /// </summary>
        /// <returns>The current roster as a PlayerSessionState (empty roster = empty records).</returns>
        public PlayerSessionState BuildPlayerSessionState()
        {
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

            return state;
        }

        /// <summary>
        /// r107f: the ARMED-only session state - same roster mini-records plus the ACTIVE
        /// character_id/world_id stamped from the most-recently-played character (the
        /// LastPlayedMs law: the client preselects that entry, so it is also what a genuine
        /// server would report as the session's character at open). Used ONLY by the
        /// AOC_SESSION_STATE armed path; the OFF-mode payload stays byte-identical to baseline.
        /// </summary>
        /// <returns>The roster state with CharacterId/WorldId filled (empty roster = empty ids).</returns>
        public PlayerSessionState BuildArmedPlayerSessionState()
        {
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

                StoredCharacter? active = null;
                foreach (StoredCharacter c in _characters)
                    if (active == null || c.LastPlayedMs >= active.LastPlayedMs) active = c;

                if (active != null)
                {
                    state.CharacterId = active.CharacterId;
                    state.WorldId = active.WorldId;
                }
            }

            return state;
        }

        /// <summary>
        /// Handles KeepAliveMessage: returns a timestamped keepalive response.
        /// </summary>
        /// <param name="request">The MessageWrapper containing the KeepAliveMessage payload.</param>
        /// <returns>A MessageWrapper with KeepAliveMessage containing the current Unix millisecond timestamp.</returns>
        public MessageWrapper BuildKeepAlive(MessageWrapper request)
        {
            KeepAliveMessage keepAliveMessage = new KeepAliveMessage { TimestampMsec = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() };
            return MakeResponse(ProtocolStrings.GrpcCommon.KeepAlive, keepAliveMessage.ToByteArray(), request, ProtocolStrings.GrpcFTag.FtagKeepAlive);
        }

        /// <summary>
        /// Handles CheckGameVersionRequest: always returns Supported=true for the emulator.
        /// </summary>
        /// <param name="request">The MessageWrapper containing the CheckGameVersionRequest payload.</param>
        /// <returns>A MessageWrapper with CheckGameVersionReply indicating the version is supported.</returns>
        public MessageWrapper BuildCheckGameVersion(MessageWrapper request)
        {
            CheckGameVersionRequest? versionRequest = CheckGameVersionRequest.Parser.ParseFrom(request.MessageData);
            CheckGameVersionReply reply = new CheckGameVersionReply { Supported = true, Message = string.Empty };
            return MakeResponse(ProtocolStrings.GrpcXClient.CheckGameVersionReply, reply.ToByteArray(), request, ProtocolStrings.GrpcFTag.FtagLobby);
        }

        /// <summary>
        /// Handles AuthRefreshRequest: returns emulator stub auth and refresh tokens.
        /// </summary>
        /// <param name="request">The MessageWrapper containing the AuthRefreshRequest payload.</param>
        /// <returns>A MessageWrapper with AuthRefreshReply containing stub tokens.</returns>
        public MessageWrapper BuildAuthRefresh(MessageWrapper request)
        {
            AuthRefreshReply reply = new AuthRefreshReply
            {
                AuthToken = ProtocolStrings.GrpcXClient.StubAuthRefreshed,
                RefreshToken = ProtocolStrings.GrpcXClient.StubRefreshRefreshed,
            };
            return MakeResponse(ProtocolStrings.GrpcXClient.AuthRefreshReply, reply.ToByteArray(), request);
        }

        /// <summary>
        /// Handles GetWorldsRequest: returns all configured worlds with their current character counts.
        /// </summary>
        /// <param name="request">The MessageWrapper containing the GetWorldsRequest payload.</param>
        /// <returns>A MessageWrapper with GetWorldsReply containing the world list.</returns>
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
            return MakeResponse(ProtocolStrings.GrpcXClient.GetWorldsReply, reply.ToByteArray(), request, ProtocolStrings.GrpcFTag.FtagLobby);
        }

        /// <summary>
        /// Builds a WorldStatusEvent push message with the current world list.
        /// Sent when a client expresses interest via GameClientInterestEvent with StartInterestBitmask set.
        /// </summary>
        /// <returns>A MessageWrapper with WorldStatusEvent containing the world list.</returns>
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
            return MakePush(ProtocolStrings.GrpcXClient.WorldStatusEvent, statusEvent.ToByteArray(), ProtocolStrings.GrpcFTag.FtagLobby);
        }

        /// <summary>
        /// Registers a Play token -> characterId pair (the raw token AND its
        /// GuidToHex-swapped handshake form). Called by the Play flow and by the tests
        /// that seed the token map directly.
        /// </summary>
        public void RegisterPlayToken(string token, string characterId)
        {
            string swapped = SwapTokenForHandshake(token);
            _tokenCharacters[token] = characterId;
            _tokenCharacters[swapped] = characterId;
        }

        /// <summary>
        /// Resolves the character a Play token belongs to (the game-server handshake path).
        /// Tries the token as-given and its GuidToHex-swapped form. Returns false when the
        /// token is unknown (the caller falls back to the latest-played character).
        /// </summary>
        public bool TryGetCharacterIdByToken(string token, out string characterId)
        {
            characterId = string.Empty;
            if (string.IsNullOrEmpty(token)) { return false; }
            if (_tokenCharacters.TryGetValue(token, out string? id))
            {
                characterId = id;
                return true;
            }
            string swapped = SwapTokenForHandshake(token);
            if (_tokenCharacters.TryGetValue(swapped, out id))
            {
                characterId = id;
                return true;
            }
            return false;
        }

        /// <summary>
        /// The StatelessConnect handshake byte-swaps the PlayReply token's four 4-byte groups
        /// before the server sees it (Ue5Primitives.GuidToHex semantics) - reproduce that
        /// transform here so both token forms resolve (the CharacterStore.NormalizeToken
        /// read-side behavior, preserved after the Selections retirement).
        /// </summary>
        private static string SwapTokenForHandshake(string token)
        {
            if (string.IsNullOrEmpty(token) || token.Length != 32)
            {
                return token;
            }
            Span<byte> raw = stackalloc byte[16];
            for (int i = 0; i < 16; i++)
            {
                if (!byte.TryParse(token.AsSpan(i * 2, 2), System.Globalization.NumberStyles.HexNumber, null, out raw[i]))
                {
                    return token;
                }
            }
            uint a = BitConverter.ToUInt32(raw[..4]);
            uint b = BitConverter.ToUInt32(raw[4..8]);
            uint c = BitConverter.ToUInt32(raw[8..12]);
            uint d = BitConverter.ToUInt32(raw[12..16]);
            return string.Create(null, stackalloc char[64], $"{a:x8}{b:x8}{c:x8}{d:x8}");
        }

        /// <summary>
        /// Handles GetCharactersRequest: returns all characters in the requested world as raw protobuf blobs.
        /// </summary>
        /// <param name="request">The MessageWrapper containing the GetCharactersRequest payload.</param>
        /// <returns>A MessageWrapper with GetCharactersReply containing the character list.</returns>
        public MessageWrapper BuildGetCharacters(MessageWrapper request)
        {
            GetCharactersRequest? charactersRequest = GetCharactersRequest.Parser.ParseFrom(request.MessageData);
            GetCharactersReply reply = new GetCharactersReply();
            // The character-select screen preselects the FIRST roster entry; the roster is
            // ordered by LastPlayedMs (the most recently played leads; 0 = never, and the
            // stable LINQ order keeps the rest). The timestamp is written at WORLD ENTRY
            // (the game server's session establishment calls IEmulatorStore.MarkPlayed) -
            // round 36 replaced the Selections table with Characters.LastPlayedMs.
            // The played-order source = the FRESH store data: the game server stamps
            // LastPlayedMs out-of-band (at world entry), so the in-memory list would be
            // stale within this process run. The storeless mode falls back to the memory.
            Dictionary<string, ulong> playedMs = _store != null
                ? _store.GetAllCharacters().ToDictionary(c => c.CharacterId, c => c.LastPlayedMs)
                : new Dictionary<string, ulong>();
            lock (_charactersLock)
            {
                // ROUND 38 (the user's flip test verified): the character-select screen
                // preselects the LAST roster entry, so the roster is ASCENDING by
                // LastPlayedMs - the most recently played character lands LAST.
                foreach (StoredCharacter character in _characters
                             .Where(c => c.WorldId == charactersRequest.WorldId)
                             .OrderBy(c => playedMs.TryGetValue(c.CharacterId, out ulong ms) ? ms : c.LastPlayedMs))
                {
                    playedMs.TryGetValue(character.CharacterId, out ulong ms);
                    reply.CharactersRaw.Add(ByteString.CopyFrom(BuildCharacterProto(character, ms)));
                }
            }
            return MakeResponse(ProtocolStrings.GrpcXClient.GetCharactersReply, reply.ToByteArray(), request);
        }

        /// <summary>
        /// Handles CheckCharacterNameRequest: always returns Available=true for the emulator.
        /// </summary>
        /// <param name="request">The MessageWrapper containing the CheckCharacterNameRequest payload.</param>
        /// <returns>A MessageWrapper with CheckCharacterNameReply echoing the name and Available=true.</returns>
        public MessageWrapper BuildCheckCharacterName(MessageWrapper request)
        {
            CheckCharacterNameRequest? characterRequest = CheckCharacterNameRequest.Parser.ParseFrom(request.MessageData);
            CheckCharacterNameReply reply = new CheckCharacterNameReply
            {
                CharacterName = characterRequest.CharacterName,
                Available = true,
            };
            return MakeResponse(ProtocolStrings.GrpcXClient.CheckCharacterNameReply, reply.ToByteArray(), request);
        }

        /// <summary>
        /// Handles CreateCharacterRequest: generates a 32-byte random character ID, extracts archetype
        /// from CreateCharacterInfoRaw JSON, persists to in-memory list and store, then returns the reply.
        /// </summary>
        /// <param name="request">The MessageWrapper containing the CreateCharacterRequest payload.</param>
        /// <returns>A MessageWrapper with CreateCharacterReply containing the new character ID and info.</returns>
        public MessageWrapper BuildCreateCharacter(MessageWrapper request)
        {
            CreateCharacterRequest? characterRequest = CreateCharacterRequest.Parser.ParseFrom(request.MessageData);
            string charId = RandomHex(32);
            ulong timeStamp = (ulong)DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            
            StoredCharacter character = new StoredCharacter
            {
                CharacterId = charId,
                CharacterName = characterRequest.CharacterName,
                WorldId = characterRequest.WorldId,
                CreateInfoRaw = characterRequest.CreateCharacterInfoRaw.ToByteArray(),
                CreatedAtMs = timeStamp,
                LastPlayedMs = timeStamp,
                Level = 1,
            };

            // Extract class/race/gender from the CreateCharacterInfoRaw JSON to set the
            // archetype/race wire ids + the gender bit; the display names land on the
            // Archetypes/Races lookup rows (round 37).
            (string createClassName, string createRaceName) = ExtractCreateInfo(character);
            if (createClassName.Length != 0)
            {
                _store?.UpsertArchetype(character.ArchetypeId, createClassName);
            }
            if (createRaceName.Length != 0)
            {
                _store?.UpsertRace(character.RaceId, createRaceName);
            }

            lock (_charactersLock)
            {
                _characters.Add(character);
                SaveCharacters();
            }

            // Persist to the EF Core store if present.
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
            return MakeResponse(ProtocolStrings.GrpcXClient.CreateCharacterReply, reply.ToByteArray(), request);
        }

        /// <summary>
        /// Handles SelectCharacterRequest: echoes back the provided character ID.
        /// </summary>
        /// <param name="request">The MessageWrapper containing the SelectCharacterRequest payload.</param>
        /// <returns>A MessageWrapper with SelectCharacterReply echoing the character ID.</returns>
        public MessageWrapper BuildSelectCharacter(MessageWrapper request)
        {
            SelectCharacterRequest? characterRequest = SelectCharacterRequest.Parser.ParseFrom(request.MessageData);
            SelectCharacterReply reply = new SelectCharacterReply { CharacterId = characterRequest.CharacterId };
            return MakeResponse(ProtocolStrings.GrpcXClient.SelectCharacterReply, reply.ToByteArray(), request);
        }

        /// <summary>
        /// Handles CanDeleteCharacterRequest: always returns CanDelete=true for the emulator.
        /// </summary>
        /// <param name="request">The MessageWrapper containing the CanDeleteCharacterRequest payload.</param>
        /// <returns>A MessageWrapper with CanDeleteCharacterReply echoing the ID and CanDelete=true.</returns>
        public MessageWrapper BuildCanDeleteCharacter(MessageWrapper request)
        {
            CanDeleteCharacterRequest? characterRequest = CanDeleteCharacterRequest.Parser.ParseFrom(request.MessageData);
            CanDeleteCharacterReply reply = new CanDeleteCharacterReply
            {
                CharacterId = characterRequest.CharacterId,
                CanDelete = true,
            };
            return MakeResponse(ProtocolStrings.GrpcXClient.CanDeleteCharacterReply, reply.ToByteArray(), request);
        }

        /// <summary>
        /// Handles DeleteCharacterRequest: removes the character from in-memory list and store,
        /// then updates world character counts.
        /// </summary>
        /// <param name="request">The MessageWrapper containing the DeleteCharacterRequest payload.</param>
        /// <returns>A MessageWrapper with DeleteCharacterReply echoing the character ID.</returns>
        public MessageWrapper BuildDeleteCharacter(MessageWrapper request)
        {
            DeleteCharacterRequest? characterRequest = DeleteCharacterRequest.Parser.ParseFrom(request.MessageData);
            lock (_charactersLock)
            {
                _characters.RemoveAll(c => c.CharacterId == characterRequest.CharacterId);
                SaveCharacters();
            }

            // Remove from the EF Core store if present.
            _store?.DeleteCharacter(characterRequest.CharacterId);
            lock (_worldsLock)
            {
                foreach (WorldConfig config in _worlds.Where(w => w.WorldId == characterRequest.WorldId))
                {
                    config.CharacterCount = CountInWorld(characterRequest.WorldId);
                }
            }

            DeleteCharacterReply reply = new DeleteCharacterReply { CharacterId = characterRequest.CharacterId };
            return MakeResponse(ProtocolStrings.GrpcXClient.DeleteCharacterReply, reply.ToByteArray(), request);
        }

        /// <summary>
        /// Handles PlayRequest phase 1 (acknowledged): sets _currentPlayCharacterId and returns Acknowledged status.
        /// Mirrors C++ on_play() which sets current_play_character_id_ before the phase-1 reply.
        /// </summary>
        /// <param name="request">The MessageWrapper containing the PlayRequest payload.</param>
        /// <returns>A MessageWrapper with PlayReply containing Acknowledged status.</returns>
        public MessageWrapper BuildPlayReplyAcknowledged(MessageWrapper request)
        {
            PlayRequest? playRequest = PlayRequest.Parser.ParseFrom(request.MessageData);
            lock (_charactersLock) { _currentPlayCharacterId = playRequest.CharacterId; }
            return MakeResponse(ProtocolStrings.GrpcXClient.PlayReply, Array.Empty<byte>(), request, ProtocolStrings.GrpcFTag.FtagPlayCharacter, IcsStatusCode.Acknowledged);
        }

        /// <summary>
        /// Builds a PlayRequestStatusReport push with QueuePosition=0 (no queue in emulator mode).
        /// </summary>
        /// <returns>A MessageWrapper with PlayRequestStatusReport indicating zero queue position.</returns>
        public MessageWrapper BuildPlayStatusReport()
        {
            PlayRequestStatusReport requestStatusReport = new PlayRequestStatusReport { QueuePosition = 0 };
            return MakePush(ProtocolStrings.GrpcXClient.PlayRequestStatusReport, requestStatusReport.ToByteArray(), ProtocolStrings.GrpcFTag.FtagPlayCharacter);
        }

        /// <summary>
        /// Handles PlayRequest phase 3 (final): generates a 32-byte game connection token,
        /// records the selection in the store, and returns the connection string.
        /// </summary>
        /// <param name="request">The MessageWrapper containing the PlayRequest payload.</param>
        /// <returns>A MessageWrapper with PlayReply containing the connection token and string.</returns>
        public MessageWrapper BuildPlayReplyFinal(MessageWrapper request)
        {
            PlayRequest? playRequest = PlayRequest.Parser.ParseFrom(request.MessageData);
            string token = RandomHex(32);
        
            PlayReply reply = new PlayReply
            {
                GameConnectionToken = token,
                GameConnectionString = _gameAddress,
            };
        
            // Record the active selection in the persistent store for game server lookup.
            // The token -> character linkage for the game-server handshake (round 36: the
            // in-memory map replaced the Selections table; the Aoc.Server hosts both sides
            // in one process). Stored under the raw token AND its GuidToHex-swapped form -
            // the client carries the raw PlayReply token into StatelessConnect, whose
            // HandshakePacket byte-swaps it before the server sees it.
            RegisterPlayToken(token, playRequest.CharacterId);
            // THE LAST-PLAYED STAMP (round 38, the user's directive): the player has chosen
            // to enter the game world with this character - Characters.LastPlayedMs drives
            // the select-screen preselect ordering.
            _store?.MarkPlayed(playRequest.CharacterId);
            return MakeResponse(ProtocolStrings.GrpcXClient.PlayReply, reply.ToByteArray(), request, ProtocolStrings.GrpcFTag.FtagPlayCharacter);
        }

        /// <summary>
        /// Handles PlayEndRequest: returns an empty PlayEndReply.
        /// </summary>
        /// <param name="request">The MessageWrapper containing the PlayEndRequest payload.</param>
        /// <returns>A MessageWrapper with an empty PlayEndReply.</returns>
        public MessageWrapper BuildPlayEnd(MessageWrapper request)
        {
            PlayEndReply reply = new PlayEndReply();
            return MakeResponse(ProtocolStrings.GrpcXClient.PlayEndReply, reply.ToByteArray(), request);
        }

        /// <summary>
        /// Handles GetShopHandoffCodeRequest: returns a stub shop handoff code.
        /// </summary>
        /// <param name="request">The MessageWrapper containing the GetShopHandoffCodeRequest payload.</param>
        /// <returns>A MessageWrapper with GetShopHandoffCodeReply containing the stub code.</returns>
        public MessageWrapper BuildShopHandoff(MessageWrapper request)
        {
            GetShopHandoffCodeReply reply = new GetShopHandoffCodeReply { ShopHandoffCode = ProtocolStrings.GrpcXClient.StubShopHandoffCode };
            return MakeResponse(ProtocolStrings.GrpcXClient.GetShopHandoffCodeReply, reply.ToByteArray(), request);
        }

        /// <summary>
        /// Handles unhandled message types by echoing the type name back with an empty payload.
        /// </summary>
        /// <param name="request">The MessageWrapper containing the unrecognized message.</param>
        /// <returns>A MessageWrapper echoing the original type name.</returns>
        public MessageWrapper BuildEcho(MessageWrapper request) => MakeResponse(request.MessageTypeName, Array.Empty<byte>(), request);
        #endregion

        #region CharacterProtoBuilders
        /// <summary>
        /// Builds the CreateCharacterReply info blob: encodes gender, race ID, and level fields
        /// using the raw proto codec. Mirrors the C++ character creation reply format.
        /// </summary>
        /// <param name="character">The stored character to build the reply info for.</param>
        /// <returns>A byte array containing the raw protobuf-encoded character info.</returns>
        private static byte[] BuildCreateReplyInfo(StoredCharacter character)
        {
            List<byte> result = [];
        
            // Copy field 1 from CreateInfoRaw if present.
            if (character.CreateInfoRaw.Length != 0)
            {
                byte[]? bytes = RawProtoCodec.ExtractFieldRaw(character.CreateInfoRaw, 1);
                if (bytes != null)
                {
                    RawProtoCodec.EncodeBytes(result, 1, bytes);
                }
            }
        
            // Encode gender (1=Male, 2=Female), race ID, level 1, and unknown field 14.
            RawProtoCodec.EncodeUint64(result, 2, character.IsFemale ? 2u : 1u);
            RawProtoCodec.EncodeUint64(result, 6, ExtractRaceId(character));
            RawProtoCodec.EncodeUint64(result, 9, 1);
            RawProtoCodec.EncodeUint64(result, 14, 2);
        
            return result.ToArray();
        }

        /// <summary>
        /// r122d TEST KNOB (RESPONSE-ONLY, default null): when set, every GetCharacters
        /// character proto carries THIS archetype id in nested field 5 instead of the stored
        /// one. Run B2 (2026-12-09, mage): the game wire carried the mage emission (known=98 +
        /// mage bar) but the CLIENT class identity comes from this record - a Bard record with
        /// a mage wire = every class display said Bard and the client-side class filter kept no
        /// spells (generic core abilities only - General_Dodge ran). GameServerHost sets this
        /// from the AOC_ARCHETYPE_DRIVE + AOC_FORCE_CLASSKEY pair so the record and the wire
        /// agree. The STORE is never rewritten - user records stay honest; the override lives
        /// only in response building.
        /// </summary>
        public ulong? ResponseArchetypeOverride { get; private set; }

        /// <summary>r122e: the class NAME (canonical enum name) paired with the override id.
        /// B3 (2026-12-10) proved field 5 is NOT the client's class source: the genuine
        /// character identity carrier is the CREATION PAYLOAD the client itself authored -
        /// CreateInfoRaw = {1:{2:{1:"CustomizationDataKey", 2: JSON}}} with "class":"Bard"
        /// embedded in that JSON (verified against boonthug's genuine 5,542-byte blob). The
        /// response copy's embedded class text is patched to this name (payload rebuild is
        /// bottom-up so arbitrary lengths are correct); the store stays verbatim.</summary>
        private string? ResponseClassName;

        /// <summary>Case-insensitive classKey -> wire archetype id (17747 + the Archetypes
        /// enum) + the paired response class name. FALSE for unknown keys (NO silent Fighter
        /// fallback - unlike the creation path's ArchetypeNameToId).</summary>
        public bool TrySetResponseArchetype(string classKey, out ulong archetypeId)
        {
            if (Enum.TryParse(typeof(Archetypes), classKey, ignoreCase: true, out object? parsed) && parsed is Archetypes archetype)
            {
                archetypeId = GetArchetypeId(archetype);
                ResponseArchetypeOverride = archetypeId;
                ResponseClassName = archetype.ToString();   // canonical ("mage" -> "Mage")
                return true;
            }
            archetypeId = 0;
            return false;
        }

        /// <summary>Patch the embedded "class":"..." value inside the response's copy of the
        /// genuine creation payload. Returns null (caller keeps the original) unless a real
        /// change was made. Bottom-up rebuild: the JSON sits inside three LEN-delimited
        /// wrappers, so a different-length class name needs every enclosing length rewritten -
        /// in-place byte splicing would corrupt the framing.</summary>
        private static byte[]? PatchResponseCreationClass(byte[] field1Raw, string className)
        {
            byte[]? f2 = RawProtoCodec.ExtractFieldRaw(field1Raw, 2);
            if (f2 is null) { return null; }
            byte[]? keyRaw = RawProtoCodec.ExtractFieldRaw(f2, 1);
            byte[]? jsonRaw = RawProtoCodec.ExtractFieldRaw(f2, 2);
            if (keyRaw is null || jsonRaw is null) { return null; }

            string json = System.Text.Encoding.UTF8.GetString(jsonRaw);
            int k = json.IndexOf("\"class\"", StringComparison.Ordinal);
            if (k < 0) { return null; }
            int colon = json.IndexOf(':', k);
            int open = json.IndexOf('"', colon + 1);
            int close = json.IndexOf('"', open + 1);
            if (colon < 0 || open < 0 || close < 0) { return null; }
            if (json.Substring(open + 1, close - open - 1) == className) { return null; }   // already patched

            string patchedJson = string.Concat(json.AsSpan(0, open + 1), className, json.AsSpan(close));
            List<byte> inner = [];
            RawProtoCodec.EncodeBytes(inner, 1, keyRaw);
            RawProtoCodec.EncodeBytes(inner, 2, System.Text.Encoding.UTF8.GetBytes(patchedJson));
            List<byte> mid = [];
            RawProtoCodec.EncodeBytes(mid, 2, inner.ToArray());
            return mid.ToArray();
        }

        /// <summary>
        /// Builds the GetCharactersReply character proto blob: encodes level, ID, name, world,
        /// timestamps, and a nested field 100 with archetype/race info. Mirrors the C++ format.
        /// </summary>
        /// <param name="character">The stored character to build the proto for.</param>
        /// <returns>A byte array containing the raw protobuf-encoded character data.</returns>
        private byte[] BuildCharacterProto(StoredCharacter character, ulong playedMs)
        {
            List<byte> result = [];
        
            // Top-level fields: level, character ID, name, world, created/updated timestamps.
            RawProtoCodec.EncodeUint64(result, 2, character.Level);
            RawProtoCodec.EncodeString(result, 5, character.CharacterId);
            RawProtoCodec.EncodeString(result, 6, character.CharacterName);
            RawProtoCodec.EncodeString(result, 7, character.WorldId);
            RawProtoCodec.EncodeUint64(result, 10, character.CreatedAtMs);
            // Field 11 = the UPDATED timestamp: the last time the player entered the world
            // with this character (the client's select screen keys on it for the preselect).
            // Never-played characters carry their creation time. The playedMs param = the
            // FRESH store value (the in-memory copy is stale after an out-of-band MarkPlayed).
            ulong updatedMs = playedMs != 0 ? playedMs : character.LastPlayedMs;
            RawProtoCodec.EncodeUint64(result, 11, updatedMs != 0 ? updatedMs : character.CreatedAtMs);

            List<byte> bytes = [];
        
            // Copy field 1 from CreateInfoRaw if present. r122e: with a forced class the
            // embedded "class":"..." text in the creation payload is patched too - B3 proved
            // THAT (not field 5) is what the client renders + gates abilities on.
            if (character.CreateInfoRaw.Length != 0)
            {
                byte[]? raw = RawProtoCodec.ExtractFieldRaw(character.CreateInfoRaw, 1);
                if (raw != null && ResponseClassName is not null)
                {
                    raw = PatchResponseCreationClass(raw, ResponseClassName) ?? raw;
                }
                if (raw != null)
                {
                    RawProtoCodec.EncodeBytes(bytes, 1, raw);
                }
            }
        
            // Nested field 100: level, archetype, race ID, and other fields.
            RawProtoCodec.EncodeUint64(bytes, 2, character.Level);

            // r122d: the RESPONSE id (override wins; the store keeps the real value).
            ulong responseArchetype = ResponseArchetypeOverride ?? character.ArchetypeId;
            if (responseArchetype > 0)
            {
                RawProtoCodec.EncodeUint64(bytes, 5, responseArchetype);
            }
        
            RawProtoCodec.EncodeUint64(bytes, 6, ExtractRaceId(character));
            RawProtoCodec.EncodeUint64(bytes, 9, 1);
            RawProtoCodec.EncodeUint64(bytes, 12, 30);
            RawProtoCodec.EncodeUint64(bytes, 14, 2);
            RawProtoCodec.EncodeBytes(result, 100, bytes.ToArray());

            List<byte> list = [];
        
            // Nested field 101: character ID string.
            RawProtoCodec.EncodeString(list, 1, character.CharacterId);
            RawProtoCodec.EncodeBytes(result, 101, list.ToArray());

            return result.ToArray();
        }

        /// <summary>
        /// Extracts the race ID from CreateInfoRaw by decoding field 4 (wire type 0/varint).
        /// Returns 2 (default race) if CreateInfoRaw is empty or field 4 is not found.
        /// </summary>
        /// <param name="character">The stored character to extract the race ID from.</param>
        /// <returns>The 64-bit race ID value, or 2 as the default.</returns>
        private static ulong ExtractRaceId(StoredCharacter character)
        {
            if (character.CreateInfoRaw.Length == 0)
            {
                return 2;
            }

            // Decode raw proto fields and find field 4 (race ID).
            foreach (RawProtoCodec.Field field in RawProtoCodec.Decode(character.CreateInfoRaw))
            {
                if (field is { FieldNum: 4, WireType: 0 })
                {
                    return field.Varint;
                }
            }
        
            return 2;
        }

        /// <summary>
        /// Extracts class, race, and gender from the CreateInfoRaw JSON blob, then computes
        /// the archetype ID from the class name using ArchetypeNameToId and the race id from
        /// the create-info's field 4. Returns the display names for the Archetypes/Races
        /// lookup upserts (round 37: the names live on the lookup rows, not the character).
        /// </summary>
        /// <param name="character">The stored character to populate with extracted info.</param>
        private static (string ClassName, string RaceName) ExtractCreateInfo(StoredCharacter character)
        {
            string json = RawProtoCodec.ExtractCustomizationJson(character.CreateInfoRaw);

            if (json.Length == 0) { return (string.Empty, string.Empty); }

            // Parse the JSON presetGuid to extract class, race, and gender.
            string className = RawProtoCodec.ExtractJsonString(json, "class");
            string raceName = RawProtoCodec.ExtractJsonString(json, "race");
            character.IsFemale = RawProtoCodec.ExtractJsonString(json, "gender") == "Female";

            if (className.Length != 0)
            {
                character.ArchetypeId = ArchetypeNameToId(className);
            }
            character.RaceId = ExtractRaceId(character);
            return (className, raceName);
        }

        /// <summary>
        /// Maps a class name string to an archetype ID using the Archetypes enum.
        /// Falls back to Fighter (default) if the name doesn't match any enum value.
        /// </summary>
        /// <param name="name">The class name string (e.g., "Tank", "Mage").</param>
        /// <returns>The archetype ID (ArchetypeBase + enum value), or Fighter ID as fallback.</returns>
        private static ulong ArchetypeNameToId(string name) => Enum.TryParse(typeof(Archetypes), name, out object? archetype) ? GetArchetypeId((Archetypes) archetype) : GetArchetypeId(Archetypes.Fighter);

        /// <summary>
        /// Maps a WorldConfig to a WorldInfo protobuf message for inclusion in replies.
        /// </summary>
        /// <param name="config">The world configuration to convert.</param>
        /// <returns>A WorldInfo protobuf message with all fields populated.</returns>
        private static WorldInfo FillWorld(WorldConfig config) => new()
        {
            WorldId = config.WorldId,
            WorldDisplayName = config.WorldDisplayName,
            Available = config.Available,
            Fullness = config.Fullness,
            QueueJobCountHi = config.QueueJobCountHi,
            CharacterCount = config.CharacterCount,
        };

        /// <summary>
        /// Counts the number of characters in the given world from the in-memory list.
        /// </summary>
        /// <param name="worldId">The world ID to count characters for.</param>
        /// <returns>The number of characters belonging to the specified world.</returns>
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
        #endregion

        #region StoreMapping
        /// <summary>
        /// Converts an in-memory StoredCharacter to a persistent Aoc.Store.Character entity.
        /// Extracts customization JSON and raw profile bytes for storage.
        /// </summary>
        /// <param name="character">The in-memory stored character to convert.</param>
        /// <returns>A Character entity ready for EF Core persistence.</returns>
        private static Character ToCharacter(StoredCharacter character) => new()
        {
            CharacterId = character.CharacterId,
            Name = character.CharacterName,
            WorldId = character.WorldId,
            ArchetypeId = character.ArchetypeId,
            RaceId = character.RaceId,
            IsFemale = character.IsFemale,
            Level = character.Level,
            CreatedAtMs = character.CreatedAtMs,
            LastPlayedMs = character.LastPlayedMs,
            CustomizationJson = RawProtoCodec.ExtractCustomizationJson(character.CreateInfoRaw),
            RawProfileBytes = character.CreateInfoRaw,
        };

        /// <summary>
        /// Converts a persistent Aoc.Store.Character entity back to an in-memory StoredCharacter.
        /// Restores raw profile bytes and all extracted fields (class/race/gender/archetype).
        /// </summary>
        /// <param name="character">The persistent character entity to convert.</param>
        /// <returns>A StoredCharacter ready for in-memory use by read handlers.</returns>
        private static StoredCharacter ToStoredCharacter(Character character) => new()
        {
            CharacterId = character.CharacterId,
            CharacterName = character.Name,
            WorldId = character.WorldId,
            CreateInfoRaw = character.RawProfileBytes ?? Array.Empty<byte>(),
            CreatedAtMs = character.CreatedAtMs,
            LastPlayedMs = character.LastPlayedMs,
            ArchetypeId = character.ArchetypeId,
            RaceId = character.RaceId,
            IsFemale = character.IsFemale,
            Level = character.Level,
        };
        #endregion

        #region Persistence
        /// <summary>
        /// Saves all in-memory characters to a JSON file at _charactersPath. Each character is
        /// serialized as an object with character_id, name, world_id, create_info_hex, and metadata.
        /// Persistence failures are silently caught — the emulator must not crash on disk errors.
        /// </summary>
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
                        ["last_played_ms"] = character.LastPlayedMs,
                        ["archetype_id"] = character.ArchetypeId,
                        ["race_id"] = character.RaceId,
                        ["is_female"] = character.IsFemale,
                        ["level"] = character.Level,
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

        /// <summary>
        /// Loads characters from the JSON file at _charactersPath. Each JSON object is parsed into
        /// a StoredCharacter and added to the in-memory list. Corrupt files result in an empty roster.
        /// </summary>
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
                            CharacterId = element.GetProperty("character_id").GetString() ?? string.Empty,
                            CharacterName = element.GetProperty("character_name").GetString() ?? string.Empty,
                            WorldId = element.GetProperty("world_id").GetString() ?? string.Empty,
                            CreateInfoRaw = element.TryGetProperty("create_info_hex", out JsonElement h) ? Convert.FromHexString(h.GetString() ?? string.Empty) : Array.Empty<byte>(),
                            CreatedAtMs = element.TryGetProperty("created_at_ms", out JsonElement m) ? m.GetUInt64() : 0,
                            LastPlayedMs = element.TryGetProperty("last_played_ms", out JsonElement lp) ? lp.GetUInt64() : 0,
                            ArchetypeId = element.TryGetProperty("archetype_id", out JsonElement a) ? a.GetUInt64() : 0,
                            RaceId = element.TryGetProperty("race_id", out JsonElement r) ? r.GetUInt64() : 0,
                            IsFemale = element.TryGetProperty("is_female", out JsonElement gf) && gf.GetBoolean(),
                            Level = element.TryGetProperty("level", out JsonElement l) ? l.GetUInt32() : 1,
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
        #endregion
    }
}