# r32: (a) scan all three pawn deltas for the ability-family low word F10F73BC at any bit offset
# (b) properly walk the 986's post-rec0 region (bits 674..1508) with [packed h][packed len] records
import sys

D = r'D:/DEV/AOC/AOC-ROTP-CS/src/Debugging/output/'

def load(p):
    d = open(p, 'rb').read()
    bits = []
    for b in d:
        for i in range(8):
            bits.append((b >> i) & 1)
    bits.extend([0] * 256)
    return bits

def rd(B, pos, n):
    v = 0
    for i in range(n):
        v |= B[pos + i] << i
    return v

def sip(B, pos):
    val = 0; sh = 0; cs = []
    while True:
        cont = B[pos]; pos += 1
        c = rd(B, pos, 7); pos += 7
        cs.append(c); val |= c << sh; sh += 7
        if not cont:
            return val, pos, cs

def s(B, pos, n):
    return ''.join(str(B[pos + i]) for i in range(n))

print('=== (a) ability-family guid scans (low32 = F10F73BC, and the full known guids) ===')
KNOWN = {
    'QuickWit 0x0EF0111DF10F73BC': 0x0EF0111DF10F73BC,
    'sprint/dodge 0x2EF0121DF10F73BC': 0x2EF0121DF10F73BC,
    'end 0x10E36381F10F73BC': 0x10E36381F10F73BC,
}
for name, C in [('984', 67), ('985', 5150), ('986', 1508)]:
    B = load(D + 'ch19_postinit_%s.bin' % name)
    print('%s (content %d):' % (name, C))
    # the low-32 pattern scan at every bit offset
    pat = 0xF10F73BC
    pb = [(pat >> i) & 1 for i in range(32)]
    hits = [off for off in range(0, C - 32) if all(B[off + i] == pb[i] for i in range(32))]
    print('  F10F73BC hits:', hits)
    for kn, kg in KNOWN.items():
        gb = [(kg >> i) & 1 for i in range(64)]
        gh = [off for off in range(0, C - 64) if all(B[off + i] == gb[i] for i in range(64))]
        if gh:
            print('  %s at:' % kn, gh)

print()
print('=== (b) the 986 tail walk from 674 (the [107][633] record ends at 674) ===')
B = load(D + 'ch19_postinit_986.bin')
C = 1508
pos = 674
for i in range(14):
    if pos >= C:
        print('  clean end at %d/%d' % (pos, C)); break
    h, p1, cs = sip(B, pos)
    if h == 0:
        print('  tail rec%d: handle 0 (END) at %d, remaining %d bits: %s' % (i, pos, C - p1, s(B, p1, min(40, C - p1))))
        break
    L, p2, cs2 = sip(B, p1)
    fits = p2 + L <= C
    print('  tail rec%d: h=%d len=%d bits[%d..%d) fits=%s head=%s' % (i, h, L, p2, p2 + L, fits, s(B, p2, 48)))
    if not fits or L == 0:
        print('    -> stop (bad len); raw at %d: %s' % (p1, s(B, p1, 64)))
        break
    pos = p2 + L
print('  ended at %d of %d' % (pos, C))
if pos < C:
    print('  unconsumed: %s' % s(B, pos, min(120, C - pos)))
