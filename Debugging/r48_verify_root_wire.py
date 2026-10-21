import struct, re

DUMP = r"D:\DEV\AOC\AOC-ROTP-CS\ClientLogs\aoc_spawn_dump.txt"

def parse_bunch(path, index):
    with open(path, "r", encoding="utf-8", errors="replace") as f:
        lines = f.read().splitlines()
    hdr = f"--- bunch #{index} "
    start = next(i for i, l in enumerate(lines) if l.startswith(hdr))
    data = []
    for l in lines[start + 1:]:
        m = re.match(r"\s*\d+:\s*((?:[0-9A-F]{2} )+)$", l)
        if not m:
            break
        data.extend(int(b, 16) for b in m.group(1).split())
    return bytes(data)

blob = parse_bunch(DUMP, 0)
nbits = len(blob) * 8
bits = [(blob[i >> 3] >> (i & 7)) & 1 for i in range(nbits)]

def rd_u64(pos):
    v = 0
    for i in range(64):
        v |= bits[pos + i] << i
    return v

def rd_sip(pos):
    # slot51: 8-bit chunks, bit0 = continuation, bits1..7 value LSB-first
    val, shift, p, chunks = 0, 0, pos, 0
    while chunks < 5:
        b = 0
        for i in range(8):
            b |= bits[p + i] << i
        p += 8
        val |= (b >> 1) << shift
        shift += 7
        chunks += 1
        if (b & 1) == 0:
            return val, p
    return None, p

PS_OBJ = 16777220
PS_RND = 3174109782   # the Randomizer the client reported (RegisterNetGUID_Client, log line 2812)
SRV = 60
SPAWN = (-777664.5, 616578.7, 15952.0)

hits = 0
for p in range(0, nbits - 360):
    if bits[p] != 1 or bits[p + 1] != 1:
        continue
    length, q = rd_sip(p + 2)
    if length != 345:
        continue
    if bits[q] != 0:            # PreInit magic = 0
        continue
    ordinal, q2 = rd_sip(q + 1)
    if ordinal != 19:
        continue
    obj = rd_u64(q2); objhi = rd_u64(q2 + 64)
    srv = rd_u64(q2 + 128) & 0xFFFFFFFF
    rnd = rd_u64(q2 + 192) & 0xFFFFFFFF
    nxt, q3 = rd_sip(q2 + 256)
    if nxt != 22:
        continue
    d1 = struct.unpack("<d", struct.pack("<Q", rd_u64(q3)))[0]
    d2 = struct.unpack("<d", struct.pack("<Q", rd_u64(q3 + 64)))[0]
    d3 = struct.unpack("<d", struct.pack("<Q", rd_u64(q3 + 128)))[0]
    term, q4 = rd_sip(q3 + 192)
    ok = (obj == PS_OBJ and objhi == 0 and srv == SRV and rnd == PS_RND
          and d1 == SPAWN[0] and d2 == SPAWN[1] and d3 == SPAWN[2] and term == 0
          and q4 - p == 363)   # 2 + 16(SIP345) + 345
    if ok:
        hits += 1
        print(f"ROOT CHAIN FOUND @bit {p}: [1][1]+SIP(345) magic=0 ord=19")
        print(f"  PS guid = {obj}/60/{rnd} (client-reported Randomizer matches)")
        print(f"  SpawnLocation = ({d1}, {d2}, {d3})")
        print(f"  consumed {q4 - p} bits (2 header + 16 SIP + 345 payload); chain end @bit {q4}")

print(f"hits = {hits}")
