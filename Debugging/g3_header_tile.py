# G3 header tiling (2026-11-19): the SDK gives FCharacterCustomizationSaveData member
# order (14 x i64 ids, 2 x i32, 14 x f32, TArray decals @, TArray blend groups @, 3 x u8,
# TMap<FName,f32>, TMap<enum,FVector>). Tile the fixture's header segments against it.
# Regions: scalars [81..1059), decal array [1059..1515), blend+enum [1515..8171),
# map count @8171, tail [26943..26952). Run: python -I g3_header_tile.py output/morph_fixture_payload.bin
import struct, sys

data = open(sys.argv[1], "rb").read()
nbits = len(data) * 8

def bit(p): return (data[p >> 3] >> (p & 7)) & 1
def readu(p, n):
    v = 0
    for i in range(n): v |= bit(p + i) << i
    return v
def f32v(p): return struct.unpack("<f", struct.pack("<I", readu(p, 32)))[0]

def clean_float(v):
    return v == v and abs(v) < 1e6 and (v == 0.0 or 1e-4 < abs(v) < 1e4)

def ones_in(lo, hi):
    return [p for p in range(lo, hi) if bit(p)]

print(f"=== scalar segment [81..1091): {len(ones_in(81, 1091))} ones")
print("ones:", ones_in(81, 1091))

print("\n=== sliding f32 candidates in [81..1091) (clean values only)")
for p in range(81, 1091 - 32):
    try: v = f32v(p)
    except Exception: continue
    if clean_float(v) and v != 0.0:
        u = readu(p, 32)
        print(f"  @{p:5d} f32={v:+.6g}  u32=0x{u:08X}")

print("\n=== sliding i64 with 0x5429 family (hi32>>16==0x5429) in [81..1091)")
for p in range(81, 1091 - 64):
    hi = readu(p + 32, 32)
    if (hi >> 16) == 0x5429:
        print(f"  @{p} = 0x{readu(p, 64):016X}")

print("\n=== i32 < 4096 candidates in [81..1091)")
for p in range(81, 1091 - 32):
    u = readu(p, 32)
    if 0 < u < 4096:
        print(f"  @{p:5d} u32={u}")

print("\n=== decal boundary region [1040..1100)")
print("ones:", ones_in(1040, 1100))
for p in (1059, 1091):
    print(f"  @1059.. read u32 @ {p} = 0x{readu(p, 32):08X}")

print("\n=== [1515..1700) after decal: ones")
print(ones_in(1515, 1700))

print("\n=== pre-map region [8000..8171): ones")
print(ones_in(8000, 8171))
print("\n=== count area: u32 @8171 =", readu(8171, 32), "; @8172 =", readu(8172, 32))
print("bits [8147..8171) as 3 bytes (LSB-first u8s):", [readu(8147 + 8 * k, 8) for k in range(3)])

print("\n=== tail [26900..%d)" % nbits)
print("ones:", ones_in(26900, nbits))
print("u32s:", [(t, hex(readu(t, min(32, nbits - t)))) for t in range(26900, nbits - 4)])
