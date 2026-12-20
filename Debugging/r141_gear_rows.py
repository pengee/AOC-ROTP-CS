# r141 gear dig (step 6): FULL sec289 parse + fixed sec161 guid->name (segment-ownership,
# collecting ALL [u32 33][hash32][u32 len][NAME] blocks per segment).
# Row split: entries [u32 rid][u64 guid][u64 sec161th][...44B]; rows are separated by non-entry
# runs; we print blob offsets so row heads/tails are visible, plus each row's distinct names.
import struct, re, os, sys, json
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

def build_name_index(b):
    """guid -> list of names (ALL name blocks in the owning segment)."""
    pos = [m.start() for m in re.finditer(re.escape(K), b)]
    idx = {}
    for k, p in enumerate(pos):
        end = pos[k + 1] if k + 1 < len(pos) else len(b)
        seg = b[p:end]
        if len(seg) < 40:
            continue
        guid = None
        for go in (12, 9):
            v = struct.unpack_from('<Q', seg, go)[0]
            if v >> 48 in (0x5429, 0x542A):
                guid = v
                break
        if guid is None:
            continue
        names = []
        for m in re.finditer(rb'([0-9A-F]{32})\x00', seg):
            q = m.end()
            for skip in range(0, 5):
                qq = q + skip
                if qq + 4 > len(seg):
                    break
                ln = struct.unpack_from('<I', seg, qq)[0]
                if 2 <= ln <= 120 and qq + 4 + ln <= len(seg):
                    s2 = seg[qq + 4:qq + 4 + ln].rstrip(b'\x00')
                    if s2 and all(32 <= c < 127 for c in s2):
                        names.append(s2.decode())
                        break
        idx.setdefault(guid, set()).update(names)
    return {g: sorted(ns) for g, ns in idx.items()}

def main():
    data = open(P, 'rb').read()
    secs, _ = section_table(data)
    e161 = secs[161]
    b = data[e161['offset']:e161['offset'] + e161['size']]
    names = build_name_index(b)
    json.dump({str(g): ns for g, ns in names.items()},
              open(os.path.join(OUT, 'r141_sec161_guid_names.json'), 'w'))
    print('guid->names entries:', len(names))

    e = secs[289]
    blob = data[e['offset']:e['offset'] + e['size']]
    sec161th = e161['typeId']
    entries = []
    o = 0
    while o + 24 <= len(blob):
        g = struct.unpack_from('<Q', blob, o)[0]
        t = struct.unpack_from('<Q', blob, o + 8)[0]
        if t == sec161th and (g >> 48) in (0x5429, 0x542A):
            rid = struct.unpack_from('<I', blob, o - 4)[0]
            entries.append((o - 4, rid, g))
            o += 16
        else:
            o += 1
    # group rows: a new row starts when the gap from prev entry > 44 (row trailer bytes)
    rows, cur = [], []
    for eo, rid, g in entries:
        if cur and eo - cur[-1][0] > 44:
            rows.append(cur)
            cur = []
        cur.append((eo, rid, g))
    if cur:
        rows.append(cur)
    print('rows found:', len(rows), 'entry counts:', [len(r) for r in rows])
    allg = {}
    for ri, r in enumerate(rows):
        print(f"\n=== sec289 ROW {ri} (blob {r[0][0]:#x}..{r[-1][0]:#x}) n={len(r)} ===")
        for eo, rid, g in r:
            ns = names.get(g, [])
            print(f"  +{eo:#06x} rid={rid:#08x} {g:016X}  {ns}")
            allg.setdefault(g, []).append(ri)
    print('\ndistinct guids across rows:', len(allg))
    for g, rs in sorted(allg.items(), key=lambda kv: kv[1]):
        print(f"  {g:016X} rows={rs} {names.get(g, [])}")
    json.dump({'rows': [[(eo, rid, str(g)) for eo, rid, g in r] for r in rows]},
              open(os.path.join(OUT, 'r141_sec289_rows.json'), 'w'), indent=1)

    # row heads: dump raw bytes before first entry of each row (look for class keys)
    print('\nrow head windows (blob-rel):')
    for ri, r in enumerate(rows):
        h = r[0][0]
        w = blob[max(0, h - 40):h + 8]
        print(f"  row{ri} head: {w.hex(' ')}")

if __name__ == '__main__':
    main()
