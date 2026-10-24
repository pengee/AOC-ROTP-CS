# r30: systematic block-header x handle-encoding sweep across the 3 pawn deltas.
# A combo WINS only if every record consumes the content EXACTLY (multi-record ok, len=0 = END).
import sys

D = r'D:/DEV/AOC/AOC-ROTP-CS/src/Debugging/output/'

def load(p):
    d = open(p, 'rb').read()
    bits = []
    for b in d:
        for i in range(8):
            bits.append((b >> i) & 1)
    bits.extend([0] * 128)  # pad so stray reads near the end never IndexError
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

BUNCHES = [('984', 67), ('985', 5150), ('986', 1508)]

print('=== first 40 bits of each bunch ===')
for name, C in BUNCHES:
    B = load(D + 'ch19_postinit_%s.bin' % name)
    print('%s: %s' % (name, s(B, 0, 40)))

def try_walk(B, content, hdr, hform, hmax):
    """returns (ok, records, endpos)"""
    pos = hdr
    recs = []
    guard = 0
    while pos < content and guard < 40:
        guard += 1
        if hform == 'sip':
            if pos + 8 > content: return (False, recs, pos)
            h, pos, _ = sip(B, pos)
        elif hform == 'serint':
            w = hmax.bit_length() - 1
            # fixed width = bits needed for hmax-1
            w = max(1, (hmax - 1).bit_length())
            if pos + w > content: return (False, recs, pos)
            h = rd(B, pos, w); pos += w
        if h == 0:
            # end marker? record with handle 0 -> treat as terminator, ok if it lands at content
            return (pos == content or pos == content - 0, recs + [('END', 0)], pos)
        if pos + 8 > content: return (False, recs, pos)
        L, p2, _ = sip(B, pos)
        if L == 0:
            return (False, recs, pos)
        if p2 + L > content: return (False, recs, pos)
        recs.append((h, L, p2))
        pos = p2 + L
    return (pos == content, recs, pos)

print()
print('=== sweep: hdr in 14..26, handle form in {SIP, SerInt(Max in 64,100,128,256,512,1032)} ===')
for name, C in BUNCHES:
    B = load(D + 'ch19_postinit_%s.bin' % name)
    wins = []
    for hdr in range(14, 27):
        for hform in ('sip', 'serint'):
            if hform == 'sip':
                ok, recs, end = try_walk(B, C, hdr, 'sip', 0)
                if ok and end == C:
                    wins.append(('hdr=%d SIP-handle' % hdr, recs))
            else:
                for hm in (64, 100, 128, 200, 256, 512, 1032):
                    ok, recs, end = try_walk(B, C, hdr, 'serint', hm)
                    if ok and end == C:
                        wins.append(('hdr=%d SerInt(Max=%d)' % (hdr, hm), recs))
    print('%s (content %d): %d winning combos' % (name, C, len(wins)))
    for tag, recs in wins[:8]:
        print('   WIN %s : %s' % (tag, [(h, l) for h, l, _ in recs]))

print()
print('=== 986 full record list under hdr=18 SerInt(128) (rec0 fits, need the rest) ===')
B = load(D + 'ch19_postinit_986.bin')
pos = 18
for i in range(10):
    h = rd(B, pos, 7); pos += 7
    L, p2, cs = sip(B, pos)
    print('  rec%d: h=%d len=%d at [%d..%d) chunks=%s' % (i, h, L, p2, p2 + L, cs))
    if L == 0 or p2 + L > 1508:
        print('  -> stop (h=%d L=%d); unconsumed from %d: %s' % (h, L, p2, s(B, p2, 80)))
        break
    pos = p2 + L
