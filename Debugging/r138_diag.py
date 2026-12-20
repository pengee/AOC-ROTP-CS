#!/usr/bin/env python -I
"""r138 diag: ReplicatedRecordsToLoad LEAF census in the V82 trace.

Resolves the FName index for 'ReplicatedRecordsToLoad' from the fname dict,
pairs each LEAF with its enclosing HDR window (tot), histograms cmd/fl, and
prints pA sequences so the fast-array walk shape on the ability component is
visible. Usage: python -I Debugging\r138_diag.py
"""
import json, re, os, sys
from collections import Counter

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
TRACE = os.path.join(ROOT, "ClientLogs", "x64dbg_TraceExecLogger_v82_leafcall.txt")

raw = json.load(open(os.path.join(ROOT, "docs", "reference", "fname_dictionary.json"), encoding="utf-8"))
idxs = set()
for k, v in raw.items():
    if isinstance(v, str) and v.strip() == "ReplicatedRecordsToLoad":
        idxs.add(int(k))
print("fname idx for ReplicatedRecordsToLoad:", sorted(idxs))

RXHDR = re.compile(r"V82 HDR ar=(\w+) pos=(-?\d+) tot=(-?\d+)")
RXLEAF = re.compile(r"V82 LEAF nm=(-?\d+) cmd=(-?\d+) nx=(-?\d+) fl=(-?\d+) pA=(-?\d+) pB=(-?\d+)")
M32 = 0xFFFFFFFF

hdrs = []          # (lineno,pos,tot)
hits = []          # (lineno,cmd,fl,pA)
for i, ln in enumerate(open(TRACE, encoding="utf-8", errors="replace"), 1):
    m = RXHDR.search(ln)
    if m:
        hdrs.append((i, int(m.group(2)), int(m.group(3))))
        continue
    m = RXLEAF.search(ln)
    if m and (int(m.group(1)) & M32) in idxs:
        hits.append((i, int(m.group(2)) & 0xFFFF, int(m.group(4)) & 0xFF, int(m.group(5)) & M32))

print("LEAF hits:", len(hits))

def enclosing(lineno):
    best = None
    for (hl, hp, ht) in hdrs:
        if hl < lineno:
            best = (hp, ht)
        else:
            break
    return best

hist = Counter(enclosing(l) for (l, c, f, p) in hits)
print("enclosing-window (pos,tot) histogram:")
for k, v in hist.most_common(15):
    print("  ", k, "x", v)
print("cmd histogram:", Counter(c for _, c, _, _ in hits).most_common(10))
print("fl  histogram:", Counter(f for _, _, f, _ in hits).most_common(10))
pos = [p for _, _, _, p in hits]
print("pA first 24:", pos[:24])
print("pA last 8:", pos[-8:])
delta = Counter(pos[i + 1] - pos[i] for i in range(len(pos) - 1))
print("pA delta histogram:", delta.most_common(10))
# group into runs per enclosing window (each window visit = one bulk read)
runs = []
cur = None
for (l, c, f, p) in hits:
    w = enclosing(l)
    if cur is None or cur[0] != w or p < cur[3]:
        cur = [w, [], None, p]
        runs.append(cur)
    cur[1].append((l, c, f, p))
    cur[3] = p
print("runs (one per window re-entry):", len(runs))
for w, rows, _, _ in runs[:8]:
    print("  window", w, "leaves", len(rows), "first", rows[0], "last", rows[-1])
