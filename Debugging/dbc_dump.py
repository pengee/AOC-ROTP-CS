#!/usr/bin/env python
# THE DBC DUMP TOOL (r52, 2026-10-25): parse CacheDB.dbc (the client's design-data cache)
# into its records and query them. The record form (the r32-33 decode + the 0x7B3A407
# probe): [u32 nameLen incl NUL][name+NUL][u32 payloadSize][payload], back-to-back.
# The tail = a length-prefixed name table. The record GUIDS are not stored plain (the
# r33 finding) - but the expression payloads carry INLINE GUID REFERENCES in the
# "$#<int64>:<int64>$" form, which this tool surfaces.
#
# Usage:
#   python dbc_dump.py scan                 - walk the file, map every record
#   python dbc_dump.py find Bard_QuickWit   - records whose name contains the substring
#   python dbc_dump.py dump <name>          - print one record's payload (text or hex)
#   python dbc_dump.py guid 0x5429E4D51CE60000[:endmask] - find records whose payload
#                                             contains the int64 (LE), any 8-byte window
#   python dbc_dump.py dumpall [prefix]     - write every (matching) record payload to
#                                             Debugging/output/dbc/records/<name>.bin
#   python dbc_dump.py stats                - the section/record counts + the name table
#
# THE RECORD SHAPE (r53): the framing = [u32 nameLen][name+NUL][u32 payloadSize][payload]
# with NO type byte - the type = the SECTION grouping (the 369-section header table, one
# design category per section, undecoded) + the payload's own shape (the expression text,
# the asset-path string, the small binary blob). TWO section kinds exist: the record
# streams AND the pure sorted STRING-INDEX chains ([u32 len][string+NUL] back-to-back,
# alphabetically sorted - the lookup key tables; the ECharacterClass::* enum members =
# entries there, no payloads - the enum values = the declaration order, matching the
# creation-flow map None=0/Ranger=1/Bard=2/Cleric=3/Fighter=4/Rogue=5/Summoner=6/Tank=7/
# Mage=8/Assassin=9/Weaponmaster=10/Guardian=11).
# Output files -> Debugging/output/dbc/.
import struct, sys, os, json, re

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
OUT = r'D:/DEV/AOC/AOC-ROTP-CS/Debugging/output/dbc'

MAGIC = b'IDB\x01'

def load():
    f = open(P, 'rb')
    data = f.read()
    f.close()
    assert data[:4] == MAGIC, data[:4]
    return data

def printable_name(bs):
    # the name = printable ASCII + the single trailing NUL
    if len(bs) < 2: return None
    nul = bs[-1]
    body = bs[:-1]
    if nul != 0: return None
    if not all(0x20 <= c < 0x7F for c in body): return None
    return body.decode('ascii')

_SCAN_CACHE = None

def scan(data):
    """The CHAIN walk (r52): a record = [u32 nameLen][name+NUL][u32 payloadSize][payload].
    Pass 1 (regex, fast): every [printable+NUL] run whose preceding u32 = the run length
    (incl NUL) = a candidate name; the u32 after it = the payload size. Pass 2: keep the
    candidates that CHAIN back-to-back (the next candidate starts at the record end) -
    lone plausible headers inside payloads = the false starts (the r52 derail)."""
    global _SCAN_CACHE
    if _SCAN_CACHE is not None:
        return _SCAN_CACHE
    import re, pickle, os
    cache = os.path.join(OUT, 'scan_cache.pkl')
    if os.path.exists(cache):
        with open(cache, 'rb') as f:
            _SCAN_CACHE = pickle.load(f)
            return _SCAN_CACHE
    n = len(data)
    cand = {}
    for m in re.finditer(rb'[\x20-\x7e]{1,255}\x00', data):
        end = m.end()
        nameLen = m.end() - m.start()
        if end + 4 > n: continue
        i = end - 4 - nameLen
        if i < 4: continue
        if struct.unpack_from('<I', data, i)[0] != nameLen: continue
        size = struct.unpack_from('<I', data, end)[0]
        recEnd = end + 4 + size
        if recEnd > n: continue
        name = m.group(0)[:-1].decode('ascii')
        cand[i] = (name, recEnd, end + 4, size)
    # the chains: the candidate whose END = another candidate's start = in-stream
    starts = set(cand)
    chain = [i for i in starts if cand[i][1] in cand]
    # walk the chains from the heads (not a successor of any in-stream candidate)
    successor_starts = {cand[i][1] for i in chain}
    records = []
    consumed = set()
    heads = sorted(i for i in chain if i not in successor_starts)
    for head in heads:
        i = head
        while i in cand and i not in consumed:
            name, recEnd, poff, size = cand[i]
            records.append((i, name, poff, size))
            consumed.add(i)
            i = recEnd
    records.sort()
    _SCAN_CACHE = records
    with open(cache, 'wb') as f:
        pickle.dump(records, f)
    return records

def main():
    cmd = sys.argv[1] if len(sys.argv) > 1 else 'stats'
    data = load()
    os.makedirs(OUT, exist_ok=True)
    print('file: %d bytes, magic ok' % len(data))

    if cmd == 'scan' or cmd == 'stats':
        records = scan(data)
        print('records walked:', len(records))
        with open(os.path.join(OUT, 'records.tsv'), 'w', encoding='utf-8') as w:
            for off, name, poff, size in records:
                w.write('%d\t%s\t%d\t%d\n' % (off, name, poff, size))
        print('wrote', os.path.join(OUT, 'records.tsv'))
        # the name stats
        prefixes = {}
        for _, name, _, _ in records:
            pre = name.split('_')[0] if '_' in name else name
            prefixes[pre] = prefixes.get(pre, 0) + 1
        top = sorted(prefixes.items(), key=lambda kv: -kv[1])[:25]
        for pre, cnt in top:
            print('%6d  %s' % (cnt, pre))
        return

    records = {name: (off, poff, size) for off, name, poff, size in scan(data)}

    if cmd == 'find':
        sub = sys.argv[2].lower()
        for name, (off, poff, size) in sorted(records.items()):
            if sub in name.lower():
                print('%-60s off=%d size=%d' % (name, off, size))
        return

    if cmd == 'dump':
        name = sys.argv[2]
        off, poff, size = records[name]
        payload = data[poff:poff+size]
        if all(9 <= b < 127 or b in (10, 13) for b in payload[:200]):
            sys.stdout.write(payload.decode('ascii', errors='replace'))
        else:
            print(payload[:512].hex())
        return

    if cmd == 'guid':
        # the int64 (LE) byte pattern; an optional :k masks the low bits (the ids often
        # share a family prefix - the appearance ids share the high words)
        arg = sys.argv[2]
        val = int(arg, 16) if arg.startswith('0x') else int(arg)
        pat = struct.pack('<q', val)
        hits = []
        start = 0
        while True:
            i = data.find(pat, start)
            if i < 0: break
            hits.append(i)
            start = i + 1
        print('pattern %s (0x%X): %d hits' % (arg, val & 0xFFFFFFFFFFFFFFFF, len(hits)))
        # map the hits to the enclosing records
        recs = scan(data)
        import bisect
        offs = [r[0] for r in recs]
        for h in hits[:40]:
            k = bisect.bisect_right(offs, h) - 1
            if k >= 0:
                roff, name, poff, size = recs[k]
                if h >= poff and h < poff + size:
                    print('  @%d -> %s (payload off %d)' % (h, name, h - poff))
                else:
                    print('  @%d -> (between records; after %s)' % (h, name))
        return

    if cmd == 'dumpall':
        # r53: dump the record PAYLOADS to files. An optional prefix filters (the names
        # are the keys; the section = the type grouping - the framing itself is typeless).
        # The records.tsv map = the manifest (off, name, payload offset, size).
        prefix = sys.argv[2] if len(sys.argv) > 2 else ''
        outdir = os.path.join(OUT, 'records')
        os.makedirs(outdir, exist_ok=True)
        count = 0
        for off, name, poff, size in scan(data):
            if prefix and prefix.lower() not in name.lower():
                continue
            safe = re.sub(r'[^A-Za-z0-9_.\-]', '_', name)[:150]
            path = os.path.join(outdir, safe + '.bin')
            if os.path.exists(path):
                path = os.path.join(outdir, '%s__%d.bin' % (safe[:130], off))
            with open(path, 'wb') as f:
                f.write(data[poff:poff+size])
            count += 1
        print('dumped %d record payloads to %s' % (count, outdir))
        return

    print(__doc__)

if __name__ == '__main__':
    main()
