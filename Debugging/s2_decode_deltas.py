#!/usr/bin/env python3
"""S2 pass 5: decode the ch14 delta bunches (bdb=62/31 = the actor updates) and the
7x ch3-reliable bdb=174 bunches, using the verified bunch-header grammar
(PacketParser.ParseBunchHeader) on the CORRECTED capture stream. With the marker
stripped, `bsb` is ALREADY the datagram bit offset of the bunch-stream start
(pkt#62: bsb=162 -> header [162,213) = 51 bits -> dstart 213 = export section).

Header order (verified): ctrl(1) [open(1) close(1) [closeReason SI(15)]] paused(1)
reliable(1) SIP(ch) pme(1) mbg(1) partial(1) [reliable: SI(chSeq,1024)]
[partial: initial(1) cef(1) final(1)] [reliable||open: static name]
SI(bdb, 8224-variable: 13 bits >=32, 14 bits <32).

Output: Debugging/output/s2_deltas.txt
"""
import struct
from pathlib import Path

ROOT = Path(__file__).resolve().parent
REPLAY = ROOT.parent / "src" / "Aoc.GameServer.Tests" / "Resources" / "replay_data.bin"
OUT = ROOT / "output" / "s2_deltas.txt"


def walk_packets(raw):
    o = 34
    for idx in range(struct.unpack_from("<I", raw, 8)[0]):
        if o + 19 > len(raw):
            break
        (ts, raw_size, seq, ack, bsb, bb) = struct.unpack_from("<IHHHHH", raw, o)
        off = o + 19 + 1  # marker byte
        o += 19 + raw_size + 1
        if raw_size == 0 or off + raw_size > len(raw):
            break
        yield idx, ts, seq, ack, bsb, bb, raw[off:off + raw_size]


def to_bits(data):
    return "".join(str((data[b >> 3] >> (b & 7)) & 1) for b in range(len(data) * 8))


class R:
    def __init__(self, bits, pos=0):
        self.b = bits
        self.p = pos

    def bit(self):
        v = int(self.b[self.p])
        self.p += 1
        return v

    def bits(self, n):
        v = int(self.b[self.p:self.p + n][::-1], 2)
        self.p += n
        return v

    def sip(self):
        """8-bit chunks, LSB = continuation."""
        v = 0
        shift = 0
        while True:
            byte = self.bits(8)
            v |= (byte >> 1) << shift
            if not (byte & 1):
                return v
            shift += 7

    def ser_int(self, maxv):
        """FBitReader::SerializeInt variable-width (early-exit mirror)."""
        if maxv <= 1:
            return 0
        v = 0
        written = 0
        mask = 1
        while mask + written < maxv:
            if self.bit():
                v |= mask
                written |= mask
            mask <<= 1
        return v


def parse_header(r, end):
    start = r.p
    b = {"start": start}
    b["ctrl"] = r.bit()
    if b["ctrl"]:
        b["open"] = r.bit()
        b["close"] = r.bit()
        if b["close"]:
            b["close_reason"] = r.ser_int(15)
    b["paused"] = r.bit()
    b["rel"] = r.bit()
    b["ch"] = r.sip()
    b["pme"] = r.bit()
    b["mbg"] = r.bit()
    b["partial"] = r.bit()
    if b["rel"]:
        b["chseq"] = r.ser_int(1024)
    if b["partial"]:
        b["p_init"] = r.bit()
        b["p_cef"] = r.bit()
        b["p_final"] = r.bit()
    if b["rel"] or b.get("open"):
        hard = r.bit()
        if hard:
            idx = r.sip()
            b["name"] = f"EName[{idx}]"
        else:
            ln = r.bits(32)
            if ln <= 0 or ln > 4096:
                return None
            s = bytes(r.bits(8) for _ in range(ln))
            b["name"] = s.decode("latin-1").rstrip("\x00")
            num = r.bits(32)
            if num:
                b["name"] += f"_{num}"
    b["bdb"] = r.ser_int(8224)
    b["dstart"] = r.p
    if r.p + b["bdb"] > end:
        return None
    return b


def main():
    lines = []
    say = lines.append
    raw = REPLAY.read_bytes()

    ch14_deltas = []   # (pkt, idx_in_pkt, header, bits)
    ch14_all = []
    ch3_rel_174 = []
    walk_fail = 0
    walk_ok = 0
    for idx, ts, seq, ack, bsb, bb, pkt in walk_packets(raw):
        bits = to_bits(pkt)
        end = len(bits)
        r = R(bits, bsb)
        bi = 0
        try:
            while r.p < end - 8:
                hstart = r.p
                b = parse_header(r, end)
                if b is None:
                    walk_fail += 1
                    break
                walk_ok += 1
                data = bits[b["dstart"]:b["dstart"] + b["bdb"]]
                ent = (idx, bi, seq, b, data)
                if b["ch"] == 14:
                    ch14_all.append(ent)
                    if b["bdb"] in (31, 62) and len(ch14_deltas) < 24:
                        ch14_deltas.append(ent)
                if b["ch"] == 3 and b["rel"] and b["bdb"] == 174 and len(ch3_rel_174) < 8:
                    ch3_rel_174.append(ent)
                r.p = b["dstart"] + b["bdb"]
                bi += 1
        except Exception:
            walk_fail += 1

    say(f"bunches walked: ok={walk_ok} fail={walk_fail}")
    say(f"ch14 bunches: {len(ch14_all)}; ch3-rel-bdb174: {len(ch3_rel_174)} (cap 8)")
    say("")

    say("=== ch14 small deltas (bdb 31/62) — candidate property-delta content ===")
    for idx, bi, seq, b, data in ch14_deltas:
        say(f"pkt#{idx} seq={seq} b#{bi} ch={b['ch']} rel={b['rel']} ctrl={b['ctrl']} "
            f"chseq={b.get('chseq')} name={b.get('name')} bdb={b['bdb']} hdrbits={b['dstart']-b['start']}")
        say(f"    bits: {data}")
        # candidate A: [SIP handle][SIP payloadBits][payload]
        r2 = R(data)
        try:
            h = r2.sip()
            n = r2.sip()
            say(f"    A: SIP handle={h} SIP n={n} remaining={len(data)-r2.p} "
                f"payload={data[r2.p:r2.p+n]}")
        except Exception as ex:
            say(f"    A failed: {ex}")
        # candidate B: [handle 8b? no] — dump byte view
        by = bytes(int(data[i:i+8][::-1], 2) for i in range(0, len(data) - 7, 8))
        say(f"    bytes: {' '.join(f'{x:02X}' for x in by)}")
        say("")

    say("=== ch3 reliable bdb=174 bunches ===")
    for idx, bi, seq, b, data in ch3_rel_174:
        say(f"pkt#{idx} seq={seq} b#{bi} chseq={b.get('chseq')} name={b.get('name')} "
            f"pme={b['pme']} partial={b['partial']} hdrbits={b['dstart']-b['start']}")
        by = bytes(int(data[i:i+8][::-1], 2) for i in range(0, len(data) - 7, 8))
        say(f"    bytes: {' '.join(f'{x:02X}' for x in by)}")
        # candidate: 17-bit V3 property header + handle(11 full) + SIP(129) + bit + 128 guid
        r2 = R(data)
        try:
            h17 = "".join(str(r2.bit()) for _ in range(17))
            say(f"    first17: {h17}  (possession header = 01111011000100000)")
        except Exception as ex:
            say(f"    fail: {ex}")
        say("")

    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text("\n".join(lines) + "\n", encoding="utf-8")
    print("\n".join(lines[:80]))
    print(f"... written: {OUT}")


if __name__ == "__main__":
    main()
