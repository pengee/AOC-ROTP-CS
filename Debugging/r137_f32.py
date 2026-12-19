#!/usr/bin/env python -I
"""r137 j9 float-grammar search v2: wider space + plausibility scoring (world coords).

Variants: per-float = [zbit 1] if nonzero: [sign 1?][exp: raw5/6/7/8 | siB][tz: siB|5b|none]
[mant (23-tz) MSB-first|LSB-first]; with/without a leading TOptional presence bit.
Score: exact window consumption over all 32 recs; values in world scale (<=1e7).
"""
import os, re, sys
from collections import Counter

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
LOG = os.path.join(os.path.dirname(HERE), "ClientLogs", "x64dbg_TraceExecLogger_v81b_walk_ordinals.txt")
DATA = open(os.path.join(HERE, "output", "p5_ch6_archive.bin"), "rb").read()
C0 = 3887
M32 = 0xFFFFFFFF
B = 99867

def gb(p, n):
    fb = (C0 + p) >> 3
    sh = (C0 + p) & 7
    v = int.from_bytes(DATA[fb:fb + 16], "little") >> sh
    return v & ((1 << n) - 1)

RX_LEAF = re.compile(r"V81B LEAF nm=(-?\d+) cmd=(-?\d+) nx=(-?\d+) fl=(-?\d+) pA=(-?\d+) pB=(-?\d+)")
RX_HDR = re.compile(r"V81B HDR ar=(\w+) pos=(-?\d+) tot=(-?\d+)")
pos = []
started = False
for ln in open(LOG, "r", encoding="utf-8", errors="replace"):
    if "V81B HDR" in ln:
        m = RX_HDR.search(ln)
        if m and int(m.group(3)) == 123841:
            started = True
        elif started and m:
            break
        continue
    if started:
        m = RX_LEAF.search(ln)
        if m and (int(m.group(2)) & 0xFFFF) == 32:
            p = int(m.group(5)) & M32
            if p <= 123427:
                pos.append(p)
assert len(pos) == 448
recs = []
for k in range(32):
    p9 = B + pos[k * 14 + 9]
    w = pos[k * 14 + 10] - 8 - pos[k * 14 + 9]
    recs.append((p9, w))

def siB(p):
    v = 0; sh = 0; n = 0
    while n < 40:
        g = gb(p + n, 8); n += 8
        v |= (g & 0x7F) << sh; sh += 7
        if not (g & 0x80):
            return v, n
    return None, n

def variants():
    for pres in (True, False):
        for sign in (True, False):
            for exp_form in ("raw5", "raw6", "raw7", "raw8", "siB"):
                for tz_form in ("siB", "5b", "none"):
                    for msb in (True, False):
                        yield pres, sign, exp_form, tz_form, msb

def one_float(p, sign, exp_form, tz_form, msb):
    if gb(p, 1) == 0:
        return 0.0, 1
    n = 1
    sg = 0
    if sign:
        sg = gb(p + n, 1); n += 1
    if exp_form == "siB":
        e, ln = siB(p + n)
        if e is None or e > 255:
            return None, 0
        n += ln
    else:
        e = gb(p + n, int(exp_form[3])); n += int(exp_form[3])
        if exp_form == "raw5" and e > 31:
            pass
    bias = {"raw5": 15, "raw6": 31, "raw7": 63, "raw8": 127, "siB": 127}[exp_form]
    tz = 0
    if tz_form == "siB":
        tz, ln = siB(p + n)
        if tz is None or tz > 23:
            return None, 0
        n += ln
    elif tz_form == "5b":
        tz = gb(p + n, 5); n += 5
        if tz > 23:
            return None, 0
    mb = 23 - tz
    if msb:
        m = 0
        for i in range(mb):
            m = (m << 1) | gb(p + n + i, 1)
    else:
        m = gb(p + n, mb)
    n += mb
    val = (8388608.0 + m) / 8388608.0 * (2.0 ** (e - bias))
    if e == 0:
        val = m / 8388608.0 * 1.1754943508222875e-38 * 128  # denormal approx, rare
    if sg:
        val = -val
    return val, n

results = []
for pres, sign, exp_form, tz_form, msb in variants():
    exact = 0
    total = 0
    samples = []
    for p9, w in recs:
        p = p9 + (1 if pres else 0)
        used = 1 if pres else 0
        vals = []
        okp = True
        for _ in range(3):
            v, nb = one_float(p, sign, exp_form, tz_form, msb)
            if v is None:
                okp = False
                break
            vals.append(v)
            p += nb
            used += nb
        if not okp:
            continue
        total += 1
        if used == w and all(abs(v) <= 1e7 for v in vals):
            exact += 1
            samples.append((w, vals))
    if exact:
        results.append((exact, pres, sign, exp_form, tz_form, msb, samples[:5]))
        print("EXACT %2d/32  pres=%d sign=%d exp=%s tz=%s msb=%d  %s" % (exact, pres, sign, exp_form, tz_form, msb, samples[:3]))
if not results:
    # report closest: used-vs-w diff histograms for most promising (exp siB tz siB msb)
    from itertools import product
    print("no exact; diff census per variant:")
    for pres, sign, exp_form, tz_form, msb in [
        (True, True, "siB", "siB", True), (True, True, "siB", "siB", False),
        (True, True, "raw8", "siB", True), (True, True, "raw8", "none", True),
        (True, False, "siB", "siB", True), (False, True, "siB", "siB", True)]:
        diffs = []
        for p9, w in recs:
            p = p9 + (1 if pres else 0)
            used = 1 if pres else 0
            for _ in range(3):
                v, nb = one_float(p, sign, exp_form, tz_form, msb)
                if v is None:
                    used = -999
                    break
                p += nb; used += nb
            diffs.append(used - w)
        print("  pres%d sign%d %s %s msb%d : %s" % (pres, sign, exp_form, tz_form, msb, dict(Counter(diffs))))
