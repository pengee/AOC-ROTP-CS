"""Scan ALL channel-3 bunches for the chat wire pattern and build the full
inventory of (sip0, sip1, message, sender, tail). This reveals whether sip0/
sip1 correlate with message type/channel/length.
"""
import struct

REPLAY = r"D:\DEV\AOC\AOC-ROTP-CS\src\Aoc.GameServer.Tests\Resources\replay_data.bin"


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


def ch3_bunches(pkt):
    r = R(pkt)
    if r.outer < 102:
        return []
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
    out = []
    while r.pos < r.outer:
        try:
            is_ctrl = r.bits(1)
            if is_ctrl:
                r.bits(2)
            r.bits(1)
            is_rel = r.bits(1)
            ch = r.sip()
            if ch > 100000:
                return out
            r.bits(3)
            if is_rel:
                r.serint(1024)
            if is_rel:
                if r.bits(1):
                    r.sip()
                else:
                    r.fstring()
                    r.bits(32)
            dlen = r.serint(8192)
            ds = r.pos
            if ch == 3:
                out.append((ds, r.pos + dlen, dlen))
            r.pos = ds + dlen
            if dlen == 0:
                break
        except Exception:
            break
    return out


def main():
    pkts = load()
    print(f"scanned {len(pkts)} packets")
    found = []
    for idx, (ts, seq, p) in enumerate(pkts):
        for (ds, _, dlen) in ch3_bunches(p):
            if dlen <= 0 or ds + dlen > len(p) * 8:
                continue
            bits = [(p[(ds + i) >> 3] >> ((ds + i) & 7)) & 1 for i in range(dlen)]

            def b2i(off, n):
                return sum(bits[off + j] << j for j in range(min(n, dlen - off)))

            def sip_at(off):
                v, sh, i = 0, 0, off
                while i + 8 <= dlen:
                    b = b2i(i, 8)
                    v |= ((b >> 1) & 0x7F) << sh
                    i += 8
                    if (b & 1) == 0:
                        break
                    sh += 7
                return v, i - off

            # check block header [0][1]
            if bits[0] != 0 or bits[1] != 1:
                continue
            size, sb = sip_at(2)
            rel18 = 2 + sb
            # ensure FString at rel61 is plausible: len 2..200 printable
            f = _F(bits)
            f.pos = 61
            ln0 = None
            # peek length without FString side effect path
            ln = _peek_len(bits, 61)
            if not (2 <= ln <= 200):
                continue
            m = f.fstring()  # from rel61
            if not m or len(m) < 2 or not all(32 <= ord(c) < 127 for c in m):
                continue
            s = f.fstring()
            s0, n0 = sip_at(rel18)
            s1, n1 = sip_at(rel18 + n0)
            s2, n2 = sip_at(rel18 + n0 + n1)
            tail = bits[f.pos:]
            found.append((idx, ts, s0, s1, s2, m, s, tail))

    print(f"chat bunches with rel61 FString: {len(found)}\n")
    # group by sip0
    groups = {}
    for g in found:
        groups.setdefault(g[2], []).append(g)
    for k in sorted(groups):
        print(f"\n=== sip0={k} ({len(groups[k])} msgs) ===")
        for idx, ts, s0, s1, s2, m, s, tail in groups[k]:
            print(f"  pkt#{idx} ts={ts} sip1={s1} sip2={s2} {m!r} <- {s!r} tailBits={len(tail)}")


def _peek_len(bits, off):
    """Peek the 32-bit length at off (as unsigned) — for plausibility filter."""
    v = 0
    for j in range(32):
        if off + j < len(bits) and bits[off + j]:
            v |= 1 << j
    return v


class _F:
    def __init__(self, bits):
        self._d = bits
        self.pos = 0

    def bits(self, n):
        v = 0
        for i in range(n):
            v |= self._d[self.pos + i] << i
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