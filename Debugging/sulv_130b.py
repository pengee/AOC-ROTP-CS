#!/usr/bin/env python3
"""Inspect the 5 x 130B SULV packets (BDB=834 = one cell). Confirm they are the
1-entry variant of the same RPC: same bunch header (ch, EName[102]) and the single
834-bit cell following the same [49b hdr][32b len][89 chars][41b foot] grammar."""

import os

RES = os.path.join(os.path.dirname(__file__), "..", "src",
                   "Aoc.GameServer.Tests", "Resources")
MAGIC = 0x500C7696
MAX_PKT_BITS = 1024 * 8
MAX_CHSEQ = 1024


class R:
    def __init__(self, data, pos=0, eff=None):
        self.d = data
        self.pos = pos
        self.eff = eff if eff is not None else len(data) * 8

    def bits(self, n):
        v = 0
        for i in range(n):
            bi = self.pos + i
            if bi >= self.eff:
                return None
            if (self.d[bi >> 3] >> (bi & 7)) & 1:
                v |= 1 << i
        self.pos += n
        return v

    def bit(self):
        v = self.bits(1)
        return None if v is None else v == 1

    def ser_int(self, mx):
        if mx <= 1:
            self.pos += 1
            return 0
        acc = 0
        mask = 1
        while mask + acc < mx:
            b = self.bit()
            if b is None:
                return None
            if b:
                acc |= mask
            mask <<= 1
        return acc

    def sip(self):
        val = 0
        shift = 0
        for _ in range(10):
            bv = self.bits(8)
            if bv is None:
                return None
            val |= (bv >> 1 & 0x7F) << shift
            if (bv & 1) == 0:
                break
            shift += 7
        return val


def transport_start(data):
    r = R(data)
    if r.bits(32) != MAGIC:
        return None
    r.bits(2); r.bits(3); r.bits(1)
    packed = r.bits(32)
    hc = (packed & 0x0F) + 1
    for _ in range(hc):
        r.bits(32)
    r.pos += 48
    has_pi = r.bit()
    if has_pi:
        r.ser_int(1024)
    r.bit()
    return r.pos


def parse_bunch(r):
    is_ctrl = r.bit()
    is_rel = r.bit()
    ch = r.sip()
    r.bit(); r.bit(); r.bit()
    cs = r.ser_int(MAX_CHSEQ) if is_rel else None
    is_hard = r.bit()
    ni = r.sip() if is_hard else None
    bdb = r.ser_int(MAX_PKT_BITS)
    return {"ctrl": is_ctrl, "rel": is_rel, "ch": ch, "cs": cs,
            "is_hard": is_hard, "ni": ni, "bdb": bdb, "ds": r.pos}


def main():
    fns = [(f"cs_sulv_pkt{n}_130.bin", n) for n in (20, 22, 24, 26, 28)]
    print("=== 130B packets: transport + bunch header + single cell ===")
    for fn, n in fns:
        d = open(os.path.join(RES, fn), "rb").read()
        t = transport_start(d)
        b = parse_bunch(R(d, pos=t))
        print(f"\npkt{n} ({len(d)}B): transport_start={t} ctrl={b['ctrl']} "
              f"rel={b['rel']} ch={b['ch']} cs={b['cs']} isHard={b['is_hard']} "
              f"nameIdx={b['ni']} bdb={b['bdb']} dataStart={b['ds']}")
        # single cell at dataStart
        base = b["ds"]
        r = R(d, pos=base, eff=len(d) * 8)
        hdr = r.bits(49)
        ln = r.bits(32)
        chars = [r.bits(8) for _ in range(ln)]
        foot = r.bits(41)
        flag = (hdr >> 46) & 1
        other = hdr & ~(1 << 46)
        path = bytes(chars).decode("latin1", "replace")
        print(f"  cell: flag46={flag} hdr_other=0x{other:x} len={ln} foot(41)={foot}")
        print(f"        path({ln} chars)={path!r}")
        # total bits consumed
        consumed = 49 + 32 + 8 * ln + 41
        print(f"  consumed={consumed} bits from dataStart; dataStart={base}; "
              f"end={base + consumed}; packet bits={len(d)*8}")
        # trailing bits after the cell (only what's left in the packet)
        remaining = len(d) * 8 - r.pos
        tail = r.bits(remaining) if remaining > 0 else 0
        print(f"  trailing {remaining} bits after cell = {tail} (0x{tail:x})")


if __name__ == "__main__":
    main()
