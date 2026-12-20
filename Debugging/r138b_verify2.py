# r138b boot verification part 2: context for the 'CleanupWorld for Verra' hits + session tail.
import re

path = r"ClientLogs\AOC.log"
lines = open(path, encoding="utf-8", errors="replace").read().splitlines()

def ts(l):
    m = re.search(r'"timestamp":"([^"]+)"', l)
    return m.group(1) if m else "?"

hits = [(i + 1, ts(l), l) for i, l in enumerate(lines) if "CleanupWorld for Verra" in l]
print("hits:", len(hits))
print("first:", hits[0][0], hits[0][1])
print("last :", hits[-1][0], hits[-1][1])

# distinct world-ish tokens in the hit messages
from collections import Counter
names = Counter()
for _, _, l in hits:
    m = re.search(r"CleanupWorld for ([^\"]+?)(?:\\\\n|\")", l)
    names[m.group(1) if m else "?"] += 1
for n, c in names.most_common(8):
    print("  ", c, n[:90])

# sample raw hit
print("sample:", hits[30][2][:300])

# any second join?
welc = [(i + 1, ts(l)) for i, l in enumerate(lines) if "Welcomed by server" in l]
print("Welcomed count:", len(welc), welc[:4])

# session tail: last 6 lines (trimmed)
print("--- tail ---")
for l in lines[-6:]:
    print(l[:220])
