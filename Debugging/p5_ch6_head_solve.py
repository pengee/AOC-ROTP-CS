#!/usr/bin/env python -I
"""P5-i5 head solver (r98c): find the SIP-header END positions for the expected
GameState walk ordinals by backward candidate scan (the r97 anchor-method core),
then derive value spans and check them against the SDK types.

GameState field space (v78/v79): h1 AuthServerIDReplicated, h7 RemoteRole, h9 Owner,
h10 Role, h15 bReplicatedHasBegunPlay, h16 RWTS(float), h17 RWTSD(double),
h18 MaxSiege, h19 GlobalPvpState, h20 bAllowCombatSprint, h21 bEnableCombatABTesting,
h22 GameTimeScalar, h23 NightScalar, h24 CombatSettings, h25 EstateIDToOwnerGuid,
h26 NodeIDToClientNodeData, h27 bVassalship, h28/29 Node*FastMap, h30/31 WarRewards,
h32 QuestCache, h33 ServiceConnectionFlags.
Entry = [flag 0][SIP ord][value]. A SIP candidate = 1..4 groups of [cont bit0][7 val
bits] whose decoded value == ord and which ENDS at the scan position.
"""
import struct

data = open('Debugging/output/p5_ch6_archive.bin', 'rb').read()
CH = 3887

def bit(p): return (data[(CH + p) >> 3] >> ((CH + p) & 7)) & 1
def rd(p, n):
    v = 0
    for i in range(n): v |= bit(p + i) << i
    return v

def sip_ends_for(ordv, maxpos=4000):
    """all (start, width) of SIPs whose END is in range and value == ordv"""
    out = []
    for end in range(2, maxpos):
        for groups in range(1, 4):
            start = end - 8 * groups
            if start < 1: continue
            v = 0; ok = True; cont = 1
            for g in range(groups):
                grp = rd(start + 8 * g, 8)
                v |= ((grp >> 1) & 0x7F) << (7 * g)
                cont = grp & 1
            if cont == 0 and v == ordv:
                # flag bit before start must be 0
                if bit(start - 1) == 0:
                    out.append((start - 1, 8 * groups))   # (flag pos, sip width)
    return out

EXPECTED = [1, 7, 10, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33]

cands = {}
for o in EXPECTED:
    cands[o] = sip_ends_for(o, 1600)

def f32(p): return struct.unpack('<f', struct.pack('<I', rd(p, 32)))[0]
def f64(p): return struct.unpack('<d', struct.pack('<Q', rd(p, 64)))[0]

# solve: choose one candidate per ordinal, monotone, with plausible value spans,
# maximizing plausibility. Value span of entry k = [end_k, flag_{k+1}) = flag_{k+1} - end_k
def solve():
    sols = []
    def go(k, last_end, chosen):
        if k == len(EXPECTED):
            sols.append(list(chosen)); return
        o = EXPECTED[k]
        for (flag, w) in cands[o]:
            if flag <= last_end: continue
            span = flag - last_end   # value bits of PREVIOUS entry (o_prev)
            if k > 0:
                po = EXPECTED[k-1]
                if not plausible(po, span): continue
            chosen.append((o, flag, w, flag + w))
            go(k + 1, flag + w, chosen)
            chosen.pop()
    # seed with ordinal 1 at flag 0
    for (flag, w) in cands[1]:
        if flag == 0:
            go(1, flag + w, [(1, flag, w, flag + w)])
    return sols

def plausible(o, bits):
    if o == 1:   return bits == 40           # AuthServerID: count8 + 32 zero (c=8 @49)
    if o in (7, 10, 19, 20, 21):   return 2 <= bits <= 9   # enum byte / bools
    if o == 15:  return bits == 1
    if o == 16:  return bits == 32
    if o == 17:  return bits == 64
    if o in (22, 23):  return bits == 32
    if o == 18:  return 2 <= bits <= 33      # int32 var/32
    if o in (24,):     return bits > 300     # CombatSettings 0x8B0 struct
    if o in (25, 28, 29, 32):  return bits > 20   # maps
    if o in (26,):     return bits > 300     # FFMap
    if o in (30, 31):  return bits > 20      # FLightweightWarRewardArray
    if o == 33:  return 2 <= bits <= 9       # uint16 var
    return True

sols = solve()
print('solutions:', len(sols))
for s in sols[:8]:
    print('---')
    for i, (o, flag, w, vend) in enumerate(s):
        nxt = s[i+1][1] if i + 1 < len(s) else None
        vb = (nxt - vend) if nxt else None
        extra = ''
        if o == 22 and nxt: extra = ' f=%r' % f32(vend)
        if o == 23 and nxt: extra = ' f=%r' % f32(vend)
        if o == 17 and nxt: extra = ' d=%r' % f64(vend)
        print(f'  h{o:<3} flag@{flag:<4} sip{w}b value@{vend} vb={vb}{extra}')
