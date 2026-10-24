# r34b STATUS insert: the 2026-10-23b entry before "## End-to-end state"
import os

P = r'D:\DEV\AOC\AOC-ROTP-CS\docs\STATUS.md'
raw = open(P, 'rb').read()

ANCHOR = b'## End-to-end state'
assert raw.count(ANCHOR) == 1, 'anchor count %d' % raw.count(ANCHOR)

ENTRY = b"""### 2026-10-23b - round 34b (THE CONFIG WINDOWS REBUILT + RE-ARMED): the two ch3 windows now replay COMPLETE - nine partial fragments with the fixture's true header flags (the pInits' export sections verbatim, the 7616-bit conts, the finals), window B's four genuine-pawn-guid references remapped to the session pawn (the PcPostInitWindowEmitter.RemapPawnGuid form); the ch4/ch5 stat sets RETIRED from the post-init route (spawn-window data - the open-content program); gate AOC_SEND_PLAYER_CONFIG back DEFAULT ON; suite 468/5/0

- THE PROBE (PlayerConfigWindowProbe): 9 fragments, each carrying the genuine's chSeq +
  the fixture-true flags + the verbatim content: window A = [960 pInit 1009b W/EXPORTS]
  [961-963 conts 7616b][964 final 2985b] (the quest/objectives), window B = [993 pInit
  1449b W/EXPORTS][994-995 conts][996 final 6590b] (the design-data map + THE PURCHASED
  SKILL RANKS). The guid scan: window B references the GENUINE pawn guid
  (10341538/60/1860730596) at 993's export section + 3x in 994 - remapped at build time;
  window A = clean (verbatim).
- THE EMITTER (PlayerConfigEmitter, rewritten): BuildCh3(baseSeq, sessionPawn) -> 9
  partial fragments in the AppendTailFragment form (ExplicitHasPme=true +
  HasPmeValue=frag.HasExports - the pInits' export sections ride inline in the content),
  consecutive session ch3 chSeqs, the pawn remap = the RemapPawnGuid form
  ([objLo][0][60][RandomHash] -> [sessionLo][sessionHi][60][RandomHash(sessionPawn)]).
- THE RETIREMENT: the round-33 ch4/ch5 stat sets are OUT of the post-init route (they
  are the genuine's ACTOR-OPEN window finals - spawn-stream data; extending OUR open
  emitters' content = the separate open-content program). The old PlayerConfigProbe is
  deleted; the extraction facts stay banked (STATUS 2026-10-23a + the bins).
- THE TESTS (PlayerConfigEmitterTests): (1) the nine fragments match the fixture's ch3
  960-964/993-996 extraction BYTE-EXACT including the header flags; (2) Build round-trips
  - the nine headers parse back with the true partial/pInit/pFinal flags and the
  consecutive seqs, window A verbatim, window B byte-exact against the reference remap.
  Suite: 468 passed / 5 skipped / 0 failed.
- NEXT: the live run (RESTART THE HOST - the stale-host law): expect the console line
  "ch3 player-config windows (9 fragments...)" before the storage windows; then the
  usual - Quick Wit + sprint/dodge presses, the AOC.log watch (the Stat_Stamina warning?
  the TargetStorage warning? any ReceiveProperties errors - LogRep stays on via the
  ini). The spawn-content program (the ch4/ch5 stats inside OUR open windows) + the
  ResourceStorage bind fix = the following builds.

"""

i = raw.index(ANCHOR)
out = raw[:i] + ENTRY + raw[i:]
tmp = P + '.tmp34b'
open(tmp, 'wb').write(out)
os.replace(tmp, P)
chk = open(P, 'rb').read()
assert b'2026-10-23b - round 34b' in chk
assert chk.count(b'\xef\xbf\xbd') == raw.count(b'\xef\xbf\xbd'), 'U+FFFD count changed!'
print('inserted OK; size %d -> %d' % (len(raw), len(chk)))
