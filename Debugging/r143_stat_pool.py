# r143 STATS DIG (3): precise raw views + typed-ref decoding at every candidate pool target.
#  D1: refA pool 0xC489C0..0xC48C80 full hex (18 consecutive refA slots - numeric payload candidate)
#  D2: RACE refB pool 0x1CC650..0x1CC780 full hex (24B element law re-derivation, exact offsets)
#  D3: typed-ref scan: every [u64 obj][u64 typeId] pair with typeId in the census family
#      (Stat 0x4A74AE5ED850DC97, anchor1 0x32F75D59D9DBA70D, 0x63244C80FFFAF093) inside
#      D1/D2 windows + value context (4B/8B after, f32/f64 decode)
#  D4: sec133 record framing: [u64 obj][u64 Stat-type][u32 ptrA][u32 ?] - print all records,
#      resolve ptrA (which anchor owns ptrA raw?), decode f32/f64 AT ptrA
#  D5: the six stat ids in sec 2 (Stat table rows) - window hex: is the STARTING VALUE stored
#      in the stat DEFINITION row (per-stat, class-independent? then per-class needs the CLASS table)
import struct, os, re, json

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'output')
data = open(P, 'rb').read()
ANCH = json.load(open(os.path.join(OUT, 'r141_sections.json')))['anchor']
for a in ANCH:
    a['typeHash'] = int(a['typeHash'], 16)
def owner(off):
    return next((a['aidx'] for a in ANCH if a['off'] <= off < a['off'] + a['size']), None)

TYPES = {0x4A74AE5ED850DC97: 'Stat', 0x32F75D59D9DBA70D: 'T32F7',
         0x63244C80FFFAF093: 'T6324', 0x198CB7F1DD552CB7: 'ABILITY'}
NAMES = {0x634D499C567C: 'STR', 0x634D499C567A: 'DEX', 0x634D499C567B: 'CON',
         0x634D499C567F: 'INT', 0x634D499C567D: 'WIS', 0x634D499C567E: 'MEN',
         0x634D4A1D5686: 'h3-42', 0x634D4A1D5689: 'h3-30', 0x634D49E35680: 'h3-24',
         0x634D4A1E568F: 'h3-20', 0x634D4A1D568A: 'h3-42?', 0x634D4A1D568B: 'h3-42?'}
ROWS = [  # (table, id, refA, refB) from probe P2
    ('BASE', 0x6075B09C5678, 0xC489C6, 0x14051C),
    ('CLASS', 0x6075B0D15679, 0xC489E8, 0x140379),
    ('CLASS', 0x6075B0EC567A, 0xC48A0F, 0x1403B2),
    ('CLASS', 0x6075B115567B, 0xC48A36, 0x1403EF),
    ('CLASS', 0x6075B137567C, 0xC48A5D, 0x14042E),
    ('CLASS', 0x6075B160567D, 0xC48A84, 0x140469),
    ('CLASS', 0x6075B17C567E, 0xC48AAB, 0x1404AA),
    ('CLASS', 0x6075B1B0567F, 0xC48AD2, 0x1404E3),
    ('CLASS', 0x6075B1D25680, 0xC48AF9, 0x1CC672),
    ('RACE', 0x6075B2125681, 0xC48B20, 0x1CC68D),
    ('RACE', 0x6075B2255682, 0xC48B46, 0x1CC6A9),
    ('RACE', 0x6075B23F5683, 0xC48B6C, 0x1CC6C1),
    ('RACE', 0x6075B25A5684, 0xC48B92, 0x1CC6DC),
    ('RACE', 0x6075B2705685, 0xC48BB8, 0x1CC6F9),
    ('RACE', 0x6075B2875686, 0xC48BDE, 0x1CC713),
    ('RACE', 0x6075B2A15687, 0xC48C04, 0x1CC72D),
    ('RACE', 0x6075B2BF5688, 0xC48C2A, 0x1CC747),
    ('RACE', 0x6075B2D75689, 0xC48C50, None),
]

def dump(lo, ln, label):
    print(f'--- {label} [{lo:#x}..{lo + ln:#x}) ---')
    for j in range(lo, lo + ln, 16):
        seg = data[j:j + 16]
        print('  %08x %s  %s' % (j, seg.hex(' '),
              ''.join(chr(c) if 32 <= c < 127 else '.' for c in seg)))

print('D1) refA pool')
dump(0xC489C0, 0xC48C80 - 0xC489C0, 'refA space')

print('\nD2) RACE/CLASS8 refB pool')
dump(0x1CC640, 0x1CC780 - 0x1CC640, '0x1CC6xx space')

print('\nD3) typed-ref pairs in D1/D2 windows')
for lo, hi in [(0xC489C0, 0xC48C80), (0x1CC640, 0x1CC780)]:
    for j in range(lo, hi - 16):
        th = struct.unpack_from('<Q', data, j + 8)[0]
        if th in TYPES:
            obj = struct.unpack_from('<Q', data, j)[0]
            f32a = struct.unpack_from('<f', data, j + 16)[0]
            print(f'  @{j:#x}: obj={obj:012X} {NAMES.get(obj & 0xFFFFFFFFFFFF, "")} type={TYPES[th]} '
                  f'after4={data[j + 16:j + 24].hex(" ")} f32={f32a:.6g}')

print('\nD4) sec133 typed records (Stat family)')
th133, o133, s133, c133 = (lambda a: (a['typeHash'], a['off'], a['size'], a['count']))(ANCH[133])
pat = struct.pack('<Q', 0x4A74AE5ED850DC97)
b = data[o133:o133 + s133]
for m in re.finditer(re.escape(pat), b):
    j = o133 + m.start()
    obj = struct.unpack_from('<Q', data, j - 8)[0]
    after = data[j + 8:j + 16]
    u32s = struct.unpack_from('<II', data, j + 8)
    ptr = u32s[0]
    o = owner(ptr)
    v32 = struct.unpack_from('<f', data, ptr)[0] if ptr < len(data) else float('nan')
    v64 = struct.unpack_from('<d', data, ptr)[0] if ptr < len(data) else float('nan')
    print(f'  rec@{j - 8}: stat={obj:012X} {NAMES.get(obj & 0xFFFFFFFFFFFF, ""):<8} '
          f'after={after.hex(" ")} u32=({u32s[0]:#x},{u32s[1]:#x}) owner(u32[0])={o} f32@ptr={v32:.6g} f64@ptr={v64:.6g}')

print('\nD5) stat defs in anchor2 near the six')
th2, o2, s2, c2 = (lambda a: (a['typeHash'], a['off'], a['size'], a['count']))(ANCH[2])
print(f'  anchor2 th={th2:016X} off={o2} size={s2} cnt={c2}')
for sid in (0x634D499C567C, 0x634D499C567A, 0x634D499C567D):
    pk = struct.pack('<Q', 0x0000634D499C567C | (sid & 0xFFFF))
    k = b2 = data.find(pk, o2)
    if k >= 0 and k < o2 + s2:
        dump(k - 16, 96, f'stat {sid:012X} in anchor2')
