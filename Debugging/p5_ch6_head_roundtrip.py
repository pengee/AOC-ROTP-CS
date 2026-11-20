#!/usr/bin/env python -I
"""P5-i5 head round-trip proof (r99).

Re-encode the ch6 capture chain head [0..368) through the EXACT bit-op sequence that
GameStateRootBlockEmitter.WriteGameStateRootBlock will use (python mirror of
Ue5BitWriter.WriteBits/WriteSip), with the capture's own field values, and bit-diff
against the capture. Expect 0 diff -> the C# emitter is proven capture-exact over the
head; in production only the RWTSD 64 bits (bits 216..280) deviate (our session clock).

Capture head map (verified by p5_ch6_head_verify2.py; wire ord = v81b CNTB idx+1):
  flag 0 | SIP1  + u32 0 (AuthServerIDReplicated)
         | SIP8  + 3b 1  (RemoteRole)
         | SIP16 + 3b 4  (Role - AOC ERole constant)
         | SIP19 + 128b static triple 0xF417B1429E1749E1|0|0 (GameMode = AoCGameModeBaseBP_C)
         | SIP21 + 1b 1  (bReplicatedHasBegunPlay)
         | SIP23 + f64   (ReplicatedWorldTimeSecondsDouble = 1593462.4625891969)
         | SIP28 + f32 6.0 (GameTimeScalar)
         | SIP30 + f32 6.0 (GameTimeNightAccelerationScalar)
         | SIP0  (terminator - ours; capture continues into ord33 CombatSettings interior)
"""
import os, struct

HERE = os.path.dirname(os.path.abspath(__file__))
data = open(os.path.join(HERE, "output", "p5_ch6_archive.bin"), "rb").read()
CH = 3887

def bit(p):
    return (data[(CH + p) >> 3] >> ((CH + p) & 7)) & 1

def rd(p, n):
    v = 0
    for i in range(n):
        v |= bit(p + i) << i
    return v

# ── writer mirror (Ue5BitWriter semantics: LSB-first within WriteBits; SIP cont=bit0) ──
out = bytearray(64)
pos = 0
def wbits(value, n):
    global pos
    for i in range(n):
        b = (value >> i) & 1
        out[pos >> 3] |= b << (pos & 7)
        pos += 1

def wsip(value):
    while True:
        nb = (value & 0x7F) << 1
        value >>= 7
        if value > 0:
            nb |= 1
        wbits(nb, 8)
        if value == 0:
            return

cap_rwtsd = rd(216, 64)

wbits(0, 1)                                   # chain flag
wsip(1);  wbits(0, 32)                        # AuthServerIDReplicated
wsip(8);  wbits(1, 3)                         # RemoteRole
wsip(16); wbits(4, 3)                         # Role
wsip(19)                                      # GameMode static triple
wbits(0x9E1749E1, 32); wbits(0xF417B142, 32); wbits(0, 32); wbits(0, 32)
wsip(21); wbits(1, 1)                         # bReplicatedHasBegunPlay
wsip(23); wbits(cap_rwtsd, 64)                # RWTSD (capture value for the round-trip)
wsip(28); wbits(0x40C00000, 32)               # GameTimeScalar 6.0f
wsip(30); wbits(0x40C00000, 32)               # GameTimeNightAccelerationScalar 6.0f
wsip(0)                                       # terminator

print(f're-encoded {pos} bits (expected 368)')
assert pos == 368, pos

diffs = [i for i in range(pos) if bit(i) != ((out[i >> 3] >> (i & 7)) & 1)]
print(f'bit-diff vs capture head [0..368): {len(diffs)} diff(s)', end='')
print(f' at {diffs[:20]}' if diffs else '  -> ZERO')

# also confirm what the production deviation would be: only the RWTSD slot
if diffs and all(216 <= d < 280 for d in diffs):
    print('  (deviation confined to the RWTSD slot - production-legal)')
