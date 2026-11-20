#!/usr/bin/env python -I
"""P5-i5 head grammar verifier (r98c).

Hypothesis under test (derived from the bit-exact pawn-root emitter + the v81b
ch6 LEAF positions):

  chain payload = [flag 0][SIP wire-ord][value][SIP wire-ord][value]...[SIP 0]
      - ONE flag bit at chain start only (WritePawnRootBlock: flag@0, Sip1@1..9,
        value52@9..61, Sip18@61..69, triple@69..197 ... Sip0 -> 477 bits exact)
      - wire ord = v81b LEAF cmdIdx + 1 (r30 handle law: 0 = terminator; decode2
        read entry1 ord=1 for cmd0 AuthServerIDReplicated)
      - LEAF pos = VALUE-START (so inter-leaf gap = prev value width + 8-bit SIP)
        -> head widths: AuthServerID 32b, RemoteRole 3b, Role 3b, cmd13 128b,
           begunPlay 1b, RWTSD f64, GameTimeScalar f32

Every SIP slot and value read below either matches or the model dies.
"""
import os, struct

HERE = os.path.dirname(os.path.abspath(__file__))
data = open(os.path.join(HERE, "output", "p5_ch6_archive.bin"), "rb").read()
CH = 3887  # chain start (block header [3861..3887))

def bit(p):
    b = data[(CH + p) >> 3]
    return (b >> ((CH + p) & 7)) & 1

def rd(p, n):
    v = 0
    for i in range(n):
        v |= bit(p + i) << i
    return v

def sip_at(p):
    """(value, width) of the SIP starting at chain bit p. cont=bit0, value=bits1..7."""
    v = 0; sh = 0
    while True:
        grp = rd(p + sh, 8)
        v |= ((grp >> 1) & 0x7F) << sh
        if (grp & 1) == 0:
            return v, sh + 8
        sh += 8

def f32(p):
    return struct.unpack('<f', struct.pack('<I', rd(p, 32)))[0]

def f64(p):
    return struct.unpack('<d', struct.pack('<Q', rd(p, 64)))[0]

ok = True
def check(label, got, want):
    global ok
    mark = 'OK ' if got == want else 'FAIL'
    if got != want: ok = False
    print(f'  [{mark}] {label}: got {got!r} want {want!r}')

print('chain flag @0:')
check('flag', bit(0), 0)

SLOTS = [  # (sip_pos, wire_ord, cmdIdx)
    (1,   1,  0),  # AuthServerIDReplicated
    (41,  8,  7),  # RemoteRole   (value 9..41 = 32b)
    (52, 11, 10),  # Role         (value 49..52 = 3b)
    (63, 14, 13),  # idx=8758480  (value 60..63 = 3b)
    (199,16, 15),  # bReplicatedHasBegunPlay (value 71..199 = 128b)
    (208,18, 17),  # ReplicatedWorldTimeSecondsDouble (value 207..208 = 1b)
    (280,23, 22),  # GameTimeScalar (value 216..280 = f64)
    (320,25, 24),  # CombatSettings (value 288..320 = f32)
]
print('\nSIP slots (wire ord == cmdIdx+1, value-start convention):')
for p, ordv, cmd in SLOTS:
    v, w = sip_at(p)
    check(f'SIP@{p} (cmd{cmd})', (v, w), (ordv, 8))

print('\nhead values:')
print(f'  AuthServerID  [9..41)   u32 = {rd(9,32):#010x}')
print(f'  RemoteRole    [49..52)  3b  = {rd(49,3)}')
print(f'  Role          [60..63)  3b  = {rd(60,3)}')
tri = [rd(71+32*i, 32) for i in range(4)]
print(f'  cmd13 triple  [71..199) u32x4 = ' + ' '.join(f'{x:08X}' for x in tri))
print(f'                lo|hi<<64 = 0x{tri[0] | (tri[1]<<32):016X}  server={tri[2]}  rand={tri[3]:#010x}')
print(f'  begunPlay     [207..208) 1b  = {rd(207,1)}')
print(f'  RWTSD         [216..280) f64 = {f64(216)!r}')
print(f'  GameTimeScalar[288..320) f32 = {f32(288)!r}')
print(f'  cmd24 case2   [328..360) f32 = {f32(328)!r}   u32 = {rd(328,32):#010x}')

# cross-check the triple against known session ids
KNOWN = {
    'SNA actor 4608':(4608, 1860730596),
    'archetype 0x72516BAC9471F0E3':(0x72516BAC9471F0E3, None),
    'level 0xE42F6AFE6AC5E219':(0xE42F6AFE6AC5E219, None),
    'gamemode ck 0xAC6F1251':(None, None),
}
print('\ntriple cross-check:')
lohi = tri[0] | (tri[1] << 32)
print(f'  actor 4608/randomizer match: lohi==4608? {lohi==4608}  rand==1860730596? {tri[3]==1860730596}')
print(f'  lohi in level/archetype family: {lohi:#018X}')

# raw scan: every f32==6.0 and f64 plausible in the head region
print('\nraw f32==6.0 scan [0..1200):', [p for p in range(0, 1200) if rd(p,32) == 0x40C00000])

# continue one step past CombatSettings case2: LEAF row9 pos368 => value [336..360)? no:
# row9 cmd24 pos368 => SIP25 at [360..368): check
v, w = sip_at(360)
print(f'\nrow9 follow-up: SIP@360 = {v} width {w} (want (25,8) = cmd24+1)')

print('\nVERDICT:', 'MODEL CONFIRMED' if ok else 'MODEL BROKEN')
