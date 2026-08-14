#!/usr/bin/env python
"""Scan the capture fixture for the capture-session GUIDs to pin where the
post-SNA reads (10341528, 10341532) occur vs the walker's block-0 decode
(169435597217). LSB-first bit stream; 128-bit IntrepidNetGuid = 4x uint32 LSB-first.
"""
import sys

path = "src/Aoc.Server/Resources/captured_pc_spawn_reassembled.bin"
data = open(path, "rb").read()
NB = len(data) * 8
print(f"fixture: {len(data)} bytes = {NB} bits")

def bit(i):
    return (data[i >> 3] >> (i & 7)) & 1

def bits_at(pos, n):
    v = 0
    for k in range(n):
        v |= bit(pos + k) << k
    return v

def guid_at(pos):
    lo = bits_at(pos, 32); hi = bits_at(pos + 32, 32)
    srv = bits_at(pos + 64, 32); rnd = bits_at(pos + 96, 32)
    return (lo | (hi << 32), srv, rnd)

def guid_bytes(o, s, r):
    # LSB-first per uint32, bit 0 = LSB of first byte
    import struct
    out = []
    for v in (o & 0xFFFFFFFF, (o >> 32) & 0xFFFFFFFF, s, r):
        for b in range(4):
            out.append((v >> (8 * b)) & 0xFF)
    return bytes(out)

targets = {
    "10341528/60/1860730596": (10341528, 60, 1860730596),
    "10341530/60/1860730596": (10341530, 60, 1860730596),
    "10341532/60/1860730596": (10341532, 60, 1860730596),
    "169435597217/983040/532217856": (169435597217, 983040, 532217856),
}

# byte-aligned candidates
for name, (o, s, r) in targets.items():
    pat = guid_bytes(o, s, r)
    hits = []
    from_pos = 0
    while True:
        i = data.find(pat, from_pos)
        if i < 0: break
        hits.append(i)
        from_pos = i + 1
    bit_hits = [h * 8 for h in hits]  # byte-aligned only
    # bit-unaligned scan in the interesting range 3545..4864
    uhits = []
    for p in range(3545, NB - 127):
        if guid_at(p) == (o, s, r):
            uhits.append(p)
    print(f"{name}:")
    print(f"  byte-aligned at bytes {hits} (bits {bit_hits})")
    print(f"  bit-unaligned in 3545..{NB}: {uhits[:20]}")

# Dump raw hex around 4013..4266 and 4706..4835 for manual reference
def hexdump(bit_a, bit_b, label):
    print(f"--- {label} bits {bit_a}..{bit_b} ---")
    # print bytes that contain the range, LSB-first per byte as hex
    b0 = bit_a // 8; b1 = (bit_b + 7) // 8
    line = ""
    for i in range(b0, b1):
        line += f"{data[i]:02X} "
        if (i - b0) % 16 == 15:
            print(f"  {b0 + (i-b0)-15:5d}: {line}")
            line = ""
    if line:
        print(f"  {b1-( (b1-b1)%16 ) if False else b0 + ((b1-b0)//16)*16:5d}: {line}")

hexdump(3929, 4126, "transform+residual")
hexdump(4126, 4372, "walker block0-1")
hexdump(4706, 4835, "walker block5")
