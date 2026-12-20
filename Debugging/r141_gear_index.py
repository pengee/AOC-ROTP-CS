# r141 gear dig (step 3): THREE jobs.
#  (1) Is 0x6A09120ECC5D368D (repeated in every sec289 entry) a design-provider typeID?
#      Check every section FGuid mid8 for it; count its occurrences file-wide.
#  (2) Parse sec289 (cnt=8, size 4565): dump raw hex + try an entry walk of the observed
#      shape [u32 recId][u64 designId][u64 typeGuidA][u32 0x63][u64 zeros?][u64 typeGuidB][u32 0x63]...
#      and attribute each designId to a class row.
#  (3) Rebuild a sec161 guid->name index with BOTH guid offsets (+9 appearance-era, +12 item-era
#      after [9B const][u32]), verify every fixture id resolves to the live-card name.
import struct, re, json, os, sys

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
OUT = r'D:/DEV/AOC/AOC-ROTP-CS/Debugging/output/dbc'
K = bytes.fromhex('ECA7B84B5EFE9A3D63')
MAYBE_ITEM_TH = 0x6A09120ECC5D368D

FIXTURE = {
    0x5429E585D93F0004: 'eq slot1 F128=0.0 (underwear?)',
    0x5429E50C59040156: 'eq slot2 F128=11.0',
    0x5429E50C5907017C: 'eq slot5 F128=11.0',
    0x5429E50C590A01A2: 'eq slot6 F128=11.0',
    0x5429E5E1EA100004: 'eq slot15 F128=11.0 (Bard Hat?)',
    0x5429E57C5A600000: 'eq16+bp2 F128=11.0 (Dull Focus?)',
    0x5429E65F79FE0081: 'eq slot17 F128=12.0 (Rusty Scepter?)',
    0x5429E44AA9AA0326: 'eq slot23 F128=0.0 (Musty Spellbook?)',
    0x5429E92B1B6F0143: 'eq26+bp0 F128=38.0 (Crude Mining Pickaxe?)',
    0x5429E92B1B4C0142: 'eq29+bp1 F128=38.0 (Crude Lumberjacking Axe?)',
    0x5429E92B1B170140: 'eq33 F128=38.0',
    0x5429E92B1AFA013F: 'eq35 F128=38.0',
    0x5429E92B1B2D0141: 'eq38 F128=38.0',
}

def section_table(data):
    n = struct.unpack_from('<I', data, 20)[0]
    secs, cum = [], 11864
    off = 56
    for k in range(n):
        fg = data[off:off + 16]
        _, size, _, count = struct.unpack_from('<IIII', data, off + 16)
        mid8 = struct.unpack_from('<Q', fg, 4)[0]
        secs.append({'index': k, 'typeId': mid8, 'offset': cum, 'size': size, 'count': count,
                     'fguid': fg.hex()})
        off += 32
        cum += size
    return secs, cum

def main():
    data = open(P, 'rb').read()
    secs, store_start = section_table(data)

    print('=== (1) provider typeID search for %016X ===' % MAYBE_ITEM_TH)
    hits = [s['index'] for s in secs if s['typeId'] == MAYBE_ITEM_TH]
    print('section FGuid mid8 matches:', hits or 'NONE')
    pat = struct.pack('<Q', MAYBE_ITEM_TH)
    n_all = len(re.findall(re.escape(pat), data))
    print('file-wide u64 occurrences:', n_all)
    per_sec = {}
    for m in re.finditer(re.escape(pat), data):
        si = next((s['index'] for s in secs if s['offset'] <= m.start() < s['offset'] + s['size']),
                  'STORE' if m.start() >= store_start else 'HEAD')
        per_sec[si] = per_sec.get(si, 0) + 1
    print('per-section counts:', dict(sorted(per_sec.items(), key=lambda kv: str(kv[0]))))

    print('\n=== (2) sec289 raw walk ===')
    e = next(s for s in secs if s['index'] == 289)
    blob = data[e['offset']:e['offset'] + e['size']]
    print(f"sec289 off={e['offset']} size={e['size']} cnt={e['count']} th={e['typeId']:016X}")
    # entry shape probe: find every [u64 designId family 0x5429/0x542A][u64 0x244FC238C1D3A8B5] pair
    sec161th = next(s['typeId'] for s in secs if s['index'] == 161)
    pairs = []
    for o in range(0, len(blob) - 16):
        g = struct.unpack_from('<Q', blob, o)[0]
        t = struct.unpack_from('<Q', blob, o + 8)[0]
        if t == sec161th and (g >> 48) in (0x5429, 0x542A):
            rid = struct.unpack_from('<I', blob, o - 4)[0]
            pairs.append((o, rid, g))
    print('entries with [u32 rid][u64 designId][u64 sec161-th]:', len(pairs))
    # row boundaries: sec has cnt=8; look for big stride gaps between consecutive entry starts
    starts = [o - 4 for o, _, _ in pairs]
    gaps = [(b - a, i) for i, (a, b) in enumerate(zip(starts, starts[1:]))]
    big = sorted(gaps, reverse=True)[:12]
    print('largest inter-entry gaps (gap, idx):', big)
    json.dump({'entries': [(o, rid, '%016X' % g) for o, rid, g in pairs]},
              open(os.path.join(OUT, 'r141_sec289_entries.json'), 'w'), indent=1)
    print('wrote r141_sec289_entries.json')

    print('\n=== (3) sec161 index rebuild (guid at +9 OR +12) ===')
    e161 = next(s for s in secs if s['index'] == 161)
    b = data[e161['offset']:e161['offset'] + e161['size']]
    pos = [m.start() for m in re.finditer(re.escape(K), b)]
    print('const positions:', len(pos))
    idx = {}
    for k, p in enumerate(pos):
        end = pos[k + 1] if k + 1 < len(pos) else len(b)
        seg = b[p:end]
        if len(seg) < 40:
            continue
        guid = None
        for go in (9, 12):
            if len(seg) >= go + 8:
                v = struct.unpack_from('<Q', seg, go)[0]
                hi16, hi8 = v >> 48, v >> 56
                if v and (hi16 in (0x5429, 0x542A) or (hi8 == 0 and (v >> 40) in (0x62CE, 0x6259, 0x62BB, 0x618D, 0x621F, 0x637E, 0x6171))):
                    guid = v
                    break
        if guid is None:
            continue
        m = re.search(rb'[0-9A-F]{32}', seg)
        nm = None
        if m:
            ao = m.end()
            for skip in range(0, 5):
                q = ao + skip
                if q + 4 > len(seg):
                    break
                ln = struct.unpack_from('<I', seg, q)[0]
                if 2 <= ln <= 200 and q + 4 + ln <= len(seg):
                    s2 = seg[q + 4:q + 4 + ln].rstrip(b'\x00')
                    if s2 and all(32 <= c < 127 for c in s2):
                        nm = s2.decode()
                        break
        if nm and guid not in idx:
            idx[guid] = nm
    print('indexed guids with names:', len(idx))
    json.dump({str(k): v for k, v in idx.items()}, open(os.path.join(OUT, 'r141_sec161_named.json'), 'w'))
    print('wrote r141_sec161_named.json')
    print('\nfixture id names:')
    for g, note in FIXTURE.items():
        print('  %016X -> %r   (%s)' % (g, idx.get(g, '??'), note))

if __name__ == '__main__':
    main()
