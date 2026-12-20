# r141 gear dig (step 15): sec155 = candidate ITEM name table (cnt=1464, avg 335B).
# Dump row around "Dull Focus"/"Rusty Scepter"/"Splintered Longbow" hits: extract guids
# inside the row and the row boundary; test whether fixture ids have their own sec155 rows.
import struct, re, os, sys, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dbc_dump

P = dbc_dump.P
OUT = r'D:/DEV/AOC/AOC-ROTP-CS/Debugging/output/dbc'

def section_table(data):
    n = struct.unpack_from('<I', data, 20)[0]
    secs, cum = [], 11864
    off = 56
    for k in range(n):
        fg = data[off:off + 16]
        _, size, _, count = struct.unpack_from('<IIII', data, off + 16)
        mid8 = struct.unpack_from('<Q', fg, 4)[0]
        secs.append({'index': k, 'typeId': mid8, 'offset': cum, 'size': size, 'count': count})
        off += 32
        cum += size
    return secs, cum

def main():
    data = open(P, 'rb').read()
    secs, _ = section_table(data)
    e = secs[155]
    lo, hi = e['offset'], e['offset'] + e['size']
    print('sec155', e)
    b = data[lo:hi]
    for name in ['Dull Focus', 'Rusty Scepter', 'Splintered Longbow', 'Adventurer\'s Pants']:
        h = b.find(struct.pack('<I', len(name) + 1) + name.encode())
        if h < 0:
            h = b.find(name.encode())
            print(f'\n{name!r}: raw hit @{lo+h} (no len prefix)')
        else:
            print(f'\n{name!r}: len-prefixed hit @{lo+h}')
        w = b[max(0, h - 336):h + 200]
        for i in range(0, len(w), 16):
            print(f"  {lo+max(0,h-336)+i:09X}  {w[i:i+16].hex(' ')}  {''.join(chr(c) if 32<=c<127 else '.' for c in w[i:i+16])}")

    print('\nfixture ids in sec155:')
    FIX = [0x5429E585D93F0004, 0x5429E50C59040156, 0x5429E50C5907017C, 0x5429E50C590A01A2,
           0x5429E5E1EA100004, 0x5429E57C5A600000, 0x5429E65F79FE0081, 0x5429E44AA9AA0326,
           0x5429E92B1B6F0143, 0x5429E92B1B4C0142, 0x5429E92B1B170140, 0x5429E92B1AFA013F,
           0x5429E92B1B2D0141]
    for v in FIX:
        pat = struct.pack('<Q', v)
        hits = [m.start() for m in re.finditer(re.escape(pat), b)]
        print(f'  {v:016X}: {len(hits)} hits', [hex(x) for x in hits[:4]])

if __name__ == '__main__':
    main()
