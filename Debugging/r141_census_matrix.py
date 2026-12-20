# r141 OFFLINE CENSUS (8/3): the per-class stat MATRIX in anchor[171].
#  G2 (stats_decode) found the STR stat id 0x634D499C567C (6B form) with f32 30/36/60
#  nearby at ~59 file offsets, ALL inside anchor section 171. Hypothesis: section 171
#  stores stat-set records [ ... key ... ][statid 6B][pad][f32 value] and the keys (or
#  nearby class ids 0x62CEC1ED5678..C52C567F / 0x6075B0D1.. row ids) tie sets to classes.
#  I1: section 171 identity + geometry: offsets of ALL stat-family ids (567A..567F),
#      stride analysis of hit deltas inside the section.
#  I2: for the first 12 hits: 128B before / 32B after windows - hunt class ids and count
#      the stat entries per enclosing record (a full record = 6 primary stats?).
#  I3: classification pass: walk anchor[171]; every [6B statid][u16 pad][f32] element ->
#      group by the nearest PRECEDING 6B design id (b5 in 0x56..0x64 family, id>0x1000)
#      that is NOT itself a stat id; emit groups with >=4 distinct stats (candidate
#      stat-set rows). Then intersect group keys with the 8 class row ids and the
#      StartingStatsClass design ids (0x6075B0xx family rows are the CLASS table rows:
#      hunt THOSE in 171 too).
import struct, os, re, json
from collections import defaultdict

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
OUT = r'D:/DEV/AOC/AOC-ROTP-CS/Debugging/output'
data = open(P, 'rb').read()
ANCH = json.load(open(os.path.join(OUT, 'r141_sections.json')))['anchor']
def anchor(idx):
    a = ANCH[idx]
    return int(a['typeHash'], 16), int(a['off']), int(a['size']), int(a['count'])

STATS = {0x634D499C567A: 'DEX', 0x634D499C567B: 'CON', 0x634D499C567C: 'STR',
         0x634D499C567D: 'WIS', 0x634D499C567E: 'MEN', 0x634D499C567F: 'INT'}
CLASS6 = {0x62CEC1ED5678: 'Ranger', 0x62CEC20F5679: 'Bard', 0x62CEC23A567A: 'Cleric',
          0x62CEC256567B: 'Fighter', 0x62CEC312567C: 'Rogue', 0x62CEC3A3567D: 'Summoner',
          0x62CEC4A1567E: 'Tank', 0x62CEC52C567F: 'Mage'}

th171, off171, size171, cnt171 = anchor(171)
print('=' * 72)
print(f'I1) anchor[171] th={th171:016X} off={off171} size={size171} cnt={cnt171}')
b = data[off171:off171 + size171]
# all stat-id occurrences (6B LE form, byte after must be 00 for u64 cleanliness)
hits = []
for sid, lab in STATS.items():
    pat = struct.pack('<Q', sid)[:6]
    for m in re.finditer(re.escape(pat), b):
        hits.append((m.start(), lab))
hits.sort()
print(f'  stat-id hits in section: {len(hits)} (of {sum(1 for _ in re.finditer(re.escape(struct.pack("<Q", 0x634D499C567C)[:6]), data))} STR file-wide)')
# element form check: what byte layout follows each hit? [pad 2][f32]?
forms = defaultdict(int)
for h, lab in hits:
    tail = b[h + 6:h + 12]
    forms[tail.hex()] += 1
print(f'  top 12 byte-patterns AFTER hit: {sorted(forms.items(), key=lambda kv: -kv[1])[:12]}')
# delta histogram of consecutive hits
deltas = defaultdict(int)
for i in range(1, len(hits)):
    deltas[hits[i][0] - hits[i - 1][0]] += 1
print(f'  top deltas: {sorted(deltas.items(), key=lambda kv: -kv[1])[:10]}')

print('=' * 72)
print('I2) windows around first 12 hits')
seen = set()
n = 0
for h, lab in hits:
    if n >= 12:
        break
    n += 1
    lo = max(0, h - 128)
    seg = b[lo:h + 32]
    print(f'--- hit @{off171 + h} ({lab}) secrel={h}:')
    for j in range(0, len(seg), 16):
        row = seg[j:j + 16]
        print('    %08x %s  %s' % (lo + j, row.hex(' '),
              ''.join(chr(c) if 32 <= c < 127 else '.' for c in row)))
    # any class ids in the window?
    for cid, cn in CLASS6.items():
        if struct.pack('<Q', cid)[:6] in seg:
            print(f'    >>> contains class id {cn}')

print('=' * 72)
print('I3) stat-set grouping')
# element law candidates: [6B stat][pad 00 00][f32] OR [6B stat][f32 within +-12]
elem = re.compile(rb'(' + b'|'.join(struct.pack('<Q', s)[:6] for s in STATS) + rb')\x00\x00')
els = []
for m in elem.finditer(b):
    sid6 = m.group(1)
    sid = int.from_bytes(sid6 + b'\x00\x00', 'little')
    fv = None
    for d in (6, 8, 10, 12):   # f32 at +6(pad4), +8, +10, +12
        v = struct.unpack_from('<f', b, m.start() + d)[0]
        if 1 <= v <= 200 and abs(v - round(v)) < 1e-4:
            fv = v
            break
    els.append((m.start(), STATS[sid], fv))
print(f'  [stat6][pad0000] elements: {len(els)}')
# nearest preceding key = 6B design id (b1==0x56..0x64, b5 in 0x56..0x64?) scan backwards
def key_before(h, back=220):
    for i in range(h - 6, max(-1, h - back), -1):
        if i + 6 <= len(b) and b[i + 1] in (0x56, 0x57, 0x58, 0x59, 0x5A, 0x60, 0x61, 0x62, 0x63, 0x64) and b[i + 5] in (0x56, 0x57, 0x58, 0x59, 0x5A, 0x60, 0x61, 0x62, 0x63, 0x64):
            q = int.from_bytes(b[i:i + 6], 'little')
            if q not in STATS and q not in CLASS6 and (q >> 32) & 0xFFFF in (0x0000, 0x5429) or True:
                if b[i] != 0 and b[i + 2] != 0:
                    return i, q
    return None, None
groups = defaultdict(list)
for h, lab, fv in els:
    ki, kq = key_before(h)
    groups[(ki if ki is not None else -1)].append((h, lab, fv, kq))
full = {k: v for k, v in groups.items() if len(set(l for _, l, _, _ in v)) >= 4}
print(f'  groups with >=4 distinct stats: {len(full)}')
for k in sorted(full)[:24]:
    kq = full[k][0][3]
    labs = [(l, f) for _, l, f, _ in full[k]]
    cmatch = next((cn for cid, cn in CLASS6.items()
                   if struct.pack('<Q', cid)[:6] in b[max(0, k - 40):k + 10]), None)
    print(f'  key@{k} (id={kq:012X} {cmatch or ""}): {labs}')

# I3b: do the CLASS-table row ids (0x6075B0D1..0x6075B1D2) appear in section 171?
print('=' * 72)
print('I3b) 0x6075-class-row ids in anchor[171]?')
for lo, hi, lab in [(0x6075B0D1, 0x6075B1E0, 'CLASS rows')]:
    found = []
    for q in range(0x6075B0D15679, 0x6075B1D30000, 1):
        pass  # too many; instead scan section for (q>>32)==0x6075 & b5==0x56/0x60 style
    cnt = 0
    for i in range(0, len(b) - 6):
        if b[i + 5] == 0x60 and b[i + 1] == 0x56:
            hi32 = int.from_bytes(b[i + 2:i + 6], 'little')
            if 0x6075B09C <= hi32 <= 0x6075B2D7:
                found.append((hex(i), f'{hi32:08X}', hex(int.from_bytes(b[i:i+6], 'little'))))
                cnt += 1
    print(f'  {lab}: {cnt} occurrences sample={found[:12]}')
