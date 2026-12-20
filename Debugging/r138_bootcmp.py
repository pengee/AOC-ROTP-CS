#!/usr/bin/env python -I
"""r138: compare the FAILED triple-flag boot (ClientLogs/AOC.log) vs archived PASS boots.

Prints, per log: token census + the flow window around the world-entry chain
(IntrepidInitialize -> +8s) so we can see what healthy sessions do right where
the failed boot died (rollback 1.1s after RequestInitializeCharacter, per @b55).
"""
import json, os, sys
from datetime import datetime, timedelta

sys.stdout.reconfigure(encoding="utf-8")
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
LOGS = ["AOC.log", "AOC_5429E4D3D50D0000.log", "AOC_5429E4DE51B1008D.log"]
TOKENS = ["ServerUpdateLevelVisibility", "IntrepidInitialize", "RequestInitializeCharacter",
          "InitializeHUDMode", "Welcomed by server", "Mismatch read", "BunchIsError",
          "Received outdated bunch", "timed out", "Shutdown", "CleanedUp", "PlayerReturned",
          "ClientActivateInventory", "SetClientPlayer", "WaitToFinishLogin", "Login complete"]

def ts(s):
    try:
        return datetime.strptime(s[:23], "%Y-%m-%dT%H:%M:%S.%f")
    except Exception:
        return None

for name in LOGS:
    p = os.path.join(ROOT, "ClientLogs", name)
    if not os.path.exists(p):
        print("== %s: MISSING" % name); continue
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
            rows.append((ts(d.get("timestamp", "")), d.get("category", ""), str(d.get("message", ""))[:200]))
    print("== %s: %d json lines" % (name, len(rows)))
    for t in TOKENS:
        hits = [r for r in rows if t.lower() in (r[1] + " " + r[2]).lower()]
        if hits:
            print("   %-28s x%-4d first %s last %s" % (t, len(hits),
                  hits[0][0].strftime("%H:%M:%S.%f")[:-3] if hits[0][0] else "?",
                  hits[-1][0].strftime("%H:%M:%S.%f")[:-3] if hits[-1][0] else "?"))
    anchor = next((r[0] for r in rows if "RequestInitializeCharacter" in r[2]), None)
    if anchor:
        print("   --- window RequestInitializeCharacter -1s .. +8s (cap 46 lines) ---")
        n = 0
        for t, c, m in rows:
            if t is None or t < anchor - timedelta(seconds=1) or t > anchor + timedelta(seconds=8):
                continue
            if c in ("LogTemp", "Viewport") or not m:
                continue
            print("   %s %-22s %s" % (t.strftime("%H:%M:%S.%f")[:-3], c[:22], m[:160]))
            n += 1
            if n >= 46:
                break
    else:
        print("   (no RequestInitializeCharacter in this log)")
    print()
