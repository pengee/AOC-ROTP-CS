#!/usr/bin/env python -I
"""r137 step 2: anchor the quest-cache interior base + frame model by score scan.

Model tested (Hypothesis A, struct-first): the 448 interior LEAFs are the FGlobalNarrativeInstance
scalar reads (8x u32 GUID words, u64s, u32, f32 - SDK FGlobalNarrativeInstance) and the interior is
a contiguous bit archive starting at chain bit B with:
  - interior positions pos(k) = (absolute bit of field-k's value start) - B
  - known deltas: fl5 runs step 40 (8 framing + 32 value OR raw 32 + 8 trailing gap),
    fl2 runs step 72; record k's leaf0 pos = 170 + sum(record sizes < k)  (sizes 712..739 KNOWN)
Scores over B in [7316, 7316+4096] x framing-offset f in {-8, 0} x two bit orders:
  guid-entropy: rd32 words at the 8 leaf positions per record, count distinct across 32 records
  (raw FGuid words should be ~all-distinct; a wrong base lands on padding -> few distinct)
  zero-run penalty: bits outside the union of [pos, pos+width) windows within [B+170, B+lastpos+40]
Print top candidates; then dump candidate record 0 fully for manual read.
"""
import sys, os, re, struct
from collections import Counter
sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
LOG = os.path.join(ROOT, "ClientLogs", "x64dbg_TraceExecLogger_v81b_walk_ordinals.txt")
ARCH = os.path.join(HERE, "output", "p5_ch6_archive.bin")
CH = 3887
M32 = 0xFFFFFFFF
TGT_CHAIN, TGT_HDR = 123427, 123841
data = open(ARCH, "rb").read()

def get_bits(p, n):  # chain-relative, fast little-endian extraction
    byte = (CH + p) >> 3
    sh = (CH + p) & 7
    return (int.from_bytes(data[byte:byte + 9], "little") >> sh) & ((1 << n) - 1)
def rd(p, n):
    return get_bits(p, n)

# --- extract the 448 interior LEAFs: the quest-cache container walk logs cmd=32 (walk-table #128-575) ---
RX_LEAF = re.compile(r"V81B LEAF nm=(-?\d+) cmd=(-?\d+) nx=(-?\d+) fl=(-?\d+) pA=(-?\d+) pB=(-?\d+)")
RX_HDR = re.compile(r"V81B HDR ar=(\w+) pos=(-?\d+) tot=(-?\d+)")
started = False
leaves = []  # (fl, pos)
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
        pA, pB = int(m.group(5)) & M32, int(m.group(6)) & M32
        pos = pA if 0 <= pA <= TGT_CHAIN else (pB if 0 <= pB <= TGT_CHAIN else None)
        leaves.append((int(m.group(4)), pos))
assert len(leaves) == 448 and len(leaves) % 14 == 0, len(leaves)
recs = [leaves[i:i+14] for i in range(0, 448, 14)]
print("records:", len(recs), "rec0 leaf0 pos:", recs[0][0][1])

# per-record leaf0 base (cumulative from known record sizes = pos[k*14+14]-pos[k*14])
l0 = [recs[k][0][1] for k in range(len(recs))]
sizes = [l0[k+1] - l0[k] for k in range(len(recs)-1)]
print("record0..5 leaf0 pos:", l0[:6], "sizes:", Counter(sizes))

def score(B, raw):
    """raw=True: value at absolute B+pos, 32b, no framing. raw=False: value at B+pos-8."""
    off = 0 if raw else -8
    words = []
    for k in range(len(recs)):
        row = []
        for j in range(8):  # the 8 GUID words
            fl, pos = recs[k][j]
            row.append(rd(B + pos + off, 32))
        words.append(row)
    # score: distinct-ness of all 256 guid words + distinctness of per-column u32s
    allw = [w for row in words for w in row]
    d = len(set(allw))
    cols = [len(set(words[k][j] for k in range(len(recs)))) for j in range(8)]
    # f64 plausibility: ActivationStartTime - which leaf? try all fl2 leaves as f64, count plausible epoch
    plaus = 0
    fl2idx = [j for j in range(14) if recs[0][j][0] == 2]
    for j in fl2idx:
        vals = []
        for k in range(len(recs)):
            p = recs[k][j][1]
            lo = rd(B + p + off, 32)
            hi = rd(B + p + off + 32, 32)
            import struct
            f = struct.unpack("<d", struct.pack("<Q", lo | (hi << 32)))[0]
            vals.append(f)
        good = sum(1 for f in vals if f == f and 1e5 < f < 1e8)
        plaus = max(plaus, good)
    return d, cols, plaus

best = []
for raw in (True, False):
    off = 0 if raw else -8
    fl2idx = [j for j in range(14) if recs[0][j][0] == 2]
    for B in range(7316, 101000):
        # cheap filter: record 0 only - distinct guid words + plausible f64 somewhere
        words = [get_bits(B + recs[0][j][1] + off, 32) for j in range(8)]
        if len(set(words)) < 7:
            continue
        plaus0 = False
        for j in fl2idx:
            w = get_bits(B + recs[0][j][1] + off, 64)
            f = struct.unpack("<d", struct.pack("<Q", w))[0]
            if f == f and 1e5 < f < 1e8:
                plaus0 = True
                break
        if not plaus0:
            continue
        d, cols, plaus = score(B, raw)
        if d >= 200 and plaus >= 24:
            best.append((d + plaus, raw, B, d, cols, plaus))
best.sort(reverse=True)
print("candidates:", len(best))
for s, raw, B, d, cols, plaus in best[:8]:
    print("  score %d raw=%s B=%d distinct=%d/256 cols=%s f64-plausible=%d" % (s, raw, B, d, cols, plaus))

if best:
    _, raw, B, *_ = best[0]
    off = 0 if raw else -8
    print("\n=== record 0 dump at B=%d raw=%s ===" % (B, raw))
    for j in range(14):
        fl, pos = recs[0][j]
        w32 = rd(B + pos + off, 32)
        w64 = rd(B + pos + off, 64)
        import struct
        f64 = struct.unpack("<d", struct.pack("<Q", w64))[0]
        f32 = struct.unpack("<f", struct.pack("<I", w32))[0]
        print("  leaf %-2d fl=%d pos=%-6d u32=%08X u64=%016X f64=%.6g f32=%.6g" %
              (j, fl, pos, w32, w64, f64, f32))
    # full record 1 too (a different size class)
    print("=== record 6 dump ===")
    for j in range(14):
        fl, pos = recs[6][j]
        w32 = rd(B + pos + off, 32)
        w64 = rd(B + pos + off, 64)
        f64 = struct.unpack("<d", struct.pack("<Q", w64))[0]
        print("  leaf %-2d fl=%d pos=%-6d u32=%08X u64=%016X f64=%.6g" % (j, fl, pos, w32, w64, f64))
else:
    print("no candidate >= thresholds; top-20 by distinct count:")
    rows = []
    for raw in (True, False):
        for B in range(7316, 7316 + 8192):
            d, cols, plaus = score(B, raw)
            rows.append((d, plaus, raw, B, cols))
    rows.sort(reverse=True)
    for d, plaus, raw, B, cols in rows[:20]:
        print("  distinct=%d/256 f64plaus=%d raw=%s B=%d cols=%s" % (d, plaus, raw, B, cols))
