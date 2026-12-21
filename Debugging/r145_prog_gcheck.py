# r145 evidence probe: disambiguate the shape-G key STRUCTURE (is the extracted grid the
# Time field or the Value field?) + dump the first keyframes of the named XP rows.
# READ-ONLY on the dbc; prints only (the generator r145_prog_gen.py owns the artifact).
import struct, os, re

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
data = open(P, 'rb').read()
SEC = data[101_683_428:101_683_428 + 84_155]

G = {0x9666: 0x21, 0xa9d9: 0x26, 0xaca1: 0x26}   # secrel -> koff from the generator
for secrel, koff in G.items():
    print('== G row secrel %#x: raw 20-byte structs from koff-8 ==' % secrel)
    for i in range(4):
        o = koff - 8 + 20 * i
        raw = SEC[o:o + 20]
        f = struct.unpack_from('<5f', SEC, o)
        print('   +%#05x %s  f32s=%s' % (o, raw.hex(' '), ['%g' % v for v in f]))
    # two interleaved series from koff-4 (Time?,Value? hypothesis)
    for base, tag in ((koff - 4, 'prev-field'), (koff, 'grid'), (koff + 4, 'next-field')):
        vals = [struct.unpack_from('<f', SEC, base + 20 * i)[0] for i in range(12)]
        print('   %-10s: %s' % (tag, ['%g' % v for v in vals]))

# XpBaseByTargetLevel first keyframes + the F-row key struct layout around the grid
for secrel, m, name in ((0x0FB5C, None, 'XpBaseByTargetLevel'), (0x102F1, None, 'LevelDiffMult')):
    # locate the row by scanning candidates the same law as the generator
    pass

for secrel, tag in ((0xFB5C, 'XpBaseByTargetLevel?'), (0xFE17, 'XpPerLevel?')):
    win = SEC[secrel:secrel + 120]
    print('== %s secrel %#x raw ==' % (tag, secrel))
    for o in range(0, 120, 20):
        seg = win[o:o + 20]
        print('   +%#02x %s' % (o, seg.hex(' ')))

# first three keyframes of every named row via the same F decode laws
ids = {0x5429E56F4B0E001B: 'XpBaseByTargetLevel', 0x5429E72ABD350034: 'LevelDiffMult',
       0x5429E72CC7B20000: 'XpPerLevelDiff', 0x5429E7F54E460B11: 'XpLevelDecay'}
pos = 0
cands = []
while pos + 8 <= len(SEC):
    q = struct.unpack_from('<Q', SEC, pos)[0]
    if (q >> 48) in (0x5429, 0x542A) and SEC[pos + 8:pos + 16] == b'\x00' * 8:
        cands.append(pos)
        pos += 16
        continue
    pos += 1
for pos in cands:
    q = struct.unpack_from('<Q', SEC, pos)[0]
    if q not in ids:
        continue
    win = SEC[pos:pos + 4200]
    for m in range(0x14, 0x2B):
        if struct.unpack_from('<H', win, m)[0] == 0x43:
            cnt = struct.unpack_from('<H', win, m + 4)[0]
            if 1 <= cnt <= 128:
                for koff in (m + 0x0F, m + 0x13, m + 0x0B):
                    vals = [struct.unpack_from('<f', win, koff + 27 * i)[0] for i in range(cnt)]
                    if all(abs(v) < 1e10 for v in vals):
                        print('%s secrel %#x marker %#x cnt %d k@%#x first8=%s' % (
                            ids[q], pos, m, cnt, koff, ['%g' % v for v in vals[:8]]))
                        # raw first key struct (27 B) + what the in-between bytes look like
                        print('   key0 raw: %s' % win[koff:koff + 27].hex(' '))
                        if cnt > 1:
                            print('   key1 raw: %s' % win[koff + 27:koff + 54].hex(' '))
                        break
                break
