#!/usr/bin/env python -I
"""r137 j9 decisive decode (trace-driven, no structural reconstruction).

The 448 interior LEAF lines give exact value-start positions (interior-relative);
absolute chain bit = B + pos with B=99867. j9 = leaf idx 9 in each 14-leaf record;
its raw window = [pos9, pos10-8) (next leaf's tag precedes it by 8 bits).

Grid: mant{LSB,MSB} x tz{raw4,raw5,none} x exp{6b bias64, 6b bias127, 8b bias127}
x zeroConv{bit==0 means zero, bit==1 means zero} x pres{0,1}
Accept = exact full-window consumption on all 32 records with all coords finite
and |v| <= 1e6 (Verra-scale). Prints winners; else dumps raw bit strings.
"""
import sys, os, re, struct

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
LOG = os.path.join(ROOT, "ClientLogs", "x64dbg_TraceExecLogger_v81b_walk_ordinals.txt")
ARCH = os.path.join(HERE, "output", "p5_ch6_archive.bin")
B = 99867
M32 = 0xFFFFFFFF

data = open(ARCH, "rb").read()
def gb(p, n):  # chain-relative, LSB-first
    b = (3887 + p) >> 3
    sh = (3887 + p) & 7
    w = int.from_bytes(data[b:b + 10], "little") >> sh
    return w & ((1 << n) - 1)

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
        if (cmd & 0xFFFF) == 32 and 0 <= (pA & M32) <= 123427:
            pos.append(pA & M32)
assert len(pos) == 448, len(pos)
recs = [pos[i * 14:(i + 1) * 14] for i in range(32)]

def parse_float(bits, lsb, tzmode, expmode):
    """bits = list of 0/1 in stream order; returns (values, consumed) or None."""
    vals, i, lsb_msb = [], 0, lsb
    def rd(n):
        nonlocal i
        if i + n > len(bits):
            raise IndexError
        v = 0
        for k in range(n):
            v |= bits[i + k] << k if lsb else bits[i + k] << (n - 1 - k)
        i += n
        return v
    for c in range(3):
        if i >= len(bits):
            return None
        z = bits[i]; i += 1
        if z == 0:
            vals.append(0.0)
            continue
        sign = bits[i]; i += 1
        try:
            if expmode == "6b_bias64":
                e = rd(6) - 64
            elif expmode == "6b_bias127":
                e = rd(6) - 127
            elif expmode == "8b_bias127":
                e = rd(8) - 127
            if tzmode == "raw4":
                tz = rd(4)
            elif tzmode == "raw5":
                tz = rd(5)
            else:
                tz = 0
            nm_ = 23 - tz
            if nm_ < 0:
                return None
            mant = rd(nm_) << tz
        except IndexError:
            return None
        v = float((mant << 3) | 0x800000) * (2.0 ** (e - 23)) if nm_ > 0 else float(0x800000) * (2.0 ** (e - 23))
        vals.append(-v if sign else v)
    return vals, i

for pres in (0, 1):
    for lsb in (True, False):
        for tzmode in ("raw4", "raw5", "none"):
            for expmode in ("6b_bias64", "6b_bias127", "8b_bias127"):
                ok, out = True, []
                for r in recs:
                    p9, p10 = r[9], r[10]
                    w = p10 - 8 - p9
                    bits = [gb(B + p9 + k, 1) for k in range(w)]
                    if pres:
                        if bits[0] != 1:
                            ok = False; break
                        bits = bits[1:]
                    # zeroConv==0 handled inside parse (z==0 -> zero)
                    res = parse_float(bits, lsb, tzmode, expmode)
                    if res is None or res[1] != len(bits):
                        ok = False; break
                    vals = res[0]
                    if any(abs(v) > 1e6 or v != v for v in vals):
                        ok = False; break
                    out.append(vals)
                if ok:
                    print("WINNER pres=%d lsb=%s tz=%s exp=%s" % (pres, lsb, tzmode, expmode))
                    for k in range(4):
                        print("   rec%d %s" % (k, out[k]))
                    sys.exit(0)
print("no full-window winner; width census + raw strings:")
from collections import Counter
print(Counter(r[10] - 8 - r[9] for r in recs))
for k in (0, 1, 2, 6, 9, 30, 31):
    r = recs[k]
    w = r[10] - 8 - r[9]
    print("rec%-2d w=%-3d %s" % (k, w, "".join(str(gb(B + r[9] + i, 1)) for i in range(w))))
