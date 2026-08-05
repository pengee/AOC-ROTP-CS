#!/usr/bin/env python3
"""
Phase-0B: grammar-free chain-location scan over the replay.

The client's ch3 chain (seqs 954/955/956/957, bdbs 3545/1314/873/173) was read
by the client in ONE packet (PacketId 14289) with header sizes 51/49/49/49 bits.
Seq fields are SerializeInt(1024) = fixed 10-bit LSB-first patterns (proven by
the ch0 anchors). The spacing between consecutive seq fields is determined by
the KNOWN content sizes plus unknown header parts:

    d1 = 3545 + (hdr bits after 954's seq) + (hdr bits before 955's seq)
    d2 = 1314 + (hdr after 955) + (hdr before 956)
    d3 = 873  + (hdr after 956) + (hdr before 957)

The header terms sum to ~25..45 bits each, so we scan with generous windows and
report every full 4-seq chain found, its home packet, exact bit offset, and the
measured spacings (which constrain the header layout for Phase-0D).

Output: Debugging/output/chain_locate.txt
"""
from __future__ import annotations

import os
import struct
import sys

OUT = "Debugging/output/chain_locate.txt"
CANDIDATE_PATHS = [
    "src/Aoc.GameServer.Tests/Resources/replay_data.bin",
    "src/Aoc.Server/Resources/replay_data.bin",
]

# The target chain
SEQS = [954, 955, 956, 957]
BDB = [3545, 1314, 873, 173]
# header-term sums: hdr_after_seq[b] + hdr_before_seq[b+1], plausible range
# (3 partial flags + 9..16 ChName + 13 bdb) + (1+1+1+8..10 ChIndex +3) -> ~25..45
LO, HI = 20, 60
D_MIN = [BDB[i] + LO for i in range(3)]
D_MAX = [BDB[i] + HI for i in range(3)]


def load_rply(path):
    data = open(path, "rb").read()
    magic, version, count = struct.unpack_from("<III", data, 0)
    if magic != 0x52504C59 or version != 1:
        raise ValueError(f"bad magic {magic:#x} ver {version}")
    o = 34
    pkts = []
    for i in range(count):
        if o + 19 > len(data):
            break
        ts, raw_size, oseq, oack = struct.unpack_from("<IHHH", data, o); o += 10
        bsb, bbits = struct.unpack_from("<HH", data, o); o += 4
        hpkt, hsrv, ft = data[o], data[o + 1], data[o + 2]; o += 3
        jit, hist = struct.unpack_from("<HB", data, o); o += 3
        if raw_size == 0 or raw_size > 65000 or o + raw_size > len(data):
            break
        raw = data[o:o + raw_size]; o += raw_size
        pkts.append(dict(idx=i, raw=raw, seq=oseq, ack=oack, bsb=bsb, bbits=bbits,
                         hpkt=hpkt, hsrv=hsrv, ft=ft, jit=jit, hist=hist))
    return pkts


def serint10(value):
    """10-bit LSB-first SerializeInt(1024) bit pattern for value."""
    bits = []
    mask = 1
    accum = 0
    while mask + accum < 1024:
        bits.append(1 if (value & mask) else 0)
        if value & mask:
            accum |= mask
        mask <<= 1
    return bits


def match_at(bits, pos, pattern):
    for i, b in enumerate(pattern):
        if bits[pos + i] != b:
            return False
    return True


def bit_window(pkt, end_bits):
    nbits = len(pkt["raw"]) * 8
    bits = [(pkt["raw"][b] >> i) & 1 for b in range(len(pkt["raw"])) for i in range(8)]
    return bits[:end_bits]


def main():
    rply_path = None
    for p in CANDIDATE_PATHS:
        if os.path.isfile(p):
            rply_path = p
            break
    if rply_path is None:
        sys.exit("replay_data.bin not found at any candidate path")
    pkts = load_rply(rply_path)
    print(f"replay: {rply_path}  packets={len(pkts)}")

    pats = [serint10(s) for s in SEQS]
    lines = []
    found = []
    # Within-packet scan first: the chain should be fully inside one packet.
    for pkt in pkts:
        if pkt["bbits"] <= 0:
            continue
        bits = bit_window(pkt, min(pkt["bsb"] + pkt["bbits"], len(pkt["raw"]) * 8))
        n = len(bits)
        # positions of the 954 pattern (first seq)
        p0s = [i for i in range(0, n - len(pats[0])) if match_at(bits, i, pats[0])]
        for p0 in p0s:
            # find p1 in [p0+d1min, p0+d1max]
            for p1 in range(p0 + D_MIN[0], min(p0 + D_MAX[0], n - len(pats[1]))):
                if not match_at(bits, p1, pats[1]):
                    continue
                d1 = p1 - p0
                for p2 in range(p1 + D_MIN[1], min(p1 + D_MAX[1], n - len(pats[2]))):
                    if not match_at(bits, p2, pats[2]):
                        continue
                    d2 = p2 - p1
                    for p3 in range(p2 + D_MIN[2], min(p2 + D_MAX[2], n - len(pats[3]))):
                        if not match_at(bits, p3, pats[3]):
                            continue
                        d3 = p3 - p2
                        found.append((pkt["idx"], pkt["seq"], pkt["bsb"], pkt["bbits"],
                                      p0, d1, d2, d3))
                        break
    lines.append(f"# replay: {rply_path} packets={len(pkts)}")
    lines.append(f"# chain {SEQS} spacings d1 in [{D_MIN[0]},{D_MAX[0]}] "
                 f"d2 in [{D_MIN[1]},{D_MAX[1]}] d3 in [{D_MIN[2]},{D_MAX[2]}]")
    lines.append(f"# full 4-seq chains found: {len(found)}")
    for (idx, oseq, bsb, bbits, p0, d1, d2, d3) in found:
        lines.append(f"  pkt idx={idx} origSeq={oseq} BunchStartBit={bsb} BunchBits={bbits} "
                     f"chainBit={p0} (abs {bsb + p0}) d1={d1} d2={d2} d3={d3}")
        # header-term sums derived from the measured spacings:
        lines.append(f"    -> hdr_after_954+hdr_before_955={d1 - 3545}  "
                     f"hdr_after_955+hdr_before_956={d2 - 1314}  "
                     f"hdr_after_956+hdr_before_957={d3 - 873}")
    if not found:
        lines.append("  (none) -- fall back to cross-packet scan or 2-seq probes")

    text = "\n".join(lines)
    with open(OUT, "w", encoding="utf-8", newline="\n") as fh:
        fh.write(text + "\n")
    print(text)
    print(f"wrote {OUT}")


if __name__ == "__main__":
    main()
