# r143 BAR ROUND (2026-12-20): SEC24 per-class template row re-verification for the curated
# bar composition + SEC43 trait-ref TYPE VERIFICATION (bar AbilityId expects ABILITY-typed
# ids; the census says the SEC43 stage refs are SKILL-typed - prove or exclude).
#
# Self-contained: builds the anchor typeHash table from the dbc itself (the r141 census law:
# QQQI [typeHash|off|size|count] x368 anchored via 0xB93D5E4BADCBD1A), so it runs in ANY
# checkout without the r141 output intermediates.
#
# Run:  python -I -X utf8 Debugging\r143_bar_sec24.py     (from the worktree root)
# Out:  stdout + Debugging/output/r143_bar_sec24.txt
import struct, os, re, json, io, sys

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
OUTDIR = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'output')
os.makedirs(OUTDIR, exist_ok=True)
data = open(P, 'rb').read()

ABILITY_TH = 0x198CB7F1DD552CB7   # ABILITY design table (bar AbilityId domain)
SKILL_TH   = 0x04224F3ACCDD26A6   # Skill table anchor[271], 80 rows (SEC43 stage refs domain)
SEC24_TH   = 0x7B15E94E64DC37E7   # anchor[24]: per-class template pair table, 25 rows
CLASS_ROWS = {'Ranger': 0x62CEC1ED5678, 'Bard': 0x62CEC20F5679, 'Cleric': 0x62CEC23A567A,
              'Fighter': 0x62CEC256567B, 'Rogue': 0x62CEC312567C, 'Summoner': 0x62CEC3A3567D,
              'Tank': 0x62CEC4A1567E, 'Mage': 0x62CEC52C567F}

# catalog (sec161-lineage NAMES = UNVERIFIED labels; id presence + classKey via the
# keyed-header law = wire-proven). src/Aoc.Server/SeedData/abilities.json is committed.
ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
cat = {}
ab = json.load(open(os.path.join(ROOT, 'src', 'Aoc.Server', 'SeedData', 'abilities.json')))
for row in ab['abilities']:
    if row.get('designGuid'):
        g = row['designGuid']
        g = int(g, 16) if isinstance(g, str) else int(g)
        cat[g] = (row['classKey'], row.get('name'), row.get('displayName'))

def anchor_table():
    pat = struct.pack('<Q', 0xB93D5E4BADCBD1A)
    hits = [m.start() for m in re.finditer(re.escape(pat), data)]
    n = len(data)
    def ok(ent):
        if ent + 32 > n:
            return False
        th, off, size, cnt = struct.unpack_from('<QQQI', data, ent)
        return th != 0 and 0 < off < n and 0 < size <= n and off + size <= n and 0 < cnt < 10_000_000
    for h in hits:
        start = h
        while start - 32 >= 64 and ok(start - 32):
            start -= 32
        ents, i = [], start
        while ok(i):
            th, off, size, cnt = struct.unpack_from('<QQQI', data, i)
            ents.append({'aidx': len(ents), 'typeHash': th, 'off': off, 'size': size, 'count': cnt})
            i += 32
        if len(ents) > 50:
            return ents
    return []

buf = io.StringIO()
def echo(*a):
    s = ' '.join(str(x) for x in a)
    print(s); buf.write(s + '\n')

ASECS = anchor_table()
echo('anchor table: %d sections' % len(ASECS))
for th, want in [(SEC24_TH, 24), (SKILL_TH, 271), (0x2B2122875FCEE9FA, 43)]:
    got = [a['aidx'] for a in ASECS if a['typeHash'] == th]
    echo('  typeHash %016X at anchor idx %s (want %d)' % (th, got, want))

# ---------------- G1: SEC24 rows, ABILITY refs in FILE ORDER ----------------
a24 = next(a for a in ASECS if a['typeHash'] == SEC24_TH)
b24 = data[a24['off']:a24['off'] + a24['size']]
echo('')
echo('G1) SEC24 rows (anchor[24] th %016X size=%d count=%d) - ability refs in row order' %
     (SEC24_TH, a24['size'], a24['count']))
keypos = []
for m in re.finditer(rb'\x56', b24):
    i = m.start() - 1
    if i < 0 or i + 6 > a24['size']:
        continue
    if b24[i + 5] in (0x62, 0x63, 0x64):
        q = int.from_bytes(b24[i:i + 6], 'little')
        if 0x620000000000 <= q <= 0x64FFFFFFFFFF:
            keypos.append((i, q))
ends = sorted([i + 6 for i, q in keypos if q in CLASS_ROWS.values()])
inv = {q: c for c, q in CLASS_ROWS.items()}
pat_ab = struct.pack('<Q', ABILITY_TH)
prev = 0
rowsets = {}
for e in ends:
    q = int.from_bytes(b24[e - 6:e], 'little')
    seg = b24[prev:e]
    abils = [struct.unpack_from('<Q', seg, m.start() - 8)[0]
             for m in re.finditer(re.escape(pat_ab), seg)]
    cls = inv.get(q, '?')
    echo('  ROW key=%012X (%s) len=%d seg=[%x:%x] abilities=%d' % (q, cls, e - prev, prev, e, len(abils)))
    for k, g in enumerate(abils):
        c = cat.get(g)
        echo('    [%d] %016X  %s  in_catalog=%s' % (k, g,
             ('%s:%s' % (c[0], c[1])) if c else 'name-unknown',
             c is not None))
    rowsets.setdefault(cls, []).append((prev, abils))
    prev = e

# template-identity check: which class rows are byte-identical copies of the Mage rows?
echo('')
echo('G2) row-set identity (byte-identical segs share the ability list):')
sig = {}   # ability-tuple -> list of "Class@segStart"
for cls, rows in rowsets.items():
    for (start, abils) in rows:
        if abils:
            sig.setdefault(tuple(abils), []).append('%s@%x' % (cls, start))
for k, (ids, rows) in enumerate(sig.items()):
    echo('  distinct set %d (%d ids): rows %s' % (k, len(ids), rows))

# ---------------- G3: SEC43 trait-skill refs: SKILL-typed, NOT ABILITY-typed ----------------
echo('')
echo('G3) SEC43 stage refs type check (ABILITY table 0x198CB7F1DD552CB7 vs Skill 0x04224F3ACCDD26A6):')
# the ABILITY section is NOT in the anchor table (the anchor=header-1 skip law) - use the header table
nsec = struct.unpack_from('<I', data, 20)[0]
assert nsec == 369, 'section count %d' % nsec
secs, cum = [], 11864
off = 56
for k in range(nsec):
    fg = data[off:off + 16]
    _, size, _, count = struct.unpack_from('<IIII', data, off + 16)
    mid8 = struct.unpack_from('<Q', fg, 4)[0]
    secs.append({'hidx': k, 'typeId': mid8, 'off': cum, 'size': size, 'count': count})
    off += 32
    cum += size
sec43 = ['0x5429E4BFDB512A84', '0x0000619281D956AD', '0x5429E53CDF930126', '0x5429E526AF120B24',
         '0x00006192820256AE', '0x00006192747B5679', '0x0000620E5A965678', '0x5429E45B7A3008DB',
         '0x5429E45B794608D8']
h_ab = next(s for s in secs if s['typeId'] == ABILITY_TH)
h_sk = next(a for a in ASECS if a['typeHash'] == SKILL_TH)
echo('  ABILITY section: header idx %d off=%d size=%d count=%d' % (h_ab['hidx'], h_ab['off'], h_ab['size'], h_ab['count']))
echo('  Skill section:   anchor idx %d off=%d size=%d count=%d' % (h_sk['aidx'], h_sk['off'], h_sk['size'], h_sk['count']))
bab = data[h_ab['off']:h_ab['off'] + h_ab['size']]
bsk = data[h_sk['off']:h_sk['off'] + h_sk['size']]
# also the SEC24 Mage-template ability ids for the POSITIVE control (they are ABILITY-typed refs)
mage_ctl = ['0x608AC39A5678', '0x5429E3D7E44E0000']
for h in sec43 + ['---ctl---'] + mage_ctl:
    if h == '---ctl---':
        echo('  -- positive control: SEC24 Mage-template ids --')
        continue
    v = int(h, 16)
    pk = struct.pack('<Q', v)
    hits_sk = [m.start() for m in re.finditer(re.escape(pk), bsk)]
    hits_ab = [m.start() for m in re.finditer(re.escape(pk), bab)]
    ths = set()
    for blob, hs in ((bsk, hits_sk), (bab, hits_ab)):
        for o in hs:
            if o + 16 <= len(blob):
                ths.add('0x%016X' % struct.unpack_from('<Q', blob, o + 8)[0])
    echo('  %s: in-Skill-obj=%s in-ABILITY-obj=%s following-u64=%s catalog=%s' %
         (h, bool(hits_sk), bool(hits_ab), sorted(ths),
          cat.get(v) and ('%s:%s' % cat[v][:2]) or 'NOT-IN-catalog'))

open(os.path.join(OUTDIR, 'r143_bar_sec24.txt'), 'w', encoding='utf-8').write(buf.getvalue())
echo('')
echo('written: Debugging/output/r143_bar_sec24.txt')
