# r141 gear dig (step 14): exact bytes at fixture-id hits inside sec255/sec95/sec339 +
# names in the same row; then test candidate keyed shapes empirically.
import struct, re, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dbc_dump

P = dbc_dump.P
ITEM_TH = 0x6A09120ECC5D368D
FIX = {0x5429E50C59040156:'eq2 pants', 0x5429E92B1B4C0142:'eq29 pick',
       0x5429E57C5A600000:'eq16', 0x5429E92B1B6F0143:'eq26 noname'}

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
    for v, lab in FIX.items():
        pat = struct.pack('<Q', v)
        print(f"\n=== {lab} {v:016X} ===")
        for m in re.finditer(re.escape(pat), data):
            h = m.start()
            si = next((s['index'] for s in secs if s['offset'] <= h < s['offset'] + s['size']), None)
            if si not in (95, 255, 339):
                continue
            print(f"  sec{si} @{h}: pre-24: {data[h-24:h].hex(' ')} | post-16: {data[h+8:h+24].hex(' ')}")

if __name__ == '__main__':
    main()
