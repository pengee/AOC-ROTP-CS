#!/usr/bin/env python -I
"""r137: j9 under the SHIFTED-SCALAR LAW.

Established (r137_shift + this): interior 64-bit slots carry payload<<1 (j8=RecordId
snowflake family 32/32; j12=QuestLocationId 32/32; j11=ActivationStartTime f64-bits<<1
MONOTONIC 9.1e6->15.1e6 s, pairs ~0.1s apart; j13 = (0x234E2000<<1)=0x469C4000 = 20000.0f
EXACT = MapMarkerSize). So the interior scalar serializer = zigzag-style (v<<1)|flag.

j9 = TOptional<FVector_NetQuantize> GeneralQuestMarker, widths {47,68,71,74}.
NetQuantize components = ROUNDED floats (integer-valued). Under trailing-zero-trimmed
zigged serialization: per component [5b tz-count][zigged>>tz as (32-tz) bits] (UE5
SerializeInt form) or [tz 6b][...] variants. Presence bit first (or in tag 0x80 - ALREADY
accounted: tags show 0x80 on ALL j9 -> presence = 1 always, window = components only).

Grammar grid per component k in 0..2:
  tz field: 5b LSB | 6b LSB | none (32 raw)
  then payload (32-tz) bits LSB-first = zigged = (i<<1)|(neg?); value = unzig -> float(i)
Success = EXACT window consumption for all 32 recs AND components plausible:
  integral (NetQuantize rounds), |v| < 1e6; recs0-5 expected (0,0,0) or small.
"""
import os, re

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
LOG = os.path.join(ROOT, "ClientLogs", "x64dbg_TraceExecLogger_v81b_walk_ordinals.txt")
ARCH = os.path.join(HERE, "output", "p5_ch6_archive.bin")
FILE_BIT0, B, M32 = 3887, 99867, 0xFFFFFFFF

data = open(ARCH, "rb").read()
def gb(p, n):
    b = (FILE_BIT0 + p) >> 3
    s = (FILE_BIT0 + p) & 7
    return (int.from_bytes(data[b:b + 9], "little") >> s) & ((1 << n) - 1)

RX_HDR = re.compile(r"V81B HDR ar=(\w+) pos=(-?\d+) tot=(-?\d+)")
RX_LEAF = re.compile(r"V81B LEAF nm=(-?\d+) cmd=(-?\d+) nx=(-?\d+) fl=(-?\d+) pA=(-?\d+) pB=(-?\d+)")
started, leaves = False, []
for ln in open(LOG, "r", encoding="utf-8", errors="replace"):
    if not started:
        m = RX_HDR.search(ln)
        if m and int(m.group(3)) == 123841:
            started = True
        continue
    if "V81B HDR" in ln:
        break
    m = RX_LEAF.search(ln)
    if m:
        g = [int(x) for x in m.groups()]
        if (g[1] & 0xFFFF) == 32 and (g[4] & M32) <= 123427:
            leaves.append(g[4] & M32)
recs = [leaves[i * 14:(i + 1) * 14] for i in range(32)]

def unzig(u):
    return (u >> 1) ^ (-(u & 1))

def comps(p, w, tzbits, pres):
    """parse j9 window at chain bit p (value start), width w; returns [x,y,z] or None"""
    q = p + pres
    vals = []
    for k in range(3):
        if q + tzbits > p + w:
            return None
        tz = gb(q, tzbits); q += tzbits
        if tz > 31 or q + (32 - tz) > p + w:
            return None
        pay = gb(q, 32 - tz); q += 32 - tz
        vals.append(unzig(pay << tz))   # zigged int payload (NetQuantize = int coords)
    if q != p + w:
        return None
    return vals

best = []
for tzbits in (5, 6, None):
    for pres in (0, 1):
        ok, rows = 0, []
        for r, rec in enumerate(recs):
            p = B + rec[9]
            w = (B + rec[10] - 8) - p   # window = up to j10 tag
            v = comps(p, w, tzbits, pres) if tzbits else None
            if tzbits is None:  # raw-32 x3 shifted?
                if w == pres + 96:
                    v = [unzig(gb(p + pres + 32 * k, 32)) for k in range(3)]
                else:
                    v = None
            rows.append(v)
            if v is not None:
                ok += 1
        intgr = sum(1 for v in rows if v and all(abs(x) < 1_000_000 for x in v))
        print("tz=%s pres=%d : exact-consume %d/32, plausible %d" % (tzbits, pres, ok, intgr))
        if ok:
            print("   rec0:", rows[0], " rec6:", rows[6], " rec9:", rows[9], " rec30:", rows[30])
            best.append((ok, tzbits, pres))
