# G3 header tail (2026-11-19): verify M1 ([1b pres][raw]) over [1515..8204):
# decal el1, blend array [pres][u32][per el [pres][160b]], then SectionsValues +
# helmet/cape/gender/race/class candidates. Anchor facts: blend1 guid @1975,
# map count i32=83 @8171, first entry len @8204.
import struct, sys
data = open(sys.argv[1], "rb").read()
nbits = len(data) * 8
def bit(p): return (data[p >> 3] >> (p & 7)) & 1
def readu(p, n):
    v = 0
    for i in range(n): v |= bit(p + i) << i
    return v
def f32(p): return struct.unpack("<f", struct.pack("<I", readu(p, 32)))[0]

print("decal el1: pres@1515 =", bit(1515), " guid@1516 =", hex(readu(1516, 64)))
print("after el1 (@1940): bits 1939..1975:", [(p, bit(p)) for p in range(1939, 1976) if bit(p)])
print("u32@1941 =", readu(1941, 32), " (expect 2 if [pres@1940][u32 num])")
print("pres el0 @1973 =", bit(1973), " pres el1 @1974 =", bit(1974))
if bit(1974):
    print("blend el1 @1975..2134: guid =", hex(readu(1975, 64)), " color =", hex(readu(2039, 64)), " intensity =", f32(2103))
p = 2135
print("\n--- walk from @2135: try [pres][..] patterns ---")
print("ones in [2135..2200):", [q for q in range(2135, 2200) if bit(q)])
# SectionsValues hypothesis: [pres @2135][u32 count][per entry [pres][enum 5b][3 f32 or f64]]
print("bit@2135 =", bit(2135), " u32@2136 =", readu(2136, 32), " (count? expect 30)")
# try entries with f32 triples:
c = readu(2136, 32)
if c == 30:
    p = 2168
    for i in range(3):
        pres = bit(p); p += 1
        enum5 = readu(p, 5); p += 5
        x, y, z = f32(p), f32(p + 32), f32(p + 64); p += 96
        print(f"  sec[{i}] pres={pres} enum={enum5} f32=({x:.4f},{y:.4f},{z:.4f}) next@{p}")
    # f64 variant for comparison
print("ones in [2168..2200):", [q for q in range(2168, 2200) if bit(q)])
# check f64 triples from 2174:
p = 2168
for i in range(2):
    pres = bit(p); p += 1
    enum5 = readu(p, 5); p += 5
    try:
        x = struct.unpack("<d", struct.pack("<Q", readu(p, 64)))[0]
        y = struct.unpack("<d", struct.pack("<Q", readu(p + 64, 64)))[0]
        z = struct.unpack("<d", struct.pack("<Q", readu(p + 128, 64)))[0]
    except Exception as e:
        x = y = z = float("nan")
    print(f"  sec-f64[{i}] pres={pres} enum={enum5} f64=({x:.4f},{y:.4f},{z:.4f})")
    p += 192

print("\n--- region [7950..8210):")
print("ones:", [q for q in range(7950, 8210) if bit(q)])
print("bits as u8s @8045..8076:", [readu(8045 + 8 * k, 8) for k in range(4)])
print("u32@8171 =", readu(8171, 32), " bit@8170 =", bit(8170), " bit@8203 =", bit(8203))
print("u32@8136..8171 area: u8@8147..8171:", [readu(8147 + 8 * k, 8) for k in range(3)])
