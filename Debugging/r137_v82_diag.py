#!/usr/bin/env python -I
"""r137 V82 trace diagnostic (authoritative, fixed regexes).

Facts this settles:
 1. Did the quest container arrive this genuine session? (LEAF nm=ReplicatedGlobalQuestCache=9785887,
    LogNetFastTArray 'New. ID:' lines, 'Channel 6' partial bunch receipts)
 2. Correct LEAFCALL callee census (previous analyzer regex was broken).
 3. Which HDR windows fired (tot,pos) in order + LEAF census per window (nm via fname dict, cmd, fl).
 4. Runtime module base derivation: candidate = for known-RVA pairing later; print callee set here.
"""
import sys, os, re, json
from collections import Counter

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
TRACE = os.path.join(ROOT, "ClientLogs", "x64dbg_TraceExecLogger_v82_leafcall.txt")

DICT = {}
dp = os.path.join(ROOT, "docs", "reference", "fname_dictionary.json")
if os.path.exists(dp):
    raw = json.load(open(dp, encoding="utf-8"))
    DICT = {int(k): v for k, v in raw.items()}

M32 = 0xFFFFFFFF
def nm(idxq):
    idx = idxq & M32
    return DICT.get(idx, "idx=%d" % idx)

RX = {
    "LEAF":     re.compile(r"V82 LEAF nm=(-?\d+) cmd=(-?\d+) nx=(-?\d+) fl=(-?\d+) pA=(-?\d+) pB=(-?\d+)"),
    "LEAFCALL": re.compile(r"V82 (LEAFCALL2?) prop=(\w+) nm=(-?\d+) cmd=(-?\d+) tc=(-?\d+) callee=(\w+) pos=(-?\d+) tot=(-?\d+) out=(\w+)"),
    "HDR":      re.compile(r"V82 HDR ar=(\w+) pos=(-?\d+) tot=(-?\d+)"),
    "WALK":     re.compile(r"V82 WALK idx=(-?\d+) max=(-?\d+) exp=(-?\d+) tot=(-?\d+) pos=(-?\d+)"),
    "CNTB":     re.compile(r"V82 CNTB c=(-?\d+) idx=(-?\d+) pos=(-?\d+) tot=(-?\d+)"),
}

leaves = []
hdrs = []
calls = []
c6 = []          # channel-6 client log receipts
fast = []        # LogNetFastTArray lines
nlines = 0
for ln in open(TRACE, "r", encoding="utf-8", errors="replace"):
    nlines += 1
    if "V82 LEAF nm=" in ln:
        m = RX["LEAF"].search(ln)
        if m:
            g = [int(x) for x in m.groups()]
            leaves.append((nlines, g))
    elif "V82 LEAFCALL" in ln:
        m = RX["LEAFCALL"].search(ln)
        if m:
            calls.append((nlines, m.group(1), m.group(2), m.group(7), int(m.group(5)) & 0xFFFFFFFF))
    elif "V82 HDR " in ln:
        m = RX["HDR"].search(ln)
        if m:
            hdrs.append((nlines, int(m.group(2)), int(m.group(3))))
    elif "Channel 6" in ln and ("Received" in ln or "ChSequence" in ln or "Sequence" in ln):
        if len(c6) < 30:
            c6.append((nlines, ln.strip()[:220]))
    elif "LogNetFastTArray" in ln:
        if len(fast) < 40:
            fast.append((nlines, ln.strip()[:220]))

print("lines:", nlines, " LEAF:", len(leaves), " HDR:", len(hdrs), " LEAFCALL:", len(calls))
print("\nHDR sequence (line,pos,tot):")
for h in hdrs:
    print("  ", h)

print("\nLEAF nm census (name x count):")
c = Counter(nm(g[0]) for _, g in leaves)
for n, k in c.most_common(40):
    print("  %-46s %d" % (n, k))

quest = [(l, g) for l, g in leaves if (g[0] & M32) == 9785887]
print("\nReplicatedGlobalQuestCache LEAF lines:", len(quest), (quest[:3] if quest else ""))

print("\nLEAFCALL callee census:")
cc = Counter(cal for _, _, _, cal, _ in calls)
for cal, k in cc.most_common(20):
    print("  %-20s x%d" % (cal, k))

print("\nChannel-6 receipt lines (first %d):" % len(c6))
for l, s in c6[:15]:
    print("  %d %s" % (l, s))
print("\nLogNetFastTArray lines (first %d):" % len(fast))
for l, s in fast[:25]:
    print("  %d %s" % (l, s))

# LEAFCALL context: nearest preceding LEAF (nm)
print("\nLEAFCALL context nm census (prev LEAF nm x callee):")
li = 0
lastleaf = None
pair = Counter()
for l, tag, prop, cal, tc in calls:
    while li < len(leaves) and leaves[li][0] < l:
        lastleaf = nm(leaves[li][1][0]); li += 1
    pair[(lastleaf, cal)] += 1
for (n, cal), k in pair.most_common(30):
    print("  %-40s %-20s x%d" % (n, cal, k))
