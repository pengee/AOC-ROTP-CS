# r50 STATUS insert: the 2026-10-24i entry (the name-bunch revert + the external Abilities refactor)
import os

P = r'D:\DEV\AOC\AOC-ROTP-CS\docs\STATUS.md'
raw = open(P, 'rb').read()

ANCHOR = b'## End-to-end state'
assert raw.count(ANCHOR) == 1, 'anchor count %d' % raw.count(ANCHOR)

ENTRY = b"""### 2026-10-24i - round 50 (THE NAME-BUNCH REVERT + THE ABILITIES REFACTOR RECONCILED): the r49 run FATAL'd back to select - "ReadContentBlockHeader FAILED ... ConnectionLost ... Channel: 3" at the NAME BUNCH (ch3 seq 885, 21.1B): the bunch's payload = the pre-content-block "property command" form ([hasRepLayoutExport=0][NumGUIDs=0][cmdIndex][FString]) and the client parses EVERY bunch on an open actor channel as a CONTENT-BLOCK STREAM -> the payload desynced into a garbage guid read (ObjectId 0x7FFFFFFFFFFFFFFF|4|...) -> the archive error -> the fatal; the r24-era "live-safe" note was WRONG for the current channel state (the r24 runs predated the strict content-block processing); REVERTED to the r48 route (the name bunch gated behind AOC_SPAWN_MINIMAL again, baseSeq = pc+3+(warmup?1:0)); the DESIGN-DATA NAME REWRITE STAYS (byte-identical same-length, innocent - the windows never processed this run); the pawn tag = deferred to a PROPER content-block form (the Phase-A root blob's Name property or the ch114 property-record template); ALSO reconciled the EXTERNAL refactor (the user's parallel edit): the new World/Abilities.cs (the AbilityIds enum + GetAbilityName) - completed it (the END family needs the MASK compare - a plain enum cast only matches a guid whose high 24 bits are zero, none of the observed ENDs; the labels carry the " (Name)" form) - the detector now calls GetAbilityName directly (DescribeAbility retired); WorldSim back to 13 bunches; the BUILD STAMP = r50

- THE BUNCH-CONTENT LAW (the round's general lesson): on an open actor channel, EVERY
  reliable bunch's payload = a content-block stream ([hdr][SubGuid][stably][class]...)
  - a payload in ANY other form (the old property-command form, a bare RPC envelope
  without the block header) = the walker desyncs into a garbage read = the archive
  error = the corrupt verdict = the connection lost. The ONLY valid payloads = the
  content-block forms (the property records / the RPC-call records / the root chains).
- THE EXTERNAL-EDIT LAW: the test file + the World/Abilities.cs landed from a parallel
  edit BETWEEN suite runs (the r49 suite passed 484/0/5 with the old labels); before
  editing a file, re-read it - the on-disk state may have moved.

"""

out = raw.replace(ANCHOR, ENTRY + ANCHOR, 1)
tmp = P + '.tmp'
open(tmp, 'wb').write(out)
os.replace(tmp, P)
print('inserted', len(ENTRY), 'bytes')
