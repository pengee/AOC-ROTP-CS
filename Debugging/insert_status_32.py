# r32 STATUS insert: the 2026-10-22b entry before "## End-to-end state"
import os

P = r'D:\DEV\AOC\AOC-ROTP-CS\docs\STATUS.md'
raw = open(P, 'rb').read()

ANCHOR = b'## End-to-end state'
assert raw.count(ANCHOR) == 1, 'anchor count %d' % raw.count(ANCHOR)

ENTRY = b"""### 2026-10-22b - round 32 (THE SMOKING GUN CAUGHT LIVE + THE SPELL MYSTERY SOLVED): the client's own log proves the 985's storage payload DROPS on a NULL TargetStorage (guid 10341556 "Serialized Object NULL" -> "TargetStorage does not exist" in APlayerCharacter::ClientReceiveStoragePayload_Implementation); THE REAL BAR SPELL = Quick Wit (a BARD ability - the r29e "heal" and the round-31 "Quick Wit" guid labels were BOTH WRONG: 0x0EF0 = SPRINT, 0x2EF0 = dodge, 0x10E36381 = the ability END calls); Quick Wit is blocked CLIENT-LOCAL by the missing resource system (Stat_Stamina also absent on our pawn) - free abilities send, resource-cost abilities do not

- THE USER'S CLARIFICATIONS (both labels now correct in GameServer.cs): 0x0EF0111DF10F73BC
  = THE SPRINT, 0x2EF0121DF10F73BC = the dodge, the 250-bit 0x10E36381F10F73BC family =
  the ability END calls; the real bar spell = "Quick Wit" and ITS GUID IS UNKNOWN (its
  press never reaches the wire). The 807-bit ch4 seq=271 bunch = a SKILL-POINT
  application (the skill-tree RPC - the flow that grants abilities).
- THE LIVE SMOKING GUN (the 2026-10-22 19:16 run, LogRep ini on; the CVar
  net.LogSkippedRepNotifies was NOT loaded - the client's Saved dir =
  %LocalAppData%/AOC/Saved; the [ConsoleVariables] section was not applied per the
  LogConfig lines; the proven alternative = the -ExecCmds CLI route from r8):
  frame 703, three consecutive lines -
  LogNetPackageMap "InternalLoadObject failed and we should ignore (2). Object: None |
  NetworkGUID: ...", LogNetPackageMap "UPackageMapClient::SerializeObject Serialized
  Object NULL as <ObjectId: 10341556 |...>", LogAoC_Inventory Warning "TargetStorage
  does not exist on client yet! Replication race condition!!!" in
  APlayerCharacter::ClientReceiveStoragePayload_Implementation. THE 985's PAYLOAD
  ARRIVES, ITS TargetStorage GUID RESOLVES TO NULL, THE PAYLOAD DROPS. (This also
  PROVES the r31 identification: the failing function IS
  ClientReceiveStoragePayload on the pawn.)
- THE BLOCK CHAIN (Quick Wit): the pawn's resource storage never populated (the 985
  dropped) + the stat table empty (frame 691 LogAoC_Stats: "GetStatValueByName
  (Stat_Stamina): Stat Name does not exist for actor: PlayerPawn_C_...") -> the
  resource-cost ability fails CanUseAbility client-side -> NO RPC. The free abilities
  (sprint/dodge) pass -> they send. THE FIX = make the resource storage resolve and
  land.
- THE PAWN'S NATIVE STORAGE SET (SDK APlayerCharacter): BackpackContainer/
  EquipmentContainer/QuestContainer (UItemStorageComponent*) + RewardContainer
  (URewardStorageComponent*) at 0x1518-0x1530 - NATIVE InstancedReference members, so
  the instances exist on our PlayerPawn_C; they RESOLVED live because the W1/W2/W3
  windows each carry their OWN export sections (the r28b proof: "each window's export
  section resolved its storage component live"). THE RESOURCESTORAGECOMPONENT =
  NOT a native member anywhere on APlayerCharacter/ABaseCharacter - the genuine
  creates it DYNAMICALLY, and our replay's fragA registration for 10341556 has no
  constructible path (the lazy creation = "InternalLoadObject failed").
- THE QUICK WIT GUID HUNT (still open, now secondary): NOT in any captured bin (the
  F10F73BC family = zero hits across all ch3/ch19 extracts AND the full 7.77MB
  genuine fixture - consistent with r29f: the genuine never triggered in-window).
  The design data = GameFiles/Game/AOC/Plugins/DesignDataPlugin/Generated/Client/
  CacheDB.dbc (144MB): the format = magic "IDB" + 01, a section-descriptor header,
  a middle of record blobs ([u32 len][name][u32 size][the record's script/data] -
  the Bard_QuickWit record found at 0x7B3A407: len=14 "Bard_QuickWit" + its
  expression data "const upgraded = GetSkillPurchase..."), and a length-prefixed
  NAME TABLE at the file tail. The ability = A BARD ABILITY (the anims/FX/icons:
  ABLT_Bard_QuickWit_Harm/Help, CM_M_ABLT_QuickWit_Montage,
  NS_Bard_QW_Ally_Buff...). The record GUIDS are NOT stored in the dbc in any
  plain encoding (LE/BE/decimal/hex all zero hits for the known guids) - the
  FDesignDataRecord {int64 Guid, FString Name, int64 Parent, FString RecordFilename}
  ids are tool-assigned and presumably stored/indexed elsewhere or derived; the
  reader = the DesignDataPlugin C++ (the "CacheDesignDataProvider" from
  DesignDataSystem.ini). THE LIVE ROUTE (once needed): dump the client's loaded
  design-data cache (the name->guid table) via an x64dbg instrument.
- THE FIX PLAN (V1, next round's build): (1) extract the W1/W2/W3 windows' captured
  export entries (the storage-binding form that resolved live); (2) emit an
  equivalent export for the 985's captured ResourceStorage guid - or extend the
  ch4 open's BuildPawnExportEntries with a constructible entry (the class + the
  pawn outer) so the lazy creation builds a real ResourceStorageComponent on our
  pawn; (3) alternatively/additionally remap the 985's TargetStorage to one of OUR
  resolved native containers (the shifted-per-u32 guid form needs its own remapper).
  Gate AOC_SEND_RESOURCE_STORAGE_BIND, default ON, tests for the export form and
  the shifted-guid remap.

"""

i = raw.index(ANCHOR)
out = raw[:i] + ENTRY + raw[i:]
tmp = P + '.tmp32'
open(tmp, 'wb').write(out)
os.replace(tmp, P)
chk = open(P, 'rb').read()
assert b'2026-10-22b - round 32' in chk
assert chk.count(b'\xef\xbf\xbd') == raw.count(b'\xef\xbf\xbd'), 'U+FFFD count changed!'
print('inserted OK; size %d -> %d' % (len(raw), len(chk)))
