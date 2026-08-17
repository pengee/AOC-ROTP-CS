#!/usr/bin/env python3
"""Parse C->S bunches with the reference grammar (Aoc.Protocol.Wire.PacketParser).

Two header variants are tried per packet so we can see which matches the client:
  A) WITH IsPaused   : IsControl,[IsOpen,IsClose[,CloseReason]],IsPaused,IsReliable,Ch,...
  B) WITHOUT IsPaused: IsControl,[IsOpen,IsClose[,CloseReason]],IsReliable,Ch,...
     (empirical: the ChIndex SIP byte 0x06 sits at bit154, i.e. only 2 bits precede it)

For each variant it loops the bunch header + payload (BunchDataBits) and reports how
many bunches cover the packet and how close the last bunch end is to the UE5
termination bit. strict=False never aborts on a BDB overrun, so the field trace is
always printable. Whichever variant cleanly tiles the packet is the real C->S grammar.

Primitives mirror Ue5BitReader: LSB-first bits, AoC low-bit SIP
(byte=((v&0x7F)<<1)|more), and SerializeInt (LSB-first accumulate to max).
"""

import os
import sys

RES = os.path.join(os.path.dirname(__file__), "..", "src",
                   "Aoc.GameServer.Tests", "Resources")
MAGIC = 0x500C7696
MAX_PKT_BITS = 1024 * 8
MAX_CHSEQ = 1024
MAX_ENAME = 0x2BF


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


def strip_term(data):
    last = data[-1]
    for i in range(7, -1, -1):
        if (last >> i) & 1:
            return (len(data) - 1) * 8 + i
    return len(data) * 8


def transport_start(data):
    r = R(data)
    if r.bits(32) != MAGIC:
        return None
    r.bits(2); r.bits(3); r.bits(1)
    packed = r.bits(32)
    hc = (packed & 0x0F) + 1
    for _ in range(hc):
        r.bits(32)
    r.pos += 48
    has_pi = r.bit()
    if has_pi:
        r.ser_int(1024)
    r.bit()  # hasFrame
    return r.pos


def parse_bunch(r, with_paused, strict=True, dbg=None):
    """Parse one bunch header. Returns a dict or None on a hard failure.

    strict=False: do NOT abort when BDB overruns eff — return the trace anyway.
    dbg, if given, collects (field=value@bitpos) strings in read order.
    """
    start = r.pos

    def log(field, val):
        if dbg is not None:
            dbg.append(f"{field}={val!r}@{r.pos}")

    is_ctrl = r.bit()
    log("IsControl", is_ctrl)
    is_open = is_close = False
    close_reason = None
    if is_ctrl:
        is_open = r.bit()
        log("IsOpen", is_open)
        is_close = r.bit()
        log("IsClose", is_close)
        if is_close:
            close_reason = r.ser_int(15)
            log("CloseReason", close_reason)
    if with_paused:
        log("IsPaused", r.bit())
    is_rel = r.bit()
    log("IsReliable", is_rel)
    ch = r.sip()
    log("ChIndex", ch)
    if ch is None or ch > 100000:
        return None
    has_pme = r.bit()
    log("HasPME", has_pme)
    has_must = r.bit()
    log("HasMustMap", has_must)
    is_partial = r.bit()
    log("IsPartial", is_partial)
    check_seq = None
    if is_rel:
        check_seq = r.ser_int(MAX_CHSEQ)
        log("CheckSeq", check_seq)
    if is_partial:
        log("PInitial", r.bit())
        log("PCOMP", r.bit())
        log("PFinal", r.bit())
    name = None
    if is_rel or is_open:
        is_hard = r.bit()
        log("NameHardcoded", is_hard)
        if is_hard:
            idx = r.sip()
            log("NameIdx", idx)
            if idx is None or idx >= MAX_ENAME:
                return None
            name = "None" if idx == 0 else f"EName[{idx}]"
        else:
            slen = r.sip()
            log("NameLen", slen)
            if slen is None:
                return None
            if slen > 0:
                raw = r.bits(slen * 8)
                if raw is None:
                    return None
                name = bytes((raw >> i) & 1 for i in range(slen * 8))[::-1].decode("latin1")
            else:
                name = ""
    bdb = r.ser_int(MAX_PKT_BITS)
    log("BunchDataBits", bdb)
    if bdb is None:
        return None
    if strict and r.pos + bdb > r.eff:
        return None
    hdr_bits = r.pos - start
    return {
        "ctrl": is_ctrl, "open": is_open, "close": is_close,
        "close_reason": close_reason, "rel": is_rel, "ch": ch,
        "has_pme": has_pme, "has_must": has_must, "partial": is_partial,
        "check_seq": check_seq, "name": name, "bdb": bdb,
        "data_start": r.pos, "end": r.pos + bdb, "hdr_bits": hdr_bits,
    }


def parse_packet(data, with_paused):
    start = transport_start(data)
    eff = strip_term(data)
    r = R(data, start, eff)
    bunches = []
    guard = 0
    while r.pos < eff and guard < 64:
        guard += 1
        b = parse_bunch(r, with_paused)
        if b is None:
            break
        bunches.append(b)
        r.pos = b["end"]
    return start, eff, bunches


def diagnose(data, with_paused):
    """Print the field-by-field trace of the FIRST bunch header, no abort."""
    start = transport_start(data)
    eff = strip_term(data)
    r = R(data, start, eff)
    dbg = []
    parse_bunch(r, with_paused, strict=False, dbg=dbg)
    return start, eff, dbg


def analyze(fn, path):
    data = open(path, "rb").read()
    print(f"== {fn} ({len(data)}B) ==")
    for label, wp in (("WITH IsPaused", True), ("NO IsPaused", False)):
        start, eff, bs = parse_packet(data, wp)
        if not bs:
            print(f"  [{label}] no bunches parsed (strict)")
            continue
        last_end = bs[-1]["end"]
        gap = eff - last_end
        print(f"  [{label}] start={start} eff={eff} bunches={len(bs)} "
              f"lastEnd={last_end} gapToTerm={gap}")
        for i, b in enumerate(bs):
            print(f"     #{i}: rel={int(b['rel'])} ctrl={int(b['ctrl'])} "
                  f"ch={b['ch']} check={b['check_seq']} name={b['name']!r} "
                  f"bdb={b['bdb']} data@{b['data_start']} end={b['end']} "
                  f"hdr={b['hdr_bits']}b")
    # raw field trace (NO IsPaused, non-strict) for the first bunch
    start, eff, dbg = diagnose(data, False)
    print(f"  [trace NO-IsPaused] start={start} eff={eff}")
    for line in dbg:
        print(f"     {line}")
    print()


if __name__ == "__main__":
    files = sys.argv[1:] or [
        "cs_sulv_pkt19_964.bin",
        "cs_sulv_pkt20_130.bin",
        "cs_sulv_pkt21_964.bin",
    ]
    for fn in files:
        analyze(fn, os.path.join(RES, fn))
