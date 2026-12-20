import struct, os, json
P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
data = open(P, 'rb').read()
def dump(lo, ln, label):
    print(f'== {label} [{lo:#x}]')
    for j in range(max(0, lo), min(len(data), lo + ln), 16):
        seg = data[j:j+16]
        u = struct.unpack_from('<I', data, j)[0]
        f = struct.unpack_from('<f', data, j)[0]
        print('  %08x %s  %-16s u32=%-11d f32=%.6g' % (j, seg.hex(' '),
              ''.join(chr(c) if 32 <= c < 127 else '.' for c in seg), u, f))
# 1) CLASS8 refB target + whole RACE numeric pool
dump(0x1CC660, 0x160, '0x1CC pool (CLASS8 refB=0x1CC672, RACE1 refB=0x1CC68D)')
# 2) CLASS rows 1-7 refB targets (claimed string pool) - check BEFORE each ref too
dump(0x140360, 0x40, '0x140 pool @C1 refB')
# 3) BASE refB target
dump(0x140500, 0x60, '0x140 pool @BASE refB=0x14051C')
# 4) sec263 curve ptrs
dump(0x1FFB04, 0x50, '0x1FF pool @sec263 STR ptr1=0x1FFB04')
dump(0x1FFD48, 0x50, '0x1FF pool @sec263 STR ptr2=0x1FFD48')
# 5) sec302 X=67 container id ptr
dump(0xC6B943, 0x60, '0xC6 pool @sec302 container 0xC6B943')
dump(0xC6B94A, 0x40, '0xC6 pool @sec302 X-ptr 0xC6B94A')
# 6) sec306 X-ptr
dump(0xC7EAEA, 0x40, '0xC7 pool @sec306 X-ptr 0xC7EAEA')
