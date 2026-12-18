#!/usr/bin/env python3
"""S1a - name the genuine capture's channels from the client's own package-map log.

Session identity (proven 2026-12-17): ClientLogs/AOC_replay.log is the SAME session as
AOC-ROTP/fixtures/replay_data.bin - the fixture's channel 3 open bunch is ch_seq 954 at
fixture_seq 14287, and the log's first package-map line is
    UPackageMapClient::ReceiveNetGUIDBunch 3 NetGUIDs. PacketId 14289. ChSequence 954. ChIndex 3

The client has ALREADY decoded everything S1 needs, in lines we can join by ChIndex:

  UPackageMapClient::ReceiveNetGUIDBunch N NetGUIDs. PacketId P. ChSequence S. ChIndex C
      -> opens an attribution window for channel C
  RegisterNetGUIDFromPath_Client: NetGUID: ObjectId|ServerId|Randomizer, PathName: X, OuterGUID: G
      -> one export of that window (X is a short component name OR a package/CDO path)
  InternalLoadObject loaded <Class> <FullPath> from NetGUID <...>
      -> what the client resolved that GUID to (NULL = not resolvable yet)
  ReceiveNetGUIDBunch end. BitPos: N
      -> the export section's bit length: a free bit-exact oracle for S1b's StripExportSection
  RegisterNetGUID_Client: NetGUID: ..., Object: <ActorName_N>
  SerializeNewActor END: Finished Serializing. Actor: <ActorName_N>, FullNetGUIDPath: [<guid>]<name>
      -> THE CHANNEL'S ACTOR, named by the client itself

Usage:  python Debugging/s1_log_channel_map.py [--log ClientLogs/AOC_replay.log]
                                             [--fixture-json Debugging/output/replay_full_decoded.json]
                                             [--outdir Debugging/output]
Writes:  <outdir>/s1-log-channel-map.tsv    every harvested record, in log order
         <outdir>/s1-channel-inventory.md   channel -> actor / class / components / traffic
"""
from __future__ import annotations

import argparse
import json
import os
import re
import sys
from collections import defaultdict

RE_HEAD = re.compile(
    r'(?:"timestamp":"([^"]*)",\s*)?(?:"frame":(\d+),\s*)?"category":"([^"]*)"[^}]*?"message":"(.*)"\}\s*$'
)

RE_RECEIVE = re.compile(
    r"UPackageMapClient::ReceiveNetGUIDBunch (\d+) NetGUIDs\. PacketId (\d+)\. ChSequence (\d+)\. ChIndex (\d+)"
)
RE_GUID_END = re.compile(r"ReceiveNetGUIDBunch end\. BitPos: (\d+)")
RE_REG_PATH = re.compile(
    r"RegisterNetGUIDFromPath_Client: NetGUID: ObjectId: (\d+) \| ServerId: (\d+) \| Randomizer: (\d+), "
    r"PathName: (.*?)(?:, OuterGUID: ObjectId: (\d+) \| ServerId: (\d+) \| Randomizer: (\d+))?\s*$"
)
RE_REG_ACTOR = re.compile(
    r"RegisterNetGUID_Client: NetGUID: ObjectId: (\d+) \| ServerId: (\d+) \| Randomizer: (\d+), Object: (\S+)"
)
RE_NEWACTOR = re.compile(
    r"SerializeNewActor END: Finished Serializing\. Actor: (\S+?), FullNetGUIDPath: \[ObjectId: (\d+) "
    r"\| ServerId: (\d+) \| Randomizer: (\d+)\]"
)
RE_LOADED = re.compile(
    r"InternalLoadObject loaded (\S+) (.*) from NetGUID <ObjectId: (\d+) \| ServerId: (\d+) \| Randomizer: (\d+)>"
)
RE_BOPEN = re.compile(r"bOpen Bunch, Channel (\d+) Sequence (\d+)")
RE_CREATE = re.compile(r"Bunch Create (\d+): ChName ([^,]+), ChSequence: (\d+)")

# Per-bunch attribution (LogNetTraffic): a "Received: Channel[N]" line is followed by the size line and,
# for bunches that resolve an actor, an "Actor <Class> <Path>:" line naming the bunch's actor.
RE_RECV_CH = re.compile(r"Received: Channel\[(\d+)\]\. Seq (\d+)\. PacketId: (\d+)")
RE_REL_SIZE = re.compile(r"Reliable Bunch, Channel (\d+) Sequence (\d+): Size ([\d.]+)\+([\d.]+)")
RE_ACTOR_LINE = re.compile(r"^\s+Actor (\S+) (.+?):?\s*$")
# C->S stream, e.g. "Sent RPC: AoCPlayerControllerBP_C /Game/...PersistentLevel.X_1::ServerRequestClientLoad [3.5bits]"
RE_SENT_RPC = re.compile(r"Sent RPC: (\S+) (.*?)::([A-Za-z_0-9]+)(?:\s*\[([\d.]+)\s*\w*\])?\s*$")

RE_ACTOR_INSTANCE = re.compile(r"^(?P<cls>.+?)_(?P<n>\d+)$")
# Level / World / Package GUIDs are context, not channel content.
Boring = (
    "PersistentLevel",
    "Verra_World_Master",
    "/Game/Levels/",
)


def harvest(log_path: str):
    """Stream the log once. Returns (records, windows, actors_by_channel, guidend, stats)."""
    records = []                       # flat rows for the TSV
    windows = []                       # (ch, packet, chseq, nguids, guid_bitpos)
    actor_by_channel = {}              # ch -> (actorName, objectId, serverId, randomizer, packet, chSeq)
    comps_by_channel = defaultdict(dict)   # ch -> objectId -> name (exports outer'd to the actor)
    loaded_by_guid = {}                # (obj,srv,rand) -> (class, fullpath)
    opens = defaultdict(list)          # ch -> [(packet, chSeq, kind)]
    bunch_rows = {}                    # (ch, chSeq) -> [ch, chSeq, packet, size_bits, actor_class, actor_name, frame]
    sent_rpcs = []                     # (frame, channel_actor, rpc, bits, timestamp) - the C->S stream
    cur = None                         # (ch, packet, chseq)
    cur_nguids = 0
    cur_bunch = None                   # (ch, chSeq) - the bunch an "Actor …" line would attribute to
    stats = defaultdict(int)

    with open(log_path, encoding="utf-8", errors="replace") as f:
        for raw in f:
            if not ("NetGUID" in raw or "Channel" in raw or "SerializeNewActor" in raw
                    or "Sent RPC" in raw or "Actor " in raw):
                continue
            m = RE_HEAD.search(raw)
            if not m:
                continue
            ts = m.group(1) or ""
            frame = int(m.group(2)) if m.group(2) else None
            category, msg = m.group(3), m.group(4)

            if category == "LogNetPackageMap":
                m = RE_RECEIVE.search(msg)
                if m:
                    cur = (int(m.group(4)), int(m.group(2)), int(m.group(3)))
                    cur_nguids = int(m.group(1))
                    stats["windows"] += 1
                    windows.append([cur[0], cur[1], cur[2], cur_nguids, None])
                    continue
                m = RE_GUID_END.search(msg)
                if m and windows:
                    windows[-1][4] = int(m.group(1))
                    stats["guid_ends"] += 1
                    continue
                m = RE_NEWACTOR.search(msg)
                if m:
                    ch = cur[0] if cur else None
                    name, obj, srv, rnd = m.group(1), m.group(2), m.group(3), m.group(4)
                    if ch is not None and ch not in actor_by_channel:
                        actor_by_channel[ch] = (name, obj, srv, rnd, cur[1], cur[2])
                    records.append((ch, "new_actor", obj, srv, rnd, name, "", cur[1] if cur else "", cur[2] if cur else ""))
                    stats["new_actor"] += 1
                    continue
                m = RE_REG_ACTOR.search(msg)
                if m:
                    ch = cur[0] if cur else None
                    records.append((ch, "register_actor", m.group(1), m.group(2), m.group(3), m.group(4),
                                    "", cur[1] if cur else "", cur[2] if cur else ""))
                    stats["register_actor"] += 1
                    continue
                m = RE_REG_PATH.search(msg)
                if m:
                    ch = cur[0] if cur else None
                    obj, srv, rnd, path = m.group(1), m.group(2), m.group(3), m.group(4).strip()
                    outer = m.group(5) if m.group(5) else "0"
                    if ch is not None and outer != "0":
                        comps_by_channel[ch].setdefault(obj, path)
                    records.append((ch, "register_path", obj, srv, rnd, path, outer,
                                    cur[1] if cur else "", cur[2] if cur else ""))
                    stats["register_path"] += 1
                    continue
                m = RE_LOADED.search(msg)
                if m:
                    loaded_by_guid[(m.group(3), m.group(4), m.group(5))] = (m.group(1), m.group(2).strip())
                    stats["loaded"] += 1
                    continue
            elif category == "LogNetTraffic":
                m = RE_RECV_CH.search(msg)
                if m:
                    key = (int(m.group(1)), int(m.group(2)))
                    cur_bunch = key
                    row = bunch_rows.setdefault(key, [key[0], key[1], int(m.group(3)), None, "", "", frame])
                    row[2] = int(m.group(3))
                    row[6] = frame
                    stats["recv_bunches"] += 1
                    continue
                m = RE_REL_SIZE.search(msg)
                if m and cur_bunch:
                    row = bunch_rows.setdefault(cur_bunch, [cur_bunch[0], cur_bunch[1], None, None, "", "", frame])
                    try:
                        row[3] = round(float(m.group(3)) + float(m.group(4)), 1)
                    except ValueError:
                        pass
                    continue
                m = RE_ACTOR_LINE.match(msg)
                if m and cur_bunch:
                    row = bunch_rows.setdefault(cur_bunch, [cur_bunch[0], cur_bunch[1], None, None, "", "", frame])
                    row[4] = m.group(1)
                    full = m.group(2)
                    row[5] = full.rsplit(".", 1)[-1]
                    continue
                m = RE_SENT_RPC.search(msg)
                if m:
                    sent_rpcs.append((frame, m.group(2).rsplit(".", 1)[-1], m.group(3), m.group(4), ts))
                    stats["sent_rpc"] += 1
                    continue
                m = RE_BOPEN.search(msg)
                if m:
                    opens[int(m.group(1))].append((int(m.group(2)), "bOpen"))
                    continue
                m = RE_CREATE.search(msg)
                if m:
                    opens[int(m.group(1))].append((int(m.group(3)), "create:" + m.group(2).strip()))
                    continue

    return (records, windows, actor_by_channel, comps_by_channel, loaded_by_guid,
            opens, dict(bunch_rows), sent_rpcs, stats)


def fixture_stats(fixture_json: str):
    if not os.path.exists(fixture_json):
        return {}
    with open(fixture_json, encoding="utf-8", errors="replace") as f:
        doc = json.load(f)
    out = {}
    for key, ch in doc.items():
        try:
            idx = int(ch.get("ch_index", key))
        except (TypeError, ValueError):
            continue
        bunches = ch.get("fixture_bunches") or []
        seqs = [int(b["fixture_seq"]) for b in bunches if b.get("fixture_seq") is not None]
        chseqs = [int(b["ch_seq"]) for b in bunches if b.get("ch_seq") is not None]
        kinds = defaultdict(int)
        for b in bunches:
            kinds[b.get("kind") or "?"] += 1
        out[idx] = {
            "bunches": len(bunches),
            "bits": sum(int(b.get("bits") or 0) for b in bunches),
            "blocks": len(ch.get("blocks") or []),
            "pkt_first": min(seqs) if seqs else None,
            "pkt_last": max(seqs) if seqs else None,
            "chseq_first": min(chseqs) if chseqs else None,
            "destroyed": bool(ch.get("destroyed")),
            "open_recorded": bool(ch.get("open_close")),
            "reader_class": ch.get("actor_class"),
            "kinds": dict(kinds),
        }
    return out


def main():
    here = os.path.dirname(os.path.abspath(__file__))
    root = os.path.dirname(here)
    ap = argparse.ArgumentParser()
    ap.add_argument("--log", default=os.path.join(root, "ClientLogs", "AOC_replay.log"))
    ap.add_argument("--fixture-json", default=os.path.join(here, "output", "replay_full_decoded.json"))
    ap.add_argument("--outdir", default=os.path.join(here, "output"))
    ap.add_argument("--limit-lines", type=int, default=0, help="debug: stop after N log lines")
    args = ap.parse_args()

    print(f"[s1a] log       : {args.log} ({os.path.getsize(args.log)/1e6:.1f} MB)", flush=True)
    print(f"[s1a] fixture   : {args.fixture_json}", flush=True)
    os.makedirs(args.outdir, exist_ok=True)

    if args.limit_lines:
        tmp = os.path.join(args.outdir, "_slice.log")
        with open(args.log, encoding="utf-8", errors="replace") as src, open(tmp, "w", encoding="utf-8") as dst:
            for i, line in enumerate(src):
                if i >= args.limit_lines:
                    break
                dst.write(line)
        args.log = tmp

    records, windows, actor_by_channel, comps_by_channel, loaded_by_guid, opens, bunch_rows, sent_rpcs, stats = harvest(args.log)
    print(f"[s1a] stats     : {stats}", flush=True)
    print(f"[s1a] windows   : {len(windows)}   actors named: {len(actor_by_channel)}"
          f"   bunches attributed: {len(bunch_rows)}   sent RPCs: {len(sent_rpcs)}", flush=True)

    tsv = os.path.join(args.outdir, "s1-log-channel-map.tsv")
    with open(tsv, "w", encoding="utf-8", newline="") as f:
        f.write("channel\tkind\tobject_id\tserver_id\trandomizer\tname_or_path\touter_object_id\tpacket_id\tch_sequence\n")
        for r in records:
            f.write("\t".join(str(x) for x in r) + "\n")
    print(f"[s1a] wrote     : {tsv} ({len(records)} rows)", flush=True)

    gtstab = os.path.join(args.outdir, "s1-log-guidbunch-bitpos.tsv")
    with open(gtstab, "w", encoding="utf-8", newline="") as f:
        f.write("channel\tpacket_id\tch_sequence\tnum_guids\texport_bits\n")
        for w in windows:
            f.write("\t".join(str(x) if x is not None else "" for x in w) + "\n")
    print(f"[s1a] wrote     : {gtstab} ({len(windows)} windows; export_bits = the S1b strip oracle)", flush=True)

    # Per-bunch actor attribution: (channel, chSeq) -> packet, size, actor. This is the join S2 needs to
    # name the actor behind every ActorUpdate bunch, and S3 needs to order arrivals per actor.
    btsv = os.path.join(args.outdir, "s1-bunch-actors.tsv")
    with open(btsv, "w", encoding="utf-8", newline="") as f:
        f.write("channel\tch_sequence\tpacket_id\tsize_bits\tactor_class\tactor_name\tframe\n")
        for key in sorted(bunch_rows):
            row = bunch_rows[key]
            f.write("\t".join("" if v is None else str(v) for v in row) + "\n")
    print(f"[s1a] wrote     : {btsv} ({len(bunch_rows)} bunches)", flush=True)

    rtsv = os.path.join(args.outdir, "s1-sent-rpc-stream.tsv")
    with open(rtsv, "w", encoding="utf-8", newline="") as f:
        f.write("frame\touter_actor\trpc\tpayload_bits\ttimestamp\n")
        for r in sent_rpcs:
            f.write("\t".join("" if v is None else str(v) for v in r) + "\n")
    rpc_hist = defaultdict(lambda: [0, 0.0])
    for _fr, _outer, name, bits, _ts in sent_rpcs:
        rpc_hist[name][0] += 1
        try:
            rpc_hist[name][1] += float(bits or 0)
        except ValueError:
            pass
    hist_md = os.path.join(args.outdir, "s1-sent-rpc-histogram.md")
    with open(hist_md, "w", encoding="utf-8") as f:
        f.write("# Genuine C->S RPC histogram - `AOC_replay.log` (whole log)\n\n")
        f.write("`AOC_replay.log` holds 4 connection/spawn attempts, so divide by 4 for per-session rates.\n")
        f.write("Per-call detail (frame, outer actor, bits) is in `s1-sent-rpc-stream.tsv`.\n\n")
        f.write("| rpc | calls | total bits | bits/call |\n|---|---|---|---|\n")
        for name, (n, bits) in sorted(rpc_hist.items(), key=lambda kv: -kv[1][0]):
            f.write(f"| {name} | {n} | {bits:,.1f} | {bits / n if n else 0:,.1f} |\n")
    print(f"[s1a] wrote     : {hist_md} ({len(rpc_hist)} distinct C->S RPCs)", flush=True)

    fstats = fixture_stats(args.fixture_json)
    all_channels = sorted(set(fstats) | set(actor_by_channel) | set(comps_by_channel))
    named = sum(1 for ch in all_channels if ch in actor_by_channel)

    lines = [
        "# S1 channel inventory - `replay_data.bin` channels named via the genuine session log\n",
        "\n",
        "Generated by `Debugging/s1_log_channel_map.py`. `actor` is the name the CLIENT registered for the\n",
        "channel (`SerializeNewActor END` / `RegisterNetGUID_Client` inside that channel's NetGUID window) - not\n",
        "a guess. `components` = exports whose OuterGUID is the actor's GUID. Traffic columns come from\n",
        "`replay_full_decoded.json`.\n",
        "\n",
        "| ch | actor | class | components | bunches | bits | blocks | pkt range | chSeq | destroyed | open rec | reader class |\n",
        "|---|---|---|---|---|---|---|---|---|---|---|---|\n",
    ]
    lines.append(
        "\n**Caveats.** (a) `AOC_replay.log` covers **four** connection/spawn attempts (the possession marker"
        "`ServerAcknowledgePossession` appears 4x); per-channel naming below is **first-occurrence wins**, which"
        "is the attempt whose open matches the fixture anchor (ch3 chSeq 954 @ PacketId 14289), but the rollups"
        "count every attempt. (b) Packet ids are a **14-bit space** - `fixture_seq` spans 0..16383 and wraps,"
        "so order events by `chSeq`, never by packet id. (c) The `components` column lists exports the client"
        "registered on that channel (including assets such as montages); (d) `bunches`/`bits`/`blocks` come from"
        "the fixture decode, `actor` from the log.\n"
    )
    for ch in all_channels:
        act = actor_by_channel.get(ch)
        name = act[0] if act else ""
        m = RE_ACTOR_INSTANCE.match(name)
        cls = m.group("cls") if m else ""
        comps = sorted(set(comps_by_channel.get(ch, {}).values()))
        comps_shown = [c for c in comps if not any(b in c for b in Boring)]
        st = fstats.get(ch, {})
        pkt = f"{st.get('pkt_first')}-{st.get('pkt_last')}" if st.get("pkt_first") is not None else ""
        lines.append(
            f"| {ch} | {name} | {cls} | {len(comps_shown)} | {st.get('bunches','')} | {st.get('bits','')} | "
            f"{st.get('blocks','')} | {pkt} | {st.get('chseq_first','')} | {str(st.get('destroyed','')).lower()} | "
            f"{str(st.get('open_recorded','')).lower()} | {st.get('reader_class') or ''} |\n"
        )
    lines.append(f"\n**Channels with a client-named actor: {named} / {len(all_channels)}**\n")

    # Traffic rollup by class: named channels per class + the bunch traffic actually attributed to them.
    roll = defaultdict(lambda: [0, 0, 0])          # class -> [channels, attributed bunches, attributed bits]
    for row in bunch_rows.values():
        cls = row[4] or "(unattributed)"
        roll[cls][1] += 1
        roll[cls][2] += int(float(row[3] or 0))
    for act in actor_by_channel.values():
        m = RE_ACTOR_INSTANCE.match(act[0])
        if m:
            roll[m.group("cls")][0] += 1
    lines.append("\n## Traffic rollup by class\n")
    lines.append("\n`attributed` counts only the bunches the client logged an `Actor` line for (i.e. the RPC-")
    lines.append("bearing bunches), so it is a floor, not the total traffic per class.\n")
    lines.append("\n| class | named channels | attributed bunches | attributed bits |\n|---|---|---|---|\n")
    for cls, (nch, nb, bits) in sorted(roll.items(), key=lambda kv: (-kv[1][2], -kv[1][0]))[:30]:
        lines.append(f"| {cls} | {nch} | {nb} | {bits:,} |\n")

    # Traffic rollup by actor class (from the per-bunch attribution).
    roll = defaultdict(lambda: [0, 0, 0])   # class -> [actors, bunches, bits]
    for (ch, seq), row in bunch_rows.items():
        cls = row[4] or "(unattributed)"
        roll[cls][1] += 1
        roll[cls][2] += int(float(row[3] or 0))
    for act in actor_by_channel.values():
        m = RE_ACTOR_INSTANCE.match(act[0])
        if m:
            roll[m.group("cls")][0] += 1
    lines.append("\n## Traffic by actor class (per-bunch attribution)\n\n")
    lines.append("| class | actor channels | attributed bunches | attributed bits |\n|---|---|---|---|\n")
    for cls, (nch, nb, bits) in sorted(roll.items(), key=lambda kv: (-kv[1][2], -kv[1][1]))[:30]:
        lines.append(f"| {cls} | {nch} | {nb} | {bits:,} |\n")

    # Traffic rollup by actor class, straight from the per-bunch attribution.
    per_class = defaultdict(lambda: [0, 0, 0.0])   # class -> [actors, bunches, bits]
    for row in bunch_rows.values():
        cls = row[4] or "(unattributed)"
        per_class[cls][1] += 1
        if row[3]:
            per_class[cls][2] += float(row[3])
    for ch, act in actor_by_channel.items():
        m = RE_ACTOR_INSTANCE.match(act[0])
        if m:
            per_class[m.group("cls")][0] += 1
    lines.append("\n## Traffic by actor class (per-bunch attribution)\n\n")
    lines.append("| class | actor channels | attributed bunches | total bits |\n|---|---|---|---|\n")
    for cls, (nactors, nb, bits) in sorted(per_class.items(), key=lambda kv: (-kv[1][2], -kv[1][1]))[:40]:
        lines.append(f"| {cls} | {nactors} | {nb} | {round(bits):,} |\n")

    # Per-actor component detail for the interesting channels (the sweep's shortlist).
    lines.append("\n## Component topology, per named channel (client-registered exports)\n")
    interesting = sorted(actor_by_channel, key=lambda c: (-len(comps_by_channel.get(c, {})), c))
    for ch in interesting:
        act = actor_by_channel[ch]
        comps = sorted(set(comps_by_channel.get(ch, {}).values()))
        comps = [c for c in comps if not any(b in c for b in Boring)]
        if not comps:
            continue
        st = fstats.get(ch, {})
        lines.append(f"\n### ch{ch} - {act[0]}  ({st.get('bunches',0)} bunches, {st.get('bits',0)} bits)\n")
        lines.append("```\n" + "\n".join(comps[:80]) + "\n```\n")

    inv = os.path.join(args.outdir, "s1-channel-inventory.md")
    with open(inv, "w", encoding="utf-8") as f:
        f.writelines(lines)
    print(f"[s1a] wrote     : {inv}  (named {named}/{len(all_channels)})", flush=True)

    print("\n[s1a] local-player channels:", flush=True)
    for ch, (name, obj, srv, rnd, pkt, chseq) in sorted(actor_by_channel.items()):
        for kw in ("PlayerController", "PlayerPawn", "PlayerState", "GameState"):
            if kw in name:
                comps = [c for c in sorted(set(comps_by_channel.get(ch, {}).values()))
                         if not any(b in c for b in Boring)]
                print(f"    ch{ch:<4} {name:<40} guid={obj}|{srv}|{rnd} open(pkt {pkt}, chSeq {chseq}) components={len(comps)}", flush=True)
                break

    # Channels the reader never even recorded an open for, but the log shows opening.
    missing_open = [ch for ch, st in fstats.items() if not st["open_recorded"] and ch in opens]
    print(f"\n[s1a] fixture channels with NO open record but log open events: {len(missing_open)} "
          f"(e.g. {missing_open[:12]})", flush=True)
    if args.outdir and os.path.basename(args.outdir) != "output":
        print("[s1a] (scratch run - outputs are in the scratch dir only)", flush=True)


if __name__ == "__main__":
    sys.exit(main())
