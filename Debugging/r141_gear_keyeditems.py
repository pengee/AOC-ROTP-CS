# r141 gear dig (step 12): THE KEYED ITEM RECORDS = the provider rows the client resolves
# design ids against (same law as ABILITY keyed records: [ITEM_TH][u64 99][u8 0x43][pad][u64 guid @+26]).
# Job: enumerate all keyed ITEM records (tag,99,0x43), map guid -> body region, and extract
# the display name = first ASCII-prefixed string in [keyed_hdr, next_keyed_hdr) after the
# FText key block (mirroring dbc_export_abilities pairing). Validate on the fixture ids.
import struct, re, os, sys, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dbc_dump

P = dbc_dump.P
OUT = r'D:/DEV/AOC/AOC-ROTP-CS/Debugging/output/dbc'
ITEM_TH = 0x6A09120ECC5D368D
FIX = {0x5429E585D93F0004:'eq1', 0x5429E50C59040156:'eq2', 0x5429E50C5907017C:'eq5',
       0x5429E50C590A01A2:'eq6', 0x5429E5E1EA100004:'eq15', 0x5429E57C5A600000:'eq16',
       0x5429E65F79FE0081:'eq17', 0x5429E44AA9AA0326:'eq23', 0x5429E92B1B6F0143:'eq26',
       0x5429E92B1B4C0142:'eq29', 0x5429E92B1B170140:'eq33', 0x5429E92B1AFA013F:'eq35',
       0x5429E92B1B2D0141:'eq38'}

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
    tag = struct.pack('<Q', ITEM_TH)
    keyed = []
    i = data.find(tag, 0, store_start)
    while i != -1:
        if i + 34 <= store_start and struct.unpack_from('<Q', data, i + 8)[0] == 99:
            g = struct.unpack_from('<Q', data, i + 26)[0]
            if g >> 48 in (0x5429, 0x542A):
                keyed.append((i, g))
        i = data.find(tag, i + 1, store_start)
    print('keyed ITEM records:', len(keyed))
    offs = [k for k, _ in keyed]

    def name_for(guid):
        k = next((j for j, (o, g) in enumerate(keyed) if g == guid), None)
        if k is None:
            return None
        start = keyed[k][0]
        end = keyed[k + 1][0] if k + 1 < len(keyed) else start + 4096
        # scan BACKWARD from the keyed header: the FText display entry precedes it (record body
        # layout: [name/key FText...][keyed header]). The r122 law: display entry -> NEXT keyed hdr.
        w = data[max(0, start - 2048):start]
        cands = []
        for m in re.finditer(rb'[\x20-\x7e]{3,80}\x00', w):
            s = m.group(0)[:-1].decode()
            q = max(0, start - 2048) + m.start() - 4
            if q >= 0 and struct.unpack_from('<I', data, q)[0] == len(s) + 1:
                cands.append((m.start(), s))
        return cands

    print('\nfixture keyed record names (length-prefixed strings in 2KB BEFORE each keyed hdr):')
    for v, lab in FIX.items():
        c = name_for(v)
        if c is None:
            print(f'  {v:016X} ({lab}): NOT a keyed guid')
        else:
            print(f'  {v:016X} ({lab}): {[s for _, s in c][-4:]}')

    # how many keyed guids are fixture-family / how many total in the 5429 family
    fam = sum(1 for _, g in keyed if g >> 48 in (0x5429, 0x542A))
    print('\nkeyed guid family count:', fam, '/', len(keyed))
    json.dump({str(g): o for o, g in keyed}, open(os.path.join(OUT, 'r141_keyed_item_index.json'), 'w'))
    print('wrote r141_keyed_item_index.json')

if __name__ == '__main__':
    main()
