"""Dump the chat payload region byte structure across all 9 chat packets.

For each packet:
  - find the channel-3 bunch
  - show bits rel 0..17 (block header + SIP size) as labeled fields
  - show payload bytes rel 18..end
  - decode FStrings at rel 61 (message) and after (sender)
"""
import struct

REPLAY = r"D:\DEV\AOC\AOC-ROTP-CS\src\Aoc.GameServer.Tests\Resources\replay_data.bin"
PKTS = [3649, 4052, 15298, 17216, 17923, 18361, 18967, 23888, 24399]


def load():
    raw = open(REPLAY, "rb").read()
    o = 34
    pkts = []
    for _ in range(29010):
        (ts, rs, seq, ack, bsb, bb, hpi, hsf, ft, jit, hc) = struct.unpack_from(
            "<IHHHHHBBBHB", raw, o)
        o += 20
        if rs == 0 or rs > 65000 or o + rs > len(raw):
            break
        pkts.append((ts, seq, raw[o:o + rs]))
        o += rs
    return pkts


class R:
    """LSB-first reader over absolute packet bit positions."""

    def __init__(self, p):
        self.p = p
        self.pos = 0
        n = len(p) * 8
        while n > 0:
            if (p[(n - 1) >> 3] >> ((n - 1) & 7)) & 1:
                break
            n -= 1
        self.outer = n

    def bits(self, n):
        v = 0
        for i in range(n):
            pos = self.pos + i
            v |= ((self.p[pos >> 3] >> (pos & 7)) & 1) << i
        self.pos += n
        return v

    def sip(self):
        v, sh = 0, 0
        for _ in range(10):
            b = self.bits(8)
            v |= ((b >> 1) & 0x7F) << sh
            if (b & 1) == 0:
                break
            sh += 7
        return v

    def serint(self, mx):
        if mx <= 1:
            return 0
        acc, mask = 0, 1
        while mask + acc < mx:
            if self.bits(1):
                acc |= mask
            mask <<= 1
        return acc

    def fstring(self):
        ln = self.bits(32)
        ln = ln - 0x100000000 if ln & 0x80000000 else ln
        if ln == 0:
            return ""
        out = []
        for _ in range(abs(ln)):
            c = self.bits(16 if ln < 0 else 8)
            if c == 0:
                break
            out.append(chr(c))
        return "".join(out)


def parse_ch3(pkt):
    r = R(pkt)
    if r.outer < 102:
        return None
    r.pos = 38
    packed = r.bits(32)
    hist = (packed & 0xF) + 1
    for _ in range(hist):
        r.bits(32)
    r.bits(48)
    if r.pos < r.outer:
        if r.bits(1):
            r.serint(1024)
        if r.bits(1):
            r.bits(8)
    while r.pos < r.outer:
        try:
            start = r.pos
            is_ctrl = r.bits(1)
            if is_ctrl:
                is_open = r.bits(1)
                is_close = r.bits(1)
                if is_close:
                    r.serint(15)
            r.bits(1)  # paused
            is_rel = r.bits(1)
            ch = r.sip()
            if ch > 100000:
                return None
            r.bits(3)  # pme, mustmap, partial
            if is_rel:
                r.serint(1024)
            if is_rel or (is_ctrl and start >= 0):
                if r.bits(1):  # hardcoded name
                    r.sip()
                else:
                    r.fstring()
                    r.bits(32)
            dlen = r.serint(8192)
            ds = r.pos
            if ch == 3:
                return ds, dlen
            r.pos = ds + dlen
            if dlen == 0:
                break
        except Exception:
            break
    return None


def main():
    pkts = load()
    print("pkt   seq    rel18sip rel34sip rel42sip msg@rel61                sender                 tail")
    for idx in PKTS:
        _, seq, p = pkts[idx]
        found = parse_ch3(p)
        if found is None:
            print(f"pkt#{idx} seq={seq}: no ch3")
            continue
        ds, dl = found
        bits = [(p[(ds + i) >> 3] >> ((ds + i) & 7)) & 1 for i in range(dl)]

        def b2i(off, n):
            return sum(bits[off + j] << j for j in range(min(n, dl - off)))

        def sip_at(off):
            v, sh, i = 0, 0, off
            while i + 8 <= dl:
                b = b2i(i, 8)
                v |= ((b >> 1) & 0x7F) << sh
                i += 8
                if (b & 1) == 0:
                    break
                sh += 7
            return v, i - off

        ic, hr = bits[0], bits[1]
        size, size_bits = sip_at(2)
        rel18 = 2 + size_bits
        s0, n0 = sip_at(rel18)
        s1, n1 = sip_at(rel18 + n0)
        s2, n2 = sip_at(rel18 + n0 + n1)

        r2 = _R(bits)
        r2.pos = 61
        m = r2.fstring()
        s = r2.fstring()
        tail_bits = bits[r2.pos:dl]
        tail_hex = " ".join(f"{b2i(r2.pos + j, 8):02X}" for j in range(0, len(tail_bits), 8))
        print(f"{idx:6d} {seq:5d} {s0:5d}@{n0}b {s1:5d}@{n1}b {s2:5d}@{n2}b "
              f"{m[-26:]:<26} {s:<12.12} tail[{len(tail_bits)}b] {tail_hex}")


class _R:
    """Reader over the bit list (relative offsets)."""

    def __init__(self, bits):
        self._data = bits
        self.pos = 0

    def bits(self, n):
        v = 0
        for i in range(n):
            v |= self._data[self.pos + i] << i
        self.pos += n
        return v

    def fstring(self):
        ln = self.bits(32)
        ln = ln - 0x100000000 if ln & 0x80000000 else ln
        if ln == 0:
            return ""
        out = []
        for _ in range(abs(ln)):
            c = self.bits(16 if ln < 0 else 8)
            if c == 0:
                break
            out.append(chr(c))
        return "".join(out)


if __name__ == "__main__":
    main()