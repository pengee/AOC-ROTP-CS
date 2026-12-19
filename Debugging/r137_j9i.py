#!/usr/bin/env python -I
"""r137 j9i: END-ANCHORED IEEE float scan for the j9 (TOptional<FVector_NetQuantize>) window.

MOTIVATION (r137_j9h finding): the last 32 bits ending exactly 8 bits before the j10 tag read
0x3E800000 = 0.25f IEEE-BE for recs 0-5. Hypothesis: floats are written as raw IEEE (like the
top-level scalars, PROVEN raw @b8) anchored so their LAST byte is the last window byte (the
value region ends flush before the next 8-bit tag); the variable window width comes from the
LEADING side (flags/counts/zero-compression), NOT from trailing-zero trimming.

Test: for each rec, take 10 bytes ending at the j10 tag (chain bits pos10-88..pos10-8).
Scan every 4-byte window at every byte offset (and the end-aligned one specifically) for
IEEE f32 (both LE and BE byte order) with plausible value: finite, |v| in (1e-6, 3e6),
NOT denormal, exponent in [90,150] (i.e. values from ~1e-8..1e15 but filter further to
|v|<3e6). Print the offset-consistency census: which byte offsets (relative to window END)
yield plausible floats in >=20 recs. If a consistent triple (X,Y,Z) appears -> LAW FOUND.
"""
import os, re, struct

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
LOG = os.path.join(ROOT, "ClientLogs", "x64dbg_TraceExecLogger_v81b_walk_ordinals.txt")
ARCH = os.path.join(HERE, "output", "p5_ch6_archive.bin")
CH = 3887
M32 = 0xFFFFFFFF
B = 99867
TGT_HDR, TGT_CHAIN = 123841, 123427

data = open(ARCH, "rb").read()
def gb(p, n):
    b = (CH + p) >> 3
    sh = (CH + p) & 7
    v = int.from_bytes(data[b:b+16], "little")
    return (v >> sh) & ((1 << n) - 1)

RX_HDR = re.compile(r"V81B HDR ar=(\w+) pos=(-?\d+) tot=(-?\d+)")
RX_LEAF = re.compile(r"V81B LEAF nm=(-?\d+) cmd=(-?\d+) nx=(-?\d+) fl=(-?\d+) pA=(-?\d+) pB=(-?\d+)")
leaves, started = [], False
for ln in open(LOG, "r", encoding="utf-8", errors="replace"):
    if not started:
        m = RX_HDR.search(ln)
        if m and int(m.group(3)) == TGT_HDR:
            started = True
        continue
    if "V81B HDR" in ln:
        m = RX_HDR.search(ln)
        if m and int(m.group(3)) != TGT_HDR:
            break
    m = RX_LEAF.search(ln)
    if m:
        cmd = int(m.group(2)) & 0xFFFF
        pA = int(m.group(5)) & M32
        if cmd == 32 and pA <= TGT_CHAIN:
            leaves.append(pA)
recs = [leaves[i:i+14] for i in range(0, len(leaves), 14)]
assert len(recs) == 32, len(recs)

def plausible(v):
    import math
    if v is None or math.isnan(v) or math.isinf(v):
        return False
    if v == 0.0:
        return True   # zero plausible; flagged separately
    return 1e-4 < abs(v) < 3e6

# census: offset o (0..71) = float's START relative to (pos10-8), value = 32 bits [o, o+32)
# but scan per-byte: window bytes = gb chain [pos10-8-8*k .. ). Use byte grid anchored at END:
# end-aligned byte b0 = pos10-8-8*(k+1)... simpler: absolute chain positions ending at pos10-8:
# float occupying chain [pos10-8-32 .. pos10-8) = end-aligned. Byte shifts: start at pos10-8-32-8*s.
def f32_at(p, be):
    w = gb(B + p, 32)
    if be:
        w = ((w & 0xFF) << 24) | ((w & 0xFF00) << 8) | ((w & 0xFF0000) >> 8) | ((w >> 24) & 0xFF)
    return struct.unpack("<f", struct.pack("<I", w))[0], w

# census: offset o (0..71) = float's START relative to (pos10-8), value = 32 bits [o, o+32)
# but scan per-byte: window bytes = gb chain [pos10-8-8*k .. ). Use byte grid anchored at END:
# end-aligned byte b0 = pos10-8-8*(k+1)... simpler: absolute chain positions ending at pos10-8:
# float occupying chain [pos10-8-32 .. pos10-8) = end-aligned. Byte shifts: start at pos10-8-32-8*s.
from collections import Counter
plaus_count = Counter()
samples = {}
for s in range(0, 80):   # byte-shift from end: float = [pos10-8-32-8s, pos10-8-8s)
    hits = 0
    firsts = []
    for r, rec in enumerate(recs):
        p_end = rec[10]          # interior pos of j10 leaf = value start; tag at -8
        p = p_end - 8 - 32 - 8*s
        for be in (True, False):
            v, w = f32_at(p, be)
            if plausible(v) and (90 <= ((w >> 23) & 0xFF if True else 0) <= 150 or v == 0.0):
                hits += 1
                if len(firsts) < 4:
                    firsts.append("r%d%s=%.4f(0x%08X)" % (r, "BE" if be else "LE", v, w))
                break
    plaus_count[s] = hits
    samples[s] = firsts

print("byte-shift-from-end census (float plausible in N/32 recs):")
for s in sorted(plaus_count, key=lambda k: -plaus_count[k])[:10]:
    print("  shift %2d: %2d  %s" % (s, plaus_count[s], " | ".join(samples[s])))

# END-ALIGNED detailed table (shift 0) both orders:
print("\nend-aligned 32-bit word (chain [pos10-40 .. pos10-8)) per rec:")
for r, rec in enumerate(recs):
    p = rec[10] - 8 - 32
    vle, w = f32_at(p, False)
    vbe, _ = f32_at(p, True)
    bw = " ".join("%02X" % gb(B + p + 8*i, 8) for i in range(4))
    print("rec%-2d bytes=%s  LE=%.6g BE=%.6g" % (r, bw, vle, vbe))

print("\nBYTES from pos10-80 (10 bytes, ending 8 before j10 tag):")
for r, rec in enumerate(recs):
    p0 = rec[10] - 80
    print("rec%-2d %s" % (r, " ".join("%02X" % gb(B + p0 + 8*i, 8) for i in range(10))))

# ---- FINAL PASS: three plausible IEEE f32 with CONSISTENT byte offsets from END ----
def f32be(p):
    w = gb(B + p, 32)
    w = ((w & 0xFF) << 24) | ((w & 0xFF00) << 8) | ((w & 0xFF0000) >> 8) | ((w >> 24) & 0xFF)
    v = struct.unpack("<f", struct.pack("<I", w))[0]
    return v if plausible(v) else None
def f32le(p):
    v, _ = f32_at(p, False)
    return v if plausible(v) else None

best = None
for s1 in range(0, 41):
    for s2 in range(s1 + 4, 42):
        for s3 in range(s2 + 4, 43):
            for fn in ((f32be, f32le), (f32le, f32be), (f32be, f32be), (f32le, f32le)):
                ok = 0
                vals = []
                for r, rec in enumerate(recs):
                    e = rec[10] - 8
                    x = fn[0](e - s1 - 32)
                    y = fn[0](e - s2 - 32)
                    z = fn[1](e - s3 - 32)
                    if x is not None and y is not None and z is not None:
                        ok += 1
                        if len(vals) < 3:
                            vals.append((x, y, z))
                if best is None or ok > best[0]:
                    best = (ok, s1, s2, s3, fn.__name__ if hasattr(fn, "__name__") else str(fn), vals)
print("\nbest consistent triple (from END): ok=%d/32 shifts=(%d,%d,%d) fns=%s" % best[:5])
print("  sample:", best[5])
