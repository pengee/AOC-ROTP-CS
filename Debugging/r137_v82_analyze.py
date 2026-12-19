#!/usr/bin/env python -I
"""r137 V82 trace analyzer: map LEAFCALL callee RVAs to quest-interior leaf slots.

Laws (established): trace lines V82 LEAF nm= cmd= nx= fl= pA= pB= (v81b shape) and
V82 LEAFCALL[2] prop= nm= cmd= tc= callee= pos= tot= out= (nm/cmd/tc garbage at
these sites; prop = FProperty*, callee = [prop_vtable+0C8] = the concrete
SerializeItem). Interior quest leaves = cmd&0xFFFF==32, pA in [0,123427], inside the
HDR tot=123841 bracket. Slot j of a record = which of the 14 leaves (pos law B=99867).
A LEAFCALL line follows its LEAF line within ~1-2 lines (same leaf, read call site).

Module base: assumed 16MB-aligned candidate bases; validated by callee->RVA landing on
function starts (checked separately in IDA). We print callee absolutes + candidate RVAs.
"""
import re, sys, collections

sys.stdout.reconfigure(encoding="utf-8")
LOG = r"ClientLogs\x64dbg_TraceExecLogger_v82_leafcall.txt"
M32 = 0xFFFFFFFF

RX_LEAF = re.compile(r"V82 LEAF nm=(-?\d+) cmd=(-?\d+) nx=(-?\d+) fl=(-?\d+) pA=(-?\d+) pB=(-?\d+)")
RX_HDR  = re.compile(r"V82 HDR ar=(\w+) pos=(-?\d+) tot=(-?\d+)")
RX_CALL = re.compile(r"V82 (LEAFCALL2|LEAFCALL) prop=(\w+) nm=(-?\d+) cmd=(-?\d+) tc=(-?\d+) callee=(\w+) pos=(-?\d+) tot=(-?\d+) out=(\w+)")

inbracket = False
brackets = []
last_leaf = None          # (nm, cmd, fl, pos) most recent LEAF line
pending = []              # LEAFCALL lines waiting for slot assignment
calls = []                # (lineno, tag, prop, callee, context_leaf)
leafn = 0
hdrs = collections.Counter()

for lineno, ln in enumerate(open(LOG, encoding="utf-8", errors="replace"), 1):
    m = RX_HDR.search(ln)
    if m:
        tot = int(m.group(3))
        hdrs[tot] += 1
        inbracket = (tot == 123841)
        continue
    m = RX_LEAF.search(ln)
    if m:
        g = [int(x) for x in m.groups()]
        nm, cmd, fl = g[0] & M32, g[1] & 0xFFFF, g[3] & 0xFF
        pA = g[4] & M32
        last_leaf = (nm, cmd, fl, pA if (inbracket and pA <= 123427) else None)
        leafn += 1
        continue
    m = RX_CALL.search(ln)
    if m:
        tag = m.group(1)
        prop = int(m.group(2), 16)
        callee = int(m.group(7), 16)
        calls.append((lineno, tag, prop, callee, last_leaf))

print("HDR tot census:", dict(hdrs))
print("total LEAF lines:", leafn, " LEAFCALL lines:", len(calls))

# 1) callee histogram (absolute)
ch = collections.Counter(c[3] for c in calls)
print("\ncallee histogram (abs, count):")
for k, v in ch.most_common():
    print("  %016X  %d" % (k, v))

# 2) prop pointer histogram
ph = collections.Counter(c[2] for c in calls)
print("\ndistinct prop ptrs:", len(ph), "with count>=8:", [(hex(k), v) for k, v in ph.most_common() if v >= 8])

# 3) quest-interior correlation: LEAFCALL whose context LEAF is cmd=32 in-bracket
inter = [c for c in calls if c[4] and c[4][1] == 32]
print("\nLEAFCALL with quest-leaf context:", len(inter))
# slot by pos: record the interior pos list from the 448-leaf law positions per record
# (slot j determined by pos value: j0=170 + known deltas; here just group by (fl,posmod))
q = collections.Counter((c[4][2], c[4][3]) for c in inter)
print("context (fl,pos) sample:", list(q.items())[:8])
# group interior calls by callee + by prop
cc = collections.Counter(c[3] for c in inter)
pp = collections.Counter(c[2] for c in inter)
print("interior callee histogram:", {hex(k): v for k, v in cc.items()})
print("interior distinct props:", len(pp), {hex(k): v for k, v in pp.most_common()})

# 4) per-record slot map: for each interior LEAFCALL, which j (by matching pos to
#    the known 14-leaf signature [offsets within record])
B = 99867
# record-0 leaf interior-relative positions (law @b23)
REC0 = [170,210,250,290,330,370,410,450,490,562,617,657,729,801]
# j-slot detection: pos mod record-size varies; instead match ANY record start:
# starts = first leaf positions ascending; slot = index within 14-run by order
runs = []
cur = []
for c in inter:
    p = c[4][3]
    if cur and p < cur[-1][1]:
        runs.append(cur); cur = []
    cur.append((c, p))
if cur: runs.append(cur)
print("\ninterior runs found:", len(runs), "sizes:", collections.Counter(len(r) for r in runs))
runmap = collections.defaultdict(collections.Counter)  # slot -> callee
for r in runs:
    if len(r) == 4:  # only case-2 leaves call SerializeItem: slots {8,9,11,12}
        pass
for i, r in enumerate(runs):
    if i < 4 or i >= len(runs)-2:
        c, p = r[0]
        print("  run%d first pos=%d callees=%s props=%s" % (i, p, [hex(x[0][3] & 0xFFFFFFFFFFFF) for x in r], [hex(x[0][2] & 0xFFFFFF) for x in r]))

# 5) absolute base candidates: print sorted callees so base inference is easy
sc = sorted(ch)
print("\nsorted callees abs:", [hex(x) for x in sc])
print("span:", hex(sc[-1]-sc[0]))
