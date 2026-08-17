#!/usr/bin/env python3
"""Nail the per-cell wrapper of the C->S SULV payload.

Confirmed: the 964B payload = 9 cells x 834 bits; each cell carries an 88-char
ASCII package path at cell offset 81 (chars occupy offsets 81..784). This script
pins the wrapper around each path:
  * the 32 bits immediately before the path chars (offset 49..80) -- hypothesis:
    fixed-width 32-bit FString char-count (the UE5 net `Ar << int32` form),
  * the 49 header bits before that (offset 0..48),
  * the 49 footer bits after the 88 chars (offset 785..833),
and reports which wrapper bits are variable across the 6 packets.
"""

import os

HERE = os.path.dirname(__file__)
RES = os.path.join(HERE, "..", "src", "Aoc.GameServer.Tests", "Resources")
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
    is_ctrl = r.bit()
    is_rel = r.bit()
    ch = r.sip()
    if ch is None or ch > 100000:
        return None
    r.bit(); r.bit(); r.bit()  # pme, must, partial
    check_seq = r.ser_int(MAX_CHSEQ) if is_rel else None
    is_hard = r.bit()
    name_idx = r.sip() if is_hard else None
    bdb = r.ser_int(MAX_PKT_BITS)
    return {"ch": ch, "rel": is_rel, "check_seq": check_seq,
            "name_idx": name_idx, "bdb": bdb, "data_start": r.pos}


def cell_bits(data, ds, cell, n):
    """Read n payload bits starting at cell*834 (payload-relative)."""
    r = R(data, pos=ds + cell * 834, eff=ds + (cell + 1) * 834)
    return r.bits(n)


def cell_str(data, ds, cell, offset, nchars):
    r = R(data, pos=ds + cell * 834 + offset, eff=ds + (cell + 1) * 834)
    out = []
    for _ in range(nchars):
        out.append(r.bits(8))
    return bytes(out).decode("latin1", "replace")


def bitstring(v, n):
    return "".join(str((v >> i) & 1) for i in range(n - 1, -1, -1))


def main():
    fns = [f"cs_sulv_pkt{n}_964.bin" for n in (19, 21, 23, 25, 27, 29)]
    data = {fn: open(os.path.join(RES, fn), "rb").read() for fn in fns}
    ds = {}
    for fn in fns:
        r = R(data[fn]); r.pos = transport_start(data[fn])
        b = parse_bunch(r)
        ds[fn] = b["data_start"]

    d0 = data[fns[0]]
    s0 = ds[fns[0]]
    print("=== CELL 0 wrapper (pkt19) ===")
    hdr49 = cell_bits(d0, s0, 0, 49)
    len32 = cell_bits(d0, s0, 0, 32)
    # re-read len at offset 49
    r = R(d0, pos=s0 + 49); len32b = r.bits(32)
    foot49 = cell_bits(d0, s0, 0, 49)  # offset 0 -> wrong; read at 785
    r = R(d0, pos=s0 + 785); foot49 = r.bits(49)
    print(f"  header[0..48]  ({49}b) = {hdr49}  (0x{hdr49:013x})  bits={bitstring(hdr49,49)}")
    print(f"  len[49..80]   ({32}b) = {len32b}  (expected 88=0x58)")
    print(f"  footer[785..833] ({49}b) = {foot49}  (0x{foot49:013x})  bits={bitstring(foot49,49)}")
    print(f"  path chars[81..784] = {cell_str(d0, s0, 0, 81, 88)!r}")

    print("\n=== per-cell wrapper across 9 cells (pkt19) ===")
    print("  cell  hdr49     len32   footer49")
    for k in range(9):
        r = R(d0, pos=s0 + k * 834)
        h = r.bits(49)
        r2 = R(d0, pos=s0 + k * 834 + 49)
        ln = r2.bits(32)
        r3 = R(d0, pos=s0 + k * 834 + 785)
        f = r3.bits(49)
        print(f"  {k}   {h:8d}  {ln:8d}  {f:8d}")

    print("\n=== header[0..48] + footer[785..833] + len32 across the 6 packets (cell 0) ===")
    for field, off, n in (("hdr", 0, 49), ("len", 49, 32), ("foot", 785, 49)):
        vals = []
        for fn in fns:
            r = R(data[fn], pos=ds[fn] + off)
            vals.append(r.bits(n))
        uniq = sorted(set(vals))
        print(f"  {field}: {vals}")
        print(f"        unique={uniq}")


if __name__ == "__main__":
    main()
