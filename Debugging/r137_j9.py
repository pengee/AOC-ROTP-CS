#!/usr/bin/env python -I
"""r137: crack the j9 TOptional<FVector_NetQuantize> float grammar (32 recs).

Region: raw = [B+pos9 .. B+pos10-8) (B=99867 chain bits, p5_ch6_archive.bin bit 3887).
Grammar (stock UE5 net float, variants):
  optional pres bit?; per float: [IsZero]1 = done (1b); 0 -> [Sign1][Exp6][tz][Mant 23-tz]
  variants: pres{0,1} x tz{raw4, SIP-bit0cont, none} x mantissa read{MSB-first chain, LSB-first}
            x expbias{96, 63, 127}  (stored = true_exp + bias -> true = stored - bias)
Bit reader: gb() LSB-first per byte (matches the raw LE reads).
Accept per rec: parse consumes EXACTLY the region AND all three floats finite, |v| < 5e6.
"""
import os, re, struct, itertools

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
LOG = os.path.join(ROOT, "ClientLogs", "x64dbg_TraceExecLogger_v81b_walk_ordinals.txt")
ARCH = os.path.join(HERE, "output", "p5_ch6_archive.bin")
B = 99867
M32 = 0xFFFFFFFF
data = open(ARCH, "rb").read()

def gb(p, n):  # chain-relative -> unsigned int, LSB-first
    b = (3887 + p) >> 3
    sh = (3887 + p) & 7
    v = int.from_bytes(data[b:b+10], "little") >> sh
    return v & ((1 << n) - 1)

def gbm(p, n):  # same bits but bit p = MOST significant
    v = 0
    for i in range(n):
        v = (v << 1) | gb(p + i, 1)
    return v

RX = re.compile(r"V81B LEAF nm=(-?\d+) cmd=(-?\d+) nx=(-?\d+) fl=(-?\d+) pA=(-?\d+) pB=(-?\d+)")
pos = []
started = False
for ln in open(LOG, "r", encoding="utf-8", errors="replace"):
    if "V81B HDR" in ln:
        m = re.search(r"tot=(-?\d+)", ln)
        if not started:
            if m and int(m.group(1)) == 123841:
                started = True
            continue
        else:
            break
    if not started:
        continue
    m = RX.search(ln)
    if m:
        cmd = int(m.group(2)) & 0xFFFF
        pA = int(m.group(5)) & M32
        if cmd == 32 and pA <= 123427:
            pos.append(pA)
assert len(pos) == 448, len(pos)
recs = [pos[i*14:(i+1)*14] for i in range(32)]

def parse(p0, p1, pres, tzmode, mant_msb, bias):
    """-> (vec or None, consumed_to, ok_width)"""
    p = p0
    if pres:
        if gb(p, 1) == 0:
            return None, p + 1, True
        p += 1
    rd = gbm if mant_msb else (lambda q, n: gb(q, n))
    out = []
    for k in range(3):
        if p >= p1 + 24:
            return None, p, False
        if gb(p, 1) == 1:
            p += 1
            out.append(0.0)
            continue
        p += 1
        sign = gb(p, 1); p += 1
        exp = rd(p, 6); p += 6
        if tzmode == "raw4":
            tz = gb(p, 4); p += 4
        elif tzmode == "sib":
            tz = 0; i = 0
            while True:
                grp = gb(p, 8); p += 8
                tz |= (grp & 0x7F) << (7 * i); i += 1
                if not (grp & 1) or i >= 4:
                    break
        else:
            tz = 0
        if tz > 23:
            return None, p, False
        mant = rd(p, 23 - tz) if tz < 23 else 0
        p += 23 - tz
        e = exp - bias + 127
        if e < 0 or e > 255:
            return None, p, False
        val = struct.unpack("<f", struct.pack("<I", (sign << 31) | (e << 23) | mant))[0]
        if val != val or abs(val) >= 5e6:
            return None, p, False
        out.append(val)
    return out, p, True

res = []
for pres, tzmode, mant_msb, bias in itertools.product(
        (0, 1), ("raw4", "sib", "none"), (0, 1), (96, 63, 127)):
    okc = 0
    rows = []
    for k, r in enumerate(recs):
        p0, p1 = B + r[9], B + r[10] - 8
        vec, pend, okw = parse(p0, p1, pres, tzmode, mant_msb, bias)
        good = okw and pend == p1 and (vec is not None or pres)
        if good:
            okc += 1
        rows.append((k, vec, pend - p1))
    res.append((okc, pres, tzmode, mant_msb, bias, rows))
res.sort(key=lambda x: -x[0])
for okc, pres, tzmode, mant_msb, bias, rows in res[:8]:
    print("variant pres=%d tz=%-4s mantMSB=%d bias=%-3d -> exact %2d/32"
          % (pres, tzmode, mant_msb, bias, okc))

print("\nTOP variant per-rec (slack = end-region_end):")
for k, vec, slack in res[0][5]:
    print("  rec%-2d slack=%-4d %s" % (k, slack,
          ["%.3f" % v if isinstance(v, float) else v for v in vec] if vec[0] is not None else vec))
