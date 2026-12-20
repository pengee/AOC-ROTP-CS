# r139 OFFLINE dig (D3.2 CLASS-DISPLAY LAW): dump the two class design tables the client
# resolves the replicated CombatInfo.PrimaryClassId against (IDA r128: FindRow(
# 0x2B2122875FCEE9FA = SEC44-class-table) returns byte row+64; the SEC25 pair table
# 0x7B15E94E64DC37E7 maps ids -> SEC44):
#   section idx 24 (cnt 25, the pair-map) and idx 43 (cnt 16, the class rows).
# Goal: per-class design ids (esp. MAGE) to parameterize Ch19WrapperEmitter.PrimaryClassId.
# Anchor: 0x000062CEC20F5679 = the BARD row the constant rides (hits: sec24 x5, sec43 rel 0x392).
import struct, re, sys

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'
PAIR_TH = 0x7B15E94E64DC37E7   # "sec25"
CLASS_TH = 0x2B2122875FCEE9FA  # "sec44"
BARD_ID = 0x000062CEC20F5679

data = open(P, 'rb').read()

def sections():
    # walk the stride-32 section table (r130 geometry: anchor via UCharacterInfo typeHash)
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
            ents.append({'idx': len(ents), 'typeHash': th, 'off': off, 'size': size, 'count': cnt})
            i += 32
        if len(ents) > 50:
            return ents
    return []

def hexwin(off, ln, label=''):
    b = data[off:off + ln]
    for i in range(0, len(b), 16):
        row = b[i:i + 16]
        print(f"  {off + i:08X}  {row.hex(' ')}  {''.join(chr(c) if 32 <= c < 127 else '.' for c in row)}")

def walk_records(lo, hi):
    """Best-effort: name-framed records [u32 nameLen][name+NUL][u32 size][payload] chained;
    fall back to raw dump windows on a stall."""
    recs, off = [], lo
    while off + 8 <= hi:
        nameLen = struct.unpack_from('<I', data, off)[0]
        if 2 <= nameLen <= 200 and off + 4 + nameLen + 4 <= hi:
            raw = data[off + 4:off + 4 + nameLen]
            if raw[-1] == 0 and all(0x20 <= c < 0x7F for c in raw[:-1]):
                size = struct.unpack_from('<I', data, off + 4 + nameLen)[0]
                payload = off + 8 + nameLen
                if payload + size <= hi and size < 200000:
                    recs.append((off, raw[:-1].decode('ascii'), payload, size))
                    off = payload + size
                    continue
        break
    return recs

ents = sections()
def sec(th):
    return next(e for e in ents if e['typeHash'] == th)

for label, th in [('PAIR sec24', PAIR_TH), ('CLASS sec43', CLASS_TH)]:
    e = sec(th)
    off, size = e['off'], e['size']
    print(f"=== {label}: idx={e['idx']} off={off} size={size} cnt={e['count']}")
    recs = walk_records(off, off + size)
    print(f"  chained name-framed records: {len(recs)} (expect {e['count']})")
    for roff, name, payload, psize in recs:
        pat = struct.pack('<Q', BARD_ID)
        mark = ' *** CONTAINS BARD ID ***' if pat in data[payload:payload + psize] else ''
        print(f"  rec @0x{roff:08X} name={name!r} payload=0x{payload:08X} size={psize}{mark}")
        ids = []
        for o in range(payload, payload + psize - 8):
            q = struct.unpack_from('<Q', data, o)[0]
            if 0x620000000000 <= q <= 0x62FFFFFFFFFF:
                ids.append((hex(o - payload), f'{q:016X}'))
        if ids:
            print(f"    0x62-family qwords (payload-rel): {ids[:12]}{'...' if len(ids) > 12 else ''}")
    if len(recs) < e['count']:
        end = recs[-1][2] + recs[-1][3] if recs else off
        print(f"  WALK STALLED after {len(recs)} recs at 0x{end:08X}; raw dump from stall (64B) + row heads:")
        hexwin(end, 64)

# byte +64 probe on the CLASS section: if the rows are name-framed, the IDA row+64 offset
# is RUNTIME-relative; print each class row's payload bytes 56..80 so the enum byte shape shows.
e = sec(CLASS_TH)
recs = walk_records(e['off'], e['off'] + e['size'])
print("\n=== CLASS rows: payload bytes [0..96] hex (row+64 lands inside)")
for roff, name, payload, psize in recs:
    ln = min(psize, 96)
    print(f"  {name!r}: {data[payload:payload + ln].hex(' ')}")
