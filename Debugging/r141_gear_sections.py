# r141 gear dig (step 2): characterize the sections the fixture item ids live in
# (161 / 255 / 289 + cross-ref 26/143/155/223), and hex-dump the hit contexts so the
# row geometry + nearby NAME strings + any float (durability family 0/11/12/38) are visible.
import struct, re, os, sys

P = r'D:/DEV/AOC/GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/CacheDB.dbc'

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

def hexwin(data, off, ln, label=''):
    b = data[off:off + ln]
    for i in range(0, len(b), 16):
        row = b[i:i + 16]
        print(f"  {off + i:09X}  {row.hex(' ')}  {''.join(chr(c) if 32 <= c < 127 else '.' for c in row)}")

def main():
    data = open(P, 'rb').read()
    secs, store_start = section_table(data)
    for s in secs:
        if s['index'] in (26, 143, 155, 161, 223, 255, 289):
            print(f"sec[{s['index']:3}] th={s['typeId']:016X} off={s['offset']:>10} size={s['size']:>9} cnt={s['count']:>7}"
                  f"  est_row={s['size']/max(s['count'],1):.1f}")
    ids = [0x5429E585D93F0004, 0x5429E92B1B6F0143, 0x5429E57C5A600000]
    for v in ids:
        pat = struct.pack('<Q', v)
        print(f"\n=== id {v:016X} hit windows ===")
        for m in re.finditer(re.escape(pat), data):
            h = m.start()
            secno = next((s['index'] for s in secs if s['offset'] <= h < s['offset'] + s['size']), None)
            print(f"-- off {h} sec={secno} rel={hex(h - next(s['offset'] for s in secs if s['offset'] <= h < s['offset'] + s['size'])) if secno is not None else '-'}")
            hexwin(data, h - 48, 128)

if __name__ == '__main__':
    main()
