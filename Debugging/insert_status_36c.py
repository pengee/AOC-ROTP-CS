# r36c STATUS insert: the 2026-10-23f entry before "## End-to-end state"
import os

P = r'D:\DEV\AOC\AOC-ROTP-CS\docs\STATUS.md'
raw = open(P, 'rb').read()

ANCHOR = b'## End-to-end state'
assert raw.count(ANCHOR) == 1, 'anchor count %d' % raw.count(ANCHOR)

ENTRY = b"""### 2026-10-23f - round 36c (THE LABEL BUG FIXED FOR REAL + THE ANCHOR CLASSES PINNED): the sprint-END label bug was MINE - the C# compared the MASKED guid against a FULL 16-digit literal (always false; the earlier "stale host" theory was WRONG - apologies to the user's rebuild); the logic extracted to GameServer.DescribeAbility + pinned by AbilityLabelTests (6/6); THE ANCHORS: handle 59 = ABaseCharacter.ClientRecieveLocationAndRotationCorrection, 108 = UItemStorageComponent.ClientReceiveStoragePayload (the SDK) -> the pawn's export table interleaves the class chain's + the components' RPCs in declaration order -> the IDA func-link tables (the real order, unlike the alphabetized SDK) can enumerate it; the ch114 property-delta templates banked (the seq-0 bunches)

- THE LABEL FIX (r36c): the mask literal 0x00E36381F10F73BC (16 digits) vs the masked
  guid (10 digits max) = never equal. THE FIX: compare against the masked pattern
  0x81F10F73BC; the logic = GameServer.DescribeAbility + the 6-case theory test
  (3 observed ENDs + SPRINT + dodge + an outsider). Build green. THE HONEST CORRECTION:
  the r36 "stale host" diagnosis was wrong - the user DID rebuild; the mask was the bug.
- THE CH114 TEMPLATES (TmpCh114HeaderHunt): the genuine's ordinary NPC property deltas =
  the ch114 SEQ-0 NON-RELIABLE bunches (@pkt#776-778: 2793/7616/3838 bits, heads
  00110000.../11111011.../10010010... = the property-record block family - vs the
  986's RPC header 011000010001010000) + the 955/956 partial window pair - banked to
  Debugging/output/ch114_delta_*.bin for the property-path rebuild.
- THE FUNCTION-TABLE STRUCTURE (the SDK): 59 = ABaseCharacter.ClientRecieveLocationAnd-
  RotationCorrection (a CLASS-chain RPC), 108 = UItemStorageComponent.ClientReceive-
  StoragePayload (a COMPONENT RPC) - the pawn's export table = [the class chain's RPCs
  + the sub-object components' RPCs] in DECLARATION order (the SDK lists are
  alphabetized - the IDA func-link tables' code-pointer order = the real order). THE
  NEXT DIG: enumerate the tables for [Actor..PlayerCharacter + the components] +
  calibrate against 59/108 -> the full function map -> THE REPLY EMITTER's handles.
- THE CVAR (the user's in-game console attempt): also did not produce skip lines -
  the skip-log route = DEAD for now (the error logs remain the working channel).
- NEXT SESSION: (1) the func-link-table enumeration (IDA, the r30 pattern: the
  {NativeFunc, NamePtr} 16B entries, the code-pointer order); (2) the reply emitter
  for sprint/dodge (the RPC-record form = PROVEN - the genuine's own 986 shape); (3)
  the stat write on the property path (the ch114 templates); (4) the ResourceStorage bind.

"""

i = raw.index(ANCHOR)
out = raw[:i] + ENTRY + raw[i:]
tmp = P + '.tmp36c'
open(tmp, 'wb').write(out)
os.replace(tmp, P)
chk = open(P, 'rb').read()
assert b'2026-10-23f - round 36c' in chk
assert chk.count(b'\xef\xbf\xbd') == raw.count(b'\xef\xbf\xbd'), 'U+FFFD count changed!'
print('inserted OK; size %d -> %d' % (len(raw), len(chk)))
