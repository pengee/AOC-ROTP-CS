# r33 STATUS insert: the 2026-10-22c entry before "## End-to-end state"
import os

P = r'D:\DEV\AOC\AOC-ROTP-CS\docs\STATUS.md'
raw = open(P, 'rb').read()

ANCHOR = b'## End-to-end state'
assert raw.count(ANCHOR) == 1, 'anchor count %d' % raw.count(ANCHOR)

ENTRY = b"""### 2026-10-22c - round 33 (THE PLAYER CONFIGURATION DERIVED FROM THE REPLAY - SHIPPED): the user's two-question round - (1) the dbc dump tool = YES but secondary (the record guids are not stored plain; the reader lives in the client); (2) THE FULLY-CONFIGURED PLAYER = IN THE REPLAY DATA, CONFIRMED - the ch3 config pair (964 the quest state, 996 THE DESIGN-DATA MAP + THE PURCHASED SKILL RANKS) + the ch4/ch5 STAT SETS (955: 9 StatInt32 + 1 StatFloatArray + 22 EffectInst each) now ride the post-init route, gated AOC_SEND_PLAYER_CONFIG default ON; suite 466/5/0

- THE DISCOVERY SEQUENCE: the fa_expected_model.json corpus (the item-5 client-log
  semantic ground truth, 980 entries) names the genuine's stat/prog writes per channel:
  ch4 seq=955 (9 StatInt32 ids 17,19,18,20..25 + StatFloatArray id 3 + EffectInst
  cnt=22), ch5 seq=955 (the second set), ch3 seq=996 (the 22-entry FDesignDataObjectId
  map + THE PURCHASED SKILL RANKS, 6 entries - the character progression), ch3 seq=964
  (NarrativeQuestInstance + the 32-entry ObjectiveMarkerItem). ALL AT PACKETS 25-118:
  THE GENUINE CONFIGURES THE PLAYER DURING THE JOIN, not post-init.
- THE 983 DUPLICATE (caught before it shipped): the genuine's ch19 seq=983 (the pawn's
  stat/held-item set) IS THE APPEARANCE TAIL'S LAST FRAGMENT (2075b partial-final in
  AppearanceChainTailProbe) - the stats ALREADY RIDE in our tail replay. The round-33
  attempt to prepend a 983 bunch to the pawn deltas was a DUPLICATE and was reverted;
  the probe stays the three-bunch 984/985/986 form (the r29 comment's "after its
  959-983 tail" meant 983 IS the tail's end).
- THE BYTE-PAD LESSON (the tests caught it twice): the probe bit-sizes must be the
  FRAMING WALKER's true ContentBitCounts (2985/6590/7094/4950), not the padded
  byte-counts x8 (2992/6592/7096/4952), and multi-bunch probe streams must be
  BIT-CONTIGUOUS (no inter-bunch pad bits - the 984's 5 pad bits shifted the whole
  delta stream). Both probes regenerated bit-contiguous and verified against the
  fixture byte-exact.
- THE EMITTER (PlayerConfigEmitter + PlayerConfigProbe, the PawnPostInitDeltaEmitter
  plain-reliable form, verbatim, NO remaps - zero capture-family guid hits in all
  four): the ch3 pair rides FIRST in the ch3 post-init route (before the storage
  windows, session chSeqs); the ch4/ch5 stat sets ride right before the pawn deltas.
  Gate AOC_SEND_PLAYER_CONFIG, DEFAULT ON (0 = rollback to the r32 behavior).
- THE SUITE: 466 passed / 5 skipped / 0 failed (the new PlayerConfigEmitterTests x2 +
  the reverted-and-fixed PawnPostInitDeltaTests + TmpPlayerConfigExtract all green;
  the probe-vs-fixture asserts are byte-exact against the fixture's first
  occurrences).
- THE EXPECTED LIVE EFFECT: the pawn receives its stat values (the StatInt32 arrays =
  health/resource stats) + the character progression (the skill ranks + the
  design-data map). QUICK WIT may now pass CanUseAbility IF its gate reads the stat
  values; the resource STORAGE payload (the 985) still drops on the NULL 10341556
  (the r32 smoking gun) - the ResourceStorage bind fix remains the next build. The
  Stat_Stamina NAME warning may persist (the stat name registry = the design-data
  definitions, a separate registration).
- NEXT: (1) the live run (restart the host first - the stale-host law); (2) the
  ResourceStorage bind fix (mirror the W-windows' export entries; the r32 plan);
  (3) if Quick Wit now triggers, the reply emitter (the cooldown/GCD write) becomes
  the visible win.

"""

i = raw.index(ANCHOR)
out = raw[:i] + ENTRY + raw[i:]
tmp = P + '.tmp33'
open(tmp, 'wb').write(out)
os.replace(tmp, P)
chk = open(P, 'rb').read()
assert b'2026-10-22c - round 33' in chk
assert chk.count(b'\xef\xbf\xbd') == raw.count(b'\xef\xbf\xbd'), 'U+FFFD count changed!'
print('inserted OK; size %d -> %d' % (len(raw), len(chk)))
