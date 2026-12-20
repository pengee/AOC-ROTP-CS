# r141 gear dig (step 9): SETTLE the guid->name authority for the disputed ids.
# Candidates per live-card vs sec161-segment: eq16 (Splintered Longbow? Dull Focus?),
# eq15 (Rusty Dagger? Rusty Scepter?), eq17 (Moon Key? Musty Spellbook?), eq6 (Wooden
# Chassis? Adventurer's Garb?). Dump raw segments + ALL length-prefixed strings; check the
# record store (dbc_dump.scan) for underscore names of these items and their payload refs.
import struct, re, os, sys, json, bisect
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dbc_dump

P = dbc_dump.P
OUT = r'D:/DEV/AOC/AOC-ROTP-CS/Debugging/output/dbc'
K = bytes.fromhex('ECA7B84B5EFE9A3D63')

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
    lo = e161['offset']
    b = data[lo:lo + e161['size']]
    pos = [m.start() for m in re.finditer(re.escape(K), b)]

    def seg_of(off):
        k = bisect.bisect_right(pos, off) - 1
        return k

    DISPUTED = [0x5429E57C5A600000, 0x5429E5E1EA100004, 0x5429E65F79FE0081, 0x5429E50C590A01A2]
    for v in DISPUTED:
        pat = struct.pack('<Q', v)
        # the sec161 entry for v: a const-anchored segment whose +12 == v
        for m in re.finditer(re.escape(pat), b):
            h = m.start()
            k = seg_of(h)
            if k < 0:
                continue
            sp = pos[k]
            if sp + 12 != h:
                continue
            end = pos[k + 1] if k + 1 < len(pos) else len(b)
            print(f"\n=== guid {v:016X} segment [{sp:#x}..{end:#x}) len={end-sp} ===")
            seg = b[sp:end]
            strs = []
            for mm in re.finditer(rb'[\x20-\x7e]{3,90}\x00', seg):
                s = mm.group(0)[:-1].decode()
                q = sp + mm.start() - 4
                ok = q >= 0 and struct.unpack_from('<I', b, q)[0] == len(s) + 1
                strs.append((mm.start(), s, ok))
            for o2, s2, ok in strs:
                if ok or len(s2) < 45:
                    print(f"   +{o2:#06x} {'LEN' if ok else '   '} {s2!r}")
            break

    print('\n=== record-store names for these items ===')
    recs = dbc_dump.scan(data)
    print('records:', len(recs))
    FAM = re.compile(r'(?i)(dull.?focus|splintered.?long|rusty.?(scepter|dagger|mace|greatsword|box)|musty|wooden.?chassis|adventurer.?(garb|pants|boots)|moon.?key|moonlight|novice.?mining|crude.?(mining|lumber|hunting|herbal)|warped.?wand|brooksteel.?(hatchet|dagger)|splint.?s.?tools|fishing.?(pole|rod))')
    hits = [(o, n, p, s) for o, n, p, s in recs if o >= store_start and FAM.search(n)]
    print('matching store records:', len(hits))
    for o, n, p, s in sorted(hits, key=lambda r: r[1])[:60]:
        print('  %-45s off=%d payload=%d size=%d' % (n, o, p, s))
    # and which of these payloads contain a disputed id or the '$#' refs
    FAMGUIDS = {0x5429E57C5A600000:'eq16',0x5429E5E1EA100004:'eq15',0x5429E65F79FE0081:'eq17',
                0x5429E50C590A01A2:'eq6',0x5429E57C24550018:'anchor-DullFocus',
                0x5429E5E1E9FD0000:'anchor-RustyScepter',0x5429E65DFDF50000:'anchor-MustySpellbook',
                0x5429E50B2BE2003E:'anchor-AdventurersGarb'}
    print('\n payloads containing disputed/anchor guids:')
    for o, n, p, s in hits:
        if s > 4000:
            continue
        pay = data[p:p + s]
        for gv, gl in FAMGUIDS.items():
            if struct.pack('<Q', gv) in pay:
                print(f'  {n} -> contains {gl} {gv:016X}')
        for m2 in re.finditer(rb'\$\#(\d+):(-?\d+)\$', pay):
            tv, ov = int(m2.group(1)) & (2**64-1), int(m2.group(2)) & (2**64-1)
            if ov in FAMGUIDS:
                print(f'  {n} -> REF {FAMGUIDS[ov]} {ov:016X} (typeId {tv:016X})')

if __name__ == '__main__':
    main()
