#!/usr/bin/env python -I
"""r137 step 1: decode the ReplicatedGlobalQuestCache interior against the capture.

Model (SDK GameSystemsPlugin_structs.hpp):
  FGlobalQuestDataArray : FFastArraySerializer { TArray<FGlobalNarrativeInstance> Quests }
  FGlobalNarrativeInstance fields (wire order assumed = declaration):
    FGuid ParentInstanceGuid   -> 4x u32 leaves   (fl5 @40b: 8-bit len-SIP + 32 raw)
    FGuid InstanceGuid         -> 4x u32 leaves
    int64 RecordId             -> fl2 @72
    TOptional<FVector_NetQuantize> GeneralQuestMarker -> ? (one fl2 slot observed at #10)
    int32 ActiveParticipantsCount -> fl5 @40
    double ActivationStartTime -> fl2 @72
    int64 QuestLocationId      -> fl2 @72
    float  MapMarkerSize       -> fl4 (@40-ish)
  Trace signature per record: [5x8, 2, 2, 5, 2, 2, 4] x32, LEAF pos = value start (interior-REBASED).

This script:
  1. re-extracts the 448 quest LEAF events (flags, rebased pos) in order;
  2. scans a chain-bit base B in [7324, 10000) maximizing "8-bit len-SIP at B+pos-8 ==
     {fl5:32, fl2:64, fl4:32}"; also tests the no-framing variant (value directly at B+pos);
  3. on a base hit, decodes EVERY record from the capture: guid words, i64s, f64, f32, and
     prints the record header gap (between consecutive records) + the envelope [7324, B+pos0);
  4. writes output/ch6_quest_records.tsv.

Usage: python -I r137_quest_interior.py
"""
import sys, os, re, json

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
LOG = os.path.join(ROOT, "ClientLogs", "x64dbg_TraceExecLogger_v81b_walk_ordinals.txt")
ARCH = os.path.join(HERE, "output", "p5_ch6_archive.bin")
CH = 3887
TGT_CHAIN = 123427
TGT_HDR = 123841
M32 = 0xFFFFFFFF

DICT = []
for d in [os.path.join(ROOT, "docs", "reference", "fname_dictionary.json"),
          os.path.join(ROOT, "ClientLogs", "fname_dictionary.json")]:
    if os.path.exists(d):
        raw = json.load(open(d, encoding="utf-8"))
        DICT = [None] * (max(int(k) for k in raw) + 1)
        for k, v in raw.items():
            DICT[int(k)] = v if isinstance(v, str) else str(v)
        break

def nm(idxq):
    idx = idxq & M32
    base = DICT[idx] if DICT and idx < len(DICT) and DICT[idx] else "idx=%d" % idx
    return base

RX_H = re.compile(r"V81B HDR ar=(\w+) pos=(-?\d+) tot=(-?\d+)")
RX_L = re.compile(r"V81B LEAF nm=(-?\d+) cmd=(-?\d+) nx=(-?\d+) fl=(-?\d+) pA=(-?\d+) pB=(-?\d+)")

started = False
leaves = []   # (fl, pos) only for quest-cache rows AFTER the top chain terminal
after_term = False
RX_C = re.compile(r"V81B CNTB c=(-?\d+) idx=(-?\d+) pos=(-?\d+) tot=(-?\d+)")
for ln in open(LOG, encoding="utf-8", errors="replace"):
    if not started:
        m = RX_H.search(ln)
        if m and int(m.group(3)) == TGT_HDR:
            started = True
        continue
    if "V81B HDR" in ln:
        m = RX_H.search(ln)
        if m and int(m.group(3)) != TGT_HDR:
            break
    if not after_term:
        m = RX_C.search(ln)
        if m and int(m.group(4)) in (TGT_CHAIN, TGT_HDR) and (int(m.group(1)) & M32) == 0:
            after_term = True
        continue
    m = RX_L.search(ln)
    if m:
        g = [int(x) for x in m.groups()]
        if nm(g[0]) == "ReplicatedGlobalQuestCache":
            pA, pB = g[4] & M32, g[5] & M32
            pos = pA if pA <= TGT_CHAIN else (pB if pB <= TGT_CHAIN else None)
            leaves.append((g[3] & 0xFF, pos))

print("quest leaves:", len(leaves), "flags:", sorted(set(f for f, _ in leaves)))
assert len(leaves) == 448

data = open(ARCH, "rb").read()
def bit(p):
    return (data[(CH + p) >> 3] >> ((CH + p) & 7)) & 1
def rd(p, n):
    v = 0
    for i in range(n):
        v |= bit(p + i) << i
    return v
def sip(p):
    v = 0; sh = 0
    while True:
        grp = rd(p + sh, 8)
        v |= ((grp >> 1) & 0x7F) << sh
        if (grp & 1) == 0:
            return v, sh + 8
        sh += 8

EXPECT = {5: 32, 2: 64, 4: 32}

best = (0, None)
for B in range(7324, 10000):
    hit = 0
    for fl, pos in leaves:
        if pos is None:
            continue
        try:
            v, w = sip(B + pos - 8)
        except Exception:
            break
        if v == EXPECT.get(fl, 32):
            hit += 1
    if hit > best[0]:
        best = (hit, B)
print("framed-SIP scan: best %d/448 at base %d" % best)

# also test: value AT B+pos without framing (raw type bits) - measure via the FIRST record's
# 8 guid words being plausible? not testable blind; instead test len-SIP with base=first leaf:
# assume first leaf value-start == some chain bit C: scan C directly (B absorbed):
best2 = (0, None)
for C in range(7324, 123427 - 24000):
    hit = 0
    for fl, pos in leaves:
        if pos is None:
            continue
        v, w = sip(C + (pos - leaves[0][1]) - 8)
        if v == EXPECT.get(fl, 32):
            hit += 1
    if hit > best2[0]:
        best2 = (hit, C)
print("delta-anchored framed scan: best %d/448, first-leaf chain bit %d (interior base %d)"
      % (best2[0], best2[1], best2[1] - leaves[0][1]))
