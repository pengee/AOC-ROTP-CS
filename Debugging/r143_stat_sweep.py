# r143 STATS DIG (8): file-wide sweep of PRIMARY-stat typed refs and their payload values.
# Law candidate (RACE/sec133/D5): [6B id (+2B high pad)][8B Stat-th][u32 99][payload...].
# For EVERY hit of a primary six stat id: dump the 16B before and 40B after; classify the
# value found at id+16..+24 (u32/f32); then GROUP hits into rows (<= 64B apart) and print any
# group containing >=4 distinct primaries with their values. Goal: find the row whose six
# values are the Bard fixture 30/24/24/30/60/36, or prove none exists.
import struct, os, re, json
from collections import defaultdict

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'output')
data = open(P, 'rb').read()
ANCH = json.load(open(os.path.join(OUT, 'r141_sections.json')))['anchor']
for a in ANCH:
    a['typeHash'] = int(a['typeHash'], 16)
def owner(off):
    return next((a['aidx'] for a in ANCH if a['off'] <= off < a['off'] + a['size']), None)
NAMES = {0x634D499C567C: 'STR', 0x634D499C567A: 'DEX', 0x634D499C567B: 'CON',
         0x634D499C567F: 'INT', 0x634D499C567D: 'WIS', 0x634D499C567E: 'MEN'}

hits = []  # (off, name, payload classification)
for sid, nm in NAMES.items():
    pat = struct.pack('<Q', sid)[:6]
    for m in re.finditer(re.escape(pat), data):
        h = m.start()
        # typed-ref check: Stat th after 2B pad?
        isth = data[h + 6:h + 14] == struct.pack('<Q', 0x4A74AE5ED850DC97)
        u32 = struct.unpack_from('<I', data, h + 16)[0] if isth else None
        f32 = struct.unpack_from('<f', data, h + 16)[0] if isth else None
        hits.append((h, nm, isth, u32, f32))
hits.sort()
print(f'total primary hits: {len(hits)}; typed-ref (id+2pad+Stat-th): {sum(1 for x in hits if x[2])}')

# value distribution for typed refs
dist = defaultdict(int)
for h, nm, isth, u, f in hits:
    if isth:
        dist[(owner(h), u)] += 1
print('\nu32-at-id+16 distribution per section (typed refs):')
bysec = defaultdict(lambda: defaultdict(int))
for (sec, u), n in dist.items():
    bysec[sec][u] += n
for sec in sorted(bysec):
    top = sorted(bysec[sec].items(), key=lambda kv: -kv[1])[:12]
    print(f'  sec {sec}: {top}')

# group primaries within 72B (row-like) and report groups w/ >=3 distinct names
print('\nrow-like groups (>=3 distinct primaries within 72B):')
groups = []
cur = [hits[0]] if hits else []
for h in hits[1:]:
    if h[0] - cur[-1][0] <= 72:
        cur.append(h)
    else:
        groups.append(cur)
        cur = [h]
if cur:
    groups.append(cur)
interesting = []
for g in groups:
    names = {x[1] for x in g}
    if len(names) >= 3:
        interesting.append(g)
print(f'  {len(interesting)} groups')
for g in interesting[:60]:
    sec = owner(g[0][0])
    parts = []
    for h, nm, isth, u, f in g:
        parts.append(f'{nm}@{h:#x}{"T" if isth else "-"}{u if u is not None else ""}')
    print(f'  sec={sec} span={g[-1][0] - g[0][0]}: ' + ' | '.join(parts))
