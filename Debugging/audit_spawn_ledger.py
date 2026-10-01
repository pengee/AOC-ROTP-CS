#!/usr/bin/env python3
"""S1a audit: decode aoc_spawn_dump.txt (our outbound spawn packets) into a per-bunch
sequence ledger and correlate with ClientLogs/AOC.log (what the client actually got).

Mirrors the repo's own writers exactly:
- Ue5BitWriter: LSB-first bits, WriteSip (LSB-continuation), WriteSerializeInt
  (early-exit: while mask + written < max), AddTermination (1 bit + zero pad).
- GamePacketBuilder: magic(32) session(2) client(3) handshake(1) | packed(32)
  [seq14 <<18 | acked14 <<4 | hist-1] + hist words | custom 48b | pktinfo(1+10+1)
  | bunch(es) | sentinel '1' + termination '1' + pad.
- ActorBuilder.WriteBunchHeader: bControl [bOpen bClose (SerializeInt(0,7)) if ctrl]
  bRepPause bReliable SIP(ch) hasPme hasMbg bPartial [SerializeInt(chSeq,1024) if rel]
  [3 partial bits] [chName if rel] [SerializeInt(bdb, 8224) if not ctrl].

Output: Debugging/output/s1_spawn_ledger.txt
"""
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent
DUMP = ROOT.parent / "ClientLogs" / "aoc_spawn_dump.txt"
LOG = ROOT.parent / "ClientLogs" / "AOC.log"
OUT = ROOT / "output" / "s1_spawn_ledger.txt"


class BitReader:
    def __init__(self, data: bytes, bit_len: int):
        self.data = data
        self.bit_len = bit_len
        self.pos = 0

    def read_bit(self) -> int:
        if self.pos >= self.bit_len:
            raise EOFError(f"bit {self.pos} >= {self.bit_len}")
        b = (self.data[self.pos >> 3] >> (self.pos & 7)) & 1
        self.pos += 1
        return b

    def read_bits(self, n: int) -> int:
        v = 0
        for i in range(n):
            v |= self.read_bit() << i
        return v

    def read_sip(self) -> int:
        acc = 0
        shift = 0
        while True:
            b = self.read_bits(8)
            acc |= (b >> 1) << shift
            if not (b & 1):
                return acc
            shift += 7

    def read_serialize_int(self, max_val: int) -> int:
        # inverse of Ue5BitWriter.WriteSerializeInt (early-exit form)
        written = 0
        mask = 1
        while mask + written < max_val:
            if self.read_bit():
                written |= mask
            mask <<= 1
        return written

    def remaining(self) -> int:
        return self.bit_len - self.pos


def parse_dump(text: str):
    """Return list of dicts {idx, raw: bytes, wrapped: bytes}."""
    bunches = []
    cur = None
    mode = None
    for line in text.splitlines():
        m = re.match(r"--- bunch #(\d+) \(RAW (\d+)B\) ---", line)
        if m:
            cur = {"idx": int(m.group(1))}
            bunches.append(cur)
            mode = "raw"
            cur["raw"] = bytearray()
            continue
        m = re.match(r"--- bunch #(\d+) \(WRAPPED PACKET (\d+)B\) ---", line)
        if m:
            mode = "wrapped"
            cur["wrapped"] = bytearray()
            continue
        m = re.match(r"\s*([0-9A-Fa-f]+):\s+((?:[0-9A-Fa-f]{2}[ \t]+)+)", line)
        if m and mode:
            cur[mode] += bytes.fromhex(m.group(2).replace(" ", ""))
    return bunches


def effective_bits(data: bytes) -> int:
    """Position just past the last set bit (sentinel+termination are the trailing 1s)."""
    last = -1
    for i, b in enumerate(data):
        if b:
            last = max(last, i * 8 + (b.bit_length() - 1))
    return last + 1


def decode_bunch_header(r: BitReader):
    h = {"start_bit": r.pos}
    h["bControl"] = r.read_bit()
    if h["bControl"]:
        h["bOpen"] = r.read_bit()
        h["bClose"] = r.read_bit()
        if h["bClose"]:
            r.read_serialize_int(7)
    h["bRepPause"] = r.read_bit()
    h["bReliable"] = r.read_bit()
    h["channel"] = r.read_sip()
    h["hasPme"] = r.read_bit()
    h["hasMbg"] = r.read_bit()
    h["bPartial"] = r.read_bit()
    if h["bReliable"]:
        h["chSeq"] = r.read_serialize_int(1024)
    if h["bPartial"]:
        h["partialInitial"] = r.read_bit()
        h["partialCef"] = r.read_bit()
        h["partialFinal"] = r.read_bit()
    if h["bReliable"]:
        hard = r.read_bit()
        if hard:
            h["chName"] = f"EName[{r.read_sip()}]"
        else:
            ln = r.read_bits(32)
            chars = bytes(r.read_bits(8) for _ in range(max(0, ln - 1)))
            h["chName"] = f"soft({chars!r})+num{r.read_bits(32)}"
    if not h["bControl"]:
        h["bdb"] = r.read_serialize_int(8224)
    h["header_bits"] = r.pos - h["start_bit"]
    return h


def decode_packet(blob: bytes):
    data = blob
    eb = effective_bits(data)
    r = BitReader(data, eb)
    p = {}
    p["magic"] = r.read_bits(32)
    p["session"] = r.read_bits(2)
    p["client"] = r.read_bits(3)
    p["handshake"] = r.read_bit()
    packed = r.read_bits(32)
    p["seq"] = (packed >> 18) & 0x3FFF
    p["acked"] = (packed >> 4) & 0x3FFF
    hist_n = (packed & 0xF) + 1
    p["hist"] = [r.read_bits(32) for _ in range(hist_n)]
    p["custom"] = bytes(r.read_bits(8) for _ in range(6))
    p["hasPktInfo"] = r.read_bit()
    p["jitter"] = r.read_bits(10) if p["hasPktInfo"] else 0
    p["hasFrameTime"] = r.read_bit()
    p["bunch_start"] = r.pos
    p["bunches"] = []
    while r.remaining() > 8:
        try:
            h = decode_bunch_header(r)
        except EOFError as e:
            p["bunches"].append({"error": f"header EOF: {e}", "start_bit": r.pos})
            break
        if "bdb" in h:
            content_start = r.pos
            r.pos += h["bdb"]
            h["content_start"] = content_start
            h["content_ok"] = r.pos <= r.bit_len
        p["bunches"].append(h)
        if "bdb" not in h:
            break
        if r.remaining() <= 2:
            break
    p["bits_after_bunches"] = r.remaining()
    p["trailing_bits"] = [r.read_bit() for _ in range(min(r.remaining(), 24))]
    return p


def try_phantom_ch0(r: BitReader):
    """Attempt the client's bunch parse on trailing bits to explain 'Bunch header overflowed'."""
    try:
        h = decode_bunch_header(r)
        return h
    except EOFError as e:
        return {"error": str(e)}


def main():
    OUT.parent.mkdir(parents=True, exist_ok=True)
    lines = []
    say = lines.append

    text = DUMP.read_text(encoding="utf-8", errors="replace")
    bunches = parse_dump(text)
    say(f"=== S1a spawn ledger  (dump: {DUMP.name}) ===")
    say(f"bunch blocks in dump: {len(bunches)}")
    say("")

    packet_seqs = []
    for b in bunches:
        if "wrapped" not in b:
            continue
        p = decode_packet(bytes(b["wrapped"]))
        packet_seqs.append(p["seq"])
        say(f"--- bunch #{b['idx']}: WRAPPED seq={p['seq']} acked={p['acked']} "
            f"hist={['%08X' % w for w in p['hist']]} custom={p['custom'].hex()} "
            f"pktInfo={p['hasPktInfo']}/{p['jitter']} ---")
        for h in p["bunches"]:
            if "error" in h:
                say(f"    [extra-bits parse error @bit {h.get('start_bit')}: {h['error']}]")
                continue
            desc = (f"    bunch @bit {h['start_bit']}: ch={h['channel']} rel={h['bReliable']} "
                    f"ctrl={h['bControl']} pme={h['hasPme']} partial={h['bPartial']}")
            if "chSeq" in h:
                desc += f" chSeq={h['chSeq']}"
            if "chName" in h:
                desc += f" chName={h['chName']}"
            if "bdb" in h:
                desc += f" bdb={h['bdb']} (header {h['header_bits']}b)"
            say(desc)
        say(f"    bits after bunch content: {p['bits_after_bunches']} trailing={p['trailing_bits']}")
        # phantom ch0: what the client's loop would parse from the sentinel/termination tail
        pr = BitReader(bytes(b["wrapped"]), effective_bits(bytes(b["wrapped"])))
        pr.pos = p["bunch_start"]
        for h in p["bunches"]:
            if "error" in h:
                break
            if "bdb" in h:
                pr.pos = h["content_start"] + h["bdb"]
        if pr.remaining() > 8:
            ph = try_phantom_ch0(pr)
            say(f"    PHANTOM parse of tail: {ph}")
        say("")

    for b in bunches:
        if "raw" not in b:
            continue
        data = bytes(b["raw"])
        r = BitReader(data, effective_bits(data))
        try:
            h = decode_bunch_header(r)
        except EOFError as e:
            say(f"RAW bunch #{b['idx']}: header EOF {e}")
            continue
        desc = (f"RAW bunch #{b['idx']} ({len(data)}B): ch={h['channel']} rel={h['bReliable']} "
                f"ctrl={h['bControl']} pme={h['hasPme']} partial={h['bPartial']}")
        if "chSeq" in h:
            desc += f" chSeq={h['chSeq']}"
        if "chName" in h:
            desc += f" chName={h['chName']}"
        if "bdb" in h:
            desc += f" bdb={h['bdb']}"
        say(desc)
    say("")

    # ---- client log correlation ----
    if LOG.exists():
        log = LOG.read_text(encoding="utf-8", errors="replace")
        received = re.findall(r'"message":"\s*Received: Channel\[(\d+)\]\. Seq (\d+)\. PacketId: (\d+)"', log)
        queued = re.findall(
            r'"message":"\s*Queuing bunch with unreceived dependency: (\d+) / (\d+) \(Channel\[(\d+)\]\. Seq (\d+)\. PacketId: (\d+)\)"', log)
        outdated = re.findall(
            r'"message":"\s*UNetConnection::ReceivedPacket: Received outdated bunch \(Channel (\d+) Current Sequence (\d+)\)"', log)
        overflow = re.findall(r'"message":"Bunch header overflowed"', log)
        sulv = re.findall(r'ServerUpdateLevelVisibility', log)
        packets_seen = sorted({int(p) for (_, _, p) in received})

        say("=== client log correlation ===")
        say(f"client received bunch events: {len(received)} (distinct packets: {len(packets_seen)})")
        our_dump_range = (min(packet_seqs), max(packet_seqs)) if packet_seqs else None
        say(f"dump packet seqs: {packet_seqs} (range {our_dump_range})")
        dump_seen = [s for s in packet_seqs if s in packets_seen]
        dump_missing = [s for s in packet_seqs if s not in packets_seen]
        say(f"dump packets SEEN by client: {dump_seen}")
        say(f"dump packets NOT SEEN in client log (dropped or unlogged): {dump_missing}")
        say("")
        per_ch = {}
        for ch, seq, pkt in received:
            per_ch.setdefault(int(ch), []).append((int(pkt), int(seq)))
        for ch in sorted(per_ch):
            evs = sorted(per_ch[ch])
            seqs = [s for (_, s) in evs]
            say(f"  ch{ch}: {len(evs)} bunch events, seq range {min(seqs)}..{max(seqs)}")
            say(f"       events (clientPkt, chSeq): {evs}")
            # first gap in the received chSeq chain
            gaps = [(a, b) for a, b in zip(seqs, seqs[1:]) if b != a + 1]
            if gaps:
                say(f"       SEQ GAPS (received a, next received b): {gaps}")
        say("")
        say(f"QUEUED (unreceived dependency): {len(queued)}")
        want_counts = {}
        for got, want, ch, seq, pkt in queued:
            want_counts.setdefault((int(ch), int(want)), 0)
            want_counts[(int(ch), int(want))] += 1
        for (ch, want), n in sorted(want_counts.items()):
            say(f"    ch{ch} waiting for seq {want}: {n} bunches parked")
        if queued:
            say(f"    first: got={queued[0][0]} want={queued[0][1]} ch{queued[0][2]} pkt={queued[0][4]}; "
                f"last: got={queued[-1][0]} want={queued[-1][1]} ch{queued[-1][2]} pkt={queued[-1][4]}")
        say(f"OUTDATED (discarded, ch / client-current): {outdated}")
        say(f"'Bunch header overflowed' count: {len(overflow)}")
        say(f"ServerUpdateLevelVisibility sends: {len(sulv)}")
    else:
        say(f"(client log not found at {LOG})")

    OUT.write_text("\n".join(lines) + "\n", encoding="utf-8")
    print("\n".join(lines))
    print(f"\nwritten: {OUT}")


if __name__ == "__main__":
    main()
