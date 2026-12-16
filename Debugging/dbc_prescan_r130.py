# r130 OFFLINE (Q2/Q3): decide the client body lever by dumping the design tables that the
# client's appearance resolution reads (IDA 1a8d173a, Dec-9 build):
#   sub_5FECD20  ApplyAppearanceInfo: FindRow(0x30FB117541C5ABD /*SharedAppearanceInfo*/,
#                comp+0x4E0 SAII); caches row+248..304; slot TMap indexed by sub_61D8260 at
#                OWORD indices 67..102 (byte offsets 1072..1632; gender1/race2 = slot 89 = +1424).
#   sub_5FE2C90  GetAppearanceItemAssetPaths: FindRow(0x55A077F5C133D504, comp+0x560 RGA id).
# Known anchors: our emitted SAII 0x5429E4D51CE60000 (captured KaeM char), KaeM meshset id
# 0x625988E45679, VekF meshset id 0x62BB11D156BD, RGA typeHash 0x4895EF6DE5B8ACEE (sec244, 22).
# Questions:
#  A) does section typeHash 0x30FB117541C5ABD exist, and how many rows? (many => per-appearance
#     SAII rows exist => lever = pick the row whose DEFAULT slot is the VekF record)
#  B) which sec244 record contains the VekF meshset id => the VekF RGA record id
#  C) in the SAII row 0x5429E4D51CE60000: what 32B value sits at slot 67 (default) vs slot 89?
# Usage: python -I dbc_prescan_r130.py <cmd>
#   sections | rga | saii | slots <off> | find <u64hex> | win <off> <len>
import struct, sys, re, json

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
SAII_TYPE = 0x30FB117541C5ABD
RGA_TYPE = 0x4895EF6DE5B8ACEE
RGA_TYPE2 = 0x55A077F5C133D504   # the key GetAppearanceItemAssetPaths FindRows with
OUR_SAII = 0x5429E4D51CE60000
KAEM_MESHSET = 0x625988E45679
VEKF_MESHSET = 0x62BB11D156BD

def load():
    with open(P, 'rb') as f:
        return f.read()

def sections(data):
    # walk the stride-32 section table from the UCharacterInfo anchor (proven in dbc_sec76_parse)
    pat = struct.pack('<Q', 0xB93D5E4BADCBD1A)
    hits = [m.start() for m in re.finditer(re.escape(pat), data)]
    n = len(data)
    def ok(ent):
        if ent + 32 > n: return False
        th, off, size, cnt = struct.unpack_from('<QQQI', data, ent)
        return th != 0 and 0 < off < n and 0 < size <= n and off + size <= n and 0 < cnt < 10_000_000
    for h in hits:
        start = h
        while start - 32 >= 64 and ok(start - 32):
            start -= 32
        ents, i = [], start
        while ok(i):
            th, off, size, cnt = struct.unpack_from('<QQQI', data, i)
            ents.append({'idx': len(ents), 'table_off': i, 'typeHash': th, 'off': off, 'size': size, 'count': cnt})
            i += 32
        if len(ents) > 50:
            return start, ents
    return None, []

def show_sections(data):
    start, ents = sections(data)
    print(f'table base {hex(start)}, {len(ents)} sections')
    for e in ents:
        tag = ''
        if e['typeHash'] == SAII_TYPE: tag = '  <== SharedAppearanceInfo'
        if e['typeHash'] in (RGA_TYPE, RGA_TYPE2): tag = '  <== RGA'
        if e['typeHash'] == 0xB93D5E4BADCBD1A: tag = '  <== UCharacterInfo'
        print(f"[{e['idx']:3}] th={e['typeHash']:016X} off={e['off']:>10} size={e['size']:>8} cnt={e['count']:>6}{tag}")
    return ents

def sec_by_hash(ents, th):
    return [e for e in ents if e['typeHash'] == th]

def dump_rgа(data, ents):
    for e in sec_by_hash(ents, RGA_TYPE) + sec_by_hash(ents, RGA_TYPE2):
        blob = data[e['off']:e['off'] + e['size']]
        print(f"--- sec[{e['idx']}] th={e['typeHash']:016X} off={e['off']} size={e['size']} cnt={e['count']}")
        for name, pat in [('KAEM', KAEM_MESHSET), ('VEKF', VEKF_MESHSET)]:
            b = struct.pack('<Q', pat)
            hits = [m.start() for m in re.finditer(re.escape(b), blob)]
            print(f"  {name} meshset {pat:016X} hits in blob: {[hex(h) for h in hits[:20]]}{'...' if len(hits)>20 else ''}")
        # enumerate candidate record ids: every 0x4895...-keyed section uses keyed headers;
        # print any qword that looks like a design id 0x62........ family at 8-byte alignment
        ids = {}
        for off in range(0, len(blob) - 8, 8):
            q = struct.unpack_from('<Q', blob, off)[0]
            if 0x620000000000 <= q <= 0x62FFFFFFFFFF and (q >> 48) <= 0xFFFF:
                ids.setdefault(q, []).append(off)
        top = sorted(ids.items(), key=lambda kv: -len(kv[1]))[:15]
        for q, offs in top:
            print(f"  designid {q:016X} x{len(offs)} at {[hex(o) for o in offs[:6]]}")

def find_u64(data, ents, val):
    b = struct.pack('<Q', val)
    hits = [m.start() for m in re.finditer(re.escape(b), data)]
    # attribute to sections
    out = []
    for h in hits:
        sec = None
        for e in ents:
            if e['off'] <= h < e['off'] + e['size']:
                sec = e['idx']; break
        out.append((hex(h), sec if sec is not None else '-', hex(h - next((e['off'] for e in ents if e['off'] <= h < e['off']+e['size']), h))))
    print(f"find {val:016X}: {len(hits)} hits")
    for h, s, rel in out[:40]:
        print(f"  file={h} sec={s} rel={rel}")
    return hits, ents

def win(data, off, ln):
    b = data[off:off+ln]
    for i in range(0, len(b), 16):
        row = b[i:i+16]
        print(f"{off+i:08X}  {row.hex(' ')}  {''.join(chr(c) if 32 <= c < 127 else '.' for c in row)}")

def main():
    data = load()
    cmd = sys.argv[1] if len(sys.argv) > 1 else 'sections'
    _, ents = sections(data)
    if cmd == 'sections':
        show_sections(data)
    elif cmd == 'rga':
        dump_rgа(data, ents)
    elif cmd == 'saii':
        find_u64(data, ents, OUR_SAII)
        for e in sec_by_hash(ents, SAII_TYPE):
            print(f"SharedAppearanceInfo sec[{e['idx']}] off={e['off']} size={e['size']} cnt={e['count']}")
    elif cmd == 'find':
        find_u64(data, ents, int(sys.argv[2], 16))
    elif cmd == 'slots':
        off = int(sys.argv[2], 16)
        # dump the 32B slot entries 67..102 around a row base
        for i in range(64, 106):
            o = off + i * 16
            q0, q1 = struct.unpack_from('<QQ', data, o)
            mark = ''
            if q0 in (KAEM_MESHSET, VEKF_MESHSET) or q1 in (KAEM_MESHSET, VEKF_MESHSET): mark = ' <<<'
            if q0 == OUR_SAII or q1 == OUR_SAII: mark += ' (SAII)'
            print(f"slot {i:3} (+{i*16:4}) = {q0:016X} {q1:016X}{mark}")
    elif cmd == 'win':
        win(data, int(sys.argv[2], 16), int(sys.argv[3]) if len(sys.argv) > 3 else 128)
    else:
        print('unknown cmd')

if __name__ == '__main__':
    main()
