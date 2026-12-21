#!/usr/bin/env python
# r147_q2_record_autopsy.py -- full autopsy of the keyed RenF record chain vs complete records.
# Input: CacheDB.dbc (READ-ONLY). Run: python -I -X utf8 r147_q2_record_autopsy.py
#
# Stores (identified by typeHash, offsets from r130 prescan):
#   sec241 RGA-defs    th 0x55A077F5C133D504  off 96975549  len 7964
#   sec242 race->cell map th 0x23C75FB2DCB21FEE off 96983513 len 10756
#   sec243 RGA-records th 0x4895EF6DE5B8ACEE  off 96994269  len 26716
#   sec276 MeshSets    th 0x0FAE7661DAE434A9  off 101231073 len 3528
# Ref-type tokens inside sec243 records:
#   0x0FAE7661DAE434A9 meshset-ref | 0x2DCF0D49CC6F97E9 PART-ref | 0x091B45DFDD30B696 AUX-ref
import struct, re, os

DBC = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
O241, S241 = 96975549, 7964
O242, S242 = 96983513, 10756
O243, S243 = 96994269, 26716
O276, S276 = 101231073, 3528
MARKER = bytes.fromhex('602ccc3ff651330a')
TMS  = 0x0FAE7661DAE434A9
TPRT = 0x2DCF0D49CC6F97E9
T91B = 0x091B45DFDD30B696
T276 = 0x25B83C02EDCE3D11
TDEF = 0x4895EF6DE5B8ACEE

# runtime meshset GUIDs from the attempt-4 client log (MeshSet name oracle) + design-side ids
RUN = {0x625988E45679:'KaeM-rt', 0x62BB11D156BD:'VekF-rt', 0x62B1A0BF568E:'RenM-rt',
       0x5429E5A513B40001:'RenF-rt', 0x5429E6ED98BC0000:'RenF-alt(keyed-chain meshset)'}
KAEM_PARTS = {0x6259A78E567B, 0x6259A71B5679, 0x6259A75C567A}

def isid(q):
    return ((q >> 48) == 0 and 0x620000000000 <= q <= 0x64FFFFFFFFFF) or (q >> 48) == 0x5429

data = open(DBC, 'rb').read()
assert len(data) == 144085052, len(data)
b241 = data[O241:O241+S241]; b242 = data[O242:O242+S242]
b243 = data[O243:O243+S243]; b276 = data[O276:O276+S276]
Q = lambda b,o: struct.unpack_from('<Q', b, o)[0]
D = lambda b,o: struct.unpack_from('<I', b, o)[0]

# ---------- sec243: the 22 RGA records (mst token is the discriminator, NOT id-family) ----------
recs = []
pos = 0
while True:
    m = b243.find(MARKER, pos)
    if m < 0: break
    pos = m + 1
    if m + 0x20 > len(b243): continue
    if Q(b243, m+0x18) != TMS: continue
    ms = Q(b243, m+0x10)
    own, own_at = None, None
    for d in (0x24, 0x20):                    # own-id sits at marker-0x24 or -0x20 (header len varies)
        if m >= d and isid(Q(b243, m-d)):
            nxt = Q(b243, m-d+8)
            if (d == 0x24 and nxt == 0) or (d == 0x20 and (nxt & 0xFFFFFFFF) < 0x8000000):
                own, own_at = Q(b243, m-d), -d
                break
    if own is None and m >= 0x20 and isid(Q(b243, m-0x20)):   # relaxed fallback
        own, own_at = Q(b243, m-0x20), -0x20
    recs.append({'m': m, 'own': own, 'own_at': own_at, 'meshset': ms})
bounds = [r['m'] for r in recs] + [len(b243)]
for i, r in enumerate(recs):
    lo, hi = r['m'] + 0x20, bounds[i+1]
    r['parts'], r['aux'] = [], []
    for tt, key in ((TPRT,'parts'), (T91B,'aux')):
        for mm in re.finditer(re.escape(struct.pack('<Q', tt)), b243[lo:hi]):
            r[key].append(Q(b243, lo + mm.start() - 8))
print(f'sec243: {len(recs)} RGA records (mst-token framed)')
for r in recs:
    tag = RUN.get(r['meshset'], '')
    kae = ' <KaeM-part-triplet>' if set(r['parts']) == KAEM_PARTS else ''
    print(f"  m@{r['m']:#06x} own={(r['own'] or 0):016X}{'' if r['own'] else '(no hdr)'} meshset={r['meshset']:016X} {tag:28s} "
          f"parts={len(r['parts'])} aux={len(r['aux'])}{kae}")
    for p in r['parts']: print(f'      PART {p:016X}')

# ---------- sec241: defs, robust head framing ----------
print('\nsec241: defs (own-id @ TDEF-site-0x20, head validated by [own][0][ptr] triple)')
defs = {}   # emb243 -> list of (head, own)
for mm in re.finditer(re.escape(struct.pack('<Q', TDEF)), b241):
    t = mm.start()
    if t < 0x28: continue
    emb = Q(b241, t-8)
    head, own = None, None
    for d in (0x20, 0x24, 0x18, 0x28, 0x2c, 0x14):   # scan candidate head offsets
        h = t - d
        if h < 8: continue
        if isid(Q(b241, h)) and Q(b241, h+8) == 0 and Q(b241, h+0x10) < 0x80000000:
            head, own = h, Q(b241, h); break
    defs.setdefault(emb, []).append((head, own))
for emb in sorted(defs):
    rr = next((r for r in recs if r['own'] == emb), None)
    ms = f" meshset={rr['meshset']:016X} {RUN.get(rr['meshset'],'')}" if rr else ' <NO 243 RECORD>'
    print(f'  emb={emb:016X}{ms}  <- defs own=' + ', '.join(f'{o:016X}@{h:#x}' for h, o in defs[emb]))

# ---------- sec276: meshset groups (7 T276 entries + self-id entry w/ type=0) ----------
toks = [mm.start() for mm in re.finditer(re.escape(struct.pack('<Q', T276)), b276)]
groups = []
for gi in range(0, len(toks), 7):
    tk = toks[gi:gi+7]
    if len(tk) != 7: break
    members = [Q(b276, o-8) for o in tk]
    last = tk[6]
    msid = None
    for d in (0x10, 0x0C, 0x12):              # self id after 7th entry (pad placement varies)
        q = Q(b276, last+d)
        if isid(q): msid = q; break
    groups.append({'e0': tk[0]-8, 'members': members, 'self': msid})
print(f'\nsec276: {len(groups)} meshset groups')
for gi, g in enumerate(groups):
    tag = RUN.get(g['self'] or 0, '')
    nz = sum(1 for m in g['members'] if m)
    selfs = f'{g["self"]:016X}' if g['self'] is not None else '???'
    print(f'  g{gi:02d}@{g["e0"]:#05x} self={selfs} {tag:26s} nz={nz} ' +
          ' '.join(f'{m:016X}' for m in g['members']))

def gshow(gi, label):
    g = groups[gi]
    print(f'\n  {label}: self={g["self"]:016X} members=' + ' '.join(f'{m:016X}' for m in g['members']))

# group diffs: KaeM-rt (self=625988E45679), RenF-rt, RenF-alt
idx = {g['self']: gi for gi, g in enumerate(groups) if g['self'] in RUN}
for nm in ('KaeM-rt', 'RenF-rt', 'RenF-alt(keyed-chain meshset)'):
    if nm in idx: gshow(idx[nm], nm)
if 'KaeM-rt' in idx and 'RenF-alt(keyed-chain meshset)' in idx:
    a, b = groups[idx['KaeM-rt']], groups[idx['RenF-alt(keyed-chain meshset)']]
    diff = [(i, x, y) for i, (x, y) in enumerate(zip(a['members'], b['members'])) if x != y]
    print('  KaeM-rt vs keyed-chain group member diffs:', [(i, f'{x:016X}->{y:016X}') for i, x, y in diff] or 'IDENTICAL')

# ---------- targeted chains ----------
print('\n=== chain autopsies ===')
for r in recs:
    if r['own'] in (0x5429E6ACC4DB011C, 0x5429E41084630004):
        print(f"RECORD own={r['own']:016X} meshset={r['meshset']:016X} {RUN.get(r['meshset'],'')}")
        print(f'   parts={" ".join(f"{p:016X}" for p in r["parts"])}')
        print(f'   aux  ={" ".join(f"{a:016X}" for a in r["aux"])}')

# orphan probe: does the real-RenF def own-id appear anywhere in the map store / full file?
def probe(v):
    pat = struct.pack('<Q', v)
    hits = [m.start() for m in re.finditer(re.escape(pat), data)]
    where = {}
    for h in hits:
        if   O241 <= h < O241+S241: k = 'sec241'
        elif O242 <= h < O242+S242: k = 'sec242'
        elif O243 <= h < O243+S243: k = 'sec243'
        elif O276 <= h < O276+S276: k = 'sec276'
        else: k = 'other'
        where[k] = where.get(k, 0) + 1
    return where
KEYED = 0x5429E5A50AFD0007
for nm, v in [('real-RenF rec id 5429E41084630004', 0x5429E41084630004),
              ('creator def own 637CE709567A (embeds real RenF)', 0x637CE709567A),
              ('world def own 62A9B57F5678 (embeds RenM-rt)', 0x62A9B57F5678),
              ('world def own 62BB0DE656A9 (embeds VekF-rt)', 0x62BB0DE656A9),
              ('keyed def own AFD0007', KEYED),
              ('KaeM part 62598DDC567F', 0x62598DDC567F),
              ('RenF-alt member E6EC56460004', 0x5429E6EC56460004),
              ('template rec 62A0F22F5678', 0x62A0F22F5678)]:
    print(f'probe {nm}: {probe(v)}')
