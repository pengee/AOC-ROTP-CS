#!/usr/bin/env python -I
"""v81b walk-chain decoder - ch6 GameState mode (r98c, 2026-11-16).

Fork of v81b_parse.py (the ch19 nine-block tool - left untouched) for the ch6
GameState window: the SAME x64_bp_setup_v81b_walk_ordinals.dd64 trace brackets the
ch6 archive with a SINGLE HDR line (tot=123841 = SNA 388 + header 26 + chain 123427;
the walker logs tot=123427 on WALK/CNT lines). The Nov-15 v81b trace already
contains it (that run still replayed ch6) - no new instrument run was needed.

Emits the ordered leaf table for the chain:
  (property FName, case, cmdIdx, next, flag, pos, CNTA/CNTB(c,idx), WALK)
where CNT idx is the GLOBAL RepLayout handle (verified: 18=MaxNumberOfSiegeTeam-
Participants, 20=bAllowCombatSprint, 22=GameTimeScalar, 27=bVassalshipProtection
Enabled, 29=NodeNumberOfCitizensFastMap, 32=ReplicatedGlobalQuestCache per the v78
map, Debugging/output/v78_gamestate_handles.txt).

R136 WARNING (2026-12-19): the CNTA/CNTB/WALK columns on a ROW are attached by FORWARD
LOOKAHEAD - the pair printed under a leaf may belong to a LATER event, possibly in another
walk space. The wire ordinal is the ANNOUNCED c (the CNTB immediately preceding the LEAF in
RAW event order; first ordinal per space = WALK exp) - see docs/wire/ReplicationGrammar.md
2.10 and use v81b_ord_map_ch6.py for attribution; never transcribe these columns blind.

Usage: python -I v81b_parse_ch6.py <x64dbg_log>   (writes output/v81b_ch6_walk_table.md)
"""
import sys, os, re, json

sys.stdout.reconfigure(encoding="utf-8")
if len(sys.argv) < 2:
    print(__doc__); sys.exit(2)
log_path = sys.argv[1]

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
DICT = []
for d in [os.path.join(ROOT, "docs", "reference", "fname_dictionary.json"),
          os.path.join(ROOT, "ClientLogs", "fname_dictionary.json")]:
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

TGT_HDR = 123841       # the ch6 merged archive (SNA 388 + block header 26 + chain 123427)
TGT_CHAIN = 123427     # what the walker stamps on WALK/CNT lines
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

hdrs = [(int(g[1]), int(g[2]), li, g[0]) for k, g, li in events if k == "HDR" and int(g[2]) == TGT_HDR]
print("V81B lines: %d   HDR(tot=%d): %d" % (len(events), TGT_HDR, len(hdrs)))
if not hdrs:
    print("No ch6 HDR (tot=%d) in this log." % TGT_HDR); sys.exit(1)

# bracket = from the first ch6 HDR until the next HDR of ANY other archive
start_li = hdrs[0][2]
end_li = len(lines) - 1
tailpos = None
for k, g, li in events:
    if k == "HDR" and li > start_li and int(g[2]) != TGT_HDR:
        end_li = li - 1
        tailpos = int(g[1])   # reader pos at the next archive's head (in ITS space - not used)
        break
print("bracket lines %d..%d" % (start_li, end_li))

A0, A1 = 0, TGT_CHAIN     # chain-local bit space (WALK/CNT pos are chain-local)

per = []
for k, g, li in events:
    if k in ("HDR", "PAY", "BEGIN"):
        continue
    if not (start_li <= li <= end_li):
        continue
    if k == "WALK":
        idx, mx, exp, tot, pos = (int(x) for x in g)
        if tot not in (TGT_CHAIN, TGT_HDR):
            continue
        per.append(dict(k=k, idx=idx & M32, max=mx & M32, exp=exp & 0xFFFF, pos=pos & M32, tot=tot))
    elif k in ("CNTA", "CNTB"):
        c, idx, pos, tot = (int(x) for x in g)
        if tot not in (TGT_CHAIN, TGT_HDR):
            continue
        per.append(dict(k=k, c=c & M32, idx=idx & M32, pos=pos & M32, tot=tot))
    elif k == "LEAF":
        nq, cmd, nx, fl, pA, pB = (int(x) for x in g)
        pA, pB = pA & M32, pB & M32
        pos = pA if (A0 <= pA <= A1) else (pB if (A0 <= pB <= A1) else None)
        per.append(dict(k=k, nmq=nq, cmd=cmd & 0xFFFF, nx=nx & 0xFFFF, fl=fl & 0xFF,
                        pA=pA, pB=pB, pos=pos))
    elif k == "WTYPE":
        per.append(dict(k=k, case=int(g[0]) & 0x3F))

# pair WTYPE with the preceding LEAF
last_leaf = None
for ev in per:
    if ev["k"] == "LEAF":
        last_leaf = ev
        ev.setdefault("case", None)
    elif ev["k"] == "WTYPE":
        if last_leaf is not None and last_leaf.get("case") is None:
            last_leaf["case"] = ev["case"]
        last_leaf = None
    else:
        last_leaf = None
for e in per:
    if e["k"] == "LEAF" and "case" not in e:
        e["case"] = None

out = ["# v81b walk-chain table - ch6 GameState block (tot=%d, chain=%d)\n\n" % (TGT_HDR, TGT_CHAIN)]
out.append("| # | property | case | cmdIdx | next | flag | pos | CNTA(c,idx) | CNTB(c,idx) | WALK(idx,max,exp) |\n")
out.append("|---|---|---|---|---|---|---|---|---|---|\n")
n = 0
for j, e in enumerate(per):
    if e["k"] == "LEAF":
        n += 1
        ca = next((x for x in per[j+1:] if x["k"] == "CNTA"), None)
        cb = next((x for x in per[j+1:] if x["k"] == "CNTB"), None)
        wk = next((x for x in per[j+1:] if x["k"] == "WALK"), None)
        out.append("| %d | **%s** | %s | %d | %d | %d | %s | %s | %s | %s |\n" % (
            n, nm(e["nmq"]), e["case"], e["cmd"], e["nx"], e["fl"],
            str(e["pos"]) if e["pos"] is not None else "pA=%d pB=%d" % (e["pA"], e["pB"]),
            ("%d,%d" % (ca["c"], ca["idx"])) if ca else "",
            ("%d,%d" % (cb["c"], cb["idx"])) if cb else "",
            ("%d,%d,%d" % (wk["idx"], wk["max"], wk["exp"])) if wk else ""))
txt = "".join(out)
opath = os.path.join(HERE, "output", "v81b_ch6_walk_table.md")
open(opath, "w", encoding="utf-8", newline="\n").write(txt)
print("wrote %s (%d bytes, %d leaves)" % (opath, len(txt), n))

# cross-check: terminal CNTB near the chain end
term = [e for e in per if e["k"] == "CNTB" and e["pos"] and e["pos"] > TGT_CHAIN - 200]
print("terminal CNTB lines: %s" % [(e["c"], e["idx"], e["pos"]) for e in term])
first_named = [(nm(e["nmq"]), e["pos"]) for e in per if e["k"] == "LEAF"][:24]
print("first 24 leaves:", first_named)
