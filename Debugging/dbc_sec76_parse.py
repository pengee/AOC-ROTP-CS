# S3 (2026-12-13): parse sec76 = the UCharacterInfo design table (typeHash 0xB93D5E4BADCBD1A,
# 130 records, keyed form) out of CacheDB.dbc. The warmup body (sub_5F0E550) does
# provider.FindRow(0xB93D5E4BADCBD1A, key=task+16) - this file enumerates EVERY legal key/row
# so the S1D log-BP run can match its key value against row identities, and so the KaeM->VekF
# row pair (the body flip) becomes addressable.
#
# Known facts this builds on (r122/r123): section table entries are 32B: [typeHash u64][file
# offset u64][size u64][count u32] found by scanning the header region; sec76 records carry the
# 9B marker 62-A4-1F-D0-C0-55-26-75-63 preceded by a 0x5429E5.. id; sec161 = the 10,568-entry
# appearance index already dumped to appearance_index.json (guid -> name).
#
# Usage: python -I dbc_sec76_parse.py [stats|dump|match <u64hex>]
import struct, sys, os, json, re

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
OUT = r'D:/DEV/AOC/AOC-ROTP-CS/Debugging/output/dbc'
UCHARACTERINFO = 0xB93D5E4BADCBD1A
MARKER = bytes.fromhex('62A41FD0C0552675 63'.replace(' ', ''))

def load():
    with open(P, 'rb') as f:
        return f.read()

def find_sections(data):
    # section table: stride-32 entries [typeHash u64][off u64][size u64][count u32][8 pad?]
    # locate empirically: the UCharacterInfo hash bytes, then walk neighbours to fix base/stride.
    pat = struct.pack('<Q', UCHARACTERINFO)
    hits = [m.start() for m in re.finditer(re.escape(pat), data)]
    return hits

def walk_table(data, anchor):
    # from the anchor entry, walk backward while entries look sane (typeHash nonzero, off/size
    # inside file, count reasonable), stride 32
    n = len(data)
    def ok(ent):
        th, off, size, cnt = struct.unpack_from('<QQQI', data, ent)
        return th != 0 and 0 < off < n and 0 < size <= n and off + size <= n and 0 < cnt < 1000000
    start = anchor
    while start - 32 >= 64 and ok(start - 32):
        start -= 32
    entries = []
    i = start
    while ok(i):
        th, off, size, cnt = struct.unpack_from('<QQQI', data, i)
        entries.append({'table_off': i, 'typeHash': th, 'off': off, 'size': size, 'count': cnt})
        i += 32
    return start, entries

def strings_in(buf, minlen=4):
    return [s.decode('ascii', 'replace') for s in re.findall(rb'[\x20-\x7e]{%d,}' % minlen, buf)]

def parse_sec76(data, sec):
    blob = data[sec['off']:sec['off'] + sec['size']]
    pos = [m.start() for m in re.finditer(re.escape(MARKER), blob)]
    recs = []
    for k, p in enumerate(pos):
        id_lo = p - 8  # candidate: id occupies bytes before the marker (6B id + 2B leading?)
        raw8 = struct.unpack_from('<Q', blob, max(0, p - 6))[0] if p >= 6 else 0
        idb = blob[max(0, p - 6):p]
        idx = struct.unpack_from('<I', blob, p + len(MARKER))[0] if p + 13 <= len(blob) else None
        end = pos[k + 1] - 6 if k + 1 < len(pos) else len(blob)
        payload = blob[p + len(MARKER) + 4:end]
        recs.append({
            'marker_off': p, 'id6': idb.hex(), 'qword_at_id': raw8,
            'qword_at_p-8': struct.unpack_from('<Q', blob, p - 8)[0] if p >= 8 else None,
            'idx': idx, 'payload_len': len(payload),
            'payload_hex_head': payload[:32].hex(),
            'strings': strings_in(payload, 5)[:8],
        })
    return blob, recs

def main():
    data = load()
    cmd = sys.argv[1] if len(sys.argv) > 1 else 'stats'
    hits = find_sections(data)
    if cmd == 'stats':
        print('UCharacterInfo typeHash hits:', [hex(h) for h in hits])
        for h in hits[:4]:
            start, entries = walk_table(data, h)
            print(f'anchor {hex(h)}: table base {hex(start)}, {len(entries)} entries')
            for e in entries:
                if e['typeHash'] == UCHARACTERINFO or abs(e['table_off'] - h) <= 96:
                    print('  ', hex(e['typeHash']), 'off', hex(e['off']), 'size', e['size'], 'count', e['count'])
        return
    # dump / match: use the FIRST anchor that yields a table with a UCharacterInfo entry
    sec = None
    for h in hits:
        start, entries = walk_table(data, h)
        for e in entries:
            if e['typeHash'] == UCHARACTERINFO and e['count'] == 130:
                sec = e
                break
        if sec:
            break
    if not sec:
        print('sec76 not located'); return
    blob, recs = parse_sec76(data, sec)
    print(f"sec76 off={hex(sec['off'])} size={sec['size']} count={sec['count']} markers={len(recs)}")
    # join to the appearance index (guid -> name) if present
    idx_path = os.path.join(OUT, 'appearance_index.json')
    guid2name = {}
    if os.path.exists(idx_path):
        with open(idx_path, 'r', encoding='utf-8') as f:
            for ent in json.load(f):
                g = ent.get('guid') or ent.get('key')
                nm = ent.get('name')
                if g is not None and nm:
                    guid2name[int(g, 16) if isinstance(g, str) else g] = nm
    for r in recs:
        r['index_name'] = guid2name.get(r['qword_at_id']) or guid2name.get(r['qword_at_p-8'])
    out = os.path.join(OUT, 'characterinfo_rows.json')
    with open(out, 'w', encoding='utf-8') as f:
        json.dump({'section': sec, 'records': recs}, f, indent=1)
    print('wrote', out)
    for r in recs[:8]:
        print(hex(r['qword_at_id']), r['idx'], r['payload_len'], r['index_name'], r['strings'][:3])
    if cmd == 'match' and len(sys.argv) > 2:
        v = int(sys.argv[2], 16)
        for r in recs:
            if v in (r['qword_at_id'], r['qword_at_p-8']):
                print('MATCH', json.dumps(r, indent=1))

if __name__ == '__main__':
    main()
