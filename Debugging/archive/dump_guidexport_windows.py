# r40: dump raw bit/byte windows around the storage-guid hits to decode the
# GUIDExport bunch format (ch3 966-972 + ch3 999-1012 families) and the ch19-983
# 10341556 references. ASCII-only output.
import struct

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

def bits_of(pkt_idx, start, n):
    ro, rsz, oseq, bsb, bb = pkts[pkt_idx]
    out = []
    for i in range(start, start + n):
        byi = i >> 3
        if byi >= rsz: break
        b = data[ro + byi]
        out.append('1' if (b >> (i & 7)) & 1 else '0')
    return ''.join(out)

def hexdump_around(pkt_idx, bit, before=64, after=320):
    s = max(0, bit - before)
    bs = bits_of(pkt_idx, s, before + after)
    # render as bytes (aligned from s)
    rows = []
    for k in range(0, len(bs), 32):
        chunk = bs[k:k+32]
        v = 0
        for j, c in enumerate(chunk):
            if c == '1': v |= 1 << j
        rows.append('  +%5d: %s  0x%02X' % (s + k, chunk, v))
    return '\n'.join(rows)

print('=== pkt#82 ch19-959 GUIDExport(513) around 10341546@6783 ===')
print(hexdump_around(82, 6783, 256, 384))
print()
print('=== pkt#84 ch3-966 GUIDExport(521) around 10341548@6003 ===')
print(hexdump_around(84, 6003, 256, 384))
print()
print('=== pkt#93 ch19-967 GUIDExport(545) around 10341550@7336 ===')
print(hexdump_around(93, 7336, 256, 448))
print()
print('=== pkt#97 ch19-971 h108 params around 10341556@238 ===')
print(hexdump_around(97, 238, 64, 256))
print()
print('=== pkt#118 ch19-983 refs around 10341556@1043 and @1985 ===')
print(hexdump_around(118, 1043, 128, 320))
print(hexdump_around(118, 1985, 128, 320))
