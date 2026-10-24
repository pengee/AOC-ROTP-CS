# r38: the client preselects the LAST roster entry (the user's flip test verified H2) -
# the order flips to ascending by LastPlayedMs; the stamp moves to the PlayRequest receipt.
import sys

ok = []

# 1. the roster order: descending -> ASCENDING (the most-recently-played = LAST = the preselect)
p = r'src/Aoc.Services/XClient/XClientEmulator.cs'
s = open(p, encoding='utf-8').read()
old = '''                foreach (StoredCharacter character in _characters
                             .Where(c => c.WorldId == charactersRequest.WorldId)
                             .OrderByDescending(c => playedMs.TryGetValue(c.CharacterId, out ulong ms) ? ms : c.LastPlayedMs))'''
new = '''                // ROUND 38 (the user's flip test verified): the character-select screen
                // preselects the LAST roster entry, so the roster is ASCENDING by
                // LastPlayedMs - the most recently played character lands LAST.
                foreach (StoredCharacter character in _characters
                             .Where(c => c.WorldId == charactersRequest.WorldId)
                             .OrderBy(c => playedMs.TryGetValue(c.CharacterId, out ulong ms) ? ms : c.LastPlayedMs))'''
if old in s:
    s = s.replace(old, new); ok.append('1 order-asc')

# 2. the stamp at the PlayRequest receipt (where the token registers)
old = '''            RegisterPlayToken(token, playRequest.CharacterId);'''
new = '''            RegisterPlayToken(token, playRequest.CharacterId);
            // THE LAST-PLAYED STAMP (round 38, the user's directive): the player has chosen
            // to enter the game world with this character - Characters.LastPlayedMs drives
            // the select-screen preselect ordering.
            _store?.MarkPlayed(playRequest.CharacterId);'''
if old in s:
    s = s.replace(old, new); ok.append('2 play-stamp')
open(p, 'w', encoding='utf-8', newline='\n').write(s)

# 3. the sequencer: the resolve no longer stamps (the Play owns the timestamp now)
p = r'src/Aoc.GameServer/Net/NativeConnectSequencer.cs'
s = open(p, encoding='utf-8').read()
old = '''        // THE WORLD-ENTRY TIMESTAMP (round 36): the character is entering the world now -
        // Characters.LastPlayedMs drives the character-select preselect ordering.
        _store.MarkPlayed(character.CharacterId);
        Console.Error.WriteLine($"[Sequencer] >> ResolveSelectedCharacter: token='{session.Token}' byToken={byToken} charId={character.CharacterId} -> name={character.Name} (LastPlayedMs updated)");'''
new = '''        // Round 38: the LastPlayedMs stamp happens at the PlayRequest receipt (the
        // XClient's Play flow), NOT here - the resolver only reads.
        Console.Error.WriteLine($"[Sequencer] >> ResolveSelectedCharacter: token='{session.Token}' byToken={byToken} charId={character.CharacterId} -> name={character.Name}");'''
if old in s:
    s = s.replace(old, new); ok.append('3 resolve-destamp')
open(p, 'w', encoding='utf-8', newline='\n').write(s)

# 4. the PlayFlow test: the Play stamps -> the roster's LAST = the played character
p = r'src/Aoc.Services.Tests/XClientEmulatorTests.cs'
s = open(p, encoding='utf-8').read()
old = '''            // Neither character has entered the world yet: the roster keeps the creation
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
            Assert.True(store.GetCharacter(heroId)!.LastPlayedMs > 0);'''
new = '''            // The Play stamps LastPlayedMs (round 38: at the PlayRequest receipt) - the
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
            Assert.True(store.GetCharacter(heroId)!.LastPlayedMs > 0);'''
if old in s:
    s = s.replace(old, new); ok.append('4 playflow-test')
open(p, 'w', encoding='utf-8', newline='\n').write(s)

print('applied:', ok)
missing = [x for x in ['1 order-asc', '2 play-stamp', '3 resolve-destamp', '4 playflow-test'] if x not in ok]
if missing:
    print('MISSING:', missing)
    sys.exit(1)
