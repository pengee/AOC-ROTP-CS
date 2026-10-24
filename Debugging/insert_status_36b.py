# r36b STATUS insert: the 2026-10-23e entry before "## End-to-end state"
import os

P = r'D:\DEV\AOC\AOC-ROTP-CS\docs\STATUS.md'
raw = open(P, 'rb').read()

ANCHOR = b'## End-to-end state'
assert raw.count(ANCHOR) == 1, 'anchor count %d' % raw.count(ANCHOR)

ENTRY = b"""### 2026-10-23e - round 36b (THE STAT-WRITE FATAL TRIAGED + THE CALIBRATION MINED + ROLLED BACK): the 2026-10-23 16:57 run - the stat-write bunch (ch4 seq 306, 165.2B) died with "ReceivedRPC: ReceivePropertiesForRPC - Mismatch read. Function: ClientRecieveLocationAndRotationCorrection" -> "ReceivedBunch: Invalid replicated field 0" -> disconnect; TWO LAWS MINED: (1) the 986's 18-bit header = THE RPC-CALL BLOCK TYPE (the record CALLED a function, it did not write a property); (2) handle 59 = ClientRecieveLocationAndRotationCorrection - the 0-1xx export range = THE FUNCTION TABLE; AOC_SEND_STAT_ARRAY DEFAULT OFF

- THE FAILURE (AOC.log frame 308): the stat bunch arrived (Channel[4] Seq 306, Size
  5.8+165.2 = the round-36 record) -> "ReceivedRPC: ReceivePropertiesForRPC - Mismatch
  read. Function: ClientRecieveLocationAndRotationCorrection, Object: PlayerPawn_C"
  -> "ReceivedBunch: Invalid replicated field 0 in PlayerPawn_C" (the r43-class kill)
  -> ProcessBunch failed -> Closing connection -> back to select.
- THE TWO LAWS:
  (1) THE 986 HEADER = THE RPC-CALL TYPE. The genuine 985/986's [handle][len][window]
  records = RPC CALL records - the block type routes to ReceivedRPC, which looks the
  handle up in the FUNCTION table and deserializes the window as the function's PARAMS.
  The stat bytes as params = the mismatch read = fatal. A PROPERTY write needs a
  DIFFERENT block type (the property-record blocks - e.g. the ch114 NPC delta blocks,
  the r29g "ActorRootNoRepLayout" family) and likely a different handle range.
  (2) THE EXPORT TABLE'S 0-1xx RANGE = THE FUNCTION TABLE: the 985's 108 =
  ClientReceiveStoragePayload + now 59 = ClientRecieveLocationAndRotationCorrection -
  both RPC FUNCTIONS. The property handles (if the same table) = elsewhere in the
  order, or the property path uses the OTHER block type's own numbering.
- THE CALIBRATION LOOP = MINED (one name per fatal run - expensive but certain):
  each [986-hdr][handle=N][params] attempt names function #N in the client log. The
  offline derivation = the SDK's pawn-chain RPC enumeration ordered to fit the anchors
  (59 = ClientRecieveLocationAndRotationCorrection, 108 = ClientReceiveStoragePayload).
- THE ROLLBACK: AOC_SEND_STAT_ARRAY DEFAULT OFF (both the gate flip + the lesson in
  the sequencer comment); build green (a leftover testhost had locked the DLL - killed).
- NEXT: (1) THE PROPERTY-BLOCK HEADER HUNT - extract a genuine property-record block
  header from the ch114 NPC delta bunches (the ch114 updates = ordinary property
  deltas - the correct block type + the property handle range in one dig); (2) the
  function-table enumeration (the SDK + the two anchors); (3) rebuild the stat write
  on the property path; (4) the ResourceStorage bind + the reply emitter unchanged.

"""

i = raw.index(ANCHOR)
out = raw[:i] + ENTRY + raw[i:]
tmp = P + '.tmp36b'
open(tmp, 'wb').write(out)
os.replace(tmp, P)
chk = open(P, 'rb').read()
assert b'2026-10-23e - round 36b' in chk
assert chk.count(b'\xef\xbf\xbd') == raw.count(b'\xef\xbf\xbd'), 'U+FFFD count changed!'
print('inserted OK; size %d -> %d' % (len(raw), len(chk)))
