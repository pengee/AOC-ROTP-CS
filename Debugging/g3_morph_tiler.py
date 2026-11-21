# G3 morph tiling (kickoff 2026-11-19): walk the 84 FaceMorphWeight entries of the
# morph fixture payload (chSeq 955, morph block 0x9DCCB2) and derive the EXACT entry
# layout from consecutive-name position deltas. Run:  python -I g3_morph_tiler.py output/morph_fixture_payload.bin
# Entry grammar candidate (PLAN): [u32 len][chars+NUL][f32 0][f32 w2][1b] -> observed
# constant gap says otherwise; this script MEASURES the per-entry value region instead.
import struct, sys

path = sys.argv[1]
data = open(path, "rb").read()
nbits = len(data) * 8

def bit(p):
    return (data[p >> 3] >> (p & 7)) & 1

def readu(p, n):
    v = 0
    for i in range(n):
        v |= bit(p + i) << i
    return v

def f32(p):
    return struct.unpack("<f", struct.pack("<I", readu(p, 32)))[0]

print(f"file {path}: {len(data)} bytes = {nbits} bits; first bytes {data[:12].hex(' ')}")

# Step 1: locate the FString-style entries. The head dump shows where the stream starts.
print("head 128 bits as u32 LE groups:", [readu(32*i, 32) for i in range(4)])

# Scan for candidate entries: u32 len L (INCLUDING the NUL: chars = L-1), then chars, NUL.
# Measured 2026-11-19 (Temples_Width delta study): frame = [u32 L][chars+NUL][i32 number]
# [f32 weight][1b flag] -> entry width 97 + 8L bits (209 for L=14 == observed stride).
entries = []
p = 0
while p + 32 <= nbits:
    L = readu(p, 32)
    if 3 <= L <= 64:
        ok = True
        for i in range(L - 1):  # the last byte IS the NUL
            c = readu(p + 32 + 8 * i, 8)
            if not (32 <= c <= 126):
                ok = False
                break
        if ok and readu(p + 32 + 8 * (L - 1), 8) == 0:
            name = "".join(chr(readu(p + 32 + 8 * i, 8)) for i in range(L - 1))
            number = readu(p + 32 + 8 * L, 32)
            weight = f32(p + 32 + 8 * L + 32)
            flag = readu(p + 32 + 8 * L + 64, 1)
            entries.append((p, L, name, number, weight, flag))
            p = p + 32 + 8 * L + 65
            continue
    p += 1

print(f"candidate entries: {len(entries)}")

# Step 2: per-entry value region = position delta minus the name frame.
gaps = []
for i in range(len(entries) - 1):
    pos, L = entries[i][0], entries[i][1]
    nxt = entries[i + 1][0]
    gap = nxt - pos - 32 - 8 * L
    gaps.append(gap)
from collections import Counter
print("gap histogram (bits after [len+chars] before next len):", Counter(gaps).most_common())

# Step 3: dump the entries.
for pos, L, name, number, weight, flag in entries[:12]:
    print(f"  {name!r:28} @ {pos:6d} L={L:2d} number={number} weight={weight:+.4f} flag={flag}")

# Step 4: coverage - header before the first entry + trailer after the last.
if entries:
    first = entries[0][0]
    last = entries[-1]
    end = last[0] + 32 + 8 * last[1] + 65
    print(f"header [0..{first}) = {first} bits; last entry {last[2]!r} ends @ {end} of {nbits} (trailer {nbits - end} bits)")
    print("header first 16 u32s:", [readu(32 * k, 32) for k in range(min(16, first // 32 + 1))])
    t = end
    tw = (nbits - t) // 32 + 1
    print(f"trailer ({nbits - t} bits):", [readu(t + 32 * k, min(32, nbits - t - 32 * k)) for k in range(tw)])
    nz = [(e[0], e[2], e[4], e[5]) for e in entries if e[4] != 0.0 or e[5] != 0 or e[3] != 0]
    print(f"entries with nonzero number/weight/flag: {len(nz)}")
    for pos, name, w, fl in nz[:40]:
        print(f"    {name!r:28} weight={w:+.4f} flag={fl}")
