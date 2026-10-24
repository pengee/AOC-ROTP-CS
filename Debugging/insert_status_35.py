# r35 STATUS insert: the 2026-10-23c entry before "## End-to-end state"
import os

P = r'D:\DEV\AOC\AOC-ROTP-CS\docs\STATUS.md'
raw = open(P, 'rb').read()

ANCHOR = b'## End-to-end state'
assert raw.count(ANCHOR) == 1, 'anchor count %d' % raw.count(ANCHOR)

ENTRY = b"""### 2026-10-23c - round 35 (THE WINDOW FORM PROVEN LIVE + THE END-FAMILY LABELED): the 2026-10-23 04:00 run delivered the nine config windows cleanly (chSeq 876-884, ZERO ReceiveProperties errors - the r33 fatal is fully fixed); Quick Wit still does not trigger (the two known blockers stand: Stat_Stamina still unregistered frame 346, TargetStorage still NULL frame 356); the sprint END triggers now labeled (the 0x??E36381F10F73BC family = ServerEndAbility - the user's catch)

- THE LIVE RESULT: "[Sequencer] >> ch3 player-config windows (9 fragments, chSeq
  876..884, 6326B) sent BEFORE the storage windows" and the client STAYED IN THE WORLD
  (no ContentBlockFail, no bounce to select). AOC.log: ZERO
  ReceiveProperties_BackwardsCompatible errors, 257 LogRep builder lines - the window
  replay form (the true partial flags + the pInits' export sections + the pawn remap)
  is proven on the wire. The quest/objectives + THE PURCHASED SKILL RANKS now land.
- THE END-FAMILY LABEL (the user's note, shipped): the 250-bit end triggers =
  0x??E36381F10F73BC (observed 0x10E36381.. and 0x06E36381.. - the high word varies
  per instance; the pattern = & 0x000000FFFFFFFFFF == 0x00E36381F10F73BC) - the
  detector now labels them "(the ability END call - ServerEndAbility)". Build green.
- THE REMAINING QUICK WIT BLOCKERS (both known, both still open):
  (1) the stat state - "GetStatValueByName(Stat_Stamina): Stat Name does not exist"
  still fires (frame 346): the stat NAME registry (the design-data definitions) is
  empty AND the stat VALUES (the genuine's ch4/ch5 open-window content) are not sent
  (the r34 retirement - they are spawn-window data);
  (2) the resource storage - "TargetStorage does not exist" still fires (frame 356):
  the 985's payload still drops on the NULL 10341556.
- THE NEXT BUILDS (in order): (1) THE STAT WRITES - the genuine's stat-array deltas
  are ALREADY ON DISK as the item-5 corpus (Debugging/output/fastarray_delta/
  StatInt32InstRep_ch4_seq955.bin etc. - the [u32 cnt][u64 zero][u32 nc][N x 128b]
  form our writer covers); the write = the [packed handle][packed len][the delta]
  record on the pawn channel - THE HANDLE (the AoCStatsComponent's StatRepInt32Owner
  frame index) is the one missing number: pin it via the CVar
  net.LogSkippedRepNotifies=1 (the -ExecCmds launch-arg route - the r8-proven path;
  the ini [ConsoleVariables] route did NOT load) so the client names every property
  write, or via the frame arithmetic once the RepHeldItem-owner count is pinned.
  (2) THE RESOURCESTORAGE BIND (the r32 plan - mirror the W-windows' export entries).
  (3) if Quick Wit then triggers: the reply emitter (the cooldown/GCD write) = the
  visible win.

"""

i = raw.index(ANCHOR)
out = raw[:i] + ENTRY + raw[i:]
tmp = P + '.tmp35'
open(tmp, 'wb').write(out)
os.replace(tmp, P)
chk = open(P, 'rb').read()
assert b'2026-10-23c - round 35' in chk
assert chk.count(b'\xef\xbf\xbd') == raw.count(b'\xef\xbf\xbd'), 'U+FFFD count changed!'
print('inserted OK; size %d -> %d' % (len(raw), len(chk)))
