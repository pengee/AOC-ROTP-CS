# r40: scan packets for ALL session-family guids: the pattern = a 32-bit value V
# followed (32 bits later) by 0 and then the shifted ServerId 0x78 and shifted
# Randomizer 0xDDD0FDC8. Dumps every ObjectId found, in order.
import struct, sys

FIX = r'D:/DEV/AOC/AOC-ROTP-CS/src/Aoc.GameServer.Tests/Resources/replay_data.bin'
data = open(FIX, 'rb').read()
ver, count = struct.unpack_from('<II', data, 4)
off = 34
pkts = []
for i in range(count):
    ts, rsz, oseq, oack, bsb, bb, hpi, hsf, ft, jit, hc = struct.unpack_from('<IHHHHHBBBHB', data, off)
    off += 20
    pkts.append((off, rsz, oseq, bsb, bb))
    off += rsz

def rd32(bits, p):
    v = 0
    for i in range(32):
        if p + i >= len(bits): return None
        if bits[p + i] == '1': v |= 1 << i
    return v

def packet_bits(idx):
    ro, rsz, oseq, bsb, bb = pkts[idx]
    out = []
    raw = data[ro:ro + rsz]
    for b in raw:
        for i in range(8):
            out.append('1' if (b >> i) & 1 else '0')
    return out

SRV = 0x78
RND = 0xDDD0FDC8

def scan(idx, label):
    bits = packet_bits(idx)
    hits = []
    for p in range(0, len(bits) - 128, 1):
        v = rd32(bits, p)
        if v is None: continue
        f = v & 1
        oid = v >> 1
        if oid < 10341500 or oid > 10341600: continue
        if rd32(bits, p + 32) != 0: continue
        if rd32(bits, p + 64) != SRV: continue
        if rd32(bits, p + 96) != RND: continue
        hits.append((p, oid, f))
    print('== pkt#%d (%s): %d family guids ==' % (idx, label, len(hits)))
    line = []
    for p, oid, f in hits:
        line.append('@%d=%d%s' % (p, oid, '+' if f else ''))
    for k in range(0, len(line), 6):
        print('   ' + '  '.join(line[k:k+6]))
    return hits

for idx, label in [(78, 'join: pawn+PC opens'), (79, 'ch19 windows'), (82, 'ch19-958/959'),
                   (97, 'ch19-971/992'), (118, 'ch19-983 + ch23 open'),
                   (597, 'ch3-999'), (603, 'ch3-1006/1007'), (607, 'ch3-1012')]:
    scan(idx, label)
