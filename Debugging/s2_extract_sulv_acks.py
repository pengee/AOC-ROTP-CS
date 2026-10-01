#!/usr/bin/env python3
"""S2: mine the July capture (replay_data.bin) for the real server's S>C world-visibility
traffic — the response to the client's ServerUpdateLevelVisibility requests.

CAPTURE FRAMING (verified: all 29010 records walk to the exact EOF, sane seq chain):
  file header 34B (magic 'RPLY', version, count, ...);
  per record: ts(4) size(2) seq(2) ack(2) bunch_start_bit(2) bunch_bits(2)
              has_pkt_info(1) has_srv_frame(1) frame_time(1) jitter(2) hist_count(1)
              = 19B, then payload, then ONE trailing gap byte.
  bunch_start_bit (bsb) = the prefix end (152/160/162 = prefix variants); bb = the
  bunch-region bit count ending at the packet's termination.

KEY FINDINGS (2026-09-30, first decode pass):
- The capture is the REAL SERVER's SEND stream (all packets S>C-shaped; the client's
  C>S requests are NOT in this file — the C>S SULV fixtures in Tests/Resources came
  from a different, x64dbg-trace capture; confirmed: zero byte/bit-phase matches).
- 38 packets carry '_Generated_/' sub-level paths in raw ASCII bits (bsb 160/162,
  sizes 712-976B, seqs 14327-14643 = right after the join at 14269) — the real
  server's sub-level visibility/export response riding ch3-reliable bunches.
- The response payload contains an FName STREAM (each = [len32][ascii+NUL][num32]):
  the '_Generated_/XXXXX' sub-level path (num=0), then the outer chain
  'Verra_World_Master' (19B, num=0), 'PersistentLevel' (16B, num=0), then actor
  paths ('StaticMeshActor_UAID_...', num=nonzero) — path chains of actors inside
  the sub-levels. NOT the C++RE 'dispatch+name+txn+vis' ack shape (Ack_Wire_Format.md).
- A constant 200-zero-bit run precedes each packet's first path len32; per-packet
  varying fields sit before that. The exact bunch-header grammar (chSeq position,
  BDB, the zero run's meaning) is NOT yet pinned — the ch3-reliable header pattern
  [ctrl=0][pause=1][rel=1][SIP(3)] is found inside these packets, but the verified
  PacketParser yields no clean parse of the first bunch header at any start in
  [150,600) (probed via S2CaptureProbe.Sweep_ForcedBunchStarts — strict parser,
  restore-on-fail). NEXT: IDA the client's ch3 receive path for these packets
  (sub_3F2F820 chain) — no grammar enumeration against raw bits.

Output: Debugging/output/s2_ack_candidates.txt
"""
import struct
from pathlib import Path

ROOT = Path(__file__).resolve().parent
REPLAY = ROOT.parent / "src" / "Aoc.GameServer.Tests" / "Resources" / "replay_data.bin"
OUT = ROOT / "output" / "s2_ack_candidates.txt"

NEEDLE = "".join(f"{b:08b}"[::-1] for b in b"_Generated_/")


def walk_packets(raw):
    o = 34
    for idx in range(struct.unpack_from("<I", raw, 8)[0]):
        if o + 19 > len(raw):
            break
        (ts, raw_size, seq, ack, bsb, bb) = struct.unpack_from("<IHHHHH", raw, o)
        off = o + 19
        o += 19
        if raw_size == 0 or o + raw_size > len(raw):
            break
        yield idx, ts, seq, ack, bsb, bb, raw[off:off + raw_size]
        o += raw_size + 1


def to_bits(data):
    return "".join(str((data[b >> 3] >> (b & 7)) & 1) for b in range(len(data) * 8))


def read_string_stream(bits, start):
    """Decode [len32][ascii+NUL][num32] repeatedly; returns (strings, end_pos)."""
    p = start
    out = []
    while p + 40 < len(bits):
        ln = int(bits[p:p + 32][::-1], 2)
        if not (2 <= ln <= 300):
            break
        s = ""
        for c in range(ln - 1):
            s += chr(int(bits[p + 32 + c * 8:p + 32 + c * 8 + 8][::-1], 2))
        q = p + 32 + ln * 8
        num = int(bits[q:q + 32][::-1], 2)
        out.append((p, ln, s, num))
        p = q + 32
    return out, p


def main():
    lines = []
    say = lines.append
    raw = REPLAY.read_bytes()
    magic, version, count = struct.unpack_from("<III", raw, 0)
    say(f"capture: magic={magic:#x} version={version} count={count} size={len(raw)}")

    name_pkts = []
    sizes = {}
    npackets = 0
    for idx, ts, seq, ack, bsb, bb, pkt in walk_packets(raw):
        npackets += 1
        sizes[bsb] = sizes.get(bsb, 0) + 1
        bits = to_bits(pkt)
        h = bits.find(NEEDLE)
        if h >= 0:
            ns = h - 51 * 8  # the needle begins 51 chars into the full path
            L = ns - 32
            ln = int(bits[L:L + 32][::-1], 2)
            name_pkts.append((idx, ts, seq, bsb, bb, L, ln, bits, len(bits)))

    say(f"packets: {npackets}; bsb histogram: {sorted(sizes.items())}")
    say(f"'_Generated_/'-carrying packets: {len(name_pkts)}")
    say("")

    # aligned structural diff on the len32 position (rows with len==89)
    sel = [r for r in name_pkts if r[6] == 89]
    say(f"rows with len32==89: {len(sel)}")
    W = 400
    vary = ""
    for b in range(W):
        col = {r[7][r[5] - W + b] for r in sel if r[5] - W + b >= 0}
        vary += "?" if len(col) > 1 else (col.pop() if col else "-")
    say(f"bits [L-{W}, L) aligned at the path len32 ('?' = varies across packets):")
    for s in range(0, W, 40):
        say(f"  L-{W - s:4}: {sel[0][7][sel[0][5] - W + s:sel[0][5] - W + s + 40]}")
        say(f"          {vary[s:s + 40]}")
    say("")

    for idx, ts, seq, bsb, bb, L, ln, bits, nb in name_pkts[:8]:
        strings, endp = read_string_stream(bits, L)
        say(f"--- pkt#{idx} seq={seq} bsb={bsb} bb={bb} len32@{L}={ln} bits={nb} ---")
        # GUID before the path chain: [ObjectId 64][ServerId 32][Randomizer 32] at L-160,
        # then a 32-bit zero before the len32 (verified on pkt#62)
        g = L - 160
        if g >= 0:
            obj = int(bits[g:g + 64][::-1], 2)
            sid = int(bits[g + 64:g + 96][::-1], 2)
            rnd = int(bits[g + 96:g + 128][::-1], 2)
            say(f"    GUID@{g}: ObjectId={obj} (0x{obj:X}) ServerId={sid} Randomizer={rnd}; "
                f"[L-32-32,L-32)={int(bits[L-64:L-32][::-1], 2)}")
        for p, l2, s, num in strings:
            say(f"    @{p} len={l2} num={num} {s[:90]!r}")
        say(f"    stream ends at {endp}; remaining: {bits[endp:endp + 60]}")
        say("")

    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text("\n".join(lines) + "\n", encoding="utf-8")
    print("\n".join(lines))
    print(f"written: {OUT}")


if __name__ == "__main__":
    main()
