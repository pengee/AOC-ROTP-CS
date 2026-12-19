#!/usr/bin/env python -I
"""r137 j9g: test the cont=bit15 (16-bit self-delimiting, little-endian groups) theory
on the j9 windows. Insight from @b13 hand-look: w71 window byte0 always 0x55, w74 0x56,
w68 0x54, w47 0x4D; and bytes read as LE u16 give chains 0x8055->0x0AB8->0x9200->0x9B40->0x0080
for rec6 = plausible quantized coordinate values (696645 ~ Verra-scale). Parse every j9
window as groups of [u16 LE][data 15b][cont=bit15] accumulating LSB-first; print per-window
value lists + consume-exactness census. Also try cont=bit7 (u8 SI) and header/gap windows.
"""
import re

M32 = 0xFFFFFFFF
B = 99867

def load():
    import os
    HERE = os.path.dirname(os.path.abspath(__file__))
    ROOT = os.path.dirname(HERE)
    data = open(os.path.join(HERE, "output", "p5_ch6_archive.bin"), "rb").read()
    LOG = os.path.join(ROOT, "ClientLogs", "x64dbg_TraceExecLogger_v81b_walk_ordinals.txt")
    def gb(p, n):
        b = (3887 + p) >> 3
        sh = (3887 + p) & 7
        v = int.from_bytes(data[b:b + 16], "little")
        return (v >> sh) & ((1 << n) - 1)
    leaves, started = [], False
    rx = re.compile(r"V81B LEAF nm=(-?\d+) cmd=(-?\d+) nx=(-?\d+) fl=(-?\d+) pA=(-?\d+) pB=(-?\d+)")
    for ln in open(LOG, "r", encoding="utf-8", errors="replace"):
        if not started:
            m2 = re.search(r"V81B HDR ar=(\w+) pos=(-?\d+) tot=(-?\d+)", ln)
            if m2 and int(m2.group(3)) == 123841:
                started = True
            continue
        if "V81B HDR" in ln:
            break
        m = rx.search(ln)
        if m:
            cmd, pA = int(m.group(2)), int(m.group(5))
            if (cmd & 0xFFFF) == 32 and (pA & M32) <= 123427:
                leaves.append(pA & M32)
    return gb, leaves

def chains(gb, start, w, group=16, contbit=15):
    """parse value chains until window consumed; returns (vals, bits_consumed, err)"""
    vals, p, end, sh, acc = [], start, start + w, 0, 0
    while p + group <= end:
        g = gb(p, group)
        cont = (g >> contbit) & 1
        acc |= (g & ((1 << contbit) - 1)) << sh
        sh += contbit
        p += group
        if not cont:
            vals.append(acc)
            acc, sh = 0, 0
    return vals, p - start, ("tail %d bits" % (end - p)) if p != end else "ok"

def main():
    gb, leaves = load()
    assert len(leaves) == 448, len(leaves)
    recs = [leaves[i * 14:(i + 1) * 14] for i in range(32)]
    print("=== j9 windows: cont=bit15 u16 chains ===")
    okc = 0
    for r in range(32):
        s = B + recs[r][9]
        w = recs[r][10] - 8 - recs[r][9]
        vals, used, err = chains(gb, s, w)
        if err == "ok":
            okc += 1
        flag = "" if err == "ok" else "  <-- " + err
        print("rec%-2d w=%-3d used=%-3d vals=%s%s" % (r, w, used, vals, flag))
    print("exact-consume: %d/32" % okc)

    print("\n=== header 162b at B: cont=15 chains ===")
    vals, used, err = chains(gb, B, 162)
    print(vals, used, err)
    print("=== header: cont=7 u8 chains ===")
    vals, used, err = chains(gb, B, 162, 8, 7)
    print(vals, used, err)

    print("\n=== trailer 48b after j13 (rec0..7): cont=15 chains ===")
    for r in range(8):
        s = B + recs[r][13] + 32
        vals, used, err = chains(gb, s, 48)
        print("rec%-2d %s %s" % (r, vals, err))

if __name__ == "__main__":
    main()
