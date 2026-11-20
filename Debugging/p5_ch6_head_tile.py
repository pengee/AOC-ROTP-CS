#!/usr/bin/env python -I
"""P5-i5 head tiler (r98c): tile the ch6 GameState walk chain's HEAD region with the
engine-type width model, anchored on the two hard float reads (6.0f at chain bits 288
and (candidate) 328) and the v81b LEAF/CNTB anchor set.

Grammar (bit-exact vs the working pawn-root emitter): entry = [flag 0][SIP ordinal]
[SerializeItem]. SIP groups of 8 bits: bit0 = continuation, bits 1..7 = value LSB-first.
Ordinals: 1..17 = engine/base props (AActor bools, ReplicatedMovement, roles, GUIDs,
AGameStateBase), 18..33 = the AoC + BP props (v78 map).

Width model candidates per ordinal class (from the SDK types + UE net serialization):
  bool          -> 1
  enum byte     -> {8 raw, 1..3 SIP groups}
  FGuid triple  -> {128 raw, 129 with bHasObject, var}
  RepMovement   -> {128, 136} (capture region [71..207) = 136 bits)
  float         -> {32 raw}
  double        -> {64 raw}
Search: DFS over ambiguous widths for ordinals 1..23, require the float64 anchor
(6.0) to sit at 288 and entry 23's float at [320..360) band, and require the
terminator-or-next-entry lands on the v81b CNTB anchors.
"""
import sys, struct

data = open('Debugging/output/p5_ch6_archive.bin', 'rb').read()
N = len(data) * 8
CH = 3887

def bit(p):
    return (data[p >> 3] >> (p & 7)) & 1

def rd(p, n):
    v = 0
    for i in range(n):
        v |= bit(p + i) << i
    return v

def sip_at(p):
    v = 0; sh = 0
    while True:
        grp = rd(p + sh, 8)
        v |= ((grp >> 1) & 0x7F) << sh
        if (grp & 1) == 0:
            return v, sh + 8
        sh += 8

def f32(p):
    import struct
    return struct.unpack('<f', struct.pack('<I', rd(p, 32)))[0]

# ordinal -> list of candidate value widths
BOOL = [1]
TYPES = {
    1:  BOOL,            # bIsPromotingReplicated
    2:  BOOL,            # bIsLightweightProxyReplicated
    3:  BOOL,            # bReplicateMovement
    4:  BOOL,            # bHidden
    5:  BOOL,            # bTearOff
    6:  BOOL,            # bCanBeDamaged
    7:  BOOL,            # bReplicates
    8:  [128, 136, 137], # ReplicatedMovement
    9:  [8, 2, 3],       # RemoteRole enum byte
    10: [128, 129],      # Owner FGuid
    11: [8, 2, 3],       # Role
    12: [8, 2, 3],       # NetDormancy
    13: [128, 129],      # Instigator
    14: [128, 129],      # GameModeClass
    15: [128, 129],      # SpectatorClass
    16: BOOL,            # bReplicatedHasBegunPlay
    17: [64],            # ReplicatedWorldTimeSecondsDouble
    22: [32],            # GameTimeScalar (anchor float @288)
    23: [32],            # GameTimeNightAccelerationScalar
}
SEQ = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 22, 23]

# anchors from v81b: CNTB (pos, idx): (49,7),(60,15),(71,18),(207,20),(216,22),(288,27),(328,30)
# LEAF value-start candidates: 9, 49, 60, 71, 207, 216, 288
results = []
def walk():
    def go(k, p, trace):
        if k == len(SEQ):
            results.append((p, list(trace)))
            return
        o = SEQ[k]
        fl = bit(CH + p)
        if fl != 0:
            return
        got, sw = sip_at(CH + p + 1)
        if got != o:
            return
        vstart = p + 1 + sw
        for w in TYPES[o]:
            if o in (22, 23) and rd(CH + vstart, 32) != 0x40C00000:
                continue
            if o == 17 and not (1000.0 < struct.unpack('<d', struct.pack('<Q', rd(CH + vstart, 64)))[0] < 1e8):
                continue
            trace.append((o, p, sw, vstart, w, rd(CH + vstart, min(w, 128)) if w <= 128 else 0))
            go(k + 1, vstart + w, trace)
            trace.pop()
    go(0, 0, [])

walk()
print('solutions:', len(results))
seen = set()
for pend, tr in results[:40]:
    key = tuple(t[0:2] for t in tr) + (pend,)
    if key in seen: continue
    seen.add(key)
    print(f'--- end@{pend} ---')
    for (o, p, sw, vs, w, val) in tr:
        extra = ''
        if o == 17:
            import struct
            d = struct.unpack('<d', struct.pack('<Q', rd(CH + vs, 64)))[0]
            extra = f' double={d}'
        print(f'  ord{o:<3} flag@{p:<4} sip{sw}b value@{vs:<4} w={w:<4} val={val:#x}{extra}')
