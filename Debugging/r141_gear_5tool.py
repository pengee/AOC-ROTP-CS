# r141: dump the sec161 segment of the unnamed 5th tool 0x5429E92B1B6F0143 (every printable
# string in the segment, len-prefixed or not) to find its display name.
import struct, re, bisect

data = open(r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc', 'rb').read()
K = bytes.fromhex('ECA7B84B5EFE9A3D63')
lo, size = 25986693, 14533585
b = data[lo:lo + size]
pos = [m.start() for m in re.finditer(re.escape(K), b)]
targets = [0x5429E92B1B6F0143]
for v in targets:
    pat = struct.pack('<Q', v)
    for m in re.finditer(re.escape(pat), b):
        h = m.start()
        k = bisect.bisect_right(pos, h) - 1
        sp = pos[k]
        if sp + 12 != h:
            continue
        end = pos[k + 1] if k + 1 < len(pos) else len(b)
        seg = b[sp:end]
        print('segment', hex(sp), 'len', len(seg))
        for mm in re.finditer(rb'[\x20-\x7e]{4,120}\x00', seg):
            s = mm.group(0)[:-1].decode()
            q = mm.start() - 4
            ok = q >= 0 and struct.unpack_from('<I', seg, q)[0] == len(s) + 1
            tag = 'LEN' if ok else '   '
            print('  +%#06x %s %r' % (mm.start(), tag, s))
        break
