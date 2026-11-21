#!/usr/bin/env python -I
"""v81b walk-chain decoder - REGION 955 variant (G3c, 2026-11-20).

Parses the SAME x64dbg log as v81b_parse.py (the r96 run) but brackets the TEN
HDR lines with tot=29603 = the ch19 open's region-955 content stream:
  SNA (not an HDR - the 487 bits before pos 487) then
  [0] actor root (332b payload)   [1] BaseCharacterInfo (name-patched payload)
  [2] CombatInfo (90b)            [3..7] the five storage marker blocks (0 payload)
  [8] our ResourceStorage bind creation block (0 payload, 269b header - the +269
      offset proves the bracket against the raw probe tile)
  [9] the morph block (26,950b, M1 law - leaves expected ~none: one bulk 0x202 value).

Position cross-check vs Debugging/output/g3c_wrapper_tile.md (raw probe):
  raw block starts 487/837/1321/1550/1689/1828/1967/2106/2245/2245+...
  trace starts     487/837/1305/1534/1673/1812/1951/2090/2229/2498
  = -16 (name patch boonthug) from block 2 on, +269 (bind) at the morph.

Usage: python -I v81b_parse_ch19_region.py <x64dbg_log_path>
       (writes output/v81b_walk_table_ch19_region.md)
"""
import sys, os, re, json

sys.stdout.reconfigure(encoding="utf-8")
if len(sys.argv) < 2:
    print(__doc__); sys.exit(2)
log_path = sys.argv[1]

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
DICT = []
for d in [os.path.join(ROOT, "ClientLogs", "fname_dictionary.json"),
          os.path.join(ROOT, "docs", "reference", "fname_dictionary.json")]:
    if os.path.exists(d):
        raw = json.load(open(d, encoding="utf-8"))
        DICT = [None] * (max(int(k) for k in raw) + 1)
        for k, v in raw.items():
            DICT[int(k)] = v if isinstance(v, str) else str(v)
        print("fname dict: %s (%d names)" % (d, len(raw)))
        break
if not DICT:
    print("WARNING: no fname_dictionary.json - names print as idx=N")

M32 = 0xFFFFFFFF
def nm(idxq):
    idx = idxq & M32
    num = (idxq >> 32) & M32
    base = "idx=%d" % idx if (not DICT or idx >= len(DICT) or DICT[idx] is None) else DICT[idx]
    return base + ("_%d" % num if num else "")

RX = {
    "HDR":  re.compile(r"V81B HDR ar=(\w+) pos=(-?\d+) tot=(-?\d+)"),
    "PAY":  re.compile(r"V81B PAY ar=(\w+) pos=(-?\d+) tot=(-?\d+)"),
    "WALK": re.compile(r"V81B WALK idx=(-?\d+) max=(-?\d+) exp=(-?\d+) tot=(-?\d+) pos=(-?\d+)"),
    "LEAF": re.compile(r"V81B LEAF nm=(-?\d+) cmd=(-?\d+) nx=(-?\d+) fl=(-?\d+) pA=(-?\d+) pB=(-?\d+)"),
    "WTYPE": re.compile(r"V81B WTYPE case=(-?\d+)"),
    "CNTA": re.compile(r"V81B CNTA c=(-?\d+) idx=(-?\d+) pos=(-?\d+) tot=(-?\d+)"),
    "CNTB": re.compile(r"V81B CNTB c=(-?\d+) idx=(-?\d+) pos=(-?\d+) tot=(-?\d+)"),
    "BEGIN": re.compile(r"V81B BEGINPLAY"),
}

TGT = 29603
events = []
lines = open(log_path, "r", encoding="utf-8", errors="replace").read().splitlines()
for i, ln in enumerate(lines):
    if "V81B " not in ln:
        continue
    for kind, rx in RX.items():
        m = rx.search(ln)
        if m:
            events.append((kind, m.groups(), i))
            break

hdrs = [(int(g[1]), int(g[2]), li) for k, g, li in events if k == "HDR" and int(g[2]) == TGT]
print("V81B lines: %d   HDR(tot=%d): %d" % (len(events), TGT, len(hdrs)))
if len(hdrs) < 10:
    print("Need 10 HDR lines with tot=29603 (got %d)." % len(hdrs)); sys.exit(1)

# burst = the 10 consecutive region HDRs (largest run within 4000 lines)
runs, cur = [], [hdrs[0]]
for a, b in zip(hdrs, hdrs[1:]):
    if b[2] - a[2] < 4000:
        cur.append(b)
    else:
        runs.append(cur); cur = [b]
runs.append(cur)
burst = max(runs, key=len)
if len(burst) > 10:
    burst = burst[:10]
assert len(burst) == 10, "expected exactly 10 region HDRs, got %d" % len(burst)

NAMES = ["root-actor", "BaseCharacterInfo", "CombatInfo", "marker-OwnerInfo",
         "marker-Backpack", "marker-Equipment", "marker-QuestStorage",
         "marker-RewardStorage", "bind-ResourceStorage", "morph"]

# block ranges = consecutive HDR positions; the morph ends at the NEXT HDR of any
# tot after the burst (the first tail-window read), else the archive end.
tailpos = None
BL1 = burst[-1][2]
for k, g, li in events:
    if k == "HDR" and li > burst[-1][2]:
        if int(g[1]) > burst[-1][0]:          # same-archive continuation; a pos=0 HDR = a NEW archive
            tailpos = int(g[1])
        BL1 = li
        break
if tailpos is None:
    tailpos = TGT                              # morph = the archive's last block
ranges = [(burst[i][0], burst[i + 1][0]) for i in range(9)] + [(burst[9][0], tailpos)]
print("block ranges:")
for i, (a, b) in enumerate(ranges):
    print("  #%d %-22s [%7d .. %7d) = %6d bits" % (i, NAMES[i], a, b, b - a))

# payload sizes for walker-line attribution (block-local tot); patched name = -16
EXPECT_PAYLOAD = [332, 321, 90, 0, 0, 0, 0, 0, 0, 26950]
def in_window(tot, b):
    return tot == TGT or abs(tot - EXPECT_PAYLOAD[b]) <= 8

def bracket_of(line_idx):
    for i in range(len(burst) - 1):
        if burst[i][2] <= line_idx < burst[i + 1][2]:
            return i
    if line_idx >= burst[-1][2] and line_idx <= BL1:
        return len(burst) - 1
    return None

per = [[] for _ in range(10)]
for k, g, li in events:
    if k in ("HDR", "BEGIN"):
        continue
    b = bracket_of(li)
    if b is None:
        continue
    if k == "WALK":
        idx, mx, exp, tot, pos = (int(x) for x in g)
        if not in_window(tot, b):
            continue
        per[b].append(dict(k=k, idx=idx & M32, max=mx & M32, exp=exp & 0xFFFF, pos=pos & M32, tot=tot))
    elif k in ("CNTA", "CNTB"):
        c, idx, pos, tot = (int(x) for x in g)
        if not in_window(tot, b):
            continue
        per[b].append(dict(k=k, c=c & M32, idx=idx & M32, pos=pos & M32, tot=tot))
    elif k == "LEAF":
        nq, cmd, nx, fl, pA, pB = (int(x) for x in g)
        pA, pB = pA & M32, pB & M32
        a, b2 = ranges[b]
        pos = pA if (a - 200 <= pA < b2) else (pB if (a - 200 <= pB < b2) else None)
        per[b].append(dict(k=k, nmq=nq, cmd=cmd & 0xFFFF, nx=nx & 0xFFFF, fl=fl & 0xFF,
                           pA=pA, pB=pB, pos=pos))
    elif k == "WTYPE":
        per[b].append(dict(k=k, case=int(g[0]) & 0x3F))

# pair WTYPE with the preceding LEAF
for tbl in per:
    last_leaf = None
    for ev in tbl:
        if ev["k"] == "LEAF":
            last_leaf = ev
        elif ev["k"] == "WTYPE":
            if last_leaf is not None and last_leaf.get("case") is None:
                last_leaf["case"] = ev["case"]
        if ev["k"] != "WTYPE":
            last_leaf = None
    for e in tbl:
        if e["k"] == "LEAF" and "case" not in e:
            e["case"] = None

out = ["# v81b walk-chain tables - ch19 REGION 955 (tot=%d) - G3c decode input\n" % TGT]
for i, tbl in enumerate(per):
    a, b = ranges[i]
    leaves = [e for e in tbl if e["k"] == "LEAF"]
    out.append("\n## #%d %s [%d..%d) = %d bits - %d leaves\n" % (i, NAMES[i], a, b, b - a, len(leaves)))
    out.append("| # | property | case | cmdIdx | next | flag | pos | CNTA(c,idx) | CNTB(c,idx) | WALK(idx,max,exp) |\n")
    out.append("|---|---|---|---|---|---|---|---|---|---|\n")
    n = 0
    for e in tbl:
        if e["k"] == "LEAF":
            n += 1
            out.append("| %d | **%s** | %s | %d | %d | %d | %s |  |  |  |\n" % (
                n, nm(e["nmq"]), e.get("case"), e["cmd"], e["nx"], e["fl"],
                (e["pos"] - a) if e["pos"] is not None else "?"))
        elif e["k"] in ("CNTA", "CNTB"):
            out.append("| | (%s) | | | | | | %s | %s |  |\n" % (
                e["k"], ("%d,%d" % (e["c"], e["idx"])) if e["k"] == "CNTA" else "",
                ("%d,%d" % (e["c"], e["idx"])) if e["k"] == "CNTB" else ""))
        elif e["k"] == "WALK":
            out.append("| | (WALK) | | | | | |  |  | %d,%d,%d |\n" % (e["idx"], e["max"], e["exp"]))
outpath = os.path.join(HERE, "output", "v81b_walk_table_ch19_region.md")
open(outpath, "w", encoding="utf-8").writelines(out)
print("wrote %s" % outpath)
