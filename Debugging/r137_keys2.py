#!/usr/bin/env python -I
"""r137 keys2: exact byte framing of the per-element trailer + key semantics.

From r137_keys diff-map: after j13's 32b value comes 8-byte groups; byte1 (window b40..47)
carries the key LSBs; constants live in byte4=0x08, byte5=0x06, byte6=0x65 (rec6..30).
Print raw bytes of [j13+32 .. next tag] per rec; decode key as siB from various offsets;
test key == fast-array element KEY / index-delta; test header bytes AE 8A 04 as siB-chain.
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
p13s = [B + pos[k * 14 + 13] for k in range(32)]

# raw 49 bits (j13 end .. next tag) as 7 bytes when 8-aligned
print("trailer bytes [j13+32 .. +80]:")
for k in range(32):
    p = p13s[k] + 32
    print("  rec%-2d %s" % (k, " ".join("%02X" % gb(p + 8 * i, 8) for i in range(7))))

# siB chains inside the trailer (offset rel j13 end)
print("\nsiB chains from j13end+0..8:")
def si_b(p, maxg=6):
    v = 0; sh = 0; n = 0
    for _ in range(maxg):
        g = gb(p + n, 8); n += 8
        v |= (g & 0x7F) << sh; sh += 7
        if not (g & 0x80):
            return v, n
    return v, n
for off in (0, 8, 16, 24, 32, 40):
    vals = [si_b(p13s[k] + 32 + off) for k in range(32)]
    print("  off%-3d %s" % (off, [ (v,n) for v,n in vals[:8] ]))

# keys as 31-bit masked ints, pair/index analysis
keys = []
for k in range(32):
    v = gb(p13s[k] + 40, 33)
    keys.append(v & 0x7FFFFFFF if v & 0x80000000 else v)
print("\nkey raw (b40,33):", [hex(x) for x in keys[:8]], "...")
kk = [x & ~0x80000000 for x in keys]
print("low-31:", kk[:8], "...", kk[-8:])
print("diffs:", [kk[i+1] - kk[i] for i in range(31)])
print("flag31 set:", [(x >> 31) & 1 for x in keys[:32]])

# header siB chains
print("\nheader siB chains (from B):")
for off in (0, 1, 8, 16, 24, 32):
    vals = []
    p = B + off
    for _ in range(8):
        v, n = si_b(p)
        vals.append((v, n))
        p += n
    print("  off%-2d %s" % (off, vals))
