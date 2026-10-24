# r36: the sequencer + the host + the Program.cs wiring for the LastPlayed model
import sys

# 8a. the sequencer: the ctor + the resolution rewrite
p = r'src/Aoc.GameServer/Net/NativeConnectSequencer.cs'
s = open(p, encoding='utf-8').read()
ok = []

old = '''    public NativeConnectSequencer(GameServer server, NetGuidAllocator alloc, UdpGameTransport transport, IEmulatorStore? store = null)
    {
        _server = server;
        _alloc = alloc;
        _transport = transport;
        _store = store;
    }'''
new = '''    public NativeConnectSequencer(GameServer server, NetGuidAllocator alloc, UdpGameTransport transport,
        IEmulatorStore? store = null, XClientEmulator? xclient = null)
    {
        _server = server;
        _alloc = alloc;
        _transport = transport;
        _store = store;
        _xclient = xclient;
    }'''
if old in s:
    s = s.replace(old, new); ok.append('8a ctor')

# the _xclient field (next to _store)
import re
m = re.search(r'( *private readonly IEmulatorStore\? _store;)', s)
if m:
    s = s.replace(m.group(1), m.group(1) + '\n    private readonly XClientEmulator? _xclient;', 1)
    ok.append('8a field')

# the resolution rewrite
old = '''        Selection? selection = null;
        bool byToken = false;

        if (!string.IsNullOrEmpty(session.Token))
        {
            selection = _store.GetSelectionByToken(session.Token);
            byToken = selection != null;
        }

        if (selection == null)
        {
            Selection? latest = _store.GetLatestSelection();
            if (latest != null)
            {
                Console.Error.WriteLine($"[Sequencer] >> ResolveSelectedCharacter: token='{session.Token}' did NOT match any selection; falling back to latest selection (charId={latest.CharacterId})");
            }

            selection = latest;
        }

        if (selection == null)
        {
            Console.Error.WriteLine("[Sequencer] >> ResolveSelectedCharacter: no selection at all; defaulting to StevenSharif");
            return null;
        }

        Character? character = _store.GetCharacter(selection.CharacterId);
        Console.Error.WriteLine($"[Sequencer] >> ResolveSelectedCharacter: token='{session.Token}' byToken={byToken} charId={selection.CharacterId} -> name={character?.Name ?? "<null>"}");
        return character;'''
new = '''        Character? character = null;
        bool byToken = false;

        // Round 36: the token -> character linkage = the XClientEmulator's in-memory Play
        // map (the Selections table retired). The fallback = the latest-played character
        // (Characters.LastPlayedMs).
        if (_xclient != null && !string.IsNullOrEmpty(session.Token)
            && _xclient.TryGetCharacterIdByToken(session.Token, out string? tokenCharId))
        {
            character = _store.GetCharacter(tokenCharId);
            byToken = character != null;
        }

        if (character == null)
        {
            Character? latest = _store.GetLatestPlayedCharacter();
            if (latest != null)
            {
                Console.Error.WriteLine($"[Sequencer] >> ResolveSelectedCharacter: token='{session.Token}' did not resolve via the Play-token map; falling back to the latest-played character (name={latest.Name})");
            }
            character = latest;
        }

        if (character == null)
        {
            Console.Error.WriteLine("[Sequencer] >> ResolveSelectedCharacter: no played character at all; defaulting to StevenSharif");
            return null;
        }

        // THE WORLD-ENTRY TIMESTAMP (round 36): the character is entering the world now -
        // Characters.LastPlayedMs drives the character-select preselect ordering.
        _store.MarkPlayed(character.CharacterId);
        Console.Error.WriteLine($"[Sequencer] >> ResolveSelectedCharacter: token='{session.Token}' byToken={byToken} charId={character.CharacterId} -> name={character.Name} (LastPlayedMs updated)");
        return character;'''
if old in s:
    s = s.replace(old, new); ok.append('8a resolve')

# the XClientEmulator using (Aoc.Services.XClient)
if 'using Aoc.Services.XClient;' not in s:
    i = s.index('using ')
    # insert after the last existing using line
    lines = s.split('\n')
    last_using = max(i for i, l in enumerate(lines) if l.startswith('using '))
    lines.insert(last_using + 1, 'using Aoc.Services.XClient;')
    s = '\n'.join(lines)
    ok.append('8a using')

open(p, 'w', encoding='utf-8', newline='\n').write(s)

# 8b. GameServerHost: the ctor param + the pass
p = r'src/Aoc.GameServer/GameServerHost.cs'
s = open(p, encoding='utf-8').read()
old = '''        public GameServerHost(GameServerConfig? config = null, IEmulatorStore? store = null)'''
new = '''        public GameServerHost(GameServerConfig? config = null, IEmulatorStore? store = null, XClientEmulator? xclient = null)'''
if old in s:
    s = s.replace(old, new); ok.append('8b host-ctor')
old = '''            _sequencer = new NativeConnectSequencer(server, _alloc, _transport, store);'''
new = '''            _sequencer = new NativeConnectSequencer(server, _alloc, _transport, store, xclient);'''
if old in s:
    s = s.replace(old, new); ok.append('8b host-pass')
if 'using Aoc.Services.XClient;' not in s:
    lines = s.split('\n')
    last_using = max(i for i, l in enumerate(lines) if l.startswith('using '))
    lines.insert(last_using + 1, 'using Aoc.Services.XClient;')
    s = '\n'.join(lines)
    ok.append('8b using')
open(p, 'w', encoding='utf-8', newline='\n').write(s)

# 8c. Program.cs: the explicit emulator instance + the host call
p = r'src/Aoc.Server/Program.cs'
s = open(p, encoding='utf-8').read()
old = '''builder.Services.AddSingleton(sp => new XClientEmulator("data/characters.json", sp.GetRequiredService<IEmulatorStore>()));'''
new = '''XClientEmulator xclientEmulator = new XClientEmulator("data/characters.json", store);
builder.Services.AddSingleton(xclientEmulator);'''
if old in s:
    s = s.replace(old, new); ok.append('8c di')
old = '''GameServerHost gameServerHost = new GameServerHost(null, store);'''
new = '''GameServerHost gameServerHost = new GameServerHost(null, store, xclientEmulator);'''
if old in s:
    s = s.replace(old, new); ok.append('8c host')
open(p, 'w', encoding='utf-8', newline='\n').write(s)

print('applied:', ok)
missing = [x for x in ['8a ctor', '8a field', '8a resolve', '8a using', '8b host-ctor', '8b host-pass', '8b using', '8c di', '8c host'] if x not in ok]
if missing:
    print('MISSING:', missing)
    sys.exit(1)
