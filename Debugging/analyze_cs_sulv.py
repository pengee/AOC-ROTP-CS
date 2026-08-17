#!/usr/bin/env python3
"""First-principles RE of the C->S SULV gameplay datagram.

Reads the 11 committed fixtures (Resources/cs_sulv_pkt{19..29}_*.bin) and, for
each:
  1. Parses the transport header (outer 38b + packed 32b + hist words + 48b
     custom + PacketInfo) per docs/wire/Game_Packet_Wire_Format.md -> bunchStartBit.
  2. Parses the bunch header per the same doc section 5 (C->S: reliable,
     non-control) -> channel, reliable, bdb, chname, ...
  3. Dumps the RPC payload: printable-ASCII runs (to surface the _Generated_/
     level paths), leading-byte structure, and the UE5 termination bit.
  4. Across the 11 packets, builds a per-byte constant/variable map so we can
     see which bytes are transport/handle constants vs per-packet content.

This replaces hand-decoding: run `python analyze_cs_sulv.py`.
"""

import os
import sys

RES = os.path.join(os.path.dirname(__file__), "..", "src",
                   "Aoc.GameServer.Tests", "Resources")

FILES = [
    (19, "cs_sulv_pkt19_964.bin"),
    (20, "cs_sulv_pkt20_130.bin"),
    (21, "cs_sulv_pkt21_964.bin"),
    (22, "cs_sulv_pkt22_130.bin"),
    (23, "cs_sulv_pkt23_964.bin"),
    (24, "cs_sulv_pkt24_130.bin"),
    (25, "cs_sulv_pkt25_964.bin"),
    (26, "cs_sulv_pkt26_130.bin"),
    (27, "cs_sulv_pkt27_964.bin"),
    (28, "cs_sulv_pkt28_130.bin"),
    (29, "cs_sulv_pkt29_964.bin"),
]

MAGIC = 0x500C7696


class R:
    """LSB-first bit reader (UE5 FBitReader semantics)."""

    def __init__(self, data, pos=0):
        self.d = data
        self.pos = pos

    def bits(self, n):
        v = 0
        for i in range(n):
            bi = self.pos + i
            if bi >> 3 >= len(self.d):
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
        """AoC SerializeIntPacked: low-bit continuation. byte=((v&0x7F)<<1)|more"""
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


def parse_transport(data):
    """Returns (bunch_start_bit, info) or (None, info)."""
    info = {}
    r = R(data)
    magic = r.bits(32)
    if magic != MAGIC:
        return None, {"err": f"magic={magic:#x} != {MAGIC:#x}"}
    info["session"] = r.bits(2)
    info["client"] = r.bits(3)
    info["handshake"] = r.bits(1)
    packed = r.bits(32)
    if packed is None:
        return None, info
    info["seq"] = (packed >> 18) & 0x3FFF
    info["ack"] = (packed >> 4) & 0x3FFF
    hc = (packed & 0x0F) + 1
    info["hist"] = hc
    for _ in range(hc):
        info.setdefault("hist_words", []).append(r.bits(32))
    info["custom"] = bytes(data[r.pos >> 3:(r.pos >> 3) + 6])
    r.pos += 48
    has_pi = r.bit()
    info["has_pktinfo"] = has_pi
    if has_pi:
        info["jitter"] = r.bits(10)
    info["has_frame"] = r.bit()
    return r.pos, info


def parse_bunch(r):
    """Section-5 bunch header. Returns dict or None."""
    h = {}
    h["ctrl"] = r.bit()
    h["open"] = h["close"] = False
    if h["ctrl"]:
        h["open"] = r.bit()
        h["close"] = r.bit()
        if h["close"]:
            cr = r.ser_int(15)
            h["closereason"] = cr
            if cr is None:
                return None
    h["paused"] = r.bit()
    h["reliable"] = r.bit()
    h["ch"] = r.sip()
    if h["ch"] is None:
        return None
    h["exp"] = r.bit()
    h["guids"] = r.bit()
    h["partial"] = r.bit()
    if None in (h["exp"], h["guids"], h["partial"]):
        return None
    if h["reliable"]:
        h["chseq"] = r.ser_int(1024)
        if h["chseq"] is None:
            return None
    h["p_init"] = h["p_final"] = h["p_comp"] = False
    if h["partial"]:
        h["p_init"] = r.bit()
        h["p_final"] = r.bit()
        h["p_comp"] = r.bit()
        if None in (h["p_init"], h["p_final"], h["p_comp"]):
            return None
    if (h["reliable"] or h["open"]) and (not h["partial"] or h["p_init"]):
        h["chname_isindex"] = r.bit()
        if h["chname_isindex"] is None:
            return None
        if h["chname_isindex"]:
            h["chname"] = r.sip()
        else:
            slen = r.bits(32)
            if slen is None or slen > 255:
                return None
            raw = r.bits(slen * 8)
            h["chname"] = bytes((raw >> i) & 1 for i in range(slen * 8))[::-1].decode(
                "ascii", "replace")
        if h["chname"] is None:
            return None
    # BunchDataBits: serialize_int with large max (report width actually used)
    before = r.pos
    h["bdb"] = r.ser_int(1 << 30)
    if h["bdb"] is None:
        return None
    h["bdb_width"] = r.pos - before
    h["hdr_end"] = r.pos
    return h


def ascii_runs(b, minlen=4):
    runs = []
    i = 0
    while i < len(b):
        j = i
        while j < len(b) and (32 <= b[j] < 127):
            j += 1
        if j - i >= minlen:
            runs.append((i, i + j, b[i:j].decode("ascii")))
        i = j if j > i else i + 1
    return runs


def main():
    data_by_kind = {"964": [], "130": []}
    parsed = []
    for idx, fn in FILES:
        with open(os.path.join(RES, fn), "rb") as f:
            d = f.read()
        start, tinfo = parse_transport(d)
        h = parse_bunch(R(d, start)) if start else None
        parsed.append((idx, fn, d, tinfo, h))
        kind = "964" if len(d) == 964 else "130"
        data_by_kind[kind].append((idx, d))

    for idx, fn, d, tinfo, h in parsed:
        print(f"== pkt #{idx} ({fn}, {len(d)}B) ==")
        print(f"   transport: seq={tinfo.get('seq')} ack={tinfo.get('ack')} "
              f"hist={tinfo.get('hist')} hasPktInfo={tinfo.get('has_pktinfo')} "
              f"jitter={tinfo.get('jitter')} hasFrame={tinfo.get('has_frame')} "
              f"custom={tinfo.get('custom').hex() if tinfo.get('custom') else '?'}")
        print(f"   bunchStartBit={start}")
        if not h:
            print("   BUNCH HEADER PARSE FAILED")
            continue
        payload_start = h["hdr_end"]
        # termination: last set bit in the packet
        last = d[-1]
        term = (len(d) - 1) * 8 + 7
        for i in range(7, -1, -1):
            if (last >> i) & 1:
                term = (len(d) - 1) * 8 + i
                break
        # payload ends at min(hdr_end+bdb, term)
        pe = min(payload_start + h["bdb"], term)
        pb = payload_start >> 3
        pb_end = (pe + 7) >> 3
        payload = d[pb:pb_end]
        print(f"   bunch: reliable={h['reliable']} ctrl={h['ctrl']} ch={h['ch']} "
              f"chseq={h.get('chseq')} exp={h['exp']} guids={h['guids']} "
              f"partial={h['partial']} chnameIsIdx={h.get('chname_isindex')} "
              f"chname={h.get('chname')!r}")
        print(f"   bdb={h['bdb']} (width {h['bdb_width']}b) hdrEnd={payload_start} "
              f"payloadBytes={len(payload)} termBit={term}")
        runs = ascii_runs(payload)
        if runs:
            print(f"   ASCII runs in payload (offset from payload start):")
            for off0, off1, s in runs:
                print(f"     [{off0:4d}..{off1:4d}] {s!r}")
        else:
            print("   no ASCII runs (pure binary payload)")
        # first 32 bytes of payload
        print(f"   payload[0:32] = {payload[:32].hex()}")
        print()

    # constant/variable map per kind
    for kind in ("964", "130"):
        items = data_by_kind[kind]
        if not items:
            continue
        n = len(items)
        L = len(items[0][1])
        col = ["C" if all(d[i] == items[0][1][i] for _, d in items) else "v"
               for i in range(L)]
        # summarize runs of C/v
        print(f"== const/var map ({kind}B, {n} pkts, {L} bytes) ==")
        out = []
        i = 0
        while i < L:
            j = i
            while j < L and col[j] == col[i]:
                j += 1
            out.append(f"{col[i]}@{i:3d}({j - i:3d})")
            i = j
        print("   " + " ".join(out))
        print()


if __name__ == "__main__":
    main()
