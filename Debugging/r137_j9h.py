#!/usr/bin/env python -I
"""r137 j9h: 40-bit (5-byte) window parse — the w47/w68/w71/w74 windows are 5-byte-aligned
at the HIGH end (tails 15/4/7/10 = 7+8k). Slice the 40 bits ending at next-tag-start-8 as
5x [15b value][cont=bit15] groups; also try fixed 3-field splits (Z,Y,X). Cross-check vs
trailer law (key<<8|state) found in j9g.
"""
import re, os

M32 = 0xFFFFFFFF
B = 99867
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
data = open(os.path.join(HERE, "output", "p5_ch6_archive.bin"), "rb").read()
LOG = os.path.join(ROOT, "ClientLogs", "x64dbg_TraceExecLogger_v81b_walk_ordinals.txt")

def gb(p, n):
    b = (3887 + p) >> 3
    sh = (3887 + p) & 7
    v = int.from_bytes(data[b:b + 16], "little")
    return (v >> sh) & ((1 << n) - 1)

leaves, started = [], False
rx = re.compile(r"V81B LEAF nm=(-?\d+) cmd=(-?\d+) nx=(-?\d+) fl=(-?\d+) pA=(-?\d+) pB=(-?\d+)")
for ln in open(LOG, "r", encoding="utf-8", errors="replace"):
    if not started:
        m2 = re.search(r"V81B HDR ar=(\w+) pos=(-?\d+) tot=(-?\d+)", ln)
        if m2 and int(m2.group(3)) == 123841:
            started = True
        continue
    if "V81B HDR" in ln:
        break
    m = rx.search(ln)
    if m:
        cmd, pA = int(m.group(2)), int(m.group(5))
        if (cmd & 0xFFFF) == 32 and (pA & M32) <= 123427:
            leaves.append(pA & M32)
recs = [leaves[i*14:(i+1)*14] for i in range(32)]

print("=== j9 40-bit window [B+pos10-48 .. B+pos10-8): 5x15b groups ===")
for r in range(32):
    s = B + recs[r][10] - 48   # 40 bits + 8 tag = 48 before j10 pos
    gs = [gb(s + 16 + 15*k, 15) for k in range(3)]  # placeholder, computed below properly
    vals, cont = [], []
    acc, sh = 0, 0
    for k in range(3):
        g = gb(s + 8 + 16*k, 16)  # u16 groups LE over the 40+8 window
        cont.append((g >> 15) & 1)
        acc |= (g & 0x7FFF) << sh
        sh += 15
    # 40 bits = 2.5 u16 groups; do exact bit slicing instead:
    bits = gb(s, 40)
    # groups of [15b][1b cont] over 48 bits incl tag byte? just show raw:
    print("rec%-2d raw40=%010X  tag@=%02X  b[0:16]=%04X b[16:32]=%04X b[32:40]=%02X" %
          (r, bits, gb(s + 40, 8), gb(s, 16), gb(s + 16, 16), gb(s + 32, 8)))

print("\n=== hypothesis: [8b tag][5x u8-ish]... print 6 bytes from j9 tag pos ===")
for r in range(32):
    s = B + recs[r][9] - 8
    print("rec%-2d %s" % (r, " ".join("%02X" % gb(s + 8*i, 8) for i in range(10))))
