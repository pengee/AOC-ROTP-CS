#!/usr/bin/env python -I
"""r136 step 1: raw V81B event stream for the ch6 archive, with the RESOLVED attribution.

LAW (settled 2026-12-19 from x64_bp_setup_v81b_walk_ordinals.dd64 + p5_ch6_head_verify2.py
+ the region-955 table's inline CNTBs):
  - each block's FIRST wire ordinal = the WALK line's exp (walkCtx+90.2 "expected wire count")
  - each CNTB (c, idx): c = ordinal of the NEXT visit, idx+1 = ordinal of the leaf just done
  - CNTB pos = end of the next entry's 8-bit SIP; LEAF pos = value-start (chain-local)
  - 0 announcement terminates the block's chain
This script does NOT rebuild the tables (v81b_parse_ch6.py stays as generated); it prints the
RAW ORDERED STREAM (LEAF/WALK/CNTA/CNTB, masked, chain-filtered) in selectable windows so the
nesting model (what WALK/CNTA fire when the walk dives into a container like
ReplicatedGlobalQuestCache at v78 h32) can be read directly before the map builder is written.

Usage: python -I v81b_ord_stream_ch6.py [window ...]
  windows: head (first 80 events) | quest (first 40 from the first ReplicatedGlobalQuestCache
           LEAF) | questend (last 20 before the terminal CNTB) | counts (type histogram)
  default: head quest counts
"""
import sys, os, re, json

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
LOG = next(p for p in (os.path.join(ROOT, "ClientLogs", "x64dbg_TraceExecLogger_v81b_walk_ordinals.txt"),
                       os.path.join(ROOT, "ClientLogs", "v81b_log.txt"))
           if os.path.exists(p))

DICT = []
for d in [os.path.join(ROOT, "docs", "reference", "fname_dictionary.json"),
          os.path.join(ROOT, "ClientLogs", "fname_dictionary.json")]:
    if os.path.exists(d):
        raw = json.load(open(d, encoding="utf-8"))
        DICT = [None] * (max(int(k) for k in raw) + 1)
        for k, v in raw.items():
            DICT[int(k)] = v if isinstance(v, str) else str(v)
        break

M32 = 0xFFFFFFFF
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
TGT_CHAIN = 123427
TGT_HDR = 123841

events = []  # (seq, kind, fields, line)
started = False
stopped = False
seq = 0
for ln in open(LOG, "r", encoding="utf-8", errors="replace"):
    if not started:
        if "V81B HDR" in ln:
            m = RX["HDR"].search(ln)
            if m and int(m.group(3)) == TGT_HDR:
                started = True
        continue
    if stopped:
        break
    if "V81B HDR" in ln:
        m = RX["HDR"].search(ln)
        if m and int(m.group(3)) != TGT_HDR:
            events.append((seq, "HDR-EXIT", int(m.group(3)), ""))
            stopped = True
            continue
    for kind in ("WALK", "LEAF", "CNTA", "CNTB", "WTYPE"):
        m = RX[kind].search(ln)
        if m:
            g = [int(x) for x in m.groups()]
            # tot position: WALK idx max exp TOT pos | CNTA/CNTB c idx pos TOT
            if kind in ("CNTA", "CNTB"):
                if g[-1] not in (TGT_CHAIN, TGT_HDR):
                    break
            elif kind == "WALK" and g[3] not in (TGT_CHAIN, TGT_HDR):
                break  # different archive
            seq += 1
            events.append((seq, kind, g, ln.strip()))
            break

print("events in ch6 bracket:", seq)

# LEAF pos selection exactly as v81b_parse_ch6.py: pA if in [0..TGT_CHAIN] else pB else None
def leaf_pos(g):
    pA, pB = g[4] & M32, g[5] & M32
    return pA if pA <= TGT_CHAIN else (pB if pB <= TGT_CHAIN else None)

def show(lo, hi, label):
    print("\n===== %s (events %d..%d) =====" % (label, lo, hi))
    for e in events:
        if not (lo <= e[0] <= hi):
            continue
        s, kind, g, _ = e
        if kind == "LEAF":
            print("%5d LEAF  %-38s cmd=%-5d nx=%-5d fl=%-3d pos=%s" %
                  (s, nm(g[0]), g[1] & 0xFFFF, g[2] & 0xFFFF, g[3] & 0xFF, leaf_pos(g)))
        elif kind == "WALK":
            print("%5d WALK  idx=%d max=%d exp=%d pos=%d" % (s, g[0] & M32, g[1] & M32, g[2] & 0xFFFF, g[4] & M32))
        elif kind in ("CNTA", "CNTB"):
            print("%5d %s  c=%-5d idx=%-5d pos=%d" % (s, kind, g[0] & M32, g[1] & M32, g[2] & M32))
        elif kind == "WTYPE":
            print("%5d WTYPE case=%d" % (s, g[0] & 0x3F))
        else:
            print("%5d %s tot=%d" % (s, kind, g))

wins = sys.argv[1:] or ["head", "quest", "counts"]
if "head" in wins:
    show(1, 80, "head")
if "quest" in wins:
    q = next((e[0] for e in events if e[1] == "LEAF" and nm(e[2][0]) == "ReplicatedGlobalQuestCache"), None)
    if q is None:
        print("no ReplicatedGlobalQuestCache LEAF found")
    else:
        print("first quest-cache LEAF at event", q)
        show(q - 6, q + 40, "quest-cache entry")
        qs = [e[0] for e in events if e[1] == "LEAF" and nm(e[2][0]) == "ReplicatedGlobalQuestCache"]
        print("quest-cache LEAFs:", len(qs), "events", qs[0], "..", qs[-1])
        show(qs[-1] - 12, qs[-1] + 8, "quest-cache exit")
if "head33" in wins:
    show(80, 160, "head tail (33+)")
if "counts" in wins:
    from collections import Counter
    c = Counter(e[1] for e in events)
    print("\nevent counts:", dict(c))
    leaves = [e for e in events if e[1] == "LEAF"]
    names = Counter(nm(e[2][0]) for e in leaves)
    print("distinct LEAF names:", len(names))
    for n, k in names.most_common(14):
        print("  %-44s %d" % (n, k))
