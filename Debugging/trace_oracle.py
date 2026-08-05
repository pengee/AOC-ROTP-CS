#!/usr/bin/env python3
"""
Phase-0A oracle: extract the client's per-packet bunch inventory from the
x64dbg trace into Debugging/output/trace_oracle_table.txt.

Events parsed (the client logs each event twice; deduped):
  Received: Channel[C]. Seq S. PacketId: P
  Reliable Bunch, Channel C Sequence S: Size H+P
  bOpen Bunch, Channel C Sequence S: Size ...
  Bunch Create C: ChName N, ChSequence: S, bReliable: X, bPartial: X, bPartialInitial: X, bPartialFinal: X
  UPackageMapClient::ReceiveNetGUIDBunch N NetGUIDs. PacketId P. ChSequence S. ChIndex C
  ReceivedNextBunch: ... (channel-open / completed-partial markers)
Output: per-PacketId inventory table + per-channel (seq, packetId) series.
"""
from __future__ import annotations

import json
import re
import sys

TRACE = "ClientLogs/x64dbg_TraceExecLogger.txt"
OUT = "Debugging/output/trace_oracle_table.txt"

RE_RECV = re.compile(r"Received: Channel\[(\d+)\]\. Seq (\d+)\. PacketId: (\d+)")
RE_REL_SIZE = re.compile(r"Reliable Bunch, Channel (\d+) Sequence (\d+): Size ([0-9.]+)\+([0-9.]+)")
RE_OPEN_SIZE = re.compile(r"bOpen Bunch, Channel (\d+) Sequence (\d+): Size ([0-9.]+)\+([0-9.]+)")
RE_CREATE = re.compile(
    r"Bunch Create (\d+): ChName ([^,]+), ChSequence: (\d+), bReliable: (\w+), "
    r"bPartial: (\w+), bPartialInitial: (\w+), bPartialFinal: (\w+)")
RE_GUID = re.compile(
    r"UPackageMapClient::ReceiveNetGUIDBunch (\d+) NetGUIDs\. PacketId (\d+)\. ChSequence (\d+)\. ChIndex (\d+)")
RE_OPENED = re.compile(r"ReceivedNextBunch: Channel now fully open\. ChIndex: (\d+), OpenPacketId\.First: (\d+)")
RE_COMPLETED = re.compile(r"Completed Partial Bunch[^\"]*Channel (\d+)[^\"]*Sequence (\d+)[^\"]*NumBits Total: (\d+)", re.I)
RE_RECVNEXT = re.compile(r"ReceivedNextBunch: ChIndex: (\d+)[^\"]*")

def parse_lines(path):
    msgs = []
    with open(path, "r", encoding="utf-8", errors="replace") as fh:
        for line in fh:
            line = line.rstrip("\n")
            inner = None
            if line.startswith('DebugString: "') and line.endswith('"'):
                inner = line[len('DebugString: "'):-1]
            elif line.startswith('"') and line.endswith('"'):
                inner = line[1:-1]
            if inner is None:
                continue
            try:
                obj = json.loads(inner)
            except Exception:
                try:
                    obj = json.loads(inner.replace('\\"', '"'))
                except Exception:
                    continue
            m = obj.get("message") if isinstance(obj, dict) else None
            if isinstance(m, str):
                msgs.append(m)
    return msgs

def main():
    msgs = parse_lines(TRACE)
    seen = set()
    events = []
    for m in msgs:
        if m in seen:
            continue
        seen.add(m)
        events.append(m)

    recv = {}          # packetId -> list of (channel, seq)
    rel_size = {}      # (channel, seq) -> (hdr_bits, payload_bits)
    open_size = {}
    create = {}        # (channel, seq) -> dict
    guid = {}          # (channel, seq) -> netguid count
    opened = {}        # channel -> (first, last)
    completed = []     # (channel, seq, numbits)
    recvnext = []      # raw ReceivedNextBunch lines

    for m in events:
        r = RE_RECV.search(m)
        if r:
            recv.setdefault(int(r.group(3)), []).append((int(r.group(1)), int(r.group(2))))
            continue
        r = RE_REL_SIZE.search(m)
        if r:
            rel_size[(int(r.group(1)), int(r.group(2)))] = (
                int(float(r.group(3)) * 8 + 0.5), int(float(r.group(4)) * 8 + 0.5))
            continue
        r = RE_OPEN_SIZE.search(m)
        if r:
            open_size[(int(r.group(1)), int(r.group(2)))] = (
                int(float(r.group(3)) * 8 + 0.5), int(float(r.group(4)) * 8 + 0.5))
            continue
        r = RE_CREATE.search(m)
        if r:
            create[(int(r.group(1)), int(r.group(3)))] = {
                "name": r.group(2), "reliable": r.group(4), "partial": r.group(5),
                "initial": r.group(6), "final": r.group(7)}
            continue
        r = RE_GUID.search(m)
        if r:
            guid[(int(r.group(4)), int(r.group(3)))] = int(r.group(1))
            continue
        r = RE_OPENED.search(m)
        if r:
            opened[int(r.group(1))] = (int(r.group(2)), int(r.group(2)))
            continue
        r = RE_COMPLETED.search(m)
        if r:
            completed.append((int(r.group(1)), int(r.group(2)), int(r.group(3))))
            continue
        r = RE_RECVNEXT.search(m)
        if r:
            recvnext.append(m)

    # per-packet inventory in first-seen PacketId order
    packet_ids = sorted(recv.keys())
    lines = []
    lines.append("# trace oracle: per-packet bunch inventory")
    lines.append("# packetId | (channel,seq,open?,headerBits,payloadBits,netGUIDs,partialFlags)")
    total_bunches = 0
    for pid in packet_ids:
        bs = recv[pid]
        entries = []
        for (ch, seq) in bs:
            hb, pb = rel_size.get((ch, seq), (None, None))
            is_open = (ch, seq) in open_size
            ng = guid.get((ch, seq))
            cr = create.get((ch, seq))
            flags = ""
            if cr:
                flags = f"R={cr['reliable'][0]}P={cr['partial'][0]}I={cr['initial'][0]}F={cr['final'][0]}"
            entries.append(f"({ch},{seq},open={int(is_open)},hdr={hb},pay={pb},ng={ng},{flags})")
        lines.append(f"pkt {pid}: {entries[0]}" if len(entries) == 1
                     else f"pkt {pid}:\n    " + "\n    ".join(entries))
        total_bunches += len(bs)

    lines.append("")
    lines.append(f"# packets={len(packet_ids)} bunches={total_bunches}")
    lines.append("")
    lines.append("# per-channel seq series (channel: seq@pkt, ...)")
    ch_series = {}
    for pid in packet_ids:
        for (ch, seq) in recv[pid]:
            ch_series.setdefault(ch, []).append(f"{seq}@{pid}")
    for ch in sorted(ch_series):
        s = ch_series[ch]
        lines.append(f"ch{ch} ({len(s)}): {' '.join(s[:60])}")
        if len(s) > 60:
            lines.append(f"ch{ch} ... tail: {' '.join(s[-10:])}")

    lines.append("")
    lines.append(f"# channel-open events: {len(opened)}")
    for ch, (f, l) in sorted(opened.items()):
        lines.append(f"  ch{ch} opened first={f} last={l}")
    lines.append(f"# completed partial bunches: {len(completed)}")
    for c in completed[:30]:
        lines.append(f"  ch{c[0]} seq={c[1]} numBitsTotal={c[2]}")
    if len(completed) > 30:
        lines.append(f"  ... {len(completed) - 30} more")

    text = "\n".join(lines)
    with open(OUT, "w", encoding="utf-8", newline="\n") as fh:
        fh.write(text + "\n")
    print(f"wrote {OUT}")
    print(f"packets={len(packet_ids)} bunches={total_bunches} "
          f"channels={sorted(ch_series)} opens={len(opened)} completed_partials={len(completed)}")
    for ch in sorted(ch_series):
        print(f"  ch{ch}: {len(ch_series[ch])} bunches, first={ch_series[ch][0] if ch_series[ch] else '-'}")

if __name__ == "__main__":
    main()
