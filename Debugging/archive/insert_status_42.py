# r42 STATUS insert: the 2026-10-23j entry (the r41 live triage -> the eager-load race)
import os

P = r'D:\DEV\AOC\AOC-ROTP-CS\docs\STATUS.md'
raw = open(P, 'rb').read()

ANCHOR = b'## End-to-end state'
assert raw.count(ANCHOR) == 1, 'anchor count %d' % raw.count(ANCHOR)

ENTRY = b"""### 2026-10-23j - round 42 (THE REAL ROOT CAUGHT: THE EAGER ASSET-LOAD RACE + THE DETERMINISTIC MINT): the r42 run's ch19 fragA was discarded as a CORRUPTED PACKET - "InternalLoadObject: Failed to load path name" x2 (the archetype pair's EAGER NoLoad=false asset loads; the PlayerPawn package was not yet resident at fragA's arrival, ~6 frames before ch4's identical copy loaded it fine) -> "InBunch.IsError() after InternalLoadObject" -> "Received corrupted packet data" -> THE PARTIAL STATE DESTROYED -> every ch19 continuation queued forever (the visual state identical to r41 = the same corpse); the f841 retransmission reprocessed ALL 16 exports cleanly ("ReceiveNetGUIDBunch end") yet the queue NEVER drained - once the corrupt verdict fires, the partial is unrecoverable; THE MINT LEDGER CORRECTED: the class-chain guid minting is UNCONDITIONAL and DETERMINISTIC (11144499416456600109 for ResourceStorageComponent + 158953490572197689 for the module - byte-identical across BOTH independent runs; also the archetype pair's 5884483732493103104/05) so the r41 sid-form theory was moot - the client's RegisterNetGUIDFromPath assigns path-keyed guids for /Script class paths regardless of the entry's guid form; THE V3 FIX: (1) fragA's archetype pair -> NoLoad=TRUE (the eager bind stays in the ch4 open where it is load-bearing; the SNA's archetype ref = a static guid resolved from the client's own data; the five NoLoad storage siblings = the in-log proof NoLoad entries never error), (2) the creation block's ClassGuid + the export leaf BOTH = the client's deterministic guid (11144499416456600109|0|0, CLI-tunable AOC_RESOURCE_CLASS_GUID) - one identity across the entry, the client's registration, and the block; tests updated (18/18 targeted); the NEW client datum: the Quick Wit press now surfaces "Ability Not Loaded" on the UI (the ability system answers - a new state signal, not in AOC.log)

- THE RACE WINDOW: the fragA bunch is sent immediately at the spawn moment; the client's
  async package load of PlayerPawn may or may not have completed - r35/r37/r38 won the
  race (the package resident), r41/r42 lost it. NoLoad=TRUE removes the race entirely.
- THE CORRUPTION LAW: an archive error inside the export-bunch processing (an eager load
  failure) = "Received corrupted packet data" = the bunch AND the channel's partial state
  destroyed; retransmissions reprocess the exports but the partial never re-establishes.
  NEVER eager-load an ASSET path from the fragA export list (a /Script class path is
  always resident - safe).
- THE MINT LAW (corrects r41's sid theory): the client mints path-keyed deterministic
  guids for /Script class-path registrations regardless of the entry's guid (sid=0 and
  sid=60 entries both minted identically); reference the client's minted value directly
  (stable across runs) instead of trying to bind ours.

"""

out = raw.replace(ANCHOR, ENTRY + ANCHOR, 1)
tmp = P + '.tmp'
open(tmp, 'wb').write(out)
os.replace(tmp, P)
print('inserted', len(ENTRY), 'bytes')
