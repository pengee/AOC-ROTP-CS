# r145 evidence probe 2 (correct base this time): for the three shape-G rows dump the
# 20-byte key STRUCTS (is the extracted grid Time or Value? what is the neighbouring f32?)
# + census scan: all rows with count 11/12/20 and their first values (matching the expected
# LevelDecayByDiff/TotalLevelXPAtLevel/XpBase families). READ-ONLY, prints only.
import struct, json, os

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
data = open(P, 'rb').read()
SEC = data[101_683_428:101_683_428 + 84_155]

pos = 0
cands = []
while pos + 8 <= len(SEC):
    q = struct.unpack_from('<Q', SEC, pos)[0]
    if (q >> 48) in (0x5429, 0x542A) and SEC[pos + 8:pos + 16] == b'\x00' * 8:
        cands.append(pos)
        pos += 16
        continue
    pos += 1

for secrel, koff in ((0x9666, 0x21), (0xa9d9, 0x26), (0xaca1, 0x26)):
    print('== G row secrel %#x (grid k@%#x step 20) ==' % (secrel, koff))
    for i in range(3):
        o = secrel + koff + 20 * i
        raw = SEC[o:o + 20]
        f = struct.unpack_from('<5f', SEC, o)
        print('   key%d @%#x %s f32s=%s' % (i, koff + 20 * i, raw.hex(' '), ['%g' % v for v in f]))
    for off in (-4, 4):
        vals = [struct.unpack_from('<f', SEC, secrel + koff + off + 20 * i)[0] for i in range(12)]
        print('   grid%+d: %s' % (off, ['%g' % v for v in vals]))

print('\n== count scan over the census ==')
FLT_MAX_BITS = 0x7F7FFFFF
for pos2 in cands:
    q = struct.unpack_from('<Q', SEC, pos2)[0]
    win = SEC[pos2:pos2 + 4200]
    has43 = any(struct.unpack_from('<H', win, mm)[0] == 0x43 for mm in range(0x14, min(0x2B, len(win) - 2)))
    if has43:
        for m in range(0x14, 0x2B):
            if struct.unpack_from('<H', win, m)[0] == 0x43:
                cnt = struct.unpack_from('<H', win, m + 4)[0]
                if 1 <= cnt <= 128:
                    for koff in (m + 0x0F, m + 0x13, m + 0x0B):
                        vals = [struct.unpack_from('<f', win, koff + 27 * i)[0] for i in range(cnt)]
                        if all(abs(v) < 1e10 for v in vals):
                            if cnt in (11, 12, 20) or (vals and abs(vals[0] - 150.0) < 1e-3):
                                print('  F %#06x %016X cnt=%d first=%s' % (
                                    pos2, q, cnt, ['%g' % v for v in vals[:6]]))
                            break
                    break
    else:
        if len(win) > 0x30:
            for o in range(0x14, 0x20):
                if o + 8 > len(win):
                    break
                p2 = struct.unpack_from('<I', win, o)[0]
                cnt = struct.unpack_from('<I', win, o + 4)[0]
                if 0x00C40000 <= p2 <= 0x00C6FFFF and 1 <= cnt <= 64:
                    for koff in range(o + 8, min(o + 0x18, len(win) - 4)):
                        for step in (20, 24, 27):
                            vals = [struct.unpack_from('<f', win, koff + step * i)[0] for i in range(cnt)]
                            if all(abs(v) < 1e10 for v in vals) and any(abs(v) > 0 for v in vals):
                                print('  G %#06x %016X cnt=%d k@%#x step=%d first=%s' % (
                                    pos2, q, cnt, koff, step, ['%g' % v for v in vals[:6]]))
                                break
                        else:
                            continue
                        break
                    break
