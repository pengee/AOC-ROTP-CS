# r141 gear dig (step 5):
#  (A) ANCHOR the sec161 guid<->name grammar from KNOWN names (the live-card set): find each
#      [u32 len]name[0] block, locate the owning const segment, extract guid at +9/+12, and
#      check it against the fixture ids.
#  (B) FULL sec289 row parse: 8 rows x entries. Determine the row boundary (cnt=8 over 4565 B),
#      dump entries (rid, designId) per row, and the first bytes of each row (class marker?).
import struct, re, os, sys, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dbc_dump

P = dbc_dump.P
OUT = r'D:/DEV/AOC/AOC-ROTP-CS/Debugging/output/dbc'
K = bytes.fromhex('ECA7B84B5EFE9A3D63')

FIX = {0x5429E585D93F0004:'eq1 F0', 0x5429E50C59040156:'eq2 F11', 0x5429E50C5907017C:'eq5 F11',
       0x5429E50C590A01A2:'eq6 F11', 0x5429E5E1EA100004:'eq15 F11', 0x5429E57C5A600000:'eq16 F11',
       0x5429E65F79FE0081:'eq17 F12', 0x5429E44AA9AA0326:'eq23 F0', 0x5429E92B1B6F0143:'eq26 F38',
       0x5429E92B1B4C0142:'eq29 F38', 0x5429E92B1B170140:'eq33 F38', 0x5429E92B1AFA013F:'eq35 F38',
       0x5429E92B1B2D0141:'eq38 F38'}
NAMES = ["Crude Mining Pickaxe", "Crude Lumberjacking Axe", "Dull Focus", "Rusty Scepter",
         "Musty Spellbook", "Bard Hat", "Adventurer's Garb", "Adventurer's Pants",
         "Adventurer's Boots"]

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

def main():
    data = open(P, 'rb').read()
    secs, store_start = section_table(data)
    e161 = secs[161]
    lo, hi = e161['offset'], e161['offset'] + e161['size']
    b = data[lo:hi]
    pos = [m.start() for m in re.finditer(re.escape(K), b)]

    print('(A) anchor names -> owning segment guid')
    for nm in NAMES:
        s = nm.encode()
        pat = struct.pack('<I', len(s) + 1) + s + b'\x00'
        hits = [m.start() for m in re.finditer(re.escape(pat), b)]
        print(f'  {nm!r}: {len(hits)} exact len-prefixed hits', end=' ')
        outs = []
        for h in hits:
            # owning segment = greatest pos <= h
            k = None
            lo_i, hi_i = 0, len(pos) - 1
            while lo_i <= hi_i:
                mid = (lo_i + hi_i) // 2
                if pos[mid] <= h:
                    k = mid; lo_i = mid + 1
                else:
                    hi_i = mid - 1
            if k is None:
                continue
            sp = pos[k]
            for go in (9, 12):
                v = struct.unpack_from('<Q', b, sp + go)[0] if sp + go + 8 <= len(b) else 0
                if v >> 48 in (0x5429, 0x542A):
                    outs.append((go, '%016X' % v, v in FIX and FIX[v]))
                    break
        print('-> guids:', outs[:4])

    print('\n(B) sec289 full parse')
    e = secs[289]
    blob = data[e['offset']:e['offset'] + e['size']]
    sec161th = secs[161]['typeId']
    entries = []
    o = 0
    while o + 8 <= len(blob) - 12:
        g = struct.unpack_from('<Q', blob, o)[0]
        t = struct.unpack_from('<Q', blob, o + 8)[0]
        if t == sec161th and (g >> 48) in (0x5429, 0x542A):
            rid = struct.unpack_from('<I', blob, o - 4)[0]
            entries.append((o - 4, rid, g))
            o += 8
        else:
            o += 1
    print('entries:', len(entries))
    # row starts: entries whose rid repeats as row heads? Look at rid values of first entries
    print('first 16 entries (blob-rel off, rid, guid):')
    for eo, rid, g in entries[:16]:
        print(f'  {eo:#06x} rid={rid:#08x} {g:016X} {FIX.get(g, "")}')
    # row boundaries by rid ordering: print unique rids in order
    rids = [rid for _, rid, _ in entries]
    print('rid sequence:', [hex(r) for r in rids])

if __name__ == '__main__':
    main()
