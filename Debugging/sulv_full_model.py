#!/usr/bin/env python3
"""Verify the full per-cell SULV model and tabulate the bit-46 flag pattern.

Hypothesis (from raw-bit dump, base = bunch-data-start 197):
  cell = [header 49b (0..48)] [len 32b (49..80) = 89] [89 chars (81..792)] [footer 41b (793..833)]
         total = 49+32+712+41 = 834 bits
  * len = 89 = 88 path chars + trailing NUL (char 88)
  * header bit 46 is a per-cell flag (0 for cells 0-4 in pkt19, 1 for 5-8)
Confirm: len==89 for every cell, char88==0, footer==0, and tabulate the flag +
the constant header bits for every (packet, cell).
"""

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
    r.bit(); r.bit()
    return r.pos


def parse_bunch(r):
    r.bit(); r.bit()
    ch = r.sip()
    r.bit(); r.bit(); r.bit()
    cs = r.ser_int(MAX_CHSEQ)
    r.bit()
    ni = r.sip()
    bdb = r.ser_int(MAX_PKT_BITS)
    return {"ch": ch, "cs": cs, "ni": ni, "bdb": bdb, "ds": r.pos}


def read_cell(data, ds, cell):
    base = ds + cell * 834
    r = R(data, pos=base, eff=ds + 7506)
    hdr = r.bits(49)
    ln = r.bits(32)
    chars = [r.bits(8) for _ in range(89)]
    foot = r.bits(41)
    return hdr, ln, chars, foot


def main():
    fns = [(f"cs_sulv_pkt{n}_964.bin", n) for n in (19, 21, 23, 25, 27, 29)]
    print(f"{'pkt':>4} {'cell':>4} {'len':>4} {'ch88':>5} {'foot(41)':>9} "
          f"{'flag46':>6} {'hdr_other':>12}  path-ID")
    flag_grid = {}
    for fn, n in fns:
        d = open(os.path.join(RES, fn), "rb").read()
        ds = transport_start(d)
        b = parse_bunch(R(d, pos=ds))
        for cell in range(9):
            hdr, ln, chars, foot = read_cell(d, b["ds"], cell)
            flag = (hdr >> 46) & 1
            other = hdr & ~(1 << 46)  # header bits excluding the flag
            c88 = chars[88]
            path = bytes(chars[:88]).decode("latin1", "replace")
            iid = path.rsplit("/", 1)[-1]
            print(f"{n:>4} {cell:>4} {ln:>4} {c88:>5} {foot:>9} {flag:>6} "
                  f"{other:>12}  {iid}")
            flag_grid.setdefault(fn, []).append(flag)
    print("\nflag rows (cells 0..8) per packet:")
    for fn, flags in flag_grid.items():
        print(f"  {fn}: {flags}")
    # unique constant header values (excluding flag bit)
    others = set()
    for fn, n in fns:
        d = open(os.path.join(RES, fn), "rb").read()
        ds = transport_start(d)
        b = parse_bunch(R(d, pos=ds))
        for cell in range(9):
            hdr, _, _, _ = read_cell(d, b["ds"], cell)
            others.add(hdr & ~(1 << 46))
    print(f"\nunique header-without-flag values: {[hex(x) for x in sorted(others)]}")


if __name__ == "__main__":
    main()
