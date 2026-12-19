#!/usr/bin/env python -I
"""r137 j9 exhaustive grammar search: offset x bitorder x expwidth x bias x tzmode.

Anchors: rec0/1/2 share one 47-bit pattern (identical marker); rec30/31 share a 71-bit
pattern; recs 9,18,20,21 start with bit 0. A winner = every record fully consumed by
3 float fields, all finite, |v| <= 1e6, and rec0==rec1==rec2 values, rec30==rec31.
"""
import sys, os, re, itertools
from collections import Counter

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
LOG = os.path.join(ROOT, "ClientLogs", "x64dbg_TraceExecLogger_v81b_walk_ordinals.txt")
ARCH = os.path.join(HERE, "output", "p5_ch6_archive.bin")
B = 99867
M32 = 0xFFFFFFFF

data = open(ARCH, "rb").read()
def gb(p, n):
    b = (3887 + p) >> 3
    sh = (3887 + p) & 7
    w = int.from_bytes(data[b:b + 10], "little") >> sh
    return w & ((1 << n) - 1)

RX_HDR = re.compile(r"V81B HDR ar=(\w+) pos=(-?\d+) tot=(-?\d+)")
RX_LEAF = re.compile(r"V81B LEAF nm=(-?\d+) cmd=(-?\d+) nx=(-?\d+) fl=(-?\d+) pA=(-?\d+) pB=(-?\d+)")
pos = []
started = False
for ln in open(LOG, "r", encoding="utf-8", errors="replace"):
    if not started:
        m = RX_HDR.search(ln)
        if m and int(m.group(3)) == 123841:
            started = True
        continue
    if RX_HDR.search(ln):
        break
    m = RX_LEAF.search(ln)
    if m:
        cmd, pA = int(m.group(2)), int(m.group(5))
        if (cmd & 0xFFFF) == 32 and 0 <= (pA & M32) <= 123427:
            pos.append(pA & M32)
assert len(pos) == 448, len(pos)
recs = [pos[i * 14:(i + 1) * 14] for i in range(32)]
wins = [(gb(B + r[9], w), w) for r, w in
        [(r, r[10] - 8 - r[9]) for r in recs]]

def try_parse(word, w, off, lsb, expw, bias, tzmode, zmode):
    """zmode: 0 -> valuebit 0 means zero-float; 1 -> valuebit 1 means nonzero."""
    i = off
    vals = []
    for c in range(3):
        if i >= w:
            return None
        z = (word >> i) & 1
        i += 1
        if (zmode == 0 and z == 1) or (zmode == 1 and z == 0):
            vals.append(0.0)
            continue
        if i + 1 + expw > w:
            return None
        sign = (word >> i) & 1
        def rd_field(n, msb):
            nonlocal i
            if i + n > w:
                raise IndexError
            v = 0
            for k in range(n):
                bit = (word >> (i + k)) & 1
                v |= bit << (k if not msb else n - 1 - k)
            i += n
            return v
        try:
            e = rd_field(expw, not lsb)   # exp opposite order to mantissa? try both via lsb flip below
            e = e - bias
            if tzmode == 4:
                tz = rd_field(4, not lsb)
            elif tzmode == 5:
                tz = rd_field(5, not lsb)
            else:
                tz = 0
            nm = 23 - tz
            if nm < 0:
                return None
            # mantissa: field bits, both orders covered by lsb param
            if i + nm > w:
                return None
            mant = 0
            for k in range(nm):
                bit = (word >> (i + k)) & 1
                mant |= bit << (k if lsb else nm - 1 - k)
            i += nm
        except IndexError:
            return None
        v = float((mant << 3) | 0x800000) * (2.0 ** (e - 23))
        vals.append(-v if sign else v)
    if i != w:
        return None
    if any(v != v or abs(v) > 1e6 for v in vals):
        return None
    return tuple(vals)

results = {}
grid = list(itertools.product(range(0, 5), (True, False), (5, 6, 7, 8), (63, 64, 96, 127), (0, 4, 5), (0, 1)))
print("grid size:", len(grid))
for (off, lsb, expw, bias, tzmode, zmode) in grid:
    ok, vals = True, []
    for (word, w) in wins:
        try:
            r = try_parse(word, w, off, lsb, expw, bias, tzmode, zmode)
        except Exception:
            r = None
        if r is None:
            ok = False
            break
        vals.append(r)
    if ok:
        # anchor checks
        if vals[0] != vals[1] or vals[1] != vals[2] or vals[30] != vals[31]:
            continue
        print("WINNER off=%d lsb=%s expw=%d bias=%d tz=%d z%dnz=%d" % (off, lsb, expw, bias, tzmode, zmode))
        for k in (0, 6, 9, 30):
            print("   rec%-2d %s" % (k, vals[k]))
        results[(off, lsb, expw, bias, tzmode, zmode)] = vals
if not results:
    print("still no winner")
