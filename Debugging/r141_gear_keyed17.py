# r141 gear dig (step 13): the keyed ITEM shape with guid @ +17 ([ITEM_TH][u64 99][u8][guid]).
# (a) file-wide count + per-section; (b) which fixture ids are keyed and where; (c) names.
import struct, re, os, sys, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dbc_dump

P = dbc_dump.P
OUT = r'D:/DEV/AOC/AOC-ROTP-CS/Debugging/output/dbc'
ITEM_TH = 0x6A09120ECC5D368D
FIX = {0x5429E585D93F0004:'eq1', 0x5429E50C59040156:'eq2', 0x5429E50C5907017C:'eq5',
       0x5429E50C590A01A2:'eq6', 0x5429E5E1EA100004:'eq15', 0x5429E57C5A600000:'eq16',
       0x5429E65F79FE0081:'eq17', 0x5429E44AA9AA0326:'eq23', 0x5429E92B1B6F0143:'eq26',
       0x5429E92B1B4C0142:'eq29', 0x5429E92B1B170140:'eq33', 0x5429E92B1AFA013F:'eq35',
       0x5429E92B1B2D0141:'eq38'}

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
    secs, store_start = section_table(data)
    pre = struct.pack('<Q', ITEM_TH) + struct.pack('<Q', 99)
    keyed = []
    i = data.find(pre, 0, store_start)
    while i != -1:
        g = struct.unpack_from('<Q', data, i + 17)[0] if i + 25 <= store_start else 0
        if g >> 48 in (0x5429, 0x542A):
            keyed.append((i, g, data[i + 16]))
        i = data.find(pre, i + 1, store_start)
    print('keyed [ITEM_TH][99][?][guid+17]:', len(keyed))
    from collections import Counter
    per = Counter()
    for o, g, _ in keyed:
        si = next((s['index'] for s in secs if s['offset'] <= o < s['offset'] + s['size']), 'STORE')
        per[si] += 1
    print('per-section:', dict(per.most_common(10)))
    byte16 = Counter(b for _, _, b in keyed)
    print('+16 byte values:', dict(byte16.most_common(6)))
    gm = {}
    for o, g, _ in keyed:
        gm.setdefault(g, o)
    print('distinct keyed guids:', len(gm))
    print('\nfixture ids keyed?')
    for v, lab in sorted(FIX.items(), key=lambda kv: kv[1]):
        o = gm.get(v)
        print(f'  {v:016X} ({lab}):', f'keyed @{o}' if o else 'not keyed')
    # sec255 rows: the keyed header starts the ROW; dump first 3 rows fully, find name strings
    hs255 = [o for o, g, _ in keyed if secs[255]['offset'] <= o < secs[255]['offset'] + secs[255]['size']]
    print('\nsec255 keyed rows:', len(hs255), 'stride sample:',
          sorted(set(b - a for a, b in zip(hs255[:200], hs255[1:201])))[:6])
    def strs(off, ln):
        out = []
        w = data[off:off + ln]
        for m in re.finditer(rb'[\x20-\x7e]{3,90}\x00', w):
            s = m.group(0)[:-1].decode()
            q = off + m.start() - 4
            if q >= 0 and struct.unpack_from('<I', data, q)[0] == len(s) + 1:
                out.append(s)
        return out
    for o in hs255[:4]:
        g = struct.unpack_from('<Q', data, o + 17)[0]
        print(f'  row @{o} guid {g:016X} strings:', strs(o, 512)[:6])
    # and rows owning fixture ids (pants):
    for v in (0x5429E50C59040156, 0x5429E92B1B4C0142, 0x5429E57C5A600000, 0x5429E92B1B6F0143):
        o = gm.get(v)
        if o:
            print(f'\n  FIXTURE {v:016X} row @{o} (2KB window strings):')
            print('   ', strs(o, 2048)[:10])
    json.dump({str(g): o for g, o in gm.items()}, open(os.path.join(OUT, 'r141_keyed_item17.json'), 'w'))
    print('\nwrote r141_keyed_item17.json')

if __name__ == '__main__':
    main()
