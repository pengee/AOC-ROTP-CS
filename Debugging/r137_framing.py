#!/usr/bin/env python -I
"""r137 framing decoder: container header (162b), j9 optional<NetQuantize>, element trailer (81b).

Facts (@122): interior B=99867; element = 14 tagged leaves; j13->next-j0 boundary = 81 bits
CONSTANT; j10 all-zero (count 0); j11 plausible f64; j9 width {47:6,71:14,76:2,79:10,82:10}? classes.
Serializers to fit (UE5 net forms):
  SerializeInt A: groups [cont bit0 | 7 data] (cont=bit0 of group, value chunks LSB-first)
  SerializeInt B: groups [data 7 bits | cont bit7]
  NetSerializeFloat (FVector_NetQuantize components):
     1b iszero; else 1b sign, then mantissa+exp byte-packed forms -> fit empirically
Approach: brute tiny syntax spaces; demand EXACT consumption of the fixed windows for all 32 recs.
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

# ---------- SerializeInt variants ----------
def si_a(p, maxb=64):   # cont = bit0 of group
    v = 0; sh = 0; n = 0
    while True:
        g = gb(p + n, 8); n += 8
        v |= (g & 0x7F) << sh; sh += 7
        if not (g & 1) or n >= maxb:
            return v, n, (g & 1) == 0
def si_b(p, maxb=64):   # cont = bit7
    v = 0; sh = 0; n = 0
    while True:
        g = gb(p + n, 8); n += 8
        v |= (g & 0x7F) << sh; sh += 7
        if not (g & 0x80) or n >= maxb:
            return v, n, (g & 0x80) == 0

# ---------- header ----------
hdr = B  # container header = chain [B .. B+162)
print("header 162 bits:")
print("".join(str(gb(hdr + i, 1)) for i in range(162)))
print("header bytes:", " ".join("%02X" % gb(hdr + 8 * i, 8) for i in range(21)))
for name, fn in (("siA", si_a), ("siB", si_b)):
    for off in range(0, 12):
        vals = []
        p = hdr + off
        for _ in range(6):
            v, n, done = fn(p)
            vals.append(v)
            p += n
        # candidate good reads: small ints, first chain ends clean
        if all(0 <= v <= 1000 for v in vals) and vals[0] in (32, 0, 1) :
            print("  %s@%d -> %s" % (name, off, vals))
# bit-aligned: first 1 bit then siA/siB
for name, fn in (("1b+siA", si_a), ("1b+siB", si_b)):
    p = hdr + 1
    vals = []
    for _ in range(6):
        v, n, _d = fn(p)
        vals.append(v)
        p += n
    print("  %s -> %s" % (name, vals))

# ---------- j9 optional (presence + 3 floats) ----------
print("\nj9 parses (presence 1b):")
def try_floats(p, w):
    """greedy: parse 3 floats where each float = 1b zero | [1b sign][6b exp][mantissa serint-like];
    returns list of (sign,exp,mant) or None if overruns."""
    out = []
    n = 0
    for _ in range(3):
        if gb(p + n, 1) == 0:
            n += 1
            out.append(0.0)
        else:
            n += 1
            sign = gb(p + n, 1); n += 1
            exp = gb(p + n, 6); n += 6
            v, ln, done = si_a(p + n)   # mantissa trailing form guess A
            n += ln
            out.append((sign, exp, v))
    return out, n
for k in (0, 1, 6, 9, 31):
    p9 = B + pos[k * 14 + 9]
    w = pos[k * 14 + 10] - 8 - pos[k * 14 + 9]
    pres = gb(p9, 1)
    f, used = try_floats(p9 + 1, w)
    print("  rec%-2d w=%-3d pres=%d used=%-3d %s" % (k, w, pres, used + 1, f))
    print("      bits:", "".join(str(gb(p9 + i, 1)) for i in range(min(w, 88))))

# ---------- element trailer after j13 (81 bits from j13 value start) ----------
print("\ntrailer windows (from j13 value-start, 81 bits):")
for k in (0, 1, 2, 3, 4, 5, 6, 7, 8, 30, 31):
    p13 = B + pos[k * 14 + 13]
    bits = "".join(str(gb(p13 + i, 1)) for i in range(81))
    print("  rec%-2d %s" % (k, bits))
# hypothesis grid on the trailer
print("\nhypothesis: j13 = SerializeFloat-1b-zero, then [?]:")
for k in range(6):
    p13 = B + pos[k * 14 + 13]
    z = gb(p13, 1)
    # then try serint at p13+1
    va, na, da = si_a(p13 + 1)
    vb, nb, db = si_b(p13 + 1)
    # and 8b term + 33b tail known: tail bits
    tail = gb(p13 + 40, 33)
    print("  rec%-2d floatzero=%d siA=%d(%db done=%s) siB=%d(%db done=%s) tail=%09X" % (k, z, va, na, da, vb, nb, db, tail))
# per-element key hypothesis: maybe header trailer = fast-array Index; decode 2b state + siA
print("\nstate+index parse from j13+1:")
for k in (0, 1, 2, 3, 30, 31):
    p13 = B + pos[k * 14 + 13]
    st = gb(p13 + 1, 2)
    v, n, d = si_a(p13 + 3)
    print("  rec%-2d state=%d idx=%d consumed=%d/%d" % (k, st, v, 3 + n, 81))
