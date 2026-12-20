# r143 STATS DIG (9): raw-context dumps + exhaustive value-run search.
#  W1: sec133 pointer-target windows (all typed-rec ptrs into anchor2) - 64B around each
#  W2: primary-id windows in anchors 263/302/306 - first 4 per section, 48B around
#  W3: CLASS refA raw v-8..v+40, CLASS refB raw v-8..v+40 (all 8 rows)
#  W4: RACE refB raw v-4..v+80 (all 9)
#  W5: u32/f64/scaled-f32 permutation runs of {30,24,24,30,60,36} file-wide
#  W6: the six primaries' anchor[2] DEFINITION rows: locate each stat id's definition row
#      (framed record containing the id + FText name "Strength"...) - look for value fields
import struct, os, re, json

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'output')
data = open(P, 'rb').read()
ANCH = json.load(open(os.path.join(OUT, 'r141_sections.json')))['anchor']
for a in ANCH:
    a['typeHash'] = int(a['typeHash'], 16)
def owner(off):
    return next((a['aidx'] for a in ANCH if a['off'] <= off < a['off'] + a['size']), None)
NAMES = {0x634D499C567C: 'STR', 0x634D499C567A: 'DEX', 0x634D499C567B: 'CON',
         0x634D499C567F: 'INT', 0x634D499C567D: 'WIS', 0x634D499C567E: 'MEN'}

def dump(lo, ln, label):
    print(f'  -- {label} [{lo:#x}] sec={owner(lo)}')
    for j in range(max(0, lo), min(len(data), lo + ln), 16):
        seg = data[j:j + 16]
        print('    %08x %s  %s' % (j, seg.hex(' '),
              ''.join(chr(c) if 32 <= c < 127 else '.' for c in seg)))

print('W1) sec133 pointer targets')
o133 = ANCH[133]['off']; s133 = ANCH[133]['size']
b = data[o133:o133 + s133]
pat = struct.pack('<Q', 0x4A74AE5ED850DC97)
ptrs = []
for m in re.finditer(re.escape(pat), b):
    j = o133 + m.start()
    obj = struct.unpack_from('<Q', data, j - 8)[0]
    p = struct.unpack_from('<I', data, j + 8)[0]
    if 0x100000 <= p <= 0xD00000:
        ptrs.append((obj & 0xFFFFFFFFFFFF, p))
seen = set()
for obj, p in ptrs:
    nm = NAMES.get(obj, f'{obj:012X}')
    if p not in seen:
        seen.add(p)
        dump(p - 16, 64, f'{nm} ptr@{p:#x}')

print('\nW2) primary-id windows in 263/302/306')
for aidx in (263, 302, 306):
    a = ANCH[aidx]
    bb = data[a['off']:a['off'] + a['size']]
    shown = 0
    for sid, nm in NAMES.items():
        pk = struct.pack('<Q', sid)[:6]
        for m in re.finditer(re.escape(pk), bb):
            dump(a['off'] + m.start() - 16, 64, f'sec{aidx} {nm} @{a["off"] + m.start():#x}')
            shown += 1
            break
        if shown >= 4:
            break

print('\nW3) CLASS row refs raw')
CLASS = [('C5679', 0xC489E8, 0x140379), ('C567A', 0xC48A0F, 0x1403B2),
         ('C567B', 0xC48A36, 0x1403EF), ('C567C', 0xC48A5D, 0x14042E),
         ('C567D', 0xC48A84, 0x140469), ('C567E', 0xC48AAB, 0x1404AA),
         ('C567F', 0xC48AD2, 0x1404E3), ('C5680', 0xC48AF9, 0x1CC672)]
for tag, ra, rb in CLASS:
    dump(ra - 8, 56, f'{tag} refA')
    dump(rb - 8, 56, f'{tag} refB')

print('\nW4) RACE refB raw')
RACEB = [0x1CC68D, 0x1CC6A9, 0x1CC6C1, 0x1CC6DC, 0x1CC6F9, 0x1CC713, 0x1CC72D, 0x1CC747]
for k, rb in enumerate(RACEB):
    dump(rb - 4, 64, f'RACE{k + 1} refB')

print('\nW5) permutation value runs (u32 24B, f64 48B)')
vals = [30, 24, 24, 30, 60, 36]
from itertools import permutations
found = 0
for perm in set(permutations(vals)):
    pu = b''.join(struct.pack('<I', v) for v in perm)
    for m in re.finditer(re.escape(pu), data):
        print(f'  u32 {perm} @{m.start():#x} sec={owner(m.start())}')
        found += 1
    pf = b''.join(struct.pack('<d', float(v)) for v in perm)
    for m in re.finditer(re.escape(pf), data):
        print(f'  f64 {perm} @{m.start():#x} sec={owner(m.start())}')
        found += 1
print(f'  total: {found}')

print('\nW6) stat definition rows in anchor[2] for the six')
a2 = ANCH[2]
b2 = data[a2['off']:a2['off'] + a2['size']]
# The census E3: wire keys paired with descriptions. Find "Strength" text, dump around.
for word in (b'Strength', b'Dexterity', b'Wisdom'):
    k = b2.find(word)
    print(f'  "{word.decode()}" first at secrel {k:#x}:')
    dump(a2['off'] + max(0, k - 48), 96, f'def near {word.decode()}')
