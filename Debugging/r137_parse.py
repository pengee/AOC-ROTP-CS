#!/usr/bin/env python -I
"""r137 STRICT parser: validate the FGlobalNarrativeInstance element law against the capture.

LAW (@b3/@b4 + SDK): interior base B=99867 chain-relative in Debugging/output/p5_ch6_archive.bin
(file bit 3887 = chain bit 0). Element = tagged struct walk, 14 leaves:
  j0-3 ParentInstanceGuid (4xu32)  j4-7 InstanceGuid (4xu32)
  j8 RecordId i64                  j9-11 TOptional<FVector_NetQuantize> GeneralQuestMarker
                                     (presence 1b + 3x SerializeFloat, all 4 leaves = the optional)
  j12 ActiveParticipantsCount i32  j13 ActivationStartTime double?? -- census decides:
     leaf ORDER follows SDK order, so strictly: j12=ActiveParticipantsCount(i32), then
     ActivationStartTime(double), QuestLocationId(i64), MapMarkerSize(float) = j13..j16?!
  => 14 leaves only: 8 guid + RecordId + 3 marker + count + ... = exactly 14 IF marker is
     2 leaves, or count/start/location/size collapse. This script MEASURES the truth table.

SerializeFloat (UE NetSerialization Core, float):
  bit bIsBitZero(1) -> 0.0 | else sign(1), exp(6), then MANT23(23 bits, LSB-first) with
  trailing bits trimmed by SerializeInt(numberOfTrailingZeros, 24)? Engine:
  writer: if (Value==0) SerializeBits(0,1) else { SerializeBits(1,1); SerializeBits(sign,1);
  SerializeInt(UnbiasedExponent+127? ...) } -- engine detail (FNetSerializationMemoryManager
  / FArchiveState SerializeFloat impl):
    Ar << bIsZero (1 bit)
    if !zero: Ar << Sign(1); Ar.SerializeInt?(Exponent, 255)  -- 8-bit SerializeInt form
              Ar.SerializeInt(TrailingZeros? ...) ; mantissa high bits raw
  Here we try BOTH readings; print raw bits per field to classify.
SerializeInt(Value, MaxValue): groups of 8: [1 continuation | 7 data] LSB-first value chunks.
"""
import os, re, sys
from collections import Counter

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
LOG = os.path.join(os.path.dirname(HERE), "ClientLogs", "x64dbg_TraceExecLogger_v81b_walk_ordinals.txt")
ARCH = os.path.join(HERE, "output", "p5_ch6_archive.bin")
DATA = open(ARCH, "rb").read()
C0 = 3887  # chain bit 0 in file
M32 = 0xFFFFFFFF
B = 99867

def gb(p, n):  # chain bit p, n<=64 LSB-first
    fb = (C0 + p) >> 3
    sh = (C0 + p) & 7
    v = int.from_bytes(DATA[fb:fb + 16], "little") >> sh
    return v & ((1 << n) - 1)

# --- leaves (same extraction as r137_elem.py) ---
RX_LEAF = re.compile(r"V81B LEAF nm=(-?\d+) cmd=(-?\d+) nx=(-?\d+) fl=(-?\d+) pA=(-?\d+) pB=(-?\d+)")
RX_HDR = re.compile(r"V81B HDR ar=(\w+) pos=(-?\d+) tot=(-?\d+)")
leaves = []
started = False
for ln in open(LOG, "r", encoding="utf-8", errors="replace"):
    if "V81B HDR" in ln:
        m = RX_HDR.search(ln)
        if m and int(m.group(3)) == 123841:
            started = True
        elif started and m and int(m.group(3)) != 123841:
            break
        continue
    if not started:
        continue
    m = RX_LEAF.search(ln)
    if m:
        cmd = int(m.group(2)) & 0xFFFF
        pA = int(m.group(5)) & M32
        fl = int(m.group(4)) & 0xFF
        if cmd == 32 and pA <= 123427:
            leaves.append((pA, fl))
print("leaves:", len(leaves))
assert len(leaves) == 448, "need 448"

# --- per-transition delta census (within records: j -> j+1), plus record boundaries ---
deltas = {}
for k in range(32):
    for j in range(13):
        i = k * 14 + j
        d = leaves[i + 1][0] - leaves[i][0]
        deltas.setdefault(j, []).append(d)
for j in range(13):
    print("j%2d->%2d : %s" % (j, j + 1, dict(Counter(deltas[j]))))
bnd = [leaves[(k + 1) * 14][0] - leaves[k * 14 + 13][0] for k in range(31)]
print("j13->next j0 : %s" % dict(Counter(bnd)))

# --- SerializeInt reader (engine: bit0=cont, 7 data bits per group, LSB-first) ---
def serint(p):
    v = 0; sh = 0; pos = p
    while True:
        grp = gb(pos, 8)
        v |= (grp & 0x7F) << sh
        pos += 8
        if not (grp & 1):
            return v, pos - p

# --- per-element strict parse with the tagged law; tag at (value-8): [0x80?|ord] ---
def parse_elem(k):
    base0 = leaves[k * 14][0]
    out = {"rec": k}
    tags = [gb(B + leaves[k * 14 + j][0] - 8, 8) for j in range(14)]
    out["tags"] = tags
    # guids
    out["P"] = [gb(B + leaves[k * 14 + j][0], 32) for j in range(4)]
    out["I"] = [gb(B + leaves[k * 14 + j][0], 32) for j in range(4, 8)]
    # j8 RecordId region: raw width = pos9 - 8 - pos8
    w8 = leaves[k * 14 + 9][0] - 8 - leaves[k * 14 + 8][0]
    out["j8w"] = w8
    out["j8"] = gb(B + leaves[k * 14 + 8][0], min(w8, 64)) if w8 <= 64 else gb(B + leaves[k * 14 + 8][0], 64)
    # j9-j11 = 3 SerializeFloats (presence + X + Y + Z?) - raw bit dump bounded by next tag
    for j in (9, 10, 11, 12):
        w = leaves[k * 14 + j + 1][0] - 8 - leaves[k * 14 + j][0] if j < 13 else 32
        out["j%dw" % j] = w
        out["j%d" % j] = gb(B + leaves[k * 14 + j][0], min(max(w, 1), 64))
    out["j13"] = gb(B + leaves[k * 14 + 13][0], 32)
    # after j13: terminal byte + tail until next element tag
    after = B + leaves[k * 14 + 13][0] + 32
    out["term"] = gb(after, 8)
    return out

for k in (0, 1, 2, 6, 31):
    e = parse_elem(k)
    print("rec%-2d tags=%s" % (k, " ".join("%02X" % t for t in e["tags"])))
    print("      P=%s I=%s" % ([ "%08X"%x for x in e["P"]], ["%08X"%x for x in e["I"]]))
    print("      j8 w=%d %s | j9 w=%d %s | j10 w=%d %s | j11 w=%d %s | j12 w=%d %s | j13=%08X term=%02X" % (
        e["j8w"], format(e["j8"], "016X"), e["j9w"], format(e["j9"], "0%dX" % max(2, (e["j9w"]+3)//4)),
        e["j10w"], format(e["j10"], "016X")[:8], e["j11w"], format(e["j11"], "016X")[:16],
        e["j12w"], format(e["j12"], "016X")[:16], e["j13"], e["term"]))

# --- SerializeFloat attempt on j9-j11 (engine NetSerializeFloat impl): ---
def serfloat(p):
    # engine: 1 bit bIsZero; else sign 1 bit, exponent 6 bits, mantissa: SerializeInt(nLeadingZeros?)... 
    if gb(p, 1) == 0:
        return 0.0, 1
    sign = gb(p + 1, 1)
    exp = gb(p + 2, 6)
    rest = gb(p + 8, 24)  # candidate: 8-bit aligned mantissa byte group after first byte
    return (sign, exp, rest), 32

k = 0
p9 = B + leaves[9][0]
print("\nj9 raw 80 bits @", p9 - B, ":", "".join(str(gb(p9 + i, 1)) for i in range(80)))
print("serfloat@j9 (LSB-first fields):", serfloat(p9))
print("j9 bytes:", " ".join("%02X" % gb(p9 + 8 * i, 8) for i in range(10)))
