"""Decode the wire format of chat message bunches in replay_data.bin.

Establishes the exact per-field bit layout that precedes the chat FString.

Structure observed in all 9 chat packets (payload-relative offsets):
  bits 0..60 (61 bits)        : prefix (content-block header + property fields)
  bit  61                     : FString(messageText)
  after message               : FString(senderName)
  then                        : trailing fields (channel info, etc.)
"""
import struct

REPLAY = r"D:\DEV\AOC\AOC-ROTP-CS\src\Aoc.GameServer.Tests\Resources\replay_data.bin"

# packet index -> (expected message, expected sender)
TARGETS = {
    3649: ("hairless KITTY lol", "GladIateher"),
    4052: ("facts", "Sumchad"),
    15298: ("how goes today?", "Cartaen"),
    17216: ("it goes", "Sumchad"),
    17923: ("that good eh heh", "Cartaen"),
    18361: ("as good as it gets", "Sumchad"),
    18967: ("just ask GladIateher", "GladIateher"),
    23888: ("any JM carpenters, do you have the recipe for Glassveil Sunshard Shortbow", "MrDe"),
    24399: ("get to play my favorite game and eat some well you know lol", "GladIateher"),
}


class R:
    """LSB-first bit reader (Ue5BitReader semantics)."""

    def __init__(self, data, base=0):
        self.data = data
        self.pos = base

    def bits(self, n):
        v = 0
        for i in range(n):
            p = self.pos + i
            v |= ((self.data[p >> 3] >> (p & 7)) & 1) << i
        self.pos += n
        return v

    def sip(self):
        v, shift = 0, 0
        for _ in range(10):
            b = self.bits(8)
            v |= ((b >> 1) & 0x7F) << shift
            if (b & 1) == 0:
                break
            shift += 7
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


def load():
    raw = open(REPLAY, "rb").read()
    magic, version, count = struct.unpack_from("<III", raw, 0)
    o = 34
    pkts = []
    for _ in range(count):
        if o + 19 > len(raw):
            break
        (ts, rs, seq, ack, bsb, bb, hpi, hsf, ft, jit, hc) = struct.unpack_from(
            "<IHHHHHBBBHB", raw, o)
        o += 20  # record metadata is 20 bytes
        if rs == 0 or rs > 65000 or o + rs > len(raw):
            break
        pkts.append((ts, seq, bsb, bb, raw[o:o + rs]))
        o += rs
    return pkts


def outer_bits(p):
    n = len(p) * 8
    while n > 0:
        if (p[(n - 1) >> 3] >> ((n - 1) & 7)) & 1:
            break
        n -= 1
    return n


def parse_static_name(r):
    is_hardcoded = r.bits(1)
    if is_hardcoded:
        idx = r.sip()
        return f"EName[{idx}]"
    name = r.fstring()
    num = r.bits(32)
    return name if num == 0 else f"{name}_{num}"


def parse_bunch_header(r):
    """Exact port of PacketParser.ParseBunchHeader. Returns dict or None."""
    start = r.pos
    h = {"header_start": start}
    h["is_ctrl"] = r.bits(1)
    if h["is_ctrl"]:
        h["is_open"] = r.bits(1)
        h["is_close"] = r.bits(1)
        if h["is_close"]:
            h["close_reason"] = r.serint(15)
    h["is_paused"] = r.bits(1)
    h["is_rel"] = r.bits(1)
    h["channel"] = r.sip()
    if h["channel"] is None or h["channel"] > 100000:
        return None
    h["has_pme"] = r.bits(1)
    h["has_mustmap"] = r.bits(1)
    h["is_partial"] = r.bits(1)
    if h["is_rel"]:
        h["check_seq"] = r.serint(1024)
    if h["is_partial"]:
        h["p_initial"] = r.bits(1)
        h["p_comp"] = r.bits(1)
        h["p_final"] = r.bits(1)
    if h["is_rel"] or h.get("is_open", 0):
        h["name"] = parse_static_name(r)
    h["data_bits"] = r.serint(8192)
    h["data_start"] = r.pos
    h["header_bits"] = r.pos - start
    return h


def parse_packet(pkt):
    """Parse packet into list of bunch dicts (full packet bit layout)."""
    p = pkt[4]
    outer = outer_bits(p)
    if outer < 102:
        return []
    r = R(p, base=38)
    packed = r.bits(32)
    hist = (packed & 0xF) + 1
    for _ in range(hist):
        r.bits(32)
    r.bits(48)  # custom field
    if r.pos >= outer:
        return []
    has_pi = r.bits(1)
    if has_pi:
        r.serint(1024)
    has_sf = r.bits(1)
    if has_sf:
        r.bits(8)
    bunches = []
    while r.pos < outer:
        try:
            bh = parse_bunch_header(r)
            if bh is None:
                break
            bunches.append(bh)
            r.pos = bh["data_start"] + bh["data_bits"]
            if bh["data_bits"] == 0:
                break
        except Exception:
            break
    return bunches


def dump_prefix(p, ds, dl):
    """Dump the 61-bit prefix with a bit-position-labeled string, then try
    content-block interpretations."""
    r = R(p, base=ds)
    bits = [r.bits(1) for _ in range(61)]
    # labeled string
    labeled = "".join(str(b) if i % 8 != 0 or i == 0 else " " + str(b) for i, b in enumerate(bits))
    print(f"  prefix bits (payload rel 0..60):")
    for i in range(0, 61, 8):
        chunk = bits[i:i + 8]
        byte = sum(chunk[j] << j for j in range(len(chunk)))
        idxs = " ".join(f"{i + j}:{chunk[j]}" for j in range(len(chunk)))
        print(f"    rel {i:2d}..{i + 7:2d} byte=0x{byte:02X}  {idxs}")

    # Interpretation A: V3 content-block header
    r2 = R(p, base=ds)
    ic = r2.bits(1)
    hr = r2.bits(1)
    print(f"  [V3] isChannelActor={ic} hasRep={hr}")
    if hr == 0:
        sub = r2.sip()
        stably = r2.bits(1)
        print(f"  [V3] sub-guid SIP={sub} stably={stably}")
        if not stably:
            bnew = r2.bits(1)
            print(f"  [V3] bNew={bnew}")
            if not bnew:
                hp = r2.bits(1)
                print(f"  [V3] hasPayload={hp}")
                if hp:
                    pb = r2.sip()
                    print(f"  [V3] payloadBits={pb}")
    else:
        pb = r2.sip()
        print(f"  [V3] actor-root payloadBits={pb}")
    print(f"  [V3] pos after block header (rel)={r2.pos - ds}")

    # Interpretation B: ReadPropertyChangeHeader (handle-based)
    r3 = R(p, base=ds)
    hdl = r3.serint(37)
    print(f"  [PCH] SerializeInt(handle,37)={hdl}")
    pb = r3.sip()
    print(f"  [PCH] SIP(payloadBits)={pb}  (pos rel={r3.pos - ds})")

    # Interpretation C: actor-root command stream (ReceiveProperties_r)
    r4 = R(p, base=ds)
    cmd = r4.sip()
    print(f"  [ARS] SIP(cmd)={cmd}")
    if cmd and cmd != 0:
        vbits = r4.sip()
        print(f"  [ARS] SIP(valueBits)={vbits} (pos rel={r4.pos - ds})")


def main():
    pkts = load()
    print(f"loaded {len(pkts)} packets")
    for idx in TARGETS:
        ts, seq, bsb, bb, p = pkts[idx]
        bunches = parse_packet(pkts[idx])
        ch3 = [b for b in bunches if b["channel"] == 3]
        if not ch3:
            print(f"pkt#{idx} seq={seq}: no ch3 bunch")
            continue
        bh = ch3[0]
        ds, dl = bh["data_start"], bh["data_bits"]
        msg, sender = TARGETS[idx]
        r = R(p, base=ds)
        m = r.fstring()  # dummy? no — must seek to rel 61 first
        r.pos = ds + 61
        m = r.fstring()
        s = r.fstring()
        ok_m = "OK" if m == msg else f"!! expect {msg!r}"
        ok_s = "OK" if s == sender else f"!! expect {sender!r}"
        print(f"\n=== pkt#{idx} seq={seq} ts={ts} ch3 headerBits={bh['header_bits']} "
              f"data=@{ds}+{dl} name={bh.get('name')}")
        print(f"  message@rel61: {m!r} {ok_m}")
        print(f"  sender       : {s!r} {ok_s}")
        print(f"  pos after sender rel={r.pos - ds}/{dl}, remaining={dl - (r.pos - ds)}b")
        dump_prefix(p, ds, dl)
        # trailing bits after sender
        rem_bits = [r.bits(1) for _ in range(dl - (r.pos - ds))]
        if rem_bits:
            hx = " ".join(f"{sum(rem_bits[j] << j for j in range(min(8, len(rem_bits) - i * 8))):02X}"
                          for i in range(0, (len(rem_bits) + 7) // 8))
            print(f"  trailing {len(rem_bits)}b: {hx}")


if __name__ == "__main__":
    main()