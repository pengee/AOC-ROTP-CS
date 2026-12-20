# r141 gear dig (step 16, name question CLOSED here): sec223 (th=28EEFAE6DB6B9992, cnt 1929)
# rows that reference the fixture ids: dump row window + all length-prefixed strings; check
# whether each fixture id's row names it as the sec161 name (Moon Key etc.) or live-card name.
import struct, re, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dbc_dump

P = dbc_dump.P
FIX = {0x5429E5E1EA100004:'eq15', 0x5429E57C5A600000:'eq16', 0x5429E65F79FE0081:'eq17',
       0x5429E50C590A01A2:'eq6', 0x5429E92B1B6F0143:'eq26', 0x5429E585D93F0004:'eq1'}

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
    e = secs[223]
    lo, hi = e['offset'], e['offset'] + e['size']
    b = data[lo:hi]
    print('sec223', e)
    for v, lab in FIX.items():
        pat = struct.pack('<Q', v)
        hits = [m.start() for m in re.finditer(re.escape(pat), b)]
        print(f'\n{lab} {v:016X}: {len(hits)} hits in sec223')
        for h in hits[:3]:
            w = b[max(0, h - 200):h + 600]
            strs = []
            for m in re.finditer(rb'[\x20-\x7e]{4,90}\x00', w):
                s = m.group(0)[:-1].decode()
                q = max(0, h - 200) + m.start() - 4
                if q >= 0 and struct.unpack_from('<I', b, q)[0] == len(s) + 1:
                    strs.append(s)
            print(f'  @{lo+h}: {strs[:8]}')

if __name__ == '__main__':
    main()
