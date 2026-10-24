# r36 STATUS insert: the 2026-10-23d entry before "## End-to-end state"
import os

P = r'D:\DEV\AOC\AOC-ROTP-CS\docs\STATUS.md'
raw = open(P, 'rb').read()

ANCHOR = b'## End-to-end state'
assert raw.count(ANCHOR) == 1, 'anchor count %d' % raw.count(ANCHOR)

ENTRY = b"""### 2026-10-23d - round 36 (THE STAT WRITE SHIPPED - the first synthesized property write): the genuine's pawn stat-array delta carved from the ch4-955 open-window final via our own FastArrayDeltaReader (THE REAL VALUES: 56.37/140.75/1.05/1.0/-1.0 across 9 stats) and re-emitted as the full BackwardsCompatible_r record - [the 986's 18-bit block header][packed handle][packed len][the 1280b delta] as a plain reliable ch4 bunch; the handle CLI-tunable (AOC_STAT_HANDLE, default 59) because the frame arithmetic has one unpinned component; ALSO the round-35 follow-ups: the sprint-END label = python-verified CORRECT but the user's run showed the OLD label -> THE STALE-HOST LAW STRUCK (restart the host!); the ExecCmds DID ride the client command line but produced 0 skip lines (the in-game console = the fallback)

- THE EXTRACTION (TmpStatDeltaExtract): our FastArrayDeltaReader.LocateAndDecode on the
  ch4/ch5-955 corpus bunch dumps with the client-log ground-truth keys ([17,19,18,20,
  21,22,23,24,25]) - both int32 deltas located (ch4 @bit 3,424 = the PAWN's: 56.36576
  x2, 140.75 x2, 1.05, 1.0 x3, -1.0; ch5 @bit 3,409 = the second actor's: 72.99 x2,
  88.45 x2, ...) - 1,280-bit regions, cnt=31/10, zero=0. The float-array corpus files
  for ch4/ch5 do not exist (only the int32 dumps) - the ch4 int32 set = the V1 write.
- THE EMITTER (StatArrayWriteProbe + StatArrayWriteEmitter): the record = [the genuine
  ch19-986's first 18 bits as the property-record block header][packed handle, 1-based]
  [packed sublen][the delta as the leaf window] - one plain reliable bunch on ch4 after
  the ch19 deltas. THE HANDLE = AOC_STAT_HANDLE (default 59 = 36 class chain + Alignment
  2 + the middle components (CharacterCombatInfo 15 best candidate) + AoCAbility 4 +
  the stats frame's 2nd prop, 1-based) - a wrong handle is non-fatal and the client's
  LogRep ERROR log names it ("Property not found... NetFieldExportHandle: N" - the
  error logs already work via the ini), so ONE RUN CALIBRATES.
- THE TESTS (StatArrayWriteTests): (1) the probe = the located genuine region bit-exact
  AND the FastArrayDeltaWriter re-encodes the model bit-exact (the Option-2 rule);
  (2) the bunch parses back as a plain reliable ch4 fragment whose content = the record
  form with the SIP handle/len readable. Suite: 471 passed / 5 skipped / 0 failed.
- THE ROUND-35 FOLLOW-UPS (the user's 16:00 run): (a) the sprint-END label mask =
  python-verified CORRECT (0x05E3/0x06E3 both match) but the run showed the OLD label
  -> THE HOST RAN THE STALE BINARY (the r44 law - RESTART THE HOST after the build!);
  (b) the -ExecCmds="net.LogSkippedRepNotifies 1" DID ride the client command line
  (visible in the log's Command Line) but 0 skip lines appeared -> the CVar either did
  not take through ExecCmds or no skip events fired; the IN-GAME CONSOLE route = the
  user's offered fallback (run "net.LogSkippedRepNotifies 1" + "Log LogRep Log" live).
- NEXT: THE RUN (restart the host!) - watch for: the "ch4 stat-array write (handle=59,
  ...)" console line; AOC.log's ReceiveProperties errors (a "Property not found...
  Handle: N" = the calibration line - adjust AOC_STAT_HANDLE to the named value and
  rerun); the Stat_Stamina warning's fate; then Quick Wit. THEN: the ResourceStorage
  bind + the reply emitter.

"""

i = raw.index(ANCHOR)
out = raw[:i] + ENTRY + raw[i:]
tmp = P + '.tmp36'
open(tmp, 'wb').write(out)
os.replace(tmp, P)
chk = open(P, 'rb').read()
assert b'2026-10-23d - round 36' in chk
assert chk.count(b'\xef\xbf\xbd') == raw.count(b'\xef\xbf\xbd'), 'U+FFFD count changed!'
print('inserted OK; size %d -> %d' % (len(raw), len(chk)))
