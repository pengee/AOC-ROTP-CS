# r145 evidence probe 3: the pool-ptr -> name join. Row pool ptrs (u32 @ id+0x10, e.g.
# 0xC48F2B=12,882,219) land INSIDE anchor[59]'s ABSOLUTE range [12,375,701..13,227,292) -
# hypothesis: absolute file offsets of FText/name entries. Dump bytes at several pool ptrs
# for known rows (XpBaseByTargetLevel 0xC48F2B, LevelDiffMult 0xC4971B, stub132 0xC497AF,
# G rows' pool) and for the three context names (Adventuring_LevelUpCurve etc.) search
# whether ANY pointer in the file addresses them. READ-ONLY, prints only.
import struct, re

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
data = open(P, 'rb').read()
SEC_OFF, SEC_LEN = 101_683_428, 84_155
SEC = data[SEC_OFF:SEC_OFF + SEC_LEN]
A59_OFF, A59_SIZE = 12_375_701, 851_591

def show(off, label):
    raw = data[off - 8:off + 96]
    print('%s = %d (%#x) in-a59=%s' % (label, off, off, A59_OFF <= off < A59_OFF + A59_SIZE))
    print('   -8..: %s' % raw.hex(' '))
    # candidate framings: u32 len then bytes; u16 len; NUL-terminated at off; NUL-term at off-4
    for ln_off, tag in ((off - 4, 'u32@-4'), (off - 2, 'u16@-2')):
        n = struct.unpack_from('<I' if tag == 'u32@-4' else '<H', data, ln_off)[0]
        if 2 < n < 200:
            s = data[off:off + n]
            try:
                txt = s.decode('utf-8').rstrip('\x00')
                printable = all(32 <= ord(c) < 127 for c in txt)
                print('   %s len=%d -> %r printable=%s' % (tag, n, txt[:80], printable))
            except Exception as e:
                print('   %s len=%d -> not utf8 (%s)' % (tag, n, e))
    nt = data[off:off + 64].split(b'\x00')[0]
    print('   cstr@off -> %r' % nt[:64])

# where are the three famous names, and is anything pointer-shaped right before them?
for nm in (b'Adventuring_LevelUpCurve', b'Adventuring_BaseXP_T1', b'Base_Kill_XP', b'Base_Quest_XP'):
    hits = [m.start() for m in re.finditer(re.escape(nm), data)]
    print('\nname %r hits=%d at %s' % (nm, len(hits), hits[:3]))
    for h in hits[:2]:
        print('   -12..-1: %s   -8 cstr: %r' % (data[h - 12:h].hex(' '), data[h - 8:h].split(b'\x00')[0]))
        globals()['name_off_%s' % nm.decode(errors='ignore')] = h

# do ANY of the row pool ptrs equal (name_off - k) for small k? collect all 122 pool ptrs
pos = 0
cands = []
while pos + 8 <= len(SEC):
    q = struct.unpack_from('<Q', SEC, pos)[0]
    if (q >> 48) in (0x5429, 0x542A) and SEC[pos + 8:pos + 16] == b'\x00' * 8:
        cands.append(pos)
        pos += 16
        continue
    pos += 1
pools = {}
for pos in cands:
    q = struct.unpack_from('<Q', SEC, pos)[0]
    pools[q] = struct.unpack_from('<I', SEC, pos + 16)[0]
print('\npool ptr range: %#x..%#x (n=%d distinct %d)' % (min(pools.values()), max(pools.values()),
      len(pools), len(set(pools.values()))))

print()
show(0xC48F2B, 'XpBaseByTargetLevel pool')
show(0xC4971B, 'LevelDiffMult pool')
show(0xC497AF, 'stub132 pool')
show(0xC49B5E, 'XpPerQuest pool')
show(0xC48D30, 'StatScaleTrap pool')
