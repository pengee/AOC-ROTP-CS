# G2 step 2a (2026-11-08): decode the ch77 design-actor window block TOPOLOGY from the
# captured probe content bits (Ch77ReplyProbe Initial||Final, the merged 9698-bit stream the
# client parses as ONE content-block stream). Independent of the C# reader's per-field model:
# enumerates the session-form NetGUIDs (ServerId 60 / Randomizer 0x6EE87EE4) and decodes the
# two tail blocks whose payload SIPs self-describe. Findings -> docs/plans/PLAN - Generative
# Emission Conversion.md (G2) + docs/STATUS.md round 65.
import re, base64
SRC = r'D:/DEV/AOC/AOC-ROTP-CS/src/Aoc.GameServer/Protocol/Emit/Ch77ReplyProbe.cs'
src = open(SRC, encoding='utf-8').read()
def grab(v):
    m = re.search(v + r'.*?Convert\.FromBase64String\(\s*((?:"[A-Za-z0-9+/=]*"\s*\+?\s*)+)\)', src, re.S)
    return base64.b64decode(''.join(re.findall(r'"([A-Za-z0-9+/=]*)"', m.group(1))))
init, fin = grab('Initial'), grab('Final')
S = ''.join('1' if (b >> i) & 1 else '0' for b in init for i in range(8))
S = S[:2793] + ''.join('1' if (b >> i) & 1 else '0' for b in fin for i in range(8))[:6905]
N = len(S)
def rd(p, n):
    v = 0
    for i in range(n):
        if p + i < N and S[p + i] == '1': v |= 1 << i
    return v
def sip(p):
    v = 0; sh = 0
    while p < N:
        c = rd(p + 1, 7); p += 8; v |= c << sh; sh += 7
        if S[p - 8] == '0': return v, p
    return None, p

# 1) session-form guid references (obj|60|0x6EE87EE4), the component/actor ids.
srv = ''.join(str((60 >> i) & 1) for i in range(32))
rnd = ''.join(str((0x6EE87EE4 >> i) & 1) for i in range(32))
pat = srv + rnd
print('merged bits:', N)
print('session-form guid objects (bit pos -> obj):')
pos, start = [], 0
while True:
    i = S.find(pat, start)
    if i < 0: break
    obj = rd(i - 64, 64)
    print('   @%5d obj=%d' % (i - 64, obj)); start = i + 1

# 2) the two tail blocks with self-describing payload SIPs (bit-exact header decode).
print('\ntail-block header decode:')
for label, gs, cls_off, pstart, plen, pend in [
        ('602 stat delta', 5890, None, 6035, 1563, 7598),
        ('958 ULevelingComponent map', 7600, 7730, 7875, 1823, 9698)]:
    obj = rd(gs, 64); srvv = rd(gs + 64, 32); rndv = rd(gs + 96, 32)
    cls = ('0x%016X' % rd(cls_off, 64)) if cls_off else '-'
    print('  %s: sub=%d|%d|0x%X class=%s payload %d..%d (len %d) EOF=%s' %
          (label, obj, srvv, rndv, cls, pstart, pend, plen, pend == N))

# 3) no MapEntryWriter-form design-map entries anywhere (the A/B 73-bit prefixes).
PRE_A = '0110010101100100101110110011001101011100111100100100010000100000100000000'
PRE_B = '0011011110011010101000011011000001110111111001101110001011000010100000000'
def in_fam(v): return 0x5429000000000000 <= v <= 0x542A000000000000
hits = sum(1 for p in range(N - 97) if in_fam(rd(p, 64)) and S[p + 64:p + 64 + 73] in (PRE_A, PRE_B))
print('\nMapEntryWriter-form A/B design-map entries in the whole ch77 window:', hits)
print('=> the ch77 LevelingComponent map payload is a DIFFERENT representation from the')
print('   window-B root-blob maps; MapEntryWriter serves G4 (window B), not G2 (ch77).')
