"""
Analyze the exact wire format of chat message bunches in replay_data.bin.

Chat messages ride on channel 3 (PlayerController) as UE5 FStrings in
LSB-first bit-packed bunch payloads. A byte-level grep misses them because
they are not byte-aligned.

Replay record layout (little-endian):
  timestamp_ms(4) raw_size(2) seq(2) ack(2) bunch_start_bit(2) bunch_bits(2)
  has_pkt_info(1) has_srv_frame(1) frame_time(1) jitter(2) hist_count(1) raw(raw_size)
"""
import struct

REPLAY = r"D:\DEV\AOC\AOC-ROTP-CS\src\Aoc.GameServer.Tests\Resources\replay_data.bin"

TARGETS = [
    "hairless KITTY lol",
    "facts",
    "how goes today?",
    "it goes",
    "that good eh heh",
    "as good as it gets",
    "just ask GladIateher",
    "any JM carpenters, do you have the recipe for Glassveil Sunshard Shortbow",
    "get to play my favorite game and eat some well you know lol",
]


class Reader:
    """LSB-first bit reader over a byte buffer (Ue5BitReader semantics)."""

    def __init__(self, data):
        self.data = data
        self.total_bits = len(data) * 8
        self.pos = 0

    def read_bits(self, n):
        val = 0
        for i in range(n):
            bit_pos = self.pos + i
            byte_idx = bit_pos >> 3
            if byte_idx >= len(self.data):
                return 0
            bit = (self.data[byte_idx] >> (bit_pos & 7)) & 1
            val |= bit << i
        self.pos += n
        return val

    def read_bit(self):
        return self.read_bits(1)

    def read_byte(self):
        return self.read_bits(8)

    def read_sip(self):
        """LSB-first packed uint, continuation bit = bit0."""
        val = 0
        shift = 0
        for _ in range(10):
            b = self.read_bits(8)
            val |= ((b >> 1) & 0x7F) << shift
            if (b & 1) == 0:
                break
            shift += 7
        return val

    def read_serialize_int(self, max_val):
        """UE5 SerializeInt with early-exit encoding."""
        if max_val <= 1:
            return 0
        accum = 0
        mask = 1
        while mask + accum < max_val:
            bit = self.read_bit()
            if bit:
                accum |= mask
            mask <<= 1
        return accum

    def read_fstring(self):
        """UE5 FString: int32 length + chars."""
        length = self.read_bits(32)
        # signed 32-bit
        if length & 0x80000000:
            length = length - 0x100000000
        if length == 0:
            return ""
        if length < 0:
            # UTF-16
            count = -length
            chars = []
            for _ in range(count):
                code = self.read_bits(16)
                if code == 0:
                    break
                chars.append(chr(code))
            return "".join(chars)
        count = length
        out = []
        for _ in range(count):
            c = self.read_bits(8)
            if c == 0:
                break
            out.append(chr(c))
        return "".join(out)


def parse_bunch_header(r):
    """UE5 FNetBunch header. Returns dict or None."""
    start = r.pos
    h = {}
    h["is_control"] = r.read_bit()
    if h["is_control"]:
        h["is_open"] = r.read_bit()
        h["is_close"] = r.read_bit()
        if h["is_close"]:
            h["close_reason"] = r.read_serialize_int(15)
    h["is_paused"] = r.read_bit()
    h["is_reliable"] = r.read_bit()
    h["channel"] = r.read_sip()
    if h["channel"] is None or h["channel"] > 100000:
        return None
    h["has_package_map_exports"] = r.read_bit()
    h["has_must_map_guids"] = r.read_bit()
    h["is_partial"] = r.read_bit()
    if h["is_reliable"]:
        h["check_sequence"] = r.read_serialize_int(1024)
    if h["is_partial"]:
        h["partial_initial"] = r.read_bit()
        h["partial_has_comp_export"] = r.read_bit()
        h["partial_final"] = r.read_bit()
    if h["is_reliable"] or h["is_open"]:
        h["name"] = parse_static_name(r)
    h["bunch_data_bits"] = r.read_serialize_int(1024 * 8)
    h["data_start_bit"] = r.pos
    h["header_bits"] = r.pos - start
    return h


def parse_static_name(r):
    """EName index or FString with optional numeric suffix."""
    is_hardcoded = r.read_bit()
    if is_hardcoded:
        idx = r.read_sip()
        return f"EName[{idx}]"
    name = r.read_fstring()
    if name is None:
        return None
    num = r.read_bits(32)
    if num != 0:
        return f"{name}_{num}"
    return name


def find_all_occurrences(haystack_bytes, needle):
    """Find byte-level occurrences (for byte-aligned cases)."""
    res = []
    start = 0
    while True:
        i = haystack_bytes.find(needle, start)
        if i == -1:
            break
        res.append(i)
        start = i + 1
    return res


def main():
    with open(REPLAY, "rb") as f:
        raw = f.read()

    # header
    magic, version, count = struct.unpack_from("<III", raw, 0)
    print(f"magic={magic:#x} version={version} count={count}")
    o = 34
    packets = []
    for i in range(count):
        if o + 19 > len(raw):
            break
        (ts, raw_size, seq, ack, bsb, bb, hpi, hsf, ft, jit, hc) = struct.unpack_from(
            "<IHHHHHBBBHB", raw, o)
        o += 19
        if raw_size == 0 or raw_size > 65000 or o + raw_size > len(raw):
            break
        pkt = raw[o:o + raw_size]
        o += raw_size
        packets.append(dict(ts=ts, seq=seq, ack=ack, bsb=bsb, bb=bb,
                            hpi=hpi, hsf=hsf, ft=ft, jit=jit, hc=hc, raw=pkt))
    print(f"loaded {len(packets)} packets")

    # Find chat packets: parse each packet, scan channel-3 bunches for target strings
    found = []
    for idx, pkt in enumerate(packets):
        p = pkt["raw"]
        if len(p) < 4:
            continue
        # Strip termination bit: UE5 packets end with a 1 bit + zero padding
        # Determine outer bits like Ue5Primitives.StripTermination
        outer_bits = len(p) * 8
        # find last set bit position scanning from end
        # termination = trailing '1' bit
        # scan from the end byte-by-byte
        # find the last byte that has a 1 bit; termination bit is the LSB-first
        # '1' bit in the final non-zero region
        end_bit = outer_bits
        # simple: walk bits from end
        while end_bit > 0:
            byte_idx = (end_bit - 1) >> 3
            bit_idx = (end_bit - 1) & 7
            if (p[byte_idx] >> bit_idx) & 1:
                break
            end_bit -= 1
        if end_bit == 0:
            continue
        outer_bits = end_bit  # position of termination bit itself

        # reader over whole packet, bunch parsing starts after outer header (38)
        r = Reader(p)
        # scan for target strings in channel-3 bunch payloads
        # first check: does this packet contain any target string at byte level?
        for t in TARGETS:
            tb = t.encode()
            for off in find_all_occurrences(p, tb):
                found.append((idx, pkt["seq"], off, t, "byte-aligned"))
                break
            # also UTF-16LE
            tb16 = t.encode("utf-16-le")
            for off in find_all_occurrences(p, tb16):
                found.append((idx, pkt["seq"], off, t, "utf16le"))
                break

    print(f"\n=== Byte-level matches (should be none or few) ===")
    for f in found:
        print(f"  pkt#{f[0]} seq={f[1]} off={f[2]} ({f[4]}): {f[3]}")

    # Now bit-level: parse bunches on channel 3 and decode FStrings in payload
    print(f"\n=== Channel-3 bunch analysis ===")
    ch3_bunches = []
    for idx, pkt in enumerate(packets):
        p = pkt["raw"]
        if len(p) < 4:
            continue
        r = Reader(p)
        # strip termination
        outer_bits = len(p) * 8
        while outer_bits > 0:
            byte_idx = (outer_bits - 1) >> 3
            bit_idx = (outer_bits - 1) & 7
            if (p[byte_idx] >> bit_idx) & 1:
                break
            outer_bits -= 1
        if outer_bits == 0:
            continue
        r.total_bits = outer_bits
        r.pos = 38  # outer header
        # read packed header (32)
        packed = r.read_bits(32)
        hist_count = (packed & 0xF) + 1
        # history words
        for _ in range(hist_count):
            r.read_bits(32)
        # custom field 48
        r.read_bits(48)
        # packet info
        if r.pos >= outer_bits:
            continue
        has_pi = r.read_bit()
        if has_pi:
            r.read_serialize_int(1024)
        has_sf = r.read_bit()
        if has_sf:
            r.read_bits(8)
        # bunch loop
        while r.pos < outer_bits:
            try:
                bh = parse_bunch_header(r)
            except Exception:
                break
            if bh is None:
                break
            if bh["channel"] == 3:
                # capture this bunch: data bits from data_start_bit
                bh["packet_idx"] = idx
                bh["pkt_seq"] = pkt["seq"]
                ch3_bunches.append(bh)
            # advance to next bunch
            r.pos = bh["data_start_bit"] + bh["bunch_data_bits"]
            if bh["bunch_data_bits"] == 0:
                break

    print(f"channel-3 bunches: {len(ch3_bunches)}")
    # For each channel-3 bunch, decode FStrings in the payload
    chat_msgs = []
    for bh in ch3_bunches:
        p = packets[bh["packet_idx"]]["raw"]
        r = Reader(p)
        r.pos = bh["data_start_bit"]
        # scan the payload: try reading serialized ints / sips / fstrings
        # Strategy: the chat FString sits at a consistent bit offset. Dump the
        # first 80 bits of payload as raw bits plus attempt structured parse.
        start = bh["data_start_bit"]
        # try: SIP(propIndex) SIP(payloadBits) FString...
        # Save position and try a heuristic parse
        snap = r.pos
        strings = []
        # heuristic: try reading alternating fields
        fields = []
        field_names = []
        # We'll do a field walk: SerializeInt(handle) SIP(bits) value... repeat
        r2 = Reader(p)
        r2.pos = snap
        end = snap + bh["bunch_data_bits"]
        guard = 0
        while r2.pos < end and guard < 20:
            guard += 1
            before = r2.pos
            handle = r2.read_serialize_int(37)
            fpos = r2.pos
            payload_bits = r2.read_sip()
            if payload_bits is None:
                break
            # try read FString if payload seems string-ish
            val_bytes = []
            for _ in range(payload_bits):
                val_bytes.append(r2.read_bit())
            # convert bits to bytes
            val = 0
            s = ""
            # try fstring decode from those bits
            vr = Reader(bytearray())
            vr2 = Reader(p)
            vr2.pos = fpos + 0
            # payload region starts at fpos... actually SIP consumed payload_bits
            # re-read as fstring: fstring length is in the payload
            vr3 = Reader(p)
            vr3.pos = fpos
            s = vr3.read_fstring()
            fields.append((before, handle, payload_bits, s))
            if s and any(t.lower() in s.lower() for t in TARGETS):
                strings.append(s)

        if strings:
            chat_msgs.append((bh, strings, fields))

    print(f"\n=== Chat messages decoded from channel-3 bunches ===")
    for bh, strings, fields in chat_msgs:
        print(f"  pkt#{bh['packet_idx']} seq={bh['pkt_seq']} dataStart={bh['data_start_bit']} bits={bh['bunch_data_bits']}")
        for s in strings:
            print(f"    CHAT: {s}")
        print(f"    fields:")
        for before, handle, pb, s in fields:
            print(f"      @bit{before} handle={handle} payloadBits={pb} str={s!r}")


if __name__ == "__main__":
    main()
