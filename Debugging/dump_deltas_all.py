# r30: walk ALL THREE ch19 post-init deltas (984/985/986) with the [SerInt(128) h][SIP len] form
# and print each value's shifted-u32 field map (guid-ref lens). ASCII only.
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

for name, path, content in [
    ('984', r'D:/DEV/AOC/AOC-ROTP-CS/src/Debugging/output/ch19_postinit_984.bin', 67),
    ('985', r'D:/DEV/AOC/AOC-ROTP-CS/src/Debugging/output/ch19_postinit_985.bin', 5150),
    ('986', r'D:/DEV/AOC/AOC-ROTP-CS/src/Debugging/output/ch19_postinit_986.bin', 1508),
]:
    B = load(path)
    print('=' * 20, name, 'content', content, 'filebits', len(B))
    h = rd(B, 18, 7)
    L, pend, cs = sip(B, 25)
    print('  outer: [handle %d][SIP %d chunks %s] value at %d, remaining %d (len match: %s)'
          % (h, L, cs, pend, content - pend, L == content - pend))
    V = pend
    rem = content - V
    # shifted-u32 field map: every 32-bit field, expressed as (v<<1)|flag
    fields = []
    for off in range(0, (rem // 32) * 32, 32):
        x = rd(B, V + off, 32)
        fields.append((off, x))
    nz = [(o, x) for o, x in fields if x != 0]
    print('  nonzero u32 fields (offset, raw=0x%X): count %d/%d' % (0, len(nz), len(fields)))
    for o, x in nz[:24]:
        print('    @+%4d: 0x%08X = (%d<<1)|%d   [v=%d]' % (o, x, x >> 1, x & 1, x >> 1))
    # zero run map
    runs = []
    i = 0
    while i < rem:
        if B[V + i] == 0:
            j = i
            while j < rem and B[V + j] == 0:
                j += 1
            if j - i >= 12:
                runs.append((i, j - i))
            i = j
        else:
            i += 1
    print('  zero runs >=12b:', runs[:14])
    print('  value tail 64b:', ''.join(str(B[V + rem - 64 + i]) for i in range(64)))
