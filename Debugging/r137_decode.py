#!/usr/bin/env python -I
"""r137 step 3: THE QUEST-CONTAINER LAW - full interior decode at base B=99,859.

LAW FOUND 2026-12-19 (bit-level scan for [ord1][..][ord2]..[ord8] at 40-bit stride):
  - the ReplicatedGlobalQuestCache interior is a separate sub-archive of tot=23,561 bits
    (v81b interior WALK/CNTB lines carry tot=23561, own pos space 0..23,561);
  - it lives at the END of the ch6 reliable stream: chain bits [99,859 .. 123,420),
    base B = 99,859 (abs ordinal-1 SIP hits: 100,029 & 100,741, delta 712 = record 0 size);
  - EVERY element value is framed by an 8-bit SELF-DELIMITING ordinal byte (per-element
    ordinals 1..14, space restarts per element, terminal 0 at element end is ABSENT -
    element extent = the walk-ordinal space covers exactly 14);
  - leaf pos = value start (interior-relative); 8-bit ordinal at pos-8.
This script validates all 448 leaf ordinal bytes, then decodes every field value per
SDK FGlobalNarrativeInstance (FGlobalQuestDataArray @1D40) and prints 32 rows.
"""
import sys, os, re, struct, json
from collections import Counter
sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
LOG = os.path.join(ROOT, "ClientLogs", "x64dbg_TraceExecLogger_v81b_walk_ordinals.txt")
ARCH = os.path.join(HERE, "output", "p5_ch6_archive.bin")
CH, M32 = 3887, 0xFFFFFFFF
TGT_HDR = 123841
data = open(ARCH, "rb").read()

def gb(p, n):  # chain-relative bit read
    b = (CH + p) >> 3
    sh = (CH + p) & 7
    return (int.from_bytes(data[b:b + 9], "little") >> sh) & ((1 << n) - 1)

# --- leaves from the trace (cmd==32 in the ch6 bracket) ---
RX_LEAF = re.compile(r"V81B LEAF nm=(-?\d+) cmd=(-?\d+) nx=(-?\d+) fl=(-?\d+) pA=(-?\d+) pB=(-?\d+)")
RX_HDR = re.compile(r"V81B HDR ar=(\w+) pos=(-?\d+) tot=(-?\d+)")
started = False
leaves = []
for ln in open(LOG, "r", encoding="utf-8", errors="replace"):
    if not started:
        m = RX_HDR.search(ln)
        if m and int(m.group(3)) == TGT_HDR:
            started = True
        continue
    if "V81B HDR" in ln:
        break
    m = RX_LEAF.search(ln)
    if m and (int(m.group(2)) & 0xFFFF) == 32:
        pA = int(m.group(5)) & M32
        fl = int(m.group(4)) & 0xFF
        leaves.append((fl, pA if pA <= 123427 else (int(m.group(6)) & M32)))
recs = [leaves[i:i + 14] for i in range(0, len(leaves), 14)]
print("leaves:", len(leaves), "records:", len(recs))

B = 99859
ok = bad = 0
for k, rec in enumerate(recs):
    for j, (fl, pos) in enumerate(rec):
        ob = gb(B + pos - 8, 8)
        if ob == j + 1:
            ok += 1
        else:
            bad += 1
            if bad <= 10:
                print("  [bad] rec %d j %d pos %d: ord byte %d != %d" % (k, j, pos, ob, j + 1))
print("ordinal-byte validation: %d/%d OK" % (ok, ok + bad))

# --- decode fields per record ---
def guid(k, j0):  # 4 x u32 at leaf pos j0..j0+3
    return [gb(B + recs[k][j][1], 32) for j in range(j0, j0 + 4)]

print("\n=== 32 records (per SDK FGlobalNarrativeInstance) ===")
rows = []
for k, rec in enumerate(recs):
    pg = guid(k, 0)
    ig = guid(k, 4)
    v8 = gb(B + rec[8][1], 64)    # RecordId?
    v9 = gb(B + rec[9][1], 64)    # ? (delta 55 -> field 9 consumes 55 bits? value 64b?)
    v10 = gb(B + rec[10][1], 32)  # fl5 small
    v11 = gb(B + rec[11][1], 64)
    v12 = gb(B + rec[12][1], 64)
    v13 = gb(B + rec[13][1], 32)
    f13 = struct.unpack("<f", struct.pack("<I", v13 & 0xFFFFFFFF))[0]
    rows.append((k, pg, ig, v8, v9, v10, v11, v12, v13, f13))
    print("rec %2d: P=%08X-%08X I=%08X-%08X | f8=%016X f9=%016X f10=%d f11=%016X f12=%016X f13=%08X(%.4g)" %
          (k, pg[0], pg[3], ig[0], ig[3], v8, v9, v10, v11, v12, v13 & 0xFFFFFFFF, f13))

# widths actually consumed: use deltas
d0 = [recs[k][j + 1][1] - recs[k][j][1] for k in range(len(recs)) for j in range(13)]
print("\nleaf-delta histogram:", Counter(d0).most_common(12))

# container header: chain bits B..B+170 (before first value)
print("\nheader bits [B..B+170):")
hb = [gb(B + i, 1) for i in range(170)]
print(" ".join(str(x) for x in hb[:64]))
print(" ".join(str(x) for x in hb[64:128]))
print(" ".join(str(x) for x in hb[128:170]))
# sip reads over the header
def sip_at(p):
    v = 0; sh = 0
    while True:
        grp = gb(p + sh, 8)
        v |= (grp & 0x7F) << sh
        if grp & 0x80:
            return v, sh + 8
        sh += 8
p = B
for i in range(6):
    v, w = sip_at(p)
    print("  hdr SIP @%d(+%d): %d (%d bits)" % (p - B, p - B, v, w))
    p += w
    if p - B > 160: break
