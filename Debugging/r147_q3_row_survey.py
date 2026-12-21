#!/usr/bin/env python
# r147_q3_row_survey.py -- every (row x cell) word in the sec242 race->def map resolved through
# the sec241 def table and sec243 record table. Question answered: does ANY row anywhere offer
# a complete female-Renkai chain (def -> record 0x5429E41084630004 -> meshset 0x5429E5A513B40001)?
# Input: CacheDB.dbc (READ-ONLY). Run: python -I -X utf8 r147_q3_row_survey.py
import struct, re

DBC = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
O241, S241 = 96975549, 7964
O242, S242 = 96983513, 10756
O243, S243 = 96994269, 26716
MARKER = bytes.fromhex('602ccc3ff651330a')
TMS  = 0x0FAE7661DAE434A9
TPRT = 0x2DCF0D49CC6F97E9
T91B = 0x091B45DFDD30B696
TDEF = 0x4895EF6DE5B8ACEE
T55A0 = 0x55A077F5C133D504
KAEM_PARTS = {0x6259A78E567B, 0x6259A71B5679, 0x6259A75C567A}
RENF_REC  = 0x5429E41084630004   # record embedding real RenF-rt meshset
RENF_MS   = 0x5429E5A513B40001   # meshset guid the client logs for RenF (attempt-4 log)
CELLS = ['KaeM','KaeF','VaeM','VaeF','DunM','DunF','NikM','NikF','RenM','RenF',
         'VekM','VekF','EmpM','EmpF','PyrM','PyrF','TulM','TulF']

def isid(q):
    return ((q >> 48) == 0 and 0x620000000000 <= q <= 0x64FFFFFFFFFF) or (q >> 48) == 0x5429

data = open(DBC, 'rb').read()
Q = lambda b, o: struct.unpack_from('<Q', b, o)[0]
b241 = data[O241:O241+S241]; b242 = data[O242:O242+S242]; b243 = data[O243:O243+S243]

# ---- sec243 records: own -> (meshset, parts) ----
recs, pos = [], 0
while True:
    m = b243.find(MARKER, pos)
    if m < 0: break
    pos = m + 1
    if m + 0x20 > len(b243) or Q(b243, m+0x18) != TMS: continue
    recs.append([m, Q(b243, m+0x10)])
bounds = [r[0] for r in recs] + [len(b243)]
REC = {}
for i, (m, ms) in enumerate(recs):
    lo, hi = m + 0x20, bounds[i+1]
    parts = [Q(b243, lo+mm.start()-8) for mm in
             re.finditer(re.escape(struct.pack('<Q', TPRT)), b243[lo:hi])]
    own = None
    for d in (0x24, 0x20):
        if m >= d and isid(Q(b243, m-d)):
            nxt = Q(b243, m-d+8)
            if (d == 0x24 and nxt == 0) or (d == 0x20 and (nxt & 0xFFFFFFFF) < 0x8000000):
                own = Q(b243, m-d); break
    if own: REC[own] = (ms, parts)

# ---- sec241 defs: own -> emb ----
DEF = {}
for mm in re.finditer(re.escape(struct.pack('<Q', TDEF)), b241):
    t = mm.start()
    emb = Q(b241, t-8)
    for d in (0x20, 0x24, 0x18, 0x28, 0x2c, 0x14):
        h = t - d
        if h < 8: continue
        if isid(Q(b241, h)) and Q(b241, h+8) == 0 and Q(b241, h+0x10) < 0x80000000:
            DEF.setdefault(Q(b241, h), emb); break

def classify(w):
    """Resolve a map cell word down the chain; returns human-readable class."""
    if w == 0:
        return 'zero -> client falls back to builtin template body'
    emb = DEF.get(w)
    if emb is None:
        return '!! word is NOT a sec241 def own-id -> runtime lookup would fail'
    if emb == 0x62A0F22F5678:
        return 'shared-builtin template record (KaeM-flavored body)'
    ms, parts = REC.get(emb, (0, []))
    if ms == RENF_MS:
        return '*** REAL RenF chain: record %016X -> meshset RenF-rt' % emb
    if set(parts) == KAEM_PARTS:
        return 'KaeM-part-triplet clone (record %016X, meshset %016X)' % (emb, ms)
    return 'record %016X -> meshset %016X, parts %s' % (emb, ms, ' '.join(f'{p:012X}' for p in parts))

# ---- the survey ----
assert S242 == 28*0x180 + 4, S242
print('sec242: 28 records x stride 0x180; slots at rec+0x07 stride 0x14; self-id at rec+0x16F\n')
bad_type = 0
for k in range(28):
    base = k*0x180
    selfid = Q(b242, base+0x16F)
    words = [Q(b242, base+0x07+0x14*i) for i in range(18)]
    for i in range(18):
        t = Q(b242, base+0x07+0x14*i+8)
        if t != T55A0: bad_type += 1
    nz = sum(1 for w in words if w)
    print(f'=== row {k:2} self={selfid:016X} nonzero-cells={nz}/18')
    # compact: group identical classification for non-Ren cells
    interesting = []
    for i, w in enumerate(words):
        c = classify(w)
        if i == 9 or 'REAL' in c or 'NOT' in c or 'clone' in c:
            interesting.append((i, w, c))
    # print all cells compactly
    for i, w in enumerate(words):
        print(f'   slot{i:2} {CELLS[i]:5} {w:016X}  {classify(w)}' if i in (8, 9) else
              f'   slot{i:2} {CELLS[i]:5} {w:016X}')
print(f'\nslot type-hash violations (must be 0): {bad_type}')

# verdicts
print('\n=== VERDICT TABLE: slot9 (RenF) across rows ===')
for k in range(28):
    w = Q(b242, k*0x180 + 0x07 + 0x14*9)
    print(f'  row {k:2} self={Q(b242, k*0x180+0x16F):016X} slot9={w:016X} -> {classify(w)}')
print('\nAny cell ANYWHERE resolving to the real RenF record/meshset:')
hits = []
for k in range(28):
    for i in range(18):
        w = Q(b242, k*0x180 + 0x07 + 0x14*i)
        emb = DEF.get(w)
        if emb == RENF_REC or REC.get(emb, (0, []))[0] == RENF_MS:
            hits.append((k, CELLS[i], w))
print('  ', hits if hits else 'NONE -> row-swap cannot deliver real RenF; lever must be cell-word choice itself')
