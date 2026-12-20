# r141: (1) raw-dump the R2 row header (its gap is 40B, not 44B - re-confirm key ...5678),
# (2) sec161-name the two curated caster ids (Rusty Scepter / Musty Spellbook),
# (3) check whether the 0x11-prefixed header shape (R0) also precedes R1 (u16 field before key).
import struct, os, json

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
OUT = r'D:/DEV/AOC/AOC-ROTP-CS/Debugging/output/dbc'
data = open(P, 'rb').read()
OFF289 = 101674564

print('== R2 header region (end of R1 last entry 1160 -> first R2 entry 1200) ==')
print(data[OFF289 + 1150:OFF289 + 1204].hex(' '))
print('u48 @ +1160:', hex(struct.unpack_from('<Q', data, OFF289 + 1160)[0] & 0xFFFFFFFFFFFF))
print('u48 @ +1164:', hex(struct.unpack_from('<Q', data, OFF289 + 1164)[0] & 0xFFFFFFFFFFFF))

print()
print('== 40 bytes before R1 entries (offset 592..632) ==')
print(data[OFF289 + 588:OFF289 + 636].hex(' '))

names = json.load(open(os.path.join(OUT, 'r141_sec161_guid_names.json')))
for v in (0x5429E5E1E9FD0000, 0x5429E65DFDF50000, 0x5429E57C24550018, 0x5429E50B2BE2003E):
    print(hex(v), '->', names.get(str(v)))

# also name-check the R0 key as a design id, in case it resolves after all
print('R0 key 0x5429E883AD1D ->', names.get(str(0x5429E883AD1D)))
