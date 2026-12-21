# r145 PROGRESSION-SEED dig 1/2 (FRAMES): regenerate the two geometry laws the extraction
# needs, worktree-relative (r141's scripts hard-write the main checkout's output dir - this
# one never does), and decode the curve-row framing end to end.
#
#  S1: rebuild BOTH section tables (r141_census_sections.py law) -> output/r141_sections.json
#      (same schema, so r141 scripts keep working against our tree) and PIN the curve-table
#      anchor: anchor[295] typeHash 0x61A95485CA13E0CE, 122 rows @ 101,683,428 (census r141 s6).
#  S2: re-dump the F5 sample window (curve id 0x5429E6F082140000 @ secrel 0xeb8e) so the
#      [id][pool ptr][count][keyframes] framing is verifiable from this script alone.
#  S3: locate every named record of the leveling-seed family (Adventuring_*, Base_Kill_XP,
#      Base_Quest_XP, Experience_LevelDiff_*, *_LevelUpCurve ...) by EXACT framed match
#      ([u32 len][name+NUL][u32 size][payload], the dbc_dump r52 law; the store is NOT a
#      single linear run) -> output/r145_records.json.
#  S4: the record->row join: what inside each named record addresses the anchor[295] row
#      (decimal design id text? raw u64? expression $#th:obj$ reference?).
#  S5: the pool-pointer probe (F5 sample pool ptr 0x00C49635) - where the keyframes live.
#  S6: full anchor[295] row scan under the framed row law (family-u64 id candidates).
#
# READ-ONLY on the dbc; all artifacts under THIS tree's Debugging/output.
# Usage: python -I -X utf8 Debugging\r145_prog_frames.py
import struct, os, re, json

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, 'output')
P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'

CURVE_TH = 0x61A95485CA13E0CE
data = open(P, 'rb').read()
print('dbc size: %d bytes' % len(data))

# ---------------- S1: section tables (r141_census_sections.py law) ----------------
def header_table():
    n = struct.unpack_from('<I', data, 20)[0]
    assert n == 369, 'section count %d' % n
    secs, cum = [], 11864
    off = 56
    for k in range(n):
        fg = data[off:off + 16]
        _, size, _, count = struct.unpack_from('<IIII', data, off + 16)
        mid8 = struct.unpack_from('<Q', fg, 4)[0]
        secs.append({'hidx': k, 'typeId': mid8, 'off': cum, 'size': size, 'count': count})
        off += 32
        cum += size
    assert off == 11864
    return secs, cum

HSECS, STORE_START = header_table()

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
            ents.append({'aidx': len(ents), 'entry_off': i, 'typeHash': th,
                         'off': off, 'size': size, 'count': cnt})
            i += 32
        if len(ents) > 50:
            return ents
    return []

ASECS = anchor_table()
print('anchor typeHash table: %d sections; record store starts @%d' % (len(ASECS), STORE_START))

a295 = ASECS[295]
print('S1 PIN anchor[295]: th=0x%016X off=%d size=%d count=%d' %
      (a295['typeHash'], a295['off'], a295['size'], a295['count']))
assert a295['typeHash'] == CURVE_TH, 'anchor[295] typeHash moved'
assert a295['off'] == 101_683_428 and a295['count'] == 122, 'anchor[295] geometry moved'
h_by_off = {(s['off'], s['size']): s['hidx'] for s in HSECS}
print('S1 anchor[295] header idx =', h_by_off.get((a295['off'], a295['size'])))
os.makedirs(OUT, exist_ok=True)
json.dump({'header': [{**s, 'typeId': '0x%016X' % s['typeId']} for s in HSECS],
           'anchor': [{**a, 'typeHash': '0x%016X' % a['typeHash'],
                       'hidx': h_by_off.get((a['off'], a['size']))} for a in ASECS]},
          open(os.path.join(OUT, 'r141_sections.json'), 'w'))

b5 = data[a295['off']:a295['off'] + a295['size']]

# ---------------- S2: F5 sample window ----------------
k = b5.find(struct.pack('<Q', 0x5429E6F082140000))
print('\nS2 sample curve id 0x5429E6F082140000 at secrel %s (abs %d):' % (hex(k), a295['off'] + k))
for i in range(max(0, k - 16), min(len(b5), k + 112), 16):
    row = b5[i:i + 16]
    print('    %06x  %s' % (i, row.hex(' ')))
# field-level read of the F5 frame (id @k):
print('    id=u64@%#x  zero8=%r  poolptr=u32@%#x(%d)  f14=u32(%d)  f18=u32(%d) f1c=u32(%d)' % (
    k, b5[k + 8:k + 16], k + 16, struct.unpack_from('<I', b5, k + 16)[0],
    struct.unpack_from('<I', b5, k + 20)[0], struct.unpack_from('<I', b5, k + 24)[0],
    struct.unpack_from('<I', b5, k + 28)[0]))

# ---------------- S3: named records of the leveling-seed family ----------------
# Record framing (r141 F5 / dbc_dump r52 law): [u32 len][name+NUL][u32 size][payload].
# The store is NOT one linear run from STORE_START (dbc_dump chains regex candidates);
# so each family name is located by its exact framed occurrence (len prefix + NUL + size).
names_of_interest = [
    'Adventuring_LevelUpCurve', 'Adventuring_HourPerLevelCurve',
    'Adventuring_BaseXP_T1', 'Adventuring_BaseXP_T2', 'Adventuring_BaseXP_T3',
    'Adventuring_BaseXP_T1_Novice', 'Base_Kill_XP', 'Base_Quest_XP', 'Base_HPTarg',
    'Gathering_LevelUpCurve', 'Crafting_LevelUpCurve', 'Processing_LevelUpCurve',
    'Weapon_LevelUpCurve',
    'Experience_LevelDiff_Monster', 'Experience_LevelDiff_Quest',
]
for extra in ('Experience_LevelDiff_Pvp', 'Experience_LevelDiff'):
    names_of_interest.append(extra)

def find_records(nm):
    """All framed record offsets for exact name nm (F5 law: [u32 len][name+NUL][u32 size])."""
    b = nm.encode('ascii') + b'\x00'
    pat = struct.pack('<I', len(b)) + b
    res = []
    k = data.find(pat)
    while k >= 0:
        psz = struct.unpack_from('<I', data, k + 4 + len(b))[0]
        poff = k + 8 + len(b)
        if psz <= len(data) - poff:
            res.append((k, poff, psz))
        k = data.find(pat, k + 1)
    return res

recs = {}
for nm in names_of_interest:
    hits = find_records(nm)
    if hits:
        recs[nm] = hits
print('\nS3 leveling-seed family records located: %d / %d' % (len(recs), len(names_of_interest)))
dump = {}
for nm in sorted(recs):
    for j, (off, poff, psz) in enumerate(recs[nm]):
        pay = data[poff:poff + min(psz, 512)]
        key = nm if len(recs[nm]) == 1 else '%s#%d' % (nm, j)
        dump[key] = {'rec_off': off, 'poff': poff, 'size': psz, 'payload_hex': pay.hex()}
        txt = None
        try:
            t = pay.rstrip(b'\x00').decode('ascii')
            if t and all(9 <= ord(c) < 127 for c in t):
                txt = t
        except Exception:
            pass
        print('  %-42s off=%-10d size=%-5d %s' % (key, off, psz,
              ('txt=%r' % txt[:96]) if txt else pay[:72].hex(' ')))
json.dump(dump, open(os.path.join(OUT, 'r145_records.json'), 'w'), indent=1)

# ---------------- S4: the record -> anchor[295] row join ----------------
print('\nS4 join decode:')
joined, unjoined = {}, []
for nm in sorted(dump):
    pay = bytes.fromhex(dump[nm]['payload_hex'])
    hits = []
    try:
        t = pay.rstrip(b'\x00').decode('ascii')
    except Exception:
        t = ''
    for m in re.finditer(r'\b(\d{10,20})\b', t):
        q = int(m.group(1)) & 0xFFFFFFFFFFFFFFFF
        if struct.pack('<Q', q) in b5:
            hits.append(('dec-in-%d' % m.start(), q))
    if len(pay) >= 8:
        q = struct.unpack_from('<Q', pay, 0)[0]
        if struct.pack('<Q', q) in b5:
            hits.append(('u64@0', q))
    for i in range(0, len(pay) - 8, 4):
        q = struct.unpack_from('<Q', pay, i)[0]
        if (q >> 48) in (0x5429, 0x542A) and struct.pack('<Q', q) in b5:
            hits.append(('u64@%d' % i, q))
    uniq = sorted(set(hits), key=lambda x: str(x))
    if uniq:
        joined[nm] = [(kind, '%016X' % q) for kind, q in uniq]
    else:
        unjoined.append(nm)
    print('  %-42s %s' % (nm, uniq[:4] if uniq else 'NO DIRECT CURVE ID (payload=%r)' % (pay[:48],)))
print('S4 joined %d / %d; unjoined: %s' % (len(joined), len(dump), unjoined))
json.dump({'joined': joined, 'unjoined': unjoined},
          open(os.path.join(OUT, 'r145_join.json'), 'w'), indent=1)

# ---------------- S5: the pool-pointer probe ----------------
# F5: sample row pool ptr 0x00C49635 (=12,883,509). Probe interpretations: (a) raw global file
# offset, (b) offset inside the STORE (record store base), (c) offset inside the section.
pp = struct.unpack_from('<I', b5, k + 16)[0]
print('\nS5 pool ptr %d (%#x) probes:' % (pp, pp))
for label, base in (('global', 0), ('store', STORE_START), ('section', a295['off'])):
    tgt = base + pp
    if 0 <= tgt < len(data):
        print('  %-8s @%-10d : %s' % (label, tgt, data[tgt:tgt + 64].hex(' ')))
        try:
            t = data[tgt:tgt + 96]
            ts = re.match(rb'[\x20-\x7e]{4,96}', t)
            if ts:
                print('           txt: %r' % ts.group(0)[:96])
        except Exception:
            pass
# interpret (a) as [count u32][f32 x n]?
tail = data[pp:pp + 40]
u = struct.unpack_from('<I', tail, 0)[0]
fs = struct.unpack_from('<7f', tail, 4)
print('  global interpretation [u32 %d][f32 x7]: %s' % (u, ['%g' % f for f in fs]))
# also dump what is at the row itself AFTER the count field, read as f32 from k+30..k+58
fs2 = [struct.unpack_from('<f', b5, k + 30 + 4 * i)[0] for i in range(7)]
print('  inline-at-k+30 as 7 x f32: %s' % ['%g' % f for f in fs2])

# ---------------- S6: full anchor[295] row scan under the framed row law ----------------
# Candidate rows: every 0x5429/0x542A-top u64 in the section with the F5 frame shape:
# [id u64][u64 0][poolptr u32 < 129,008,505][u32 f14][u32 count 1..64][u32 f1c]
print('\nS6 row scan of anchor[295] (%d bytes):' % len(b5))
cands = []
pos = 0
while pos + 32 <= len(b5):
    q = struct.unpack_from('<Q', b5, pos)[0]
    if (q >> 48) in (0x5429, 0x542A):
        zero8 = b5[pos + 8:pos + 16] == b'\x00' * 8
        if zero8:
            ppv, f14, cnt, f1c = struct.unpack_from('<IIII', b5, pos + 16)
            shape = ppv < STORE_START and 1 <= cnt <= 64 and f1c in (0, 1, 2, 0x10000, 0x430000)
            cands.append((pos, q, ppv, f14, cnt, f1c, shape))
            pos += 16
            continue
    pos += 1
print('  family-u64+zero8 candidates: %d (shape-pass: %d)' %
      (len(cands), sum(1 for c in cands if c[6])))
for c in cands[:24]:
    print('   secrel %#08x id=%016X pool=%-9d f14=%-10d cnt=%-4d f1c=%#x %s' %
          (c[0], c[1], c[2], c[3], c[4], c[5], 'OK' if c[6] else ''))
