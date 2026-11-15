#!/usr/bin/env python -I
"""v81 walk-chain ordinal decoder - parses the x64dbg log from
x64_bp_setup_v81_walk_ordinals.dd64 and prints, for each of the nine ch19 972-983
component-window blocks, the ORDERED walk event table:

  (node idx, property FName, leaf type-case, wire counts CNTA/CNTB, bit positions)

The 78,235-bit apply archive is located by HDR/PAY lines with tot=78235 (unique);
its nine blocks are tiled by consecutive PAY pos values in geometry order (v80):
root, Alignment, BaseCharacterInfo, CombatInfo, Ability, Stats, OwnerInfo,
Appearance, Resource. Walker events are attributed by their logged pos.

Self-validation built in: the PROVEN blocks (root 1+3 refs / combat bool /
alignment visit-4 map / resource visit-3 5-bit / stats zero WLEAF) must reproduce
their known structure - if they do, the UNPROVEN tables (BaseChar/Ability/Owner/
Appearance) are trustworthy inputs for the generative emitters.

Usage:  python -I v81_parse.py <x64dbg_log_path>   (prints; writes output/v81_walk_table.md)
"""
import sys, os, re, json

sys.stdout.reconfigure(encoding="utf-8")
if len(sys.argv) < 2:
    print(__doc__)
    sys.exit(2)
log_path = sys.argv[1]

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
DICT_CANDIDATES = [
    os.path.join(ROOT, "ClientLogs", "fname_dictionary.json"),
    os.path.join(ROOT, "docs", "reference", "fname_dictionary.json"),
]
DICT = []
for d in DICT_CANDIDATES:
    if os.path.exists(d):
        raw = json.load(open(d, encoding="utf-8"))
        DICT = [None] * (max(int(k) for k in raw) + 1)
        for k, v in raw.items():
            DICT[int(k)] = v if isinstance(v, str) else str(v)
        print("fname dict: %s (%d names)" % (d, len(raw)))
        break
if not DICT:
    print("WARNING: no fname_dictionary.json found - names will print as idx=N")

def toi(s):
    return int(s, 16) if str(s).lower().startswith("0x") else int(s)

def nm(idx):
    idx &= 0xFFFFFFFF
    if not DICT or idx >= len(DICT) or DICT[idx] is None:
        return "idx=%d" % idx
    return DICT[idx]

RX = {
    "BEGINPLAY": re.compile(r"V81 BEGINPLAY pc=(\w+)"),
    "HDR": re.compile(r"V81 HDR ar=(\w+) pos=(\d+) tot=(\d+)"),
    "PAY": re.compile(r"V81 PAY ar=(\w+) pos=(\d+) tot=(\d+)"),
    "APPLY": re.compile(r"V81 APPLY obj=(\w+) name=(\w+) oidx=(\d+)"),
    "WALK": re.compile(r"V81 WALK idx0=(\d+) max=(\d+) c44=(\d+) exp=(\d+) tot=(\d+) pos=(\d+)"),
    "WLEAF": re.compile(
        r"V81 WLEAF idx=(\d+) nm=(\d+) n8=(\d+) n22=(\d+) nf=(\d+) onm=(\d+) a3=(\d+) pos=(\d+) tot=(\d+)"),
    "WTYPE": re.compile(r"V81 WTYPE case=(\d+)"),
    "WDESC": re.compile(r"V81 WDESC nm=(\d+) idx=(\d+) u16=(\d+) bitoff=(\d+) onm=(\d+)"),
    "CNTA": re.compile(r"V81 CNTA c=(\d+) idx=(\d+) pos=(\d+)"),
    "CNTB": re.compile(r"V81 CNTB c=(\d+) idx=(\d+) pos=(\d+)"),
}

# Expected nine-block names (v80 geometry order)
BLOCK_NAMES = ["root", "Alignment", "BaseCharacterInfo", "CombatInfo", "Ability",
               "Stats", "OwnerInfo", "Appearance", "Resource"]

events = []          # (kind, fields dict)
CUR = [0]            # last known block index (for posless events)
last_begin = -1
lines = open(log_path, "r", encoding="utf-8", errors="replace").read().splitlines()
for i, ln in enumerate(lines):
    if "V81 BEGINPLAY" in ln:
        last_begin = i
    if "V81 " not in ln:
        continue
    for kind, rx in RX.items():
        m = rx.search(ln)
        if m:
            events.append((kind, m.groups(), i))
            break

# 1) locate the window archive: HDR/PAY with tot == 78235
TGT = 78235
pays = [(int(g[1]), int(g[2]), li) for k, g, li in events if k == "PAY" and int(g[2]) == TGT]
hdrs = [(int(g[1]), int(g[2]), li) for k, g, li in events if k == "HDR" and int(g[2]) == TGT]
print("BEGINPLAY hits: %d   HDR(tot=%d): %d   PAY(tot=%d): %d"
      % (sum(1 for k, g, li in events if k == "BEGINPLAY"), TGT, len(hdrs), TGT, len(pays)))
if len(pays) < 2:
    print("No 972-983 apply burst captured (need >=2 PAY lines with tot=78235). "
          "Did the run enter the world with default gates (blocks still replayed)?")
    sys.exit(1)

# The nine HDR lines of the burst = 9 CONSECUTIVE HDR(tot) entries (largest such run).
# HDR pos = the EXACT block start (the v80-verified semantics), so ranges come from HDRs.
runs, cur = [], [hdrs[0]]
for a, b in zip(hdrs, hdrs[1:]):
    if b[2] - a[2] < 4000:
        cur.append(b)
    else:
        runs.append(cur)
        cur = [b]
runs.append(cur)
burst = max(runs, key=len)
print("apply burst: %d HDR lines at line-idx %d..%d" % (len(burst), burst[0][2], burst[-1][2]))

# Block ranges: [hdr_i.pos, hdr_{i+1}.pos); last ends at the next HDR line of ANY tot
# after the burst, else the max logged archive position + slack.
ranges = []
for i in range(len(burst) - 1):
    ranges.append((burst[i][0], burst[i + 1][0]))
tail = None
for k, g, li in events:
    if k == "HDR" and li > burst[-1][2]:
        tail = int(g[1])
        break
if tail is None or tail <= burst[-1][0]:
    mx = 0
    for k, g, li in events:
        if li >= burst[0][2] and k in ("HDR", "PAY", "WLEAF", "WALK", "CNTA", "CNTB"):
            v = {"HDR": 1, "PAY": 1, "WLEAF": 7, "WALK": 5, "CNTA": 2, "CNTB": 2}[k]
            mx = max(mx, int(g[v]))
    tail = mx + 1
ranges.append((burst[-1][0], tail))

def block_of(pos):
    for i, (a, b) in enumerate(ranges):
        if a <= pos < b:
            return i
    # positions before the first PAY (headers) attribute by line order fallback
    return 0 if pos < ranges[0][0] else len(ranges) - 1

print("block ranges (archive-absolute bit positions):")
for i, (a, b) in enumerate(ranges):
    label = BLOCK_NAMES[i] if i < len(BLOCK_NAMES) else "block%d" % i
    print("  #%d %-18s [%8d .. %8d)  %6d bits" % (i, label, a, b, b - a))

# 2) APPLY names in burst order
applies = [(g, li) for k, g, li in events if k == "APPLY" and li >= burst[0][2] - 50
           and li <= burst[-1][2] + 200]
print("\nAPPLY components (in order):", ", ".join(nm(toi(g[1])) for g, li in applies))

# 3) per-block event tables
per = [[] for _ in ranges]
pending_leaf = None   # WLEAF awaiting its WTYPE
def push(ev):
    if ev.get("pos") is None:
        per[CUR[0]].append(ev)
    else:
        b = block_of(ev["pos"])
        CUR[0] = b
        per[b].append(ev)

for k, g, li in events:
    if li < burst[0][2] - 200 or li > burst[-1][2] + 400:
        continue
    if k == "WLEAF":
        ev = dict(kind=k, idx=int(g[0]), nm=int(g[1]), n8=int(g[2]), n22=int(g[3]),
                  nf=int(g[4]), onm=int(g[5]), a3=int(g[6]), pos=int(g[7]), tot=int(g[8]),
                  case=None)
        if pending_leaf is not None:
            push(pending_leaf)   # leaf without a case (dispatch skipped it?)
        pending_leaf = ev
    elif k == "WTYPE":
        if pending_leaf is not None:
            pending_leaf["case"] = int(g[0])
            push(pending_leaf)
            pending_leaf = None
        else:
            push(dict(kind=k, case=int(g[0]), pos=None))
    elif k == "CNTA":
        push(dict(kind=k, c=int(g[0]), idx=int(g[1]), pos=int(g[2])))
    elif k == "CNTB":
        push(dict(kind=k, c=int(g[0]), idx=int(g[1]), pos=int(g[2])))
    elif k == "WALK":
        push(dict(kind=k, idx0=int(g[0]), max=int(g[1]), c44=int(g[2]), exp=int(g[3]),
                  pos=int(g[5])))
    elif k == "WDESC":
        # no pos field; attach to the CURRENT block by adjacency: use last known pos
        push(dict(kind=k, nm=int(g[0]), idx=int(g[1]), u16=int(g[2]), bitoff=int(g[3]),
                  onm=int(g[4]), pos=None))

# attach posless events (WDESC / stray WTYPE) forward-to-last-known
for tbl in per:
    lastpos = 0
    for ev in tbl:
        if ev.get("pos") is None:
            ev["pos"] = lastpos
        else:
            lastpos = ev["pos"]

out = []
out.append("# v81 walk-chain event tables (ch19 972-983 apply archive, tot=%d)\n" % TGT)
out.append("burst HDR lines: %d; blocks: %d (expected 9)\n" % (len(burst), len(ranges)))
for i, tbl in enumerate(per):
    label = BLOCK_NAMES[i] if i < len(BLOCK_NAMES) else "block%d" % i
    a, b = ranges[i]
    leaves = [e for e in tbl if e["kind"] == "WLEAF"]
    out.append("\n## #%d %s  [%d..%d) = %d bits, %d leaves\n" % (i, label, a, b, b - a, len(leaves)))
    out.append("| # | node idx | property | type case | n8(next) | n22(cmd) | nf | CNTA c | CNTB c | pos (in-block) |\n")
    out.append("|---|---|---|---|---|---|---|---|---|---|\n")
    n = 0
    for e in tbl:
        if e["kind"] == "WLEAF":
            n += 1
            out.append("| %d | %d | **%s** | %s | %d | %d | %d | | | %d |\n"
                       % (n, e["idx"], nm(e["nm"]), e["case"], e["n8"], e["n22"], e["nf"],
                          e["pos"] - a))
        elif e["kind"] == "CNTA":
            out.append("| | %d | (CNTA) | | | | | %d | | %d |\n" % (e["idx"], e["c"], e["pos"] - a))
        elif e["kind"] == "CNTB":
            out.append("| | %d | (CNTB) | | | | | | %d | %d |\n" % (e["idx"], e["c"], e["pos"] - a))
        elif e["kind"] == "WDESC":
            out.append("| | %d | (DESC into **%s**) | | | | u16=%d bitoff=%d | | | |\n"
                       % (e["idx"], nm(e["nm"]), e["u16"], e["bitoff"]))
        elif e["kind"] == "WALK":
            out.append("| | (WALK entry) idx0=%d max=%d exp=%d | | | | | | | %d |\n"
                       % (e["idx0"], e["max"], e["exp"], e["pos"] - a))
txt = "".join(out)
path = os.path.join(HERE, "output", "v81_walk_table.md")
open(path, "w", encoding="utf-8", newline="\n").write(txt)
print("\nwrote %s (%d bytes)" % (path, len(txt)))

# 4) self-check against the PROVEN blocks
print("\n=== self-check vs PROVEN blocks ===")
def leaves_of(label):
    i = BLOCK_NAMES.index(label)
    return [e for e in per[i] if e["kind"] == "WLEAF"]
ok = True
r = leaves_of("root")
print("root: %d leaves (expect 4: 52b-state + 3 guid refs)  -> %s"
      % (len(r), "OK" if len(r) == 4 else "CHECK"))
c = leaves_of("CombatInfo")
print("CombatInfo: %d leaves (expect 1 bool) -> %s" % (len(c), "OK" if len(c) == 1 else "CHECK"))
al = leaves_of("Alignment")
print("Alignment: %d leaves (expect 1 map) -> %s" % (len(al), "OK" if len(al) == 1 else "CHECK"))
rs = leaves_of("Resource")
print("Resource: %d leaves (expect 1) -> %s" % (len(rs), "OK" if len(rs) == 1 else "CHECK"))
st = leaves_of("Stats")
print("Stats: %d leaves (expect 0 - pure property stream) -> %s" % (len(st), "OK" if len(st) == 0 else "CHECK"))
for label in ("BaseCharacterInfo", "Ability", "OwnerInfo", "Appearance"):
    print("%s: %d leaves" % (label, len(leaves_of(label))))
