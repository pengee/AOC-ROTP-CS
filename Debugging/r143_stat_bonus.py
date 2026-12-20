# r143 STATS DIG (14): the bonus-element law.
# Element (24B): [u16 global-idx][6B object-id][8B type-th][u32 99][u32 value]
# Th = 0x32F75D59D9DBA70D (BonusDefs anchor[1]) or others.
# S1: scan pool 0x1CC000..0x1CD800 for ALL valid elements; print contiguity runs (blobs).
# S2: dump raw anchor 289/290/291 region 101679100..101680170 with u32 columns;
#     derive per-row refA/refB; for each refB report nearest blob (delta).
# S3: for every distinct bonus object-id found: locate its definition rows file-wide
#     (full u64 pattern hits) - dump 64B context for the first 2 hits each.
import struct, os, re, json
from collections import defaultdict

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'output')
data = open(P, 'rb').read()
ANCH = json.load(open(os.path.join(OUT, 'r141_sections.json')))['anchor']
VALID_TH = {0x32F75D59D9DBA70D: 'BONUS', 0x4A74AE5ED850DC97: 'STAT',
            0x6E8169DA08AD2C35: 'T6E8', 0x63244C80FFFAF093: 'T632',
            0x4204C583C898DFDF: 'CURVE', 0x2EDE5E9038C1BC65: 'T2ED'}

print('S1) element scan in 0x1CC000..0x1CD800')
runs = []
cur = []
off = 0x1CC000
END = 0x1CD800
found = []
o = 0x1CC000
while o < END - 24:
    m99 = struct.unpack_from('<I', data, o + 16)[0]
    if m99 == 0x63:
        th = struct.unpack_from('<Q', data, o + 8)[0]
        if th in VALID_TH:
            idx = struct.unpack_from('<H', data, o)[0]
            id6 = data[2 + o:8 + o]
            obj = int.from_bytes(id6 + b'\x00\x00', 'little')
            val = struct.unpack_from('<I', data, o + 20)[0]
            found.append((o, idx, obj, VALID_TH[th], val))
            o += 24
            continue
    o += 1
# group into contiguous runs (stride 24)
print(f'  {len(found)} elements')
byrun = []
for e in found:
    if byrun and e[0] - byrun[-1][-1][0] == 24:
        byrun[-1].append(e)
    else:
        byrun.append([e])
for run in byrun:
    print(f'  BLOB @{run[0][0]:#x} n={len(run)}:')
    for o, idx, obj, th, val in run:
        print(f'    idx={idx:5d} id={obj:012X} th={th} val={val}')

print()
print('S2) raw table region 101679101..101680169')
lo, hi = 101679101, 101680169
for j in range(lo, hi, 4):
    u = struct.unpack_from('<I', data, j)[0]
    q = None
    ch = ''.join(chr(c) if 32 <= c < 127 else '.' for c in data[j:j + 4])
    if j % 8 == 0:
        q = struct.unpack_from('<Q', data, j)[0]
    mark = ''
    if q in (0x6075B09C5678, 0x6075B0D15679, 0x6075B0D2567A, 0x6075B0D3567B,
             0x6075B0D4567C, 0x6075B0D5567D, 0x6075B0D6567E, 0x6075B0D7567F,
             0x6075B1D25680):
        mark = ' <== BASE/CLASS id'
    if 0x6075B2125681 <= (q or 0) <= 0x6075B2D75689:
        mark = ' <== RACE id'
    print(f'  {j:#x} u32={u:<12d} {ch}{mark}')

print()
print('S3) bonus-id definition lookups')
bonus_ids = sorted({obj for o, idx, obj, th, val in found if th == 'BONUS'})
print(f'  distinct BONUS ids in pool: {[hex(b) for b in bonus_ids]}')
for b in bonus_ids[:8]:
    pat = struct.pack('<Q', b)
    hits = [m.start() for m in re.finditer(re.escape(pat), data)]
    print(f'  bonus {b:012X}: {len(hits)} full-u64 hits {[hex(h) for h in hits[:10]]}')
