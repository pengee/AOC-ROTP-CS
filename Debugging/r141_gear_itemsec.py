# r141 gear dig (step 4): the ITEM provider family.
# 6A09120ECC5D368D = sec174 FGuid mid8. Jobs:
#  (a) metadata for sec174/255/339 (the typeID appears in 255 x24488, 339 x9704);
#  (b) keyed-header probe with the ITEM tag ([tag][99][0x43][guid@+26]) + loose variants
#      ([tag][99], guid near) restricted to fixture ids;
#  (c) look at sec255 row framing around a fixture id (bigger window), and the FIRST bytes
#      of sec255/sec174 to infer row stride and key position;
#  (d) record-store name scan: dbc_dump-style names containing Adventurer/Crude/Rusty/Dull/
#      Musty/Starter + which guids appear inside those payloads.
import struct, re, os, sys, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dbc_dump

P = dbc_dump.P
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

def main():
    data = open(P, 'rb').read()
    secs, store_start = section_table(data)
    for i in (174, 255, 339, 10):
        s = secs[i]
        print(f"sec[{i}] th={s['typeId']:016X} off={s['offset']} size={s['size']} cnt={s['count']} est={s['size']/max(s['count'],1):.2f}")

    print('\n(b) keyed probes:')
    tag = struct.pack('<Q', ITEM_TH)
    n99 = n43 = 0
    i = data.find(tag, 0, store_start)
    while i != -1:
        if i + 34 <= store_start:
            if struct.unpack_from('<Q', data, i + 8)[0] == 99:
                n99 += 1
                if data[i + 16] == 0x43:
                    n43 += 1
        i = data.find(tag, i + 1, store_start)
    print('ITEM tag occurrences <store:', sum(1 for _ in re.finditer(re.escape(tag), data[:store_start])),
          ' shape [tag][99]:', n99, ' [tag][99][0x43]:', n43)
    # for every fixture id occurrence < store_start: what is the nearest ITEM tag BEFORE it?
    for v in FIX[:4]:
        pat = struct.pack('<Q', v)
        for m in re.finditer(re.escape(pat), data[:store_start]):
            h = m.start()
            si = next((s['index'] for s in secs if s['offset'] <= h < s['offset'] + s['size']), None)
            t = data.rfind(tag, max(0, h - 4096), h)
            d = h - t if t >= 0 else None
            print('  %016X @%s sec=%s nearest ITEM tag -%s' % (v, h, si, d))

    print('\n(c) sec255 first 128 bytes + window around a fixture hit:')
    e = secs[255]
    b = data[e['offset']:e['offset'] + min(256, e['size'])]
    for i in range(0, len(b), 16):
        print(f"  {e['offset']+i:09X}  {b[i:i+16].hex(' ')}  {''.join(chr(c) if 32<=c<127 else '.' for c in b[i:i+16])}")
    v = 0x5429E92B1B6F0143
    pat = struct.pack('<Q', v)
    for m in re.finditer(re.escape(pat), data[e['offset']:e['offset']+e['size']]):
        h = e['offset'] + m.start()
        w = data[h-96:h+160]
        print(f'  hit @{h}:')
        for i in range(0, len(w), 16):
            print(f"    {h-96+i:09X}  {w[i:i+16].hex(' ')}  {''.join(chr(c) if 32<=c<127 else '.' for c in w[i:i+16])}")
        break

    print('\n(d) record-store names scan (item naming families):')
    recs = [r for r in dbc_dump.scan(data) if r[0] >= store_start]
    print('store records:', len(recs))
    fam = re.compile(r'(?i)(adventurer|crude |rusty|dull|musty|starter)')
    hits = [(o, n, p, s) for o, n, p, s in recs if fam.search(n)]
    print('name-matching records:', len(hits))
    for o, n, p, s in hits[:40]:
        print('  %-50s off=%d size=%d' % (n, o, s))
    json.dump({'records': [[o, n, p, s] for o, n, p, s in hits]},
              open(r'D:/DEV/AOC/AOC-ROTP-CS/Debugging/output/dbc/r141_item_name_recs.json', 'w'), indent=1)

if __name__ == '__main__':
    main()
