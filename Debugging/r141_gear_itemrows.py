# r141 gear dig (step 8): the sec255 ITEM provider rows (the client's authoritative
# FindRow(ITEM_TH, guid) target = what the UI displays). Jobs:
#  (a) raw window around the fixture ids' sec255 rows to see row framing + name placement;
#  (b) parse all sec255 keyed rows: [u64 ITEM_TH][u64 99][?][guid]; report row count and stride;
#  (c) for the 15 fixture ids + sec289 row keys' ids: extract the row's ASCII name candidates.
import struct, re, os, sys, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dbc_dump

P = dbc_dump.P
OUT = r'D:/DEV/AOC/AOC-ROTP-CS/Debugging/output/dbc'
ITEM_TH = 0x6A09120ECC5D368D
IDS = {0x5429E585D93F0004:'eq1', 0x5429E50C59040156:'eq2 pants', 0x5429E50C5907017C:'eq5 boots',
       0x5429E50C590A01A2:'eq6', 0x5429E5E1EA100004:'eq15', 0x5429E57C5A600000:'eq16',
       0x5429E65F79FE0081:'eq17', 0x5429E44AA9AA0326:'eq23 satchel', 0x5429E92B1B6F0143:'eq26',
       0x5429E92B1B4C0142:'eq29 pick', 0x5429E92B1B170140:'eq33 bow', 0x5429E92B1AFA013F:'eq35 sickle',
       0x5429E92B1B2D0141:'eq38 axe',
       0x5429E57C24550018:'DullFocus-anchor', 0x5429E5E1E9FD0000:'RustyScepter-anchor',
       0x5429E65DFDF50000:'MustySpellbook-anchor', 0x5429E50B2BE2003E:'AdventurersGarb-anchor',
       0x5429E57C5E720000:'RustyGreatsword', 0x5429E57C5AE40004:'RustyMace',
       0x5429E57C5CBF0010:'WarpedWand', 0x5429E92B1B6F0143:'5th-tool?'}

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

def ascii_strings(b, off, ln, minlen=3):
    out = []
    seg = b[off:off + ln]
    for m in re.finditer(rb'[\x20-\x7e]{%d,80}\x00' % minlen, seg):
        s = m.group(0)[:-1].decode()
        lp = off + m.start() - 4
        ok = lp >= 0 and struct.unpack_from('<I', b, lp)[0] == len(s) + 1
        out.append((off + m.start() - off, s, ok))
    return out

def main():
    data = open(P, 'rb').read()
    secs, store_start = section_table(data)
    e = secs[255]
    lo, hi = e['offset'], e['offset'] + e['size']

    print('(a) raw window around pants/boots rows:')
    pat = struct.pack('<Q', 0x5429E50C59040156)
    h = data.find(pat, lo, hi)
    w = data[h - 64:h + 704]
    for i in range(0, len(w), 16):
        print(f"  {h-64+i:09X}  {w[i:i+16].hex(' ')}  {''.join(chr(c) if 32<=c<127 else '.' for c in w[i:i+16])}")

    print('\n(b) keyed row walk:')
    key = struct.pack('<Q', ITEM_TH) + struct.pack('<Q', 99)
    rows = []
    i = data.find(key, lo, hi)
    while i != -1:
        # guid candidates: +17 (one zero byte then guid?) or +16
        g17 = struct.unpack_from('<Q', data, i + 17)[0] if i + 25 <= hi else 0
        b16 = data[i + 16]
        rows.append((i, g17, b16))
        i = data.find(key, i + 1, hi)
    print('keyed rows in sec255:', len(rows))
    strides = [b - a for a, _, _ in rows[:1]]
    ss = sorted(set(bb - aa for (_, aa, _), (_, bb, _) in zip([(0, r[0], 0) for r in rows], [(0, r[0], 0) for r in rows][1:])))
    print('distinct strides (first 12):', ss[:12])
    print('byte@+16 values:', sorted(set(x[2] for x in rows))[:10])
    print('guid-family fraction:', sum(1 for _, g, _ in rows if g >> 48 in (0x5429, 0x542A)), '/', len(rows))

    print('\n(c) fixture row names (strings from keyed row start to +456):')
    rowmap = {}
    for i, g, _ in rows:
        if g >> 48 in (0x5429, 0x542A):
            rowmap.setdefault(g, i)
    for v, label in sorted(IDS.items(), key=lambda kv: kv[1]):
        ri = rowmap.get(v)
        if ri is None:
            print(f'  {label:22} {v:016X}: NO KEYED ROW in sec255')
            continue
        ss2 = [s for off2, s, ok in ascii_strings(data, ri, 456) if ok and len(s) >= 3]
        print(f'  {label:22} {v:016X} row@{ri}: {ss2[:6]}')
    json.dump({str(g): i for g, i in rowmap.items()}, open(os.path.join(OUT, 'r141_sec255_rows.json'), 'w'))
    print('wrote r141_sec255_rows.json:', len(rowmap), 'rows')

if __name__ == '__main__':
    main()
