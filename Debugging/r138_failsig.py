#!/usr/bin/env python -I
"""r138 round 3: isolate the failure signal in AOC.log vs one PASS log.
- Print every 'timed out' line (full message) with +-1 context.
- Print LogNet / LogNetIo / LogNetDriver / LogENS / LogHandshake category lines (NOT the
  LogNetTraffic SendRawBunch/Sent RPC spam) inside the RequestInitializeCharacter..+9s window.
- Print the FIRST 12 meaningful lines AFTER InitializeHUDMode in each (where FAIL diverges).
"""
import json, os, sys
from datetime import datetime, timedelta

sys.stdout.reconfigure(encoding="utf-8")
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
LOGS = ["AOC.log", "AOC_5429E4D3D50D0000.log"]
NOISE = ("SendRawBunch", "Sent RPC", "PendingTransfer", "Sendlostack", "Received ack",
         "LogNetTraffic", "FlushNet", "Received raw control type")
GOOD = ("LogNet", "LogNetIo", "LogNetDriver", "LogENS", "LogHandshake", "LogNetPackageMap",
        "LogNetBunch", "LogRep", "LogBlueprintUserMessages", "LogNetGUID", "LogWorldPart",
        "LogStreaming", "LogAOCEngine", "LogGame", "LogNetConnection")

def ts(s):
    try:
        return datetime.strptime(s[:23], "%Y-%m-%dT%H:%M:%S.%f")
    except Exception:
        return None

for name in LOGS:
    p = os.path.join(ROOT, "ClientLogs", name)
    rows = []
    with open(p, "r", encoding="utf-8", errors="replace") as f:
        for ln in f:
            ln = ln.strip()
            if not ln.startswith("{"):
                continue
            try:
                d = json.loads(ln)
            except Exception:
                continue
            rows.append((ts(d.get("timestamp", "")), d.get("category", ""), str(d.get("message", ""))))
    print("======== %s (%d lines) ========" % (name, len(rows)))
    print("--- 'timed out' lines (+-1) ---")
    for i, (t, c, m) in enumerate(rows):
        if "timed out" in m.lower():
            for j in range(max(0, i - 1), min(len(rows), i + 2)):
                t2, c2, m2 = rows[j]
                print("   %s %-20s %s" % (t2.strftime("%H:%M:%S.%f")[:-3] if t2 else "?", c2[:20], m2[:180]))
            print("   ...")
    anchor = next((r[0] for r in rows if "InitializeHUDMode" in r[2]), None)
    if anchor:
        print("--- meaningful lines InitializeHUDMode .. +9s (skip traffic spam) ---")
        n = 0
        for t, c, m in rows:
            if t is None or t < anchor or t > anchor + timedelta(seconds=9):
                continue
            if not m or c == "LogNetTraffic":
                continue
            if any(k in m for k in ("SendRawBunch", "Sent RPC")):
                continue
            print("   %s %-22s %s" % (t.strftime("%H:%M:%S.%f")[:-3], c[:22], m[:170]))
            n += 1
            if n >= 40:
                break
    print()
