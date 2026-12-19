#!/usr/bin/env python -I
"""r137 probe: (1) bytes before interior base B (how the container is addressed after the
gap); (2) gap tail structure; (3) j9 float grammar brute force over engine-plausible forms.

j9 = TOptional<FVector_NetQuantize>: presence bit then 3 floats. Candidate float grammars:
  G1: [sign 1][exp 8 raw][tz siB][mant (23-tz) bits MSB-first]
  G2: [sign 1][exp 8 raw][tz 5 raw][mant (23-tz) LSB-first]
  G3: UE5 NetSerializeFloat real: [bIsZero 1 | [sign][exp siB 9b][tz... ]] etc.
Search small space; demand: all 3 floats decode with |X|,|Y| <= 1e7, Z in [-1e5,1e5],
exact consumption of the window for ALL 32 records (or per-record class-consistent).
"""
import os, re, sys, struct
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

print("=== (1) bytes around interior start B (chain 99827..99900) ===")
print("bits 99811..99867:", "".join(str(gb(p, 1)) for p in range(99811, 99867)))
print("bytes 99819..99867:", " ".join("%02X" % gb(99819 + 8 * i, 8) for i in range(6)))
# byte-aligned view of absolute chain: chain bit 99819..
for p in range(99843, 99868):
    pass
print("bits 99859..99867 (8b before header):", "".join(str(gb(p, 1)) for p in range(99859, 99867)))
# header 162 bits again with siA chain from B
def si_b(p, maxg=12):
    out = []
    for _ in range(maxg):
        v = 0; sh = 0; n = 0
        while True:
            g = gb(p + n, 8); n += 8
            v |= (g & 0x7F) << sh; sh += 7
            if not (g & 0x80):
                break
        out.append((v, n))
        p += n
    return out
print("siB from B:", si_b(B))
print("siB from B-8:", si_b(B - 8))
print("siA from B-8:", [(lambda: None)] )
def si_a(p, maxg=12):
    out = []
    for _ in range(maxg):
        v = 0; sh = 0; n = 0
        while True:
            g = gb(p + n, 8); n += 8
            v |= (g & 0x7F) << sh; sh += 7
            if not (g & 1):
                break
        out.append((v, n))
        p += n
    return out
print("siA from B-8:", si_a(B - 8))

print("\n=== (3) j9 float grammar search ===")
j9w = {}
recs = []
for k in range(32):
    p9 = B + pos[k * 14 + 9]
    w = pos[k * 14 + 10] - 8 - pos[k * 14 + 9]
    recs.append((p9, w))
print("widths:", dict(Counter(w for _, w in recs)))

def parse_float_g(p, exp_raw, exp_bits, tz_form, mant_msb):
    """returns (value, bits) or None; grammar: sign1 [exp][tz][mant 23-tz MSB|LSB]"""
    n = 0
    sign = gb(p, 1); n += 1
    if exp_raw:
        e = gb(p + n, exp_bits); n += exp_bits
    else:
        # siB-style small
        v = 0; sh = 0
        while True:
            g = gb(p + n, 8); n += 8
            v |= (g & 0x7F) << sh; sh += 7
            if not (g & 0x80):
                break
        e = v
    if tz_form == "si":
        v = 0; sh = 0
        while True:
            g = gb(p + n, 8); n += 8
            v |= (g & 0x7F) << sh; sh += 7
            if not (g & 0x80):
                break
        tz = v
    elif tz_form == "5b":
        tz = gb(p + n, 5); n += 5
    else:
        tz = 0
    if tz > 23:
        return None
    mb = 23 - tz
    if mant_msb:
        m = 0
        for i in range(mb):
            m = (m << 1) | gb(p + n + i, 1)
        n += mb
    else:
        m = gb(p + n, mb); n += mb
    val = (1.0 + m / float(1 << 23)) * (2.0 ** (e - 127))
    if sign:
        val = -val
    return val, n

best = None
for exp_raw in (True, False):
    for exp_bits in ((6, 8) if exp_raw else (8,)):
        for tz_form in ("si", "5b", "none"):
            for mant_msb in (True, False):
                ok = 0
                tot_used = []
                for p9, w in recs:
                    # presence first
                    pres = gb(p9, 1)
                    if not pres:
                        continue  # skip absent recs for now
                    p = p9 + 1
                    used = 1
                    vals = []
                    good = True
                    for _ in range(3):
                        r = parse_float_g(p, exp_raw, exp_bits, tz_form, mant_msb)
                        if r is None:
                            good = False
                            break
                        v, nb = r
                        vals.append(v)
                        p += nb
                        used += nb
                    if good:
                        tot_used.append((used, w, vals))
                        if used == w:
                            ok += 1
                print("  G exp_raw=%s bits=%s tz=%s msb=%s : exact %d/%d" % (exp_raw, exp_bits, tz_form, mant_msb, ok, len(tot_used)))
                if ok and best is None:
                    best = (exp_raw, exp_bits, tz_form, mant_msb, tot_used[:6])
print("best:", best)
# absent-rec check: which recs have pres bit 0
absent = [k for k, (p9, w) in enumerate(recs) if gb(p9, 1) == 0]
print("recs with first-bit-0 (absent?):", absent, "widths:", [recs[k][1] for k in absent])
