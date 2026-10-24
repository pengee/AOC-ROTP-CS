# r40: dump + hand-parse the five 139-bit empty DynamicSubObject blocks of region 955
# (bits 1550..2245) to pin their exact field form before splicing a 6th for 0x9DCCB4.
import sys
sys.path.insert(0, r'D:/DEV/AOC/AOC-ROTP-CS/Debugging')
from extract_region_bits import region_bits  # helper written below if missing

try:
    bits = region_bits()
except Exception:
    raise SystemExit('need extract helper')

def s(a, n): return ''.join(bits[a + i] for i in range(n))

def u32(a):
    return int(s(a, 32)[::-1], 2)  # LSB-first -> reverse for int

print('blk3 (0x9DCCA8) bits 1550..1689:')
print('  hdr   @1550: %s (2 bits)' % s(1550, 2))
print('  guid  @1552: [0x%X, 0x%X, 0x%X, 0x%X]' % (u32(1552), u32(1584), u32(1616), u32(1648)))
print('  tail  @1680: %s (9 bits)' % s(1680, 9))
print()
for i, base in enumerate([1550, 1689, 1828, 1967, 2106]):
    g = (u32(base + 2), u32(base + 34), u32(base + 66), u32(base + 98))
    print('blk%d @%d: hdr=%s guid=[0x%X,0x%X,0x%X,0x%X] tail9=%s' %
          (i + 3, base, s(base, 2), g[0], g[1], g[2], g[3], s(base + 130, 9)))
