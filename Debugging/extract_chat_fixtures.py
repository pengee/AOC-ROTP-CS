"""Extract the 9 chat bunch payloads from replay_data.bin into fixture files
for the ChatWireFormatReader validation tests.

All channel-3 chat bunches have dataStart=208 (byte-aligned), so each fixture is
the byte slice raw[26 : ceil((208+dl)/8)] — i.e. starting exactly at the
[0][1] block header. Reader parses from fixture bit 0.
"""
import struct, os

REPLAY = r"D:\DEV\AOC\AOC-ROTP-CS\src\Aoc.GameServer.Tests\Resources\replay_data.bin"
OUT = r"D:\DEV\AOC\AOC-ROTP-CS\src\Aoc.Protocol.Tests\Resources"
PKTS = {
    3649: ("hairless KITTY lol", "GladIateher"),
    4052: ("facts", "Sumchad"),
    15298: ("how goes today?", "Cartaen"),
    17216: ("it goes", "Sumchad"),
    17923: ("that good eh heh", "Cartaen"),
    18361: ("as good as it gets", "Sumchad"),
    18967: ("just ask GladIateher", "Sumchad"),
    24399: ("get to play my favorite game and eat some well you know lol", "GladIateher"),
    23888: ("any JM carpenters, do you have the recipe for Glassveil Sunshard Shortbow", "MrDe"),
}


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


def ch3(pkt):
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
            is_ctrl = r.bits(1)
            if is_ctrl:
                r.bits(2)
            r.bits(1)
            is_rel = r.bits(1)
            ch = r.sip()
            if ch > 100000:
                return None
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
                return ds, dlen
            r.pos = ds + dlen
            if dlen == 0:
                break
        except Exception:
            break
    return None


def main():
    pkts = load()
    for idx, (msg, sender) in PKTS.items():
        _, seq, p = pkts[idx]
        found = ch3(p)
        if found is None:
            print(f"pkt#{idx} seq={seq}: no ch3")
            continue
        ds, dl = found
        # byte slice: start byte = ds//8 (208//8=26); end byte = ceil((ds+dl)/8)
        start_byte = ds // 8
        end_byte = (ds + dl + 7) // 8
        payload = p[start_byte:end_byte]
        name = f"chat_p{idx}.bin"
        open(f"{OUT}\\{name}", "wb").write(payload)
        print(f"pkt#{idx} seq={seq} ds={ds} dl={dl} bytes={start_byte}..{end_byte} "
              f"({len(payload)}B) -> {name}  msg={msg!r}")


if __name__ == "__main__":
    main()