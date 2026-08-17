#!/usr/bin/env python3
"""Pin the EXACT char-data start (relative to bunch data start) for the SULV payload,
without assuming the 834-bit grid. Match the known constant prefix against every
candidate LSB-first 88-char window; the unique offset where all 63 prefix chars match
is the true start. Then report the header width (bits before it) and read the
immediately-preceding 32 bits as the candidate FString length."""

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
    r.bit(); r.bit()
    ch = r.sip()
    r.bit(); r.bit(); r.bit()
    r.ser_int(MAX_CHSEQ)
    r.bit()
    r.sip()
    bdb = r.ser_int(MAX_PKT_BITS)
    return ch, bdb, r.pos


def try_chars(data, ds, off, nchars, eff):
    r = R(data, pos=ds + off, eff=eff)
    out = []
    for _ in range(nchars):
        b = r.bits(8)
        if b is None:
            return None
        out.append(b)
    return bytes(out).decode("latin1", "replace")


PREFIX = "/Game/Levels/Verra_World_Master/Verra_World_Master/_Generated_/"


def main():
    d = open(os.path.join(RES, "cs_sulv_pkt19_964.bin"), "rb").read()
    ds = transport_start(d)
    r = R(d, pos=ds)
    ch, bdb, ds2 = parse_bunch(r)
    print(f"ds={ds} ds2(after bunch hdr)={ds2} ch={ch} bdb={bdb}")
    eff = ds + 7506

    # Scan candidate char starts: match the 63-char constant prefix.
    print("\n=== prefix match scan (offsets 60..120) ===")
    hits = []
    for off in range(60, 120):
        s = try_chars(d, ds, off, 63, eff)
        if s is not None and s == PREFIX:
            hits.append(off)
            # show the next 25 (variable) chars too
            full = try_chars(d, ds, off, 88, eff)
            print(f"  off={off}  MATCH  full88={full!r}")
    print(f"  prefix-match offsets: {hits}")

    if hits:
        cstart = hits[0]
        print(f"\nchar start = {cstart}  -> header width = {cstart} bits (payload-rel)")
        # read the 32 bits immediately before the char start
        r = R(d, pos=ds + cstart - 32, eff=eff)
        len32 = r.bits(32)
        print(f"  32 bits before char start = {len32} (expected 88)")
        # read the 49 header bits (offset 0..cstart-1)
        r = R(d, pos=ds, eff=eff)
        hdr = r.bits(cstart)
        print(f"  header[{0}..{cstart-1}] ({cstart}b) = {hdr} = 0x{hdr:x}")
        print(f"    bitstring(MSB..LSB) = {format(hdr, f'0{cstart}b')[::-1]}")
        # which bits set
        setbits = [i for i in range(cstart) if (hdr >> i) & 1]
        print(f"    set bit offsets (0=LSB): {setbits}")


if __name__ == "__main__":
    main()
