#!/usr/bin/env python -I
"""r138 env: the R2L window envelope law from the V82 trace.

Window = HDR (pos=4791, tot=78235) at trace line ~1248, leaves start window-rel 4169.
Print (a) ALL HDR lines with line numbers (context map), (b) every WALK/CNTA/CNTB
inside the window's line range with c/idx/pos/tot (masked), (c) EVERY distinct LEAF
name inside the window (resolve fname idx) + its cmd/fl/first-pA, (d) the LEAFCALL
lines inside the window. This pins: which block this is (property inventory), the
array count read (CNTA c=58?), the element framing (WALK/CNTB per element?), and
where the R2L part ends vs the remaining ~69Kb. Usage: python -I Debugging\r138_env.py
"""
import json, re, sys
from collections import Counter

sys.stdout.reconfigure(encoding="utf-8")
import os
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
TRACE = os.path.join(ROOT, "ClientLogs", "x64dbg_TraceExecLogger_v82_leafcall.txt")

raw = json.load(open(os.path.join(ROOT, "docs", "reference", "fname_dictionary.json"), encoding="utf-8"))
DICT = [None] * (max(int(k) for k in raw) + 1)
for k, v in raw.items():
    DICT[int(k)] = v if isinstance(v, str) else str(v)
M32 = 0xFFFFFFFF
def nm(i):
    i &= M32
    return DICT[i] if i < len(DICT) and DICT[i] else "?%d" % i

RX = re.compile(r"V82 (HDR|WALK|LEAF|CNTA|CNTB|LEAFCALL2|LEAFCALL|WTYPE|PAY|BEGINPLAY) (.*)")
lines = open(TRACE, encoding="utf-8", errors="replace").read().splitlines()
print("trace lines:", len(lines))

# locate window: HDR pos=4791 tot=78235
wl = None
for i, ln in enumerate(lines, 1):
    if "V82 HDR" in ln and "pos=4791" in ln and "tot=78235" in ln:
        wl = i
        break
print("R2L HDR line:", wl)
hdrs = [(i, ln) for i, ln in enumerate(lines, 1) if "V82 HDR" in ln]
k = next(j for j, (i, _) in enumerate(hdrs) if i == wl)
lo = hdrs[k][0] + 1
hi = hdrs[k + 1][0] if k + 1 < len(hdrs) else len(lines)
print("window line range:", lo, "..", hi, "(next HDR at", hdrs[k + 1][0] if k + 1 < len(hdrs) else None, ")")
print("\n--- HDR neighborhood context (prev/next 3) ---")
for i, ln in hdrs[max(0, k - 3):k + 4]:
    print(f"  @{i}: {ln.strip()[:130]}")

print("\n--- WALK/CNTA/CNTB inside window ---")
ev = []
for i in range(lo - 1, hi - 1):
    m = RX.search(lines[i])
    if not m:
        continue
    kind, rest = m.group(1), m.group(2)
    if kind in ("WALK", "CNTA", "CNTB"):
        d = dict(p.split("=", 1) for p in rest.split() if "=" in p)
        g = {kk: int(v) for kk, v in d.items()}
        ev.append((i + 1, kind, g))
        print(f"  @{i+1}: {kind} " + " ".join(f"{kk}={v & (0xFFFF if kk in ('exp',) else M32) if kk not in ('fl','cmd') else v & 0xFFFF}" for kk, v in g.items()))
    elif kind == "CNTB" :
        pass
print("walk/cnt events:", len(ev))
print("CNTA c values:", [g.get('c') & M32 for _, kk, g in ev if kk == "CNTA"])

print("\n--- distinct LEAF names inside window ---")
names = Counter()
firstpos = {}
for i in range(lo - 1, hi - 1):
    m = RX.search(lines[i])
    if not m or m.group(1) != "LEAF":
        continue
    d = dict(p.split("=", 1) for p in m.group(2).split() if "=" in p)
    n = nm(int(d["nm"]))
    names[n] += 1
    pa = int(d["pA"]) & M32
    if n not in firstpos:
        firstpos[n] = (i + 1, int(d["cmd"]) & 0xFFFF, int(d["fl"]) & 0xFF, pa)
for n, c in names.most_common(40):
    print(f"  {n:40s} x{c:4d} first {firstpos[n]}")

print("\n--- LEAFCALL lines inside window (count only + first 3) ---")
lc = [i for i in range(lo - 1, hi - 1) if "LEAFCALL" in lines[i]]
print("count:", len(lc))
for i in lc[:3]:
    print("  ", lines[i].strip()[:150])
