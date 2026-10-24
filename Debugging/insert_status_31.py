# r31 STATUS insert: the 2026-10-22a entry (the LogRep run analysis) before "## End-to-end state"
import os

P = r'D:\DEV\AOC\AOC-ROTP-CS\docs\STATUS.md'
raw = open(P, 'rb').read()

ANCHOR = b'## End-to-end state'
assert raw.count(ANCHOR) == 1, 'anchor count %d' % raw.count(ANCHOR)

ENTRY = b"""### 2026-10-22a - round 31 (THE LOGREP RUN ANALYSIS): the 984/985/986 replays parse CLEAN (zero ReceiveProperties errors at full verbosity); the pawn's COMPONENT FRAME ORDER live-logged (Alignment 2 / [RepHeldItem-owner] / AoCAbility 4 / AoCStats 11 / OwnerInfo 31); THE 985 REINTERPRETED = ClientReceiveStoragePayload(TargetStorage, NewStorageData) PARAMS -> the three deltas are RPC-CALL RECORDS and handles 85/107/108 = FUNCTION EXPORTS; the heal block = CLIENT-LOCAL (the grant state - we never write it); the 0x0EF0 family relabeled Quick Wit

- THE INSTRUMENTED RUN (the user's ini route - LogRep added to the LauncherConfig
  LogEvents; the CVar Net.LogSkippedRepNotifies NOT yet set): 251 LogRep lines, ALL
  "AddPropertyCmd: Falling back to default type for property [...]" at VeryVerbose =
  the LAYOUT BUILDER self-logging its construction order. ZERO
  ReceiveProperties_BackwardsCompatible lines = THE 984/985/986 REPLAYS PRODUCE NO
  ERRORS AT ALL (no "Property not found", no "didn't read proper number of bits") -
  the replays are wire-clean.
- THE PAWN'S COMPONENT FRAMES (the frame-975 build, in order): AlignmentComponent
  (InheritedAlignments, Alignments = 2 own-net) -> [the component owning a
  RepHeldItemAppearance net struct - the PlayerInfo struct's HeldItems family] ->
  **AoCAbilityComponent (KnownAbilities, Cooldowns, ReplicatedActiveAbilities,
  ReplicatedRecordsToLoad = 4, the live order = the SDK declaration order)** ->
  AoCStatsComponent (11 own-net: the 4 StatRepInt32 + 4 StatRepFloatArray arrays +
  bRemovePVPOptInProtection + CurrentEffects + CrowdControlState) -> OwnerInfoComponent
  (31 own-net, ResourceContainers at #13) -> then the function-struct region
  (Character:ServerMovePacked, BaseCharacter:ReliableClientMoveResponsePacked ...).
  The base IntrepidRepKeyComponent = 0 own-net. The class-chain own-net = 36.
  (CAVEAT: AddPropertyCmd logs only the fallback-typed props; components whose net
  props are all bools/enums - the storage components' ItemLocationType - are INVISIBLE
  in the log but present in the table.)
- THE 985 REINTERPRETED (the semantic close): UItemStorageComponent.StorageData
  (FItemStorageData @0x128) is NOT net-flagged in the live dump - so the 985's window
  [FIntrepidNetworkGUID = the ResourceStorage (10341556, 0, 60, 1860730596), 1-bit
  shifted per-u32][an all-zero-ish FItemStorageData: MaximumWeight/MaximumItems ~0,
  zero-vectors, empty Storage array, zero dimensions] can only be
  **ClientReceiveStoragePayload(TargetStorage, NewStorageData) PARAMETERS** - the
  genuine's storage-payload push to the pawn's ResourceStorage. => the 984/985/986
  are RPC-CALL RECORDS in the delta stream (the demo-style function exports), and
  handles 85/107/108 = FUNCTION-EXPORT indices, NOT property handles. THE 984 =
  [85][33 bits] (a small-params client RPC), THE 986 = [107][633] + 834 more bits
  (more records in the same bunch). This also explains the clean parse: RPC records
  do not route through the property-not-found path.
- THE HEAL BLOCK NAMED: the heal press (self-targeted AND targetless) sends NOTHING -
  the block is CLIENT-LOCAL: CanUseAbility fails because the ability's GRANT state is
  absent (we never write KnownAbilities/ReplicatedRecordsToLoad; the captured 984/986
  payloads do not carry the grants either). Quick Wit + sprint/dodge = granted
  families (the locomotion set) and DO send - which is why the r29e capture saw only
  those.
- THE TRIGGER LABEL FIXED (build + GameServer tests green): 0x0EF0111DF10F73BC =
  "Quick Wit" (the r29e "the heal" label corrected in GameServer.cs's detector);
  the heal = a different guid whose grant we must write.
- NEXT: (a) the run with net.LogSkippedRepNotifies=1 ADDED (the ini's [SystemSettings]
  or the UE4SS console) - the skip log NAMES every property our replays touch, pinning
  the ability-component frame start for the grant write; (b) the function-export-order
  dig: enumerate the pawn chain's client RPCs (the SDK function lists) to map handles
  85/107/108 to function names - the 984/986 become the exact reply-RPC templates;
  (c) the GRANT WRITE (KnownAbilities + ReplicatedRecordsToLoad with the heal's guid,
  the property handle = 36 + 2 + [RepHeldItem-owner count] + 1..4 - the CVar run pins
  the frame start); (d) the reply emitter for Quick Wit/sprint (the GCD/cooldown reply
  in the now-templated RPC record form).

"""

i = raw.index(ANCHOR)
out = raw[:i] + ENTRY + raw[i:]
tmp = P + '.tmp31'
open(tmp, 'wb').write(out)
os.replace(tmp, P)
chk = open(P, 'rb').read()
assert b'2026-10-22a - round 31' in chk
assert chk.count(b'\xef\xbf\xbd') == raw.count(b'\xef\xbf\xbd'), 'U+FFFD count changed!'
print('inserted OK; size %d -> %d' % (len(raw), len(chk)))
