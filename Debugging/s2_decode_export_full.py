#!/usr/bin/env python3
"""S2 pass 4: decode the FULL export section of the ch14 open (pkt#62) — entries 3-6
of count=7 — with the grammar IDA-CONFIRMED in sub_42740F0 (UPackageMapClient::
InternalLoadObject, 2026-10-01):

  entry = [GUID 128b (obj u64 | sid u32 | rnd u32)]
          if obj == 0: NULL outer terminator, stop (no flags byte).
          [flags BYTE 8b: bit0=hasPath, bit1=noLoad, bit2=hasChecksum]
          if bit0: [recursive OUTER entry (deepest-first, full form)]
                   [path FStringAnsi: len32 (incl NUL) + bytes]
                   if bit2: [checksum u32]

Section header: [bHasRepLayoutExport=1 bit][NumGUIDs u32][entries x count].

Coordinates: bits are FULL-PAYLOAD positions (marker byte 0x01 included; the datagram
starts at payload bit 8). Pkt#62: bsb=162 (bunch region start), export section starts
at 213, bdb=7329 -> data region ends 213+7329 = 7542 (over-counts the trailing
sentinel+termination+pad ~6 bits; true end ~7536).

Output: Debugging/output/s2_export_full.txt
"""
import struct
from pathlib import Path

ROOT = Path(__file__).resolve().parent
REPLAY = ROOT.parent / "src" / "Aoc.GameServer.Tests" / "Resources" / "replay_data.bin"
OUT = ROOT / "output" / "s2_export_full.txt"


def walk_packets(raw):
    """CORRECTED framing (2026-10-01): record = [19B header][marker 0x01][datagram size B].
    The old walk read [size bytes starting at the marker] and pushed the datagram's LAST
    byte into a fictitious 'gap' slot. Stream bits = marker(8) + datagram(size*8)."""
    o = 34
    for idx in range(struct.unpack_from("<I", raw, 8)[0]):
        if o + 19 > len(raw):
            break
        (ts, raw_size, seq, ack, bsb, bb) = struct.unpack_from("<IHHHHH", raw, o)
        off = o + 19 + 1  # marker byte
        o += 19
        if raw_size == 0 or off + raw_size > len(raw):
            break
        yield idx, ts, seq, ack, bsb, bb, raw[off:off + raw_size]
        o += raw_size + 1


def to_bits(data):
    return "".join(str((data[b >> 3] >> (b & 7)) & 1) for b in range(len(data) * 8))


def bits_le(bits, p, n):
    """Read n bits LSB-first as an unsigned int."""
    if p + n > len(bits):
        raise EOFError(f"read {n} bits at {p} past end ({len(bits)})")
    return int(bits[p:p + n][::-1], 2)


class Dec:
    def __init__(self, bits):
        self.bits = bits
        self.log = []

    def guid(self, p):
        obj = bits_le(self.bits, p, 64)
        sid = bits_le(self.bits, p + 64, 32)
        rnd = bits_le(self.bits, p + 96, 32)
        return (obj, sid, rnd), p + 128

    def fstring_ansi(self, p):
        ln = bits_le(self.bits, p, 32)
        if ln <= 0 or ln > 4096:
            raise ValueError(f"bad FString len {ln} at {p}")
        raw = bytes(bits_le(self.bits, p + 32 + i * 8, 8) for i in range(ln))
        if raw and raw[-1] == 0:
            raw = raw[:-1]
        try:
            s = raw.decode("ascii")
        except UnicodeDecodeError:
            s = raw.decode("latin-1")
        return s, p + 32 + ln * 8

    def entry(self, p, depth=0):
        """One recursive export entry per sub_42740F0. Returns (dict, end_pos)."""
        start = p
        g, p = self.guid(p)
        obj, sid, rnd = g
        if obj == 0:
            return {"guid": g, "null": True, "start": start, "end": p}, p
        flags = bits_le(self.bits, p, 8)
        p += 8
        e = {"guid": g, "flags": flags, "start": start, "depth": depth}
        if flags & 1:  # bHasPath
            outer, p = self.entry(p, depth + 1)
            e["outer"] = outer
            s, p = self.fstring_ansi(p)
            e["path"] = s
            if flags & 4:  # bHasChecksum
                e["ck"] = bits_le(self.bits, p, 32)
                p += 32
        e["end"] = p
        return e, p

    def desc(self, e, indent=0):
        pad = "  " * indent
        g = e["guid"]
        if e.get("null"):
            return f"{pad}@{e['start']}..{e['end']} NULL-outer"
        out = (f"{pad}@{e['start']}..{e['end']} obj={g[0]} (0x{g[0]:X}) sid={g[1]} "
               f"rnd={g[2]} flags={e.get('flags', 0):#04x}")
        if "path" in e:
            ck = f" ck=0x{e['ck']:x}" if "ck" in e else ""
            out += f" path={e['path']!r}{ck}"
        if "outer" in e:
            out += "\n" + self.desc(e["outer"], indent + 1)
        return out


def main():
    lines = []
    say = lines.append
    raw = REPLAY.read_bytes()
    for idx, ts, seq, ack, bsb, bb, pkt in walk_packets(raw):
        if idx != 62:
            continue
        bits = to_bits(pkt)
        say(f"pkt#62 seq={seq} payload={len(pkt)}B bits={len(bits)} bsb={bsb} bb={bb}")
        p = 213  # export section start (datagram coords; marker stripped)
        rep = bits_le(bits, p, 1)
        p += 1
        count = bits_le(bits, p, 32)
        p += 32
        say(f"export@213: bHasRepLayoutExport={rep} NumGUIDs={count}")
        dec = Dec(bits)
        try:
            for i in range(count):
                e, p = dec.entry(p)
                say(f"--- entry {i} ---")
                say(dec.desc(e))
        except Exception as ex:
            say(f"!! decode error: {ex}")
        say(f"export section ends at {p}; bdb-exact data end = 213+7329 = 7542")
        remain = bits[p:p + 400]
        say(f"remaining from {p}: {remain}")
        break
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text("\n".join(lines) + "\n", encoding="utf-8")
    print("\n".join(lines))
    print(f"written: {OUT}")


if __name__ == "__main__":
    main()
