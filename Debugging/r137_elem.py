#!/usr/bin/env python -I
"""r137 (2): element anatomy dump for the ch6 ReplicatedGlobalQuestCache interior.

LAW (validated 448/448 this session):
  interior base B = 99,867 chain-relative (chain = p5_ch6_archive.bin bit 3887);
  interior-relative leaf pos P -> absolute chain bit B+P (value start).
  Every value is framed by an 8-bit tag at B+P-8: [0x80 flag | ordinal 1..14].
  j0-j7  ParentInstanceGuid(4xu32) + InstanceGuid(4xu32)  raw 32, tag flag varies
  j8     int64   raw 64   (RecordId?)          j9  VARIABLE 47/68/71/74, flag ALWAYS set
  j10    int32   raw 32   (count)              j11 int64 raw 64 (ActivationStartTime?)
  j12    int64   raw 64   (QuestLocationId?)   j13 f32 raw 32 (MapMarkerSize?)
  constant 41-bit gap between elements (after j13 value, before next j0 tag).
  Container header = 162 bits [B .. B+162) before the first element tag.
"""
import os, re, struct

M32 = 0xFFFFFFFF
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
LOG = os.path.join(ROOT, "ClientLogs", "x64dbg_TraceExecLogger_v81b_walk_ordinals.txt")
data = open(os.path.join(HERE, "output", "p5_ch6_archive.bin"), "rb").read()
CH = 3887

def gb(p, n):
    bitpos = CH + p
    b = bitpos >> 3
    sh = bitpos & 7
    return (int.from_bytes(data[b:b + 9], "little") >> sh) & ((1 << n) - 1)

RXl = re.compile(r"V81B LEAF nm=(-?\d+) cmd=(-?\d+) nx=(-?\d+) fl=(-?\d+) pA=(-?\d+) pB=(-?\d+)")
leaves = []
started = False
for ln in open(LOG, encoding="utf-8", errors="replace"):
    if not started:
        if "V81B HDR" in ln and "tot=123841" in ln:
            started = True
        continue
    if "V81B HDR" in ln:
        break
    m = RXl.search(ln)
    if m and int(m.group(2)) & 0xFFFF == 32:
        pA = int(m.group(5)) & M32
        pB = int(m.group(6)) & M32
        pos = pA if pA <= 123427 else (pB if pB <= 123427 else None)
        if pos is not None:
            leaves.append((pos, int(m.group(4)) & 0xFF))
assert len(leaves) == 448, len(leaves)
B = 99867

print("== header SIP walk (LSB-cont chain SIP) from B ==")
p = 0
for k in range(6):
    v = 0
    sh = 0
    while True:
        grp = gb(B + p + sh, 8)
        v |= ((grp >> 1) & 0x7F) << sh
        if (grp & 1) == 0:
            break
        sh += 8
    print(" SIP@+%d (+%dbits) = %d" % (p, sh + 8, v))
    p += sh + 8
print(" (first element tag at +162)")

print("\n== element 0 annotated ==")
names = ["P0", "P1", "P2", "P3", "I0", "I1", "I2", "I3", "RecId", "Marker", "cnt", "StartT", "LocId", "MapSz"]
for j in range(14):
    pos = leaves[j][0]
    tag = gb(B + pos - 8, 8)
    if j == 9:
        w = leaves[10][0] - pos - 8
        mb = "".join(str(gb(B + pos + k, 1)) for k in range(w))
        print(" j9  Marker  tag=%02X w=%d bits=%s" % (tag, w, mb))
        continue
    w = 64 if j in (8, 11, 12) else 32
    v = gb(B + pos, w)
    extra = ""
    if j == 11:
        extra = "  f64=%.6f" % struct.unpack("<d", struct.pack("<Q", v))[0]
    if j == 13:
        extra = "  f32=%.6f" % struct.unpack("<f", struct.pack("<I", v))[0]
    print(" j%-2d %-7s tag=%02X val=0x%016X%s" % (j, names[j], tag, v, extra))
p = leaves[13][0] + 32
g = "".join(str(gb(B + p + k, 1)) for k in range(41))
print(" gap41 bits:", g)
# gap as bit-packed guesses
print(" gap41 LSB-first bytes:", ["%02X" % gb(B + p + k, 8) for k in range(0, 40, 8)], "+1b", gb(B + p + 40, 1))

print("\n== 64-bit fields census (first 8 recs) ==")
for r in range(8):
    i = r * 14
    rec = gb(B + leaves[i + 8][0], 64)
    st = gb(B + leaves[i + 11][0], 64)
    loc = gb(B + leaves[i + 12][0], 64)
    print(" rec%2d RecId=0x%016X StartT=0x%016X(%.4f) Loc=0x%016X" %
          (r, rec, st, struct.unpack("<d", struct.pack("<Q", st))[0], loc))

print("\n== marker j9 all 32: class + bits ==")
from collections import Counter
cnt9 = Counter()
for r in range(32):
    i = r * 14
    pos = leaves[i + 9][0]
    w = leaves[i + 10][0] - pos - 8
    mb = "".join(str(gb(B + pos + k, 1)) for k in range(w))
    cnt9[(w, mb)] += 1
for (w, mb), k in cnt9.most_common():
    print(" w=%d x%-2d %s" % (w, k, mb))

print("\n== tail after rec31 j13 (to interior end 23561) ==")
i = 31 * 14 + 13
p = leaves[i][0] + 32
rem = 23561 - p
print(" remaining:", rem)
tt = "".join(str(gb(B + p + k, 1)) for k in range(min(rem, 96)))
print(" bits:", tt)
