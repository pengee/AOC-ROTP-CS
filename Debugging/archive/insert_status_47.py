# r47 STATUS insert: the 2026-10-24f entry (the baked-seq law + v7)
import os

P = r'D:\DEV\AOC\AOC-ROTP-CS\docs\STATUS.md'
raw = open(P, 'rb').read()

ANCHOR = b'## End-to-end state'
assert raw.count(ANCHOR) == 1, 'anchor count %d' % raw.count(ANCHOR)

ENTRY = b"""### 2026-10-24f - round 47 (THE WARM-UP PROVEN + THE BAKED-SEQ LAW + V7): the r46 run RODE (the BUILD STAMP verified) and the warm-up WORKED - its bunch processed cleanly (ch3-214, 2 NetGUIDs registered incl. the CDO guid for the SNA), ch4's open registered its own pair with ZERO path failures (the residency race is GONE), and ch19's fragA resolved the pair FROM CACHE (the first cache-hit walk) - but TWO parks remained: (a) THE BAKED-SEQ LAW: the possession bunch's header bakes PcChSequence+2 AT BUILD TIME and the client reads THAT (not the route's seq) - with the warm-up at pc+2 the possession arrived carrying the warm-up's seq and the client dropped it ("Received outdated bunch (Channel 3 Current Sequence 214)") -> the ch3 reliable stream gapped at 215 -> 49 queued bunches -> THE LOADING LOOP; fix = PossessionEmitter.Build takes chSeq (+ the NameUpdate shifted the same way); (b) the fragA pair STILL failed its walk even on cached guids (invalid-0 + 2 "Failed to load path name" after the two cache-hit loads) - the NoLoad=true + cached-guid form is ITSELF broken; the r44 14-entry form = the only fragA shape that ever processed cleanly, and the warm-up now registers the CDO guid BEFORE the SNA walks (the r44 NOT_IN_CACHE cannot recur) -> V7 = the pair REMOVED from fragA (14 entries, final); tests updated; suite pending

- THE BAKED-SEQ LAW (the round's general lesson): every bunch's header ChSequence is
  written into the bytes by its BUILDER; a route-level resequencing is cosmetic. ANY
  builder that hard-allocates a slot must be updated when the slot map changes - and
  the possession (pc+2) + the name (pc+3) both were.
- THE FRAGA PAIR LAW (final, 7 runs of evidence): the archetype pair processes cleanly
  ONLY as (eager NoLoad=false) on a fresh context (the warm-up bunch, the ch4 open);
  in fragA it fails in EVERY form (unresolved+eager = the r41-43 race; unresolved+NoLoad
  = the r45-46 walk failure; cached+NoLoad = the r47 walk failure). fragA carries 14
  entries; the pair lives in the warm-up + ch4's open.

"""

out = raw.replace(ANCHOR, ENTRY + ANCHOR, 1)
tmp = P + '.tmp'
open(tmp, 'wb').write(out)
os.replace(tmp, P)
print('inserted', len(ENTRY), 'bytes')
