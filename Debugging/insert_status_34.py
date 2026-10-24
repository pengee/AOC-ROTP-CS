# r34 STATUS insert: the 2026-10-23a entry (the regression + the fix) before "## End-to-end state"
import os

P = r'D:\DEV\AOC\AOC-ROTP-CS\docs\STATUS.md'
raw = open(P, 'rb').read()

ANCHOR = b'## End-to-end state'
assert raw.count(ANCHOR) == 1, 'anchor count %d' % raw.count(ANCHOR)

ENTRY = b"""### 2026-10-23a - round 34 (THE REGRESSION TRIAGED + ROLLED BACK): the 2026-10-23 run failed back to character select - the client's own log named the killer: "UActorChannel::ReceivedBunch: ReadContentBlockPayload FAILED... Closing connection" on CHANNEL 3 (the PC, seq 439, 373.1 bytes = THE ch3-964 CONFIG BUNCH); THE ROOT CAUSE = the four config bunches are PARTIAL-WINDOW FINALS, not plain reliable bunches - the emitter sent window closers standalone and the reader desynced; gate AOC_SEND_PLAYER_CONFIG DEFAULT OFF (the r32 behavior restored); the full window map banked for the rebuild

- THE FAILURE (AOC.log frame 710, 6s into the Verra world): "Received: Channel[3].
  Seq 439... Reliable Bunch, Channel 3 Sequence 439: Size 5.8+373.1" -> "Actor
  AoCPlayerControllerBP_C..." -> "UActorChannel::ReceivedBunch: ReadContentBlockPayload
  FAILED. Bunch.IsError() == TRUE. Closing connection. RepObj: AoCPlayerControllerBP_C"
  -> SendCloseReason Result=ContentBlockFail -> BroadcastNetworkFailure ConnectionLost ->
  the teardown -> the travel back to Character_Lobby. THE 373.1-BYTE BUNCH = the ch3-964
  config bunch (2,985 bits) - the first of the round-33 pair.
- THE ROOT CAUSE (the framing dump): ALL FOUR config bunches are partial=True,
  PartialInitial=False, PartialFinal=True - THEY ARE PARTIAL-WINDOW FINALS:
    - ch3-964 = the final of [seq 960 pInit 1,009b WITH EXPORTS][961-963 conts
      7,616b x3][964 final 2,985b] = a 27.8K-bit window (the quest/objectives).
    - ch3-996 = the final of [seq 993 pInit 1,449b WITH EXPORTS][994-995 conts
      7,616b x2][996 final 6,590b] = a 23.5K-bit window (the design-data map + the
      purchased skill ranks).
    - ch4-955 and ch5-955 = THE GENUINE'S ACTOR-OPEN WINDOW FINALS - the spawn
      streams' closers (the stats ride INSIDE the genuine's pawn/second-actor open
      windows) - NOT post-init addable; they belong to the spawn-content program
      (extending OUR open emitters' content), a separate arc.
  Sending a window final standalone = the reader's content-block walk desyncs ->
  ReadContentBlockPayload FAIL -> the connection closes (the same law as the r43
  SULV failure). Also note: between 966-991 the genuine's ch3 = a stream of
  [521b pInit-with-exports][1965b final] small GUIDExport windows (the objective
  markers etc.) - the whole 960-996 range was never in our replay.
- THE ROLLBACK: AOC_SEND_PLAYER_CONFIG DEFAULT OFF (both sequencer call sites; the
  build green) - the next run = the r32 behavior. RE-ARM ONLY after the rebuild.
- THE R34 BUILD PLAN: replay the TWO ch3 windows in the full PcPostInitWindowEmitter
  form (the pInits with their export sections verbatim + the conts + the finals, the
  true partial flags, consecutive session chSeqs) - the extraction facts are banked
  (the fragments' seqs/bits/flags above); drop the ch4/ch5 sets from the post-init
  route (their data = the spawn-window program).
- ALSO IN THIS ROUND: the tmp extraction prints now include the original header
  flags (the BunchChunk dump) - the standing lesson: NEVER replay captured bunch
  content with invented headers; extract the framing too (the tail-probe model).

"""

i = raw.index(ANCHOR)
out = raw[:i] + ENTRY + raw[i:]
tmp = P + '.tmp34'
open(tmp, 'wb').write(out)
os.replace(tmp, P)
chk = open(P, 'rb').read()
assert b'2026-10-23a - round 34' in chk
assert chk.count(b'\xef\xbf\xbd') == raw.count(b'\xef\xbf\xbd'), 'U+FFFD count changed!'
print('inserted OK; size %d -> %d' % (len(raw), len(chk)))
