# r143 STATS DIG (2): precise CLASS/RACE row parse + pool-space resolution.
#  P1: locate the 18 design ids (0x6075 family) in the 3-table span; exact positions/strides;
#      56B row windows aligned to the id; every u32/u16 field printed.
#  P2: resolve refA (+16) and refB (+28) as RAW file offsets: hex window + anchor attribution.
#  P3: file-wide scan for the six primary stat ids (6B LE): section attribution + a generic
#      "element geometry" classifier around each hit (u16 before, 8B after = typeId?, value?).
#  P4: the RACE 24B element law re-check @ refB, then the SAME law attempted at every CLASS refB.
#  P5: the 0x140379.. region raw hex (the CLASS refB pool space).
import struct, os, re, json

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'output')
data = open(P, 'rb').read()
ANCH = json.load(open(os.path.join(OUT, 'r141_sections.json')))['anchor']
for a in ANCH:
    a['typeHash'] = int(a['typeHash'], 16)

def anchor(idx):
    a = ANCH[idx]
    return a['typeHash'], a['off'], a['size'], a['count']

def owner(off):
    return next((a['aidx'] for a in ANCH if a['off'] <= off < a['off'] + a['size']), None)

_, O289, S289, _ = anchor(289)
_, O290, S290, _ = anchor(290)
_, O291, S291, _ = anchor(291)
LO, HI = O289 - 8, O291 + S291 + 8
span = data[LO:HI]

CLASS_STAT_IDS = [0x0000634D499C567C, 0x0000634D499C567A, 0x0000634D499C567B,
                  0x0000634D499C567F, 0x0000634D499C567D, 0x0000634D499C567E]
NAMES = {0x634D499C567C: 'STR', 0x634D499C567A: 'DEX', 0x634D499C567B: 'CON',
         0x634D499C567F: 'INT', 0x634D499C567D: 'WIS', 0x634D499C567E: 'MEN'}

# ---------------- P1: rows ----------------
print('P1) rows in span (id-aligned)')
ids = []
for i in range(len(span) - 6):
    q = int.from_bytes(span[i:i + 6], 'little')
    if (q >> 32) & 0xFFFF == 0x6075 and 0x5670 <= (q & 0xFFFF) <= 0x569F:
        ids.append((LO + i, q))
prev = None
for off, q in ids:
    d = '' if prev is None else ' stride=%d' % (off - prev)
    tbl = 'BASE' if off < O290 else ('CLASS' if off < O291 else 'RACE')
    print(f'  {tbl:<5} id_off={off} id={q:012X}{d}')
    prev = off

print('\n  56B aligned windows (id at +0):')
for off, q in ids:
    win = data[off - 8:off + 64]
    u32 = {}
    for j in range(-8, 60, 4):
        u32[j] = struct.unpack_from('<I', data, off + j)[0]
    refs = {k: v for k, v in u32.items() if 0x100000 <= v <= 0xD00000}
    print(f'  id={q:012X} @{off}')
    print(f'    u32: ' + ' '.join(f'{k:+d}:{v:08X}' for k, v in u32.items()))
    print(f'    refs: { {("id%+d" % k): hex(v) for k, v in refs.items()} }')
    print(f'    raw: {win.hex(" ")}')

# ---------------- P2: ref resolution ----------------
def ref_of(off, delta):
    return struct.unpack_from('<I', data, off + delta)[0]

print('\nP2) refA(+16)/refB(+28) resolution (raw file offset)')
for off, q in ids:
    ra, rb = ref_of(off, 16), ref_of(off, 28)
    print(f'  id={q:012X}: refA={ra:08X} (owner anchor {owner(ra)}) | refB={rb:08X} (owner anchor {owner(rb)})')

def dump(lo, ln, label):
    print(f'  --- {label} @{lo:#x}:')
    for j in range(lo, lo + ln, 16):
        seg = data[j:j + 16]
        print('    %08x %s  %s' % (j, seg.hex(' '), ''.join(chr(c) if 32 <= c < 127 else '.' for c in seg)))

# ---------------- P3: six stat ids file-wide ----------------
print('\nP3) six primary stat ids (6B LE) file-wide')
for sid in CLASS_STAT_IDS:
    pat = struct.pack('<Q', sid)[:6]
    hits = [m.start() for m in re.finditer(re.escape(pat), data)]
    bysec = {}
    for h in hits:
        bysec.setdefault(owner(h), []).append(h)
    print(f'  {NAMES[sid]} {sid:012X}: {len(hits)} hits by anchor sec { {k: len(v) for k, v in bysec.items()} }')
    for k, v in bysec.items():
        if k in (133, 263, 302, 306) or (k not in (2, 24, 171)):
            print(f'      sec {k}: {v[:40]}')

# ---------------- P4: RACE 24B law then CLASS ----------------
print('\nP4) element-law decode at refB targets')
def decode24(base, label, n=8):
    print(f'  {label} @{base:#x}:')
    for k in range(n):
        e = base + 24 * k
        u16a = struct.unpack_from('<H', data, e)[0]
        id6 = int.from_bytes(data[e + 2:e + 8], 'little')
        th = struct.unpack_from('<Q', data, e + 8)[0]
        mid = struct.unpack_from('<H', data, e + 16)[0]
        val = struct.unpack_from('<I', data, e + 20)[0]
        f = struct.unpack_from('<f', data, e + 20)[0]
        nm = NAMES.get(id6, '')
        print(f'    [{k}] idx={u16a:04X} id={id6:012X}{(" " + nm) if nm else ""} th={th:016X}(sec {owner(th & 0xFFFFFFFFFFFFFFFF) if False else None}) mid={mid:04X} val={val} (f32={f:.4g})')
        if not (0 < id6 < 0x7FFFFFFFFFFF):
            break

for off, q in ids:
    tbl = 'BASE' if off < O290 else ('CLASS' if off < O291 else 'RACE')
    rb = ref_of(off, 28)
    decode24(rb, f'{tbl} id={q:012X} refB')

# ---------------- P5: CLASS refB pool neighborhood raw ----------------
print('\nP5) CLASS refB pool raw (0x140300..0x140580)')
dump(0x140300, 0x280, 'CLASS pool space')

# ---------------- P6: the sec133 cluster + section identity ----------------
th133, off133, size133, cnt133 = anchor(133)
print(f'\nP6) anchor[133] th={th133:016X} off={off133} size={size133} cnt={cnt133}')
dump(24519300, 0x300, 'sec133 six-stat cluster')
# strings near
seg = data[off133:off133 + min(size133, 400000)]
strs = [(m.start() + off133, m.group(0).decode('ascii', 'replace')) for m in
        re.finditer(rb'[\x20-\x7e]{5,60}', seg)]
print(f'  strings in anchor133: {len(strs)} (sample):')
for o, s in strs[:40]:
    print(f'    @{o} {s!r}')

