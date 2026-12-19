#!/usr/bin/env python -I
"""r137: j9/j13 float grammar, BYTE-REVERSED bit convention variant.

Insight: raw u64/u32 LE reads consume byte bits LSB-first, but UE TStructBits read a field
MSB-first WITHIN each byte (engine may byte-swap per byte for the bit-stream fields). So
reader2: bit_k(i) = byte_i bit (7 - (i%8))  == MSB-first stream.
Test on j9 region [B+pos9, B+pos10-8) AND j13 window (32b before trailer):
  F1 [pres][3x F]; F: [IsZero]1 -> 1b ; 0 -> [Sign][Exp6 MSB-first-in-field][tz raw4][Mant 23-tz]
  exp bias variants {96, 63, 127}; also no-pres.
Also try: field value bits MSB-first, byte order of stream forward.
"""
import os, re, struct, itertools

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
    v = int.from_bytes(data[b:b+10], "little") >> sh
    return v & ((1 << n) - 1)

# byte-reversed stream: stream bit k = physical bit of byte k>>3 at position 7-(k&7)
def gr(p, n):  # MSB-first-in-byte, forward bytes; within field read value MSB-first
    v = 0
    for i in range(n):
        byte = gb((p + i) & ~7, 8)
        v = (v << 1) | ((byte >> (7 - ((p + i) & 7))) & 1)
    return v

def gl(p, n):  # MSB-first-in-byte, LSB-first value (value bit i = stream bit i)
    v = 0
    for i in range(n):
        byte = gb((p + i) & ~7, 8)
        v |= ((byte >> (7 - ((p + i) & 7))) & 1) << i
    return v

RX = re.compile(r"V81B LEAF nm=(-?\d+) cmd=(-?\d+) nx=(-?\d+) fl=(-?\d+) pA=(-?\d+) pB=(-?\d+)")
pos = []
started = False
for ln in open(LOG, "r", encoding="utf-8", errors="replace"):
    if "V81B HDR" in ln:
        m = re.search(r"tot=(-?\d+)", ln)
        if not started:
            if m and int(m.group(1)) == 123841:
                started = True
            continue
        else:
            break
    if not started:
        continue
    m = RX.search(ln)
    if m:
        if int(m.group(2)) & 0xFFFF == 32:
            pA = int(m.group(5)) & M32
            if pA <= 123427:
                pos.append(pA)
recs = [pos[i*14:(i+1)*14] for i in range(32)]

def f32(sign, exp, mant):
    e = exp
    if not (0 <= e <= 255):
        return None
    v = struct.unpack("<f", struct.pack("<I", (sign << 31) | (e << 23) | mant))[0]
    return v if v == v and abs(v) < 5e6 else None

def parse(rd, p0, p1, pres, bias):
    p = p0
    if pres:
        if rd(p, 1) == 0:
            return None, p + 1
        p += 1
    out = []
    for k in range(3):
        if rd(p, 1) == 1:
            p += 1
            out.append(0.0)
            continue
        p += 1
        sign = rd(p, 1); p += 1
        exp = rd(p, 6); p += 6
        tz = rd(p, 4); p += 4
        if tz > 23:
            return None, p
        mant = rd(p, 23 - tz) if tz < 23 else 0
        p += 23 - tz
        v = f32(sign, exp - bias + 127, mant)
        if v is None:
            return None, p
        out.append(v)
    return out, p

for rname, rd in (("MSB-in-byte/valMSB", gr), ("MSB-in-byte/valLSB", gl)):
    for pres, bias in itertools.product((0, 1), (96, 63, 127)):
        okc = 0
        rows = []
        for k, r in enumerate(recs):
            p0, p1 = B + r[9], B + r[10] - 8
            vec, pend = parse(rd, p0, p1, pres, bias)
            good = pend == p1 and (vec is not None or True)
            if good and vec:
                okc += 1
            rows.append((k, vec, pend - p1))
        print("%s pres=%d bias=%-3d exact-width-and-valid %2d/32" % (rname, pres, bias, okc))
        if okc >= 24:
            for k, vec, sl in rows:
                print("   rec%-2d slack=%-3d %s" % (k, sl,
                      ["%.3f" % v for v in vec] if vec else None))

# j13 window check: 40b region [B+pos13, +40): try float at offset 0 under each reader
print("\nj13 first bytes per rec (32 bits, raw LE word) + bit windows:")
for k, r in enumerate(recs[:4]):
    p0 = B + r[13]
    print("  rec%-2d word=%08X  msbstream32=%08X" % (k, gb(p0, 32), gr(p0, 32)))
