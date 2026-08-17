#!/usr/bin/env python3
"""Empirically decode the C->S SULV RPC payload (964B family) from captured bytes.

Approach (no captured bytes baked into any emitter; this is analysis only):
  * Reuse the confirmed transport + C->S bunch-header grammar (NO IsPaused).
  * The payload (BunchDataBits) is bit-packed LSB-first starting at data_start.
  * XOR the 6x 964B packets at the BIT level => variable bit ranges are the data
    fields (the 25-char _Generated_ IDs, timestamps, ...); constant ranges are
    structural (funcId, counts, the 63-char path prefix, ...).
  * Verify the two 88-char path char-regions decode LSB-first as ASCII.
"""

import os
import sys

HERE = os.path.dirname(__file__)
RES = os.path.join(HERE, "..", "src", "Aoc.GameServer.Tests", "Resources")
MAGIC = 0x500C7696
MAX_PKT_BITS = 1024 * 8
MAX_CHSEQ = 1024
MAX_ENAME = 0x2BF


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


def strip_term(data):
    last = data[-1]
    for i in range(7, -1, -1):
        if (last >> i) & 1:
            return (len(data) - 1) * 8 + i
    return len(data) * 8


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
    r.bit()  # hasPktInfo (0 for these)
    r.bit()  # hasFrameTime
    return r.pos


def parse_bunch(r):
    """Confirmed C->S header (NO IsPaused). Returns dict or None."""
    is_ctrl = r.bit()
    is_rel = r.bit()
    ch = r.sip()
    if ch is None or ch > 100000:
        return None
    has_pme = r.bit()
    has_must = r.bit()
    is_partial = r.bit()
    check_seq = r.ser_int(MAX_CHSEQ) if is_rel else None
    is_hard = r.bit()
    name_idx = r.sip() if is_hard else None
    bdb = r.ser_int(MAX_PKT_BITS)
    if bdb is None:
        return None
    return {
        "ctrl": is_ctrl, "rel": is_rel, "ch": ch, "has_pme": has_pme,
        "has_must": has_must, "partial": is_partial, "check_seq": check_seq,
        "is_hard": is_hard, "name_idx": name_idx, "bdb": bdb,
        "data_start": r.pos,
    }


def payload_bits(data):
    start = transport_start(data)
    r = R(data)
    r.pos = start
    b = parse_bunch(r)
    return b, r.pos, r


def extract(bunch, data):
    ds = bunch["data_start"]
    n = bunch["bdb"]
    r = R(data, pos=ds, eff=ds + n)
    out = []
    for _ in range(n):
        out.append(r.bits(1))
    return ds, out


def ranges_from_flags(flags):
    """flags: list of bool (True=variable). Return (start,len) runs of variable."""
    out = []
    n = len(flags)
    i = 0
    while i < n:
        if flags[i]:
            j = i
            while j < n and flags[j]:
                j += 1
            out.append((i, j - i))
            i = j
        else:
            i += 1
    return out


def decode_chars(data, ds, payload_bit, nchars):
    """Read nchars chars LSB-first starting at payload_bit (rel to ds)."""
    raw = data
    pos = ds + payload_bit
    s = []
    for _ in range(nchars):
        v = 0
        for i in range(8):
            v |= ((raw[(pos + i) >> 3] >> ((pos + i) & 7)) & 1) << i
        pos += 8
        s.append(v)
    return bytes(s).decode("latin1", "replace")


def main():
    fns = [f"cs_sulv_pkt{n}_964.bin" for n in (19, 21, 23, 25, 27, 29)]
    payloads = {}
    meta = {}
    for fn in fns:
        data = open(os.path.join(RES, fn), "rb").read()
        b, ds, _ = payload_bits(data)
        ds2, bits = extract(b, data)
        assert ds == ds2
        payloads[fn] = bits
        meta[fn] = (b, len(data))
        print(f"{fn}: hdr data_start={ds} bdb={b['bdb']} ch={b['ch']} "
              f"rel={b['rel']} check={b['check_seq']} name={b['name_idx']}")

    # All payloads must be same length.
    L = len(payloads[fns[0]])
    assert all(len(v) == L for v in payloads.values()), "payload length mismatch"
    print(f"\npayload bit length = {L}  ({L/8:.2f} bytes)")

    # Bit-level const/var across all 6.
    var = []
    for i in range(L):
        vals = {payloads[fn][i] for fn in fns}
        var.append(len(vals) > 1)
    runs = ranges_from_flags(var)
    print(f"\n=== VARIABLE bit ranges (payload-relative) across the 6 packets: {len(runs)} ===")
    for s, l in runs:
        print(f"  payload bit {s:5d} .. {s+l-1:<5d}  ({l:3d} bits)")

    # Payload is 9 cells x 834 bits. Each cell has a char region at offset 81
    # (88 chars) whose tail is a 25-char ID at offset 585.
    data19 = open(os.path.join(RES, fns[0]), "rb").read()
    ds19 = meta[fns[0]][0]["data_start"]
    print("\n=== per-cell char decode (cell k, offset 81, 88 chars) — pkt19 ===")
    for k in range(9):
        pb = 834 * k + 81
        if pb + 88 * 8 > L:
            print(f"  cell {k}: payload bit {pb} (OOB, stop)")
            break
        s = decode_chars(data19, ds19, pb, 88)
        printable = all(0x20 <= ord(c) < 0x7f for c in s)
        print(f"  cell {k}: payload bit {pb:4d} {'ASCII' if printable else 'RAW  '} {s!r}")

    # Also confirm the two known _Generated_ paths at their raw byte positions.
    print("\n=== raw-byte anchor decode (bit 1112 & 4448, 88 chars) — pkt19 ===")
    for label, rawbit in (("anchor1", 1112), ("anchor2", 4448)):
        pb = rawbit - ds19
        print(f"  {label}: payload bit {pb} -> {decode_chars(data19, ds19, pb, 88)!r}")


if __name__ == "__main__":
    main()
