#!/usr/bin/env python3
"""S2/P2-A1 reconcile: decode the genuine pawn actor-root (A1) payloads under the
IDA-pinned client reader and measure the runtime handle Max.

Reader primitives (IDA-pinned 2026-10-03, AOCClient-Win64-Shipping.exe):
- slot-50 bounded SerializeInt  = sub_14F5520: value|=mask per set bit; continue while
  (mask<<1) + value < Max; overrun = error if a bit is needed past End.
  Max = headRange.start + 1 + headRange.count (sub_3F2DC60 Mode B).
- slot-51 NumPayloadBits        = sub_14F5750: 8-bit chunks, LSB = continuation,
  7 value bits per chunk, max 5 chunks; each chunk must fit before End.
- PreInit (stock, flag clear)   = sub_44E4A40: [1 magic bit][SIP(count)]
  [if magic: raw 32-bit 0xABADBE0D][client-side table walk - consumes NO wire bits];
  success requires count == 0.
- Field loop (sub_3F2F820): entries [SI(handle, Max)][SIP(npb)][npb bits] until
  Pos == End at entry (clean) - a handle landing in no range is consumed+skipped
  (null property, non-fatal).

Only Max is measured here (a client runtime constant): the winner must exhaust ALL
payloads exactly. Everything else is pinned grammar, not variant enumeration.

Output: Debugging/output/p2_a1_decode.txt
"""
import os
import sys

OUT_DIR = os.path.join(os.path.dirname(os.path.abspath(__file__)), "output")
PC_DIR = os.path.join(OUT_DIR, "PC")

MAGIC = 0xABADBE0D


class Overrun(Exception):
    pass


class BitReader:
    """LSB-first bit reader mirroring the client's FBitReader (+144 data, +160 End, +168 Pos)."""

    def __init__(self, data, bit_off, bit_len):
        self.data = data
        self.pos = bit_off
        self.end = bit_off + bit_len

    @property
    def left(self):
        return self.end - self.pos

    def bit(self):
        if self.pos >= self.end:
            raise Overrun("bit at %d >= end %d" % (self.pos, self.end))
        b = (self.data[self.pos >> 3] >> (self.pos & 7)) & 1
        self.pos += 1
        return b

    def raw(self, n):
        v = 0
        for i in range(n):
            v |= self.bit() << i
        return v

    def bounded_si(self, max_val):
        """sub_14F5520 mirror. Returns (value, bits_consumed)."""
        if max_val <= 1:
            return 0, 0
        mask = 1
        value = 0
        consumed = 0
        while True:
            if self.pos >= self.end:
                raise Overrun("boundedSI needs bit %d (end %d, Max %d)" % (self.pos, self.end, max_val))
            b = self.bit()
            consumed += 1
            if b:
                value |= mask
            mask <<= 1
            if mask + value >= max_val:
                break
        return value, consumed

    def sip(self):
        """sub_14F5750 mirror (chunked varint, LSB continuation, max 5 chunks)."""
        value = 0
        shift = 0
        chunks = 0
        while True:
            if self.pos + 8 > self.end:
                raise Overrun("sip chunk at %d (end %d)" % (self.pos, self.end))
            chunk = self.raw(8)
            value |= (chunk >> 1) << shift
            if chunk & 1:
                chunks += 1
                shift += 7
                if chunks < 5:
                    continue
            break
        return value


def load(path):
    with open(path, "rb") as f:
        return f.read()


def block_span(data):
    """Parse the first content block of a reassembled pawn-open bunch.
    Layout (client-trace-pinned): SNA ends @680; block @680 = [h0][h1] + SIP(npb) + payload."""
    r = BitReader(data, 680, len(data) * 8 - 680)
    h0 = r.bit()
    h1 = r.bit()
    npb = r.sip()
    payload_start = r.pos
    return h0, h1, npb, payload_start


def decode_payload(data, bit_off, npb, max_val, model="F"):
    """Decode one A1 payload under the pinned grammar with the given Max.
    model="F": fields from bit 0 (no PreInit prelude - the dispatcher's no-hasInit branch).
    model="P": stock PreInit first: [magic][SIP(count)][0xABADF00D dword if magic] + fields.
    Returns (ok, prelude_desc, entries, fail_reason)."""
    r = BitReader(data, bit_off, npb)
    try:
        prelude = "none"
        if model == "P":
            magic = r.bit()
            count = r.sip()
            if magic:
                dw = r.raw(32)
                if dw != MAGIC:
                    return False, "magic=%d count=%d dw=0x%08X (EXPECTED 0x%08X)" % (magic, count, dw, MAGIC), [], "magic dword mismatch"
            prelude = "magic=%d count=%d" % (magic, count)
            if count != 0:
                return False, prelude, [], "PreInit count != 0 (client requires count==0)"
        entries = []
        while r.pos < r.end:
            start = r.pos
            handle, hbits = r.bounded_si(max_val)
            npb_e = r.sip()
            val = r.raw(npb_e) if npb_e else 0
            entries.append((handle, hbits, npb_e, start, val))
        if r.pos != r.end:
            return False, prelude, entries, "overshoot"
        return True, prelude, entries, None
    except Overrun as e:
        return False, locals().get("prelude", "?"), locals().get("entries", []), "overrun: %s" % e


def main():
    lines = []
    chan_files = []
    for name in sorted(os.listdir(OUT_DIR)):
        if name.startswith("captured_pawn_spawn_reassembled_ch") and name.endswith(".bin"):
            chan_files.append(name)

    # Stage 1: parse block headers, sanity-check npb.
    payloads = []
    for name in chan_files:
        data = load(os.path.join(OUT_DIR, name))
        try:
            h0, h1, npb, pstart = block_span(data)
        except Overrun as e:
            lines.append("%-46s BLOCK-PARSE FAIL: %s" % (name, e))
            continue
        chan = name[len("captured_pawn_spawn_reassembled_ch"):-len(".bin")]
        lines.append("%-46s ch%-4s header=[%d][%d] npb=%d payload@%d (left=%d)"
                     % (name, chan, h0, h1, npb, pstart, len(data) * 8 - pstart))
        if h0 == 1 and h1 == 1 and 400 < npb < 900:
            payloads.append((chan, data, pstart, npb))

    lines.append("")
    lines.append("payloads usable: %d" % len(payloads))
    lines.append("")

    # Stage 2: PreInit shape census (Max-independent).
    for chan, data, pstart, npb in payloads:
        r = BitReader(data, pstart, npb)
        try:
            magic = r.bit()
            count = r.sip()
            extra = ""
            if magic:
                dw = r.raw(32)
                extra = " dw=0x%08X%s" % (dw, " ==MAGIC" if dw == MAGIC else " !=MAGIC(0x%08X)" % MAGIC)
            lines.append("ch%-4s PreInit: magic=%d count=%d%s -> prelude bits=%d"
                         % (chan, magic, count, extra, r.pos - pstart))
        except Overrun as e:
            lines.append("ch%-4s PreInit OVERRUN: %s" % (chan, e))
    lines.append("")

    # Stage 3: solve Max by exact exhaustion across all channels, both models.
    results = {}
    for model in ("F", "P"):
        for m in range(33, 4096):
            oks = 0
            detail = []
            for chan, data, pstart, npb in payloads:
                ok, prelude, entries, why = decode_payload(data, pstart, npb, m, model)
                if ok:
                    oks += 1
                detail.append((chan, ok, entries, why))
            results[(model, m)] = (oks, detail)

    best = sorted((k for k, (oks, _) in results.items() if oks == len(payloads) and payloads))
    lines.append("EXACT-exhaustion winners over all %d payloads (model, Max): %s"
                 % (len(payloads), best[:20] if best else "NONE"))
    lines.append("")

    # Stage 4: dump the winning decode (or the best partial) per channel.
    chosen = best[0] if best else None
    if chosen is None:
        # best partial: max oks, then fewest entries then lowest m
        ranked = sorted(results.items(), key=lambda kv: (-kv[1][0], kv[0][0], kv[0][1]))
        (model, m), (oks, detail) = ranked[0]
        lines.append("NO full match; best partial model=%s Max=%d (%d/%d ok):" % (model, m, oks, len(payloads)))
        chosen = (model, m)
        show = detail
    else:
        show = results[chosen][1]
        lines.append("WINNER model=%s Max=%d - per-channel entries:" % chosen)

    for chan, ok, entries, why in show:
        lines.append("")
        lines.append("ch%s %s%s" % (chan, "OK" if ok else "FAIL", "" if ok else "  (%s)" % why))
        for handle, hbits, npb_e, start, val in entries:
            lines.append("  @%-4d handle=%-4d (%d b) npb=%-3d val=0x%X"
                         % (start, handle, hbits, npb_e, val))

    out = os.path.join(OUT_DIR, "p2_a1_decode.txt")
    with open(out, "w", encoding="ascii", errors="replace") as f:
        f.write("\n".join(lines) + "\n")
    print("\n".join(lines[:40]))
    print("...")
    print("written %s" % out)


if __name__ == "__main__":
    sys.exit(main())
