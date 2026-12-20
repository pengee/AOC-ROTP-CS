# r141 OFFLINE CENSUS (6/3): StartingStats row geometry + pool-body decode + validation.
#  G1: anchor[289]/[290]/[291] full rows: [u64 design id][u64 refA][u64 refB] geometry,
#      all 18 rows printed.
#  G2: the refA/refB TARGETS: dump raw bytes at (a) the value AS file offset, (b) store-
#      relative (STORE_START + v), (c) section-region-relative - whichever region the
#      deltas (+0x26) tile. Print the pointed windows + hunt stat ids + f32 values.
#  G3: validation vs the boonthug capture (Bard on Kaelar): H3 primary six = STR 30,
#      DEX 30, CON 30, INT 30, WIS 60, MEN 36 (BaseCharacterStatOps op0..op5 records
#      0x634D499C567C/7A/7B/7F/7D/7E). The Bard CLASS row + Kaelar RACE row must explain
#      those numbers.
#  G4: StartingEquipment: every file location of the name (record body vs chain), the
#      bodies' keyed headers if any.
#  G5: universal-skill refs -> names: windows in the Skill table (anchor[271]) around
#      each of the 8 refs; fallback: any printable within 120B of the id in ANY section.
import struct, os, re, json, bisect

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
OUT = r'D:/DEV/AOC/AOC-ROTP-CS/Debugging/output'
data = open(P, 'rb').read()
STORE_START = 129008505
ANCH = json.load(open(os.path.join(OUT, 'r141_sections.json')))['anchor']
def anchor(idx):
    a = ANCH[idx]
    return int(a['typeHash'], 16), int(a['off']), int(a['size']), int(a['count'])

CLASS_ROWS = {'Ranger': 0x62CEC1ED5678, 'Bard': 0x62CEC20F5679, 'Cleric': 0x62CEC23A567A,
              'Fighter': 0x62CEC256567B, 'Rogue': 0x62CEC312567C, 'Summoner': 0x62CEC3A3567D,
              'Tank': 0x62CEC4A1567E, 'Mage': 0x62CEC52C567F}
STAT_IDS = {0x634D499C567C: 'STR', 0x634D499C567A: 'DEX', 0x634D499C567B: 'CON',
            0x634D499C567F: 'INT', 0x634D499C567D: 'WIS', 0x634D499C567E: 'MEN',
            0x634D4A1D5689: 'h3-30?', 0x634D4A1D5686: 'h3-42?'}

# ---------------- G1: StartingStats tables geometry ----------------
print('=' * 72); print('G1) StartingStats table rows')
rows_by_tbl = {}
for aidx, lab in [(289, 'BASE'), (290, 'CLASS'), (291, 'RACE')]:
    th, off, size, cnt = anchor(aidx)
    b = data[off:off + size]
    print(f'--- {lab} anchor[{aidx}] th={th:016X} off={off} size={size} cnt={cnt}')
    rows = []
    for i in range(0, size - 6):
        if b[i + 1] == 0x56 and b[i + 5] == 0x60:
            q = int.from_bytes(b[i:i + 6], 'little')
            if (q >> 32) & 0xFFFFFFFF == 0x6075:   # 0x6075xxxx family
                # row-local scan +8..+44 for u32 pool pointers
                refs = []
                for j in range(i + 6, min(i + 44, size - 4)):
                    v = struct.unpack_from('<I', b, j)[0]
                    if 0xC00000 <= v <= 0xC60000 or 0x1C0000 <= v <= 0x1D0000 or 0x140000 <= v <= 0x141000:
                        refs.append((j - i, hex(v)))
                rows.append((i, q, refs))
    for i, q, refs in rows:
        print(f'  row @{i:#04x} id={q:012X} u32refs={refs}')
    rows_by_tbl[lab] = [(i, q, [int(v, 16) for _, v in refs]) for i, q, refs in rows]
    print(f'  full section hex:')
    for j in range(0, size, 32):
        seg = b[j:j+32]
        print('    %04x %s' % (j, seg.hex(' ')))

# ---------------- G2: interpret the refs ----------------
print('=' * 72); print('G2) ref target probes')
def dump(lo, ln, label):
    if lo < 0 or lo >= len(data):
        print(f'  {label}: offset {lo} out of range'); return
    seg = data[lo:lo+ln]
    sec = next((a['aidx'] for a in ANCH if a['off'] <= lo < a['off'] + a['size']), None)
    print(f'  {label} @{lo:#x} (in anchor {sec}):')
    for j in range(0, len(seg), 16):
        row = seg[j:j+16]
        print('    %08x %s  %s' % (lo+j, row.hex(' '), ''.join(chr(c) if 32 <= c < 127 else '.' for c in row)))

for lab in ('BASE', 'CLASS', 'RACE'):
    for i, q, refs in rows_by_tbl.get(lab, [])[:2]:
        for r in refs:
            dump(r, 80, f'{lab} id={q:012X} ref')

# stat-id search near pool candidates: where in the file does stat id 0x634D499C567C sit
# with 6-byte form AND a float 30.0 within 16B?
pat = struct.pack('<Q', 0x0000634D499C567C)[:6]
hits = [m.start() for m in re.finditer(re.escape(pat), data)]
print(f'  0x634D499C567C(6B) file hits: {len(hits)}')
def near_f32(h, want=(30.0, 60.0, 36.0), win=24):
    out = []
    for off in range(h - win, h + win - 4):
        if 0 <= off < len(data) - 4:
            v = struct.unpack_from('<f', data, off)[0]
            if v in want:
                out.append((off - h, v))
    return out
for h in hits:
    nf = near_f32(h)
    sec = next((a['aidx'] for a in ANCH if a['off'] <= h < a['off'] + a['size']), None)
    if nf:
        print(f'    @{h} sec={sec} f32 nearby: {nf}')

# ---------------- G3: fixture validation data ----------------
print('=' * 72); print('G3) boonthug fixture primary stats (from BaseCharacterStatOps.cs)')
for rec, bits, lab in [(0x0000634D499C567C, 0x41F00000, 'op0'), (0x0000634D499C567A, 0x41C00000, 'op1'),
                       (0x0000634D499C567B, 0x41C00000, 'op2'), (0x0000634D499C567F, 0x41F00000, 'op3'),
                       (0x0000634D499C567D, 0x42700000, 'op4'), (0x0000634D499C567E, 0x42100000, 'op5')]:
    print(f'  {lab}: record {rec:012X} f32={struct.unpack("<f", struct.pack("<I", bits))[0]}')

# ---------------- G4: StartingEquipment bodies ----------------
print('=' * 72); print('G4) StartingEquipment')
k = 0
locs = []
while True:
    k = data.find(b'_StartingEquipment', k)
    if k < 0:
        break
    locs.append(k)
    k += 1
print(f'  "_StartingEquipment" file hits: {len(locs)}; range {hex(min(locs))}..{hex(max(locs))}')
insec = [l for l in locs if l < STORE_START]
print(f'  below store start (section region): {len(insec)}')
# the names chain ONE window (already dumped). Check for an equipment-ish table keyed by
# the CHAIN names: search for 'Mage_StartingEquipment' exact occurrences count:
for nmv in (b'Mage_StartingEquipment', b'Bard_StartingEquipment'):
    print(f'  {nmv.decode()}: {data.count(nmv)} occurrences')

# ---------------- G5: universal skill names ----------------
print('=' * 72); print('G5) universal-skill ref naming')
uni = {'Bard': 0x5429E4BFDB512A84, 'Cleric': 0x0000619281D956AD, 'Fighter': 0x620E5A965678,
       'Rogue': 0x5429E53CDF930126, 'Summoner': 0x5429E526AF120B24, 'Tank': 0x00006192820256AE,
       'Mage': 0x00006192747B5679}
th71, off71, size71, cnt71 = anchor(271)
b71 = data[off71:off71 + size71]
for cls, sid in uni.items():
    pats = [struct.pack('<Q', sid), struct.pack('<Q', sid)[:6]]
    found = []
    for pat in pats:
        for m in re.finditer(re.escape(pat), b71):
            lo = max(0, m.start() - 120)
            toks = re.findall(rb'[A-Za-z][A-Za-z0-9_]{3,50}', b71[lo:m.start()])
            found.append((hex(m.start()), toks[-3:]))
    print(f'  {cls} skill {sid:016X}: in Skill-sec(anchor271): {found[:3]}')
# generic: for each, dump +-96B at the SECOND file hit (first hit = the class row)
for cls, sid in uni.items():
    pat = struct.pack('<Q', sid)
    hits = [m.start() for m in re.finditer(re.escape(pat), data)]
    h = hits[-1] if hits else None
    if h:
        seg = data[h-96:h+48]
        toks = re.findall(rb'[A-Za-z][A-Za-z0-9_]{3,50}', seg)
        sec = next((a['aidx'] for a in ANCH if a['off'] <= h < a['off'] + a['size']), None)
        print(f'  {cls} {sid:016X}: hits={[hex(x) for x in hits]} sec(last)={sec} toks={toks[-6:]}')
