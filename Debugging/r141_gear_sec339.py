# r141 gear dig (step 11): sec339 keyed records (8934): shape + names + which ids.
import struct, re, os, sys, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dbc_dump

P = dbc_dump.P
OUT = r'D:/DEV/AOC/AOC-ROTP-CS/Debugging/output/dbc'
ITEM_TH = 0x6A09120ECC5D368D
SEC161_TH = 0x244FC238C1D3A8B5
FIX = [0x5429E585D93F0004, 0x5429E50C59040156, 0x5429E50C5907017C, 0x5429E50C590A01A2,
       0x5429E5E1EA100004, 0x5429E57C5A600000, 0x5429E65F79FE0081, 0x5429E44AA9AA0326,
       0x5429E92B1B6F0143, 0x5429E92B1B4C0142, 0x5429E92B1B170140, 0x5429E92B1AFA013F,
       0x5429E92B1B2D0141]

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
    e = secs[339]
    lo, hi = e['offset'], e['offset'] + e['size']
    print('sec339', e)
    b = data[lo:hi]
    key = struct.pack('<Q', ITEM_TH) + struct.pack('<Q', 99)
    hs = [m.start() for m in re.finditer(re.escape(key), b)]
    print('keyed hits:', len(hs), 'strides:', sorted(set(y - x for x, y in zip(hs, hs[1:])))[:8])
    print('\nfirst 2 records raw (640B):')
    for h in hs[:2]:
        w = b[h:h + 640]
        for i in range(0, len(w), 16):
            print(f"  {lo+h+i:09X}  {w[i:i+16].hex(' ')}  {''.join(chr(c) if 32<=c<127 else '.' for c in w[i:i+16])}")
        print()
    # find records for fixture ids: the keyed law [ITEM_TH][99]...[guid]? or guid elsewhere in record
    print('fixture ids inside sec339:')
    for v in FIX:
        pat = struct.pack('<Q', v)
        hits = [m.start() for m in re.finditer(re.escape(pat), b)]
        owners = []
        for h in hits:
            # nearest keyed hit before
            k = max((x for x in hs if x <= h), default=None)
            owners.append((hex(h), hex(k) if k is not None else None, h - k if k is not None else None))
        print(f'  {v:016X}: {len(hits)} hits: {owners[:6]}')

if __name__ == '__main__':
    main()
