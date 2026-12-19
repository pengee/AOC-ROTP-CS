#!/usr/bin/env python -I
"""r137: j9 UNSHIFT test. LAW CONTEXT: interior scalars carry (truebits >> 1) on the wire
(proven j8/j11/j12/j13 - j13 word<<1 = EXACTLY 20000.0f). The w47 end-region bits sit exactly
where f32 bits[31..8] would be after wire<<1 (sign@39, exp@38..31, mant hi @30..23) - so j9 may
be the same right-shift, of a BIG-ENDIAN (MSB-first) bitstream: X|Y|Z f32s MSB-first = 96 bits
(+pres). Test per rec: T = gb(win, w) << 1 (+ candidate dropped high bit 0 only), then read
component i (32 bits) as MSB-first-from-top variants:
  V1: anchored at bit-length (top): bits [L-32-i*32 .. ) descending   (L = w+1)
  V2: anchored at absolute bit 104 (if writer emitted fixed 96+pres): bit104-32i
  V3: LSB-first IEEE at offsets (control).
Prints all candidate triples; success = same offset scheme, all 32 recs finite & plausible.
"""
import re, struct, os, sys
sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
LOG = os.path.join(ROOT, "ClientLogs", "x64dbg_TraceExecLogger_v81b_walk_ordinals.txt")
ARCH = os.path.join(HERE, "output", "p5_ch6_archive.bin")
FB = 3887
B = 99867
M32 = 0xFFFFFFFF
data = open(ARCH, "rb").read()

def gb(p, n):
    b = (FB + p) >> 3
    sh = (FB + p) & 7
    v = int.from_bytes(data[b:b+16], "little") >> sh
    return v & ((1 << n) - 1)

RX_LEAF = re.compile(r"V81B LEAF nm=(\d+) cmd=(-?\d+) nx=(-?\d+) fl=(-?\d+) pA=(-?\d+) pB=(-?\d+)")
pos = []
inside = False
for ln in open(LOG, encoding="utf-8", errors="replace"):
    if "V81B HDR" in ln:
        m = re.search(r"tot=(-?\d+)", ln)
        inside = (int(m.group(1)) & M32) == 123841
        continue
    if not inside:
        continue
    m = RX_LEAF.search(ln)
    if m and (int(m.group(2)) & 0xFFFF) == 32:
        pA = int(m.group(5)) & M32
        if pA <= 123427:
            pos.append(pA)
assert len(pos) == 448, len(pos)
recs = [pos[i*14:(i+1)*14] for i in range(32)]

def f32le(bits):
    return struct.unpack("<f", struct.pack("<I", bits & 0xFFFFFFFF))[0]
def f32be(bits):
    return struct.unpack("<f", struct.pack(">I", bits & 0xFFFFFFFF))[0]

def plausible(v):
    return v == v and abs(v) < 1e7 and v not in (0.0,)

print("per-rec unshifted window (hex, MSB-first display) + trailing bits of next tag:")
for r, rec in enumerate(recs):
    p9, p10 = rec[9], rec[10]
    w = (p10 - 8) - p9
    win = gb(B + p9, w)
    T = win << 1                      # 0 filled at bit0
    tag10 = gb(B + p10 - 8, 8)        # next tag byte (its bits may carry the trimmed HIGH bits)
    L = w + 1
    # variant streams: T alone, T|1 (low bit), and T extended by tag10 high bits at TOP:
    cands = {}
    cands["T"] = (T, L)
    cands["T|t10lo"] = (T | (tag10 & 1), L)          # low bit from tag low bit (nonsense, control)
    # TOP extension: writer trimmed k high bits of the MSB-first stream; the trimmed bits are
    # NOT on the wire at all -> try assuming dropped high bits = 0 (that is just T).
    for name, (S, bl) in list(cands.items()):
        # MSB-first triple anchored at TOP: comp_i = bits [bl-32*(i+1) .. bl-32*i) of S
        trip_top = [ ((S >> (bl - 32*(i+1))) & 0xFFFFFFFF) if bl - 32*(i+1) >= 0 else 0xFFFFFFFF for i in range(3) ]
        # LSB-first triple anchored at BOTTOM: comp_i = bits [32i .. 32i+32)
        trip_bot = [ (S >> (32*i)) & 0xFFFFFFFF for i in range(3) ]
        # reversed-BE triple from top of a 96-bit view (if pres nibble eats w-96 bits...)
        trip_96 = [ (S >> (96 - 32*(i+1))) & 0xFFFFFFFF for i in range(3) ] if bl >= 96 else None
        cands[name+"_le"] = trip_bot
        cands[name+"_be"] = trip_top
        if trip_96: cands[name+"_96be"] = trip_96
    def show(label, words, f):
        vs = [f(x) for x in words]
        if all(abs(v) < 1e7 for v in vs):
            print("  rec%-2d %-10s %s" % (r, label, ["%.3f" % v for v in vs]))
    for name in ("T", "T|t10lo"):
        show(name+"_top_be", cands[name+"_be"], f32be)
        show(name+"_bot_le", cands[name+"_le"], f32le)
        if name+"_96be" in cands: show(name+"_96be", cands[name+"_96be"], f32be)
    if r >= 8: 
        pass
print("done")
