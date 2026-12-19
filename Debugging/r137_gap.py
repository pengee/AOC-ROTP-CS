#!/usr/bin/env python -I
"""r137 gap anatomy: what occupies chain [7324..99867) before the quest interior?

Model under test: the root walk terminated at 7324 (CNTB c=0 idx=278), so the gap =
NON-walker content. If instead it is tagged-walk data (segments continued but bp-filtered
by tot), we expect 8-bit ordinal tags + small SIP counts + occasional raw values.

Reads: (a) terminal context bits [7200..7400); (b) gap head/tail 512 bytes as SIP streams
(LSB-first, cont=bit0): print the decoded SIP sequence — a walk change-list = ascending-
ish small ordinals terminated by 0; (c) the 16 bits before B (root tag of the container);
(d) whole-gap SIP-stream WALK simulation from 7324: parse [tag8][?]... - too speculative;
instead count SIP=0 terminators per 512-bit bucket (walk regions have regular 0s).
"""
import sys, os

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
data = open(os.path.join(HERE, "output", "p5_ch6_archive.bin"), "rb").read()
def gb(p, n):
    b = (3887 + p) >> 3
    sh = (3887 + p) & 7
    w = int.from_bytes(data[b:b + 10], "little") >> sh
    return w & ((1 << n) - 1)
def sip(p, maxb=64):
    v = 0; sh = 0
    while sh < maxb:
        grp = gb(p + sh, 8)
        v |= (grp & 0x7F) << sh if False else ((grp >> 1) & 0x7F) << sh  # r99b law: data=bits7..1, cont=bit0? VERIFY both
        if (grp & 1) == 0:
            return v, sh + 8
        sh += 8
    return None, sh
def sipB(p, maxb=64):
    v = 0; sh = 0
    while sh < maxb:
        grp = gb(p + sh, 8)
        v |= (grp & 0x7F) << sh
        if (grp & 0x80) == 0:
            return v, sh + 8
        sh += 8
    return None, sh

print("== terminal context [7260..7400) as bit string ==")
print("".join(str(gb(p, 1)) for p in range(7260, 7400)))
print("\n== gap head: SIP(A: cont=bit0, data=>>1) stream from 7324, 24 values ==")
p = 7324
for i in range(24):
    v, q = sip(p)
    print("  @%-6d -> %s (%d bits)" % (p, v, q - p))
    if v is None or q == p:
        break
    p = q
print("\n== gap head: SIP(B: cont=bit7-ish, data=&0x7F) from 7324, 24 values ==")
p = 7324
for i in range(24):
    v, q = sipB(p)
    print("  @%-6d -> %s (%d bits)" % (p, v, q - p))
    if v is None or q == p:
        break
    p = q
print("\n== 64 bytes @7324 hex ==")
print(" ".join("%02X" % gb(7324 + 8 * i, 8) for i in range(64)))
print("\n== 64 bytes @99700 hex (pre-container) ==")
print(" ".join("%02X" % gb(99700 + 8 * i, 8) for i in range(24)))
print("bits [99800..99884):", "".join(str(gb(p, 1)) for p in range(99800, 99884)))
print("\n== gap tail: 64 bytes @99300 ==")
print(" ".join("%02X" % gb(99300 + 8 * i, 8) for i in range(64)))
print("\n== zero-SIP density per 4096b bucket [7324..99867): (zerosA, zerosB, len) ==")
out = []
for lo in range(7324, 99867, 4096):
    za = zb = 0
    p = lo
    for _ in range(200):
        v, q = sip(p)
        if v is None or q > lo + 4096:
            break
        if v == 0:
            za += 1
        p = q
    p = lo
    for _ in range(200):
        v, q = sipB(p)
        if v is None or q > lo + 4096:
            break
        if v == 0:
            zb += 1
        p = q
    out.append((lo, za, zb))
print(out)
