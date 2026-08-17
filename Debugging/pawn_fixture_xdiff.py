#!/usr/bin/env python3
"""Quick structural analysis of the 12 pawn spawn fixtures (2026-08-15, T1).

Answers, from the byte files alone:
  1. Where do same-length channels differ (structure vs value regions)?
  2. What does ch78's V3 block region + post-V3 region look like bit-wise?

Bits are LSB-first within bytes (UE5 FBitReader semantics): bit i -> byte[i>>3] >> (i&7).
Output -> Debugging/output/pawn_xdiff_report.txt
"""
import os

BASE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "output")
GROUP_A = [78, 94, 111]          # 619 B / 4950 bits
GROUP_B = [90, 100, 101, 104, 108, 110]  # 646 B / 5167-ish bits


def load(ch):
    p = os.path.join(BASE, f"captured_pawn_spawn_reassembled_ch{ch}.bin")
    with open(p, "rb") as f:
        return f.read()


def bit(b, i):
    return (b[i >> 3] >> (i & 7)) & 1


def diff_runs(a, b, name):
    n = min(len(a), len(b)) * 8
    runs = []
    start = None
    for i in range(n):
        d = bit(a, i) ^ bit(b, i)
        if d and start is None:
            start = i
        elif not d and start is not None:
            runs.append((start, i))
            start = None
    if start is not None:
        runs.append((start, n))
    return runs


def hexdump_bits(b, lo, hi):
    """Dump bits [lo,hi) as (offset: bitstring LSB-first) rows of 64 bits."""
    out = []
    for row in range(lo, hi, 64):
        hi2 = min(row + 64, hi)
        bits = "".join(str(bit(b, i)) for i in range(row, hi2))
        # also show as bytes when byte aligned
        out.append(f"  @{row:5d} (+{hi2-row:3d}) {bits}")
    return "\n".join(out)


def main():
    rep = []
    rep.append("# Pawn fixture cross-diff (T1 quick analysis)")
    rep.append("")

    # 1. same-length diffs
    for chs in (GROUP_A, GROUP_B[:4]):
        rep.append(f"## Group {[c for c in chs]}")
        for x in range(len(chs)):
            for y in range(x + 1, len(chs)):
                a, b = load(chs[x]), load(chs[y])
                runs = diff_runs(a, b, f"{chs[x]}v{chs[y]}")
                total = sum(r[1] - r[0] for r in runs)
                rep.append(f"ch{chs[x]} vs ch{chs[y]}: len {len(a)}/{len(b)}, "
                           f"diff bits {total}, runs {len(runs)}")
                for s, e in runs[:40]:
                    rep.append(f"    [{s:5d}..{e:5d}) {e-s:4d}b")
                if len(runs) > 40:
                    rep.append(f"    ... +{len(runs)-40} more runs")
        rep.append("")

    # 2. ch78 region dumps
    b78 = load(78)
    rep.append("## ch78 SNA region (0..384) 3x128-bit GUIDs")
    rep.append(hexdump_bits(b78, 0, 384))
    rep.append("")
    rep.append("## ch78 transform+residual (384..807)")
    rep.append(hexdump_bits(b78, 384, 807))
    rep.append("")
    rep.append("## ch78 V3 blocks region (807..2656)")
    rep.append(hexdump_bits(b78, 807, 2656))
    rep.append("")
    rep.append("## ch78 post-V3 start (2600..3450)")
    rep.append(hexdump_bits(b78, 2600, 3450))

    out = os.path.join(BASE, "pawn_xdiff_report.txt")
    with open(out, "w") as f:
        f.write("\n".join(rep))
    print(f"wrote {out} ({len(rep)} lines)")


if __name__ == "__main__":
    main()
