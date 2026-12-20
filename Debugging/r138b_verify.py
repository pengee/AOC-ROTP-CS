# r138b boot verification: scan the latest ClientLogs\AOC.log session for health markers.
import re
from collections import Counter

path = r"ClientLogs\AOC.log"
lines = open(path, encoding="utf-8", errors="replace").read().splitlines()
print("lines:", len(lines))

def ts(l):
    m = re.search(r'"timestamp":"([^"]+)"', l)
    return m.group(1) if m else "?"

print("first ts:", ts(lines[0]))
print("last  ts:", ts(lines[-1]))

bad = ["Mismatch read", "BunchIsError", "bIncompatible", "NetFaultState",
       "USOCK_Closed", "NET_ERROR", "timed out", "CleanupWorld for Verra",
       "Queuing bunch", "Reliable buffer overflow"]
flow = ["Welcomed by server", "IntrepidInitialize", "RequestInitializeCharacter",
        "InitializeHUDModeForInGame", "TryLogoutXClient", "Quitting the game"]

bc = Counter()
fc = {}
first19 = None
for i, l in enumerate(lines):
    for b in bad:
        if b in l:
            bc[b] += 1
    for f in flow:
        if f in l and f not in fc:
            fc[f] = (i + 1, ts(l))
    if first19 is None and "ReceiveNetGUIDBunch" in l and "ChIndex 19" in l:
        first19 = (i + 1, ts(l))

print("BAD:", dict(bc) if bc else "NONE")
for f in flow:
    print(" flow", f, fc.get(f, "MISSING"))
print("ch19 GUID bunch:", first19)
