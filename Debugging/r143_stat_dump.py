# r143 STATS DIG (1): rebuild the anchor section table into THIS worktree's Debugging/output
# (the r141 scripts wrote to the main checkout; this round must not touch it), then dump the
# StartingStats BASE/CLASS/RACE tables (anchors 289/290/291) with row-level annotation.
#   - rows located by the 0x6075 6B design-id family (census G1 law)
#   - every u32 at 4B alignment per row printed (ref law candidates)
#   - the record-store chain window (names -> decimal ids) re-dumped verbatim
# Usage: python -I -X utf8 Debugging\r143_stat_dump.py
import struct, os, re, json

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'output')
os.makedirs(OUT, exist_ok=True)
data = open(P, 'rb').read()
print('dbc size: %d' % len(data))

# ---------------- anchor typeHash table (identical law to r141_census_sections) ----------------
def anchor_table():
    pat = struct.pack('<Q', 0xB93D5E4BADCBD1A)
    hits = [m.start() for m in re.finditer(re.escape(pat), data)]
    n = len(data)
    def ok(ent):
        if ent + 32 > n:
            return False
        th, off, size, cnt = struct.unpack_from('<QQQI', data, ent)
        return th != 0 and 0 < off < n and 0 < size <= n and off + size <= n and 0 < cnt < 10_000_000
    for h in hits:
        start = h
        while start - 32 >= 64 and ok(start - 32):
            start -= 32
        ents, i = [], start
        while ok(i):
            th, off, size, cnt = struct.unpack_from('<QQQI', data, i)
            ents.append({'aidx': len(ents), 'entry_off': i, 'typeHash': th,
                         'off': off, 'size': size, 'count': cnt})
            i += 32
        if len(ents) > 50:
            return ents
    return []

ASECS = anchor_table()
print('anchor table: %d sections' % len(ASECS))
json.dump({'anchor': [{**a, 'typeHash': '0x%016X' % a['typeHash']} for a in ASECS]},
          open(os.path.join(OUT, 'r141_sections.json'), 'w'))

def anchor(idx):
    a = ASECS[idx]
    return int(a['typeHash']), int(a['off']), int(a['size']), int(a['count'])

# sanity: the census-pinned tables
for want, th_want in [(289, 0x135D2B042D06AC1F), (290, 0x7E8E3E7C3FF6A339), (291, 0x479F50B7B04DE0D6)]:
    th, off, size, cnt = anchor(want)
    assert th == th_want, (want, hex(th))
    print(f'anchor[{want}] th={th:016X} off={off} size={size} cnt={cnt}')

# ---------------- full hex of the three tables + neighborhood ----------------
def dump_hex(lo, hi, label, ann=None):
    print(f'--- {label} [{lo}..{hi}) ---')
    for j in range(lo, hi, 28):
        seg = data[j:min(j + 28, hi)]
        a = ('   ' + ann(j)) if ann else ''
        print('  %08x %s  %s%s' % (j, seg.hex(' '),
              ''.join(chr(c) if 32 <= c < 127 else '.' for c in seg), a))

for aidx, lab in [(289, 'BASE'), (290, 'CLASS'), (291, 'RACE')]:
    th, off, size, cnt = anchor(aidx)
    dump_hex(off, off + size, f'anchor[{aidx}] {lab}')

# contiguous view of the three (census says 101,679,133 / 181 / 625 - tile check)
th289, o289, s289, _ = anchor(289)
th290, o290, s290, _ = anchor(290)
th291, o291, s291, _ = anchor(291)
print(f'tiling: 289+size={o289 + s289} vs 290off={o290}; 290+size={o290 + s290} vs 291off={o291}')
print(f'3-table span = {o291 + s291 - o289} bytes; /56 = {(o291 + s291 - o289) / 56}')

# row hunt across the SPAN with the 56B stride hypothesis
span = data[o289:o291 + s291]
print('\n--- 6B design ids in the span (0x6075 family), stride analysis ---')
ids = []
for m in re.finditer(rb'\x78\x56|\x79\x56|\x7a\x56|\x7b\x56|\x7c\x56|\x7d\x56|\x7e\x56|\x7f\x56|\x80\x56|\x81\x56|\x82\x56|\x83\x56|\x84\x56|\x85\x56|\x86\x56|\x87\x56|\x88\x56|\x89\x56', span):
    i = m.start() - 4
    if i < 0 or i + 6 > len(span):
        continue
    q = int.from_bytes(span[i:i + 6], 'little')
    if (q >> 32) & 0xFFFF == 0x6075:
        ids.append((i, q))
prev = None
for i, q in ids:
    d = '' if prev is None else ' stride=%d' % (i - prev)
    print(f'  @{i:#05x} (file {o289 + i}) id={q:012X}{d}')
    prev = i

# every u32 per 56B row slot, per table
print('\n--- per-row u32/u64 field view (56B slots from o289) ---')
for slot in range(0, len(span), 56):
    row = span[slot:slot + 56]
    if len(row) < 56:
        print(f'  slot @{slot:#05x} tail len={len(row)}: {row.hex(" ")}')
        continue
    u32s = [struct.unpack_from('<I', row, j)[0] for j in range(0, 56, 4)]
    q = int.from_bytes(row[0:6], 'little')
    print(f'  slot @{slot:#05x} file={o289 + slot} id={q:012X}')
    print('    u32: ' + ' '.join('%d:%08X' % (j, v) for j, v in enumerate(u32s)))
    print('    raw: ' + row.hex(' '))

# ---------------- record-store chain window ----------------
print('\n--- record-store chain window 141,888,610..141,889,507 (text) ---')
seg = data[141888610:141889507]
# print as [u32 len][name] framing where possible, else printable runs
for m in re.finditer(rb'[\x20-\x7e]{5,}', seg):
    o = 141888610 + m.start()
    ln = struct.unpack_from('<I', data, o - 4)[0] if o >= 4 else 0
    s = m.group(0).decode()
    print(f'  @{o} (len-4={ln}) {s!r}')
