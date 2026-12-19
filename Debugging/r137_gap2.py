#!/usr/bin/env python -I
"""r137 session-5 CRITICAL FINDINGS: (1) the 92K gap = packed u32 TABLE; (2) j9 = byte-grid.

Gap tail bytes decode as [u8 tag][u32 LE] 5-byte records: 0B 27000000 | 0E 00000000 |
05 1B000000 | 00 E0449C40(=4.932f) | 57 45020000 ... and @99300: 3F000000|08000000|
74070000|00000900|00003308|... — 4-byte-stride u32s ending exactly at B=99867.
j9 rec0 '10110010'+zeros+'0101111100' = bytes 0x26,0x00..,0x7E,0x00 = quantized-coord form.
"""
import sys, os, re, struct
from collections import Counter

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
LOG = os.path.join(ROOT, "ClientLogs", "x64dbg_TraceExecLogger_v81b_walk_ordinals.txt")
data = open(os.path.join(HERE, "output", "p5_ch6_archive.bin"), "rb").read()
def gb(p, n):
    b = (3887 + p) >> 3
    sh = (3887 + p) & 7
    w = int.from_bytes(data[b:b + 10], "little") >> sh
    return w & ((1 << n) - 1)
def gbytes(p, n):
    return bytes(gb(p + 8 * i, 8) for i in range(n))

# ---------- 1. gap table scan ----------
B = 99867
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
        if (cmd & 0xFFFF) == 32 and 0 <= (pA & M32 if (M32 := 0xFFFFFFFF) else 0) <= 123427:
            pos.append(pA & 0xFFFFFFFF)
recs = [pos[i * 14:(i + 1) * 14] for i in range(32)]

print("== A. 4-byte-stride u32 walk BACKWARD from B-4 (gap = LE u32 array?) ==")
vals = []
p = B
for i in range(40):
    v = gb(p - 4, 32)
    vals.append(v)
    p -= 4
print("backward from B:", vals[:20])
print("...", vals[20:])
# tag|u32 pairs: check the 5-byte model: tag byte at T, u32 at T+1
print("\n== B. [u8 tag][u32] 5-byte walk BACKWARD from B-1 ==")
seq = []
p = B - 1
for i in range(30):
    t = gb(p, 8)
    v = gb(p + 8, 32)
    seq.append((t, hex(v)))
    p -= 5
print(seq[:15])
print(seq[15:])

# ---------- 2. j9 byte-grid decode ----------
print("\n== C. j9 as byte grid: value bytes from window start (47/68/71/74) ==")
def j9bytes(r):
    w = r[10] - 8 - r[9]
    return gbytes(B + r[9], w), w
for k in (0, 6, 9, 30):
    bb, w = j9bytes(recs[k])
    print("rec%-2d w=%-3d %s" % (k, w, bb.hex(" ")))

# hypothesis H1: [b0=flags][3 x i16 LE scaled]  (47b window = 5.875B)
print("\n== D. j9 field candidates: i16/u16 LE at byte offsets, scale guesses ==")
for k in (0, 6, 9, 30):
    bb, w = j9bytes(recs[k])
    n = len(bb)
    i16s = [struct.unpack_from("<h", bb + b"\0\0", o)[0] for o in range(0, n - 1)]
    print("rec%-2d i16@0..: %s" % (k, i16s[:6]))

# exhaustive byte-offset x type x scale plausibility over ALL recs
print("\n== E. search: which fixed byte offsets hold 3 coords (i16 /8? /16? /100?) ==")
def plaus(v):
    return v == v and -200000.0 <= v <= 200000.0
for start in range(0, 4):
    for dtype in ("<h", "<i", "<f"):
        for scale in (1, 8, 16, 100, 1000, 128):
            ok = True
            sample = None
            for r in recs:
                bb, w = j9bytes(r)
                buf = bb + b"\0" * 8
                try:
                    vs = [struct.unpack_from(dtype, buf, start + 2 * i)[0] / scale if dtype != "<f"
                          else struct.unpack_from(dtype, buf, start + 4 * i)[0]
                          for i in range(3)]
                except struct.error:
                    ok = False
                    break
                if dtype == "<f" and any(abs(v) > 2e5 or v != v for v in vs):
                    ok = False
                    break
                if dtype != "<f" and any(abs(v) > 2e5 for v in vs):
                    ok = False
                    break
                if sample is None:
                    sample = vs
            if ok:
                print("  CANDIDATE start=%d %s scale=%d  rec0=%s" % (start, dtype, scale, sample))
print("done")
