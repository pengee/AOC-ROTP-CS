# G2 step 1 (2026-11-08): extract the FULL 73-bit design-map group prefixes + the
# 16 bard map entries, re-deriving the r53-C chain from the fixture bits.
# Entry form (r53): [guid 64 raw LSB-first][73-bit CONSTANT type prefix per group]
# [value tail: A = 16-bit rank / B = 0 (key-only) or 32-bit].
# Window B (ch3 993-996) = PlayerConfigWindowProbe fragments 5..9 concatenated; the
# map chain rides inside the 9,544-bit ACTOR root block (payload start 3609).
import struct, re, base64

SRC = r'D:/DEV/AOC/AOC-ROTP-CS/src/Aoc.GameServer/Protocol/Emit/PlayerConfigWindowProbe.cs'
txt = open(SRC, encoding='utf-8').read()
blobs = []
for m in re.finditer(r'FromBase64String\((.*?)\)\s*;?', txt, re.S):
    parts = re.findall(r'"([A-Za-z0-9+/=]*)"', m.group(1))
    if parts: blobs.append(base64.b64decode(''.join(parts)))
winB = b''.join(blobs[5:9])
N = len(winB) * 8
S = ''.join('1' if (b >> i) & 1 else '0' for b in winB for i in range(8))
print('window B bits:', N)

def rd(p, n):
    v = 0
    for i in range(n):
        if p + i < N and S[p + i] == '1': v |= 1 << i
    return v

def rstr(p, n):
    return ''.join(S[p + i] if p + i < N else '?' for i in range(n))

QUICKWIT = 6064629885900499588

def in_family(v):
    return 0x5429000000000000 <= v <= 0x542A000000000000

# 1) bootstrap A: the Quick Wit guid occurrence + its 73 trailing bits
qw_positions = [p for p in range(N - 73) if rd(p, 64) == QUICKWIT]
print('Quick Wit guid64 positions:', qw_positions)
for p in qw_positions:
    print('  @%5d prefix73 = %s' % (p, rstr(p + 64, 73)))

# 2) vote the prefixes: every family-guid position, the following 73 bits
from collections import Counter
cands = Counter()
pos_by_pre = {}
for p in range(3609, 13153 - 97):
    if in_family(rd(p, 64)):
        pre = rstr(p + 64, 73)
        cands[pre] += 1
        pos_by_pre.setdefault(pre, []).append(p)
print('distinct 73-bit followers at family positions:', len(cands))
for pre, cnt in cands.most_common(8):
    print('  cnt=%2d %s  positions=%s' % (cnt, pre, pos_by_pre[pre][:20]))

PRE_A = '0110010101100100101110110011001101011100111100100100010000100000100000000'
PRE_B = '0011011110011010101000011011000001110111111001101110001011000010100000000'

def bits_to_int(bs):
    v = 0
    for i, c in enumerate(bs):
        if c == '1': v |= 1 << i
    return v

loA, hiA = bits_to_int(PRE_A[:64]), bits_to_int(PRE_A[64:])
loB, hiB = bits_to_int(PRE_B[:64]), bits_to_int(PRE_B[64:])
print('prefix A: low64=0x%016X hi9=0x%03X (%s)' % (loA, hiA, PRE_A[64:]))
print('prefix B: low64=0x%016X hi9=0x%03X (%s)' % (loB, hiB, PRE_B[64:]))

# 3) forward-walk the chain from the first map key
p, entries = 8758, []
while p + 64 + 73 <= 11238:
    g = rd(p, 64); pre = rstr(p + 64, 73)
    if not in_family(g): break
    if pre == PRE_A:
        v = rd(p + 137, 16); w = 153; kind = 'A'
    elif pre == PRE_B:
        if in_family(rd(p + 137, 64)):
            v = None; w = 137; kind = 'B0'
        else:
            v = rd(p + 137, 32); w = 169; kind = 'B32'
    else:
        break
    entries.append((p, kind, g, v))
    p += w
print('chain entries:', len(entries), 'end bit:', p, '(expect 11238)')
for i, (pp, kind, g, v) in enumerate(entries):
    print('  [%2d] @%5d %s guid=0x%016X (%d) value=%s' % (i, pp, kind, g, g, v))

print('bits before chain (8758-96..8758):', rstr(8758 - 96, 96))
print('bits after chain  (11238..+96)  :', rstr(11238, 96))
