#!/usr/bin/env python3
"""
Diff the emulator's V3 content-block dump against the client capture.

The client capture (ClientLogs/x64dbg_TraceExecLogger.txt) logs one
`=== RCP (entry) ===` line per content-block batch and the immediately-following
`=== Block payload === numBits=N pos=S` line as the head of that batch.  The
emulator dump (AOC_SPAWN_V3_DUMP=1 -> aoc_v3_block_dump.csv) logs one CSV record
per block, in the same stream order, when the replay is re-emitted.

The emulator now frames each packet into per-channel bunches (BunchFramingWalker)
and reassembles partial bunches across packets (PartialReassembler), so each
dump record carries Channel, ChSeq, and RegionIndex — the latter is the monotonic
stream-order region counter that aligns with the client's region_gi.

Per-block comparison (both streams, by global index within aligned regions):

    payloadBits  = SIP numBits          ("numBits" on Block payload / CSV PayloadBits)
    consumed     = posAtSip + numBits   minus the block's region-relative start
                     (length of this block within the region)
    family       = header family — CSV Type  vs  "Type" inferred from the client
                     (see below — the client does not log the 2-bit header byte)

Expected result (documented in Analysis/v3_block_dump.md): systematic [00]
(dynamic sub-object) mismatches, because ContentBlockReader (fixture grammar)
reads no trailing block SIP on [00] blocks while the live client reads
SIP(numBits) on every [0x] block.  This script quantifies exactly where.

Usage:
    python diff_v3_blocks.py [--trace TRACE] [--dump CSV]
                             [--replay replay_data.bin] [--show N]
"""
from __future__ import annotations

import argparse
import collections
import os
import re
import struct
import sys

RCP_ENTRY_RE = re.compile(
    r"^=== RCP \(entry\) === reader=(\d+) pos=(\d+) total=(\d+) buf=(?:0x)?([0-9A-Fa-f]+)$")
BLOCK_RE = re.compile(
    r"^=== Block payload === numBits=(\d+) reader=(\d+) pos=(\d+) total=(\d+)")

CSV_HEADER_SKIP = ("#", "Index,")
CSV_HEADER_FIELDS = ["Index", "BunchSeq", "StartBit", "ConsumedBits",
                     "PayloadBits", "Type", "PayloadHex",
                     "Channel", "ChSeq", "RegionIndex"]

DumpRecord = collections.namedtuple(
    "DumpRecord",
    ["gi", "seq", "start", "consumed", "payload", "typ", "hexv",
     "channel", "chseq", "region_index"])


class ClientBatch:
    __slots__ = ("gi", "reader", "buf", "start", "numbits", "pos_at_sip",
                 "region_total", "consumed_end", "consumed", "region_gi")

    def __init__(self, gi, reader, buf, start, numbits, pos_at_sip, region_total):
        self.gi = gi
        self.reader = reader
        self.buf = buf
        self.start = start                      # region-relative block start (client pos)
        self.numbits = numbits
        self.pos_at_sip = pos_at_sip
        self.region_total = region_total
        self.consumed_end = pos_at_sip + numbits
        self.consumed = self.consumed_end - start
        self.region_gi = -1                     # index assigned when grouped into a region


def parse_client_trace(path):
    batches = []
    gi = 0
    pending = None
    with open(path, "r", encoding="utf-8", errors="replace") as fh:
        for line in fh:
            line = line.rstrip("\n")
            m = RCP_ENTRY_RE.match(line)
            if m:
                reader = int(m.group(1)); start = int(m.group(2))
                total = int(m.group(3)); buf = m.group(4)
                if pending is not None:
                    # previous RCP entry never got its Block payload line
                    pending = None
                pending = (reader, buf, start, total)
                continue
            m = BLOCK_RE.match(line)
            if m:
                if pending is None:
                    continue  # orphan Block payload line (shouldn't happen)
                _, buf0, start, total = pending
                pending = None
                numbits = int(m.group(1)); pr = int(m.group(2))
                pos_at_sip = int(m.group(3)); pt = int(m.group(4))
                batches.append(ClientBatch(gi, pr, buf0, start, numbits,
                                           pos_at_sip, pt))
                gi += 1
    return batches


def group_regions(batches):
    """Assign region_gi. A new region begins when pos == 0 or the reader/buffer changes."""
    regions = []            # list of list[ClientBatch]
    cur = []
    prev_reader = None
    prev_buf = None
    for b in batches:
        is_new = (b.start == 0) or (b.reader != prev_reader) or (b.buf != prev_buf)
        if is_new and cur:
            regions.append(cur)
            cur = []
        b.region_gi = len(regions)
        cur.append(b)
        prev_reader = b.reader
        prev_buf = b.buf
    if cur:
        regions.append(cur)
    return regions


def parse_dump(path):
    """Parse emulator dump CSV. Returns list of DumpRecord namedtuples with all fields."""
    records = []
    with open(path, "r", encoding="utf-8", errors="replace") as fh:
        for line in fh:
            line = line.rstrip("\n")
            if not line or line.startswith(CSV_HEADER_SKIP):
                continue
            parts = line.split(",")
            if len(parts) < 6:
                continue
            rec = DumpRecord(
                gi=int(parts[0]), seq=int(parts[1]), start=int(parts[2]),
                consumed=int(parts[3]), payload=int(parts[4]), typ=parts[5],
                hexv=parts[6] if len(parts) > 6 else "",
                channel=int(parts[7]) if len(parts) > 7 else 0,
                chseq=int(parts[8]) if len(parts) > 8 else 0,
                region_index=int(parts[9]) if len(parts) > 9 else -1,
            )
            records.append(rec)
    return records


def group_dump_regions(records):
    """Group emulator records into regions by RegionIndex (monotonic stream-order key
    assigned by PartialReassembler). Falls back to BunchSeq+StartBit heuristics for
    old-format dumps without RegionIndex."""
    regions = []
    cur = []
    prev_ri = None
    for rec in records:
        ri = rec.region_index
        # New-format dump: RegionIndex is authoritative.
        # Old-format dump (RegionIndex==-1): use BunchSeq+StartBit heuristic.
        if ri >= 0:
            is_new = (ri != prev_ri)
        else:
            is_new = (rec.start == 0) or (rec.seq != getattr(cur[0], "seq", None) if cur else True)
        if is_new and cur:
            regions.append(cur)
            cur = []
        cur.append(rec)
        prev_ri = ri
    if cur:
        regions.append(cur)
    return regions


def family_from_client(batch, tol=2):
    """Infer the client header family from structure where possible.

    For an actor-root [01] block the SIP (at pos_at_sip) sits immediately after
    the 2-bit header: gap == 2 + sip_bits(numbits-headed).  For sub-object [00]
    at least sub-object fields precede the SIP, so gap is larger and variable.
    This is a heuristic — the trace has no payload bytes.  None == could not tell.
    """
    gap = batch.pos_at_sip - batch.start        # bits between region start and the SIP
    if gap <= 0:
        return None
    # head is 2 bits; SIP for numBits <= 127 is 8 bits, else 16.
    if batch.numbits < 128:
        expected_min = 2 + 8
    else:
        expected_min = 2 + 16
    if gap == expected_min:
        return "ActorRoot"   # SIP immediately after 2-bit header
    if gap > expected_min:
        return "DynamicSubObject"  # sub-fields precede the SIP
    return None


def load_replay_packets(path):
    """Parse RPLY: return list of (original_seq, bunch_bits) for packets with a region."""
    if not path or not os.path.isfile(path):
        return None
    with open(path, "rb") as fh:
        data = fh.read()
    if len(data) < 34:
        return None
    magic, version, count = struct.unpack_from("<III", data, 0)
    if magic != 0x52504C59 or version != 1:
        print(f"[replay] bad magic/version {magic:#x}/{version}; skipping self-check")
        return None
    o = 34
    pkts = []
    for _ in range(count):
        if o + 19 > len(data):
            break
        ts, raw_size, seq = struct.unpack_from("<IHH", data, o)
        o += 8
        ack, bs, bb = struct.unpack_from("<HHH", data, o)
        o += 6
        o += 6  # has_pkt_info, has_srv_frame, frame_time, jitter, hist_count
        if raw_size == 0 or o + raw_size > len(data):
            break
        if bb > 0:
            pkts.append((seq, bb))
        o += raw_size
    return pkts


def structural_divergence_report(client_batches, dump_records, show):
    """Report used when the block counts do not line up. Describes both sides and
    quantifies the shared block shapes, so the remaining gap is measurable."""
    print("=" * 78)
    print("STRUCTURAL DIVERGENCE — block counts do not align, per-index diff skipped.")
    print("=" * 78)

    c_regs = group_regions(client_batches)
    d_regs = group_dump_regions(dump_records)
    print(f"CLIENT : {len(client_batches)} blocks in {len(c_regs)} content regions "
          f"({100.0*len(client_batches)/max(1,len(c_regs)):.2f} blocks/region)")
    print(f"EMULATOR: {len(dump_records)} records in {len(d_regs)} content regions "
          f"({100.0*len(dump_records)/max(1,len(d_regs)):.2f} records/region)")

    # Reassembly accounting
    reasm_note = ""
    if dump_records:
        has_ri = dump_records[0].region_index >= 0
        if has_ri:
            max_ri = max(r.region_index for r in dump_records)
            drops = sum(1 for r in dump_records if ":PARTIAL_DROP" in r.typ)
            reasm_note = f" (max RegionIndex={max_ri}, PARTIAL_DROP={drops})"
    if reasm_note:
        print(f"Reassembly: emulator completed {len(d_regs)} regions{reasm_note}")

    # Client shape profile: (consumed, payloadBits) of each block.
    c_shape = collections.Counter((b.consumed, b.numbits) for b in client_batches)
    # Emulator shape profile for CLEAN (non-malformed) records.
    e_clean = [r for r in dump_records if not r.typ.endswith("MALFORMED")]
    e_shape = collections.Counter((r.consumed, r.payload) for r in e_clean)
    e_mal = [r for r in dump_records if r.typ.endswith("MALFORMED")]

    print(f"\nClient block shape (consumed, numBits) — top {show}:")
    for (k, v) in c_shape.most_common(show):
        print(f"    {v:6d}  {k}")
    print(f"\nEmulator clean-record shape (consumed, payloadBits) — top {show}:")
    for (k, v) in e_shape.most_common(show):
        print(f"    {v:6d}  {k}")
    print(f"\nEmulator malformed records: {len(e_mal)} "
          f"({100.0*len(e_mal)/max(1,len(dump_records)):.1f}% of dump) "
          f"— walker stopped at garbage inside a region.")

    # Shared shapes: client shapes the emulator ALSO produced (any count > 0).
    shared_keys = [k for k in c_shape if k in e_shape]
    print(f"\nClient block shapes reproduced by the emulator walker: "
          f"{len(shared_keys)}/{len(c_shape)} distinct shapes")
    for k in sorted(shared_keys, key=lambda x: -c_shape[x])[:show]:
        print(f"    client {c_shape[k]:6d}  emulator {e_shape[k]:6d}  shape={k}")

    print("\nInterpretation: if region counts are still far apart, the framing walker")
    print("or partial reassembly may not yet fully match the client's parsing.")


def aligned_compare(client_batches, dump_records, show):
    """Per-index comparison when block counts line up. Both sides in stream order."""
    c_regs = group_regions(client_batches)
    d_regs = group_dump_regions(dump_records)
    print("=" * 78)
    print(f"CLIENT batches : {len(client_batches)}  (in {len(c_regs)} content regions)")
    print(f"EMULATOR blocks: {len(dump_records)}  (in {len(d_regs)} content regions)")
    print("=" * 78)

    n = min(len(client_batches), len(dump_records))
    ok_payload = ok_consumed = ok_family = 0
    mismatch_classes = collections.Counter()
    shown = 0

    for i in range(n):
        cb = client_batches[i]
        dr = dump_records[i]

        m_pay = (dr.payload == cb.numbits)
        m_con = (dr.consumed == cb.consumed)
        cli_fam = family_from_client(cb)
        m_fam = (cli_fam is None or dr.typ == cli_fam)

        ok_payload += m_pay
        ok_consumed += m_con
        ok_family += m_fam

        if not m_con or not m_pay:
            cls = "consumed+payload" if (not m_con and not m_pay) else \
                  ("consumed" if not m_con else "payload")
            mismatch_classes[f"[{dr.typ}] {cls}"] += 1
            if shown < show:
                shown += 1
                ri = dr.region_index if dr.region_index >= 0 else "?"
                print(f"  MISMATCH gi={i} ri={ri}: cli(start={cb.start},nb={cb.numbits},"
                      f"cons={cb.consumed},regT={cb.region_total}) vs "
                      f"emp(ch={dr.channel},seq={dr.chseq},start={dr.start},"
                      f"payload={dr.payload},cons={dr.consumed},type={dr.typ})"
                      f" [cli_fam={cli_fam}]")
    print("-" * 78)
    print(f"Aligned overlap: {n} records compared")
    print(f"  payloadBits equal : {ok_payload}/{n}  ({100.0*ok_payload/n:.1f}%)")
    print(f"  consumed    equal : {ok_consumed}/{n}  ({100.0*ok_consumed/n:.1f}%)")
    print(f"  family   consistent: {ok_family}/{n}  ({100.0*ok_family/n:.1f}%)  (client family inferred)")
    if mismatch_classes:
        print("Mismatch classes:")
        for k, v in mismatch_classes.most_common():
            print(f"    {v:6d}  {k}")
    else:
        print("No mismatches in the aligned overlap.")
    print(f"(first {show} mismatches shown above)")
    return n


def region_closure_check(client_batches, dump_records):
    """Client: Σ per-region consumed-end == region total.  Emulator: Σ consumed == region bits."""
    print("-" * 78)
    print("Region closure (client): last block consumedEnd should equal region total")
    bad = 0
    for r in group_regions(client_batches):
        if r[-1].consumed_end != r[-1].region_total:
            bad += 1
            if bad <= 5:
                print(f"  OPEN region gi={r[0].region_gi}: end={r[-1].consumed_end} "
                      f"total={r[-1].region_total}")
    print(f"  client regions: {len(group_regions(client_batches))}, "
          f"left open: {bad}")

    print("Emulator region closure: Σ consumed per region should match region content bits.")
    bad2 = 0
    for r in group_dump_regions(dump_records):
        walked = sum(rec.consumed for rec in r)
        last_end = r[-1].start + r[-1].consumed
        if last_end != walked:
            bad2 += 1
            if bad2 <= 5:
                ri = r[0].region_index if r[0].region_index >= 0 else "?"
                print(f"  WALK GAP ri={ri} gi={r[0].gi}..{r[-1].gi}: lastEnd={last_end} "
                      f"sumConsumed={walked}")
    print(f"  emulator regions: {len(group_dump_regions(dump_records))}, "
          f"walk gaps: {bad2}")


def replay_self_check(records, replay_path):
    if replay_path is None:
        print("(no --replay path; skipping replay self-check)")
        return
    pkts = load_replay_packets(replay_path)
    if pkts is None:
        print(f"(replay {replay_path}: unreadable/skipped)")
        return
    # group emulator consumed by BunchSeq (packet seq)
    by_seq = collections.defaultdict(int)
    seen_seq = set()
    for rec in records:
        by_seq[rec.seq] += rec.consumed
        seen_seq.add(rec.seq)
    # map seq -> expected bunch_bits
    expected = {}
    for seq, bb in pkts:
        expected[seq] = bb
    mism = 0
    checked = 0
    for seq in seen_seq:
        if seq not in expected:
            continue
        checked += 1
        if by_seq[seq] != expected[seq]:
            mism += 1
            if mism <= 5:
                print(f"  REPLAY MISMATCH seq={seq}: emulator walked {by_seq[seq]} "
                      f"bits, packet region is {expected[seq]} bits")
    print(f"Replay self-check: {checked} seqs with content regions checked, "
          f"{mism} length mismatches (framing walker or block walker early-terminated).")


def main():
    ap = argparse.ArgumentParser(description=__doc__,
                                 formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--trace", default=os.path.join("ClientLogs", "x64dbg_TraceExecLogger.txt"))
    ap.add_argument("--dump", default=os.path.join("Debugging", "output",
                                                   "aoc_v3_block_dump.csv"))
    ap.add_argument("--replay", default=os.path.join("src", "Aoc.Server", "Resources",
                                                     "replay_data.bin"))
    ap.add_argument("--show", type=int, default=50, help="first-N mismatches to print")
    args = ap.parse_args()

    if not os.path.isfile(args.trace):
        sys.exit(f"trace not found: {args.trace}")
    if not os.path.isfile(args.dump):
        sys.exit(f"dump not found: {args.dump} (run the replay with AOC_SPAWN_V3_DUMP=1)")

    cb = parse_client_trace(args.trace)
    dr = parse_dump(args.dump)

    if not cb:
        sys.exit("no client batches parsed — check trace markers")
    if not dr:
        sys.exit("no emulator records parsed — dump empty")

    # Per-index alignment is meaningful when the block counts line up.
    smaller = min(len(cb), len(dr))
    larger = max(len(cb), len(dr))
    if smaller > 0 and larger / smaller < 1.5:
        aligned_compare(cb, dr, args.show)
    else:
        structural_divergence_report(cb, dr, args.show)
    region_closure_check(cb, dr)
    if args.replay and os.path.isfile(args.replay):
        replay_self_check(dr, args.replay)
    else:
        print(f"(replay {args.replay}: not found; skipping self-check)")


if __name__ == "__main__":
    main()