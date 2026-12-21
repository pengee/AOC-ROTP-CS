# r145 PROGRESSION-SEED dig 2/2 (JOIN + ROWS): crack the three links the extraction needs:
#  J1: ALL occurrences of the named curve strings (chain-window vs expression contexts) and
#      every EvalCurve call-site context (do expressions name curves TEXTUALLY?).
#  J2: every $#<curveTh dec>:<obj>$ inline reference in expression payloads: obj ids + call
#      context; and the reverse test - does the SAMPLE curve id appear as DECIMAL TEXT?
#  J3: which section/region owns the pool-ptr targets (F5 sample 0x00C49635), and what the
#      pool target actually holds (vs the inline f32 runs at k+0x25+27i).
#  J4: full structural decode of one 1392-byte anchor[295] row + the k+0x25+27i keyframe
#      walk validated over ALL family candidates (count u16 @ k+0x1A, values finite?).
import struct, os, re, json, bisect

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, 'output')
P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
CURVE_TH = 0x61A95485CA13E0CE
CURVE_DEC = str(CURVE_TH)
data = open(P, 'rb').read()
SEC = json.load(open(os.path.join(OUT, 'r141_sections.json')))
ASECS = SEC['anchor']
a295 = next(a for a in ASECS if a['aidx'] == 295)
b5 = data[a295['off']:a295['off'] + a295['size']]
STORE = 129008505

# ---------------- J1: name occurrences + EvalCurve contexts ----------------
print('== J1: name occurrences ==')
for nm in ('Adventuring_LevelUpCurve', 'Adventuring_BaseXP_T1', 'Base_Kill_XP', 'Base_Quest_XP'):
    b = nm.encode()
    hits = [m.start() for m in re.finditer(re.escape(b), data)]
    print('  %-28s %d hits: %s' % (nm, len(hits), hits[:8]))
print('== EvalCurve call-site contexts (unique left-tokens, first 20) ==')
ev = [m.start() for m in re.finditer(rb'EvalCurve', data)]
print('  EvalCurve occurrences: %d' % len(ev))
ctxs = {}
for h in ev[:600]:
    pre = data[max(0, h - 40):h]
    post = data[h:h + 120]
    key = re.sub(rb'[^\x20-\x7e]', b'.', post)[:110]
    ctxs[key] = ctxs.get(key, 0) + 1
for k, v in sorted(ctxs.items(), key=lambda kv: -kv[1])[:20]:
    print('  x%-4d %s' % (v, k.decode('ascii', 'replace')))

# ---------------- J2: $#curveTh:obj$ inline refs ----------------
print('\n== J2: inline $#%s:obj$ refs ==' % CURVE_DEC)
ref = re.compile(('%s:(\\d{1,20})' % CURVE_DEC).encode())
objs = {}
for m in ref.finditer(data):
    o = int(m.group(1))
    objs.setdefault(o, 0)
    objs[o] += 1
print('  distinct referenced curve objects: %d' % len(objs))
# where do the SAMPLE ids occur as decimal text?
for sid in (0x5429E6F082140000, 0x5429E526CDC40000):
    dt = str(sid).encode()
    hits = [m.start() for m in re.finditer(re.escape(dt), data)]
    print('  id %016X dec-text hits: %d %s' % (sid, len(hits), hits[:6]))
    insec = [h for h in hits if a295['off'] <= h < a295['off'] + a295['size']]
    print('     in anchor[295]: %d' % len(insec))

# ---------------- J3: pool-ptr ownership + target contents ----------------
print('\n== J3: pool targets ==')
offs = sorted((a['off'], a['aidx']) for a in ASECS)
def owner(off):
    k = bisect.bisect_right(offs, (off + 1, 1 << 60)) - 1
    if k < 0:
        return None
    o, idx = offs[k]
    a = next(x for x in ASECS if x['aidx'] == idx)
    return (idx, a['typeHash']) if off < o + a['size'] else 'gap'
pp = 0x00C49635
print('  pool %d: owner=%s' % (pp, owner(pp)))
print('  bytes @pool: %s' % data[pp:pp + 80].hex(' '))
# is the pool target an f32 keyframe run matching the inline 1.0/1.5/...?
fs = [struct.unpack_from('<f', data, pp + 4 * i)[0] for i in range(7)]
print('  @pool as 7 x f32: %s' % ['%g' % f for f in fs])
# maybe pool = offset into a per-SECTION pool at section_off - delta? try pool rel to
# the pool run START: first row pool value 12881200; check region 12881184..12881216
print('  region @12881184: %s' % data[12881184:12881280].hex(' '))

# ---------------- J4: row structure ----------------
print('\n== J4: anchor[295] row structure ==')
k = b5.find(struct.pack('<Q', 0x5429E6F082140000))
row = b5[k:k + 1392]
print('  row @secrel %#x, 1392B, first 256:' % k)
for i in range(0, 256, 32):
    print('    %+04d  %s' % (i, row[i:i + 32].hex(' ')))
print('  keyframe-zone read: count u16 @+0x1A = %d ; f32 @+0x25+27i:' % struct.unpack_from('<H', row, 0x1A)[0])
cnt = struct.unpack_from('<H', row, 0x1A)[0]
vals = []
for i in range(cnt):
    o = 0x25 + 27 * i
    if o + 4 <= len(row):
        vals.append('%g' % struct.unpack_from('<f', row, o)[0])
print('   ', vals)
# what lives in the 27-byte block? label the 7 f32 slots of block 0
print('  block0 as 7 x f32(+27 grid): %s' %
      ['%g' % struct.unpack_from('<f', row, 0x25 + j)[0] for j in range(0, 27, 4)][:7])
# validate across all candidates
cands = []
pos = 0
while pos + 32 <= len(b5):
    q = struct.unpack_from('<Q', b5, pos)[0]
    if (q >> 48) in (0x5429, 0x542A) and b5[pos + 8:pos + 16] == b'\x00' * 8:
        cands.append(pos)
        pos += 16
        continue
    pos += 1
okk = 0
badrows = []
for pos in cands:
    c = struct.unpack_from('<H', b5, pos + 0x1A)[0]
    vals = [struct.unpack_from('<f', b5, pos + 0x25 + 27 * i)[0] for i in range(min(c, 24))] \
        if pos + 0x25 + 27 * min(c, 24) <= len(b5) else []
    good = 1 <= c <= 24 and all(abs(v) < 1e12 for v in vals)
    okk += good
    if not good:
        badrows.append((pos, c, ['%g' % v for v in vals[:6]]))
print('  candidates=%d, keyframe-grid OK=%d, bad sample=%s' % (len(cands), okk, badrows[:6]))

# does the pool ptr point at the SAME keyframes? probe pool for sample + 2 others
for pos in cands[:3]:
    q = struct.unpack_from('<Q', b5, pos)[0]
    p = struct.unpack_from('<I', b5, pos + 16)[0]
    inline = [struct.unpack_from('<f', b5, pos + 0x25 + 27 * i)[0] for i in range(4)]
    poolb = data[p:p + 64] if p < len(data) else b''
    print('  secrel %#08x id=%016X pool=%d inline[:4]=%s poolbytes=%s' %
          (pos, q, p, ['%g' % v for v in inline], poolb[:40].hex(' ')))
