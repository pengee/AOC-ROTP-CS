import struct, os, re, json
P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'output')
data = open(P, 'rb').read()
ANCH = json.load(open(os.path.join(OUT, 'r141_sections.json')))['anchor']
def owner(off):
    return next((a['aidx'] for a in ANCH if a['off'] <= off < a['off'] + a['size']), None)
def dump(lo, ln, label):
    print(f'-- {label} [{lo:#x}] sec={owner(lo)}')
    for j in range(max(0, lo), min(len(data), lo + ln), 16):
        seg = data[j:j+16]
        f32 = struct.unpack_from('<f', data, j)[0] if j + 4 <= len(data) else 0
        u = struct.unpack_from('<I', data, j)[0]
        print('  %08x %s  %s   u32=%d f32=%.6g' % (j, seg.hex(' '),
              ''.join(chr(c) if 32 <= c < 127 else '.' for c in seg), u, f32))
a171 = ANCH[171]
print('anchor171 th=%s off=%d size=%d cnt=%s' % (a171['typeHash'], a171['off'], a171['size'], a171.get('count')))
# the sweep8 group: DEX@0x28cb4f8 CON@0x28cb538 STR@0x28cb578 WIS@0x28cb5b8 MEN@0x28cb5f8 INT@0x28cb638 (64B apart!)
dump(0x28cb4e0, 0x220, 'six-at-64B-interval group')
