#!/usr/bin/env python -I
"""r137: AUTHORITATIVE j9 window dump with set-bit positions + f32 scan (raw and <<1-shifted).

Window = chain bits [B+pos9 .. B+pos10-8) (value bytes of leaf j9, tag byte excluded).
Prints per rec: width, set-bit list (window-relative), and any 32-bit sub-window that reads
as plausible f32 (|v| in [1e-3, 1e7] and finite) at every offset, both as-read and word<<1.
"""
import re, struct, os, sys
sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
LOG = os.path.join(ROOT, "ClientLogs", "x64dbg_TraceExecLogger_v81b_walk_ordinals.txt")
ARCH = os.path.join(HERE, "output", "p5_ch6_archive.bin")
FB = 3887          # chain bit 0 inside the archive file
B = 99867          # interior base, chain-relative
M32 = 0xFFFFFFFF

data = open(ARCH, "rb").read()
def gb(p, n):      # chain-relative bit p, n bits, LSB-first
    b = (FB + p) >> 3
    sh = (FB + p) & 7
    v = int.from_bytes(data[b:b+9], "little") >> sh
    return v & ((1 << n) - 1)

RX_LEAF = re.compile(r"V81B LEAF nm=(\d+) cmd=(-?\d+) nx=(-?\d+) fl=(-?\d+) pA=(-?\d+) pB=(-?\d+)")
HDRtot = 123841
pos = []
inside = False
for ln in open(LOG, encoding="utf-8", errors="replace"):
    if "V81B HDR" in ln:
        m = re.search(r"tot=(-?\d+)", ln)
        t = int(m.group(1)) & M32
        inside = (t == HDRtot)
        continue
    if not inside:
        continue
    m = RX_LEAF.search(ln)
    if m and (int(m.group(2)) & 0xFFFF) == 32:
        pA = int(m.group(5)) & M32
        if pA <= 123427:
            pos.append(pA)
assert len(pos) == 448, len(pos)

def f32(bits):
    v = struct.unpack("<f", struct.pack("<I", bits & 0xFFFFFFFF))[0]
    return v

for r in range(32):
    p9, p10 = pos[r*14+9], pos[r*14+10]
    w = (p10 - 8) - p9
    if r > 0 and pos[r*14+9] - pos[(r-1)*14+9] == 0:
        continue  # skip duplicate rows (pairs share bits anyway)
    bits = gb(B + p9, w)
    sets = [i for i in range(w) if (bits >> i) & 1]
    hits = []
    for off in range(0, w - 31):
        wd = (bits >> off) & 0xFFFFFFFF
        for shift in (0, 1):
            v = f32(wd << shift if shift else wd)
            if v == v and abs(v) < 1e7 and (abs(v) > 1e-3 or v == 0.0):
                # require the 32-bit field's implicit exponent bits nonzero to avoid denormal junk
                if (wd << shift if shift else wd) & 0x007FFFFF and (wd << shift if shift else wd) & 0x7F800000:
                    hits.append((off, shift, v))
    print("rec%-2d w=%-2d sets=%s" % (r, w, sets))
    for off, sh, v in hits[:6]:
        print("        f32@%-2d %s = %.4f" % (off, "<<" if sh else "raw", v))
