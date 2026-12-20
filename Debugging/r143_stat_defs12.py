import struct, os, re, json
P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'output')
data = open(P, 'rb').read()
ANCH = json.load(open(os.path.join(OUT, 'r141_sections.json')))['anchor']
NAMES = {0x634D499C567C: 'STR', 0x634D499C567A: 'DEX', 0x634D499C567B: 'CON',
         0x634D499C567F: 'INT', 0x634D499C567D: 'WIS', 0x634D499C567E: 'MEN'}
def owner(off):
    return next((a['aidx'] for a in ANCH if a['off'] <= off < a['off'] + a['size']), None)
def dump(lo, ln, label):
    print(f'-- {label} [{lo:#x}] sec={owner(lo)}')
    for j in range(max(0, lo), min(len(data), lo + ln), 16):
        seg = data[j:j+16]
        print('  %08x %s  %s' % (j, seg.hex(' '), ''.join(chr(c) if 32 <= c < 127 else '.' for c in seg)))
print('A) primary ids INSIDE anchor[2] (Stat defs):')
a2 = ANCH[2]
b2 = data[a2['off']:a2['off']+a2['size']]
for sid, nm in NAMES.items():
    pk = struct.pack('<Q', sid)
    offs = [a2['off'] + m.start() for m in re.finditer(re.escape(pk), b2)]
    print(f'  {nm}: {len(offs)} hits at {[hex(o) for o in offs[:8]]}')
    for o in offs[:2]:
        dump(o - 32, 128, f'{nm} def-row context')
print()
print('B) sec302 container scan: elements are [u64 id][u64 Stat-th][u32 99][u32 X].')
print('   Find all distinct X for primary ids, and ALL ids (non-primary) with their X in the same container:')
a302 = ANCH[302]
b302 = data[a302['off']:a302['off']+a302['size']]
STATTH = struct.pack('<Q', 0x4A74AE5ED850DC97)
elems = []
for m in re.finditer(re.escape(STATTH), b302):
    e = a302['off'] + m.start() - 8
    idv = struct.unpack_from('<Q', data, e)[0]
    m99, x = struct.unpack_from('<II', data, e + 16)
    elems.append((e, idv, m99, x))
from collections import Counter
xc = Counter(x for e, i, m, x in elems if m == 0x63)
print('   X value census (all elems w/ 99):', xc.most_common(20))
prim = [(e, i, x) for e, i, m, x in elems if m == 0x63 and i in NAMES]
print('   primary-id elems in sec302:')
for e, i, x in prim:
    print(f'     {NAMES[i]} @{e:#x} X={x}')
print()
print('C) same for sec263 and sec306:')
for aidx in (263, 306):
    a = ANCH[aidx]
    bb = data[a['off']:a['off']+a['size']]
    prim = []
    xs = Counter()
    for m in re.finditer(re.escape(STATTH), bb):
        e = a['off'] + m.start() - 8
        idv = struct.unpack_from('<Q', data, e)[0]
        m99, x = struct.unpack_from('<II', data, e + 16)
        if m99 == 0x63:
            xs[x] += 1
            if idv in NAMES:
                prim.append((e, idv, x))
    print(f'  sec{aidx}: {len(prim)} primary elems:', [(NAMES[i], hex(e), x) for e, i, x in prim[:30]])
    print(f'    X census top:', xs.most_common(10))
