# r143 STATS DIG (7): decode anchors 263/302/306 (+133) - the sections whose stat-id hits
# match the RACE 24B ELEMENT LAW [u16 idx][6B id][8B typeHash][u32 99][u32 value].
# Print EVERY element (id, idx, type, value) + row framing (what's between clusters),
# anchor identity (typeHash/count), and the strings/ids in each section.
import struct, os, re, json

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'output')
data = open(P, 'rb').read()
ANCH = json.load(open(os.path.join(OUT, 'r141_sections.json')))['anchor']
for a in ANCH:
    a['typeHash'] = int(a['typeHash'], 16)

NAMES = {0x634D499C567C: 'STR', 0x634D499C567A: 'DEX', 0x634D499C567B: 'CON',
         0x634D499C567F: 'INT', 0x634D499C567D: 'WIS', 0x634D499C567E: 'MEN'}
CLASS_IDS = {0x6075B09C5678: 'BASE', 0x6075B0D15679: 'C5679', 0x6075B0EC567A: 'C567A',
             0x6075B115567B: 'C567B', 0x6075B137567C: 'C567C', 0x6075B160567D: 'C567D',
             0x6075B17C567E: 'C567E', 0x6075B1B0567F: 'C567F', 0x6075B1D25680: 'C5680',
             0x6075B2125681: 'R5681', 0x6075B2255682: 'R5682', 0x6075B23F5683: 'R5683',
             0x6075B25A5684: 'R5684', 0x6075B2705685: 'R5685', 0x6075B2875686: 'R5686',
             0x6075B2A15687: 'R5687', 0x6075B2BF5688: 'R5688', 0x6075B2D75689: 'R5689'}

for aidx in (263, 302, 306, 133):
    a = ANCH[aidx]
    th, off, size, cnt = a['typeHash'], a['off'], a['size'], a['count']
    print(f'\n===== anchor[{aidx}] th={th:016X} off={off} size={size} cnt={cnt} =====')
    b = data[off:off + size]
    # 1) design-id marks in this section
    marks = []
    for i in range(len(b) - 6):
        if b[i + 1] == 0x56:
            q = int.from_bytes(b[i:i + 6], 'little')
            if q in CLASS_IDS or (0x5670 <= (q & 0xFFFF) <= 0x569F and (q >> 32) & 0xFFFF in (0x6075,)):
                marks.append((i, q))
    print(f'  StartingStats-family id marks: {[(i, CLASS_IDS.get(q, hex(q))) for i, q in marks][:40]}')
    # 2) elements: [u16 idx][6B statid][8B type][u32 99][u32 val]
    els = []
    for i in range(len(b) - 24):
        for sid, nm in NAMES.items():
            if b[i + 2:i + 8] == struct.pack('<Q', sid)[:6]:
                thv = struct.unpack_from('<Q', b, i + 8)[0]
                m99 = struct.unpack_from('<I', b, i + 16)[0]
                val = struct.unpack_from('<I', b, i + 20)[0]
                f = struct.unpack_from('<f', b, i + 20)[0]
                idx = struct.unpack_from('<H', b, i)[0]
                if m99 == 99:
                    els.append((i, nm, idx, thv, val, f))
    print(f'  24B stat elements: {len(els)}')
    for i, nm, idx, thv, val, f in els:
        print(f'    @{off + i:#x} idx={idx:04X} {nm:<4} type={thv:016X} val={val} f32={f:.6g}')
    # 3) ALL typed elements (any id) with 99 marker - full row census
    alle = []
    for i in range(len(b) - 20):
        if struct.unpack_from('<I', b, i + 16)[0] == 99:
            idv = int.from_bytes(b[i + 2:i + 8], 'little')
            thv = struct.unpack_from('<Q', b, i + 8)[0]
            val = struct.unpack_from('<I', b, i + 20)[0]
            idx = struct.unpack_from('<H', b, i)[0]
            alle.append((i, idx, idv, thv, val))
    print(f'  ALL 99-marker 24B elements: {len(alle)}')
    from collections import Counter
    tc = Counter(hex(t) for _, _, _, t, _ in alle)
    print(f'  type census: {tc.most_common(8)}')
    # print any whose 6B id is a 0x6075/0x634D/0x6372 family with plausible value
    for i, idx, idv, thv, val in alle:
        if val <= 400 and (idv >> 32) & 0xFFFF in (0x6075,) or (idv in NAMES):
            print(f'    @{off + i:#x} idx={idx:04X} id={idv:012X} type={thv:016X} val={val}')
