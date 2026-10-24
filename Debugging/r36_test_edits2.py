# r36: the RegisterPlayToken seam + the SpawnNameResolution + the PlayFlow test rewrites
import sys

ok = []

# 1. the XClientEmulator: RegisterPlayToken (the public seam the Play + the tests use)
p = r'src/Aoc.Services/XClient/XClientEmulator.cs'
s = open(p, encoding='utf-8').read()
old = '''            string swapped = SwapTokenForHandshake(token);
            _tokenCharacters[token] = playRequest.CharacterId;
            _tokenCharacters[swapped] = playRequest.CharacterId;'''
new = '''            RegisterPlayToken(token, playRequest.CharacterId);'''
if old in s:
    s = s.replace(old, new); ok.append('1 play')

old = '''        /// <summary>
        /// Resolves the character a Play token belongs to (the game-server handshake path).'''
new = '''        /// <summary>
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
        /// Resolves the character a Play token belongs to (the game-server handshake path).'''
if old in s:
    s = s.replace(old, new, 1); ok.append('1 seam')
open(p, 'w', encoding='utf-8', newline='\n').write(s)

# 2. SpawnNameResolutionTests: the three rewrites + the warning text
p = r'src/Aoc.GameServer.Tests/SpawnNameResolutionTests.cs'
s = open(p, encoding='utf-8').read()

old = '''            token = "tok-xyz";
            store.AddSelection("cid-1", token);
            return store;'''
new = '''            token = "tok-xyz";
            // Round 36: the resolution = the latest-played character (the timestamp the
            // game server stamps at world entry); the token map lives on the XClientEmulator.
            store.MarkPlayed("cid-1");
            return store;'''
if old in s:
    s = s.replace(old, new); ok.append('2 seeded')

old = '''                string tokenAlice = "00112233445566778899aabbccddeeff";
                string tokenBob = "ffeeddccbbaa99887766554433221100";
                // Wire form = the byte-swapped token the client carries into the handshake.
                string wireAlice = Ue5Primitives.GuidToHex(Convert.FromHexString(tokenAlice));

                // cid-2 added last -> it is the "latest" selection.
                store.AddSelection("cid-1", tokenAlice);
                store.AddSelection("cid-2", tokenBob);

                Net.GameServer server = new Net.GameServer(new GameServerConfig { BindIp = "127.0.0.1", Port = 0 });
                NativeConnectSequencer sequencer = new NativeConnectSequencer(server, new NetGuidAllocator(), new UdpGameTransport(server), store);'''
new = '''                string tokenAlice = "00112233445566778899aabbccddeeff";
                // Wire form = the byte-swapped token the client carries into the handshake.
                string wireAlice = Ue5Primitives.GuidToHex(Convert.FromHexString(tokenAlice));

                // Round 36: the token -> character linkage = the XClientEmulator's in-memory
                // map (the Selections table retired); the map keys include the swapped form.
                XClientEmulator emu = new XClientEmulator(charactersPath: null, store: store);
                emu.RegisterPlayToken(tokenAlice, "cid-1");

                Net.GameServer server = new Net.GameServer(new GameServerConfig { BindIp = "127.0.0.1", Port = 0 });
                NativeConnectSequencer sequencer = new NativeConnectSequencer(server, new NetGuidAllocator(), new UdpGameTransport(server), store, emu);'''
if old in s:
    s = s.replace(old, new); ok.append('2 wire')

old = '''                store.UpsertCharacter(new Character { CharacterId = "cid-1", Name = "Alice", WorldId = "aoc-emu-uswest0-local" });
                store.UpsertCharacter(new Character { CharacterId = "cid-2", Name = "Bob", WorldId = "aoc-emu-uswest0-local" });
                store.AddSelection("cid-1", "00112233445566778899aabbccddeeff");
                store.AddSelection("cid-2", "ffeeddccbbaa99887766554433221100");

                Net.GameServer server = new Net.GameServer(new GameServerConfig { BindIp = "127.0.0.1", Port = 0 });
                NativeConnectSequencer sequencer = new NativeConnectSequencer(server, new NetGuidAllocator(), new UdpGameTransport(server), store);'''
new = '''                store.UpsertCharacter(new Character { CharacterId = "cid-1", Name = "Alice", WorldId = "aoc-emu-uswest0-local" });
                store.UpsertCharacter(new Character { CharacterId = "cid-2", Name = "Bob", WorldId = "aoc-emu-uswest0-local" });
                // Round 36: the fallback = the latest-played character.
                store.MarkPlayed("cid-2");

                Net.GameServer server = new Net.GameServer(new GameServerConfig { BindIp = "127.0.0.1", Port = 0 });
                NativeConnectSequencer sequencer = new NativeConnectSequencer(server, new NetGuidAllocator(), new UdpGameTransport(server), store);'''
if old in s:
    s = s.replace(old, new); ok.append('2 fallback')

old = '''                Assert.Contains("falling back to latest selection", captured.ToString());'''
new = '''                Assert.Contains("falling back to the latest-played character", captured.ToString());'''
if old in s:
    s = s.replace(old, new); ok.append('2 warning-text')
open(p, 'w', encoding='utf-8', newline='\n').write(s)

# 3. XClientEmulatorTests: the PlayFlow test -> the LastPlayed model
p = r'src/Aoc.Services.Tests/XClientEmulatorTests.cs'
s = open(p, encoding='utf-8').read()
start = s.index('''    /// <summary>
    /// The last-selected-character feature: the selection persists in the SQLite store''')
end = s.index('            try { Directory.Delete(dir, recursive: true); } catch { /* best effort */ }', start)
end = s.index('}\n    }', end) + len('}\n    }')
new_test = '''    /// <summary>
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

            // Neither character has entered the world yet: the roster keeps the creation
            // order (both LastPlayedMs = 0, the stable LINQ order).
            GetCharactersReply roster = GetCharactersReply.Parser.ParseFrom(
                emulator.BuildGetCharacters(Request(ProtocolStrings.GrpcXClient.GetCharactersRequest,
                    new GetCharactersRequest { WorldId = world })).MessageData);
            Assert.True(BlobCarriesName(roster.CharactersRaw[0], "Hero"), "with no plays the roster keeps the creation order");

            // Tanky enters the world (MarkPlayed = the world-entry stamp) -> the roster
            // leads with Tanky.
            store.MarkPlayed(tankId);
            roster = GetCharactersReply.Parser.ParseFrom(
                emulator.BuildGetCharacters(Request(ProtocolStrings.GrpcXClient.GetCharactersRequest,
                    new GetCharactersRequest { WorldId = world })).MessageData);
            Assert.True(BlobCarriesName(roster.CharactersRaw[0], "Tanky"), "the first roster entry should be Tanky after its world entry");

            // Hero enters the world -> the roster flips.
            store.MarkPlayed(heroId);
            roster = GetCharactersReply.Parser.ParseFrom(
                emulator.BuildGetCharacters(Request(ProtocolStrings.GrpcXClient.GetCharactersRequest,
                    new GetCharactersRequest { WorldId = world })).MessageData);
            Assert.True(BlobCarriesName(roster.CharactersRaw[0], "Hero"), "the first roster entry should be Hero after its world entry");

            // The character blob's updated-timestamp field (field 11) = the last-played time.
            Assert.True(store.GetCharacter(heroId)!.LastPlayedMs > 0);

            // The restart: a fresh store + emulator on the SAME database keeps the order.
            CharacterStore reopenedStore = new CharacterStore($"Data Source={dbFile}");
            XClientEmulator restarted = new(charactersPath: null, store: reopenedStore);
            roster = GetCharactersReply.Parser.ParseFrom(
                restarted.BuildGetCharacters(Request(ProtocolStrings.GrpcXClient.GetCharactersRequest,
                    new GetCharactersRequest { WorldId = world })).MessageData);
            Assert.True(BlobCarriesName(roster.CharactersRaw[0], "Hero"), "the restarted emulator keeps the Hero preselect");
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* best effort */ }
        }
    }'''
s = s[:start] + new_test + s[end:]
ok.append('3 playflow')
open(p, 'w', encoding='utf-8', newline='\n').write(s)

print('applied:', ok)
missing = [x for x in ['1 play', '1 seam', '2 seeded', '2 wire', '2 fallback', '2 warning-text', '3 playflow'] if x not in ok]
if missing:
    print('MISSING:', missing)
    sys.exit(1)
