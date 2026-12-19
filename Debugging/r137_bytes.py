#!/usr/bin/env python -I
"""r137 session-5b: THE CONTAINER = STOCK UE FASTARRAY DELTA FORM (bytes-fixed).

gbytes bug fixed (byte-at-position = data[(3887+p)//8], NOT the LSB-first bit-shifted
reader). With true bytes the picture snaps:
  header  = AE 8A 04 (packed counts/ints) + sparse bits -> ... + NumChanged=32 (0x20)
  element = [tag byte][value...][00 term][key16][00 80 02]
  j9 rec0 = 0xB2 = (88<<1)|0 -> SerializeInt count 88?? OR packed; then 3F 00 = 31,0.
SerializeIntPacked law (UE): while (b & 1) { v |= (b>>1) << shift; shift += 7; b = next }
with final byte contributing (b>>1) too?? TWO conventions tested:
  A) byte = [cont bit0 | 7 data bits]  (UE SerializeInt, LSB-first groups)
  B) byte = [data 7 | cont bit7]       (MSB groups)
Print true bytes of: header(162b), all 32 j9 regions, trailers, pre-B 16 bytes.
"""
import sys, os, re
from collections import Counter

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
LOG = os.path.join(ROOT, "ClientLogs", "x64dbg_TraceExecLogger_v81b_walk_ordinals.txt")
data = open(os.path.join(HERE, "output", "p5_ch6_archive.bin"), "rb").read()
B = 99867
def gb(p, n):  # LSB-first bit read (for values) - CORRECT as before
    b = (3887 + p) >> 3
    sh = (3887 + p) & 7
    w = int.from_bytes(data[b:b + 10], "little") >> sh
    return w & ((1 << n) - 1)
def gbytes(p, n):  # true bytes starting at the BYTE CONTAINING bit p
    b0 = (3887 + p) // 8
    return data[b0:b0 + n]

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
        if (cmd & 0xFFFF) == 32 and 0 <= (pA & 0xFFFFFFFF) <= 123427:
            pos.append(pA & 0xFFFFFFFF)
recs = [pos[i * 14:(i + 1) * 14] for i in range(32)]

def siA(bytes_, off):  # cont=bit0
    v = 0; sh = 0; i = off
    while True:
        b = bytes_[i]; i += 1
        v |= ((b >> 1) & 0x7F) << sh
        sh += 7
        if not (b & 1):
            break
        if i - off > 9:
            return None, None
    return v, i
def siB(bytes_, off):  # cont=bit7
    v = 0; sh = 0; i = off
    while True:
        b = bytes_[i]; i += 1
        v |= (b & 0x7F) << sh
        sh += 7
        if not (b & 0x80):
            break
        if i - off > 9:
            return None, None
    return v, i

print("== pre-B 24 bytes + header 40 bytes (true) ==")
print("pre-B:", gbytes(B - 192, 24).hex(" "))
print("hdr  :", gbytes(B, 40).hex(" "))
print("hdr bit-exact first 162 bits as LSB bytes:", bytes(gb(B + 8 * i, 8) for i in range(21)).hex(" "))

print("\n== header SerializeInt walk (convention A) from B ==")
hb = gbytes(B, 40)
p = 0
for i in range(6):
    v, q = siA(hb, p)
    print("  A@byte%-2d -> %s (%d bytes)" % (p, v, (q - p) if q else -1))
    if v is None or q is None:
        break
    p = q
p = 0
print("== header SerializeInt walk (convention B) from B ==")
for i in range(6):
    v, q = siB(hb, p)
    print("  B@byte%-2d -> %s (%d bytes)" % (p, v, (q - p) if q else -1))
    if v is None or q is None:
        break
    p = q

print("\n== j9 true bytes (window = [B+pos9, B+pos10-8)) ==")
for k in range(0, 32, 3):
    r = recs[k]
    w = r[10] - 8 - r[9]
    bb = gbytes(B + r[9], w)  # byte-aligned start may clip; note bit phase:
    phase = (3887 + B + r[9]) % 8
    print("rec%-2d w=%-3d ph=%d %s" % (k, w, phase, bb.hex(" ")))

print("\n== j9 SerializeInt-A parse (bit-exact via gb per 8): ==")
def bits_to_bytes(p, n):
    return bytes(gb(p + 8 * i, 8) for i in range(n))
for k in range(0, 32, 5):
    r = recs[k]
    w = r[10] - 8 - r[9]
    bb = bits_to_bytes(B + r[9], w)
    seqA = []
    p = 0
    while p < len(bb):
        v, q = siA(bb, p)
        if v is None:
            seqA.append("X"); break
        seqA.append(v); p = q
    print("rec%-2d A: %s" % (k, seqA))

print("\n== trailer true bytes (j13 val end .. next tag) for recs 0..4 ==")
for k in range(0, 5):
    r = recs[k]
    tstart = B + r[13] + 32
    bb = bits_to_bytes(tstart, 16)
    print("rec%-2d %s" % (k, bb.hex(" ")))
