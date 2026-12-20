# r141 OFFLINE CENSUS (4/3): corrected decodes.
#  E1: SEC43 with the TRAILING-KEY law (row = bytes ending at its 6-byte key): per class -
#      row length, FText keys, the typed design ref (obj u64 + type u64) and every
#      [u64 obj][u64 type] pair whose type matches a KNOWN table typeId (Skill/SkillRank/
#      ABILITY/Stat/Curve...) -> per-class starting grants.
#  E2: SEC24 pair table: the 8 per-class id positions +-80B windows + typed refs.
#  E3: stat table anchor[2] with the CORRECT key law: 6-byte design ids (tail 56xx family:
#      bytes[1]==0x56, bytes[5] in 62/63/64), row name = nearest PRECEDING ASCII (the
#      trailing-key row law) -> full stat id -> display label map; verify STR/DEX/... ;
#      hunt cool/haste/health/mana/endurance rows.
#  E4: corrected cross-section co-occurrence: sections containing class ids, counted
#      0x63/0x62-family ids (correct pattern) + size -> real candidate lists.
#  E5: CURVES: the 99 EvalCurve objectIds (0x5429 family, FULL u64) per-section counts;
#      dump the record-store chain window [141880000..141900000] to enumerate the FULL
#      curve-name index; hex around one curve id to see the (x,y) point layout.
import struct, os, re, json, bisect
from collections import Counter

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
# known table typeIds (header mid8; also seen inline): from LevelingDesignMaps/constants/exporter
TYPE_IDS = {
    0x198CB7F1DD552CB7: 'ABILITY', 0x04224F3ACCDD26A6: 'Skill', 0x434767EE0D8559EC: 'SkillRank',
    0x4A74AE5ED850DC97: 'Stat(anchor2)', 0x61A95485CA13E0CE: 'Curve(EvalCurve)',
    0x3F1A6C08E92A3FC8: 'Formula(EvalFormula)', 0x63A6AF225CFDC9AD: 'Equation(EvalEquation)',
    0x2EDE5E9038C1BC65: 'Effect(anchor3)', 0x32F75D59D9DBA70D: 'Hit', 0x552DA894372B685C: 'Term(GetTerm)',
    0x2B2122875FCEE9FA: 'ClassRow(SEC43)', 0x7B15E94E64DC37E7: 'Pair(SEC24)',
    0x030FB117541C5ABD: 'SharedAppearanceInfo', 0x4895EF6DE5B8ACEE: 'RaceGenderAppearance',
    0x55A077F5C133D504: 'RGA2', 0xB93D5E4BADCBD1A: 'UCharacterInfo',
    0x76FE702D98FD1ADB: 'Node-ish(57)', 0x398B1C016570DFDB: 'sec268-ish',
}

def typed_refs(blob, lo_base):
    """all [u64 obj][u64 type] where type is a known table typeId -> (offset, obj, typename)"""
    out = []
    for tpe, nmv in TYPE_IDS.items():
        pat = struct.pack('<Q', tpe)
        for m in re.finditer(re.escape(pat), blob):
            o = m.start()
            if o >= 8:
                obj = struct.unpack_from('<Q', blob, o - 8)[0]
                out.append((o - 8, obj, nmv))
    out.sort()
    return out

# ---------------- E1: SEC43 rows, trailing-key alignment ----------------
print('=' * 72); print('E1) SEC43 rows (row data precedes its trailing key)')
thx, offx, sizex, cntx = anchor(43)
bx = data[offx:offx + sizex]
marks = []
for c, q in CLASS_ROWS.items():
    m = re.search(re.escape(struct.pack('<Q', q)[:6]), bx)
    marks.append((m.start(), c))
# the 8 *Stage rows: find remaining 6-byte ids at row ends - list ids that end a ~row:
# gather ALL family-62 id marks with the corrected law
id_marks = []
for m in re.finditer(rb'\x56', bx):
    i = m.start() - 1
    if i < 0 or i + 6 > sizex:
        continue
    if bx[i + 5] == 0x62:
        q = int.from_bytes(bx[i:i + 6], 'little')
        id_marks.append((i, q))
print(f'  family-0x62 design ids (corrected law): {[(hex(o), "%012X" % q) for o, q in id_marks]}')
# rows = boundaries at key+6: row k = (prev key end .. this key end]
key_ends = sorted([o + 6 for o, c in marks]) + [sizex]
prev = 0
allb = sorted(set(key_ends))
# insert ALL id_marks as candidate row ends to also split the Stage rows
ends = sorted(set([o + 6 for o, q in id_marks]))
segs = []
prev = 0
for e in ends:
    if e > prev:
        segs.append((prev, e))
        prev = e
print(f'  {len(segs)} segments split at family-62 id ends; rows w/ class keys:')
cnames = {o: c for o, c in marks}
for s, e in segs:
    keyq = int.from_bytes(bx[e - 6:e], 'little')
    lab = cnames.get(e - 6, '')
    seg = bx[s:e]
    texts = re.findall(rb'[A-Za-z][A-Za-z0-9_]{3,40}', seg)
    texts = [t.decode() for t in texts if not t.startswith((b'\x00',))]
    refs = typed_refs(seg, 0)
    print(f'  ROW end={e:#06x} key={keyq:012X} {("CLASS:" + lab) if lab else "stage?"} len={e-s}')
    print(f'      texts: {texts[:12]}')
    print(f'      typed refs: {[(o, "%016X" % ob, tn) for o, ob, tn in refs]}')

# ---------------- E2: SEC24 windows ----------------
print('=' * 72); print('E2) SEC24 pair rows')
thy, offy, sizey, cnty = anchor(24)
by = data[offy:offy + sizey]
for c, q in CLASS_ROWS.items():
    pat = struct.pack('<Q', q)[:6]
    for m in re.finditer(re.escape(pat), by):
        o = m.start()
        if 400 < o < 6000 or o > 12000:   # the per-pair-row positions (skip the two dense lists)
            seg = by[max(0, o - 80):o + 14]
            refs = typed_refs(by, 0)
            nearrefs = [r for r in refs if abs(r[0] - o) < 200]
            print(f'  {c} @{o:#x}:')
            print('     ', seg.hex(' '))
            if nearrefs:
                print('      nearby typed refs:', [(hex(r0), '%016X' % ob, tn) for r0, ob, tn in nearrefs])

# ---------------- E3: stat table key->name (correct law) ----------------
print('=' * 72); print('E3) STAT anchor[2] trailing-key decode')
th2, off2, size2, cnt2 = anchor(2)
b2 = data[off2:off2 + size2]
ids2 = []
for m in re.finditer(rb'\x56', b2):
    i = m.start() - 1
    if i < 0 or i + 6 > size2:
        continue
    hi = b2[i + 5]
    if hi in (0x62, 0x63, 0x64):
        q = int.from_bytes(b2[i:i + 6], 'little')
        if 0x620000000000 <= q <= 0x64FFFFFFFFFF:
            ids2.append((i, q))
# dedupe overlapping (same id appears in cross-ref lists too): keep positions
print(f'  design-id marks (b1=56, b5 in 62/63/64): {len(ids2)}')
# row names: nearest preceding ASCII run >= 4 printable, gap <= 500
asc = [(m.start(), m.group(0).decode('ascii', 'replace')) for m in re.finditer(rb'[\x20-\x7e]{4,140}', b2)]
apos = [a[0] for a in asc]
def near_before(o, maxgap=500):
    k = bisect.bisect_left(apos, o) - 1
    if k >= 0 and o - apos[k] <= maxgap:
        return asc[k]
    return None
named_keys = {}
for o, q in ids2:
    s = near_before(o + 6)
    if s and re.match(r'^[A-Za-z][A-Za-z0-9 \'.,%\-]+$', s[1]) and not s[1].startswith('/'):
        prevv = named_keys.get(q)
        if prevv is None or abs(s[0] - o) < abs(prevv[0] - prevv[2]):
            named_keys[q] = (s[0], s[1], o)
known = {0x0000634D499C567C: 'STR', 0x0000634D499C567A: 'DEX', 0x0000634D499C567B: 'CON',
         0x0000634D499C567F: 'INT', 0x0000634D499C567D: 'WIS', 0x0000634D499C567E: 'MEN'}
print('  wire stat key resolution:')
for k, want in known.items():
    v = named_keys.get(k)
    print(f'    {want} {k:012X}: {repr(v[1][:60]) if v else "UNPAIRED"}')
labels = sorted(named_keys.items())
print(f'  named keys: {len(labels)}; SHORT labels (candidate stat names):')
shorts = [(q, v[1]) for q, v in labels if len(v[1]) <= 30]
for q, lab in shorts:
    print(f'    {q:012X}  {lab!r}')
json.dump([[q, lab] for q, lab in shorts], open(os.path.join(OUT, 'r141_stat_shortnames.json'), 'w'))
cd = [(q, lab) for q, lab in shorts if re.search(r'cool|haste|recast|gcd', lab, re.I)]
print(f'  cool/haste/recast stat rows: {cd}')

# ---------------- E4: corrected co-occurrence ----------------
print('=' * 72); print('E4) corrected class-id x 63-family co-occurrence per section')
row62 = {c: struct.pack('<Q', q)[:6] for c, q in CLASS_ROWS.items()}
print('  aidxC typeHash              size     cnt   classIds  stat63ids(56..63)   note')
for a in ANCH:
    th_, off_, size_, cnt_ = int(a['typeHash'], 16), int(a['off']), int(a['size']), int(a['count'])
    if size_ > 60_000_000:
        continue
    blob = data[off_:off_ + size_]
    has = [c for c, p in row62.items() if p in blob]
    if not has:
        continue
    n63 = 0
    for m in re.finditer(rb'\x56', blob):
        i = m.start() - 1
        if i >= 0 and i + 6 <= size_ and blob[i + 5] == 0x63 and 0x630000000000 <= int.from_bytes(blob[i:i+6], 'little') <= 0x63FFFFFFFFFF:
            n63 += 1
    print(f'  [{a["aidx"]:3}] {th_:016X} {size_:>9} {cnt_:>6}  {len(has):>6}  {n63:>10}   {has[:8]}')

# ---------------- E5: curves ----------------
print('=' * 72); print('E5) CURVE table + name chain')
CURVE_TH = 0x61A95485CA13E0CE
curve_ids = set()
_cpre = re.escape(b'$#' + str(CURVE_TH).encode() + b':')
for m in re.finditer(_cpre, data):
    m2 = re.match(rb'(-?\d+)\$', data[m.end():m.end() + 30])
    if m2:
        curve_ids.add(int(m2.group(1)) & 0xFFFFFFFFFFFFFFFF)
# full-u64 presence per section
per_sec = Counter()
samples = {}
for a in ANCH:
    off_, size_ = a['off'], a['size']
    blob = data[off_:off_ + min(size_, 30_000_000)]
    c = 0
    first = None
    for q in curve_ids:
        pat = struct.pack('<Q', q)
        k = blob.find(pat)
        if k >= 0:
            c += 1
            if first is None:
                first = (q, k)
    if c:
        per_sec[a['aidx']] = c
        samples[a['aidx']] = first
print('  sections containing curve ids (full u64):', [(k, v, '%016X' % samples[k][0], hex(samples[k][1])) for k, v in per_sec.most_common(8)])
# curve-name chain window from the record store
recs = open(os.path.join(OUT, 'dbc', 'records.tsv'), encoding='utf-8').read().splitlines()
win = []
for l in recs:
    pr = l.split('\t')
    if len(pr) >= 4:
        try:
            o = int(pr[0])
        except ValueError:
            continue
        if 141880000 <= o <= 141900000:
            win.append((o, pr[1]))
win.sort()
print(f'  record-store chain window 141880000..141900000: {len(win)} names')
for o, n in win:
    print(f'    {o}  {n[:90]!r}')
