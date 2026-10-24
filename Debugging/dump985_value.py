# 985 value interior dig (r30): dump the 5,109-bit value of the [handle=108][SIP 5109] record
# and test candidate framings against the REAL bits. ASCII output only.
import sys

BIN = r'D:/DEV/AOC/AOC-ROTP-CS/src/Debugging/output/ch19_postinit_985.bin'
data = open(BIN, 'rb').read()
BITS = []
for b in data:
    for i in range(8):
        BITS.append((b >> i) & 1)
TOTAL = len(BITS)
CONTENT = 5150  # bunch content bits (644 bytes = 512*8+64? -> 5152; content 5150)

def rd(pos, n):
    v = 0
    for i in range(n):
        v |= BITS[pos + i] << i
    return v

def s(pos, n):
    return ''.join(str(BITS[pos + i]) for i in range(n))

def sip(pos):
    """chunked SIP: [cont bit][7-bit chunk]* ; returns (value, endPos, chunks)"""
    val = 0; sh = 0; cs = []
    while True:
        cont = BITS[pos]; pos += 1
        c = rd(pos, 7); pos += 7
        cs.append(c); val |= c << sh; sh += 7
        if not cont:
            return val, pos, cs

print('file bits:', TOTAL, ' content:', CONTENT)

# --- verify the outer record: block hdr 18b, handle@18 (SerInt Max=128), SIP@25 ---
h = rd(18, 7)
print('outer handle@18 =', h)
L, pend, cs = sip(25)
print('outer SIP@25 =', L, 'chunks', cs, 'value starts at payload bit', pend)
V = pend
VALBITS = 5109
print('value bits: [%d..%d)' % (V, V + VALBITS))

print()
print('== value head, first 320 bits ==')
for k in range(0, 320, 80):
    print('%4d: %s' % (k, s(V + k, 80)))
print()
print('== u32s at value+off (LSB-first) ==')
for off in range(0, 320, 32):
    x = rd(V + off, 32)
    print('u32@+%3d = %10d  0x%08X  odd=%d  >>1=%d (0x%X)' % (off, x, x, x & 1, x >> 1, x >> 1))

print()
print('== zero-run map of the whole value ==')
runs = []
i = 0
while i < VALBITS:
    if BITS[V + i] == 0:
        j = i
        while j < VALBITS and BITS[V + j] == 0:
            j += 1
        if j - i >= 16:
            runs.append((i, j - i))
        i = j
    else:
        i += 1
print('zero runs >=16b:', runs[:20])

print()
print('== candidate walk A: nested [SerInt(128) h][SIP len][len bits] ==')
pos = V; rec = 0
while pos < V + VALBITS and rec < 24:
    h = rd(pos, 7); pos += 7
    if h == 0:
        print('walkA: handle=0 at +%d -> treat as END' % (pos - 7 - V))
        break
    L, p2, cs = sip(pos)
    if p2 + L > V + VALBITS:
        print('walkA: rec%d h=%d len=%d OVERRUNS (p2=%d+%d > %d)' % (rec, h, L, p2 - V, L, VALBITS))
        break
    print('walkA: rec%d h=%d len=%d bits [%d..%d)  head=%s' % (rec, h, L, p2 - V, p2 - V + L, s(p2, min(L, 40))))
    pos = p2 + L
    rec += 1
print('walkA ended at +%d of %d' % (pos - V, VALBITS))

print()
print('== candidate walk B: nested [SIP h][SIP len][len bits] ==')
pos = V; rec = 0
try:
    while pos < V + VALBITS and rec < 24:
        h, p1, _ = sip(pos)
        if h == 0:
            print('walkB: handle=0 at +%d -> END' % (p1 - V))
            break
        L, p2, _ = sip(p1)
        if p2 + L > V + VALBITS:
            print('walkB: rec%d h=%d len=%d OVERRUNS' % (rec, h, L))
            break
        print('walkB: rec%d h=%d len=%d bits [%d..%d)  head=%s' % (rec, h, L, p2 - V, p2 - V + L, s(p2, min(L, 40))))
        pos = p2 + L
        rec += 1
    print('walkB ended at +%d of %d' % (pos - V, VALBITS))
except Exception as e:
    print('walkB failed:', e)

print()
print('== design-guid scan: the known trigger guids at ANY bit offset in the value ==')
def pat64(guid):
    bits = [(guid >> i) & 1 for i in range(64)]
    return bits
for name, g in [('heal 0x0EF0111DF10F73BC', 0x0EF0111DF10F73BC), ('sprint 0x2EF0121DF10F73BC', 0x2EF0121DF10F73BC)]:
    p = pat64(g)
    hits = []
    for off in range(0, VALBITS - 64):
        if all(BITS[V + off + i] == p[i] for i in range(64)):
            hits.append(off)
    print(name, 'hits:', hits)

print()
print('== 64-bit windows at every 1-bit offset whose high 16 bits are zero and low 48 nonzero (design-guid-like) ==')
seen = 0
out = []
for off in range(0, VALBITS - 64):
    hi = rd(V + off + 48, 16)
    lo = rd(V + off, 48)
    if hi == 0 and lo != 0 and (lo & 0xFFF) != 0:
        out.append((off, rd(V + off, 64)))
for off, w in out[:40]:
    print('off %5d: 0x%016X' % (off, w))
print('total design-like windows:', len(out))

print()
print('== autocorrelation stride scan (element periodicity) ==')
best = []
for stride in range(16, 320):
    m = 0; n = 0
    for i in range(0, VALBITS - stride, 1):
        n += 1
        if BITS[V + i] == BITS[V + i + stride]:
            m += 1
    best.append((m / max(n, 1), stride))
best.sort(reverse=True)
for r, st in best[:10]:
    print('stride %3d: match %.3f' % (st, r))

print()
print('== value TAIL (last 128 bits) ==')
print(s(V + VALBITS - 128, 128))
