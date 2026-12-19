#!/usr/bin/env python -I
"""r137 trailer/key fit: per-element trailer (bits j13+40..) vs the container gap [7332..99867).

Hypothesis: trailer = [1b flag][key SerializeInt] where key = fast-array element key;
the 92K gap between the container SIP@7324 and the first element carries a key->index
structure (bitmap or key list). Measure both, cross-reference.
"""
import os, re, sys
from collections import Counter

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
LOG = os.path.join(os.path.dirname(HERE), "ClientLogs", "x64dbg_TraceExecLogger_v81b_walk_ordinals.txt")
DATA = open(os.path.join(HERE, "output", "p5_ch6_archive.bin"), "rb").read()
C0 = 3887
M32 = 0xFFFFFFFF
B = 99867

def gb(p, n):
    fb = (C0 + p) >> 3
    sh = (C0 + p) & 7
    v = int.from_bytes(DATA[fb:fb + 16], "little") >> sh
    return v & ((1 << n) - 1)
def bit(p):
    return (DATA[(C0 + p) >> 3] >> ((C0 + p) & 7)) & 1

RX_LEAF = re.compile(r"V81B LEAF nm=(-?\d+) cmd=(-?\d+) nx=(-?\d+) fl=(-?\d+) pA=(-?\d+) pB=(-?\d+)")
RX_HDR = re.compile(r"V81B HDR ar=(\w+) pos=(-?\d+) tot=(-?\d+)")
pos = []
started = False
for ln in open(LOG, "r", encoding="utf-8", errors="replace"):
    if "V81B HDR" in ln:
        m = RX_HDR.search(ln)
        if m and int(m.group(3)) == 123841:
            started = True
        elif started and m:
            break
        continue
    if started:
        m = RX_LEAF.search(ln)
        if m and (int(m.group(2)) & 0xFFFF) == 32:
            p = int(m.group(5)) & M32
            if p <= 123427:
                pos.append(p)
assert len(pos) == 448

def si_a(p):
    v = 0; sh = 0; n = 0
    while True:
        g = gb(p + n, 8); n += 8
        v |= (g & 0x7F) << sh; sh += 7
        if not (g & 1):
            return v, n
def si_b(p):
    v = 0; sh = 0; n = 0
    while True:
        g = gb(p + n, 8); n += 8
        v |= (g & 0x7F) << sh; sh += 7
        if not (g & 0x80):
            return v, n

# 1) trailer: bit-exact dump with indices of differences vs rec0
p13s = [B + pos[k * 14 + 13] for k in range(32)]
base = [gb(p13s[0] + i, 1) for i in range(32, 81)]
print("trailer bits 32..80 diff-map (vs rec0), per rec:")
for k in range(32):
    d = [i + 32 for i in range(49) if gb(p13s[k] + 32 + i, 1) != base[i]]
    print("  rec%-2d %s" % (k, d if len(d) < 24 else "DIFFUSE:" + str(len(d))))

# 2) field extraction attempts on bits 40..72
print("\ncandidate fields:")
keys_a, keys_b = [], []
for k in range(32):
    p = p13s[k]
    v1 = gb(p + 40, 33)
    va, na = si_a(p + 40)
    vb, nb = si_b(p + 40)
    vc, nc = si_a(p + 41)
    keys_a.append(va); keys_b.append(vc)
    print("  rec%-2d b40..=%09X siA=%d(%db) siB=%d(%db) siA@41=%d(%db)" % (k, v1, va, na, vb, nb, vc, nc))

# 3) the gap [7332..99867): popcount census
gap_lo, gap_hi = 7340, B
tot = sum(bit(p) for p in range(gap_lo, gap_hi))
print("\ngap [%d,%d): %d bits, popcount %d (%.1f%%)" % (gap_lo, gap_hi, gap_hi - gap_lo, tot, 100.0 * tot / (gap_hi - gap_lo)))
# set-bit positions if sparse enough
ones = [p - gap_lo for p in range(gap_lo, gap_hi) if bit(p)]
print("first 60 one-positions (gap-rel):", ones[:60])
print("last 20:", ones[-20:] if len(ones) > 20 else "")

# 4) element keys vs gap: do trailer key values index into gap set bits?
if len(ones) < 200:
    print("\nkeys vs ones:", "keys_b first16", keys_b[:16])
