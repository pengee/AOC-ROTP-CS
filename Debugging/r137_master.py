#!/usr/bin/env python -I
"""r137 MASTER decode: quest container bulk table (gap) + header + j9 windows.

Facts carried in (see docs/wire/ReplicationGrammar.md 2.10 + r137 sessions):
  archive file bit 3887 = chain bit 0 (p5_ch6_archive.bin); interior container
  base B=99867 chain-rel (validated 448/448 element tags). Gap = [7324..B) silent
  (zero walker lines). Hypothesis (session 5): gap = packed table ending EXACTLY
  at B; 2313 x 40-bit records [u32 val][u8 tag] or [u8 tag][u32 val] from S=7347
  (B-40*2313), with a 23-bit prologue [7324..7347).

This script:
  1. extracts the 448 interior leaf pos (authoritative law), computes per-rec
     trailer keys;
  2. decodes the gap backward/forward on the 40-bit grid, prints tag/val streams
     (head, tail, histogram), cross-matches vals vs trailer keys;
  3. prints TRUE bit-aligned bytes: pre-B, header (162b), every j9 window, every
     trailer; parses j9 + header as SerializeInt streams (cont = bit0);
  4. tests alternative record widths (32/48/64b, u16 grids) at the tail region.
"""
import os, re, sys
from collections import Counter

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
LOG = os.path.join(ROOT, "ClientLogs", "x64dbg_TraceExecLogger_v81b_walk_ordinals.txt")
ARCH = os.path.join(HERE, "output", "p5_ch6_archive.bin")
CH = 3887
B = 99867
M32 = 0xFFFFFFFF

data = open(ARCH, "rb").read()

def gb(p, n):
    b = (CH + p) >> 3
    s = (CH + p) & 7
    v = int.from_bytes(data[b:b + 10], "little") >> s
    return v & ((1 << n) - 1)

def bits(p, n):
    return "".join(str(gb(p + i, 1)) for i in range(n))

def wbytes(p, nb):
    return [gb(p + 8 * i, 8) for i in range(nb)]

def hexb(bs):
    return " ".join("%02X" % x for x in bs)

def si_stream(p, maxbytes):
    """SerializeInt chain: bit0 = continue; data = bits7..1 accumulated LSB group first."""
    vals = []
    pos = p
    endp = p + maxbytes * 8
    while pos < endp and len(vals) < maxbytes:
        v = 0
        sh = 0
        while True:
            grp = gb(pos, 8)
            pos += 8
            v |= ((grp >> 1) & 0x7F) << sh
            sh += 7
            if not (grp & 1):
                break
            if pos >= endp + 64:
                break
        vals.append(v)
    return vals

# ---- 1. leaves ----
rx_leaf = re.compile(r"V81B LEAF nm=(-?\d+) cmd=(-?\d+) nx=(-?\d+) fl=(-?\d+) pA=(-?\d+) pB=(-?\d+)")
rx_hdr = re.compile(r"V81B HDR ar=(\w+) pos=(-?\d+) tot=(-?\d+)")
pos = []
started = False
for ln in open(LOG, "r", encoding="utf-8", errors="replace"):
    if not started:
        m = rx_hdr.search(ln)
        if m and int(m.group(3)) == 123841:
            started = True
        continue
    if "V81B HDR" in ln:
        break
    m = rx_leaf.search(ln)
    if m and int(m.group(2)) & 0xFFFF == 32:
        pA = int(m.group(5)) & M32
        if pA <= 123427:
            pos.append(pA)
assert len(pos) == 448, len(pos)
recs = [pos[i * 14:(i + 1) * 14] for i in range(32)]
print("leaves ok; rec0 leaf0 interior pos", recs[0][0], "chain", B + recs[0][0])

# trailer keys (after j13's 32 bits: [t][k1][k2][00][80][02])
keys = []
for r in range(32):
    tp = B + recs[r][13] + 32
    t = gb(tp, 8)
    k = gb(tp + 8, 8) | (gb(tp + 16, 8) << 8)
    keys.append(k)
print("trailer keys:", ["0x%X" % k for k in keys])

# ---- 2. gap table on 40-bit grid ----
print("\n--- gap decode ---")
print("gap bits:", B - 7324, " (B-7324)%40 =", (B - 7324) % 40)
S = B - ((B - 7324) // 40) * 40   # first grid start >= 7324 aligned back from B
print("aligned S:", S, " prologue bits:", S - 7324, " rows:", (B - S) // 40)
pro = bits(7324, S - 7324)
print("prologue bits:", pro)

def decode_rows(s, e, fmt):
    rows = []
    p = s
    while p + 40 <= e:
        if fmt == "v32t8":
            rows.append((gb(p, 32), gb(p + 32, 8)))
        else:
            rows.append((gb(p + 8, 32), gb(p, 8)))
        p += 40
    return rows

for fmt in ("v32t8", "t8v32"):
    rows = decode_rows(S, B, fmt)
    tags = [t for _, t in rows]
    vals = [v for v, _ in rows]
    small = sum(1 for v in vals if v < (1 << 20))
    big = sum(1 for v in vals if v >= (1 << 24))
    print("\nfmt %s: rows=%d vals<2^20: %d vals>=2^24: %d" % (fmt, len(rows), small, big))
    print("  tag histogram:", Counter(tags).most_common(8))
    print("  first 10:", [(hex(v), hex(t)) for v, t in rows[:10]])
    print("  last 10:", [(hex(v), hex(t)) for v, t in rows[-10:]])
    ks = set(keys)
    hit = [(i, hex(v), hex(t)) for i, (v, t) in enumerate(rows) if v in ks and v != 0]
    print("  vals matching trailer-key set:", hit[:20], "(%d hits)" % len(hit))

# ---- 3. true bytes ----
print("\n--- TRUE bit-aligned bytes ---")
print("pre-B   :", hexb(wbytes(B - 16, 16)))
print("header  :", hexb(wbytes(B, 21)), "  bits162:", bits(B + 160, 2))
print("header SI:", si_stream(B, 24))
print("gap head:", hexb(wbytes(7324, 32)))
print("gap tail:", hexb(wbytes(B - 64, 8)), "|", hexb(wbytes(B - 56, 8)), "|", hexb(wbytes(B - 48, 8)), "|", hexb(wbytes(B - 40, 8)), "|", hexb(wbytes(B - 32, 8)), "|", hexb(wbytes(B - 24, 8)), "|", hexb(wbytes(B - 16, 8)), "|", hexb(wbytes(B - 8, 8)))
print("\nj9 windows (true bytes, SI parse, u16LE grid):")
seen = {}
for r in range(32):
    w = recs[r][10] - 8 - recs[r][9]
    p = B + recs[r][9]
    bs = wbytes(p, (w + 7) // 8)
    u16 = [gb(p + 16 * i, 16) for i in range(w // 16)]
    line = "rec%-2d w=%-2d %s | SI=%s | u16=%s" % (r, w, hexb(bs), si_stream(p, (w + 7) // 8), ["%X" % x for x in u16])
    print(line)
    seen.setdefault((w, hexb(bs)), []).append(r)
print("\nidentical j9 patterns: %d distinct" % len(seen))
for (w, hb), rs in seen.items():
    print("  w=%d recs=%s %s" % (w, rs, hb))

# ---- 4. alternative grids at tail ----
print("\n--- grid tests at tail (bit pos of 0x774=1908 search) ---")
hits = []
for p in range(7324, B - 16):
    if gb(p, 16) == 0x0774:
        hits.append(p)
print("u16 0x0774 sites:", hits[:30], "(n=%d)" % len(hits))
hits2 = []
for p in range(7324, B - 16):
    if gb(p, 16) == 0x6005:
        hits2.append(p)
print("u16 0x6005 sites:", hits2[:30], "(n=%d)" % len(hits2))
if hits:
    print("deltas:", Counter(hits[i + 1] - hits[i] for i in range(len(hits) - 1)).most_common(6))
