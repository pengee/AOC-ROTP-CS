#!/usr/bin/env python -I
"""V82 trace diag v2: fixed group indices + full dumps. Output to Debugging/output/v82_diag2.txt."""
import re, os, sys
from collections import Counter, defaultdict

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
TR = os.path.join(ROOT, "ClientLogs", "x64dbg_TraceExecLogger_v82_leafcall.txt")
OUT = os.path.join(HERE, "output", "v82_diag2.txt")
os.makedirs(os.path.dirname(OUT), exist_ok=True)

RX_ANY = re.compile(r"V82 (LEAFCALL2|LEAFCALL|LEAF|HDR|PAY|WALK|WTYPE|CNTA|CNTB|BEGINPLAY)\b")
RX_LEAF = re.compile(r"V82 LEAF nm=(-?\d+) cmd=(-?\d+) nx=(-?\d+) fl=(-?\d+) pA=(-?\d+) pB=(-?\d+)")
RX_CALL = re.compile(r"V82 (LEAFCALL2|LEAFCALL)\s+prop=(\w+) nm=(-?\d+) cmd=(-?\d+) tc=(-?\d+) callee=(\w+) pos=(-?\d+) tot=(-?\d+) out=(\w+)")
RX_HDR = re.compile(r"V82 HDR ar=(\w+) pos=(-?\d+) tot=(-?\d+)")
M32 = 0xFFFFFFFF

lines = open(TR, "r", encoding="utf-8", errors="replace").read().splitlines()
w = open(OUT, "w", encoding="utf-8")
def P(s): w.write(s + "\n")

P("== first 25 lines ==")
for i in range(min(25, len(lines))):
    P("%5d %s" % (i + 1, lines[i][:220]))

# pass 1: index lines
hdrs = []      # (lineno, pos, tot)
leafs = []     # (lineno, nm, cmd, fl, pA)
calls = []     # (lineno, tag, prop, nmq, cmdq, tcq, callee, out)
fast = []      # (lineno, message-snippet)
newids = []    # (lineno, id, ts)
ts_re = re.compile(r'"timestamp":"([^"]+)"')
for i, ln in enumerate(lines, 1):
    m = RX_HDR.search(ln)
    if m:
        hdrs.append((i, int(m.group(2)), int(m.group(3))))
        continue
    m = RX_LEAF.search(ln)
    if m and "LEAFCALL" not in ln:
        leafs.append((i, int(m.group(1)) & M32, int(m.group(2)) & 0xFFFF, int(m.group(4)) & 0xFF, int(m.group(5)) & M32))
        continue
    m = RX_CALL.search(ln)
    if m:
        calls.append((i, m.group(1), m.group(2), int(m.group(3)), int(m.group(4)), int(m.group(5)), m.group(6), m.group(9)))
        continue
    if "LogNetFastTArray" in ln or "New. ID" in ln:
        t = ts_re.search(ln)
        fast.append((i, ln.strip()[:300]))
        if "New. ID" in ln:
            mm = re.search(r"New\. ID: (\d+)", ln)
            newids.append((i, int(mm.group(1)) if mm else -1, t.group(1) if t else "?"))

P("\n== counts == hdrs %d leafs %d calls %d fast-lines %d newids %d" % (len(hdrs), len(leafs), len(calls), len(fast), len(newids)))

P("\n== HDR windows (lineno,pos,tot) ==")
for h in hdrs:
    P("  %d pos=%d tot=%d" % h)

P("\n== callee histogram ==")
ch = Counter(c[6] for c in calls)
for k, v in ch.most_common():
    P("  callee %s  x%d" % (k, v))

P("\n== LEAFCALL context: previous LEAF nm within 6 lines ==")
leafmap = {l[0]: l for l in leafs}
pair = Counter()
detail = defaultdict(list)
for c in calls:
    ctx = None
    for j in range(c[0] - 1, max(c[0] - 8, 0), -1):
        if j in leafmap:
            ctx = leafmap[j]
            break
    key = (ctx[1] if ctx else -1, c[6])
    pair[key] += 1
    detail[key].append((c[0], c[4]))  # lineno, cmdq garbage
namemap = {}
DICTF = os.path.join(ROOT, "docs", "reference", "fname_dictionary.json")
import json
if os.path.exists(DICTF):
    raw = json.load(open(DICTF, encoding="utf-8"))
    for k, v in raw.items():
        namemap[int(k)] = v
for (nm, cal), v in sorted(pair.items(), key=lambda x: -x[1]):
    P("  nm=%-12s (%-38s) callee=%s  x%d  lines %s" % (nm, namemap.get(nm, "?")[:38], cal, v,
        ",".join(str(x[0]) for x in detail[(nm, cal)][:6])))

P("\n== fast-array / New.ID lines (ALL) ==")
for i, s in fast:
    P("  %5d %s" % (i, s[:220]))

P("\n== ReplicatedRecordsToLoad leaf membership ==")
RTL = [l for l in leafs if namemap.get(l[1], "") == "ReplicatedRecordsToLoad"]
P("  count %d, linenos %s .. %s" % (len(RTL), RTL[0][0] if RTL else "-", RTL[-1][0] if RTL else "-"))
# enclosing HDR per RTL leaf
def enc(lineno):
    h = None
    for x in hdrs:
        if x[0] < lineno:
            h = x
        else:
            break
    return h
P("  enclosing-HDR histogram: %s" % dict(Counter((enc(l[0])[2] if enc(l[0]) else -1) for l in RTL)))
P("  first 10 RTL lines detail: %s" % [(l[0], l[1], l[2], l[3], l[4]) for l in RTL[:10]])

for target in ("SpawnLocation", "CharacterCustomization", "CombatSettings", "WorldAttunements", "Alignments"):
    tl = [l for l in leafs if namemap.get(l[1], "") == target]
    for l in tl:
        near = [c for c in calls if abs(c[0] - l[0]) <= 4]
        P("  %s leaf@%d fl=%d pA=%d -> near calls: %s" % (target, l[0], l[3], l[4],
            [(c[0], c[1], c[6]) for c in near]))

P("\n== nm/tc code-range histogram from LEAFCALL garbage fields ==")
codeq = Counter()
for c in calls:
    for q in (c[3], c[4], c[5]):
        if 0x7FF000000000 < q < 0x800000000000:
            codeq[hex(q)] += 1
for k, v in codeq.most_common(25):
    P("  qword %s x%d" % (k, v))

P("\n== tail 10 lines ==")
for i in range(max(0, len(lines) - 10), len(lines)):
    P("%5d %s" % (i + 1, lines[i][:220]))

# AOC.log cross-check for quest content this session
AL = os.path.join(ROOT, "ClientLogs", "AOC.log")
if os.path.exists(AL):
    P("\n== AOC.log (%d bytes) quest-ish lines ==" % os.path.getsize(AL))
    n = 0
    for i, ln in enumerate(open(AL, "r", encoding="utf-8", errors="replace"), 1):
        if any(k in ln for k in ("GlobalNarrative", "RecordsToLoad", "ReplicatedGlobalQuestCache")):
            P("  %6d %s" % (i, ln.strip()[:220]))
            n += 1
            if n > 40:
                P("  ...")
                break
    P("  (total shown %d)" % n)
w.close()
print("wrote", OUT)
