# r141: identify row0's key candidate 0x5429E883AD1D(0000) - name it via the rebuilt sec161
# index + dump the bytes around sec289 start for a cleaner key read.
import struct, re, json, os

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
OUT = r'D:/DEV/AOC/AOC-ROTP-CS/Debugging/output/dbc'
data = open(P, 'rb').read()
names = json.load(open(os.path.join(OUT, 'r141_sec161_guid_names.json')))
for v in (0x5429E883AD1D, 0x5429E883AD1D0000, 0x5429E883AD1D0011):
    print(hex(v), '->', names.get(str(v)))
# binary find + context
for v in (0x5429E883AD1D0000,):
    pat = struct.pack('<Q', v)
    hits = [m.start() for m in re.finditer(re.escape(pat), data)]
    print('hits', [hex(h) for h in hits[:20]])
# also 48-bit search of the 6-byte key 1D AD 83 E8 29 54 (row0 key raw)
pat = bytes.fromhex('1dad83e82954')
hits = [m.start() for m in re.finditer(re.escape(pat), data)]
print('6B key hits:', [hex(h) for h in hits[:30]])
# what precedes each 6-byte-key occurrence classified: find where followed by 00*10 (row-key shape)
for h in hits:
    if data[h+6:h+8] == b'\x00\x00' and data[h-2:h] == b'\x00\x00':
        print('  row-key-shaped at', hex(h), 'before:', data[h-24:h].hex(' '), 'after:', data[h+6:h+30].hex(' '))
