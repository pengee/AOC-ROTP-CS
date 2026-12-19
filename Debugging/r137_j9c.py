#!/usr/bin/env python -I
"""r137: j9 TOptional<FVector_NetQuantize> decisive decode pass.

Anatomy (raw-trace validated, @b6/@b9): element0 = 14 leaves pos
170,210,250,290,330,370,410,450,490,562,617,657,729,801 (interior-rel), tags at pos-8.
j9 raw window = [B+562-8+8 .. B+617-8) = 47..74 bits, B=99867 chain-rel in
Debugging/output/p5_ch6_archive.bin (chain bit = file bit - 3887).

Hypotheses per component (3 comps back-to-back filling the window):
  H1 stock net float: [1b isZero][if !z: 1b sign][6b exp(raw)][23-trailingZeros mant]
     tz field variants: 5b raw / absent(mant full 23) ; mant order LSB or MSB first;
     exp bias 64 or 127; value = (1+mant/2^M)*2^(e-bias) * (sign ? -1 : 1)
  H2 quantized cm int: [1b isZero][if !z: zigzag LSB-first 7/14/21/28b byte-framed]
Acceptance: all 32 records decode with finite plausible coords (|X|,|Y| <= 3e6,
-3e5 <= Z <= 5e6) AND rec0/1/2 (identical 47-bit pattern) share the vector AND the
count of distinct vectors <= 32. Print per-rec vectors for eyeball.
"""
import os, sys
from collections import Counter

HERE = os.path.dirname(os.path.abspath(__file__))
ARCH = os.path.join(HERE, "output", "p5_ch6_archive.bin")
data = open(ARCH, "rb").read()
CB = 3887  # chain bit 0 = file bit 3887
B = 99867

def gb(p, n):
    """chain-relative bit read, LSB-first within byte."""
    b = (CB + p) >> 3
    sh = (CB + p) & 7
    v = int.from_bytes(data[b:b+16], "little") >> sh
    return v & ((1 << n) - 1)

def bits(p, n):
    return [ (gb(p+i,1)) for i in range(n) ]

# j9 windows: per record, from element leaf positions (delta-derived, @b6 census)
# reconstruct element leaf0 positions: 170 then +record sizes
# leaf deltas constant except j9->j10; j positions: +40x8, +72, w9, +40, +72, +72, +81(boundary)
rec0 = [170,210,250,290,330,370,410,450,490,562,617,657,729,801]
# gather all 32 by scanning trace again? Simpler: recompute from @b3 sizes is fragile.
# Use capture-driven detection: element starts = positions where tag byte == 0x01|0x81 chain B+pos-8.
# Instead: walk elements by structure from pos 170:
def parse(recstart):
    pos = recstart
    ws = []
    tags = []
    for j in range(14):
        tg = gb(B + pos - 8, 8)
        tags.append(tg)
        assert (tg & 0x7F) == j + 1, (recstart, j, hex(tg), pos)
        if j < 8: pos += 40
        elif j == 8: pos += 72
        elif j == 9: ws.append(pos)  # need width: find next tag == 0x0B|0x8B at +8..+74
        elif j == 10: pos += 40
        elif j == 11: pos += 72
        elif j == 12: pos += 72
        else: pos += 81
        # after j9 tag we must scan variable
        if j == 9:
            w = None
            for cand in range(47, 75):
                t = gb(B + pos + cand - 8, 8)
                if (t & 0x7F) == 11:
                    w = cand - 8
                    break
            assert w, (recstart, pos)
            ws[-1] = (pos - 8 + 8, w)  # value start = tag_end = recstart..; value starts at pos (which is tag pos +? )
            pos = pos + (cand if w else 0)
            # NOTE: variable loop already points at next tag pos +8 below
    return tags, ws

# careful j9 handling: recompute simply
def elem9(recstart):
    pos = recstart + 40*8 + 72  # = leaf9 tag+? -> leaf9 tag at (recstart+320+72)-8... 
    # leaf9 VALUE pos = recstart + 320 + 72 (delta from leaf8 pos includes its raw 64 + 8 next tag)
    vstart = pos
    for w in range(40, 80):
        t = gb(B + vstart + w - 8, 8)
        if (t & 0x7F) == 11:
            return vstart, w
    raise RuntimeError("no tag 11 near " + str(recstart))

starts = [170]
for i in range(31):
    # next element start: from terminal + tail law = current start + size; sizes vary.
    # find next tag byte == 1|0x81 chain-B where structure restarts: search after j13 region
    cur = starts[-1]
    # step to j13 tag position: cur+320+72 (leaf9) + w + 40 + 72 + 72:
    v9, w9 = elem9(cur)
    j13v = cur + 320 + 72 + w9 + 40 + 72 + 72
    # after j13: 32 raw + trailer -> next leaf0 tag somewhere +41..+60; scan for tag with ord==1
    nxt = None
    for off in range(33, 64):
        t = gb(B + j13v + 32 + off - 8, 8)
        if (t & 0x7F) == 1:
            nxt = cur + 320 + 72 + w9 + 40 + 72 + 72 + 8 + off - 8 + 8
            # leaf0 value pos = tag pos + 8; tag pos = j13v+32+off-8+8... careful:
            break
    if nxt is None:
        # last element (rec31) ends at chain ~123428
        break
    # tag value pos: tag read at chain bit (B + j13v + 32 + off - 8)? We scanned gb at j13v+32+off-8,
    # which equals tag-at-(pos-8) law for pos = j13v+32+off. So next leaf0 pos = j13v + 32 + off.
    starts.append(j13v + 32 + off)

print("elements found:", len(starts))

def try_floats(vstart, w, mant_order, tz_mode, exp_bits, bias, zero_bit):
    """returns (vec, bits_used) or None; zero_bit=1: isZero when bit==1? test both outside."""
    bits = gb(B + vstart, w)
    p = 0
    comps = []
    def rbit():
        nonlocal p
        v = (bits >> p) & 1
        p += 1
        return v
    def rbits(n):
        nonlocal p
        v = (bits >> p) & ((1 << n) - 1)
        p += n
        return v
    for c in range(3):
        if p >= w: return None
        z = rbit()
        if z == zero_bit:  # is-zero per convention
            comps.append(0.0)
            continue
        sign = rbit()
        e = rbits(exp_bits)
        if tz_mode == "raw5":
            tz = rbits(5)
            if tz > 23 - 0: return None
            m = 23 - tz
        elif tz_mode == "none":
            m = 23
        else:
            return None
        if p + m > w: return None
        mm = rbits(m)
        if mant_order == "LSB":
            mant = mm
        else:
            mant = int(format(mm, "0%db" % m)[::-1], 2) if m else 0
        if exp_bits == 6:
            val = (1 + mant / (2 ** m)) * (2.0 ** (e - bias))
        else:
            val = (1 + mant / (2 ** m)) * (2.0 ** (e - bias))
        comps.append(-val if sign else val)
    if p != w:  # must exactly consume
        return None
    return comps

best = []
wv = []
for st in starts:
    vs, w = elem9(st)
    wv.append((vs, w))

# rec0 window pattern per @b3: bits of the 47-class
vs0, w0 = wv[0]
print("rec0 j9 window", w0, "bits:", "".join(str((gb(B+vs0,i+1) if False else gb(B+vs0+i,1))) for i in range(w0)))
print("rec0..2 identical:", gb(B+wv[0][0],wv[0][1]) == gb(B+wv[1][0],wv[1][1]) == gb(B+wv[2][0],wv[2][1]))
print("width census:", Counter(w for _, w in wv))

# grid search grammar variants for full-width consumption on ALL recs
for mant_order in ("LSB", "MSB"):
    for tz_mode in ("raw5", "none"):
        for exp_bits, bias in ((6, 64), (6, 127), (8, 127), (5, 15)):
            for zero_bit in (0, 1):
                ok = 0
                vecs = []
                for vs, w in wv:
                    r = try_floats(vs, w, mant_order, tz_mode, exp_bits, bias, zero_bit)
                    if r: vecs.append(r); ok += 1
                    else: vecs.append(None)
                if ok >= 2:
                    print("variant", mant_order, tz_mode, exp_bits, bias, zero_bit, "-> exact-width", ok, "/", len(wv))
                    for i, v in enumerate(vecs[:6]):
                        print("   rec%2d %s" % (i, v))
                if ok == len(wv):
                    best.append((mant_order, tz_mode, exp_bits, bias, zero_bit, vecs))

if best:
    mo, tm, eb, bi, zb, vecs = best[0]
    print("\nFULL WIN:", mo, tm, eb, bi, zb)
    for i, v in enumerate(vecs):
        print("rec%2d %s" % (i, v))
else:
    print("\nno variant exact-width-consumed all; raw windows per rec:")
    for i, (vs, w) in enumerate(wv):
        print("rec%2d w=%2d bits=%s" % (i, w, "".join(str(gb(B+vs+j,1)) for j in range(w))))
