# r44 STATUS insert: the 2026-10-24b entry (the v4 run triage + v5)
import os

P = r'D:\DEV\AOC\AOC-ROTP-CS\docs\STATUS.md'
raw = open(P, 'rb').read()

ANCHOR = b'## End-to-end state'
assert raw.count(ANCHOR) == 1, 'anchor count %d' % raw.count(ANCHOR)

ENTRY = b"""### 2026-10-24b - round 44 (THE WIRE TRANSFORMED + THE V4 REGRESSION CAUGHT + V5): the verified-fresh run (the splice line on the server console) FIXED the entire r41-r43 failure family - ZERO dependency queues, ZERO failed path loads, fragA processed cleanly ("Received New partial bunch. It only contained NetGUIDs. Channel: 19"), the components + THE CLASS loaded ("InternalLoadObject loaded Class /Script/GameSystemsPlugin.ResourceStorageComponent from NetGUID <11144499416456600109>", checksum 4086463693, the SanityCheckExport outer warning benign), and the full 78,235-bit ch19 window COMPLETED at f708 - but the visuals stayed default because MY V4 REMOVAL BROKE THE SNA: the region's SerializeNewActor hit "failed to find/spawn actor ... NOT_IN_CACHE" for the archetype guid (the SNA's archetype reference NEEDS fragA's guid->path registration; the ch4 open's own eager copy arrives ONE FRAME LATE) - the pair was LOAD-BEARING, not redundant; V5 = the pair RESTORED in NoLoad=true form (exactly v3 - which the r43 stale-host run never exercised); the other r44 find = the PRE-EXISTING W3 pInit alignment bug (ch3 seq 884 "Corrupt partial bunch. Initial partial bunches are expected to be byte-aligned. BitsLeft = 545" - the PcPostInitWindowEmitter's 513/521/545-bit pInits are %8=1; ONE window's pInit lost per run since the r28 era; deferred - the tail carries W3's payloads anyway); tests reverted to the 16-entry layout

- THE V4 LESSON (the honest ledger): 'the statics resolve from the client's own asset
  data' was WRONG for the SNA's archetype ref - the SNA resolves it through the
  REGISTRATION (NoLoad path) + the pending machinery; removing the registration = the
  SNA has nothing to resolve. The pair's two roles: (a) the guid->path mapping for the
  SNA (load-bearing in fragA), (b) the eager CDO bind (ch4's copy's job).
- THE STATE OF THE WIRE after v5 (expected): the SNA resolves (pending until ch4's copy
  binds, then drains), the region blocks process, the creation block instantiates
  ResourceStorageComponent, the morph/armor data lands, and the 985's TargetStorage
  resolves against the created component.

"""

out = raw.replace(ANCHOR, ENTRY + ANCHOR, 1)
tmp = P + '.tmp'
open(tmp, 'wb').write(out)
os.replace(tmp, P)
print('inserted', len(ENTRY), 'bytes')
