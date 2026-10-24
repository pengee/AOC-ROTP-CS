# r48 STATUS insert: the 2026-10-24g entry (the bind landed live + the splice bug)
import os

P = r'D:\DEV\AOC\AOC-ROTP-CS\docs\STATUS.md'
raw = open(P, 'rb').read()

ANCHOR = b'## End-to-end state'
assert raw.count(ANCHOR) == 1, 'anchor count %d' % raw.count(ANCHOR)

ENTRY = b"""### 2026-10-24g - round 48 (THE BIND LANDED LIVE + THE r40 SPLICE BUG): the v7 run TRANSFORMED the wire - ZERO corrupted packets, ZERO path-load failures, ZERO queues (the whole r41-r47 failure family closed) - AND THE BIND WORKED END-TO-END: the warm-up bunch registered the archetype, ch4's open processed with zero fails, the possession arrived (the baked-seq fix), the ch19 window completed, and the block walk hit THE FULL DREAM SEQUENCE - "loaded Class /Script/GameSystemsPlugin.ResourceStorageComponent from <11144499416456600109>" -> "Instantiating sub-object. Class: ResourceStorageComponent, Actor: PlayerPawn_C_xxx" -> "RegisterNetGUID_Client: ObjectId: 10341556, Object: ResourceStorageComponent_xxx" (the r40 goal ACHieved: the component created + bound on the pawn); THEN the fatal: "ReadContentBlockPayload FAILED ... RepObj: CharacterAppearanceComponent ... Closing connection" - THE r40 SPLICE BUG FOUND: the Splice call updated `content` but NEVER `contentBits`, so the fragment split ran at the PRE-SPLICE size and truncated the spliced content by EXACTLY the creation block's 269 bits - the morph block's payload lost its tail (the client walked the creation block fine, then the morph's 26950-bit read ran out of bits); LATENT SINCE r40 (the r44-era runs never reached the walk - the SNA failed first; r41-47 died earlier still); the r48 fix = contentBits += resourceStorageBindBits (one line) + ChainWindowWalkTests (the emitted window reassembled + walked: 29603 bits consumed exactly, the morph 26950b intact, the bind block before it) + the BUILD STAMP bumped to r48 (it still said r46 - misleading this round)

- THE LATENT-BUG LAW: a splice that grows the content MUST grow the size variable in
  the SAME statement block; the printout that "looks right" (29334 -> 29603) while the
  split uses the stale value = the classic silent-truncation shape. The r40 console
  line was CORRECT and the wire WRONG - the log's size print (the client's window
  total) is the ground truth, not the server's own narration.
- THE ARITHMETIC THAT PINNED IT: the client's completed window = 29334 bits; the
  spliced content = 29603; the difference = 269 = the creation block = the truncation.
  (The r44 window 78235 = the truncated region + the tail's fragments merging into
  the same partial window - the tail = partial continuations of the open window.)
- THE NEXT RUN = the full chain: the morph payload intact -> the appearance pipeline
  -> the 985's TargetStorage resolving against the BOUND ResourceStorageComponent ->
  the resource payload landing -> the Quick Wit press.

"""

out = raw.replace(ANCHOR, ENTRY + ANCHOR, 1)
tmp = P + '.tmp'
open(tmp, 'wb').write(out)
os.replace(tmp, P)
print('inserted', len(ENTRY), 'bytes')
