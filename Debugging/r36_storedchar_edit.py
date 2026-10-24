# r36: the StoredCharacter field (the heredoc casualty)
p = r'src/Aoc.Services/XClient/StoredCharacter.cs'
s = open(p, encoding='utf-8').read()
old = '''        // Creation timestamp in Unix milliseconds.
        public ulong CreatedAtMs;
'''
new = '''        // Creation timestamp in Unix milliseconds.
        public ulong CreatedAtMs;

        // Last time the player entered the world with this character (Unix ms; 0 = never).
        // Drives the character-select preselect ordering (round 36).
        public ulong LastPlayedMs;
'''
assert old in s, 'anchor missing'
s = s.replace(old, new)
open(p, 'w', encoding='utf-8', newline='\n').write(s)
print('StoredCharacter +LastPlayedMs OK')
