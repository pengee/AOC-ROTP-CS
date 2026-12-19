#!/usr/bin/env python -I
"""r137 j9 FINAL grammar grid (uses TRUE bit-aligned windows from r137_master).

j9 = TOptional<FVector_NetQuantize> (tag 0x80 flag always set; the 4 fallback props).
Window widths {47,68,71,74}; 17 distinct bit patterns; constant byte slots per class.
Grid: presence{none,1b} x per-component grammar G x order; G variants (same G all 3 comps):
  A: [z1][s1][e6 raw bias64][tz5][mant(23-tz) LSB]
  B: [z1][s1][e6 raw bias64][tz5][mant(23-tz) MSB]
  C: [z1][s1][e8 raw IEEE][tz5][mant(23-tz) LSB]
  D: [z1][s1][e8 raw IEEE][mant(23-tz) LSB][tz5]
  E: [s1][e6 bias64][tz5][mant(23-tz) LSB]                (no zero flag)
  F: [1b hasvalue][s1][e6 bias64][mant(23-tz) LSB][tz5]
  G: [z1][s1][e5 bias15][tz4][mant(23-tz) LSB]
  H: [z1][e6 bias64][s1][tz5][mant MSB]
Success: exact total = window for ALL 32 recs; print tuples.
"""
import os, re, sys, struct, itertools
sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
LOG = os.path.join(ROOT, "ClientLogs", "x64dbg_TraceExecLogger_v81b_walk_ordinals.txt")
ARCH = os.path.join(HERE, "output", "p5_ch6_archive.bin")
CH, B, M32 = 3887, 99867, 0xFFFFFFFF
data = open(ARCH, "rb").read()

def gb(p, n):
    b = (CH + p) >> 3
    s = (CH + p) & 7
    return (int.from_bytes(data[b:b + 10], "little") >> s) & ((1 << n) - 1)

rx_leaf = re.compile(r"V81B LEAF nm=(-?\d+) cmd=(-?\d+) nx=(-?\d+) fl=(-?\d+) pA=(-?\d+) pB=(-?\d+)")
rx_hdr = re.compile(r"V81B HDR ar=(\w+) pos=(-?\d+) tot=(-?\d+)")
pos = []
started = False
for ln in open(LOG, "r", encoding="utf-8", errors="replace"):
    if not started:
        m = rx_hdr.search(ln)
        if m and int(m.group(3)) == 123841:
            started = True
        continue
    if "V81B HDR" in ln:
        break
    m = rx_leaf.search(ln)
    if m and int(m.group(2)) & 0xFFFF == 32:
        pA = int(m.group(5)) & M32
        if pA <= 123427:
            pos.append(pA)
recs = [pos[i * 14:(i + 1) * 14] for i in range(32)]

class RD:
    def __init__(self, base):
        self.p = base
    def bits(self, n, msb=False):
        v = gb(self.p, n)
        self.p += n
        if msb:
            r = 0
            for i in range(n):
                r = (r << 1) | ((v >> i) & 1)
            return r
        return v

def mk(zflag, sflag, ew, ebias, tzpos, mant_msb, tw):
    def g(rd):
        z = rd.bits(1) if zflag else 0
        if z:
            return 0.0
        s = rd.bits(1) if sflag else 0
        e = rd.bits(ew)
        if tzpos == "pre":
            tz = rd.bits(tw)
            m = rd.bits(23 - tz, mant_msb)
        elif tzpos == "post":
            m = rd.bits(23, mant_msb)  # fixed 23 then tz? (skip variant)
            tz = rd.bits(tw)
        else:
            tz = 0
            m = rd.bits(23, mant_msb)
        f = struct.unpack("f", struct.pack("I", (s << 31) | ((e + ebias) << 23) | m))[0]
        return f
    return g

GR = {
    "A": mk(1, 1, 6, 64, "pre", False, 5),
    "B": mk(1, 1, 6, 64, "pre", True, 5),
    "C": mk(1, 1, 8, 127, "pre", False, 5),
    "D": mk(1, 1, 8, 127, "post", False, 5),
    "E": mk(0, 1, 6, 64, "pre", False, 5),
    "F": mk(1, 1, 6, 64, "post", False, 5),  # [z][s][e][mant23][tz5] fixed-23 form
    "G": mk(1, 1, 5, 15, "pre", False, 4),
    "H": mk(1, 1, 6, 64, "pre", True, 5),
    "Z": mk(1, 0, 6, 64, "pre", False, 5),
}
# F special: mantissa fixed 23 then tz5 -> size = 1+1+6+23+5 = 36 same as A; keep

wins = []
for r in range(32):
    p0 = B + recs[r][9]
    w = recs[r][10] - 8 - recs[r][9]
    wins.append((p0, w))

for pres in (0, 1):
    for name in GR:
        if name == "F":
            continue
        ok = True
        vecs = []
        for (p0, w) in wins:
            rd = RD(p0)
            if pres:
                rd.bits(1)
            v = [GR[name](rd) for _ in range(3)]
            used = rd.p - p0
            if used != w:
                ok = False
                break
            vecs.append(v)
        if ok:
            print("WIN pres=%d grammar %s" % (pres, name))
            for r, v in enumerate(vecs):
                print("  rec%-2d %s" % (r, ["%.3f" % x for x in v]))
print("grid done")

# Also: dump exact window bit strings for manual work (authoritative, LSB-first)
print("\nexact windows:")
for r, (p0, w) in enumerate(wins):
    print("rec%-2d w=%-2d %s" % (r, w, "".join(str(gb(p0 + i, 1)) for i in range(w))))
