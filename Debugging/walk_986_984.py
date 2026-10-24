# r30: full multi-record walk of the 986 (1,508b) + re-walk 984 (67b) with header variants
import sys

def load(p):
    d = open(p, 'rb').read()
    bits = []
    for b in d:
        for i in range(8):
            bits.append((b >> i) & 1)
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

D = r'D:/DEV/AOC/AOC-ROTP-CS/src/Debugging/output/'

print('################ 986 (content 1508) full walk ################')
B = load(D + 'ch19_postinit_986.bin')
CONTENT = 1508
pos = 0
print('block hdr bits [0..26):', s(B, 0, 26))
# records from bit 18 (ActorRootNoRepLayout hdr) with [SerInt(128) h][SIP len]
pos = 18
rec = 0
while pos < CONTENT - 7 and rec < 12:
    h = rd(B, pos, 7); pos += 7
    L, p2, cs = sip(B, pos)
    if L == 0:
        print('rec%d: h=%d len=0 (END?) at +%d' % (rec, h, pos - 7))
        break
    if p2 + L > CONTENT:
        print('rec%d: h=%d len=%d OVERRUNS (p2=%d, CONTENT=%d) remaining raw=%s'
              % (rec, h, L, p2, CONTENT, s(B, p2, 48)))
        break
    print('rec%d: h=%3d len=%4d bits[%4d..%4d) head=%s'
          % (rec, h, L, p2, p2 + L, s(B, p2, 64)))
    pos = p2 + L
    rec += 1
print('walk ended at bit %d of %d (unconsumed %d)' % (pos, CONTENT, CONTENT - pos))
if pos < CONTENT:
    print('unconsumed raw:', s(B, pos, min(96, CONTENT - pos)))

print()
print('################ 984 (content 67) re-walk ################')
B = load(D + 'ch19_postinit_984.bin')
C = 67
print('all 67 bits:', s(B, 0, 67))
print()
for hdr in (18, 19, 20, 21, 22, 24, 26):
    if hdr + 7 > C:
        break
    h = rd(B, hdr, 7)
    p = hdr + 7
    # try SIP len
    try:
        L, p2, cs = sip(B, p)
        print('hdr=%2d: h=%3d (7b) SIP@%d=%d chunks%s ends@%d -> fits? %s'
              % (hdr, h, p, L, cs, p2, p2 + L <= C))
    except Exception as e:
        print('hdr=%2d: h=%3d sip fail %s' % (hdr, h, e))
print()
# alt: maybe 984 = [hdr][SIP handle][SIP len]...
for hdr in (18, 19, 20, 21, 22, 24, 26):
    try:
        h, p1, _ = sip(B, hdr)
        L, p2, _ = sip(B, p1)
        print('SIPform hdr=%2d: h=%d len=%d ends@%d fits=%s' % (hdr, h, L, p2 + L, p2 + L <= C))
    except Exception as e:
        pass
