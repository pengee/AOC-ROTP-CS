# r36: the XClientEmulator edits (the file-based pattern - the heredoc mangles long scripts)
import sys

p = r'src/Aoc.Services/XClient/XClientEmulator.cs'
s = open(p, encoding='utf-8').read()
ok = []

# 7a. the mappers
old = '''            GenderName = character.GenderName,
            CreatedAtMs = character.CreatedAtMs,
            CustomizationJson = RawProtoCodec.ExtractCustomizationJson(character.CreateInfoRaw),'''
new = '''            GenderName = character.GenderName,
            CreatedAtMs = character.CreatedAtMs,
            LastPlayedMs = character.LastPlayedMs,
            CustomizationJson = RawProtoCodec.ExtractCustomizationJson(character.CreateInfoRaw),'''
if old in s:
    s = s.replace(old, new); ok.append('7a1 ToCharacter')
old = '''            CreateInfoRaw = character.RawProfileBytes ?? Array.Empty<byte>(),
            CreatedAtMs = character.CreatedAtMs,'''
new = '''            CreateInfoRaw = character.RawProfileBytes ?? Array.Empty<byte>(),
            CreatedAtMs = character.CreatedAtMs,
            LastPlayedMs = character.LastPlayedMs,'''
if old in s:
    s = s.replace(old, new); ok.append('7a2 ToStoredCharacter')

# 7b. the JSON save/load
old = '''                        ["created_at_ms"] = character.CreatedAtMs,'''
new = '''                        ["created_at_ms"] = character.CreatedAtMs,
                        ["last_played_ms"] = character.LastPlayedMs,'''
if old in s:
    s = s.replace(old, new); ok.append('7b1 save')
old = '''                            CreatedAtMs = element.TryGetProperty("created_at_ms", out JsonElement m) ? m.GetUInt64() : 0,'''
new = '''                            CreatedAtMs = element.TryGetProperty("created_at_ms", out JsonElement m) ? m.GetUInt64() : 0,
                            LastPlayedMs = element.TryGetProperty("last_played_ms", out JsonElement lp) ? lp.GetUInt64() : 0,'''
if old in s:
    s = s.replace(old, new); ok.append('7b2 load')

# 7c. the roster order
old = '''            GetCharactersReply reply = new GetCharactersReply();
            // The character-select screen preselects the FIRST roster entry, so the
            // last-selected character leads when present. The source of truth = the store's
            // Selections table (AddSelection at Play phase 3, SQLite); the in-memory
            // _currentPlayCharacterId covers the storeless mode. OrderByDescending on a
            // bool is stable in LINQ, so the rest keep their store order.
            string? lastSelected = _store?.GetLatestSelection()?.CharacterId;
            lock (_charactersLock)
            {
                string preselect = lastSelected ?? _currentPlayCharacterId;
                foreach (StoredCharacter character in _characters
                             .Where(c => c.WorldId == charactersRequest.WorldId)
                             .OrderByDescending(c => c.CharacterId == preselect))
                {
                    reply.CharactersRaw.Add(ByteString.CopyFrom(BuildCharacterProto(character)));
                }
            }'''
new = '''            GetCharactersReply reply = new GetCharactersReply();
            // The character-select screen preselects the FIRST roster entry; the roster is
            // ordered by LastPlayedMs (the most recently played leads; 0 = never, and the
            // stable LINQ order keeps the rest). The timestamp is written at WORLD ENTRY
            // (the game server's session establishment calls IEmulatorStore.MarkPlayed) -
            // round 36 replaced the Selections table with Characters.LastPlayedMs.
            lock (_charactersLock)
            {
                foreach (StoredCharacter character in _characters
                             .Where(c => c.WorldId == charactersRequest.WorldId)
                             .OrderByDescending(c => c.LastPlayedMs))
                {
                    reply.CharactersRaw.Add(ByteString.CopyFrom(BuildCharacterProto(character)));
                }
            }'''
if old in s:
    s = s.replace(old, new); ok.append('7c order')

# 7d. the proto field 11
old = '''            RawProtoCodec.EncodeUint64(result, 10, character.CreatedAtMs);
            RawProtoCodec.EncodeUint64(result, 11, character.CreatedAtMs);'''
new = '''            RawProtoCodec.EncodeUint64(result, 10, character.CreatedAtMs);
            // Field 11 = the UPDATED timestamp: the last time the player entered the world
            // with this character (the client's select screen keys on it for the preselect).
            // Never-played characters carry their creation time.
            RawProtoCodec.EncodeUint64(result, 11, character.LastPlayedMs != 0 ? character.LastPlayedMs : character.CreatedAtMs);'''
if old in s:
    s = s.replace(old, new); ok.append('7d field11')

# 7e. the Play flow
old = '''            _store?.AddSelection(playRequest.CharacterId, token);'''
new = '''            // The token -> character linkage for the game-server handshake (round 36: the
            // in-memory map replaced the Selections table; the Aoc.Server hosts both sides
            // in one process). Stored under the raw token AND its GuidToHex-swapped form -
            // the client carries the raw PlayReply token into StatelessConnect, whose
            // HandshakePacket byte-swaps it before the server sees it.
            string swapped = SwapTokenForHandshake(token);
            _tokenCharacters[token] = playRequest.CharacterId;
            _tokenCharacters[swapped] = playRequest.CharacterId;'''
if old in s:
    s = s.replace(old, new); ok.append('7e play')

# 7f. the map field
old = '''        private readonly IEmulatorStore? _store;'''
new = '''        private readonly IEmulatorStore? _store;

        // The Play-token -> characterId map for the game-server handshake (round 36). The
        // Aoc.Server process hosts both the XClient gRPC (which issues the tokens) and the
        // UDP game server (which consumes them), so an in-memory map replaces the retired
        // Selections table. Keys = the raw token AND its handshake-swapped form.
        private readonly ConcurrentDictionary<string, string> _tokenCharacters = new();'''
if old in s:
    s = s.replace(old, new, 1); ok.append('7f field')

# 7g. the accessor + the swap helper
old = '''        /// <summary>
        /// Handles GetCharactersRequest: returns all characters in the requested world as raw protobuf blobs.
        /// </summary>'''
new = '''        /// <summary>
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
        /// </summary>'''
if old in s:
    s = s.replace(old, new, 1); ok.append('7g accessor')

open(p, 'w', encoding='utf-8', newline='\n').write(s)
print('applied:', ok)
missing = [x for x in ['7a1 ToCharacter', '7a2 ToStoredCharacter', '7b1 save', '7b2 load', '7c order', '7d field11', '7e play', '7f field', '7g accessor'] if x not in ok]
if missing:
    print('MISSING (the anchors not found):', missing)
    sys.exit(1)
# the ConcurrentDictionary using check
if 'using System.Collections.Concurrent;' not in s:
    s = s.replace('using System.Text.Json;', 'using System.Collections.Concurrent;\nusing System.Text.Json;', 1)
    if 'using System.Collections.Concurrent;' not in s:
        # prepend at the first using
        i = s.index('using ')
        s = s[:i] + 'using System.Collections.Concurrent;\n' + s[i:]
    open(p, 'w', encoding='utf-8', newline='\n').write(s)
    print('added the ConcurrentDictionary using')
