#!/usr/bin/env python -I
"""v81b walk-chain decoder - parses the x64dbg log from
x64_bp_setup_v81b_walk_ordinals.dd64 and prints, for each of the nine ch19 972-983
component-window blocks, the ORDERED leaf table:

  (property FName [+Number], cmdIdx, nextIdx, containerFlag, type case, CNT ordinals)

vs v81 (which failed for the walker-internal lines):
  (1) all x64dbg {d:} reads are POINTER-SIZED - .4/.2 suffixes are ignored - so this
      parser MASKS per field (the v81 garbage root cause #1);
  (2) the BPs moved to verified register sites (LEAF @0x44E6C47 rdi=cmdPtr, WALK entry
      frame +18/+1C, CNT slot [rbp+7F] + tot field on every walker line);
  (3) attribution = HDR line brackets (the nine tot=78235 HDR lines ARE the burst; the
      v81 salvage proved WLEAF-in-bracket counts match the v80 leaf table exactly),
      with pos cross-checks where the line carries tot=78235.

Self-validation: leaf counts per block must equal the v80/v81-salvage table
root 6 / Alignment 1 / BaseChar 6 / Combat 1 / Ability 231 / Stats 0 / Owner 3 /
Appearance 4 / Resource 1; the resolved names for the PROVEN blocks must be plausible
(Alignment -> an instance-map member, Combat -> a bool member, ...).

Usage:  python -I v81b_parse.py <x64dbg_log_path>   (writes output/v81b_walk_table.md)
"""
import sys, os, re, json

sys.stdout.reconfigure(encoding="utf-8")
if len(sys.argv) < 1 or (len(sys.argv) == 2 and sys.argv[1] in ("-h", "--help")):
    print(__doc__); sys.exit(2 if len(sys.argv) == 1 else 0)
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
    if not DICT or idx >= len(DICT) or DICT[idx] is None:
        base = "idx=%d" % idx
    else:
        base = DICT[idx]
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

TGT = 78235
events = []          # (kind, groups, line_idx)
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
if len(hdrs) < 9:
    print("Need >=9 HDR lines with tot=78235 (got %d). Was the dd64 imported and the world entered?"
          % len(hdrs))
    sys.exit(1)

# burst = largest run of consecutive HDR(tot) lines
runs, cur = [], [hdrs[0]]
for a, b in zip(hdrs, hdrs[1:]):
    if b[2] - a[2] < 4000:
        cur.append(b)
    else:
        runs.append(cur); cur = [b]
runs.append(cur)
burst = max(runs, key=len)
TAILHDR = None
if len(burst) > 9:
    # a tenth same-archive HDR right after the window = the next apply's head (or a
    # synthetic tail anchor) - keep the nine-block window and use it as the tail bound.
    TAILHDR = burst[9]
    burst = burst[:9]
if len(burst) != 9:
    print("WARNING: burst has %d HDR lines (expected 9) - continuing" % len(burst))
BL0, BL1 = burst[0][2], burst[-1][2] + 250
print("burst HDR lines %d at lines %d..%d; positions %s"
      % (len(burst), BL0, BL1, [h[0] for h in burst]))

NAMES = ["root", "Alignment", "BaseCharacterInfo", "CombatInfo", "Ability",
         "Stats", "OwnerInfo", "Appearance", "Resource"]
ranges = [(burst[i][0], burst[i + 1][0]) for i in range(len(burst) - 1)]
# last block: up to the next HDR of any tot after the burst, else +slack
tailpos = TAILHDR[0] if TAILHDR else None
if tailpos is None:
    for k, g, li in events:
        if k == "HDR" and li > BL1:
            tailpos = int(g[1]); break
laststart = burst[-1][0]
if tailpos is None or tailpos <= laststart:
    tailpos = laststart + (TGT - laststart)   # archive end fallback
ranges.append((laststart, tailpos))
print("block ranges:")
for i, (a, b) in enumerate(ranges):
    print("  #%d %-18s [%7d .. %7d) = %6d bits" % (i, NAMES[i], a, b, b - a))

# The walker operates on a BLOCK-LOCAL sub-archive: tot = that block's payload bits
# (observed 2026-11-15: 2868 BaseChar / 13891 Ability / 649 Appearance / 466 Owner).
# Window block payload sizes (block bits - header; headers: root 18, stably 147, Combat 139,
# Resource 269). tot==78235 also accepted (defensive).
EXPECT_PAYLOAD = [477, 977, 2868, 18, 13891, 57559, 466, 649, 22]
def in_window(tot, b):
    return tot == TGT or tot == EXPECT_PAYLOAD[b] or abs(tot - EXPECT_PAYLOAD[b]) <= 8

def bracket_of(line_idx):
    for i in range(len(burst) - 1):
        if burst[i][2] <= line_idx < burst[i + 1][2]:
            return i
    if line_idx >= burst[-1][2] and line_idx <= BL1:
        return len(burst) - 1
    return None

# gather per-block events
per = [[] for _ in range(9)]
for k, g, li in events:
    if k in ("HDR", "BEGIN"):
        continue
    b = bracket_of(li)
    if b is None:
        continue
    if k == "WALK":
        idx, mx, exp, tot, pos = (int(x) for x in g)
        if not in_window(tot, b):     # walker belongs to another archive
            continue
        per[b].append(dict(k=k, idx=idx & M32, max=mx & M32, exp=exp & 0xFFFF,
                           pos=pos & M32, tot=tot))
    elif k == "CNTA" or k == "CNTB":
        c, idx, pos, tot = (int(x) for x in g)
        if not in_window(tot, b):
            continue
        per[b].append(dict(k=k, c=c & M32, idx=idx & M32, pos=pos & M32, tot=tot))
    elif k == "LEAF":
        nq, cmd, nx, fl, pA, pB = (int(x) for x in g)
        pA, pB = pA & M32, pB & M32
        a, b2 = ranges[b]
        pos = pA if (a <= pA < b2 or a - 200 <= pA < b2) else (pB if (a <= pB < b2 or a - 200 <= pB < b2) else None)
        per[b].append(dict(k=k, nmq=nq, cmd=cmd & 0xFFFF, nx=nx & 0xFFFF, fl=fl & 0xFF,
                           pA=pA, pB=pB, pos=pos))
    elif k == "WTYPE":
        per[b].append(dict(k=k, case=int(g[0]) & 0x3F))

# pair WTYPE with the preceding LEAF
for tbl in per:
    last_leaf = None
    out = []
    for ev in tbl:
        if ev["k"] == "LEAF":
            last_leaf = ev
            out.append(ev)
        elif ev["k"] == "WTYPE":
            if last_leaf is not None and last_leaf.get("case") is None:
                last_leaf["case"] = ev["case"]
            else:
                out.append(ev)
        else:
            last_leaf = None
            out.append(ev)
    # drop orphan placeholder handling: keep non-LEAF/CNT/WTYPE-unmatched as-is
    for e in tbl:
        if e["k"] == "LEAF" and "case" not in e:
            e["case"] = None

out = ["# v81b walk-chain tables (ch19 972-983 apply archive, tot=%d)\n" % TGT]
for i, tbl in enumerate(per):
    a, b = ranges[i]
    leaves = [e for e in tbl if e["k"] == "LEAF"]
    out.append("\n## #%d %s [%d..%d) = %d bits - %d leaves\n" % (i, NAMES[i], a, b, b - a, len(leaves)))
    out.append("| # | property | case | cmdIdx | next | flag | pos | CNTA(c,idx) | CNTB(c,idx) | WALK(idx,max,exp) |\n")
    out.append("|---|---|---|---|---|---|---|---|---|---|\n")
    cnts = [(e, j) for j, e in enumerate(tbl)]
    n = 0
    for j, e in enumerate(tbl):
        if e["k"] == "LEAF":
            n += 1
            ca = next((x for x in tbl[j+1:] if x["k"] == "CNTA"), None)
            cb = next((x for x in tbl[j+1:] if x["k"] == "CNTB"), None)
            wk = next((x for x in tbl[j+1:] if x["k"] == "WALK"), None)
            out.append("| %d | **%s** | %s | %d | %d | %d | %s | %s | %s | %s |\n" % (
                n, nm(e["nmq"]), e["case"], e["cmd"], e["nx"], e["fl"],
                str(e["pos"]) if e["pos"] is not None else "pA=%d pB=%d" % (e["pA"], e["pB"]),
                ("%d,%d" % (ca["c"], ca["idx"])) if ca else "",
                ("%d,%d" % (cb["c"], cb["idx"])) if cb else "",
                ("%d,%d,%d" % (wk["idx"], wk["max"], wk["exp"])) if wk else ""))
        elif e["k"] in ("CNTA", "CNTB", "WALK") and (j == 0 or tbl[j-1]["k"] != "LEAF" or True):
            pass
txt = "".join(out)
opath = os.path.join(HERE, "output", "v81b_walk_table.md")
open(opath, "w", encoding="utf-8", newline="\n").write(txt)
print("\nwrote %s (%d bytes)" % (opath, len(txt)))

EXPECT = dict(zip(NAMES, (6, 1, 6, 1, 231, 0, 3, 4, 1)))
print("\n=== self-check (leaf counts vs v80/salvage) ===")
ok = True
for i, nmblk in enumerate(NAMES):
    got = len([e for e in per[i] if e["k"] == "LEAF"])
    tag = "OK" if got == EXPECT[nmblk] else "CHECK"
    ok &= got == EXPECT[nmblk]
    print("  %-18s %3d (expect %3d) %s" % (nmblk, got, EXPECT[nmblk], tag))
print("\nresolvable-name rate:")
for i, nmblk in enumerate(NAMES):
    leaves = [e for e in per[i] if e["k"] == "LEAF"]
    res = [nm(e["nmq"]) for e in leaves]
    named = [r for r in res if not r.startswith("idx=")]
    print("  %-18s %d/%d named: %s" % (nmblk, len(named), len(res),
          ", ".join(res[:8]) + (" ..." if len(res) > 8 else "")))
