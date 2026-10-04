#!/usr/bin/env python3
"""S1-1d: measure the packet tail (pad bits) on our emitted packets vs the genuine capture.

A UDP packet's bit content = transport + N bunches (header + BDB data). The client's
packet loop attempts another bunch header whenever bits remain (IDA: the loop runs to
AtEnd with no margin - finbunch memory), so any 1..7-bit byte-alignment pad becomes a
phantom header attempt -> "Bunch header overflowed" (LogNet Warning -> NetFaultState quota).

Question: does the genuine server's S->C packet stream land byte-exact (pad=0), or does
it pad too (=> the warning is normal and the quota logic differs)?

Ours:   aoc_spawn_dump.txt "WRAPPED PACKET" sections (21B transport + byte-rounded bunches).
Genuine: Debugging/output/replay_pkt*_raw.bin (extracted capture packets; framing probed).
"""
import glob
import os
import re
import sys

OUT_DIR = os.path.join(os.path.dirname(os.path.abspath(__file__)), "output")
DUMP = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "ClientLogs", "aoc_spawn_dump.txt")

MAX_PACKET_BITS = 8224  # BDB bound (PacketParser.MaxPktBits)


class Overrun(Exception):
    pass


class BR:
    def __init__(self, data, bit_off, bit_len):
        self.data = data
        self.pos = bit_off
        self.end = bit_off + bit_len

    @property
    def left(self):
        return self.end - self.pos

    def bit(self):
        if self.pos >= self.end:
            raise Overrun("bit %d >= %d" % (self.pos, self.end))
        b = (self.data[self.pos >> 3] >> (self.pos & 7)) & 1
        self.pos += 1
        return b

    def bits(self, n):
        v = 0
        for i in range(n):
            v |= self.bit() << i
        return v

    def sip(self):
        """8-bit chunks, LSB continuation, max 5 chunks."""
        v = 0
        shift = 0
        chunks = 0
        while True:
            if self.pos + 8 > self.end:
                raise Overrun("sip at %d (end %d)" % (self.pos, self.end))
            c = self.bits(8)
            v |= (c >> 1) << shift
            if c & 1:
                chunks += 1
                shift += 7
                if chunks < 5:
                    continue
            break
        return v

    def bounded_si(self, max_val):
        """sub_14F5520 mirror (the AoC bounded variable-width SerializeInt)."""
        if max_val <= 1:
            return 0
        mask = 1
        value = 0
        while True:
            if self.pos >= self.end:
                raise Overrun("si at %d (end %d, max %d)" % (self.pos, self.end, max_val))
            b = self.bit()
            if b:
                value |= mask
            mask <<= 1
            if mask + value >= max_val:
                break
        return value

    def fixed_si(self, max_val):
        """Stock SerializeInt read: ceil(log2(Max)) fixed bits, LSB-first."""
        n = max(max_val - 1, 1).bit_length()
        return self.bits(n)


def parse_bunch(r, s_to_c=True):
    """Parse one S->C bunch header; returns dict(ch, seq, bdb, header_bits)."""
    start = r.pos
    ctrl = r.bit()
    if ctrl:
        r.bit()  # bOpen
        bclose = r.bit()
        if bclose:
            r.fixed_si(7)
    r.bit()  # bRepPause
    rel = r.bit()
    ch = r.sip()
    r.bit()  # hasPme
    r.bit()  # hasMbg
    partial = r.bit()
    seq = None
    if rel:
        seq = r.fixed_si(1024)
    if partial:
        r.bits(3)
    # channel name: present when reliable||open (ctrl->bOpen already consumed); the
    # hardcoded form = [1][SIP idx]; bail on the string form.
    if rel or (ctrl and r.pos < r.end):
        # NOTE: the writer emits the name for reliable bunches; for ctrl bunches the
        # gate is (IsReliable || IsOpen) - we already consumed open. Conservative: read
        # the name gate only for reliable (our packets) / first-bit probe for ctrl.
        pass
    if rel:
        has_name = r.bit()
        if has_name:
            r.sip()
    bdb = r.bounded_si(MAX_PACKET_BITS)
    return dict(ch=ch, seq=seq, bdb=bdb, header_bits=r.pos - start, start=start)


def tail_report(name, data, start_bit, transport_bits):
    """Walk bunches; return (bunches, leftover_bits, ok)."""
    total_bits = len(data) * 8 - start_bit
    r = BR(data, start_bit, total_bits)
    bunches = []
    try:
        while r.left > 0:
            b = parse_bunch(r)
            if b["bdb"] > r.left:
                bunches.append((b["ch"], b["seq"], b["bdb"], "BDB>left"))
                r.pos = r.end
                return bunches, 0, False
            r.pos += b["bdb"]
            bunches.append((b["ch"], b["seq"], b["bdb"], b["header_bits"]))
        return bunches, r.left, True
    except Overrun as e:
        return bunches, r.left, "overrun: %s" % e


def ours():
    print("== OUR packets (aoc_spawn_dump.txt WRAPPED, 21B transport = 168 bits) ==")
    text = open(DUMP, encoding="utf-8", errors="replace").read()
    blocks = re.findall(r"--- bunch #\d+ \(WRAPPED PACKET (\d+)B\) ---\n(.*?)\n\n", text, re.S)
    if not blocks:
        # fall back: parse hex lines until blank
        blocks = re.findall(r"--- bunch #\d+ \(WRAPPED PACKET (\d+)B\) ---\n(.*?)(?:\n\n|\Z)", text, re.S)
    for size, body in blocks:
        hexs = "".join(re.findall(r"([0-9A-Fa-f]{2})", body))
        data = bytes.fromhex(hexs)
        bunches, leftover, ok = tail_report("ours", data, 168, 168)
        print("  pkt %5dB: bunches=%s leftover=%d bits ok=%s" % (len(data), [(c, s, bdb) for c, s, bdb, _ in bunches], leftover, ok))


def genuine():
    print("== GENUINE packets (replay_pkt*_raw.bin) ==")
    for path in sorted(glob.glob(os.path.join(OUT_DIR, "replay_pkt*_raw.bin"))):
        data = open(path, "rb").read()
        name = os.path.basename(path)
        for start, tag in ((0, "@0"), (38, "@38")):
            bunches, leftover, ok = tail_report(name, data, start, 0)
            n_parsed = sum(1 for b in bunches if isinstance(b[3], int))
            sane = ok is True and n_parsed >= 1 and all(0 <= b[0] < 256 for b in bunches)
            print("  %-28s %s: bunches=%d %s leftover=%d ok=%s%s" % (
                name, tag, len(bunches),
                [(c, s, bdb) for c, s, bdb, _ in bunches[:4]],
                leftover, ok, " <-- SANE" if sane else ""))
            if sane:
                break


if __name__ == "__main__":
    ours()
    print()
    genuine()
