# -*- coding: ascii -*-
# Scan the genuine-session client log (ClientLogs/AOC_replay.log) for item/storage evidence:
#  (1) any occurrence of the 13 equipment FItemInstance record ids found in the capture's
#      Equipment window (Debugging/output/storage-value-ch19-962.bin, item-interior u64 @0),
#  (2) the LogAoC_Inventory / LogAoC_Item log lines the game emits while populating storage.
# Usage: python Debugging/scan_replay_log_items.py [logpath]
import re
import sys

path = sys.argv[1] if len(sys.argv) > 1 else "AOC_replay.log"

# decimal + hex spellings of the captured equipment record ids (slots 1,2,5,6,15,16,17,23,26,29,33,35,38)
IDS = [
    b"6064630736269279236", b"6064634744584208707", b"6064630214426886486",
    b"6064630214427083132", b"6064630214427279778", b"6064631131688402948",
    b"6064630695486029824", b"6064631670974054529", b"6064629382556287782",
    b"6064634744581914946", b"6064634744578441536", b"6064634744576540991",
    b"6064634744579883329",
    b"5429E585D93F0004", b"5429E92B1B6F0143", b"5429E50C59040156",
]
CAT = re.compile(rb"LogAoC_[A-Za-z]+")
ITEMWORD = re.compile(rb"(?i)(item|inventory|backpack|equipment|slot)")

hits = {}
catcnt = {}
samples = []
n = 0
with open(path, "rb") as f:
    for line in f:
        n += 1
        for i in IDS:
            if i in line:
                hits.setdefault(i, []).append((n, line[:400]))
        for m in CAT.finditer(line):
            k = m.group(0)
            catcnt[k] = catcnt.get(k, 0) + 1
        if ITEMWORD.search(line) and len(samples) < 60:
            samples.append((n, line[:400]))

print("scanned lines:", n)
print("== captured record-id hits:")
for i, v in hits.items():
    print("  ", i.decode(), "count", len(v))
    for ln, l in v[:3]:
        print("       ", ln, l.decode("utf-8", "replace").strip()[:300])
if not hits:
    print("   (none)")
print()
print("== LogAoC_ categories seen (top 24):")
for k, c in sorted(catcnt.items(), key=lambda x: -x[1])[:24]:
    print("   %-24s %d" % (k.decode("utf-8", "replace"), c))
print()
print("== first lines mentioning item/inventory/slot:")
for ln, l in samples[:40]:
    print("  ", ln, l.decode("utf-8", "replace").strip()[:280])
