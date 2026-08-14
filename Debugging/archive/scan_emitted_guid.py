import re, sys, os

# GUID write order (IntrepidNetGuid.Write): ObjectIdLo(32 LSB-first) + ObjectIdHi(32) + ServerId(32) + Randomizer(32)
def tuple_to_bits(objlo, objhi, server, rnd):
    bits = []
    for v in (objlo, objhi, server, rnd):
        for i in range(32):
            bits.append((v >> i) & 1)
    return bits

def scan(hay_bytes, target_bits, hay_name):
    hay_bits = []
    for b in hay_bytes:
        for i in range(8):
            hay_bits.append((b >> i) & 1)
    N = len(hay_bits); M = len(target_bits)
    hits = []
    for off in range(N - M + 1):
        if all(hay_bits[off+j] == target_bits[j] for j in range(M)):
            hits.append(off)
    return hits

def parse_dump(path):
    # bunch #0 RAW hex lines: "    0: D3 20 19 67 ..."
    raw = open(path, encoding='utf-8', errors='replace').read()
    # find the first "--- bunch #0 (RAW" section
    start = raw.find('--- bunch #0 (RAW')
    end = raw.find('--- bunch #0 (WRAPPED')
    assert start != -1 and end != -1 and end > start, "dump section not found"
    sec = raw[start:end]
    out = bytearray()
    for line in sec.splitlines():
        m = re.match(r'\s*[0-9A-Fa-f]+:\s*((?:[0-9A-Fa-f]{2}\s+)+)', line)
        if m:
            for h in m.group(1).split():
                out.append(int(h, 16))
    return bytes(out)

dump = parse_dump('C:/Users/penge/AppData/Local/Temp/aoc_spawn_dump.txt')
fixture = open('src/Aoc.Server/Resources/captured_pc_spawn_reassembled.bin','rb').read()
print(f"emitted payload: {len(dump)} bytes = {len(dump)*8} bits")
print(f"fixture:         {len(fixture)} bytes = {len(fixture)*8} bits")

tuples = {
    'session PC (synth)     16777216|0|60|1471507811': (16777216, 0, 60, 1471507811),
    'fixture PC   (capture) 10341530|0|60|1860730596': (10341530, 0, 60, 1860730596),
    'fixture sub1 (capture) 10341528|0|60|1860730596': (10341528, 0, 60, 1860730596),
    'fixture sub2 (capture) 10341532|0|60|1860730596': (10341532, 0, 60, 1860730596),
    'walker misdecode       169435597217|983040|532217856': (169435597217 & 0xFFFFFFFF, 169435597217 >> 32, 983040, 532217856),
}
for label, t in tuples.items():
    tb = tuple_to_bits(*t)
    dh = scan(dump, tb, 'emitted')
    fh = scan(fixture, tb, 'fixture')
    print(f"{label}")
    print(f"  emitted: {dh if dh else 'NOT FOUND'}")
    print(f"  fixture: {fh if fh else 'NOT FOUND'}")
