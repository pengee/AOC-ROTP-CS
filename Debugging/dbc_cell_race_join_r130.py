# r130 FINAL JOIN (offline, no run): map every SharedAppearanceInfo (sec15) row's map CELLS to a
# race, via the two-hop chain proven this session (IDA 1a8d173a + dbc framing):
#   sub_61D8260(gender,race) reads 32B CELL pair (67+2i, 68+2i) of the row's materialized map =
#     POSITIONAL entries of the sec242 map record (entry i = 20B [id48][type 0x55A077F5C133D504][u32],
#     18 slots at stride 0x14, record id at base+0x171).
#   Each sec241 (0x55A077F5C133D504) record embeds ONE FDesignDataObjectPtr -> sec243 RGA record
#     (type 0x4895EF6DE5B8ACEE), found as [id48][pad][4895-type] at own-id + 0x18.
#   Each sec243 record carries its MeshSet ref right after marker qword bytes 60 2C CC 3F F6 51 33 0A:
#     [u32 0x63][u32 n][meshset id48][0FAE7661DAE434A9][u32 heapref][u32 3][3x part refs 2DCF49CC...].
# Ground-truth MeshSet ids (r129 preview-resolved, AOC.log): KaeM 0x625988E45679,
# VekF 0x62BB11D156BD, RenM 0x62B1A0BF568E (= 108515045627534).
# Output: per row: cell->race for all 18 cells + flag rows whose DEFAULT cell 0 (mirror 0/0,
# sub_61D8260 default arm) resolves to the VekF meshset -> THE ord-4 SAII swap candidate.
import struct

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
T55A0 = 0x55A077F5C133D504
O242, S242 = 96983513, 10756
O241, S241 = 96975549, 7964
O243, S243 = 96994269, 26716
MARKER = bytes.fromhex('602ccc3ff651330a')
M48 = 0xFFFFFFFFFFFF
KAEM, VEKF, RENM = 0x625988E45679, 0x62BB11D156BD, 0x62B1A0BF568E
ROWSAII = {
    0: 0x5429E4D3D50D0000, 1: 0x5429E4D51CE60000, 2: 0x5429E4DE51B1008D, 3: 0x5429E5141B20156F,
    5: 0x5429E6EC55160001, 6: 0x5429E75AFE8D0102, 7: 0x5429E7A4B5080000, 8: 0x5429E86273BB0001,
    9: 0x5429E863C8CC0001, 10: 0x5429E863CD660003, 11: 0x5429E863D4850005, 12: 0x5429E863F31E0012,
    13: 0x5429E863F6360017, 14: 0x5429E88344980001, 15: 0x5429E8876CA4007B, 16: 0x5429E88A42770006,
    17: 0x5429E88A455C0010, 18: 0x5429E8921F430167, 19: 0x5429E8AEB7EF0000, 20: 0x5429E8FB49C80010,
    21: 0x5429E91A60430027, 22: 0x5429E920949B001E,
}

def load():
    return open(P, 'rb').read()

def id62(q):
    return 0x620000000000 <= (q & M48) <= 0x63FFFFFFFFFF and (q >> 48) == 0

def sec243_meshsets(b):
    """marker-offset -> (meshset id, own id found by scanning back)"""
    out = {}
    pos = 0
    while True:
        m = b.find(MARKER, pos)
        if m < 0:
            break
        pos = m + 1
        ms = struct.unpack_from('<Q', b, m + 0x10)[0] & M48
        typ = struct.unpack_from('<Q', b, m + 0x18)[0] if m + 0x20 <= len(b) else 0
        own = None
        for back in range(8, 0x40):
            o = m - back
            if o < 0:
                break
            q = struct.unpack_from('<Q', b, o)[0]
            if id62(q) and b[o + 6:o + 0x10] == bytes(10):
                own = q & M48
                break
        out[m] = (ms, typ, own)
    return out

def sec241_embeds(b):
    """own sec241 id -> embedded sec243 id (own id + 0x18)"""
    out = {}
    for o in range(0, len(b) - 0x20):
        q = struct.unpack_from('<Q', b, o)[0]
        if not id62(q):
            continue
        if b[o + 6:o + 0x10] != bytes(10):
            continue
        emb = struct.unpack_from('<Q', b, o + 0x18)[0] & M48
        typ = struct.unpack_from('<Q', b, o + 0x20)[0]
        if typ == 0x4895EF6DE5B8ACEE:
            out[q & M48] = emb
    return out

def sec242_rows(b):
    """mapid -> 18 positional entry ids"""
    rows = {}
    for k in range(S242 // 0x180):
        base = k * 0x180
        if base + 0x180 > len(b):
            break
        mid = struct.unpack_from('<Q', b, base + 0x171)[0] & M48
        ents = []
        for i in range(18):
            e = base + 0x07 + 0x14 * i - 8   # first entry id at base+7? verified: type at base+0xf
            typ = struct.unpack_from('<Q', b, base + 0x0f + 0x14 * i)[0]
            if typ == T55A0:
                ents.append(struct.unpack_from('<Q', b, base + 0x07 + 0x14 * i)[0] & M48)
            else:
                ents.append(None)
        rows[mid] = ents
    return rows

def race(ms, mesh2race):
    if ms in mesh2race:
        return mesh2race[ms]
    return f'?:{ms:012X}'

def main():
    data = load()
    b241 = data[O241:O241 + S241]
    b242 = data[O242:O242 + S242]
    b243 = data[O243:O243 + S243]
    m23 = sec243_meshsets(b243)
    own23 = {v[2]: (m, v[0]) for m, v in m23.items() if v[2]}
    e241 = sec241_embeds(b241)
    rows242 = sec242_rows(b242)
    mesh2race = {KAEM: 'KaeM', VEKF: 'VekF', RENM: 'RenM'}
    print(f'sec243: {len(m23)} markers, {len(own23)} attributed own-ids; sec241 embeds: {len(e241)}; maps: {len(rows242)}')

    # row map ids at sec15 rows: from prior prescan (+0xA3? -> stored map ids); rejoin via ROWMAPS table
    ROWMAPS = {0: 0x62A0F34A, 1: 0x61AF485F, 2: 0x636938AC, 3: 0x5429E5141BE9, 4: 0x5429E6ACC30C,
               5: 0x5429E6EC557E, 6: 0x5429E75AF65B, 7: 0x5429E7A4B5AE, 8: 0x5429E88A4536,
               9: 0x5429E863D35E, 10: 0x5429E863CA79, 11: 0x5429E863F662, 12: 0x5429E88344A9,
               13: 0x5429E863F295, 14: 0x5429E8921F52, 15: 0x5429E8ADD4F6, 16: 0x5429E8FB49EB,
               17: 0x5429E91A6061, 18: 0x5429E92094C7}
    print()
    hits = []
    for rno in sorted(ROWMAPS):
        mid = ROWMAPS[rno]
        ents = rows242.get(mid)
        if not ents:
            print(f'row{rno:2} map {mid:012X} MISSING'); continue
        cells = []
        for i, eid in enumerate(ents):
            if not eid:
                cells.append('-'); continue
            emb = e241.get(eid)
            if emb is None:
                cells.append(f'{eid:012X}>?'); continue
            a = own23.get(emb)
            if a is None:
                cells.append(f'{eid:012X}>{emb:012X}>??'); continue
            cells.append(f'{eid:012X}>{emb:012X}>{race(a[1], mesh2race)}')
        default_cell = cells[0]
        vekf_cell = cells[11]
        flag = ''
        if 'VekF' in default_cell:
            flag = '  <<<<<< DEFAULT CELL = VEKF'
            hits.append(rno)
        saii = ROWSAII.get(rno, 0)
        print(f'row{rno:2} SAII {saii:016X} map {mid:012X}')
        print(f'   cell0(0/0)-> {default_cell}   cell11(VekF selector)-> {vekf_cell}{flag}')
    print()
    print('rows whose DEFAULT cell = VekF:', hits)
    # full table for row1
    print()
    print('=== row1 full cell table ===')
    for i, eid in enumerate(rows242[0x61AF485F]):
        if not eid:
            print(f'  [{i:2}] (empty)'); continue
        emb = e241.get(eid)
        a = own23.get(emb) if emb else None
        print(f'  [{i:2}] {eid:012X} -> {emb if emb else "?"} -> {race(a[1], mesh2race) if a else "??"}')

if __name__ == '__main__':
    main()
