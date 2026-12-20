# r141 gear dig (step 7):
#  (A) exact row keys incl ROW 0 (bytes before sec289 body) + full row-boundary hexdumps
#      (trailer / ASCII / class-row references).
#  (B) do the row keys (0x630F../0x6311.. family) or SEC44 class ids appear in any OTHER
#      section (join route)? count per section for each key.
#  (C) anchor-name sweep in sec161: every [u32 len]name[0] whose name matches the starter
#      families -> owning segment guid (Crude/Adventurer/Rusty/Dull/Musty/Splintered/Warped/
#      Brooksteel/Novice/Moonlight/Moon Key/Fishing/Hatchet/Mace/Wand/Scepter/Spellbook/Cloth/Linen).
import struct, re, os, sys, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import dbc_dump

P = dbc_dump.P
OUT = r'D:/DEV/AOC/AOC-ROTP-CS/Debugging/output/dbc'
K = bytes.fromhex('ECA7B84B5EFE9A3D63')
CLS = {  # SEC44 class rows (r139 law)
    'Ranger': 0x000062CEC1ED5678, 'Bard': 0x000062CEC20F5679, 'Cleric': 0x000062CEC23A567A,
    'Fighter': 0x000062CEC256567B, 'Rogue': 0x000062CEC312567C, 'Summoner': 0x000062CEC3A3567D,
    'Tank': 0x000062CEC4A1567E, 'Mage': 0x000062CEC52C567F,
}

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
    secs, _ = section_table(data)
    e = secs[289]
    lo = e['offset']
    print('(A) 128 bytes BEFORE sec289 body (row0 key should be there):')
    w = data[lo - 128:lo + 32]
    for i in range(0, len(w), 16):
        print(f"  {lo-128+i:09X}  {w[i:i+16].hex(' ')}  {''.join(chr(c) if 32<=c<127 else '.' for c in w[i:i+16])}")

    # row first-entry offsets from the previous parse (blob rel)
    heads = [0x10, 0x278, 0x4b0, 0x6c0, 0x928, 0xb38, 0xd48, 0xfb0]
    blob = data[lo:lo + e['size']]
    print('\nrow key candidates (u64 at head-40 and head-36):')
    keys = []
    for ri, h in enumerate(heads):
        k40 = struct.unpack_from('<Q', blob, h - 40)[0]
        k36 = struct.unpack_from('<Q', blob, h - 36)[0]
        keys.append((k40, k36))
        print(f'  row{ri}: head-40={k40:016X} head-36={k36:016X}')

    print('\ninter-row trailer dumps (last entry end -> next head):')
    # entry end = last entry guid + 8 + 8 + rest; use the 44B stride from head: each entry 44B
    for ri in range(7):
        # entries stride 0x2c=44 from head; count from u32 at head-2
        cnt = struct.unpack_from('<I', blob, heads[ri] - 4)[0]
        end = heads[ri] + 44 * cnt
        nxt = heads[ri + 1]
        w = blob[end:nxt]
        print(f'  row{ri}(n={cnt}) end=0x{end:x} next=0x{nxt:x} gap={nxt-end}:')
        for i in range(0, len(w), 16):
            print(f"    {lo+end+i:09X}  {w[i:i+16].hex(' ')}  {''.join(chr(c) if 32<=c<127 else '.' for c in w[i:i+16])}")

    print('\n(B) key/class id cross-reference per section:')
    gear_keys = [0x0000630F78A65678, 0x00006311E2B55678, 0x00006311E2CB5679,
                 0x00006311E302567A, 0x00006311E337567C, 0x00006311E345567D, 0x00006311E351567E]
    for label, v in [('GEARKEY ' + hex(k), k) for k in gear_keys] + list(CLS.items()):
        pat = struct.pack('<Q', v)
        cnt = {}
        for m in re.finditer(re.escape(pat), data):
            h = m.start()
            si = next((s['index'] for s in secs if s['offset'] <= h < s['offset'] + s['size']), None)
            cnt[si] = cnt.get(si, 0) + 1
        print(f'  {label} {v:016X}: {cnt if len(str(cnt))<160 else str(cnt)[:160]+"..."}')

    print('\n(C) sec161 anchor sweep:')
    e161 = secs[161]
    b = data[e161['offset']:e161['offset'] + e161['size']]
    pos = [m.start() for m in re.finditer(re.escape(K), b)]
    FAM = re.compile(r'^(Crude |Adventurer|Rusty |Dull |Musty |Splintered|Warped|Brooksteel|Novice |Moonlight|Moon Key|.*Fishing Pole|.*Hatchet|Rusty Mace|.*Wand|.*Scepter|.*Spellbook|Simple |Worn )')
    found = {}
    for m in re.finditer(rb'[\x20-\x7e]{3,60}\x00', b):
        nm = m.group(0)[:-1].decode()
        if not FAM.match(nm):
            continue
        # require len prefix
        i = m.start() - 4
        if i < 0 or struct.unpack_from('<I', b, i)[0] != len(nm) + 1:
            continue
        h = m.start()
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
        guid = None
        for go in (12, 9):
            v = struct.unpack_from('<Q', b, sp + go)[0]
            if v >> 48 in (0x5429, 0x542A):
                guid = v
                break
        if guid:
            found.setdefault(nm, set()).add(guid)
    for nm in sorted(found):
        print(f'  {nm!r}: ' + ', '.join('%016X' % g for g in sorted(found[nm])))
    json.dump({nm: sorted('%016X' % g for g in gs) for nm, gs in found.items()},
              open(os.path.join(OUT, 'r141_name_anchor.json'), 'w'), indent=1)

if __name__ == '__main__':
    main()
