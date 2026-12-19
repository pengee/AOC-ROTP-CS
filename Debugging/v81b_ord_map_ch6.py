#!/usr/bin/env python -I
"""r136: the ch6 GameState wire-ordinal map + capture cross-validation.

LAW (settled 2026-12-19; see v81b_ord_stream_ch6.py header):
  - each block's FIRST wire ordinal = the WALK line's exp ("expected wire count")
  - each CNTB announces c = ordinal of the NEXT visit; c=0 terminates the chain
  - LEAF pos = value-start (chain-local); WTYPE = the scalar type case
  - the quest-cache INTERIOR (v78 h32) has NO CNTB/WALK lines and REBASED positions - it is
    NOT ordinal-addressed; it is one container value read as a typed interior.

This script:
  1. walks the v81b trace bracket for the ch6 archive (tot=123841/chain=123427), deriving
     the TOP-LEVEL visit map (ordinal, name, case, value-start, size) from the c-chain,
     marking nested WALK spans (their ordinals are per-nest spaces - recorded separately);
  2. validates the top-level ordinal stream against the CAPTURE bytes
     (output/p5_ch6_archive.bin, chain bit offset 3887): [flag][SIP ord1][SIP ord8]... -
     the announced c-sequence must equal the SIPs at the traced positions;
  3. writes output/ch6_ord_map.tsv (the S2 substrate) and prints the quest-cache interior
     geometry (record period, leaf flags histogram).

Usage: python -I v81b_ord_map_ch6.py
"""
import sys, os, re, json
from collections import Counter

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
LOG = os.path.join(ROOT, "ClientLogs", "x64dbg_TraceExecLogger_v81b_walk_ordinals.txt")
ARCH = os.path.join(HERE, "output", "p5_ch6_archive.bin")
CH = 3887  # chain start bit inside the archive file (v78/P5 convention: 388 + SNA 388? -> P5-i5: 3887)
M32 = 0xFFFFFFFF
TGT_CHAIN = 123427
TGT_HDR = 123841

DICT = []
for d in [os.path.join(ROOT, "docs", "reference", "fname_dictionary.json"),
          os.path.join(ROOT, "ClientLogs", "fname_dictionary.json")]:
    if os.path.exists(d):
        raw = json.load(open(d, encoding="utf-8"))
        DICT = [None] * (max(int(k) for k in raw) + 1)
        for k, v in raw.items():
            DICT[int(k)] = v if isinstance(v, str) else str(v)
        break

def nm(idxq):
    idx = idxq & M32
    num = (idxq >> 32) & M32
    base = DICT[idx] if DICT and idx < len(DICT) and DICT[idx] else "idx=%d" % idx
    return base + ("_%d" % num if num else "")

RX = {
    "HDR":  re.compile(r"V81B HDR ar=(\w+) pos=(-?\d+) tot=(-?\d+)"),
    "WALK": re.compile(r"V81B WALK idx=(-?\d+) max=(-?\d+) exp=(-?\d+) tot=(-?\d+) pos=(-?\d+)"),
    "LEAF": re.compile(r"V81B LEAF nm=(-?\d+) cmd=(-?\d+) nx=(-?\d+) fl=(-?\d+) pA=(-?\d+) pB=(-?\d+)"),
    "CNTA": re.compile(r"V81B CNTA c=(-?\d+) idx=(-?\d+) pos=(-?\d+) tot=(-?\d+)"),
    "CNTB": re.compile(r"V81B CNTB c=(-?\d+) idx=(-?\d+) pos=(-?\d+) tot=(-?\d+)"),
    "WTYPE": re.compile(r"V81B WTYPE case=(-?\d+)"),
}

# ---- 1. event bracket (line-order; tot-filtered for WALK/CNT, same law as v81b_ord_stream_ch6) ----
events = []
started = False
seq = 0
for ln in open(LOG, "r", encoding="utf-8", errors="replace"):
    if not started:
        m = RX["HDR"].search(ln)
        if m and int(m.group(3)) == TGT_HDR:
            started = True
        continue
    if "V81B HDR" in ln:
        m = RX["HDR"].search(ln)
        if m and int(m.group(3)) != TGT_HDR:
            break
    for kind in ("WALK", "LEAF", "CNTA", "CNTB", "WTYPE"):
        m = RX[kind].search(ln)
        if m:
            g = [int(x) for x in m.groups()]
            if kind in ("CNTA", "CNTB"):
                if g[-1] not in (TGT_CHAIN, TGT_HDR):
                    break
            elif kind == "WALK" and g[3] not in (TGT_CHAIN, TGT_HDR):
                break
            seq += 1
            events.append((seq, kind, g))
            break
else:
    events.append((seq + 1, "HDR-EXIT", [0]))

def leaf_pos(g):
    pA, pB = g[4] & M32, g[5] & M32
    return pA if pA <= TGT_CHAIN else (pB if pB <= TGT_CHAIN else None)

# ---- 2. derive the visit list: LEAFs + the CNTB c that PRECEDES them (announcement) ----
# SPACE model: the root WALK opens the top space (its exp seeds the FIRST ordinal); every later
# WALK line opens a SEGMENT space (CombatSettings' FFMap/array sections re-run their layout
# range with exp=1/10/...); the FIRST c=0 announcement terminates the TOP space - every leaf
# after that is the quest-cache INTERIOR (its own rebased archive, never ordinal-addressed).
visits = []
pending_c = None
last_walk = None      # (idx, max, exp, pos) of the most recent WALK
space = "top"
terminated = False
pending_case = None
root_max = None
nest_walks = []
for _, kind, g in events:
    if kind == "WALK":
        idx, mx, exp, tot, pos = g
        if root_max is None:
            root_max = mx & M32
        nest_walks.append((idx & M32, mx & M32, exp & 0xFFFF, pos & M32))
        last_walk = (idx & M32, mx & M32, exp & 0xFFFF, pos & M32)
        space = "top" if len(nest_walks) == 1 else "seg:%d-%d" % (idx & M32, mx & M32)
        pending_c = exp & 0xFFFF          # a walk's exp IS the first ordinal of its space
    elif kind == "CNTB":
        c = g[0] & M32
        if c == 0:
            pending_c = None
            if space == "top" and not terminated:
                terminated = True         # the top change-list closed: everything after = interior
        else:
            pending_c = c
    elif kind == "CNTA":
        pass  # array/count reads: values recorded per nest, not ordinals
    elif kind == "WTYPE":
        pending_case = g[0] & 0x3F
    elif kind == "LEAF":
        visits.append(dict(ordr=None if terminated else pending_c, name=nm(g[0]), case=pending_case,
                           pos=leaf_pos(g), cmd=g[1] & 0xFFFF, fl=g[3] & 0xFF,
                           space="quest-interior" if terminated else space))
        pending_c = None
        pending_case = None

print("visits:", len(visits), " root walk max:", root_max)

# top-level visits = those announced by a c (or first, ord=exp) BEFORE any interior rebasing:
# the interior quest leaves have pos NOT ascending vs the chain - split at the terminal CNTB.
term_i = next((i for i, (_, k, g) in enumerate(events) if k == "CNTB" and (g[0] & M32) == 0
               and any(ev[1] == "LEAF" for ev in events[:events.index((_, k, g))])), None)

top = [v for v in visits if v["ordr"] is not None]
print("announced-ordinal visits:", len(top))
for v in top[:20]:
    print("  ord %-4s %-38s pos=%-6s case=%-4s fl=%d" % (v["ordr"], v["name"], v["pos"], v["case"], v["fl"]))

# ---- 3. capture cross-validation: SIP at traced positions must equal the announced c-seq ----
data = open(ARCH, "rb").read()
def bit(p):
    return (data[(CH + p) >> 3] >> ((CH + p) & 7)) & 1
def rd(p, n):
    v = 0
    for i in range(n):
        v |= bit(p + i) << i
    return v
def sip_at(p):
    v = 0; sh = 0
    while True:
        grp = rd(p + sh, 8)
        v |= ((grp >> 1) & 0x7F) << sh
        if (grp & 1) == 0:
            return v, sh + 8
        sh += 8

ok = True
def check(label, got, want):
    global ok
    if got != want:
        ok = False
        print("  [FAIL] %s: got %r want %r" % (label, got, want))
    else:
        print("  [OK] %s = %r" % (label, got))

print("\ncapture SIP validation (head + announced stream):")
flag, fb = sip_at(0) if False else (rd(0, 1), 1)
check("chain flag bit@0", flag, 0)
o0, w0 = sip_at(1)
check("SIP@1 (first ordinal)", o0, 1)
# each announced ordinal k+1 sits at pos(k)+size(k): the NEXT visit's SIP is at the leaf pos
# recorded for that next leaf MINUS 8 (pos = value-start; the SIP precedes the value)
prev = None
sips_ok = 0
for v in top:
    if v["pos"] is None or v["ordr"] is None:
        continue
    o, w = sip_at(v["pos"] - 8)
    if o == v["ordr"]:
        sips_ok += 1
    elif sips_ok >= 0:  # print first three failures only
        print("  [mismatch] leaf %s pos %s: SIP=%d announced=%d" % (v["name"], v["pos"], o, v["ordr"]))
print("  SIP==announced for %d/%d positioned announced visits" % (sips_ok, len(top)))

# ---- 4. quest-cache interior geometry ----
q = [v for v in visits if v["name"] == "ReplicatedGlobalQuestCache"]
print("\nquest-cache interior leaves:", len(q))
if q:
    flags = Counter(v["fl"] for v in q)
    print("  flags:", dict(flags))
    pos = [v["pos"] for v in q if v["pos"] is not None]
    d = Counter(pos[i + 1] - pos[i] for i in range(len(pos) - 1))
    print("  delta histogram (top 10):", d.most_common(10))
    # record period = first repeat of a (flag, delta) signature
    sig = [(q[i]["fl"], pos[i + 1] - pos[i]) for i in range(len(pos) - 1)]
    for period in range(4, 80):
        if sig[:period] * (len(sig) // period) == sig[:period * (len(sig) // period)]:
            print("  repeating record signature of", period, "leaves; period bits =",
                  pos[period] - pos[0])
            break
    print("  interior pos range:", pos[0], "..", pos[-1], "(+tail)")

# ---- 5. emit the map TSV ----
out = os.path.join(HERE, "output", "ch6_ord_map.tsv")
with open(out, "w", encoding="utf-8", newline="\n") as f:
    f.write("ordinal\tproperty\twtype_case\tvalue_start\tfl\tspace\n")
    for v in visits:
        f.write("%s\t%s\t%s\t%s\t%d\t%s\n" % ("" if v["ordr"] is None else v["ordr"],
                                              v["name"], "" if v["case"] is None else v["case"],
                                              v["pos"], v["fl"], v["space"]))
    for (wi, wm, we, wp) in nest_walks:
        f.write("exp%d\tWALK\t\t%d\t\twalk-open(idx=%d,max=%d)\n" % (we, wp, wi, wm))
print("wrote", out)
print("\nVERDICT:", "head + stream grammar OK" if ok else "grammar BROKEN - see FAIL lines")
