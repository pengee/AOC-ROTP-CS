#!/usr/bin/env python3
"""T1 grammar explorer: walk ch78 blocks region with candidate grammars,
validated against the GUID anchors (rnd=0x394B2249 pattern positions).

Anchors (ObjectId start bits): 883, 1030, 1166, 1372, 2048, 2348, 2736, 2893, 3242
Block headers must appear at anchor-2 (or the guid sits deeper inside a block).

Grammars to try:
  G1 = map_pc_v3_blocks.decode_content_block (SIP sub-guid, [1][0] no payload)
  G2 = G1 but sub-guid SIP value with LSB set (dynamic/new) => full 128-bit GUID follows
  G3 = C# ContentBlockReader forceUnconditional (known desync)
"""
import sys, os

BASE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "output")


def load(ch):
    with open(os.path.join(BASE, f"captured_pawn_spawn_reassembled_ch{ch}.bin"), "rb") as f:
        return f.read()


def read_bit(data, pos):
    return (data[pos >> 3] >> (pos & 7)) & 1


def read_bits_le(data, off, n):
    v = 0
    for i in range(n):
        v |= ((data[(off + i) >> 3] >> ((off + i) & 7)) & 1) << i
    return v


def sip(data, pos):
    v = 0
    shift = 0
    for _ in range(10):
        b = read_bits_le(data, pos, 8)
        pos += 8
        v |= ((b >> 1) & 0x7F) << shift
        if not (b & 1):
            break
        shift += 7
    return v, pos


def guid(data, pos):
    obj = read_bits_le(data, pos, 64)
    srv = read_bits_le(data, pos + 64, 32)
    rnd = read_bits_le(data, pos + 96, 32)
    return (obj, srv, rnd), pos + 128


ANCHORS = [883, 1030, 1166, 1372, 2048, 2348, 2736, 2893, 3242]
END = 4950
V3 = 807


def walk(data, start, grammar, maxblocks=60, verbose=True):
    pos = start
    blocks = []
    while pos < END and len(blocks) < maxblocks:
        s = pos
        has_rep = read_bit(data, pos); pos += 1
        is_actor = read_bit(data, pos); pos += 1
        desc = f'[{has_rep}][{is_actor}]'
        if is_actor:
            size, pos = sip(data, pos)
            if grammar == 'G1' and size == 0:
                blocks.append((s, pos, desc + f' ACTOR-ROOT SIP(0) TERMINATOR'))
                return blocks, pos, 'TERMINATOR'
            payload = (pos, pos + size)
            blocks.append((s, pos + size, desc + f' actor-root size={size}'))
            if pos + size > END:
                return blocks, pos, 'OVERFLOW'
            pos += size
        else:
            sv, pos = sip(data, pos)
            dynamic = sv & 1
            value = sv >> 1
            desc += f' subSIP={sv}(v={value},dyn={dynamic})'
            if grammar == 'G2' and dynamic and value >= 0x8000:
                g, pos = guid(data, pos)
                desc += f' GUID=0x{g[0]:X}/0x{g[1]:X}'
            stably = read_bit(data, pos); pos += 1
            desc += f' st={stably}'
            if has_rep:
                blocks.append((s, pos, desc + ' [1][0] no-payload'))
                continue
            if not stably:
                if grammar == 'G2':
                    bdeleted = read_bit(data, pos); pos += 1
                    desc += f' del={bdeleted}'
                    if bdeleted:
                        cr = read_bits_le(data, pos, 8); pos += 8
                        desc += f' cr=0x{cr:02X}'
                        blocks.append((s, pos, desc + ' DELETED'))
                        continue
                    cv, pos = sip(data, pos)
                    cdyn = cv & 1; cval = cv >> 1
                    desc += f' clsSIP={cv}'
                    if cdyn and cval >= 0x8000:
                        g, pos = guid(data, pos)
                        desc += f' clsGUID=0x{g[0]:X}'
                bhaspay = read_bit(data, pos); pos += 1
                desc += f' pay={bhaspay}'
                if bhaspay:
                    size, pos = sip(data, pos)
                    blocks.append((s, pos + size, desc + f' size={size}'))
                    if pos + size > END:
                        return blocks, pos, 'OVERFLOW'
                    pos += size
                else:
                    blocks.append((s, pos, desc))
            else:
                # stably-named with has_rep=0: G1 says payload SIP follows? code: only via has_rep path...
                # map_pc code: if b_has_rep: no payload. else (has_rep=0): dyn/class/haspayload path.
                # stably=1 with has_rep=0 not in map_pc oracle -> try direct payload SIP
                size, pos = sip(data, pos)
                blocks.append((s, pos + size, desc + f' stably-with-size={size}'))
                if pos + size > END:
                    return blocks, pos, 'OVERFLOW'
                pos += size
    return blocks, pos, 'END'


def main():
    data = load(78)
    for grammar in ('G1', 'G2'):
        blocks, endpos, status = walk(data, V3, grammar)
        print(f'=== grammar {grammar}: {len(blocks)} blocks, end={endpos}, status={status}')
        for (s, e, d) in blocks:
            mark = ' <<<GUID' if any(a == s + 2 or (s + 2 <= a <= s + 60) for a in ANCHORS) else ''
            print(f'  @{s:4d}..{e:4d} {d}{mark}')
        print()


if __name__ == '__main__':
    main()
