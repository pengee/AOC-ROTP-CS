# THE FUNCTION-TABLE DIG (r37b-r38 bank, 2026-10-24) — the reply-emitter enablement

THE GOAL: enumerate the pawn's NetFieldExport FUNCTION table (the handles 0-1xx) in
declaration order, calibrated by two client-named anchors:
  handle  59 = ABaseCharacter.ClientRecieveLocationAndRotationCorrection
  handle 108 = UItemStorageComponent.ClientReceiveStoragePayload
so the reply emitter can call ProxyMulticastHitConfirmation / ClientEndAbility etc. by
handle, and the stat-write can avoid the RPC block type entirely.

## THE DATA SOURCES (all located, all mechanical)

1. THE UFunctionParams ARRAYS (the declaration order source - the generated arrays are
   per-class, contiguous, in declaration order):
   - Region ~0xd362500..0xd364000+ (extend as needed): 48-BYTE units. TWO visible
     layouts (both carry the name ptr + flags):
       L1 (seen around 0xd362500-0xd362830): {8 zero, namePtr@+0x08, 8 zero, 4 zero,
           flags@+0x1C (0x45 = Net), 01 04 02 ...@+0x20}
       L2 (seen around 0xd362830+ and the anchor @0xd362e48): {typeDesc, execPtr,
           0, namePtr@+0x18, outerNamePtr@+0x20, numParms u16 @+0x28, ? u16,
           flags u32 @+0x2C}
   - THE ANCHOR BLOCK: 0xd362e48 (L2): name=0xb734700, numParms=2, flags=0x45.
   - Class runs are back-to-back; the string-page of the name ptr identifies the class
     (0xb734xxx = ABaseCharacter's names; 0xb72exxx/0xb72cxxx/0xb73bxxx = others).
2. THE STRING PAGES: 0xb72c000-0xb740000 (approx 56KB) - the referenced names cluster
   there; dump + parse C strings offline for the name<->address map.
3. THE FUNC-LINK TABLES (secondary): per-class {NativeFunc,NamePtr} @0xb73d6f0-ish and
   accumulated {NamePtr,NativeFunc} @0xb742960-ish (16B entries; the exec thunks are
   ALPHABETICALLY laid out - NOT declaration order; use only as cross-checks).
4. THE ABILITY COMPONENT'S TABLE @0xb682c60 (alphabetized): OnRep_RecordsToLoad,
   OnTargetLocationUpdated, ProxyMulticastHitConfirmation, [0xb67e2b8 unresolved],
   RequestHitVerification_Server, [0xb67e5b8 unresolved],
   ServerNotifyHeldAbilityCancelled, ServerNotifyLocationTargeted,
   ServerNotifyLocationUpdated, ServerRequestBranchVerification, ServerTriggerAbility,
   SetRootMotionEnabled.

## THE NEXT-SESSION RECIPE (mechanical)

1. Dump 0xd362000-0xd365000 (params region, ~12KB = 3-4 get_bytes calls of 4KB).
2. Parse offline: the 48B units -> (namePtr, flags); filter flags & 0x40 (Net).
3. Dump the needed string pages (only those referenced by the parsed name ptrs).
4. Build the class runs (grouped by string page); identify ABaseCharacter's run (the
   anchor 0xb734700) + the components' runs (find the ability component's: its names
   include ServerTriggerAbility; the storage's: ClientReceiveStoragePayload).
5. THE EXPORT-ORDER MODEL: [the chain's RPCs in declaration order: AActor..BP]
   + [the sub-object components' RPCs in component order]. Count the client-bound
   RPCs (Client*/Multicast* by name) before the anchor -> k -> base = 59 - k.
   VERIFY: the same base must make ClientReceiveStoragePayload's cumulative position
   = 108. Then read off the reply handles.
6. BUILD: the reply emitter on the [986-header][packed handle][packed len][params]
   form (the PROVEN RPC-record shape - the r36b law: this form CALLS the function).
   FIRST TARGET: the sprint/dodge press -> ProxyMulticastHitConfirmation (the
   NetMulticast hit confirm) + the cooldown/active-ability records.
7. THE STAT WRITE: do NOT use the 986 header (it = the RPC type!). Use a genuine
   property-record block header from the ch114 seq-0 delta templates
   (Debugging/output/ch114_delta_*.bin) + the property-handle range (the same
   enumeration, the property side).

## THE COLLECTED RAW (from this round's dumps)

- 0xd362500 run names: 0xb73bf80, 0xb73c2b8, 0xb73c688, 0xb73c960, 0xb73cd70,
  0xb73e760, 0xb73e7d8, 0xb73f898, 0xb73f990, 0xb73fac8, 0xb73fbb8, 0xb72cb10,
  0xb72ca08, 0xb72cbe0, 0xb72ccd08?? , 0xb72cf38, 0xb72ce10, 0xb72d090, 0xb72d2d1??
  (some parsing noise; re-parse from a fresh dump)
- 0xd362830 run names: 0xb72e228, 0xb72e320, 0xb72e430, 0xb72e488, 0xb72e568,
  0xb72e5b8, 0xb72e6a0, 0xb72e738, 0xb72e7a8, 0xb72e848, 0xb72e870, 0xb72e968,
  0xb72e9a8 (then a class boundary -> 0xd362a50-ish switches shape)
- the anchor region names: 0xb7343c0, 0xb734700 (ANCHOR), 0xb7349b0, 0xb7346c0,
  0xb734990, 0xb733548, 0xb7335b8, 0xb734048, 0xb7343c0...
- THE 984 hint: handle 85 = a small-params (33-bit) client RPC on the pawn - a third
  calibration anchor once named (a 250-bit-class RPC; candidates: the small Client*
  setters in the pawn chain).

## THE LAWS (do not relearn)

- The 986's 18-bit header = the RPC-CALL block type: [handle][len][params] CALLS the
  function; mismatched params = "Mismatch read" -> "Invalid replicated field 0" -> FATAL.
- The export handles are 1-BASED (handle 0 = END in the record stream).
- Each fatal [986-hdr][handle=N] attempt NAMES function #N in the client log
  (LogRep error path works via the ini) - the fallback calibration loop.
- NEVER replay captured bunch content with invented headers; a window final without
  its pInit/conts = FATAL.


## R38B ADDITIONS (2026-10-24c, the second enumeration pass)

- THE 0xb733e00 REGION = THE Z_ConstructUFunction DATA ZONE with INLINE STRINGS: the
  construct metadata interleaves BOTH ASCII names ("GroupMembers",
  "ServerGetGroupMembers", "bIsChanneling", "HateEntries",
  "OnChannelBegin__DelegateSignature", "ClientDumpHateMap", "Hate", "bMostHated",
  "ClientReceiveHateTowardsTarget", "ServerInteractWithInteractableComponent",
  "ServerInteractWithItem", "ServerInterruptChannel", "OnTargetDeath__DelegateSignature",
  "OnAttachToActor__DelegateSignature") AND UTF-16 names (the SAME list in UTF-16LE
  elsewhere in the region - e.g. "ClientRecieveLocationAndRotationCorrection" itself
  appears as UTF-16 at ~0xb734d90-ish within this window!). IMPLICATION: the names are
  readable DIRECTLY from this region (no pointer chasing) - dump it broadly + parse
  BOTH encodings offline. NOTE: the ABaseCharacter function-name region ALSO contains
  plain-ASCII pointers (0xb7343c0 etc. as seen in the params array) - the region mixes
  the plain name pool + the construct strings.
- THE PARAMS ARRAY (0xd362000-0xd362830 observed): a class run with layout L2
  ({typeDesc=0x05a45450, exec, 0, name@+0x18, outer@+0x20, numParms@+0x28, flags@+0x2C})
  whose names = 0xb73xxxxx pointers (the SAME page as the anchor's neighbors) - this
  run sits IMMEDIATELY BEFORE the anchor's neighborhood: the names 0xb733f18, 0xb733f30,
  0xb734048, 0xb734080, 0xb734120, 0xb734208, 0xb7341f0? ... ascending toward the
  anchor (0xb734700) - STRONG HINT: this run = ABaseCharacter's params array, and the
  anchor sits ~13 entries into it (the names ascend from 0xb733f18 to 0xb734700 within
  the run). THE REMAINING WORK = parse this run fully + count the client RPCs before
  the anchor + the chain-classes before ABaseCharacter (AActor/APawn/ACharacter client
  RPCs from the engine source order).
- THE CHUNK @0xd362500 run names (L1): 0xb73bf80, 0xb73c2b8, 0xb73c688, 0xb73c960,
  0xb73cd70, 0xb73e760, 0xb73e7d8, 0xb73f898, 0xb73f990, 0xb73fac8, 0xb73fbb8 - a
  DIFFERENT class (0xb73b-0xb73f page) - likely the NEXT class after ABaseCharacter in
  the generated-code file order (not necessarily the inheritance order!).
- EFFICIENCY NOTE: the IDA get_bytes ceiling observed ~2-4KB per call; the region
  0xd362000-0xd363400 + the string zone 0xb733e00-0xb735000 = ~10-12KB total for the
  ABaseCharacter story. Script the pulls back-to-back in a fresh session.


## R38C ADDITIONS (2026-10-24d, the third pass - the run into the anchor FULLY captured)

- THE PARAMS RUN INTO THE ANCHOR (the L2 run, 48B units {typeDesc, exec, 0, name@+0x18,
  outer@+0x20, numParms@+0x28, flags@+0x2C}) - the name-pointer sequence in ORDER from
  ~0xd362a50 to the anchor at 0xd362e48:
    0xb72fe78 (numParms=6), 0xb734240 (numParms=0), 0xb7344d0 (2), 0xb734650 (1),
    0xb7346d0 (0), 0xb734a88 (4), 0xb734d98 (3), 0xb734f90 (1), 0xb735280 (2),
    0xb7352d0 (1), 0xb735348 (0), 0xb73535b8?? (0), 0xb734048 (3),
    0xb7343c0 (4), 0xb734700 = THE ANCHOR (2, flags 0x45), 0xb7349b0 (1)...
  NOTE: the name pointers do NOT ascend monotonically (0xb735xxx wraps back to
  0xb734048) - the pool order != the run order; ONLY the run order (the array order)
  = the declaration order.
- THE STRING ZONE 0xb733f00-0xb734d00 confirmed as the name pool + the construct
  strings MIXED (ASCII pool pointers like 0xb7343c0 land inside zones that ALSO carry
  inline ASCII strings like "ServerInterruptChannel", "ClientRecieveHateTowardsTarget",
  "ClientReceiveHateTowardsTarget", "ClientDumpHateMap", UTF-16 "ServerInteractWith*",
  UTF-16 "ClientRecieveLocationAndRotationCorrection" etc.). RESOLUTION: use get_string
  on the SPECIFIC name pointers listed above (10-12 calls, all addresses now known).
- THE CALIBRATION COUNT (next session, ~30 min): resolve the 15 names above; count the
  Client*/Multicast* among them BEFORE the anchor (k) + the same for the earlier part
  of the run (before 0xd362a50, partially captured: the 0xb72c/0xb72e/0xb7264 pages =
  the earlier classes' runs - likely ACharacter/APawn/AActor equivalents in
  generated-file order); base = 59 - k; VERIFY: ClientReceiveStoragePayload = 108 via
  the UItemStorageComponent run (its anchor block = findable by the name string
  "ClientReceiveStoragePayload" = the SAME find_bytes route).
- CAUTION: the generated-file order of the class runs may be MODULE/class-registration
  order, NOT inheritance order - the export table likely follows the CLASS HIERARCHY
  (the r31 model: the class chain then the components). Cross-check: the anchor's
  run must be ABaseCharacter's; the runs before it = ACharacter/APawn/AActor's or
  unrelated GameSystemsPlugin classes (e.g. the HateMap-family names suggest a
  CombatInfo-ish class!). DO NOT assume - resolve the names first.


## R39 - THE CALIBRATION DERIVED (2026-10-24e): BASE = 55, THE FIRST SIX HANDLES NAMED

- THE ABaseCharacter CLIENT-RPC LIST in DECLARATION order (the SDK body, order
  cross-checked against the params run's numParms: DumpHateMap=3p,
  ReceiveHateToward=4p, LocationAndRotationCorrection=2p, LocationCorrection=1p -
  ALL MATCH):
    55 = Client_CheckForTeleportComplete()
    56 = Client_OnTeleportComplete()
    57 = ClientDumpHateMap(ABaseCharacter*, TArray<FHateEntry>)
    58 = ClientReceiveHateTowardTarget(ABaseCharacter* Source, ABaseCharacter* Target, float Hate, bool bMostHated)
    59 = ClientRecieveLocationAndRotationCorrection(FVector_NetQuantize, FRotator)  <- THE ANCHOR, CLIENT-VERIFIED
    60 = ClientRecieveLocationCorrection(FVector_NetQuantize)
- THE DERIVATION: AActor/APawn/ACharacter contribute ZERO client RPCs (the Engine SDK
  grep = 0); the anchor = the 5th client RPC of the chain -> base = 59 - 4 = 55.
- ANCHOR-1 CHECK: PASSED (the anchor's position 5 + base 55 = 59 exact).
- ANCHOR-2 CHECK (PENDING, the next step): handle 108 = ClientReceiveStoragePayload -
  the function is declared on BOTH APlayerCharacter AND UItemStorageComponent (the
  SDK has it in both bodies). APlayerCharacter's client-RPC declaration list (the
  sorted-name membership, ~19 unique) runs from 61 onward in DECLARATION order
  (unknown - the SDK is alphabetized; get it the same way: find
  "ClientCancelPropPlacement"'s params block -> walk APlayerCharacter's run).
  THEN the components' runs (AoCAbilityComponent's ProxyMulticastHitConfirmation
  family etc.) complete the map to 108+.
- THE 984 HINT: handle 85 + a 33-bit window = a ~4-byte-param function - once
  APlayerCharacter's run is walked, 85 names itself (a third calibration point).
- THE REPLY-EMITTER TARGETS once the map completes: the ability component's
  ProxyMulticastHitConfirmation / MulticastHitConfirmation( Reliable ) /
  ClientEndAbility / ShowServerHitVerification_Client handles.


## R39b (2026-10-24f): THE TWO-ARRAY TRAP DISCOVERED (before it cost a build)

- THE 0xd375000 RUN = UOwnerInfoComponent's ALPHABETIZED LOOKUP ARRAY: the first
  sub-run = OnRep_FreeholdResourceWarehouse, OnRep_HousingLayouts,
  OnRep_IgnoredCharacterNames, OnRep_IgnoredGuildNames, OnRep_MayorNode,
  OnRep_NodeCrateWarehouse, OnRep_NodeItemContainers, OnRep_NodeNotification,
  OnRep_NodeResourceWarehouse, OnRep_NodeStabledVehicleStorageCache,
  OnRep_NodeToPlayerReputation, OnRep_NpcAIDebugData, OnRep_PlayerKnownRecipes,
  OnRep_ResourceContainers, OnRep_SurveyingBuffs, OnRep_WarehouseCrateTabsByIds -
  EXACTLY the r31 OwnerInfoComponent own-net prop set (an INDEPENDENT CONFIRMATION of
  the r31 property map!) but in ALPHABETICAL order (F<H<I<I<M<N...N<P<R<S<W).
  The second sub-run (exec 0x05df0700) = the component's regular functions,
  alphabetical: AddCurrency(9p!), AddGold, AddHousingLayout, AddSurveyingBuff,
  AdjustCameraBoom, AttunePlayerToIndex, AttunePlayerToLocation, BeginSniperModeBP,
  BroadcastPlayLevelUpEffects, CanAccountBeCitizenOfNode, CanBeCitizenOfNode,
  CanPlayerJoinSiegeTeam, CanRefundSkillTree, CanSprint, CheckAddGrantedAbilities,
  CheckInteractObjectives, ClientExecuteDropBP, ClientNotifyHomeAttune,
  ClientNotifyPoiDiscovery, ClientNotifySportFishingEnd, ClientNotifyWarEnd, ...
- **THE LAW: EACH CLASS HAS TWO PARAM ARRAYS** - (1) the DECLARATION-ordered params
  array (the ABaseCharacter one at 0xd362xxx: neighbors NOT alphabetical - SharedRep
  Movement before the delegate before the Client* cluster) and (2) the ALPHABETIZED
  native-function-lookup array (0xd375xxx). The export-table order needs (1).
  DISAMBIGUATION: check whether the neighbors sort alphabetically - if yes, WRONG
  ARRAY; use the OTHER xref of the name.
- COROLLARY: the alphabetized array IS USEFUL as a complete MEMBERSHIP + signature
  list per class (names + numParms + flags in one dump) - use it to enumerate WHAT
  client RPCs exist, then find their order via the declaration array.
- APlayerCharacter's client-RPC MEMBERSHIP grows beyond the earlier 19: the lookup
  run also shows ClientNotifyHomeAttune, ClientNotifySportFishingEnd (missed by the
  earlier SDK grep) - the full C-cluster: CancelPropPlacement, ExecuteDropBP,
  NotifyHomeAttune, NotifyPoiDiscovery, NotifySportFishingEnd, NotifyWarEnd,
  OpenGuildWarPanel, OpenImageWindow, OpenSummonCaravanPanel, ReceiveActiveWars,
  ReceiveIndividualWarStats, ReceiveOrgWarStats, ReceiveStoragePayload,
  ReceiveWarHistory, ReportWarehouseError, SetLastDeathLocation, SetLocation,
  SetStanceActive, StartPropPlacement, StopRootMotion + ProxyMulticastPlayLevelUp
  Effects (~21).
- NEXT: APlayerCharacter's DECLARATION array = the OTHER xref of e.g.
  ClientNotifyHomeAttune's name string; walk it; the client-RPC order 61+..
  (the anchor-2 disambiguation: whether 108 = APlayerCharacter's or UItemStorage
  Component's ClientReceiveStoragePayload resolves from whether APlayerCharacter's
  client RPCs reach 108 within the chain).


## R39c (2026-10-24g): THE BASE UNCERTAINTY - 55 vs 57 (DO NOT BUILD ON BASE=55 YET)

- THE POST-ANCHOR WALK (0xd362e80+, ~2.5KB) resolved: ClientRecieveLocationCorrection,
  CopyCombatContribution, CreateMountPreview, DestroyClientOnlyComponents,
  DisableSprint, DisableWaterPostProcessEffects, DoesCurveExist,
  EnableWaterPostProcessEffects, FaceRotationWithoutMovingCamera,
  FastSharedMulticastRPC, GetActiveTarget, GetBaseMovementModifierClamp,
  GetBaseSpeedClamp, (DisableTickForComponentOnServer) - ASCENDING ALPHABETICAL.
  The anchor cluster (ClientDumpHateMap < ClientReceiveHateTowardTarget <
  ClientRecieveLocationAndRotationCorrection < ClientRecieveLocationCorrection) is
  ALSO alphabetical-compatible. The pre-anchor sub-run (SharedRepMovement.. OnBase..
  delegate .. CrossServerTeleport-ish, ascending pool addresses, wrap at 0xb7353b8
  -> 0xb734048) = a DIFFERENT structure (the previous class's data or the
  declaration-ordered array tail).
- THE CONSEQUENCE: the r39 numParms cross-checks verified IDENTITY (which function
  each block is), NOT ORDER. The SDK function list was ALPHABETIZED (Dumper-7) and
  happens to be alphabetical-compatible with the anchor cluster - so "the SDK
  declaration order" was never actually established.
- THE TWO CANDIDATE BASES (both satisfy anchor-1=59!):
  * base 55: intra-class order = DECLARATION (teleports Client_CheckForTeleport-
    Complete/Client_OnTeleportComplete FIRST, anchor 5th)
  * base 57: intra-class order = ALPHABETICAL ('_' sorts after letters: teleports
    AFTER the Client[A-Z] cluster, anchor 3rd: Dump=57, ReceiveHate=58, ANCHOR=59,
    LocationCorrection=60, then Client_Check=61?, Client_On=62?)
  The UE replay NetFieldExportGroup builds from the class function table (which UE
  keeps alphabetized for binary search) -> alphabetical (base 57) is the LIKELIER
  truth, but it is NOT pinned.
- THE DECISIVE INSTRUMENTS (pick one):
  1. LIVE CALIBRATION (fastest): the [986-hdr][handle=N][~33-bit params] probe with
     N in {61,62,63} - the client's "Function: X" mismatch error names the function
     at N; one run pins the order (the r36b fatal = the technique; the probe is
     tiny and the disconnect is expected + restartable).
  2. ANCHOR-2 (108): count forward under alphabetical: APlayerCharacter's ~21 client
     RPCs (63..83-ish under base 57) + PlayerPawn_C's + the components' blocks (the
     storage lookup block already known: ClientRecieveBatchedStorageEvents,
     ClientReceiveStorageEvent, ClientReceiveStoragePayload, ClientReceiveTaxDetails,
     ClientReceiveWarehouseSummary, ClientRemoveListenerFromStorage,
     ClientReportCommand, ClientReportDeconstructionResults) - if the arithmetic
     lands 108 exactly under ONE base, that base wins.
  3. IDA: the NetFieldExportGroup construction (FRepLayout replay path) - which
     table it iterates.
- THE STANDING RULE REINFORCED: a cross-check that verifies identity does not verify
  order; order claims need an order-specific check.
