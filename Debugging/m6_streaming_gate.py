#!/usr/bin/env python3
"""M6/S1 live-run gate: did the reliable-transport fix unblock world streaming?

Reads ClientLogs/AOC.log from a live run and checks the 2026-09-30 spawn-ledger failure
signatures are GONE:
  FAIL if any  "Queuing bunch with unreceived dependency"   (a reliable bunch was lost and
                                                             the channel parked — resend failed)
  FAIL if any  "Received outdated bunch (Channel N Current Sequence M)"  for N in 3..7
                                                             (we sent chSeq the client had
                                                             already passed — allocator gap;
                                                             ch0/phantom parses excluded)
  FAIL if     "NetFaultState" escalates to PersistentFault
  INFO        "Bunch header overflowed" count (benign sentinel-tail parse; client continues)
  INFO        SULV request count + any _Generated_ sub-level loads / ULevel::OnLevelLoaded
  PASS additionally requires: at least one SULV ack delivered is implied by the client
  stopping the SULV storm (storm length < 90s of sends) — reported, not gated hard.

Exit 0 = PASS, 1 = FAIL. Usage: python Debugging/m6_streaming_gate.py [path/to/AOC.log]
"""
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent
log_path = Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT.parent / "ClientLogs" / "AOC.log"

lines = log_path.read_text(encoding="utf-8", errors="replace").splitlines()

queued = [l for l in lines if "Queuing bunch with unreceived dependency" in l]
outdated = []
for l in lines:
    m = re.search(r"Received outdated bunch \(Channel (\d+) Current Sequence (\d+)\)", l)
    if m and int(m.group(1)) >= 3:
        outdated.append(l.strip())
fault = [l for l in lines if "PersistentFault" in l]
corrupt = [l for l in lines if "Received corrupted packet data" in l]
conn_lost = [l for l in lines if "Network Failure:" in l or "BroadcastNetworkFailure" in l]
overflow = [l for l in lines if "Bunch header overflowed" in l]
sulv = [l for l in lines if "ServerUpdateLevelVisibility" in l]
generated_loads = [l for l in lines if "_Generated_" in l and ("OnLevelLoaded" in l or "LoadMap" in l)]
level_loads = [l for l in lines if "ULevel::OnLevelLoaded" in l]
timeout = [l for l in lines if "Connection TIMED OUT" in l]

print(f"=== M6/S1 streaming gate — {log_path.name} ({len(lines)} lines) ===")
print(f"  'Queuing bunch with unreceived dependency' : {len(queued)}   (target 0)")
print(f"  'Received outdated bunch' (ch>=3)          : {len(outdated)}   (target 0)")
print(f"  NetFaultState PersistentFault escalations  : {len(fault)}   (target 0)")
print(f"  'Received corrupted packet data'           : {len(corrupt)}   (target 0 - 2026-09-30: ack parse fail / ch collision)")
print(f"  Network Failure / ConnectionLost           : {len(conn_lost)}   (target 0)")
print(f"  'Connection TIMED OUT'                     : {len(timeout)}   (target 0)")
print(f"  'Bunch header overflowed' (benign, info)   : {len(overflow)}")
print(f"  ServerUpdateLevelVisibility requests       : {len(sulv)}")
print(f"  ULevel::OnLevelLoaded lines                : {len(level_loads)}")
print(f"  _Generated_ sub-level load lines           : {len(generated_loads)}")

fail = bool(queued or outdated or fault or timeout or corrupt or conn_lost)
# S2 (2026-10-01): the ch14 world-streaming open is now sent by default
# (AOC_SEND_WORLD_STREAMING). With it on the wire, zero _Generated_ sub-level loads is
# itself a failure signature — the streaming gate, not just the transport gate.
if not generated_loads and not conn_lost and not corrupt:
    fail = True
if corrupt:
    print(f"\n  FIRST CORRUPT: {corrupt[0].strip()[-140:]}")
if queued:
    print(f"\n  FIRST QUEUE: {queued[0].strip()[-120:]}")
if outdated:
    print(f"\n  FIRST OUTDATED: {outdated[0][-120:]}")
if fault:
    print(f"\n  FAULT: {fault[0].strip()[-120:]}")

# Context dump of the streaming window for the report
if level_loads:
    print("\n  level-load evidence:")
    for l in level_loads[:6]:
        print(f"    {l.strip()[:160]}")

print()
if not generated_loads and not corrupt and not conn_lost:
    print("  NOTE: zero _Generated_ sub-level loads — with AOC_SEND_WORLD_STREAMING on (default),")
    print("  this is the streaming-gate failure: the ch14 open was sent but the client did not")
    print("  register/load the sub-level packages. The log's ch14 lines name what is missing.")
if fail:
    print("RESULT: FAIL — transport and/or streaming failure signature present.")
    sys.exit(1)
print("RESULT: PASS — no lost/parked reliable bunches, no fault escalation, sub-levels loaded.")
sys.exit(0)
