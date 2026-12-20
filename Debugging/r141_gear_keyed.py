# r141 gear dig (step 10): WHERE are the [ITEM_TH][u64 99] keyed records (8954 hits), what
# is their exact shape, and do the fixture ids appear as keyed guids there (with names)?
import struct, re, os, sys, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dbc_dump

P = dbc_dump.P
OUT = r'D:/DEV/AOC/AOC-ROTP-CS/Debugging/output/dbc'
ITEM_TH = 0x6A09120ECC5D368D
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

def ascii_prefixed(b, base, off, ln):
    out = []
    seg = b[off:off + ln]
    for m in re.finditer(rb'[\x20-\x7e]{3,90}\x00', seg):
        s = m.group(0)[:-1].decode()
        q = off + m.start() - 4
        if q >= 0 and struct.unpack_from('<I', b, q)[0] == len(s) + 1:
            out.append(s)
    return out

def main():
    data = open(P, 'rb').read()
    secs, store_start = section_table(data)
    key = struct.pack('<Q', ITEM_TH) + struct.pack('<Q', 99)
    hits = [m.start() for m in re.finditer(re.escape(key), data)]
    per = {}
    for h in hits:
        si = next((s['index'] for s in secs if s['offset'] <= h < s['offset'] + s['size']),
                  'STORE' if h >= store_start else 'HEAD')
        per.setdefault(si, []).append(h)
    print('[ITEM_TH][99] total:', len(hits))
    for k, v in sorted(per.items(), key=lambda kv: str(kv[0])):
        print(f'  sec {k}: {len(v)} hits  first={v[0]}')
    first_sec = [k for k in per if k != 'STORE' and k != 'HEAD'][0]
    hs = per[first_sec]
    print(f'\nshape of first 3 hits in sec {first_sec}:')
    for h in hs[:3]:
        w = data[h:h + 96]
        print(f'  @{h}: {w.hex(" ")}')
        print('   strings+:', ascii_prefixed(data, first_sec, h, 512)[:8])
    # do fixture ids appear as guid-at-+17 or +26 of these hits?
    guid_at = {}
    for h in hs:
        for go in (17, 26, 16, 18):
            v = struct.unpack_from('<Q', data, h + go)[0] if h + go + 8 <= len(data) else 0
            if v in FIX:
                guid_at.setdefault(go, []).append((h, v))
    print('fixture ids found at +go:', {g: len(v) for g, v in guid_at.items()})
    for go, lst in guid_at.items():
        h, v = lst[0]
        print(f'  e.g. +{go}: {v:016X} @ {h}')
        print('   names:', ascii_prefixed(data, first_sec, h, 640)[:10])
    # sec boundaries of the keyed region + is there a name column? dump 2 rows fully (to next key)
    print('\nfull keyed rows (h -> next h):')
    for h in hs[:3]:
        nxt = hs[hs.index(h) + 1] if hs.index(h) + 1 < len(hs) else h + 768
        w = data[h:nxt]
        print(f'  --- @{h} len={nxt-h}')
        for i in range(0, min(len(w), 400), 16):
            print(f"    {h+i:09X}  {w[i:i+16].hex(' ')}  {''.join(chr(c) if 32<=c<127 else '.' for c in w[i:i+16])}")
    # what section is it and its metadata
    s = secs[first_sec]
    print('\nsec meta:', s)

if __name__ == '__main__':
    main()
