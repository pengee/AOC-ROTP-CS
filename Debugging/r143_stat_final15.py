import struct, os, json, re
from collections import defaultdict
P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'output')
data = open(P, 'rb').read()
ANCH = json.load(open(os.path.join(OUT, 'r141_sections.json')))['anchor']
def owner(off):
    return next((a['aidx'] for a in ANCH if a['off'] <= off < a['off'] + a['size']), None)
BON = struct.pack('<Q', 0x32F75D59D9DBA70D)
STA = struct.pack('<Q', 0x4A74AE5ED850DC97)
NAMES = {0x634D499C567C: 'STR', 0x634D499C567A: 'DEX', 0x634D499C567B: 'CON',
         0x634D499C567F: 'INT', 0x634D499C567D: 'WIS', 0x634D499C567E: 'MEN'}
print('P1) file-wide BONUS-law elements: [u16 idx][6B id][8B BONUS-th][u32 99][u32 val]')
found = []
for m in re.finditer(re.escape(BON), data):
    e = m.start() - 8
    if e < 0: continue
    if struct.unpack_from('<I', data, e + 16)[0] != 0x63: continue
    idx = struct.unpack_from('<H', data, e)[0]
    val = struct.unpack_from('<I', data, e + 20)[0]
    id6 = int.from_bytes(data[e+2:e+8], 'little')
    if idx < 0x4000 and val < 1000:
        found.append((e, idx, id6, val))
print(f'  {len(found)} elements; by section:')
secs = defaultdict(int)
for e, i, o_, v in found:
    secs[owner(e)] += 1
print('   ', dict(sorted(secs.items(), key=lambda kv: -kv[1])[:15]))
vd = defaultdict(int)
for e, i, o_, v in found: vd[v] += 1
print('   value census:', sorted(vd.items())[:30])
# any blob with >=4 primary-stat VALUED elements? (id in NAMES as bonus-el id - no; instead STAT-th elements)
print()
print('P2) file-wide STAT-th elements with u32 val<=500 at +20, id = primary six:')
prim = []
for m in re.finditer(re.escape(STA), data):
    e = m.start() - 8
    if e < 0: continue
    if struct.unpack_from('<I', data, e + 16)[0] != 0x63: continue
    idv = struct.unpack_from('<Q', data, e)[0]
    val = struct.unpack_from('<I', data, e + 20)[0]
    if idv in NAMES and val <= 500:
        prim.append((e, NAMES[idv], val))
print(f'  {len(prim)} hits')
bys = defaultdict(list)
for e, n, v in prim:
    bys[owner(e)].append((n, v, hex(e)))
for s, lst in sorted(bys.items(), key=lambda kv: str(kv[0])):
    print(f'  sec {s}: {lst[:16]}')
print()
print('P3) bonus def rows (idx14 id 5429E8B081B7 @0x39538c etc) - 96B context')
for addr, lbl in ((0x39538c, 'bonus14'), (0x3955cc, 'bonus15'), (0x39652c, 'bonus5200'), (0x396804, 'bonus5201')):
    print(f'-- {lbl} [{addr:#x}] sec={owner(addr)}')
    for j in range(addr - 32, addr + 96, 16):
        seg = data[j:j+16]
        print('   %08x %s  %s' % (j, seg.hex(' '), ''.join(chr(c) if 32 <= c < 127 else '.' for c in seg)))
