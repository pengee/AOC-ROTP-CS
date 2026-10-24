# THE RESOURCESTORAGE GUID HUNT (r40): bit-level search of the raw fixture for the
# storage guid family in every wire encoding. The four storages (10341546/48/50/56)
# have NO creation blocks in the decoded capture, but ch19-959's export section carries
# 10341546 SHIFTED -> the bindings ride bytes the block decode does not surface.
# Encodings searched (all LSB-first bit order, the capture convention):
#   A) shifted u32: ((oid<<1)|f)     B) plain u32: oid
#   C) u64 LE with hi=0 (ObjectId as u64)
# ASCII-only output.
import struct, sys

FIX = r'D:/DEV/AOC/AOC-ROTP-CS/src/Aoc.GameServer.Tests/Resources/replay_data.bin'
data = open(FIX, 'rb').read()

# --- parse the RPLY container -> per-packet raw ranges + seqs ---
assert data[:4] == b'YLPR', data[:4]
ver, count = struct.unpack_from('<II', data, 4)
off = 34
pkts = []  # (file_off_of_raw, raw_size, original_seq)
for i in range(count):
    ts, rsz, oseq, oack, bsb, bb, hpi, hsf, ft, jit, hc = struct.unpack_from('<IHHHHHBBBH B'.replace(' ', ''), data, off)
    off += 20
    pkts.append((off, rsz, oseq))
    off += rsz
assert off == len(data), (off, len(data))

# --- expand whole file to a bit string (LSB-first per byte) ---
bits = []
for b in data:
    for i in range(8):
        bits.append('1' if (b >> i) & 1 else '0')
S = ''.join(bits)
print('fixture: %d bytes, %d bits, %d packets' % (len(data), len(S), count))

def pat_u32(v):
    return ''.join('1' if (v >> i) & 1 else '0' for i in range(32))

def pat_u64(v):
    return ''.join('1' if (v >> i) & 1 else '0' for i in range(64))

FAMILY = [10341538, 10341546, 10341548, 10341550, 10341556]

def pkt_for(bitpos):
    by = bitpos >> 3
    for idx, (ro, rsz, oseq) in enumerate(pkts):
        if ro <= by < ro + rsz:
            return idx, oseq, bitpos - (ro << 3)
    return -1, -1, by

report = []
for oid in FAMILY:
    pats = []
    for f in (0, 1):
        pats.append(('shifted f=%d' % f, pat_u32((oid << 1) | f)))
    pats.append(('plain u32', pat_u32(oid)))
    pats.append(('u64 lo', pat_u64(oid)))
    for name, p in pats:
        pos = -1
        hits = []
        while True:
            pos = S.find(p, pos + 1)
            if pos < 0:
                break
            hits.append(pos)
            if len(hits) >= 400:
                break
        if hits:
            # cluster hits by packet
            seen = {}
            for h in hits:
                pi, oseq, rel = pkt_for(h)
                key = (pi, oseq)
                seen.setdefault(key, []).append(rel)
            print('oid %d %s: %d hits in %d packets' % (oid, name, len(hits), len(seen)))
            for (pi, oseq), rels in sorted(seen.items())[:12]:
                print('    pkt#%d seq=%d bits=%s' % (pi, oseq, ','.join(str(r) for r in rels[:8])))
