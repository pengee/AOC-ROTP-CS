#!/usr/bin/env python3
"""Dump the C->S reliable-ch3 bunch payload (post-header) for a SULV fixture.

Uses the pinned grammar: transport (bunchStartBit) + header
(IsControl,IsReliable,ChIndex SIP,HasPME,HasMustMap,IsPartial,
 CheckSeq SerInt(1024), NameHardcoded+idx SIP, BDB SerInt(8192)) with NO IsPaused.
Then extracts the BDB payload bits as bytes and shows:
  - leading bytes (funcId region)
  - every '_Generated_/' FString occurrence (offset + decoded name)
  - const/var byte map across the payload
  - the trailing bits (payload is not always byte-aligned)
"""

import os
import sys

RES = os.path.join(os.path.dirname(__file__), "..", "src",
                   "Aoc.GameServer.Tests", "Resources")
MAGIC = 0x500C7696
MAX_PKT_BITS = 1024 * 8
MAX_CHSEQ = 1024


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
        return self.bits(1) == 1

    def ser_int(self, mx):
        if mx <= 1:
            self.pos += 1
            return 0
        acc = mask = 1
        while mask + acc < mx:
            if self.bit():
                acc |= mask
            mask <<= 1
        return acc

    def sip(self):
        val = shift = 0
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


def header(data):
    eff = strip_term(data)
    r = R(data, 0, eff)
    if r.bits(32) != MAGIC:
        return None
    r.bits(2); r.bits(3); r.bits(1)
    packed = r.bits(32)
    for _ in range((packed & 0x0F) + 1):
        r.bits(32)
    r.pos += 48
    if r.bit():
        r.ser_int(1024)
    r.bit()
    # bunch header (NO IsPaused)
    is_ctrl = r.bit()
    if is_ctrl:
        r.bit(); r.bit()
    is_rel = r.bit()
    ch = r.sip()
    r.bit(); r.bit(); is_partial = r.bit()
    check = r.ser_int(MAX_CHSEQ) if is_rel else None
    if is_partial:
        r.bit(); r.bit(); r.bit()
    name = None
    if is_rel:
        if r.bit():
            name = f"EName[{r.sip()}]"
        else:
            name = "FString"
    bdb = r.ser_int(MAX_PKT_BITS)
    return {"eff": eff, "is_rel": is_rel, "ch": ch, "check": check,
            "name": name, "bdb": bdb, "data_start": r.pos}


def payload_bits(data, data_start, bdb, eff):
    """Extract bdb bits starting at data_start as a little-endian int."""
    v = 0
    for i in range(bdb):
        bi = data_start + i
        if bi >= eff:
            break
        if (data[bi >> 3] >> (bi & 7)) & 1:
            v |= 1 << i
    return v


def int_to_le_bytes(v, nbits):
    n = (nbits + 7) // 8
    out = bytearray(n)
    for i in range(nbits):
        if (v >> i) & 1:
            out[i >> 3] |= 1 << (i & 7)
    return bytes(out)


def ascii_runs(b, minlen=5):
    runs = []
    i = 0
    n = len(b)
    while i < n:
        if 0x20 <= b[i] < 0x7F:
            j = i
            while j < n and 0x20 <= b[j] < 0x7F:
                j += 1
            if j - i >= minlen:
                runs.append((i, j, b[i:j].decode("latin1")))
            i = j
        else:
            i += 1
    return runs


def const_var(b, others):
    """For byte i, is it constant across all packets? (compared to same-index of others)"""
    n = len(b)
    res = []
    for i in range(n):
        c = all(o[i] == b[i] for o in others if i < len(o))
        res.append("C" if c else "v")
    return res


def main():
    files = sys.argv[1:] or [
        "cs_sulv_pkt19_964.bin",
        "cs_sulv_pkt20_130.bin",
    ]
    payloads = []
    metas = []
    for fn in files:
        data = open(os.path.join(RES, fn), "rb").read()
        h = header(data)
        pv = payload_bits(data, h["data_start"], h["bdb"], h["eff"])
        pb = int_to_le_bytes(pv, h["bdb"])
        payloads.append(pb)
        metas.append((fn, h, len(data)))
        print(f"== {fn} ({len(data)}B) rel={h['is_rel']} ch={h['ch']} "
              f"check={h['check']} name={h['name']} bdb={h['bdb']} "
              f"data@{h['data_start']} eff={h['eff']}")
        print(f"   payload bytes={len(pb)} (first 40): "
              f"{pb[:40].hex(' ')}")
        for (s, e, txt) in ascii_runs(pb, 5):
            print(f"   ASCII [{s}:{e}] {txt!r}")
        print(f"   tail (last 16B): {pb[-16:].hex(' ')}")
        print()

    # const/var map on the 964B family (first file) vs the others
    big = [p for p, (_, h, _) in zip(payloads, metas) if h["bdb"] > 5000]
    if big:
        ref = big[0]
        print(f"const/var map on {len(big)}x 964B-family (C=constant across all, v=varies):")
        cmap = const_var(ref, big[1:])
        i = 0
        segs = []
        while i < len(ref):
            j = i
            while j < len(ref) and cmap[j] == cmap[i]:
                j += 1
            segs.append((cmap[i], i, j - i))
            i = j
        print("  " + " ".join(f"{k}@{s}({ln})" for k, s, ln in segs))


if __name__ == "__main__":
    main()
