# r36: the three failure fixes
import sys

ok = []

# a. GetLatestPlayedCharacter: the ulong compare = not translatable by the SQLite EF
# provider - filter/order in memory (the roster = a handful of rows).
p = r'src/Aoc.Store/CharacterStore.cs'
s = open(p, encoding='utf-8').read()
old = '''            using EmulatorDbContext context = Open();
            return context.Characters.AsNoTracking()
                .Where(c => c.LastPlayedMs > 0)
                .OrderByDescending(c => c.LastPlayedMs)
                .ThenByDescending(c => c.Id)
                .FirstOrDefault();'''
new = '''            using EmulatorDbContext context = Open();
            // The ulong comparison is not translatable by the SQLite EF provider - the
            // roster is a handful of rows, so filter/order in memory.
            return context.Characters.AsNoTracking().AsEnumerable()
                .Where(c => c.LastPlayedMs > 0)
                .OrderByDescending(c => c.LastPlayedMs)
                .ThenByDescending(c => c.Id)
                .FirstOrDefault();'''
if old in s:
    s = s.replace(old, new); ok.append('a store-query')
open(p, 'w', encoding='utf-8', newline='\n').write(s)

# b. BuildGetCharacters: the played-order + the field-11 from the FRESH store data
# (the game server's MarkPlayed bypasses the emulator's in-memory list).
p = r'src/Aoc.Services/XClient/XClientEmulator.cs'
s = open(p, encoding='utf-8').read()
old = '''            lock (_charactersLock)
            {
                foreach (StoredCharacter character in _characters
                             .Where(c => c.WorldId == charactersRequest.WorldId)
                             .OrderByDescending(c => c.LastPlayedMs))
                {
                    reply.CharactersRaw.Add(ByteString.CopyFrom(BuildCharacterProto(character)));
                }
            }'''
new = '''            // The played-order source = the FRESH store data: the game server stamps
            // LastPlayedMs out-of-band (at world entry), so the in-memory list would be
            // stale within this process run. The storeless mode falls back to the memory.
            Dictionary<string, ulong> playedMs = _store != null
                ? _store.GetAllCharacters().ToDictionary(c => c.CharacterId, c => c.LastPlayedMs)
                : new Dictionary<string, ulong>();
            lock (_charactersLock)
            {
                foreach (StoredCharacter character in _characters
                             .Where(c => c.WorldId == charactersRequest.WorldId)
                             .OrderByDescending(c => playedMs.TryGetValue(c.CharacterId, out ulong ms) ? ms : c.LastPlayedMs))
                {
                    playedMs.TryGetValue(character.CharacterId, out ulong ms);
                    reply.CharactersRaw.Add(ByteString.CopyFrom(BuildCharacterProto(character, ms)));
                }
            }'''
if old in s:
    s = s.replace(old, new); ok.append('b fresh-order')

old = '''        private static byte[] BuildCharacterProto(StoredCharacter character)
        {'''
new = '''        private static byte[] BuildCharacterProto(StoredCharacter character, ulong playedMs)
        {'''
if old in s:
    s = s.replace(old, new); ok.append('b proto-sig')

old = '''            // Field 11 = the UPDATED timestamp: the last time the player entered the world
            // with this character (the client's select screen keys on it for the preselect).
            // Never-played characters carry their creation time.
            RawProtoCodec.EncodeUint64(result, 11, character.LastPlayedMs != 0 ? character.LastPlayedMs : character.CreatedAtMs);'''
new = '''            // Field 11 = the UPDATED timestamp: the last time the player entered the world
            // with this character (the client's select screen keys on it for the preselect).
            // Never-played characters carry their creation time. The playedMs param = the
            // FRESH store value (the in-memory copy is stale after an out-of-band MarkPlayed).
            ulong updatedMs = playedMs != 0 ? playedMs : character.LastPlayedMs;
            RawProtoCodec.EncodeUint64(result, 11, updatedMs != 0 ? updatedMs : character.CreatedAtMs);'''
if old in s:
    s = s.replace(old, new); ok.append('b proto-field11')
open(p, 'w', encoding='utf-8', newline='\n').write(s)

# c. the LauncherEmulatorTests: the expected args = the intentional -ExecCmds default
p = r'src/Aoc.Services.Tests/LauncherEmulatorTests.cs'
s = open(p, encoding='utf-8').read()
old = '''            Assert.Equal("127.0.0.1:7777 -LauncherTetherPort=19021", reply.Infos.Arguments);'''
new = '''            // The default Arguments now carry the -ExecCmds feature block (the watermark
            // delivery, the LauncherFeatures.GetFeatureLaunchCommand default).
            Assert.Equal("127.0.0.1:7777 -ExecCmds=\\"Feature.Watermark 0\\" -LauncherTetherPort=19021", reply.Infos.Arguments);'''
if old in s:
    s = s.replace(old, new); ok.append('c launcher-test')
open(p, 'w', encoding='utf-8', newline='\n').write(s)

print('applied:', ok)
missing = [x for x in ['a store-query', 'b fresh-order', 'b proto-sig', 'b proto-field11', 'c launcher-test'] if x not in ok]
if missing:
    print('MISSING:', missing)
    sys.exit(1)
