# r141 OFFLINE gear dig (step 1): WHERE do the 15 proven fixture design ids live in
# CacheDB.dbc, and do they carry the keyed-header law like ABILITY records do?
# The fixture ids = ItemStorageTable.StartingEquipment + StartingBackpack (the 2026-12-17
# live-resolved set: Crude Mining Pickaxe / Crude Lumberjacking Axe / Dull Focus / Bard Hat /
# Adventurer's Garb+Pants+Boots / Rusty Scepter / Musty Spellbook).
# For each id: every file offset, the enclosing section (idx/typeId), and whether the position
# matches the keyed law [u64 TAG][u64 99][u8 0x43][pad][u64 GUID] (GUID here, TAG at -26).
import struct, re, json, os, sys

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
OUT = r'D:/DEV/AOC/AOC-ROTP-CS/Debugging/output/dbc'

EQUIP = [
    (1,  0x5429E585D93F0004), (2,  0x5429E50C59040156), (5,  0x5429E50C5907017C),
    (6,  0x5429E50C590A01A2), (15, 0x5429E5E1EA100004), (16, 0x5429E57C5A600000),
    (17, 0x5429E65F79FE0081), (23, 0x5429E44AA9AA0326), (26, 0x5429E92B1B6F0143),
    (29, 0x5429E92B1B4C0142), (33, 0x5429E92B1B170140), (35, 0x5429E92B1AFA013F),
    (38, 0x5429E92B1B2D0141),
]
BACKPACK = [(0, 0x5429E92B1B6F0143), (1, 0x5429E92B1B4C0142), (2, 0x5429E57C5A600000)]

def section_table(data):
    n = struct.unpack_from('<I', data, 20)[0]
    assert n == 369, 'section count %d' % n
    secs, cum = [], 11864
    off = 56
    for k in range(n):
        fg = data[off:off + 16]
        _, size, _, count = struct.unpack_from('<IIII', data, off + 16)
        mid8 = struct.unpack_from('<Q', fg, 4)[0]
        secs.append({'index': k, 'typeId': mid8, 'offset': cum, 'size': size, 'count': count})
        off += 32
        cum += size
    assert off == 11864
    return secs, cum

def main():
    data = open(P, 'rb').read()
    secs, store_start = section_table(data)
    print('file %d bytes, record store starts %d' % (len(data), store_start))
    byid = {}
    for s in secs:
        byid.setdefault(s['typeId'], []).append(s['index'])

    ids = sorted(set(v for _, v in EQUIP) | set(v for _, v in BACKPACK))
    report = {}
    for v in ids:
        pat = struct.pack('<Q', v)
        hits = [m.start() for m in re.finditer(re.escape(pat), data)]
        secs_hit, keyed = [], []
        for h in hits:
            for s in secs:
                if s['offset'] <= h < s['offset'] + s['size']:
                    secs_hit.append(s['index'])
                    # keyed law probe: is there [TAG][99][0x43] exactly 26 bytes before?
                    if h - 26 >= 0:
                        tag = struct.unpack_from('<Q', data, h - 26)[0]
                        shp = struct.unpack_from('<Q', data, h - 18)[0]
                        b43 = data[h - 10]
                        if tag and shp == 99 and b43 == 0x43:
                            keyed.append((h, tag, byid.get(tag, '?')))
            if h >= store_start:
                secs_hit.append('RECORD-STORE')
        report['%016X' % v] = {'hits': len(hits), 'sections': sorted(set(secs_hit)),
                               'keyed': [(hex(a), hex(b), c) for a, b, c in keyed]}
        print('id %016X: %d hits; sections %s; keyed %s'
              % (v, len(hits), sorted(set(secs_hit)), keyed[:4]))
    os.makedirs(OUT, exist_ok=True)
    json.dump(report, open(os.path.join(OUT, 'r141_gear_locator.json'), 'w'), indent=1)
    print('wrote r141_gear_locator.json')

if __name__ == '__main__':
    main()
