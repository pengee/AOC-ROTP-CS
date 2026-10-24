# r45 STATUS insert: the 2026-10-24c entry (the NoLoad law + the order flip)
import os

P = r'D:\DEV\AOC\AOC-ROTP-CS\docs\STATUS.md'
raw = open(P, 'rb').read()

ANCHOR = b'## End-to-end state'
assert raw.count(ANCHOR) == 1, 'anchor count %d' % raw.count(ANCHOR)

ENTRY = b"""### 2026-10-24c - round 45 (THE NoLoad LAW + THE ORDER FLIP): the v5 run (16 entries CONFIRMED on the wire - the count discriminates v4's 14) proved NoLoad=true DOES NOT prevent the client's eager path load for sid=0 STATIC entries - the archetype pair fired "Failed to load path name" x2 -> corrupt verdict -> the eternal queue AGAIN (the SNA itself fixed: zero NOT_IN_CACHE; v5's other win = the PC's ClientReceiveStoragePayload handler RAN for the first time - the ch3-1012 bunch processed, TargetStorage still NULL at f533); THE RACE LEDGER across four runs: the ch19-first position lost the pawn-package residency race 3 of 4 (f502/f627/f822), while the ch4 open's eager pair (a few frames later, after the client's map-load async completes) won it in EVERY run -> THE FIX = the ch19 CHAIN now sends AFTER the full spawn route (merged into the tail site): by then ch4's open has registered + loaded the pair, so fragA's registrations resolve from the BOUND CACHE with no loads at all (the same Phase D-2 logic the tail already used); fragA keeps its NoLoad pair (harmless once the guid resolves from cache) + the SNA reference stays registered

- THE NoLoad LAW: NoLoad only defers the load for entries the client resolves lazily;
  a sid=0 STATIC guid whose asset-registry entry is not loaded gets its PATH LOADED at
  registration processing REGARDLESS of NoLoad - and a failed asset load there = the
  archive error = the corrupt verdict = the destroyed partial state. The only safe
  static-asset export = one whose object is already loaded (or guaranteed resident).
- THE ORDER LAW (empirical, 4 runs): anything referencing pawn-asset paths must ride
  AFTER the ch4 open's eager registration; before it = racing the client's async map
  load with a 75% observed loss rate.
- THE EXPECTED NEXT-RUN SHAPE: ch19's Bunch Create happens post-spawn; fragA's
  archetype pair load-misses hit the cache (no path loads); the SNA resolves; the
  region blocks process; Instantiating ResourceStorageComponent; the morphs land.

"""

out = raw.replace(ANCHOR, ENTRY + ANCHOR, 1)
tmp = P + '.tmp'
open(tmp, 'wb').write(out)
os.replace(tmp, P)
print('inserted', len(ENTRY), 'bytes')
