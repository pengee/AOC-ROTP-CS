# r143 STATS DIG (4): hunt the CLASS-row numeric payload from the other side.
#  V1: the Bard six as f32 (30,24,24,30,60,36) or u32 - ALL contiguous 6x4B runs file-wide
#      in either order family (stat ids order C,A,B,F,D,E or STR..MEN sequential),
#      plus ANY 24B region containing all six stat ids.
#  V2: file-wide hits of each CLASS design id (6B) and 8B form with context + which anchor.
#  V3: anchor[1] identity (the 3,608-row table referenced by RACE elements): dump its
#      geometry + look for stat ids / value literals inside.
#  V4: for the six stat ids, scan ALL their 1429/1592/... hits and report ones with a
#      plausible starting value (u32 or f32 in 10..100) within 0..16 B after the id.
import struct, os, re, json

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'output')
data = open(P, 'rb').read()
ANCH = json.load(open(os.path.join(OUT, 'r141_sections.json')))['anchor']
for a in ANCH:
    a['typeHash'] = int(a['typeHash'], 16)
def owner(off):
    return next((a['aidx'] for a in ANCH if a['off'] <= off < a['off'] + a['size']), None)
def anchor(idx):
    a = ANCH[idx]
    return a['typeHash'], a['off'], a['size'], a['count']

STAT = {'STR': 0x634D499C567C, 'DEX': 0x634D499C567A, 'CON': 0x634D499C567B,
        'INT': 0x634D499C567F, 'WIS': 0x634D499C567D, 'MEN': 0x634D499C567E}
BARD = {'STR': 30, 'DEX': 24, 'CON': 24, 'INT': 30, 'WIS': 60, 'MEN': 36}
CLASS_IDS = [0x6075B0D15679, 0x6075B0EC567A, 0x6075B115567B, 0x6075B137567C,
             0x6075B160567D, 0x6075B17C567E, 0x6075B1B0567F, 0x6075B1D25680]

# V1: six-value f32 run (both canonical orders)
orders = [('C', 'A', 'B', 'F', 'D', 'E'), ('A', 'B', 'C', 'F', 'D', 'E')]
print('V1) f32 runs of the Bard six')
for label, vals in [('Bard 30/24/24/30/60/36', [30, 24, 24, 30, 60, 36])]:
    f32pat = b''.join(struct.pack('<f', v) for v in vals)
    u32pat = b''.join(struct.pack('<I', v) for v in vals)
    for nm, pat in (('f32', f32pat), ('u32', u32pat)):
        hits = [m.start() for m in re.finditer(re.escape(pat), data)]
        print(f'  {label} {nm}: {len(hits)} hits {[(hex(h), owner(h)) for h in hits[:10]]}')
# permutations of the six (values differ: {24,24,30,30,36,60}) -> search any permutation f32 run
from itertools import permutations
seen = set()
vals = [30, 24, 24, 30, 60, 36]
print('  any-permutation f32 runs:')
for perm in set(permutations(vals)):
    pat = b''.join(struct.pack('<f', v) for v in perm)
    if pat in seen:
        continue
    seen.add(pat)
    hits = [m.start() for m in re.finditer(re.escape(pat), data)]
    if hits:
        print(f'    {perm}: {[(hex(h), owner(h)) for h in hits[:8]]}')

# V1b: 24-byte windows containing all six stat ids (6B forms) within 96B
print('\nV1b) tight windows with all six stat ids (within 96B)')
pos = {k: [m.start() for m in re.finditer(re.escape(struct.pack('<Q', v)[:6]), data)] for k, v in STAT.items()}
# merge sweep: any 96B window covering one hit of each id
import heapq
allhits = sorted([(h, k) for k, hs in pos.items() for h in hs])
best = []
from collections import deque
w = deque()
have = {}
lo = 0
for h, k in allhits:
    w.append((h, k))
    have[k] = have.get(k, 0) + 1
    while len(have) == 6:
        h0, k0 = w[0]
        if h - h0 <= 96:
            best.append((h0, h))
        hh, kk = w.popleft()
        have[kk] -= 1
        if have[kk] == 0:
            del have[kk]
merged = []
for a, b in best:
    if merged and a <= merged[-1][1]:
        merged[-1] = (merged[-1][0], max(merged[-1][1], b))
    else:
        merged.append((a, b))
print(f'  {len(merged)} merged windows:')
for a, b in merged[:40]:
    print(f'    [{a:#x}..{b:#x}] sec={owner(a)}..{owner(b)} span={b - a}')

# V2: CLASS design ids file-wide
print('\nV2) CLASS design ids file-wide (6B)')
for q in CLASS_IDS:
    pat = struct.pack('<Q', q)[:6]
    hits = [m.start() for m in re.finditer(re.escape(pat), data)]
    secs = {}
    for h in hits:
        secs[owner(h)] = secs.get(owner(h), 0) + 1
    print(f'  {q:012X}: {len(hits)} hits {secs}')

# V3: anchor[1] identity
th1, o1, s1, c1 = anchor(1)
print(f'\nV3) anchor[1] th={th1:016X} off={o1} size={s1} cnt={c1}')
b1 = data[o1:o1 + min(s1, 200000)]
for k, v in list(STAT.items())[:2]:
    pk = struct.pack('<Q', v)[:6]
    hh = [m.start() + o1 for m in re.finditer(re.escape(pk), b1)][:5]
    print(f'  stat {k} 6B hits in anchor1 head: {[hex(x) for x in hh]}')
strs = [m.group(0).decode('ascii', 'replace') for m in re.finditer(rb'[\x20-\x7e]{5,60}', b1)]
print(f'  strings in anchor1 head ({len(strs)}): {strs[:20]}')

# V4: stat id hits with plausible value nearby (after)
print('\nV4) stat-id hits followed by plausible scalar (offsets +4..+24)')
CAND = list(range(8, 101))
report = {}
for k, v in STAT.items():
    pat = struct.pack('<Q', v)[:6]
    tally = {}
    hits = [m.start() for m in re.finditer(re.escape(pat), data)]
    for h in hits:
        sec = owner(h)
        for d in (8, 12, 16, 20):
            if h + d + 4 <= len(data):
                u = struct.unpack_from('<I', data, h + d)[0]
                f = struct.unpack_from('<f', data, h + d)[0]
                if u in CAND:
                    tally.setdefault((sec, d, 'u32'), Counter := []).append((h, u))
                if abs(f) > 0 and f in CAND:
                    tally.setdefault((sec, d, 'f32'), []).append((h, f))
    for key in sorted(tally, key=lambda t: -len(tally[t]))[:8]:
        ex = tally[key][:4]
        print(f'  {k}: sec={key[0]} +{key[1]} {key[2]} x{len(tally[key])} e.g. {[(hex(h), val) for h, val in ex]}')
