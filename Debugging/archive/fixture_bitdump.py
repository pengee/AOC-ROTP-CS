#!/usr/bin/env python
"""Dump fixture bits in LSB-first byte order around the post-SNA region
(4100..4700) so we can walk the block structure by hand against the
capture client's logged reads (10341528 @?, 10341532 @4592, and the
SNA actor 10341530 @3545)."""
data = open("src/Aoc.Server/Resources/captured_pc_spawn_reassembled.bin", "rb").read()

def bit(i): return (data[i>>3] >> (i&7)) & 1

def dumpbits(a, b, label):
    print(f"--- {label} bits {a}..{b} (LSB-first rows, MSB-left) ---")
    for s in range(a, b, 32):
        e = min(s+32, b)
        row = "".join(str(bit(i)) for i in range(s, e))
        print(f"{s:6d}: {row}")

# Header of the region: residual tail + block start candidates
dumpbits(4096, 4352, "post-residual/block0")
dumpbits(4550, 4685, "block3 (10341532 area)")

# Also decode 128-bit GUID windows at the two candidate anchors with hex LSB
def guid_at(pos):
    def u32(p): 
        v = 0
        for k in range(32): v |= bit(p+k) << k
        return v
    lo = u32(pos); hi = u32(pos+32); srv = u32(pos+64); rnd = u32(pos+96)
    return (lo | (hi<<32), srv, rnd)

print("\ncandidate window decodes:")
for p in (4128, 4140, 4142, 4144, 4592):
    print(f"  @{p}: {guid_at(p)}")
