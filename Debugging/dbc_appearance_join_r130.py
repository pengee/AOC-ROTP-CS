# r130 offline: join every appearance-related design id to a NAME via the sec161 global
# guid->name index (10,568 recs; entry = [9B const EC-A7-B8-4B-5E-FE-9A-3D-63][u64 guid]
# [pad][u64 ptr][...][u32 33][ASCII32][NUL?][u32 len][NAME]), then decode the 23 SharedAppearance
# (sec15) rows -> their sec242 map record -> ordered 20B entries [id48][type][u32] -> NAMES,
# so the row whose DEFAULT slot body = VekF becomes addressable as the ord-4 SAII lever.
import struct, re, json, sys

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
OUT = r'D:/DEV/AOC/AOC-ROTP-CS/Debugging/output/dbc'
K = bytes.fromhex('ECA7B84B5EFE9A3D63')

def load(): return open(P, 'rb').read()

def build_index(data):
    OFF, SIZE = 25986697, 14533585
    b = data[OFF:OFF+SIZE]
    pos = [m.start() for m in re.finditer(re.escape(K), b)]
    idx = {}
    for k, p in enumerate(pos):
        end = pos[k+1] if k+1 < len(pos) else len(b)
        seg = b[p:end]
        if len(seg) < 48: continue
        guid = struct.unpack_from('<Q', seg, 9)[0]
        m = re.search(rb'[0-9A-F]{32}', seg)
        if not m: continue
        ao = m.end()
        # name: skip NUL(s) until a plausible u32 length then ascii
        nm = None
        for skip in range(0, 5):
            q = ao + skip
            if q + 4 > len(seg): break
            ln = struct.unpack_from('<I', seg, q)[0]
            if 2 <= ln <= 200 and q + 4 + ln <= len(seg):
                s = seg[q+4:q+4+ln].rstrip(b'\x00')
                if s and all(32 <= c < 127 for c in s):
                    nm = s.decode()
                    break
        if guid not in idx or (nm and not idx[guid]):
            idx[guid] = nm
    return idx

def nm(idx, v):
    return idx.get(v << 16) or idx.get(v) or '?'

MAPIDS = [(0,0x62A0F34A),(1,0x61AF485F),(2,0x636938AC),(3,0x5429E5141BE9),(4,0x5429E6ACC30C),
          (5,0x5429E6EC557E),(6,0x5429E75AF65B),(7,0x5429E7A4B5AE),(8,0x5429E88A4536),
          (9,0x5429E863D35E),(10,0x5429E863CA79),(11,0x5429E863F662),(12,0x5429E88344A9),
          (13,0x5429E863F295),(14,0x5429E8921F52),(15,0x5429E8ADD4F6),(16,0x5429E8FB49EB),
          (17,0x5429E91A6061),(18,0x5429E92094C7)]

def main():
    data = load()
    idx = build_index(data)
    print('sec161 idx', len(idx), 'named', sum(1 for v in idx.values() if v))
    json.dump({str(k): v for k, v in idx.items() if v}, open(OUT + r'/sec161_named.json', 'w'))

    # meshset anchors sanity
    for t, v in [('KaeM_ms', 0x625988E45679), ('VekF_ms', 0x62BB11D156BD), ('ourSAII', 0x5429E4D51CE6)]:
        print(t, hex(v), '->', nm(idx, v))
    veks = sorted((g, n) for g, n in idx.items() if n and 'vek' in n.lower())
    print('names w/ vek:', len(veks))
    for g, n in veks[:30]: print(f'  {g:016X} {n!r}')

    # sec242 maps: 28 records stride 0x180 from base; id at +0x51; collect 20B entries
    OFF242, SIZE242 = 96983513, 10756
    b = data[OFF242:OFF242+SIZE242]
    recs = {}
    # record ids observed at 0x171, 0x2f1, 0x471, ... stride 0x180
    for m in re.finditer(re.escape(struct.pack('<Q', 0)[:0]), b''): pass
    seen = set()
    for base in range(0, len(b) - 0x180 + 1, 0x180):
        idpos = base + 0x171
        if idpos + 8 > len(b): break
        mid = struct.unpack_from('<Q', b, idpos)[0] & 0xFFFFFFFFFFFF
        ents = []
        i = base
        while i <= base + 0x180 - 20:
            typ = struct.unpack_from('<Q', b, i + 8)[0]
            if typ == 0x55A077F5C133D504:
                idv = struct.unpack_from('<Q', b, i)[0] & 0xFFFFFFFFFFFF
                ents.append((i - base, idv))
                i += 20
            else:
                i += 4
        if mid not in seen:
            recs[mid] = (base, ents)
            seen.add(mid)
    print()
    print('=== row -> map -> entries (id : name) ===')
    for rno, mid in MAPIDS:
        if mid not in recs:
            print(f'row{rno:2} map {mid:012X} MISSING'); continue
        base, ents = recs[mid]
        s = ', '.join(f'{v:012X}:{nm(idx,v)}' for _, v in ents[:8])
        print(f'row{rno:2} map {mid:012X} rec@{base:#x} n={len(ents)}: {s}')

if __name__ == '__main__':
    main()
