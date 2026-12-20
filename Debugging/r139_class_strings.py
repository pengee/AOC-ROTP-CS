# r139 OFFLINE dig step 2: decode the CLASS sec43 (typeHash 0x2B2122875FCEE9FA, 16 rows)
# and PAIR sec24 (0x7B15E94E64DC37E7, 25 rows) as binary tables: every ASCII string and
# every 0x5429/0x62/0x63-family design id (6-byte LE, stored at any alignment) with offsets,
# so name <-> design-id pairing per row becomes visible. BARD anchor 0x62CEC20F5679 at sec43 rel 0x392.
import struct, re

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
data = open(P, 'rb').read()
SEC43 = (12275869, 4300)   # off, size  (idx 43, cnt 16)
SEC24 = (12102675, 12839)  # off, size  (idx 24, cnt 25)

def fam6(q):
    return (q >> 40) in (0x62, 0x63, 0x5429) and (q >> 48) in (0x62, 0x63, 0x5429 & 0xFFFF)

def dump(name, off, size):
    blob = data[off:off + size]
    print(f"=== {name}: off={off} size={size}")
    events = []
    for m in re.finditer(rb'[\x20-\x7e]{3,64}', blob):
        s = m.group().rstrip(b'\x00').decode('ascii')
        # require a terminating NUL just after (a real string store) OR printable run ending in NUL
        end = m.end()
        if end < len(blob) and blob[end] == 0:
            events.append((m.start(), 'STR', s))
    for o in range(len(blob) - 8):
        q = struct.unpack_from('<Q', blob, o)[0]
        hi = q >> 40
        if hi in (0x62, 0x63, 0x5429):
            events.append((o, 'ID', f'{q:016X}'))
    events.sort()
    for o, kind, v in events:
        print(f"  +0x{o:04X} {kind} {v}")

dump('CLASS sec43', *SEC43)
dump('PAIR sec24', *SEC24)
