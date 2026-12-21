# r145 PROGRESSION-SEED dig 3: name/id join attempts + EvalCurve semantic clustering.
#  K1: raw context dumps: the chain-window (141,890,100..141,892,600) and every decimal-text
#      hit region of two sample curve ids.
#  K2: cluster ALL EvalCurve($#curveTh:obj$) call-sites by object id: count + context text;
#      cross with anchor[295] row presence + that row's keyframes.
#  K3: the pool-ptr record law: walk anchor[59] as [u32 len][bytes] entries around a pool
#      target; find what the row's +0x10 pointer actually lands on.
import struct, os, re, json, bisect
from collections import defaultdict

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

def ctx(off, before=90, after=150):
    seg = data[max(0, off - before):off + after]
    return re.sub(rb'[^\x20-\x7e]', b'.', seg).decode('ascii')

# ---------------- K0: raw hex of the chain-window framing ----------------
print('== K0: raw bytes 141890200..141890420 ==')
seg = data[141890200:141890420]
for i in range(0, len(seg), 20):
    line = seg[i:i + 20]
    print('  %d  %s  %s' % (141890200 + i, line.hex(' '),
                            re.sub(rb'[^\x20-\x7e]', b'.', line).decode('ascii')))

# ---------------- K1: context dumps ----------------
print('== K1a: chain window raw @141890100..141890700 ==')
print(ctx(141890230, 130, 470))
print('\n== K1b: sample id 0x5429E6F082140000 decimal-text hit contexts ==')
sid = 0x5429E6F082140000
for h in [m.start() for m in re.finditer(re.escape(str(sid).encode()), data)]:
    print('  @%d: %s' % (h, ctx(h, 150, 90)))
print('\n== K1c: 0x5429E526CDC40000 decimal-text hits ==')
sid2 = 0x5429E526CDC40000
for h in [m.start() for m in re.finditer(re.escape(str(sid2).encode()), data)]:
    print('  @%d: %s' % (h, ctx(h, 120, 80)))

# ---------------- K2: EvalCurve clusters ----------------
print('\n== K2: EvalCurve object clusters ==')
ref = re.compile(('%s:(\\d{1,20})\\$' % CURVE_DEC).encode())
sites = defaultdict(list)
for m in ref.finditer(data):
    o = int(m.group(1))
    sites[o].append(m.start())
rows = []
for o, hits in sorted(sites.items(), key=lambda kv: -len(kv[1])):
    rowpos = b5.find(struct.pack('<Q', o))
    if rowpos >= 0 and rowpos + 0x25 + 27 * 64 <= len(b5):
        cnt = struct.unpack_from('<H', b5, rowpos + 0x1A)[0]
        cnt = cnt if cnt <= 64 else -1
        vals = ([struct.unpack_from('<f', b5, rowpos + 0x25 + 27 * i)[0] for i in range(cnt)]
                if cnt > 0 else [])
    else:
        cnt, vals = None, []
    sample_ctx = ctx(hits[0], 40, 110)
    rows.append((o, len(hits), rowpos, cnt, vals, sample_ctx))
print('objects: %d (in anchor[295]: %d)' % (len(rows), sum(1 for r in rows if r[2] is not None)))
for o, n, rowpos, cnt, vals, c in rows:
    print('  obj=%016X x%-4d row=%s cnt=%-3s vals=%s' % (o, n, ('%#x' % rowpos) if rowpos is not None else '-', cnt,
          ['%g' % v for v in vals[:10]]))
    print('      ctx: %s' % c[:160])
json.dump([{'obj': '%016X' % o, 'nsites': n, 'secrel': rowpos, 'count': cnt,
            'keyframes': ['%g' % v for v in vals]} for o, n, rowpos, cnt, vals, _ in rows],
          open(os.path.join(OUT, 'r145_evalcurve_rows.json'), 'w'), indent=1)

# ---------------- K3: pool-ptr law ----------------
print('\n== K3: pool-ptr target law ==')
a59 = next(a for a in ASECS if a['aidx'] == 59)
print('anchor[59] th=%s off=%d size=%d count=%d' % (a59['typeHash'], a59['off'], a59['size'], a59['count']))
pp = 0x00C49635
# walk anchor[59] entries forward from its start to the entry containing pp
off = a59['off']
prev_start = None
k = 0
starts = []
end = a59['off'] + a59['size']
while off + 4 <= end and k < 3_000_000:
    ln = struct.unpack_from('<I', data, off)[0]
    if not (1 <= ln <= 1024) or off + 4 + ln > end:
        break
    starts.append(off)
    off += 4 + ln
    k += 1
print('anchor[59] walkable entries: %d (region end %d, next entry %d)' % (len(starts), off, a59['off'] + a59['size']))
i = bisect.bisect_right(starts, pp) - 1
for j in (i - 1, i, i + 1):
    if 0 <= j < len(starts):
        s = starts[j]
        ln = struct.unpack_from('<I', data, s)[0]
        body = data[s + 4:s + 4 + ln]
        mark = ' <== pool ptr inside' if s <= pp < s + 4 + ln else ''
        print('  entry @%-9d len=%-4d %r%s' % (s, ln, body[:90], mark))
# what about a record whose START == pool ptr exactly?
if pp in starts:
    ln = struct.unpack_from('<I', data, pp)[0]
    print('  EXACT entry: len=%d %r' % (ln, data[pp + 4:pp + 4 + ln]))
