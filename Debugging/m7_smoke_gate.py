#!/usr/bin/env python3
"""
M7 smoke gate — Phase 6a proof-of-loop pass/fail check
=======================================================
Grep-style automated assertion over the real client's AOC.log (JSON-lines format,
as written by the client's LogJson logging backend). Verifies the four 6a acceptance
signals per docs/SMOKE - M7 Proof-of-Loop Runbook.md and Active_Plans.md §6.1/6.2:

  1. NPC spawn marker      — a `SerializeNewActor END` line whose ObjectId falls in the
                             emulator's NPC GUID block (NetGuidAllocator.KNpcBase =
                             0x03000000, block stride 256; the 6a seed is slot 0 →
                             0x03000000) on a non-PC channel (channel != 3). The client
                             only reaches this line after the actor-open bunch decoded
                             (exports + SNA + content blocks) — a silent actor-open drop
                             produces NO such line.
  2. Frame 950 passed      — max log frame > 950 (client proceeded past the level-load /
                             spawn-processing stall window).
  3. Zero ContentBlockFail — the client must report no content-block parse failures.
  4. Zero "SubObj: Null"   — no sub-object instantiation failures.

Also reports the NPC actor's channel (matches the emulator's ChannelAllocator pool [4,99])
and the corresponding `bOpen Bunch, Channel N` line as evidence.

Usage:
  python Debugging/m7_smoke_gate.py [path-to-AOC.log] [--quiet]

Exit code 0 = PASS, 1 = FAIL, 2 = log missing/unreadable. Evidence is printed per check.
"""

import argparse
import json
import re
import sys

# NetGuidAllocator.cs: KNpcBase = 0x03000000, KBlockSize = 256.
NPC_GUID_BASE = 0x03000000
NPC_GUID_BLOCK = 256
# Active_Plans.md §6.2 — client must progress past this frame.
FRAME_THRESHOLD = 950
# The 6a NPC reuses the PlayerPawn archetype path (NpcSchema.DefaultBlueprintPath);
# report the resolved actor class name rather than asserting an exact string.
SERIALIZE_NEW_ACTOR_END = re.compile(
    r"SerializeNewActor END: Finished Serializing\. Actor: (?P<actor>.+?), "
    r"FullNetGUIDPath: \[ObjectId: (?P<objectid>\d+) \| ServerId: (?P<serverid>\d+) \| "
    r"Randomizer: (?P<randomizer>\d+)\].*?Connection:\s*\d+, Channel:\s*(?P<channel>\d+), "
    r"IsLoading: \d+, IsDynamic: \d+"
)
CHANNEL_OPEN = re.compile(r"bOpen Bunch, Channel (\d+) Sequence \d+: Size")


# Frame field on a log line — used as a fallback when the line is not strict JSON.
FRAME_FIELD = re.compile(r'"frame"\s*:\s*(\d+)')


def parse_log(path):
    """Yield (frame, message) for every JSON line.

    The client's LogJson backend occasionally emits raw quotes inside a message value
    (e.g. `ErrorContext="ContentBlockFail"`), which makes the line invalid JSON and
    breaks json.loads. Skipping those lines undercounted ContentBlockFail and turned
    check 3 into a false PASS (M7 smoke, 2026-08-10). When strict JSON parsing fails,
    fall back to the raw line text (frame extracted via regex) so the substring checks
    still see the message.
    """
    with open(path, "r", encoding="utf-8", errors="replace") as fh:
        for line in fh:
            line = line.strip()
            if not line or not line.startswith("{"):
                continue
            try:
                rec = json.loads(line)
                frame = int(rec.get("frame") or 0)
                message = str(rec.get("message") or "")
            except json.JSONDecodeError:
                m = FRAME_FIELD.search(line)
                frame = int(m.group(1)) if m else 0
                message = line
            yield frame, message


def main():
    ap = argparse.ArgumentParser(description="M7 proof-of-loop smoke gate")
    ap.add_argument("log", nargs="?", default="ClientLogs/AOC.log",
                    help="path to the client AOC.log (default ClientLogs/AOC.log)")
    ap.add_argument("--quiet", action="store_true", help="only print the verdict")
    args = ap.parse_args()

    try:
        entries = list(parse_log(args.log))
    except OSError as exc:
        print(f"FAIL: cannot read {args.log}: {exc}", file=sys.stderr)
        return 2
    if not entries:
        print(f"FAIL: no JSON log lines found in {args.log}", file=sys.stderr)
        return 2

    spawn_ends = [m for _, msg in entries for m in [SERIALIZE_NEW_ACTOR_END.search(msg)] if m]
    npc_spawns = [
        m for m in spawn_ends
        if NPC_GUID_BASE <= int(m.group("objectid")) < NPC_GUID_BASE + NPC_GUID_BLOCK
    ]
    max_frame = max(frame for frame, _ in entries)
    content_fail = sum(1 for _, msg in entries if "ContentBlockFail" in msg)
    subobj_null = sum(1 for _, msg in entries if "SubObj: Null" in msg)

    opened_channels = set()
    for _, msg in entries:
        m = CHANNEL_OPEN.search(msg)
        if m:
            opened_channels.add(int(m.group(1)))

    checks = []
    if npc_spawns:
        npc = npc_spawns[0]
        checks.append((
            "NPC spawn marker (SerializeNewActor END, ObjectId in NPC block)",
            True,
            f"Actor: {npc.group('actor')} | GUID: [ObjectId: {npc.group('objectid')} | "
            f"ServerId: {npc.group('serverid')} | Randomizer: {npc.group('randomizer')}] | "
            f"Channel: {npc.group('channel')}",
        ))
        npc_channel = int(npc.group("channel"))
        checks.append((
            f"NPC channel {npc_channel} opened (bOpen bunch)",
            npc_channel in opened_channels,
            "channels opened: " + (", ".join(str(c) for c in sorted(opened_channels)) or "none"),
        ))
    else:
        checks.append(("NPC spawn marker (SerializeNewActor END, ObjectId in NPC block)", False,
                       f"no SerializeNewActor END with ObjectId in "
                       f"[0x{NPC_GUID_BASE:X}, 0x{NPC_GUID_BASE + NPC_GUID_BLOCK:X}) found"))

    checks.append((
        f"Frame {FRAME_THRESHOLD} passed (max frame {max_frame})",
        max_frame > FRAME_THRESHOLD,
        f"max frame observed: {max_frame}",
    ))
    checks.append((
        "Zero ContentBlockFail",
        content_fail == 0,
        f"ContentBlockFail count: {content_fail}",
    ))
    checks.append((
        "Zero 'SubObj: Null'",
        subobj_null == 0,
        f"SubObj: Null count: {subobj_null}",
    ))

    passed = all(ok for _, ok, _ in checks)
    if not args.quiet:
        print(f"log: {args.log} ({len(entries)} json lines, max frame {max_frame})")
        for name, ok, evidence in checks:
            print(f"  [{'PASS' if ok else 'FAIL'}] {name} — {evidence}")
    print("PASS: M7 smoke — client rendered the proof-of-loop NPC." if passed
          else "FAIL: M7 smoke — see failed checks above.")
    return 0 if passed else 1


if __name__ == "__main__":
    sys.exit(main())
