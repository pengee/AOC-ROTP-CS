# r145 PROGRESSiON-SEED dig 4 (ROWS): decode the XP-curve row layouts + build the FULL
# 122-row anchor[295] table with usage annotation.
#  R1: raw hex of the XP-family rows + controls (the +0x1A-count grid failed on them).
#  R2: layout-flexible keyframe decode: search +0x10..+0x40 for a u16 count whose 27-byte
#      f32 grid reads finite; record the winning offset per row.
#  R3: full expression payload for each XP-family curve (one example verbatim).
#  R4: the 122-row master table -> output/r145_curve_rows.json (id, secrel, count, keyframes,
#      EvalCurve site count, usage tokens).
import struct, os, re, json
from collections import defaultdict

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, 'output')
P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
CURVE_DEC = str(0x61A95485CA13E0CE)
data = open(P, 'rb').read()
SEC = json.load(open(os.path.join(OUT, 'r141_sections.json')))
ASECS = SEC['anchor']
a295 = next(a for a in ASECS if a['aidx'] == 295)
b5 = data[a295['off']:a295['off'] + a295['size']]

XP_ROWS = {'xpA(25/9/15 x132)': 0x106d0, 'xpB(x16)': 0x10700, 'xpC(x10)': 0x106a0,
           'xpD(x13)': 0x62d1, 'xpE(x10)': 0x11201, 'XpPerQuest': 0x148a6,
           'xpDelta': 0x10449, 'levelDeltaMult': 0x102f1,
           'CTRL count7': 0xeb8e, 'CTRL count50': 0x55e, 'CTRL count51': 0x5d46}
print('== R1: raw rows ==')
for nm, pos in XP_ROWS.items():
    seg = b5[pos:pos + 160]
    print('  %-18s secrel %#07x' % (nm, pos))
    for i in range(0, 160, 32):
        print('      %+04d  %s' % (i, seg[i:i + 32].hex(' ')))

def grid_decode(row):
    """Try count@+0x1A u16 with f32 grid at 0x25 step 27; else scan offsets.
       returns (count, vals, koff, coff)"""
    def attempt(coff, cnt):
        if not (1 <= cnt <= 64):
            return None
        vals = []
        for i in range(cnt):
            o = koff + 27 * i
            if o + 4 > len(row):
                return None
            vals.append(struct.unpack_from('<f', row, o)[0])
        if all(abs(v) < 1e9 for v in vals):
            return vals
        return None
    koff = 0x25
    cnt = struct.unpack_from('<H', row, 0x1A)[0]
    vals = attempt(koff, cnt)
    if vals is not None:
        return cnt, vals, koff, 0x1A
    for coff in range(0x10, 0x40, 2):
        cnt = struct.unpack_from('<H', row, coff)[0]
        for koff in (0x25, coff + 7, coff + 11, coff + 15):
            vals = attempt(koff, cnt)
            if vals is not None and cnt >= 2:
                return cnt, vals, koff, coff
    return None, None, None, None

print('\n== R2: layout-flex decode of the R1 rows ==')
for nm, pos in XP_ROWS.items():
    cnt, vals, koff, coff = grid_decode(b5[pos:pos + 1500])
    print('  %-18s count=%-4s koff=%s coff=%s vals=%s' % (
        nm, cnt, koff and hex(koff), coff and hex(coff),
        vals and ['%g' % v for v in vals[:12]]))

# ---------------- R3: one full expression payload per XP curve ----------------
XP_IDS = [0x5429E792513A000A, 0x5429E792514D000B, 0x5429E79251140009,
          0x5429E570535D020B, 0x5429E7F54E460B11, 0x5429E92578DF0001,
          0x5429E72CC7B20000, 0x5429E72ABD350034, 0x5429E56F4B0E001B]
ref = re.compile(('%s:(\\d{1,20})\\$' % CURVE_DEC).encode())
sites = defaultdict(list)
for m in ref.finditer(data):
    sites[int(m.group(1))].append(m.start())
print('\n== R3: full expression payload (the NUL-delimited run containing the FIRST site) ==')
for q in XP_IDS:
    if q not in sites:
        continue
    h = sites[q][0]
    lo = data.rfind(b'\x00', max(0, h - 4000), h) + 1
    hi = data.find(b'\x00', h)
    expr = data[lo:hi].decode('ascii', 'replace')
    print('  obj=%016X x%-4d expr: %s' % (q, len(sites[q]), expr[:400]))

# ---------------- R4: master table ----------------
print('\n== R4: 122-row master ==')
cands = []
pos = 0
while pos + 28 <= len(b5):
    q = struct.unpack_from('<Q', b5, pos)[0]
    if (q >> 48) in (0x5429, 0x542A) and b5[pos + 8:pos + 16] == b'\x00' * 8:
        cands.append(pos)
        pos += 16
        continue
    pos += 1
USAGE = re.compile(r'(GetCharacterLevel|GetPlayerLevel|ItemLevel|TargetLevel|eventLevel|'
                   r'levelDiff|levelDelta|level|allRating|GetItemRarity|GetNpcEliteRank|'
                   r'xp|XP|ct|tier|rating)', re.I)
rows = []
for pos in cands:
    q = struct.unpack_from('<Q', b5, pos)[0]
    pp = struct.unpack_from('<I', b5, pos + 16)[0]
    cnt, vals, koff, coff = grid_decode(b5[pos:pos + 1500])
    nsites = len(sites.get(q, []))
    toks = set()
    for h in sites.get(q, [])[:4]:
        ctxs = data[h:h + 120].decode('ascii', 'replace')
        toks.update(USAGE.findall(ctxs))
    rows.append({'secrel': pos, 'abs': a295['off'] + pos, 'id': '%016X' % q,
                 'id_dec': str(q), 'pool': pp, 'count': cnt,
                 'koff': koff, 'coff': coff,
                 'keyframes': [v for v in (vals or [])], 'nsites': nsites,
                 'usage': sorted(toks)[:6]})
print('candidate rows: %d; decoded: %d; EvalCurve-referenced: %d' %
      (len(cands), sum(1 for r in rows if r['count']), sum(1 for r in rows if r['nsites'])))
for r in rows:
    print('  secrel %#07x id=%s cnt=%-4s x%-4d pool=%-9d usage=%-40s kf=%s' % (
        r['secrel'], r['id'], r['count'], r['nsites'], r['pool'],
        ','.join(r['usage']),
        ['%g' % v for v in r['keyframes'][:8]]))
json.dump(rows, open(os.path.join(OUT, 'r145_curve_rows.json'), 'w'), indent=1)
