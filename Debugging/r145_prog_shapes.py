# r145 PROGRESSION-SEED dig 5 (SHAPES + STUB TARGETS): the anchor[295] row census.
# R1 hex showed TWO row shapes:
#   F ("framed"): [id u64][u64 0][pool u32][pad 0..6B][u16 0x0043 marker][u16 0][u16 count]
#                 [..][f32 1.0 @m+0x0B][f32 keyframes @m+0x0F + 27* i]  (count 1..51)
#   B ("stub"):   [id u64][u64 0][pool u32][u32 0][u32 0][u32 C][u32 0][f32 FLT_MAX]
#                 [u32 ptr][u32 ptr]  (48 bytes; the x132/x16/x10 XP curves)
# This dig: D1/D2 probe the stub pointer (934194) and constant (7087782) targets;
# D3 shape census over all candidates; D4 stub pointer census (distinct targets);
# D5 section-tail scan (121 candidates vs the pinned 122 count);
# D6 marker-relative keyframe decode over every F row (layout-flexible, honest flags).
import struct, os, re, json, bisect
from collections import defaultdict, Counter

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, 'output')
P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
CURVE_DEC = str(0x61A95485CA13E0CE)
data = open(P, 'rb').read()
SEC = json.load(open(os.path.join(OUT, 'r141_sections.json')))
ASECS = SEC['anchor']
a295 = next(a for a in ASECS if a['aidx'] == 295)
b5 = data[a295['off']:a295['off'] + a295['size']]
offs = sorted((a['off'], a['aidx']) for a in ASECS)

def owner(off):
    k = bisect.bisect_right(offs, (off, 1 << 62)) - 1
    if k < 0:
        return None
    o, idx = offs[k]
    a = next(x for x in ASECS if x['aidx'] == idx)
    return {'aidx': idx, 'typeHash': a['typeHash'], 'sec_off': o, 'size': a['size'],
            'rel': off - o} if o <= off < o + a['size'] else 'gap'

print('== D1: stub ptr 934194 (0xE4132) ==')
for base in (934194,):
    o = owner(base)
    print('  owner:', o)
    seg = data[base - 16:base + 176]
    for i in range(0, len(seg), 32):
        line = seg[i:i + 32]
        a = base - 16 + i
        f = ''
        if i >= 16 and (a - base) % 4 == 0:
            v = struct.unpack_from('<f', seg, i)[0]
            u = struct.unpack_from('<I', seg, i)[0]
            f = '  u32=%-11d f32=%g' % (u, v)
        print('   %+7d  %s%s' % (a - base, line.hex(' '), f))
print('  owner(934194+8):', owner(934194 + 8))
print('  8 x f32 @934194:', ['%g' % struct.unpack_from('<f', data, 934194 + 4 * i)[0] for i in range(8)])
# file-wide occurrences of the pointer value 934194 and its u32 bytes
pat = struct.pack('<I', 934194)
hits = [m.start() for m in re.finditer(re.escape(pat), data)]
print('  u32 934194 file hits: %d; in anchor295: %d' %
      (len(hits), sum(1 for h in hits if a295['off'] <= h < a295['off'] + a295['size'])))

print('\n== D2: stub const 7087782 (0x6C22A6) ==')
o = owner(7087782)
print('  as abs offset owner:', o)
pat = struct.pack('<I', 7087782)
hits = [m.start() for m in re.finditer(re.escape(pat), data)]
print('  u32 7087782 file hits: %d first6: %s' % (len(hits), hits[:6]))

# ---------------- D3/D4/D6: shape census + marker-relative decode ----------------
cands = []
pos = 0
while pos + 28 <= len(b5):
    q = struct.unpack_from('<Q', b5, pos)[0]
    if (q >> 48) in (0x5429, 0x542A) and b5[pos + 8:pos + 16] == b'\x00' * 8:
        cands.append(pos)
        pos += 16
        continue
    pos += 1

FLT_MAX = struct.unpack('<I', struct.pack('<f', float('inf') * (1 - 2 ** -24)))[0]  # 0x7f7fffff
def decode(pos):
    """returns dict(shape, marker_off, count, koff, keyframes, ptrs)."""
    win = b5[pos:pos + 1400]
    # F shape: u16 marker 0x43 within +0x14..+0x2A
    for m in range(0x14, 0x2B):
        if m + 6 > len(win):
            break
        if struct.unpack_from('<H', win, m)[0] == 0x43:
            cnt = struct.unpack_from('<H', win, m + 4)[0]
            if 1 <= cnt <= 64:
                for koff, step in ((m + 0x0F, 27), (m + 0x13, 27), (m + 0x0B, 27)):
                    vals = []
                    good = True
                    for i in range(cnt):
                        o = koff + step * i
                        if o + 4 > len(win):
                            good = False
                            break
                        v = struct.unpack_from('<f', win, o)[0]
                        if not (abs(v) < 1e10):
                            good = False
                            break
                        vals.append(v)
                    if good and len(vals) == cnt:
                        return {'shape': 'F', 'marker': m, 'count': cnt, 'koff': koff,
                                'step': step, 'keyframes': vals}
            # marker seen but count implausible - keep searching offsets
    # B stub: FLT_MAX at +0x24, ptr pair +0x28/+0x2C, next row at +0x30?
    if len(win) > 0x30:
        flt = struct.unpack_from('<I', win, 0x24)[0]
        p1, p2 = struct.unpack_from('<II', win, 0x28)
        nxt = struct.unpack_from('<Q', win, 0x30)[0] if len(win) >= 0x38 else 0
        if flt == FLT_MAX or (p1 == p2 and 100000 < p1 < 129008505):
            return {'shape': 'B', 'const1c': struct.unpack_from('<I', win, 0x1C)[0],
                    'flt': flt, 'ptr': p1, 'ptr2': p2,
                    'next_is_row': (nxt >> 48) in (0x5429, 0x542A)}
    return {'shape': 'U'}

rows = []
shapes = Counter()
for pos in cands:
    q = struct.unpack_from('<Q', b5, pos)[0]
    pool = struct.unpack_from('<I', b5, pos + 16)[0]
    d = decode(pos)
    shapes[d['shape']] += 1
    d.update({'secrel': pos, 'abs': a295['off'] + pos, 'id': '%016X' % q, 'pool': pool})
    rows.append(d)
print('\n== D3: shape census over %d candidates: %s' % (len(cands), dict(shapes)))

print('\n== D4: B-stub rows (ptr targets) ==')
B = [r for r in rows if r['shape'] == 'B']
ptrs = Counter(r['ptr'] for r in B)
for r in B:
    print('  secrel %#07x id=%s ptr=%d (== ptr2: %s) const1c=%d nextrow=%s' %
          (r['secrel'], r['id'], r['ptr'], r['ptr2'] == r['ptr'], r['const1c'], r['next_is_row']))
print('  distinct stub ptrs: %s' % dict(ptrs))

print('\n== D6: F-row keyframes (decoded) ==')
ref = re.compile(('%s:(\\d{1,20})\\$' % CURVE_DEC).encode())
sites = defaultdict(int)
for m in ref.finditer(data):
    sites[int(m.group(1))] += 1
for r in rows:
    if r['shape'] != 'F':
        continue
    print('  secrel %#07x id=%s m=%#x cnt=%-3d kf=%-2d x%-4d %s' % (
        r['secrel'], r['id'], r['marker'], r['count'], len(r['keyframes']),
        sites.get(int(r['id'], 16), 0),
        ['%g' % v for v in r['keyframes'][:12]]))
U = [r for r in rows if r['shape'] == 'U']
print('\n== U rows: %d ==' % len(U))
for r in U[:8]:
    print('  secrel %#07x id=%s' % (r['secrel'], r['id']))
    print('    %s' % b5[r['secrel']:r['secrel'] + 64].hex(' '))

# ---------------- D5: section tail + 122 reconciliation ----------------
print('\n== D5: section tail ==')
tail = b5[-96:]
print('  last 96 bytes: %s' % tail.hex(' '))
# count ids ANY offset (no zero8 requirement)
ids = [pos for pos in range(len(b5) - 8)
       if (struct.unpack_from('<Q', b5, pos)[0] >> 48) in (0x5429, 0x542A)
       and b5[pos + 8:pos + 16] == b'\x00' * 8]
print('  id+zero8 occurrences (all): %d; distinct ids: %d' % (len(ids),
      len({struct.unpack_from('<Q', b5, p)[0] for p in ids})))
json.dump(rows, open(os.path.join(OUT, 'r145_curve_rows.json'), 'w'), indent=1)
print('\nwrote output/r145_curve_rows.json')
