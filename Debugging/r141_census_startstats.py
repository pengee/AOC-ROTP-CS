# r141 OFFLINE CENSUS (5/3): decode the STARTING-STATS/STARTING-EQUIPMENT discovery +
# full SEC24 pair-row table + SEC43 per-class Skill refs + curve table geometry.
#  F1: StartingStats/Class/Race + *_StartingEquipment record-store records: design ids
#      (decimal tail -> hex), payload bytes, section attribution (who KEYS these ids).
#  F2: full SEC24 row decode (trailing-key law): per row the ABILITY u64s, Stat refs,
#      class key, f32/f64 fields -> name abilities via SeedData/abilities.json designGuid.
#  F3: resolve the stat ids riding SEC24 (0x5429E4778C77030C / 0x5429E671574D01B4) inside
#      the stat table (anchor 2) to display names.
#  F4: name the 8 SEC43 per-class Skill refs (nearest record-store name / expr context).
#  F5: curve table anchor[295]: row geometry + locate 'Adventuring_LevelUpCurve' data.
import struct, os, re, json, bisect
from collections import Counter

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
OUT = r'D:/DEV/AOC/AOC-ROTP-CS/Debugging/output'
ROOT = os.path.normpath(os.path.join(OUT, '..', '..'))
data = open(P, 'rb').read()
ANCH = json.load(open(os.path.join(OUT, 'r141_sections.json')))['anchor']
def anchor(idx):
    a = ANCH[idx]
    return int(a['typeHash'], 16), int(a['off']), int(a['size']), int(a['count'])

ABILITY_TH = 0x198CB7F1DD552CB7
STAT_TH = 0x4A74AE5ED850DC97
SKILL_TH = 0x04224F3ACCDD26A6
CURVE_TH = 0x61A95485CA13E0CE
CLASS_ROWS = {'Ranger': 0x62CEC1ED5678, 'Bard': 0x62CEC20F5679, 'Cleric': 0x62CEC23A567A,
              'Fighter': 0x62CEC256567B, 'Rogue': 0x62CEC312567C, 'Summoner': 0x62CEC3A3567D,
              'Tank': 0x62CEC4A1567E, 'Mage': 0x62CEC52C567F}

# abilities.json catalog: designGuid -> (classKey, name, displayName)
cat = {}
try:
    ab = json.load(open(os.path.join(ROOT, 'src', 'Aoc.Server', 'SeedData', 'abilities.json')))
    for row in ab['abilities']:
        if row.get('designGuid'):
            cat[int(row['designGuid'], 16)] = (row['classKey'], row.get('name'), row.get('displayName'))
except Exception as e:
    print('catalog load failed:', e)
def aname(g):
    v = cat.get(g)
    return f'{v[0]}:{v[1]}({v[2]})' if v else '?'

recs = open(os.path.join(OUT, 'dbc', 'records.tsv'), encoding='utf-8').read().splitlines()
rec_map = {}
for l in recs:
    pr = l.split('\t')
    if len(pr) >= 4:
        rec_map[pr[1]] = (int(pr[0]), int(pr[2]), int(pr[3]))

# ---------------- F1: StartingStats records ----------------
print('=' * 72); print('F1) StartingStats / StartingEquipment records')
ss_re = re.compile(r'^(StartingStats(?:Class|Race)?_(\d+)|[A-Za-z]+_StartingEquipment)$')
ss = [(n, rec_map[n]) for n in rec_map if ss_re.match(n)]
ss.sort()
for n, (off, poff, size) in ss:
    m = ss_re.match(n)
    dec = int(m.group(2)) if m.group(2) else None
    hx = '%016X' % dec if dec else '-'
    payload = data[poff:poff + min(size, 80)]
    print(f'  {n:<38} off={off} size={size} decHex={hx}')
    print(f'      payload: {payload.hex(" ")}')
    # is the payload actual text?
    try:
        t = payload.rstrip(b'\x00').decode('ascii')
        if t and all(9 <= ord(c) < 127 for c in t):
            print(f'      txt: {t[:110]!r}')
    except Exception:
        pass
# section attribution: full u64 AND 6-byte tail
ids = [int(m.group(2)) for n, _ in ss if (m := ss_re.match(n)) and m.group(2)]
print(f'  {len(ids)} design ids; attribution per section (full u64 / 6B tail):')
attrib = {}
for a in ANCH:
    off_, size_ = a['off'], a['size']
    blob = data[off_:off_ + size_]
    fu = sum(1 for q in ids if struct.pack('<Q', q) in blob)
    tl = sum(1 for q in ids if struct.pack('<Q', q)[:6] in blob)
    if fu or tl:
        attrib[a['aidx']] = (fu, tl, int(a['typeHash'], 16), a['count'])
for k, v in sorted(attrib.items(), key=lambda kv: -(kv[1][0] + kv[1][1])):
    print(f'    anchor[{k:3}] th={v[2]:016X} cnt={v[3]} full64={v[0]} tail6={v[1]}')

# dump the biggest-attribution section's window around each StartingStatsClass id
best = max(attrib.items(), key=lambda kv: kv[1][0])[0] if attrib else None
if best is not None:
    thb, offb, sizeb, cntb = anchor(best)
    bb = data[offb:offb + sizeb]
    print(f'  --- windows in anchor[{best}] th={thb:016X} size={sizeb} cnt={cntb}:')
    for n, (off, poff, size) in ss:
        m = ss_re.match(n)
        if not (m and m.group(2)):
            continue
        q = int(m.group(2))
        k = bb.find(struct.pack('<Q', q))
        if k < 0:
            continue
        lo = max(0, k - 8)
        seg = bb[lo:k + 80]
        # parse pairs [u64 obj][u64 type] inside window
        refs = []
        for tpe, tn in ((ABILITY_TH, 'ABILITY'), (STAT_TH, 'Stat'), (SKILL_TH, 'Skill'), (CURVE_TH, 'Curve')):
            pat = struct.pack('<Q', tpe)
            for mm in re.finditer(re.escape(pat), bb[k:k + 200]):
                o = k + mm.start()
                obj = struct.unpack_from('<Q', bb, o - 8)[0]
                refs.append(('%+d' % (o - k - 8), '%016X' % obj, tn))
        print(f'    {n} @{k:#x}')
        print(f'      win: {bb[k-8:k+72].hex(" ")}')
        print(f'      refs: {refs[:10]}')

# ---------------- F2: SEC24 full row decode ----------------
print('=' * 72); print('F2) SEC24 pair table full rows')
th24, off24, size24, cnt24 = anchor(24)
b24 = data[off24:off24 + size24]
# row ends: family-62 keys + also rows without class key end where? find keys at 6-byte tails
keypos = []
for m in re.finditer(rb'\x56', b24):
    i = m.start() - 1
    if i < 0 or i + 6 > size24:
        continue
    if b24[i + 5] in (0x62, 0x63, 0x64):
        q = int.from_bytes(b24[i:i + 6], 'little')
        if 0x620000000000 <= q <= 0x64FFFFFFFFFF:
            keypos.append((i, q))
print(f'  family-62/63 id marks: {len(keypos)}')
# rows by trailing class keys
ends = sorted([i + 6 for i, q in keypos if q in CLASS_ROWS.values()])
inv = {q + 0: c for c, q in CLASS_ROWS.items()}
prev = 0
for e in ends:
    q = int.from_bytes(b24[e - 6:e], 'little')
    seg = b24[prev:e]
    abils = []
    pat = struct.pack('<Q', ABILITY_TH)
    for m in re.finditer(re.escape(pat), seg):
        obj = struct.unpack_from('<Q', seg, m.start() - 8)[0]
        abils.append(obj)
    stats = []
    pat = struct.pack('<Q', STAT_TH)
    for m in re.finditer(re.escape(pat), seg):
        obj = struct.unpack_from('<Q', seg, m.start() - 8)[0]
        after = struct.unpack_from('<d', seg, m.start() + 8)[0] if m.start() + 16 <= len(seg) else None
        stats.append(('%016X' % obj, after))
    print(f'  ROW(ends key {inv.get(q, "?")} {q:012X}) len={e-prev} @seg[{prev:#x}:{e:#x}]')
    print(f'      abilities ({len(abils)}): {[("%016X" % g) + ":" + aname(g) for g in abils[:14]]}')
    print(f'      stats: {stats[:4]}')
    # the tail after the last typed ref: raw hex tail 64B
    print(f'      tail64: {b24[e-64:e].hex(" ")}')
    prev = e

# ---------------- F3: names of the two SEC24 stat refs inside anchor[2] ----------------
print('=' * 72); print('F3) stat ref names')
th2, off2, size2, cnt2 = anchor(2)
b2 = data[off2:off2 + size2]
asc = [(m.start(), m.group(0).decode('ascii', 'replace')) for m in re.finditer(rb'[\x20-\x7e]{4,140}', b2)]
apos = [a[0] for a in asc]
def near_before(o, maxgap=600):
    k = bisect.bisect_left(apos, o) - 1
    if k >= 0 and o - apos[k] <= maxgap:
        return asc[k]
    return None
for sid in (0x5429E4778C77030C, 0x5429E671574D01B4, 0x5429E438212C021E, 0x5429E515B7CB0017):
    pat = struct.pack('<Q', sid)
    hits = [m.start() for m in re.finditer(re.escape(pat), b2)]
    nmv = near_before(hits[-1] + 8) if hits else None
    print(f'  stat {sid:016X}: {len(hits)} hits in anchor2; name@last: {nmv[1][:70]!r}' if nmv else
          f'  stat {sid:016X}: {len(hits)} hits in anchor2; no name')

# ---------------- F4: SEC43 per-class Skill refs context-naming ----------------
print('=' * 72); print('F4) SEC43 Skill-ref naming')
skill_ids = [0x5429E4BFDB512A84, 0x0000619281D956AD, 0x5429E53CDF930126, 0x5429E526AF120B24,
             0x00006192820256AE, 0x00006192747B5679, 0x5429E45B7A3008DB, 0x5429E45B794608D8,
             0x5429E45B78F608D5, 0x5429E45B775808CF, 0x5429E45B783408D2, 0x620E5A965678]
for sid in skill_ids:
    pat = struct.pack('<Q', sid)
    hits = [m.start() for m in re.finditer(re.escape(pat), data)]
    ex = ''
    for h in hits[:40]:
        # look for a printable token within 240B before
        pre = data[max(0, h - 240):h]
        toks = re.findall(rb'[A-Za-z][A-Za-z0-9_]{4,60}', pre)
        if toks:
            ex = toks[-1].decode()
            break
    print(f'  {sid:016X}: {len(hits)} hits file-wide; near-token: {ex!r}')

# ---------------- F5: curve table ----------------
print('=' * 72); print('F5) curve table anchor[295]')
th5, off5, size5, cnt5 = anchor(295)
b5 = data[off5:off5 + size5]
print(f'  th={th5:016X} size={size5} cnt={cnt5}')
# Adventuring_LevelUpCurve design id? find string, then 8B before/after
for sname in (b'Adventuring_LevelUpCurve', b'Base_Kill_XP', b'Player_Base_MaxHealth', b'Weapon_LevelUpCurve'):
    k = data.find(sname)
    while k >= 0:
        # the record framing: [u32 len][name+NUL][u32 size][payload]
        ln = struct.unpack_from('<I', data, k - 4)[0] if k >= 4 else 0
        if ln == len(sname) + 1:
            psz = struct.unpack_from('<I', data, k + len(sname) + 1)[0]
            pay = data[k + len(sname) + 5:k + len(sname) + 5 + min(psz, 64)]
            print(f'  {sname.decode()}: record@{k} size={psz} payload={pay[:56].hex(" ")}')
            try:
                t = pay.rstrip(b"\x00").decode('ascii')
                if t and all(9 <= ord(c) < 127 for c in t):
                    print(f'      txt: {t[:100]!r}')
            except Exception:
                pass
            break
        k = data.find(sname, k + 1)
# window at the first curve-id hit (from pass 4: 5429E6F082140000 @0xeb8e rel)
k = b5.find(struct.pack('<Q', 0x5429E6F082140000))
print(f'  sample curve id 5429E6F082140000 @{k:#x}:')
for i in range(max(0, k - 32), min(size5, k + 160), 16):
    row = b5[i:i + 16]
    f = struct.unpack_from('<d', b5, i)[0] if i + 8 <= size5 else None
    print('    %06x  %s  %s' % (i, row.hex(' '), ''))
