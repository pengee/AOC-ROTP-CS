# r141 OFFLINE CENSUS (3/3): decode passes on the pass-2 leads.
#  D1: anchor[9] (th 0x18A787E74EF46378) - the table carrying ALL 8 class row keys:
#      geometry, strings, exact class-id positions, 0x63-stat-tail count with the CORRECT
#      prefilter (bytes[4:6] == 56 63), and the 88-byte windows around each class id.
#  D2: SEC43 class rows: full row hex from key to key (16 rows) + the shared 0x62D14D5B567A
#      reference; SEC24 pair rows: name-framed walk + hex heads (what maps to the class id).
#  D3: stat table anchor[2]: pair every 6-byte row-key tail (0x63xx family, tail 56) with
#      its nearest FText display name (window +-400B) -> stat id -> NAME map, verify
#      0x634D499C567C = Strength; then look for a 'Global Cool Down'-style stat row.
#  D4: the 99 EvalCurve objectIds: section attribution (6-byte tails) + nearest names;
#      Adventuring_LevelUpCurve / *_LevelUpCurve record payloads (xp curve data?) + the
#      AutoUnlock/level-gate sweep (per-class unlock tables).
import struct, os, re, json, bisect

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
OUT = r'D:/DEV/AOC/AOC-ROTP-CS/Debugging/output'
data = open(P, 'rb').read()
ANCH = json.load(open(os.path.join(OUT, 'r141_sections.json')))['anchor']
def anchor(idx):
    a = ANCH[idx]
    return int(a['typeHash'], 16), int(a['off']), int(a['size']), int(a['count'])

CLASS_ROWS = {'Ranger': 0x62CEC1ED5678, 'Bard': 0x62CEC20F5679, 'Cleric': 0x62CEC23A567A,
              'Fighter': 0x62CEC256567B, 'Rogue': 0x62CEC312567C, 'Summoner': 0x62CEC3A3567D,
              'Tank': 0x62CEC4A1567E, 'Mage': 0x62CEC52C567F}
STR = re.compile(rb'[\x20-\x7e]{4,120}')

def hexwin(lo, ln, base_label=''):
    b = data[lo:lo + ln]
    for i in range(0, len(b), 16):
        row = b[i:i + 16]
        print('    %08X  %s  %s' % (lo + i, row.hex(' '), ''.join(chr(c) if 32 <= c < 127 else '.' for c in row)))

# ---------------- D1: anchor[9] ----------------
print('=' * 72); print('D1) anchor[9] (class-id carrier table)')
th9, off9, size9, cnt9 = anchor(9)
print(f'  th={th9:016X} off={off9} size={size9} count={cnt9}')
b9 = data[off9:off9 + size9]
s9 = sum(1 for m in STR.finditer(b9))
print(f'  printable(4+) strings in body: {s9}')
for m in list(STR.finditer(b9))[:10]:
    print('    str @%#x %r' % (m.start(), m.group(0)[:100]))
# exact class-id positions
pos = {}
for c, q in CLASS_ROWS.items():
    pat = struct.pack('<Q', q)[:6]
    pos[c] = [m.start() for m in re.finditer(re.escape(pat), b9)]
print('  class id positions:', {c: [hex(x) for x in v[:6]] for c, v in pos.items()})
# correct 0x63-tail stat reference count: bytes[4:6] == 56 63 (design ids ...56xx, high 0x63)
n5663 = [m.start() for m in re.finditer(rb'\x56\x63', b9)]
print(f'  byte-pair 56 63 (stat-tail family 0x63xx56xx) hits: {len(n5663)}')
# ALSO check tails of the other observed stat families: 0x6372/0x631F/0x634D/0x6357/0x636B
from collections import Counter
famc = Counter()
for m in re.finditer(rb'\x56[\x62\x63\x64]', b9):
    lo = m.start() - 4
    if lo < 0:
        continue
    q = int.from_bytes(data[off9 + lo:off9 + lo + 6], 'little')
    famc[(q >> 32) & 0xFFFF] += 1
print('  6-byte-id high16 histogram (top 15):', famc.most_common(15))
# window around the Bard id
if pos['Bard']:
    p = pos['Bard'][0]
    print(f'  window around Bard id @{p:#x}:')
    hexwin(off9 + p - 48, 128)

# ---------------- D2: SEC43 rows + SEC24 pairs ----------------
print('=' * 72); print('D2) SEC43 class rows / SEC24 pair rows')
thx, offx, sizex, cntx = anchor(43)
bx = data[offx:offx + sizex]
marks = []
for c, q in CLASS_ROWS.items():
    for m in re.finditer(re.escape(struct.pack('<Q', q)[:6]), bx):
        marks.append((m.start(), c))
marks.sort()
print(f'  class-row key marks: {[(c, hex(o)) for o, c in marks]}')
print('  row hex from key to key (8 display rows):')
for i, (o, c) in enumerate(marks):
    end = marks[i + 1][0] if i + 1 < len(marks) else sizex
    seg = bx[o:min(end, o + 900)]
    print(f'  --- row {c} @{o:#x} len={end - o}')
    print('      ', seg[:120].hex(' '))
    # float probes: every f32 in the row that is a "plausible stat" 1..500
    floats = []
    for j in range(0, len(seg) - 4):
        v = struct.unpack_from('<f', seg, j)[0]
        if v == v and 1.0 <= v <= 500.0 and abs(v - round(v)) < 1e-6:
            floats.append((hex(j), int(v)))
    print('      int-valued f32s:', floats[:24])

# shared id 0x62D14D5B567A x16 - where relative to each row?
sh = struct.pack('<Q', 0x62D14D5B567A)[:6]
shpos = [m.start() for m in re.finditer(re.escape(sh), bx)]
print(f'  0x62D14D5B567A positions: {[hex(p) for p in shpos]}')

# SEC24 pair rows: name-framed walk (r139 walk_records law)
thy, offy, sizey, cnty = anchor(24)
def walk_records(lo, hi):
    recs, off = [], lo
    while off + 8 <= hi:
        nameLen = struct.unpack_from('<I', data, off)[0]
        if 2 <= nameLen <= 200 and off + 4 + nameLen + 4 <= hi:
            raw = data[off + 4:off + 4 + nameLen]
            if raw[-1] == 0 and all(0x20 <= c < 0x7F for c in raw[:-1]):
                size = struct.unpack_from('<I', data, off + 4 + nameLen)[0]
                payload = off + 8 + nameLen
                if payload + size <= hi and size < 200000:
                    recs.append((off, raw[:-1].decode('ascii'), payload, size))
                    off = payload + size
                    continue
        break
    return recs
recs24 = walk_records(offy, offy + sizey)
print(f'  PAIR sec24 name-framed records: {len(recs24)} (cnt={cnty})')
for roff, name, payload, psize in recs24:
    seg = data[payload:payload + min(psize, 96)]
    ids = []
    for o in range(0, min(psize, 4000) - 6):
        q = int.from_bytes(data[payload + o:payload + o + 6], 'little')
        if ((q >> 32) & 0xFFFF) == 0x6256:   # 6-byte design id, high bytes 56 62
            ids.append((hex(o), '%012X' % q))
    print(f'   rec name={name!r} size={psize} ids={ids[:12]}')
    print('      head:', seg[:64].hex(' '))

# ---------------- D3: stat id -> display name pairing ----------------
print('=' * 72); print('D3) STAT TABLE anchor[2] key->name pairing')
th2, off2, size2, cnt2 = anchor(2)
b2 = data[off2:off2 + size2]
# collect key marks: 6-byte tails 0x63 family (bytes[4:6]=56 63) and 0x62/0x64 neighbours
marks2 = []
for m in re.finditer(rb'\x56[\x62\x63]', b2):
    lo = m.start() - 4
    if lo < 0:
        continue
    q = int.from_bytes(b2[lo:lo + 6], 'little')
    marks2.append((lo, q))
# collect display strings (words only, first line of description style)
strs2 = [(m.start(), m.group(0).decode('ascii', 'replace')) for m in STR.finditer(b2)]
sp = [o for o, _ in strs2]
def nearest_str_before(o, maxgap=600):
    k = bisect.bisect_left(sp, o) - 1
    if k >= 0 and o - sp[k] <= maxgap:
        return strs2[k]
    return None
def nearest_str_after(o, maxgap=600):
    k = bisect.bisect_left(sp, o)
    if k < len(strs2) and strs2[k][0] - o <= maxgap:
        return strs2[k]
    return None
pairs = {}
for lo, q in marks2:
    nm_ = nearest_str_before(lo) or nearest_str_after(lo)
    if nm_:
        # first line / short label only
        lab = nm_[1].split('*')[0][:60]
        pairs.setdefault(q, []).append((hex(lo), lab))
print(f'  key marks: {len(marks2)}; keys with a name nearby: {len(pairs)}')
known = {0x0000634D499C567C: 'STR', 0x0000634D499C567A: 'DEX', 0x0000634D499C567B: 'CON',
         0x0000634D499C567F: 'INT', 0x0000634D499C567D: 'WIS', 0x0000634D499C567E: 'MEN'}
for k, want in known.items():
    p = pairs.get(k)
    print(f'  wire stat {want} {k:012X}: {p[:2] if p else "NO PAIR"}')
# dump ALL named stat keys whose nearest name looks like a short stat label
stat_rows = []
for q, ps in sorted(pairs.items()):
    for o, lab in ps[:1]:
        stat_rows.append((q, o, lab))
stat_rows.sort()
print(f'  distinct named keys: {len(stat_rows)} (dump of labels <= 28 chars, first 200)')
shortrows = [(q, o, lab) for q, o, lab in stat_rows if len(lab) <= 28]
for q, o, lab in shortrows[:200]:
    print(f'    {q:012X} @{o} {lab!r}')
json.dump([[q, lab] for q, o, lab in stat_rows], open(os.path.join(OUT, 'r141_stat_keynames.json'), 'w'))
# the big question: a 'Global Cool Down' stat row?
cdrows = [(q, lab) for q, lab in ((q, lab) for q, o, lab in stat_rows) if re.search(r'cool|gcd|haste|recast', lab, re.I)]
print(f'  stat rows w/ cool|gcd|haste|recast: {cdrows}')

# ---------------- D4: curves + level gates ----------------
print('=' * 72); print('D4) CURVES + LEVEL GATES')
CURVE_TH = 0x61A95485CA13E0CE
curve_ids = set()
_cpre = re.escape(b'$#' + str(CURVE_TH).encode() + b':')
for m in re.finditer(_cpre, data):
    m2 = re.match(rb'(-?\d+)\$', data[m.end():m.end() + 30])
    if m2:
        curve_ids.add(int(m2.group(1)) & 0xFFFFFFFFFFFFFFFF)
print(f'  curve objectIds: {len(curve_ids)}; sample raw: ' +
      ' '.join(f'{q:016X}' for q in sorted(curve_ids)[:8]))
# how many end in the design-id 56xx family?
fam = Counter((q >> 32) & 0xFFFF for q in curve_ids)
print(f'  curve id high16 histogram (top): {fam.most_common(10)}')
# record payloads of the *_LevelUpCurve names
recs = open(os.path.join(OUT, 'dbc', 'records.tsv'), encoding='utf-8').read().splitlines()
rec_map = {}
for l in recs:
    pr = l.split('\t')
    if len(pr) >= 4:
        rec_map[pr[1]] = (int(pr[0]), int(pr[2]), int(pr[3]))
for n in ['Adventuring_LevelUpCurve', 'Adventuring_HourPerLevelCurve', 'Weapon_LevelUpCurve',
          'Gathering_LevelUpCurve', 'Crafting_LevelUpCurve', 'Processing_LevelUpCurve']:
    if n in rec_map:
        off, poff, size = rec_map[n]
        print(f'  rec {n!r} off={off} poff={poff} size={size}')
        print('    head:', data[poff:poff + min(size, 96)].hex(' '))
        pr = re.sub(rb'[^\x20-\x7e]', b'.', data[poff:poff + min(size, 200)]).decode()
        print('    txt :', pr[:180])
    else:
        print(f'  rec {n!r}: NOT in store names')
# the curve records' ids: search the 6-byte tails of these record names' neighbours? The
# curve design ids referenced by EvalCurve are raw u64 - find WHICH section keys them:
tailset = {}
for q in curve_ids:
    v6 = struct.pack('<Q', q)[:6]
    if q >> 40 in (0x62, 0x63, 0x64, 0x65):
        tailset[q] = v6
print(f'  curve ids in design family (6-byte-tailable): {len(tailset)}')
# attribute to sections
attrib = {}
for a in ANCH:
    th_, off_, size_, cnt_ = int(a['typeHash'], 16), int(a['off']), int(a['size']), int(a['count'])
    if size_ > 30_000_000:
        continue
    blob = data[off_:off_ + size_]
    for q, v6 in tailset.items():
        c = blob.count(v6)
        if c:
            attrib.setdefault(q, []).append((a['aidx'], c))
hit = {q: v for q, v in attrib.items() if v}
print(f'  curve ids located in >=1 section: {len(hit)}/{len(tailset)}')
for q in list(sorted(hit))[:20]:
    print(f'    curve {q:012X} sections(aidx): {hit[q][:6]}')
# level-gate / auto-unlock sweep
for pat in [rb'AutoUnlock', rb'Auto.?Purchas', rb'FreeUnlock', rb'(?i)unlock.?at.?level',
            rb'AdventuringLevel', rb'GetLevel\(', rb'\$Level:', rb'SkillPoints', rb'(?i)level ?reward']:
    hits = [m.start() for m in re.finditer(pat, data)]
    ex = ''
    if hits:
        ex = repr(re.sub(rb'[^\x20-\x7e]', b'.', data[max(0, hits[0]-30):hits[0]+60]).decode())
    print(f'  sweep {pat!r}: {len(hits)} hits  {ex[:110]}')
