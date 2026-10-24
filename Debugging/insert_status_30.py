# r30 STATUS insert: the 2026-10-21k entry before "## End-to-end state" (byte-level, ASCII-only)
import os, sys

P = r'D:\DEV\AOC\AOC-ROTP-CS\docs\STATUS.md'
raw = open(P, 'rb').read()

ANCHOR = b'## End-to-end state'
assert raw.count(ANCHOR) == 1, 'anchor count %d' % raw.count(ANCHOR)

ENTRY = b"""### 2026-10-21k - round 30 (THE READER SELF-IDENTIFIED + THE LOG LEVER): sub_44E55B0 = ReceiveProperties_BackwardsCompatible_r (the client's own log strings) - the handles are NetFieldExportHandle indices into the class's NetFieldExports table; the r29g SerInt(128) reading was the degenerate single-chunk case (handles = the packed/SIP form); and the client CARRIES compiled-in per-record logging (LogRep + the Net.LogSkippedRepNotifies CVar) that NAMES every property - the 85/107/108 identity + the 984/985/986 replay fate are one instrumented run away

- THE FUNCTION (IDA, string-confirmed): sub_44E55B0 = UActorChannel::ReceiveProperties_
  BackwardsCompatible_r. Its log strings name the whole architecture: the bounds check
  = "NetFieldExportHandle > NetFieldExportGroup->NetFieldExports.Num()"; the entries
  (40B stride) = Checksum (u32 @+20) + Name (@+24), with a per-record processed flag
  @+35; the failure modes = "Checksum == 0", "Property not found", "ArrayNum out of
  valid range", "Array index out of bounds", "Array/Property didn't read proper number
  of bits" - each logging Owner, Name, NetFieldExportHandle, Checksum, BitsLeft.
- THE RECORD GRAMMAR (corrects r29g): [packed handle (1-based; 0 = END)][packed sublen]
  [sublen-bit window]. The handle/len reads = the reader vtable slot-51 packed read
  (our ReadSip family), so the r29g "SerializeInt(Max=128) 7-bit" reading = the
  degenerate single-chunk case (a handle < 128 looks identical in both). The block
  headers are VARIABLE-length (the 984's is one bit longer than the 985's; the sweep
  found hdr 17-20 x {SIP, SerInt} combos that all consume exactly).
- THE WINDOW FORMS (per cmd type): CONTAINER (array) = [packed ArrayNum <= 0xFFFF]
  [loop: packed index (1-based, 0 = END, index < ArrayNum) -> recursive element read]
  with an 8-bit trailing-zero close when exactly 8 bits remain; LEAF = the FField's own
  Serialize (FField vtable slot 25) consuming the window EXACTLY, then the
  PropertiesAreIdentical-style compare (sub_44E6B90, type-keyed: case 4 = float,
  7 = qword, 0xA/B/D/10/11/12 = 3x double vectors, 0x19 = struct-with-children)
  decides the RepNotify.
- THE THREE DELTAS RE-WALKED: 984 = [85][33]; 985 = [108][5109]; 986 = [107][633] +
  834 more bits past rec0. BOTH the 985/986 windows are LEAF writes (a container read
  of either head decodes an insane ArrayNum -> the error path, so the genuine cannot
  have sent container form here).
- THE 985 WINDOW HEAD DECODED: [FIntrepidNetworkGUID = (10341556, 0, 60, 1860730596)
  in the 1-BIT-SHIFTED per-u32 form ((v<<1)|f, the flag set only on the ObjectId low
  word)] = THE RESOURCESTORAGE COMPONENT's guid - then mostly zeros (runs of 480 and
  4,335 bits) with small shifted values at +128 (=1), +192 (=48), +672 (=192),
  +4992/+5024/+5056. This RETIRES the r29g handle hypothesis: the window is NOT a
  TArray<FDesignDataObjectId> (no design guids anywhere; the head is a session guid
  family) and NOT the container form. The 986 window also fits neither the container
  form nor the shipped item-5 FastArray header (no 64-bit zero run exists in it).
- THE PAWN CHAIN (the live jsonl dump): PlayerPawn_C -> PlayerCharacter
  (GameSystemsPlugin) -> BaseCharacter -> Character -> Pawn -> Actor - our placeholder
  pawn INHERITS THE FULL AoC CHARACTER HIERARCHY, so the class-chain part of the export
  table is the same for our pawn and the genuine's. The per-class jsonl lists are
  ACCUMULATED (PlayerCharacter's 508 = the full set); the class chain's own CPF_Net
  count = 36, so handles 85/107/108 live in the sub-object/component frames region
  (the same structure as the PC's 927-entry gap). SDK structs pulled for the reply:
  FDesignDataObjectId = {i64 Guid, i64 TypeId, FName Name}; FCooldownInst =
  FFastArraySerializerItem + {i64 AbilityGuid, bool bCooldownTriggered, f32
  InitialCooldown, double CooldownSynchronizedStartTime/EndTime, i32 Charges, 2
  RepSkip fields}; FReplicatedAbilityInfo = FFastArraySerializerItem + {i64
  AbilityGuid, i64 ServerInstanceId, TArray<UPrimitiveComponent*> Targets,
  TArray<FVector> TargetLocations, bool bPvPForceFlag, FProgressedAbilityRuntimeInfo_
  Replicated, bool bBranchPredictedOnAutonomous, FName MontageGroup, UAnimMontage*
  Montage, f32 PlayRate, f32 MontagePosition, bool bMayJumpToPosition, i32
  AnimationCounter, u16 MeshYaw, TWeakObjectPtr<AActor> Instigator}.
- THE LOG LEVER (the round's deliverable): the ENTIRE receive path (193 log sites -
  sub_3F2DC60's entry logs, sub_3F2F820's dispatcher, sub_3F33E80 ReceivedRPC, every
  BackwardsCompatible_r branch) carries compiled-in logging gated by the LogRep
  category: byte RVA 0xD838438 (init default = 5 = Verbose, compiled cap = 7 = All -
  the messages ALL survive in the shipping build; the runtime byte sits below 3 in our
  runs, so every failure so far was SILENT). The second gate for the applied-property
  log = the console variable Net.LogSkippedRepNotifies (dword RVA 0xD85F3F4; "Log when
  the networking code skips calling a repnotify clientside due to the property value
  not changing."). ENABLING FOR ONE RUN: (a) UE4SS console: "Log LogRep Log" +
  "Net.LogSkippedRepNotifies 1"; (b) the ini route (the install's Saved/Config/
  WindowsEngine.ini): [Core.Log] LogRep=Log + [SystemSettings]
  net.LogSkippedRepNotifies=1; (c) the x64dbg route: byte base+0xD838438 = 4 and dword
  base+0xD85F3F4 = 1 (read the byte first - the packed-binary law; expect 0..7).
  THE PAYOFF: the client NAMES every failed record (Owner, Name, Handle, Checksum,
  BitsLeft) and every skipped RepNotify (the property name) - the 85/107/108 identity,
  whether the 984/985/986 replays land or fail (and why), and the pawn export table
  itself, all in one AOC.log.
- NEXT: the instrumented run (LogRep on) -> read the named handles from AOC.log ->
  the reply emitter's records against the now-named properties (the Cooldowns/
  ActiveAbilities writes for the GCD sweep + the cast animation).

"""

i = raw.index(ANCHOR)
out = raw[:i] + ENTRY + raw[i:]
tmp = P + '.tmp30'
open(tmp, 'wb').write(out)
os.replace(tmp, P)
# verify
chk = open(P, 'rb').read()
assert b'2026-10-21k - round 30' in chk
assert chk.count(b'\xef\xbf\xbd') == raw.count(b'\xef\xbf\xbd'), 'U+FFFD count changed!'
print('inserted OK; size %d -> %d' % (len(raw), len(chk)))
