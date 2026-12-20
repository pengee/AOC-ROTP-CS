# r143 STATS DIG (6): FULL decode of SEC24 (anchor[24], th 0x7B15E94E64DC37E7, 25 rows).
# The r141 F2 run printed per-row stat refs WITH f64 values after them
# (e.g. ('0000634D49FE5683', 90.0)) - i.e. typed triples [u64 obj][u64 STAT_TH][f64 value].
# Question: does each class segment carry the PRIMARY SIX with literal values, and does the
# segment ending at the BARD class row (0x62CEC20F5679) read STR30/DEX24/CON24/INT30/WIS60/MEN36?
import struct, os, re, json

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'output')
data = open(P, 'rb').read()
ANCH = json.load(open(os.path.join(OUT, 'r141_sections.json')))['anchor']
for a in ANCH:
    a['typeHash'] = int(a['typeHash'], 16)

STAT_TH = 0x4A74AE5ED850DC97
CLASS_ROWS = {0x62CEC1ED5678: 'Ranger', 0x62CEC20F5679: 'Bard', 0x62CEC23A567A: 'Cleric',
              0x62CEC256567B: 'Fighter', 0x62CEC312567C: 'Rogue', 0x62CEC3A3567D: 'Summoner',
              0x62CEC4A1567E: 'Tank', 0x62CEC52C567F: 'Mage'}
NAMES = {0x634D499C567C: 'STR', 0x634D499C567A: 'DEX', 0x634D499C567B: 'CON',
         0x634D499C567F: 'INT', 0x634D499C567D: 'WIS', 0x634D499C567E: 'MEN'}
th24, off24, size24, cnt24 = (lambda a: (a['typeHash'], a['off'], a['size'], a['count']))(ANCH[24])
b24 = data[off24:off24 + size24]
print(f'SEC24 th={th24:016X} off={off24} size={size24} cnt={cnt24}')

# Every Stat-typed triple in the section: [u64 obj][u64 STAT_TH][u32 99?][f64|u32|f32 after]
pat = struct.pack('<Q', STAT_TH)
print('\nA) every STAT_TH occurrence with following 12B decoded both ways')
for m in re.finditer(re.escape(pat), b24):
    k = m.start()
    obj = struct.unpack_from('<Q', b24, k - 8)[0]
    after = b24[k + 8:k + 24]
    u32, f32 = struct.unpack_from('<I', b24, k + 8)[0], struct.unpack_from('<f', b24, k + 8)[0]
    u32b = struct.unpack_from('<I', b24, k + 12)[0]
    f64 = struct.unpack_from('<d', b24, k + 12)[0]
    nm = NAMES.get(obj & 0xFFFFFFFFFFFF, '')
    flag = ' <<<<' if nm else ''
    print(f'  @{off24 + k - 8:#x} obj={obj:012X} {nm:<4} after={after.hex(" ")} u32+8={u32} f32+8={f32:.6g} u32+12={u32b} f64+12={f64 if abs(f64)<1e12 else float("nan")}{flag}')

# Row segmentation by trailing class key (6B at row end), per census F2
print('\nB) segments by class key')
keypos = []
for i in range(len(b24) - 6):
    if b24[i + 1] == 0x56 and b24[i] in (0x78, 0x79, 0x7A, 0x7B, 0x7C, 0x7D, 0x7E, 0x7F):
        q = int.from_bytes(b24[i:i + 6], 'little')
        if q in CLASS_ROWS.values():
            keypos.append((i, q))
print(f'  class-key positions: {[(hex(o), CLASS_ROWS[q]) for o, q in keypos]}')
prev = 0
for e, q in keypos:
    seg = b24[prev:e + 6]
    # stat triples in seg
    six = {}
    allstat = []
    for m in re.finditer(re.escape(pat), seg):
        k = m.start()
        obj = struct.unpack_from('<Q', seg, k - 8)[0]
        f64 = struct.unpack_from('<d', seg, k + 12)[0] if k + 20 <= len(seg) else None
        u32a = struct.unpack_from('<I', seg, k + 8)[0]
        nm = NAMES.get(obj & 0xFFFFFFFFFFFF, '')
        allstat.append((nm or f'{obj:012X}', u32a, f64))
        if nm:
            six[nm] = (u32a, f64)
    print(f'  ROW->key {CLASS_ROWS[q]} seg[{prev:#x}:{e + 6:#x}] len={e + 6 - prev} statrefs={allstat}')
    prev = e + 6
print('\nC) per-class primary-six map from SEC24')
prev = 0
rows = {}
for e, q in keypos:
    seg = b24[prev:e + 6]
    six = {}
    for m in re.finditer(re.escape(pat), seg):
        k = m.start()
        obj = struct.unpack_from('<Q', seg, k - 8)[0]
        f64 = struct.unpack_from('<d', seg, k + 12)[0] if k + 20 <= len(seg) else None
        nm = NAMES.get(obj & 0xFFFFFFFFFFFF, '')
        if nm:
            six[nm] = f64
    rows[CLASS_ROWS[q]] = six
    prev = e + 6
for c, s in rows.items():
    print(f'  {c:<9} {s}')
