# STATUS — Current State

> **The one current-state page.** If a fact about "where we are" exists in AGENTS.md or a
> wire doc, this page is its owner. Every claim carries a date. When something changes,
> update this file (and the owning canonical doc) in the same commit — that's the
> keep-current contract.
>

> Updated: 2026-12-15 (stamp r131 - ORD-4 ROW CENSUS ROUND, CLOSED: emission BYTE-IDENTICAL to r129 (r130/r131 changed no emission), the two-boot AOC_ORD4_OVERRIDE census EXECUTED THE PRE-DECLARED FAIL BRANCH: row 0 5429E4D3D50D0000 world DecalScale = KaeM (standard Kaelar male, wonky anim - it is the genuine fixture's KAELAR row), row 2 5429E4DE51B1008D = degenerate (no body, floating gear, zero wire errors). => THE DATA (ROW-SWAP) LEVER IS FORMALLY CLOSED: every shipped sec15 row has a KaeM-or-broken cell0; VekF lives ONLY at cell11 of row1 behind the server-family mirror gate sub_56F0EC0 (no client writer). NON-KAELAR-MALE WORLD BODIES ARE UNREACHABLE FROM SERVER-EMITTED DATA ON THIS BUILD (full law: Debugging/ord4_reader_runbook.md sections r130/r131 RUN VERDICT). PIVOT: correct identity + gameplay for non-Bard chars riding the KaeM body. Originally r129 - THE CI LEVER RUN ROUND:
> r129 LIVE 2026-12-14 (NO trace): PARTIAL PASS. Wire law CONFIRMED - stats header read 'Vek Bard' (race=2 from the REPLICATED BCI - the roster json says Mage, so 'Vek' cannot be roster-sourced; class shows the known bard-constant debt), the ch19 29,302b wrapper + storage windows completed CLEAN (baseline errors only), and in-world 'Vek_F_*' clothing actors recreated = morph-side race resolved. BUT the visible body stayed KaeM: the once-per-init reseed sync evidently did not see 2/1 (order or object). Static re-verification CLOSED the local chain: setters = same-value? log : (gate EC0(owner,1) PASS -> write mirror -> repaint), repaint = keyBuilder -> store@0x690 -> UNCONDITIONAL rebuild - no early-return exists. r129b = ONE trace run with the shipped flags + Debugging/x64_bp_setup_r129_bodysync.dd64 (7 BPs: THUNK caller attribution / SYNC raw CI bytes / SETR+SETG every call-site with current mirror + caller / REPAINT / REBUILD+mirror raw / SLOT resolved design-id pair) - decision table A-E in runbook section 'r129 LIVE RESULT'.
> r129b TRACE 2026-12-14 (x64dbg_TraceExecLogger_r129_bodysync.txt): GATE LAW FINAL - the wire identity LANDS (SYNC read race=2/gender=1 from the bound BCI, SETR/SETG fired with 2/1) but the setters are SERVER-FAMILY-GATED (sub_56F0EC0; the r129 line's gate-PASS reading is VOID - the REBUILD BP sits pre-gate): mirror stays 0/0 (rawm 8-byte decode 0x00080000 pre/post), SLOT 0 hits (rebuild early-returns on a pure client), and AsyncInitSharedAppearanceInfo sub_5FFECF0 silently resolved the row DEFAULT -> KaeM. Law: runbook sections r129b + r130.
> r130 OFFLINE 2026-12-14 (IDA 1a8d173a + Debugging/dbc_cell_race_join_r130.py; NO server change): CLIENT BODY LAW CLOSED - the world-pawn body = AsyncInit(ord-4 SAII row, MIRROR cell) ONLY; selector sub_61D8260 = FIXED SWITCH (gender@+782, race@+783; VekF = cell-pair 89/90 = cell11; mirror 0/0 ALWAYS reaches cell0); chain cell->sec241->embed(+18)->sec243->MeshSet cracked + runtime-proven via r128 UCFIND; VekF rec 0x637CE6C95679 exists ONLY at cell-pos 2 of rows 0/5/18 - NO row has VekF at cell0 => ROW-SWAP DEAD; @0x690 replicated-write notify vtbl+1672 = Tint-recompute => pres-slot lever DEAD (retracts the r129b guess); the customization struct carries race@+9/gender@+A but its only consumer = ACCSwatchMaker::InitializeFromCustomization sub_6037DD0 (UI-dispatch; internals use the same gated setters). Creator law coherent (standalone gate passes -> preview 2/1 -> cell11 -> genuine VekF). SOLE OPEN QUESTION: which SAII row the VekF PREVIEW queries - PROBE SHIPPED: Debugging/x64_bp_setup_r130_rowsaii.dd64 + runbook section r130 RUN CARD (trace-only, server unchanged; if a foreign row shows, AppearanceStoreMapper.RaceGenderOrd4/AOC_ORD4_OVERRIDE is ALREADY WIRED - table fill or CLI arg only, NO rebuild).
> r131 CENSUS 2026-12-15 (USER two-boot run, server-side knob only, AOC_5429E4D3D50D0000.log + AOC_5429E4DE51B1008D.log): FAIL BRANCH -> CLOSED. Override confirmed live both boots ([Sequencer] ORD4 ... AOC_ORD4_OVERRIDE); world body KaeM on row0, no-body ghost on row2; error profile = zero (0 corrupted-packet / BitsLeft / BunchIsError / modular-init). RaceGenderOrd4 stays EMPTY (knob+table remain wired); default row1 unchanged. Body program pivot = identity (race/gender/class display wires) + Mage gameplay on the KaeM body.
> r129 NDA-WATERMARK 2026-12-14: CLOSED - REALM-ENVIRONMENT SETTING PROMOTED, GATES DELETED. The user live-verified the L0 proof lever (AOC_REALM_ENVIRONMENT=Production -> launcher ini [ConsoleVariables] RealmEnvironmentOverride=Production -> watermark GONE; resolver branch 1 of GetEnvironment sub_6454490, F1/F3 confirmed). The permanent fix is now SERVER-SIDE ONLY: the realm name itself is the setting - RealmWorldId.Default = 'aoc-release-uswest0-local' carries the client's case-sensitive 'release' token so the WorldId classifier (branch 2, F2) resolves Production and the NDAOverlayClass is never created (gate sub_6994250). Both env vars DELETED (AOC_REALM_ENVIRONMENT block removed from GameLauncher; RealmWorldId reshaped to two constants: Legacy = migration source, Default = advertised+stored). CharacterStore.Initialize re-keys Characters/Worlds rows Legacy->Default on first start (r127 one-site-consistency; verified by Initialize_Rekeys_Legacy_World_Rows_And_Leaves_Others). The restart case surfaced it in tests: the client always echoes the advertised id. Suite: Store 11/11, Services 47/47; standalone world-id-path confirmation (ENVRES env=5 with NO ini) folds into the next ordinary session - instrument Debugging/x64_bp_setup_ndawatermark_r129_env.dd64. Full law + run history: docs/archive/PLAN - Realm Environment Watermark Review.md (F7 + closed run card).

> Previous: 2026-12-13 (stamp r127 - W6e ROLLBACK + THE W10 BODY PROBES, GATE-OFF. r125 LIVE FAILED: AOC_RGA_REF's ord-6 record desynced the client walk (BunchIsError - Property=SharedAppearanceInfoId, ReadHandle=6 -> ConnectionLost, frame 639). ROOT CAUSE (offline, closed): the appearance component's LIVE cmd table = visits 1-2 bools, 3 AppearanceIDs, 4/5/6 = SharedAppearanceInfoId's THREE members (Guid 64b = the live-proven ord-4 / TypeId / Name = FName-typed VARIABLE width - the r125 victim), 7 = CharacterCustomization bulk (our morph), 8 = bForceHideHeldItems. RaceGenderAppearanceId @0x560 is NOT REPLICATED (no SDK Net flag, no room in the table; the SaveData's Race/Gender/Class are RepSkip - the W9 "ord-6 pinned" sandwich was wrong: SAII occupies the slots). THE COMPONENT'S WIRE FIELD-SPACE IS EXHAUSTED; the body inputs are the SAII preset + the mirror bytes @0x782/0x783, reachable ONLY via OnRep/TRIGGER chains (the initial-state law = initial writes never notify - the W6d inertness root). NEW FACTS (IDA dba19ff0 + cooked [name|func] tables): OnRep_SharedAppearanceInfo = sub_474E330 -> vtbl+1376 sub_5FF2F10 -> REBUILD sub_5FF9160 (gate roles {1,2}; design table 0x30FB117541C5ABD -> map slot by the MIRROR bytes -> meshset rebuild; our pawns log Role:1 = PASSES; rebuild re-logs 'found for MeshSet' = the free sensor). SetRace gate sub_56F0EC0 = roles {1,2,0} - NOT dead in our sessions. ServerSetRace = AAoCPlayerController, exec wrapper sub_6C490C0 (pawn SetRace + comp SetRace); FIELD-CACHE HANDLE 902 from the v45 runtime field map (node start=98; siblings ServerSetAppearancePreset=848, ServerSetGender=867/180). ECharacterRace Vek=2. DELETED: the whole r125 ord-6 path (model field, [SIP6][u64] emit/parse, RgaOverride, AOC_RGA_REF); Parse now THROWS on ord 6 (Ord4PolicyTests W10 pins). SHIPPED r127 PROBES (default OFF = pre-r125 bits): AOC_W10_RACE_RPC <0..9> = ServerSetRace(h902) reliable ch3 bunch after the post-init windows (WriteRpcBlock r36 envelope); AOC_W10_SAI2_DELTA <hex> = a 220-bit SAII trigger block appended to the ch19 component window (changed value = real delta = OnRep_SharedAppearanceInfo -> rebuild). W6f run card = Debugging/ord4_reader_runbook.md W10 (boot 'AOC_W10_RACE_RPC 2 AOC_W10_SAI2_DELTA 5429E4D3D50D0000', stamp r127, semantics a-d pre-declared). Suite r127: GameServer 796/0/5, Store 9, Protocol 154, Services 47, Tether 19, DocTests 9/9; the lone red = the pre-existing ClearTextGrpcTests live-integration host-on-:5001 test.)

> Updated: 2026-12-12 (stamp r125 - THE REAL BODY LEVER: ord-6 RaceGenderAppearanceId ref, SHIPPED GATE-OFF. W6d LIVE: the r124 preset slot LANDED (frame 673, zero errors, baseline profile) but body stayed KaeM - and IDA session 84bbc827 REFUTED the W8b premise: keyBuilder sub_5FE6AC0 reads ONLY @0x4E0 + mirror bytes (comp+1922/1923); the repaint sub_5FE9BB0 WRITES the resolved record INTO @0x690 (sub_642E650) then applies vtbl+1672 (slot 0x5FF7E70) - @0x690 is the OUTPUT, the genuine pawn rides PresetGuid 0 with a real body. THE W9 BODY LAW: the in-world found-for-MeshSet producer sub_5FD4F30 (build-virtual vtbl+0x660) + the OnRep_AppearanceIDs refresh sub_5FD3290 (vtbl+0x690; v48/v49 LIVE-PROVEN running in our client) resolve the SEC 242 RGA table (typeHash 0x55A077F5C133D504) KEYED BY [comp+0x560] = the net RaceGenderAppearanceId FDesignDataObjectRef; the genuine v31 pawn dump carries {0x62598D32567E, sec242} there (Debugging/output/Appearance/Replay - the default-race value = CDO default, explaining every W-run: all our writes matched defaults or landed post-build - the r107o stale-paint law applies to the body too, frame 670 build vs 673 write, identical in baseline logs). ORD-6 PINNED by the live 4/7 sandwich (CCS 0x528 + RGA 0x560 between = exactly 5,6; CCS always wire-skipped null); wire form = raw 64-bit guid (TypeId RepSkip, the v46 ord-4 width law). SHIPPED: AppearanceCustomization.RaceGenderAppearanceGuid + MorphBlockSynthesizer Build/Parse ord-6 arm + AOC_RGA_REF knob -> RgaOverride -> ApplyOrd4Policy + [Sequencer] RGA line; unset = no ord-6 = byte-identical (arbiter suite UNMODIFIED). Ord4PolicyTests +3 (chain manual walk + Parse exact-consumption + json-less model; suite 13/13). W6e RUN (USER): rebuild, boot AOC_RGA_REF 62B1A4BF56A8 (VekF, fixture map 0x61AF485F567A slot 11 RAW), play TESTVEKMAGE; PASS = post-equip-delta found-for-MeshSet VekF line / visible re-skin, profile = baseline; failure semantics (a)-(d) in runbook W9. AOC_PRESET_OVERRIDE now documented INERT (diagnostic). Runbook: ord4_reader_runbook.md W9. All r124/r123 state below stands - gates OFF, tree UNCOMMITTED.)
> Updated: 2026-12-12 (stamp r124 - BODY PRESET SLOT SHIPPED GATE-OFF + THE FULL BODY LAW (W7g) + MAP DECODE (W8a). W6c POST-MORTEM: R123BodyProbe GT worker never fired (HookEngineTick=0 by history - R111K GT AVs); FORMAL VERDICT: UE4SS Lua is DEAD for reading object VALUES on this fork (readouts now offline/log-observational only). W7f/W7g (IDA c871b12a): the genuine race path = SERVER-SIDE LoadCharacter sub_6C266A0 (caller = GameMode AoCSpawnDefaultPawnAtTransform) writes the RESOLVED RaceGenderAppearanceRecord ref into the pawn NET CharacterCustomization @0x690 via appearance-comp vtbl+1672 (source FCharacterData+0x130 = the customization int64 PresetGuid member 0 - SDK-verified); the client repaint sub_5FE9BB0 reads the record-ref BEFORE the ord-4 sec16-preset -> embedded-map -> mirror-bytes chain; the mirror SETTERS reject role 3 (AutonomousProxy - the W6/W6b KaeM root cause; setters run at role 0/1/2 only). BCI getters sub_6B44560/sub_6B41190 read BCI+0x150/151 exactly (our ord 10/11 ride there - UI + held-item only). W8a+CORRECTION: fixture map 0x61AF485F567A (sec243, 17 slots at +27, self-id @+367) decoded - VEK-M slot10 0x62BB12A256C1, VEK-F slot11 0x62B1A4BF56A8, stored u64s ride RAW (the r122g wire=id<<16 reading was a 5429-family artifact - their stored low-16 are genuinely zero; EyeColor 0x627151A35678 wire-presence-1 raw = independent proof). W8b SHIPS THE LEVER: CLI knob AOC_PRESET_OVERRIDE (hex u64, assign-on-every-build) -> AppearanceChainEmitter.PresetOverride -> ApplyOrd4Policy writes c.PresetGuid (OVERRIDE > store-json; both store and json-less models; new [Sequencer] PRESET truth line per spawn). Struct header [pres 0] 1b -> [pres 1][u64] 65b (net +64), remainder bit-identical (new Ord4PolicyTests x4 incl. round-trip); gate unset = BYTE-IDENTICAL (all store rows ride presetGuid 0 = mapper 0-skip - TESTVEKMAGE verified Vek/Female/0 in the dev store). Suites: GameServer 790/0/5, Store 9, DocTests 9/9 (ClearTextGrpcTests = live-integration: refuses with no host on :5001 - baseline). W6d RUN (USER): boot AOC_PRESET_OVERRIDE 62B1A4BF56A8, play TESTVEKMAGE; PASS tells = in-world found for MeshSet: { Name: VekF } + visible Vek body, error profile = baseline; failed to find a RaceGenderAppearance record = slot IS read, id domain wrong; BunchIsError = presence-form rejected (r104 law) -> unset knob + ord-4 bisect fallback. Runbook: Debugging/ord4_reader_runbook.md W6c/W7/W7g/W8a/W8b. All r123 state below stands - gates stay OFF, tree UNCOMMITTED.)
> Updated: 2026-12-11 (stamp r123 - OFFLINE DECIPHERING PROGRAM: W1 + W4 CLOSED, W5 SHIPPED GATE-OFF. W1 BASE BODY LAW (IDA on the Dec-9 running-build exe): the in-world base body = the appearance component's MIRROR BYTES (Gender +0x782, Race +0x783) seeded EXACTLY ONCE at component construction from CharacterInfo +0x150/+0x151 (factory sub_5F1B890 -> SetRace sub_5FFC8F0 / SetGender sub_5FF8D40; owner-ready gate = ENetRole); no net path re-pushes them - every static setter caller is creator-UI; the ord-4 section-16 record embeds the RaceGenderAppearanceMap ref -> map(Race,Gender) -> RaceGenderCustomizationDef -> SkinMeshSet = dbc SECTION 277 (KaeM/VekF/RenM inside). RaceGenderAppearanceId @0x560 never read in-world (B11 suspect DEMOTED). dbc geometry corrected: section table base 0x3C, STRIDE 32, count u32 @0x14. B12 CORRECTED: the Vek-F cloth frames were the create/select PREVIEWS; IN-WORLD the client resolved KaeM with DEFAULT bytes, zero errors. W4 (fixtures): the genuine world-entry wire carries NO Race/Gender writes at all (default-race pawn - UE skips CDO-default initial state) and PrimaryClassId is confirmed REAL as CombatInfo walk idx 23; OUR gap = the CARRIER - the identity ordinals rode ONLY the ch3 route, never the pawn's bound ch19 region-955 BCI block. W5 SHIPS THE FIX: AOC_BCI_IDENTITY_WORLD (default OFF; requires AOC_BCI_IDENTITY armed + resolved values) adds [SIP 10 race 4b][SIP 11 gender 2b] to Ch19WrapperEmitter block 1 between name and breathing (grammar = the proven r122h law; region-955 props apply BEFORE the window-final init burst per r22/r23, where the seed reads). Gate OFF = BIT-IDENTICAL (the W1 capture-form probe test stays green); gate ON pinned by new WorldBciIdentityTests x5 (chain walk [3,4,5,6,8,10,11,61,0] + exact delta + untouched suffix + knob A/B + 10-block exact walk). Suites: GameServer 786/5 skipped, solution 1024 green + 1 pre-existing env test needing a live host on :5001. W6 discriminator (frozen): a post-world-entry 'found for MeshSet: { Name: VekF }' log line. Owner docs: plans/PLAN - Offline Deciphering Program.md + Debugging/ord4_reader_runbook.md W1/W4 sections. All r122a-l state below stands - gates stay OFF, tree UNCOMMITTED.)

> Updated: 2026-12-10 (stamp r122l - B11 SWEEP DONE: ALL FIVE SHAREDAPPEARANCEINFO PRESETS RENDER AND NONE IS RACE-SPECIFIC. D3D50D0000 male normal-color weapons-wrong legs-compressed; DE51B1008D head/torso/hands missing floating ghost; E5141B20156F male weapons-wrong legs-EXTENDED slow walk; E90A16B9004E male normal-color NO armor weapons CORRECT anim GOOD - zero wire errors on all four unseen ids (every section-16 id is live-valid). ord-4 = body PRESET (proportions/sockets/materials), NEVER race/gender (B7 law widened); the purple tint was ONLY the generic sub-record E86273BB0001 => the policy default for no-record characters is E90A16B9004E (clean base). THE RACE CARRIER SEARCH (offline, ObjectDump): the pawn component class CharacterAppearanceComponent owns RaceGenderAppearanceId @0x560 (design-id slot our wire NEVER writes - prime suspect; the creator fills it locally which is why the PREVIEW races render), Skeleton @0x160 + MergedMesh @0x258 (what body WON), CharacterCreatorSubsystem.BaseCharacterDataTable @0x50 (candidate race->appearance row map), callable repaint CCAppearanceComponent.ApplyCharacterCustomizationBP. NEXT = run B12 (USER): Ord4ReaderMod v5 read-only cadence (RACEGENDER/BODY/PCINFO/DTTABLE lines), boonthug 30 s + TESTVEKMAGE w/ override E90A16B9004E 30 s. Prior r122k: B10 SPLIT PASS AND THE ORD-4 RECORD UNIVERSE IS FIVE. B10 (r122j defaults live): TESTVEKMAGE showed race VEK in the UI with a FULLY CLEAN client log (zero BunchIsError - walk handles 10/11 FINAL, the widths consumed exactly); the BODY stayed generic male with purple skin because the six MeshSet/clothing log lines sit at frame 137 = the SELECT PREVIEW (built locally from customization data) - the IN-WORLD body is driven by the ord-4 record. r122k static decode of CacheDB.dbc: section table fields = [u64 typeHash][u64 strOff][u32 byteSize][u32 count][u32 crc] (contiguous sections); section 16 = SharedAppearanceInfo (typeHash 030FB117541C5ABD = the B6 runtime TypeId, file 11688562, 4955 B, 23 records x 216 B, C1 keyed tails). The records are NAMELESS (the 130.68 M Humanoid_* chain = the NPC NPCAppearanceRecordBase side, r52 framing artifact) and EXACTLY FIVE carry own wire ids at tail-32: 0x5429E90A16B9004E, 0x5429E4D3D50D0000 (Hatemost/fixture), 0x5429E4D51CE60000 (boonthug), 0x5429E4DE51B1008D, 0x5429E5141B20156F - ord-4 = a per-BODY-PRESET handle among 5 shipped records; the creator generic 0x5429E86273BB0001 is a referenced SUB-record (E8 family), which is why B7 rendered a race-less base. NEXT = run B11 (USER): ORD-4 SWEEP of the 4 unseen ids on TESTVEKMAGE (Debugging/ord4_reader_runbook.md, B11); if none yields a Vek-female body, the SharedAppearanceInfoId -> MeshSet consumer dig (IDA) decides. Prior r122j: BCI ordinals derived & defaulted (Race 10 / Gender 11, three-way proof).
>
> Earlier 2026-12-10 (stamp r122f - THE IDENTITY LAW CLOSED: class/race/gender/customization are CLIENT-LOCAL (the client's own creation flow writes them). Three-way elimination: game wire NEVER carries them (r104 M1 law: Gender/Race/Class RepSkip - MorphBlockSynthesizer); ICS record archetype field - run B3 rejected; ICS creation-payload class text - run B4 rejected. The user confirmed: a client-UI-created Mage rendered fine in a past session; our injected characters show no saved customization (no client-side creation state). Authentic non-Bard test = create the character in the CLIENT UI (rerun B5). r122f PROFILE-AT-SPAWN: with AOC_ARCHETYPE_DRIVE ON the wire profile re-resolves per session from the actually-selected row (FORCE_CLASSKEY still overrides). r122e payload/response overrides KEPT (record-consistency only, identity-inert). Earlier today run-B2: the mage wire was consumed and the client STAYED in-world, but Bard displays + the client-local class filter kept only the generic core (General_Dodge ran; no spells). Run B3 FALSIFIED the field-5 theory (override shipped, still Bard). THE CARRIER = the CREATION PAYLOAD: CreateInfoRaw = {1:{2:{1:CustomizationDataKey, 2:JSON}}} copied into the GetCharacters response - the JSON embeds "class":"Bard" (verified in boonthug's genuine 5,542-byte blob). r122e patches that TEXT response-side for a forced class (PatchResponseCreationClass, bottom-up LEN rebuild, parse-fail = verbatim; store untouched; field-5 override kept; pins ResponseArchetypeOverride_PatchesCreationPayloadClass + DrivesField5_StoreUntouched; marker [HOST] ARCHETYPE IDENTITY OVERRIDE); r122c - FRAGMENT-ROLE LAW (run-B mage postmortem: the mage ability block grows the ch19 972-983 component window to 92,989b = 13 fragments; the old POSITIONAL role lookup over the 12-row topology stamped PartialFinal on fragment 11 of 13 - the client closed the partial chain mid-Stats and the real final bunch read as a corrupted packet -> ConnectionLost; PickFragmentRole binds head=PartialInitial+pme / middle=plain / last=PartialFinal to the STREAM ENDS, storage site same law; Bard 12/12 byte-identical, MageComponentWindowRoleLawTests pins the host's own mage numbers) on r122b - KNOWN-COUNT LAW + M4 detection grammar + M4b GENUINE-ACK LAW (the fixture DOES carry the real move acks: 4,189 unreliable ch19 68-bit bunches @228 ms median; ClientAckGoodMoveBuilder REBUILT bit-exact vs 2 real samples; RERUN C LIVE PASSED 2026-12-09: ts=0.473s echo, ~30s walk, stays in-world - flip awaits the user's word); owner plans/PLAN - Archetype-Driven Emission.md. r122 LIVE RESULTS (user 2026-12-09): run 1 PLAIN BOOT PASSED (drive=OFF class=Bard bar=5 progression=16 known=57 groups=57 blockBits=14038; baseline behavior). Run 2 Mage FAILED - back to char select; client log (ClientLogs/AOC.log 3165-3167): ReceiveProperties_r: Array Property Improperly Terminated - Property=KnownAbilities (CmdIndex=2, ReadHandle=58) -> RepLayout FAILED -> ConnectionLost. ROOT CAUSE (v81b trace + IDA): the 2 BYTES at ability-payload bits 9..24 are a RAW little-endian u16 KNOWN COUNT - not the NON-MINIMAL SIP(28) constant r97 transcribed. Trace: the KnownAbilities walk enters at bit 9, the first element ordinal's SIP read ends at 33 = an unscored NON-SIP 16-bit read between, then EXACTLY 57 [ordinal][guid] pairs: 0x39 0x00 = u16 57 = N. r122 re-emitted that constant for the 98-entry Mage stream -> the client consumed 57, desynced, never terminated. FIX: WriteBits(KnownAbilitiesIds.Count,16) - Bard bytes and geometry UNCHANGED (0x39 0x00), so the bit-exact predecessors stay the arbiter; DeltaScalarGroupA/B DELETED from ArchetypeProfile (count derived); the ArchetypeProfileTests walker now asserts u16==N for every shape; the same misread sits at the OwnerInfo 2-element array (u16 2, latent - that block is not archetype-shaped). M4: the gates-ON segment printed both gates TRUE but NO [ACK] marker - the ServerMove scanner matched ONLY the 230-bit standing-move minimum (walking moves are longer and were invisible); detection rewritten to the packed grammar (bit0 mode=0, bit1 present=1, SIP(DataBits) self-consistent with the bunch length, timestamp after the 41-bit command-tree header; reduces EXACTLY to the verified [59,95) math on the 2-group standing form). Stamp r122b; test numbers in the Test-status list. RUN A RESULT (user 2026-12-09, gates ON): detection CONFIRMED (fired on the first ServerMovePacked) but the GOODMOVE ACK ITSELF is LIVE-REJECTED - the ch19 raw funcId bunch parses as a pawn content block -> garbage NetGUID -> ReadContentBlockHeader FAILED -> ConnectionLost (see the M4 row: funcId 0x0aa846e9 form DEAD; SDK says ClientAckGoodMove is an ACharacter net RPC -> correct form = RPC-call content block, needs an IDA dig, or DROP - movement works ackless). RUN B2 RESULT (user 2026-12-10, stamp r122c): WIRE CLOSED - client entered the world and STAYED (no ConnectionLost; the mage KnownAbilities walk + groups consumed; SkillTreePurchases reads fired; IDENTITY OPEN - Bard displays + no spells = the record archetype gap, fixed r122d). RUN B3 RESULT (user 2026-12-10, stamp r122d): the field-5 override shipped and the client STILL said Bard - hypothesis FALSIFIED; the carrier = the CREATION PAYLOAD's embedded "class" JSON text (r122e response-side patch). RUN B4 RESULT (user 2026-12-10, r122e): STILL Bard + no spells -> client-local identity law (above; PLAN sec 9). RERUN B5 (user, stamp MUST read r122f): boot AOC_ARCHETYPE_DRIVE 1 (no FORCE knob), CREATE a Mage character in the CLIENT'S OWN creation UI, play it - expect PROFILE-AT-SPAWN class=Mage + Mage display + chosen customization + castable guessed bar; if display STILL Bard then -> banked x64dbg identity-read trace. Ack gates stay OFF = default; the GoodMove flip is a SEPARATE decision (rerun C already PASSED). Flips + feat/docs commit on the user's word.)

> Updated: 2026-12-08 (stamp r122 - ARCHETYPE PROFILE: emission data archetype-parameterized, C SHIPPED GATE-OFF; owner plans/PLAN - Archetype-Driven Emission.md. THE KEYED-HEADER LAW (C1, decisive): every CacheDB.dbc ABILITY record body ends [TAG 0x198CB7F1DD552CB7][u64 99][0x43][guid @+26] - 2,113 records; ALL 57 wire-proven KnownAbilities ids recover (57/57, Quick Wit numeric-exact); the r121 "first family u64 after the description" law was CROSS-REF NOISE (1/57 wire hits) and is RETIRED; pairing is POSITIONAL (display FText -> next keyed header within 2,048 B; never by name - 260 display collisions). Exporter v2 (schemaVersion 2; deterministic; per-run pins incl. 57/57): 212 keyed guids (Mage 42 / Tank 38 / Ranger 32 / Cleric 31 / Rogue 20 / Summoner 19 / Fighter 19 / Bard 11); dev DB re-imported + verified numeric. B: src/Aoc.GameServer/World/ArchetypeProfile.cs moved the bar/progression/KnownAbilities/group constants VERBATIM (Current = host-set static, assigned on every host build). C2: ability-block geometry COMPUTED from the shape (Bard = 13,891 + 147 = 14,038 EXACT = the capture pin; Mage-size block walks to the exact end offline). C3/C4: ArchetypeProfile.FromCatalog = generic 56-action core + keyed class rows, GUESSED bar, Bard progression placeholder (assumptions ledger PLAN sec 5) behind AOC_ARCHETYPE_DRIVE DEFAULT OFF + AOC_FORCE_CLASSKEY; wire-archetype 17747+enum map. HYGIENE A: catalog cooldownSecondsBase NULL-OUT (r121 D2: the 8 s = the character GlobalCoolDown, NO per-ability claim; knob AOC_CH77_COOLDOWN_SECONDS=8.0 authoritative; FROM_CATALOG gate stays OFF + inert). D: one-shot [ACK] console markers on the GoodMove + SULV ack paths (both gates stay DEFAULT OFF) so one ordinary gated run settles M4. Suite: GameServer 762 passed / 5 skipped / 0 failed (+10 ArchetypeProfileTests; the 752 bit-exact predecessors UNMODIFIED except one mechanical .Length->.Count). OWED (user): live run 1 = plain boot (B regression) + short ack-gates segment (M4), run 2 = AOC_ARCHETYPE_DRIVE 1 AOC_FORCE_CLASSKEY Mage; flips + feat/docs commit on the user's word.)

> Updated: 2026-12-08 (stamp r121b - GENERIC ABILITY CATALOG M1-M4 SHIPPED GATE-OFF; r121b: importing is a ONE-SHOT import-abilities command, the boot NEVER imports. THE TOOLTIP QUESTION (user 2026-12-08): the ability design data SHIPS client-side - PROVEN and EXTRACTED from CacheDB.dbc: the 369-section header is DECODED (the FGuid mid8 = the $#type$ id - sec000 = 2,130 ABILITY defs, sec272/270 = Skill/SkillRank), display names + descriptions are the FText blob shape, an ability OWN design guid = the first 0x5429-family u64 after the description, and the $#dec:dec$ refs are RAW GUIDS IN DECIMAL (the Quick Wit skill ref == our ch3 map key 0x5429E4BFDB512A84 - the design space cross-links in plaintext). PIPELINE: Debugging/dbc_export_abilities.py -> src/Aoc.Server/SeedData/abilities.json (artifact: 1,032 rows, 202 guid-resolved; deterministic sha256 pair + built-in pins) -> a ONE-SHOT import-abilities command upserts the SQLite Abilities table and EXITS (r121b, user decision: importing must not be part of running the server; the boot only reads the store + prints an EMPTY hint) -> AbilityCatalog snapshot -> seams: per-cast cooldown DURATION (explicit knob beats catalog beats 8 s default; gate AOC_CH77_COOLDOWN_FROM_CATALOG DEFAULT OFF), extended bar-trigger set, catalog-first names. THE HONEST CAVEAT (M5): WHICH field each named expression feeds (the Cooldown attribution) is UNRESOLVED offline - the IDB schema dig closes it; the live run arbitrates values. Suite 752/5/0 + Store 9 + Protocol 154 + DocTests 9/9. LIVE RUN DONE 2026-12-08 (r121b, user): MECHANISM PASSED - src=catalog, the bar swept exactly the pushed 1.0 s on both carriers, expiry REMOVE landed, profile = baseline. BUT the catalog base contradicts the USER-MEASURED client-native 8 s sweep (r111, pinned in GameplayCooldownReplyEmitter.cs:100-103): no 8.0 exists anywhere near the QW record (float32-scanned both regions) => the SelectFloat COOLDOWN ATTRIBUTION MISSED (the M5 caveat, confirmed). THE GATE STAYS OFF - a mis-attributed value beats nothing; flip parked behind the M5 discriminators. D2 STATIC PASS 2026-12-08 (IDA + SDK + the user full tooltip 5 Mana/30m/8s/1.1s): Cooldown values are COMPUTED from FAoCExpression bytecode (evaluator sub_6089080; the UI thunk hands the REAL record to component vtable+0x650); Quick Wit has NO per-ability cooldown expr (named CD entries exist for sibling abilities, none for QW; no 1.1/30/5/8 scalar in the record +/-30 KB; GlobalCoolDown appears 0x in the dbc) => LEADING ANSWER: the 8 s = the character GlobalCoolDown float (ABaseCharacter+0xBE8, InGlobalCooldown=21 co-exists with InCooldown=20 - Q1 YES at schema level), our knob default 8.0 is correct-by-mechanism. REMAINING: one live hover on the thunk to confirm xmm0=8.0 + GlobalCoolDown + charges (Q2). PLAN sec 5a. Owner: docs/plans/PLAN - Generic Ability Catalog.md
> Updated: 2026-12-08 (stamp r120 - GAMEPLAY REPLY ch77 PROGRAM CLOSED. r119 LIVE PASS (user, 2026-12-08,
> ClientLogs/AOC.log 00:04 run): GENERATIVE=1 + the one-clock pushes -> Quick Wit displayed a TRUE 2-MINUTE
> cooldown; error profile = baseline (zero fatal families, the 6 load-storm corrupt lines + 45 CooldownInst
> reads as expected). G2-4 SHIPPED: AOC_CH77_GENERATIVE FLIPPED DEFAULT ON (=0 restores the byte-identical
> baseline); plain run = server-authoritative cooldowns at the design 8 s. Suite 736/5/0 + DocTests 9/9.
> Backlog on the PLAN doc: true per-spell design seconds, bar spells beyond Quick Wit, stat-delta rows on
> real gameplay events. The full r111-r120 trail: docs/RUNBOOK-batch-r111.md
> Updated: 2026-12-07 (stamp r119 - THE USER'S EXCAVATION QUESTION DELIVERED THE GENUINE CLOCK: all 8 ClientSetTime h260 pairs decoded from AOC-ROTP/fixtures/replay_data.bin - PERIOD 120.0 s exactly, sync = SERVER WORLD-UPTIME seconds ~15.06e6 rate 1.0, game = 9.0 x sync + 39,389,244.94; the capture holds NO genuine CooldownInst rows but DOES stamp gameplay records (StatInt32InstRep 15,061,647.568 = the login h260's second) and ch6 ord23 (15,055,990.515) in the SAME domain. ONE-CLOCK LAW SHIPPED: World/SharedWorldClock.cs feeds the h260 doubles + ch6 ord23 + the cooldown doubles (default CLOCK=world); push default 120 s. r118 live verdict: pushes SENT+PARSED (6-error burst = load-storm family, no ch3 collision) yet display frozen - session-scale clock claims ignored; the genuine-scale experiment = r119. Run: GENERATIVE=1 SECONDS=120 -> expect ~'0,120m' + reset 2min = G2-4 ù GAMEPLAY REPLY ch77: cooldown KEY closed (client rows keyed by the DESIGN AbilityId 0x5429E58601CD0000 paint the bar + our REMOVE clears; runtime-guid rows inert). CAST 2 LIVE (r114b, client log 17:21Z): row consumed +16 ms both carriers ZERO Mismatch, but bar showed clipped '?0,660m' = UN-SHIFTED K => EPOCH_OFFSET never reached the server process (GENERATIVE evidently still leaking from a stale env var, masking it). Anchor also NOT wall-1:1 (K grew 4.63h over 11h real) -> always re-read M in-session before computing the offset. r114c SHIPPED: '[HOST] CMDLINE:' (exact process command line - wrong-process args are absent) + '[HOST] EFFECTIVE COOLDOWN:' (resolved CLI>env>default, leaks visible). NEXT = calibration re-run with the 4 verification lines pasted: BUILD STAMP r114c, CMDLINE shows all three AOC_CH77_* tokens, EFFECTIVE shows EPOCH_OFFSET=<N>, then bar ~1m on-schedule = SERVER-AUTHORITATIVE COOLDOWN -> G2-4; iterate offset += D*60-60. Per user standing instruction ALL server params are command-line args now. Full trail: docs/RUNBOOK-batch-r111.md
> [SIP paramBits][params] with N = 7 + sipBytes(paramBits)*8 + paramBits (fixture anchors 656=7+16+633 h107 / 816=7+16+793
> h106, unique tiling; the old 17-bit headers were a REINTERPRETATION ARTIFACT = the r108 fatal). WriteWarRecords now
> COMPUTES the framing (pair 100 -> 84 b) - r110 VALIDATION RUN LIVE PASSED 2026-11-29 (user: world entry in the
> expected state; client log: WarDisplayData property-cmd family registered, zero ReadContentBlockPayload FAILED /
> BunchIsError / ConnectionLost, profile = baseline) -> **_WAR FLIPPED DEFAULT ON r110b** (=0 restores the no-war-push
> baseline). Stamp r110b.
> The trace instrument (AOC_TRACE_WAR_CONTROL + RUNBOOK-trace-bundle-A.md)
> CLOSED ITS JOB: the r109 control pair proved the BUNCH FORM (parsed clean, zero errors); the r109c re-run proved the
> GENERATIVE-vs-CONTROL geometry but its dd64 expressions printed ??? (expression-style bug banked) - the law landed
> OFFLINE, no third trace. The genuine servers are SHUT DOWN (user 2026-11-28): future evidence = EXISTING FIXTURES +
> OUR-EMULATOR TRACES ONLY. WORLD-STATE FIDELITY (r108c): the ch3 NODE summaries FLIPPED DEFAULT ON (r108b LIVE PASS
> 2026-11-28: world entry stable + 5 casts, the client consumes the NodeSummary property-cmd tree; the request loops did
> NOT drop - CLOSED as REFUTED, refresh cadence, not unsatisfied requests). AOC_WORLD_STATE_FIDELITY=0 restores the
> sparse baseline. CURRENT STATE LIVES IN 'End-to-end state' + the round log below: the Generative Emission Conversion
> program CLOSED at r106 (emitted-captured ZERO) and the r107 nametag program CLOSED at r107p (LIVE PASSED).
> The dated blocks below are historical.
>
> Updated: 2026-10-15l - PHASE E-B: THE MID-SIZE CHAINS EXTRACTED + THE FItemStorageData
  HEAD PINNED. (1) THE ANCHORED+PRUNED DFS (the width-plausibility filter = the
  discriminator: a value segment is <= 256b unless it contains a guid anchor — the
  degenerate single-segment chains die, the real chains emerge): the CANONICAL EARLY
  SEGMENTS are STABLE across all variants — Alignment(ord 4): [41b s64][0b s92][14b
  s100][188b s112][5b s115][233b s121][... s176][243b]; BaseCharacterInfo(ord 12):
  [0b s30][18b s64][5b s81][1b s88][1b s101][1b s105][79b s112][... the guid anchor
  @1202 rides a later big segment]; OwnerInfo(ord 63): [2b s72][2b s120][... s187]
  [106b]; CharacterAppearance(ord 3): [10b s64][1b s80][3b s81][15b s99][5b s120]
  [55b s121][82b s124][...]. The residual ambiguity = the mid-sections (multiple
  segmentations fit); the final pinning = the SDK property orders for the component
  classes (UAlignmentComponent/UCharacterInfo/etc.) + the v45-map cross-check.
  (2) THE FItemStorageData HEAD PINNED: the standard UE struct serialization with
  int32-ANSI strings — ContainerName = the EMPTY string (len=1 incl. NUL),
  MaximumWeight f32 = 0, MaximumItems i32 = 140/166/200/48 (a DISTINCT plausible
  max-item count per container: Backpack/Equipment/QuestStorage/ResourceStorage),
  then the zeroed percent/impulse fields; the bulk = the TArray<FItemStorageNode>
  Storage array (the item nodes — the remaining sweep target). THE E-B REMAINING:
  the mid-section pinning, the big payloads (Ability 13.9kb / Stats 57.5kb flag-1),
  the morph block grammar (26.9kb), the FItemStorageNode array sweep. Then E-C.

> Updated: 2026-10-15k - PHASE E-B CORE FINDING: THE COMPONENT STATE BLOCKS = ROOT
  WALK-CHAINS — THE PHASE-A MECHANISM IS UNIVERSAL. The dual-grammar decode of the
  972's state blocks: EVERY component payload opens [flag 0][SIP(ordinal)] with SMALL
  ordinals (Alignment 4, BaseCharacterInfo 12, CombatInfo 5, Ability 3, OwnerInfo 63,
  CharacterAppearance 3, ResourceStorage 3) and — for every payload under 3000 bits —
  the TERMINATOR CHECK PASSES (a clean status-0 SIP at the exact payload end:
  Alignment @969, BaseCharacterInfo @2860, OwnerInfo @458, CharAppearance @641 all
  TRUE). The smallest chains read COMPLETE: ResourceStorage (22b) = [ord 3][5-bit
  value][SIP(0)] exact; CombatInfo (18b) = [ord 5][1-bit value][SIP(0)]. The Stats
  block (57,551b) opens with the FLAG-1 form (the 0xABADF00D magic dword follows).
  The "field-grammar CLEAN" fits (BaseCharacterInfo 24 entries; Stats Max-23 with a
  43k-bit len) = COINCIDENTAL — the r36 grammar can walk random bits; the root-chain
  form is the real one (the terminator verification is the discriminator). THE
  EMITTER CONSEQUENCE: ONE walk-chain writer (the Phase-A form) covers the ENTIRE
  synthetic chain — the PC root, the pawn root, and every component state block.
  REMAINING E-B: the multi-segment chain extraction for the mid-size payloads
  (Alignment 977b / OwnerInfo 466b / CharAppearance 649b / BaseCharacterInfo 2868b —
  the anchored approach: the session-family guid anchors + segment-width
  plausibility; the brute candidate listing is too dense: 200-800 coincidental
  SIP windows per payload), the big payloads (Ability 13,891b / Stats 57,551b
  flag-1), the morph block grammar (26,950b, the 83 named morphs), and the
  FItemStorageData body sweep.

> Updated: 2026-10-15j - PHASE E-A COMPLETE: THE ENTIRE ch19 STREAM IS STRUCTURALLY
  DECODED — NOTHING OPAQUE REMAINS AT THE BLOCK LEVEL. THE COMPONENT TREE (all TWELVE
  identified, from the 972 fragment's own 25-entry export bundle — each entry = [guid]
  [outer=the actor][guid+path]): 0x9DCCA4=BaseCharacterInfo, A6=CombatInfo, A8=OwnerInfo,
  AA=BackpackComponent, AC=EquipmentComponent, AE=QuestStorageComponent, B0=
  RewardStorageComponent, B2=Character Appearance, B4=ResourceStorageComponent (the
  class-guid entry 0x9AA9372C55719A2D + /Script/GameSystemsPlugin), B8=**Alignment
  Component**, BC=**AbilityComponent**, BE=**StatsComponent** — the "unknowns" were the
  pawn's core stat trio all along. THE PER-FRAGMENT EXPORT PATTERN (the genuine's own
  race prevention): each storage fragment (959/962/967) opens with [target guid]
  [outer=the actor][target guid+path] — the payload's target is REGISTERED IN THE SAME
  BUNCH that pushes it. THE 955 OPEN DECODED EXACTLY (from the documented 487b SNA:
  3 guids + the 103-bit transform, bits captured): blk[0] the [1][1] root (332b) ->
  BaseCharacterInfo creation (337b) -> CombatInfo (90b) -> the FIVE EMPTY dynamic storage
  creations A8-B0 (139b each) -> THE MORPH BLOCK B2 (26,950b) -> the region end EXACT.
  THE COMPLETE STREAM MAP (the synthetic emitter's spec): 955 open -> 959/962/967 the
  storage payloads (Backpack/Equipment/QuestStorage) -> 971+985x4 ResourceStorage x5
  (the retry loop) -> 972 the component-tree push (the 477b root chain + the state
  blocks: Alignment 977b, BaseCharacterInfo 2868b, CombatInfo 18b, Ability 13,891b,
  Stats 57,551b dynamic, OwnerInfo 466b, Character Appearance 649b, the B4 creation
  22b) -> 986 ClientReceiveOrgWarStats(793b)+ClientReceiveRequestedActiveWars(633b).
  NEXT (E-B): the per-component field-space solves (the state blocks walk under the
  r36 grammar with per-component Maxes -> the handle tables = the schemas) + the
  FItemStorageData body sweep vs the SDK field order + the morph block's 83-morph
  grammar. Then E-C: the synthetic emitters (delete the probes + the remap layer;
  re-push the retry payloads; cover 985x4+986).

> Updated: 2026-10-15i - PHASE E-A WELL UNDERWAY: THE COMPLETE GENUINE ch19 INVENTORY +
  THE RETRY-LOOP DISCOVERY. THE MAP (TmpTailStructuralDecode): the genuine's ch19 stream
  = [955: the open (SNA + 9 blocks incl. the 26,950b morph block)] [959:
  ClientReceiveStoragePayload -> BackpackComponent AA, 13,297b] [962: -> Equipment AC,
  29,846b] [967: -> QuestStorage AE, 18,637b] [971 + 985 x4: -> ResourceStorage B4,
  5,109b each — FIVE BYTE-IDENTICAL PUSHES] [972: the component-tree push — the 477b
  pawn root chain (self/PS/PC) + the state blocks: BaseCharacterInfo A4 (2,868b),
  CombatInfo A6 (18b), OwnerInfo A8 (466b), Character Appearance B2 (649b), the
  ResourceStorage B4 creation (22b, class 0x9AA9372C55719A2D), + the unknowns B8 (977b),
  BC (13,891b), BE (57,551b DYNAMIC)] [986: ClientReceiveOrgWarStats h106 (793b) +
  ClientReceiveRequestedActiveWars h107 (633b)]. TWO HEADLINES: (1) THE RETRY LOOP —
  the genuine server pushed the SAME ResourceStorage payload FIVE TIMES (971 + 985x4):
  the "TargetStorage does not exist ... Replication race condition!!!" warning + the
  re-push = the system's DESIGNED RECOVERY (the server re-sends until the component
  exists). Our emitter sends it ONCE — when it beats the component creation it is lost
  forever. THE SYNTHETIC EMITTER MUST RE-PUSH. (2) THE COVERAGE GAP — the tail probe
  (built from the 959-983 scan) NEVER COVERED the capture's 985x4 + 986: more genuine
  content we never send. The probe<->region map: the probe's 25 fragments = byte-slices
  of the capture's 6 login-window regions (959{959+960+961}, 962{962..966}, 967{967..
  970}, 971, 972{972..982}); the "983" label = the probe's own numbering. THE SDK
  COMPONENT MAPPING (the pawn chain): BackpackComponent<->BackpackContainer,
  EquipmentComponent<->EquipmentContainer, QuestStorageComponent<->QuestContainer,
  OwnerInfo<->OwnerOnlyInfo, Character Appearance<->CharacterAppearance,
  RewardStorageComponent<->RewardContainer (all UItemStorageComponent/URewardStorage/
  UOwnerInfo/UCharacterAppearance) — with StorageContainer, TargetStorage (BOTH
  UItemStorageComponent members!), GuildComponent, MantleComponent, InteractWidget
  Component as the B8/BC/BE candidates (their export paths must live in a later window).
  NEXT (E-A cont.): the B8/BC/BE path hunt + the 955 open's SNA-aware walk; then E-B
  (the per-component field-space solves + the FItemStorageData body sweep).

> Updated: 2026-10-15h - THE USER'S ARCHITECTURE CALLOUT IS CORRECT AND THE SYNTHETIC
  DECODE (PHASE E) HAS BEGUN. First: the r54 log verified the r53 fix landed —
  "REMOVED unmapped property: Guid: ObjectId: 16777220 ... PropName: PlayerState" =
  OUR PlayerState guid resolved onto the pawn's link (the remap reached the wire and
  the client consumed it); the visuals stayed unchanged, and the one remaining warning
  is the known ResourceStorage creation-order gap. THE CALLOUT: the ch19 open + tail =
  VERBATIM CAPTURE BYTES + GUID REMAPS = splicing, against the project intent (no
  replay data verbatim, no splicing). THE HONEST HISTORY: the chain was built as an
  explicit PROBE (the emitter's own doc: "emit the content verbatim so the live run
  validates the chain end-to-end; the SYNTHETIC-TABLE EMITTER REPLACES IT ONCE
  VERIFIED") during the r30-33 rounds when the chain's structure was unknown; the
  replacement kept being deferred while live-blocking defects were chased — and the
  r53 PS-remap miss (a hidden guid reference inside opaque bytes, broken for weeks) is
  exactly the failure mode the user is calling out. THE DECODE STARTED
  (TmpTailStructuralDecode -> Debugging/output/tail_structural_decode.txt): the four
  storage pushes (959/962/967/971) = one [0][1] h108 entry each:
  ClientReceiveStoragePayload([flag 1][128-bit TargetStorage guid][FItemStorageData])
  — the bodies are the SDK-documented struct (ContainerName/MaximumWeight/.../TArray
  <FItemStorageNode> Storage); the 972 window = the COMPLETE component-tree push: the
  477b pawn root chain (self/PS/PC refs) + stably-named state blocks for
  BaseCharacterInfo(2868b), CombatInfo(18b), OwnerInfo(466b), Character
  Appearance(649b), ResourceStorage(22b, class 0x9AA9372C55719A2D — its creation
  block!) + THREE components BEYOND the known 8: 0x9DCCB8(977b), 0x9DCCBC(13891b),
  0x9DCCBE(57551b dynamic!) — the tree is TWELVE components, not 8. THE PLAN (PHASE
  E): E2 = the payload grammars (the FItemStorageData body sweep vs the SDK struct +
  the component state blocks vs the SDK schemas); E3 = the SYNTHETIC EMITTERS (replace
  AppearanceChainRegionProbe + AppearanceChainTailProbe + ApplyGuidRemaps entirely:
  our minted guids, our synthesized structures); E4 = the parity gates (structural
  comparison vs the genuine + the live run). No more remap patches onto opaque bytes.

> Updated: 2026-10-15g - THE r52/r53 SEQUENCE: THE PAWN'S PLAYERSTATE REFERENCE WAS THE
  BROKEN LINK — FOUND AND FIXED. r52 (the run): visually unchanged again, BUT the log
  showed the ResourceStorage registration landing at frame 451 (the fragA fix ✓) with
  the warning STILL firing at 471 — a NoLoad PATH registration does NOT create the
  component object; only the 972 bundle's block does (frame 483: "Reassigning NetGUID
  ... (was assigned to object NULL)"). The remaining one-payload miss = a CREATION-
  order gap, not a registration gap (the 971 payload targets ResourceStorage which
  only the 972 block creates; the genuine had the same order — its B4 must have been
  created by data lost from the capture). THE BIG r53 DISCOVERY (the 972 region's
  first block decoded): a 477-bit [1][1] ROOT-CHAIN payload on the PAWN'S OWN CHANNEL —
  [flag 0][ord 1][52b AActor value][s18 -> the PAWN guid][s21 -> the PLAYERSTATE guid
  0x9DCC98][s22 -> the PC guid][s0] — the pawn's self/PlayerState/Controller
  references written MID-SESSION via the Phase-A root mechanism. WE ALREADY EMIT IT
  (the 972 tail fragment = verbatim) — BUT THE PLAYERSTATE GUID WAS MISSING FROM THE
  REMAP TABLE: the pawn + PC guids remap onto ours; the PS guid (10341528) did NOT —
  our pawn's PlayerState reference pointed at the CAPTURE's PS guid, a guid our client
  NEVER REGISTERED -> the pawn never links to our PlayerState. The invisible-body +
  visible-nametag/weapons pattern = a pawn whose character state is unlinked. THE FIX
  (LANDED): the PS remap entry in ApplyGuidRemaps (10341528 -> block.PlayerState) +
  the regression test extended (10341528 joins the no-raw-guid families; the positive
  assert: OUR PS guid must appear in the tail). Suite 433/0/5 GREEN; host rebuilt +
  MD5: Aoc.GameServer.dll=1e336070a1e29c0cb74e06c3649d28e6 (RESTART THE HOST).
  NEXT LIVE RUN GATES: the pawn's PlayerState linkage (watch for the pawn's appearance
  flow completing; the body/MergedMesh), the remaining single TargetStorage warning
  (the ResourceStorage CREATION-order gap — the cheap fix = insert a 6th empty
  dynamic sub-object block for B4 into the ch19 open, matching its 5 siblings), and
  the phase-in.

> Updated: 2026-10-15f - THE R51 LIVE RUN: THE TAIL-SPLIT WORKED — 3 OF 4 STORAGE PAYLOADS
  NOW APPLY; THE LAST MISS DECODED AND FIXED (ResourceStorageComponent). THE RUN: the
  world entered, visuals unchanged — BUT the log shows the race shrank from a systemic
  discard to ONE warning: "TargetStorage does not exist" fired ONCE (frame 709), and
  the decoded cause = the chSeq-971 payload's TargetStorage = guid 10341556 (0x9DCCB4) =
  THE ResourceStorageComponent — the NINTH component, which NOTHING in our emission
  registers before the 972 bundle's own creation block resolves it at frame 721 (12
  frames AFTER the payload; "InternalLoadObject loaded NULL" x3 for 10341556). The
  other three payloads (959->BackpackComponent, 962->Equipment, 967->QuestStorage)
  now land clean — their targets are created by the ch19 open's 5 empty sub-object
  blocks (the Phase D-2 tail-split did its job). THE FIX (LANDED): the sixth entry in
  Ch19StorageExports — (10341556, "ResourceStorageComponent", 0) — registered upfront
  in fragA (the same NoLoad-path form as its five siblings; the tail rides after the
  spawn route so the pawn outer exists and the component creates on first reference).
  The emitter note's "activation 0xB4 -> pending drained -> MergedMesh built" now reads
  as the ResourceStorage activation — the remaining candidate for the body. The
  NULL-load inventory: only the benign transients remain (the pawn guid's early
  pending-outer window, the remote NPC guids, the PS pre-ch5). Suite 433/0/5 GREEN;
  host rebuilt + MD5: Aoc.GameServer.dll=7d1a63bcad9021439fb35f7d8ae362ec (RESTART THE
  HOST). NEXT LIVE RUN GATES: ZERO TargetStorage warnings (all four payloads apply);
  then the body question — if the MergedMesh still doesn't build with all storage
  landed, the next suspects = the phase-in completion (the ClientLoad answer) and the
  gray terrain (the landscape state).

> Updated: 2026-10-15e - PHASE D-2: THE TARGETSTORAGE RACE ROOT-CAUSED AND FIXED — THE
  ch19 TAIL NOW RIDES LATE. THE VISUAL REPORT (r49, the user's): the world = GRAY
  NONSENSICAL TERRAIN + a few random props + A NAMETAG over the player + TWO WEAPONS —
  i.e. the ch19 chain's DATA LANDS (the nametag = the character info; the weapons = the
  983 equip delta) but the BODY never builds. THE ROOT CAUSE (the log + the bytes):
  the ch19 TAIL's ClientReceiveStoragePayload pushes (h108, the ch19-actor = THE PAWN's
  own chain) target the pawn's STORAGE COMPONENTS — decoded from the value heads: 959
  -> BackpackComponent 0x9DCCAA, 962 -> EquipmentComponent 0x9DCCAC, 967 ->
  QuestStorageComponent 0x9DCCAE, 971 -> 0x9DCCB4 — and they arrived while those
  components were still PENDING-OUTER: the chain rides BEFORE the ch4 pawn open, so its
  20 export registrations hit "Missing outer" (the pawn guid unregistered), the
  pending-outer machinery resolved them a dozen frames LATE (the payloads at frame 622;
  OwnerInfoComponent only loaded at 623/634) -> "TargetStorage does not exist on client
  yet! Replication race condition!!!" and the payloads DISCARDED. The SDK signature
  confirms the shape: ClientReceiveStoragePayload(UItemStorageComponent* TargetStorage,
  FItemStorageData). ch6 = A DEAD END: its 123,841-bit region is a middle-fragments
  merge (the export+SNA head fragment was lost to the capture's packet drops; the r41
  "SNA triple" for ch6 was a misparse of the block bits) — unrecoverable verbatim.
  THE FIX (LANDED): AppearanceChainEmitter.BuildChain now returns (Open, Tail) — the
  Open (fragA exports + the region-955 content incl. the morph block) still rides
  BEFORE the first ch4 bunch (the live-proven activation flow: 0xB4 -> pending drained
  -> MergedMesh), and the TAIL (the 25 chSeq-959-983 fragments: the storage payloads +
  the equip delta) rides AFTER THE FULL SPAWN ROUTE (pawn open, possession, the init
  chain) — matching the genuine's own timing (the deltas at pkt#84-#118, long after
  the opens). Same bytes, same chSeqs, only the send order changed. Suite 433/0/5
  GREEN; host rebuilt + MD5: Aoc.GameServer.dll=e8451b05e838a2b92ce97f710e4f0fcb
  (RESTART THE HOST). NEXT LIVE RUN GATES: the "TargetStorage ... Replication race
  condition!!!" warning should be GONE (or fire before the components exist and then
  resolve cleanly); watch whether the storage payloads apply (the backpack/equipment
  fill), whether the body's MergedMesh builds, and the client's phase-in. If the
  warning persists, the next probe = a per-frame timeline of the component
  registrations vs the tail arrival.

> Updated: 2026-10-15d - THE r49 LIVE RUN: THE LOGIN-RESPONSE CLUSTER IS LIVE-PROVEN
  CONSUMED, AND THE r46 HANDLE LIST GETS ITS CORRECTION. THE RUN: zero kills (no
  "Invalid replicated field", no connection close, ~36s in-world, clean exit) — all
  three Phase-D bunches (voice+status h70/h27/h69, ClientSetTime h260, ClientRestart
  h45 + ClientSetCameraMode h50) consumed cleanly. THE DISPATCH PROOF: "AAoCPlayer
  Controller::OnPossession(): OnTriggerAbility attempting to bind redundantly." — NEW
  vs r48: OnPossession FIRED — the ClientRestart (h45, [1][our pawn guid]) dispatched
  and RE-RAN the possession flow (the redundant ability-bind warning = the second
  possession). The client's own chain then ADVANCED: ServerRequestClientLoad sent
  TWICE (it re-asks — waiting for an answer we still don't give), ServerRequestStorage
  Data/ServerClientIsReadyToPhaseIn/ServerSetPvpFlag/ServerShortTimeout/ServerSet
  SpectatorLocation x3 as before; the TargetStorage race warning persists (the storage
  TARGET still doesn't exist — the next slice). The spawn dump = the first 8 bunches
  only (the init cluster rides after its window; the wire verification = the r49 suite's
  bit-exact oracles). THE CORRECTION (the clean whole-capture ch3 decode): h55 appears
  ONCE (a late region) and h56/h57/h60 NEVER ride the ch3 [0][1] path — the r46
  inventory's ClientSetViewTarget(56)/ClientSpawnCameraLensEffect(57)/ClientStart
  OnlineSession(60) were r36-Max-64 read artifacts. CONSEQUENCE: the ServerRequest
  ClientLoad answer does NOT ride a ch3 delta block — hunt it in the [1][1] mid-session
  ROOT-CHAIN payloads, the sub-object blocks (both unharvested), or another channel.
  NEXT SLICE (Phase D-2): (1) the ServerRequestClientLoad answer (the client re-asks —
  the hottest open request), (2) the storage target (the ch6 123,841-bit open at pkt#45
  = the likely ServerRequestStorageData answer; the TargetStorage warning is the
  inventory flow's blocker), (3) the ch19 appearance pushes (its own field space, Max
  109..236). Rollback: AOC_SEND_PC_LOGIN_RESPONSES false.

> Updated: 2026-10-15c - PHASE D SLICE 1 LANDED: THE GENUINE'S LOGIN RESPONSES DECODED AND
  NOW EMITTED BIT-EXACT. THE DECODE (TmpPhaseDResponsesDecode -> Debugging/output/
  phased_responses_decode.txt): the capture reassembles into 449,859 regions (a LONG
  session, hundreds of channels); separating the [0][1] delta blocks from the [1][1]
  mid-session root-chains, the ch3 LOGIN WINDOW walks 26/26 CLEAN under the r36 Max
  plateau 773..1040 — the COMPLETE genuine post-open ch3 RPC inventory. THE GENUINE'S
  RESPONSES (the r48 client sends the same five requests the genuine client did; the
  server answers with these): chSeq 958 = ClientVoiceHandshakeComplete (h70, len 0) +
  ClientEnableNetworkVoice (h27, len 1, value 0) + ClientUpdateMultipleLevelsStreaming
  StatusCompressed (h69, len 3449 — THE STREAMING-STATUS PUSH, the top environment-
  activation candidate); chSeq 959 = h29 + h24 + ClientSetTime (h260, len 130 = [11]
  [i64][double 15061647.0144]); chSeq 992 = ClientRestart (h45, len 129 = [flag 1]
  [128-bit PAWN guid] — the genuine's value decodes to 0x9DCCA2/60/1860730596 = the
  SESSION-FAMILY PAWN, NOT ch4's 0xD30!) + ClientSetCameraMode (h50, len 18); chSeq
  965/966-990/997/998 = ClientReceiveActionbarSlotPayload (h213, 2493b), ClientReceive
  StorageEvent (h236, 1921b x13 ~1/sec), h183 callout (1194b), ClientSendPlayerAtWar
  ToastOnLogin (h257, 4b); ch19's big deltas = the appearance pushes (its own field
  space, Max 109..236). THE DECISIVE NEGATIVE: ch4 (the pawn channel in our model) IS
  SILENT POST-OPEN IN THE CAPTURE — ZERO post-open writes, so NO PHASE-IN RPC EXISTS:
  the client's ServerClientIsReadyToPhaseIn gets NO reply; the client SELF-COMPLETES the
  phase-in once the server's data arrives (the r48 run: it waited with nothing to
  consume). THE BLOCK FORM (verified against ALL genuine blocks: payload sizes
  18/19/3475/156/155/36 EXACT): [0][1] + the block SIP whose FINAL chunk's LAST bit is
  SHARED with the handle write's bit0 (V = 10 handle bits + lenSIP chunks + len).
  WHAT SHIPPED (PcPostOpenPropertyEmitter.WriteRpcBlock + 3 bunch builders, wired in
  NativeConnectSequencer at baseSeq+2..+4 after the HUD RPC, gate
  AOC_SEND_PC_LOGIN_RESPONSES DEFAULT ON, false = the pre-Phase-D route): (1) voice +
  streaming-status (h70/h27/h69, the genuine's 3449-bit status blob verbatim — the same
  spawn-adjacent cells our client streams), (2) ClientSetTime (the genuine's 130-bit
  value), (3) ClientRestart ([1][OUR pawn guid]) + ClientSetCameraMode (the genuine's
  18-bit value). THE ORACLE: three new tests BIT-COMPARE our emitted contents against
  the genuine capture's chSeq 958/959/992 region bytes — ours are BIT-IDENTICAL to the
  real server's traffic except the pawn guid (LoginResponse_VoiceAndStatus_IsBitExact
  WithTheGenuineChSeq958 etc., PcPostOpenPropertyEmitterTests). Suite 432/0/5 GREEN;
  host rebuilt + MD5: Aoc.GameServer.dll=d947105c3fca643730249e66335d8b75 (RESTART THE
  HOST). NEXT LIVE RUN GATES: AOC.log should show the ch3 login-response bunches
  consumed (no Invalid-rep/connection kill), then watch for the client's phase-in
  completing WITHOUT ServerRequestStorageData's TargetStorage race warning improving/
  persisting; the visibility verdict decides the next slice: (a) the storage events
  (h236 1921b + the storage-actor opens — the ch6 123k-bit channel at pkt#45 is the
  likely ServerRequestStorageData answer), (b) the ch19 appearance pushes, (c) the
  h69 blob needing session-specific content. Rollback: AOC_SEND_PC_LOGIN_RESPONSES
  false (no rebuild).

> Updated: 2026-10-15b - THE R48 LIVE RUN: THE ROOT WALK CHAIN IS LIVE-PROVEN END-TO-END --
  PC.PlayerState IS SET ON THE CLIENT. THE WIRE (ClientLogs/aoc_spawn_dump.txt, decoded
  bit-exact): bunch #1 @bit 557 = [1][1]+SIP(345)+[0][Sip(19)][PS guid
  16777220/60/3174109782][Sip(22)][SpawnLocation -777664.5/616578.7/15952.0][Sip(0)] --
  exactly as emitted (RandomHash(16777220) = 3174109782, matching the client's own
  RegisterNetGUID line). THE CONSUMPTION: ZERO Rep errors, zero "Invalid replicated
  field", zero connection kills -- the ch3 open completed as a clean partial window
  (ChSequence 1001) and the client ran in-world ~90s to a normal exit. THE RESOLUTION
  (AOC.log:3050): "FGuidReferences::UpdateUnmappedGUIDs: REMOVED unmapped property:
  Offset: 880, Guid: 16777220/60/3174109782, PropName: PlayerState" -- offset 880 =
  0x370, THE V39-BP FIELD: the root's guid was stored as a pending reference and RESOLVED
  ONTO PC.PlayerState when the ch5 PS actor materialized (the PS channel opened fully:
  RegisterNetGUID_Client -> AoCPlayerStateBP_C_2147478498, SetChannelActor ch5,
  CreateReplicator). THE PHASE-A GATE IS CLOSED: the emulator now delivers the genuine
  open's two load-bearing root values. THE VISIBILITY GAP IS NOW PRECISELY SCOPED --
  IT IS NOT A WIRE BUG: the client completed its ENTIRE login semantic chain and is
  WAITING AT THE PHASE-IN HANDSHAKE. The full client-sent RPC inventory (97 RPCs):
  ServerUpdateLevelVisibility x87 (handled) + ServerUpdateMultipleLevelsVisibility x1
  (handled) + THE UNANSWERED FIVE: ServerSetSpectatorLocation x3, ServerShortTimeout,
  ServerRequestStorageData (the PAWN, 21.4B -- answered by "TargetStorage does not
  exist on client yet! Replication race condition!!!"), ServerAcknowledgePossession,
  ServerRequestClientLoad, ServerClientIsReadyToPhaseIn (3.1B -- THE visibility gate:
  PcSchema's bClientIsReadyToPhaseIn on the pawn's CharacterInformationComponent; the
  client asks, we never answer, the character stays phased-out), ServerSetPvpFlag.
  The handshake ORDER (timestamps): ServerRequestStorageData -> ServerAcknowledgePossession
  -> ServerRequestClientLoad -> ServerClientIsReadyToPhaseIn -> ServerSetPvpFlag -- the
  client's own flow completes; every response is missing. THE PAWN IS ALIVE (anim
  montages loading at frame 550, the NPC relationship warnings at frame 727 -- the
  gameplay code runs); the world initialized (UWorldPartition::Initialize NetMode=Client
  at frame 489). NEXT = PHASE D: decode the GENUINE capture's server responses to these
  five RPCs (the genuine client sent the same chain; the capture carries both directions)
  and emit ours -- starting with ServerRequestClientLoad + ServerClientIsReadyToPhaseIn
  (the phase-in approval that makes the character/world visible).

> Updated: 2026-10-15a - PHASE A COMPLETE: THE GENUINE ROOT BLOB IS FULLY DECODED AS A
  WALK CHAIN, AND OUR OPEN NOW DELIVERS PC.PlayerState. THE IDA DIG (all four functions
  decompiled this round): sub_44E4A40 (the Mode B driver) reads [1 flag bit][slot51 SIP
  -> v47] where v47 = the VISIT-COUNT of the first parent entry to process, then calls
  the walker sub_44E6570; the walker pre-increments a counter per entry VISITED and
  processes ONLY the entry whose count == v47; after each processed entry it reads a
  slot51 status SIP that OVERWRITES v47 (naming the next entry's visit-count); a status
  of 0 ends the walk (driver success iff final v47 == 0 -- our live-proven [0][SIP(0)]
  = "walk zero nodes"). The processed entry's value is read by its FProperty vtable+200
  (SerializeItem) INSIDE sub_44E6B90 -- the entry+28 type-byte switch (4=float, 5/9=
  dword, 6/0x15=byte, 7/0x14=qword, 8=object, 0xA..0x12=3-double vector, 0xC/0xE/0xF/
  0x13=comparators) is the POST-READ identical check, not the read. THE OBJECT
  SERIALIZER = A RAW 128-BIT FIntrepidNetworkGUID, NO FLAG BIT (the guid anchor sits
  exactly at blob bits 71..198). THE GENUINE 519-BIT BLOB DECODES AS A SPARSE CHAIN
  (TmpPcRootChainDecode, every anchor bit-asserted, Debugging/output/p2_root_chain_
  decode.txt): [0][ord 1][54b visit-1 value][s19][PS guid 128b][s22][FVector 192b][s24]
  [64b zero][s52][32b float][s0] = 519 bits EXACT. THE SEGMENT IDENTITIES: visit 19 =
  AController.PlayerState (the guid = 0x9DCC98/60/1860730596 = the session's own PS,
  obj = PC-2 -- the value the genuine sets and we never sent); visit 22 =
  APlayerController.SpawnLocation -- CONFIRMED BY VALUE: its 192-bit segment = 3 raw
  doubles = -777664.5 / 616578.6875 / 15952.0498 = THE EXACT FIXTURE SPAWN COORDS (the
  pawn's SNA MAIN transform); the genuine also names visits 24 (a default-zero u64) and
  52 (a session-specific float 1593462.4) -- both skipped in ours (defaults equivalent).
  Visit 1's 54-bit value (mostly zeros, 4 one-bits) is left undecoded -- 13 candidate
  sub-chains, none with clean serializer widths; the chain may START AT ANY ORDINAL so
  the emitter skips it. THE EMITTER (LANDED): PcV3BlockGenerator's root block now writes
  [flag 0][Sip(19)][128-bit PS guid][Sip(22)][SpawnLocation = profile.SpawnX/Y/Z as 3
  raw doubles][Sip(0)] = 345 bits (was the 9-bit empty changelist) -- the PS guid uses
  the SAME construction as AssignOne/the ch5 PS open (ObjectId=block.PlayerState, srv,
  RandomHash) so the client's FObjectProperty serializer resolves it to our PlayerState
  actor. GATED AOC_SEND_PC_ROOT_STATE, DEFAULT ON; false = the r40 baseline root (instant
  rollback, no rebuild). THE BUNCH MATH: content 804->1140 bits, A/B split unchanged
  (max(exportEnd=3545, payload-1314)), the B bunch stays far under the 7616-bit fragment
  cap. TESTS: full suite 428/0/5 GREEN (the two root tests rewritten:
  GeneratePc_RootBlock_CarriesWalkChain bit-scans the full chain incl. the guid +
  doubles; GeneratePc_RootBlock_GatedOffIsEmptyChangelist pins the rollback form).
  HOST REBUILT + MD5: Aoc.GameServer.dll=6b23d0167d29f9765530d9097f246603 (the host must
  be RESTARTED -- standing stale-host law). NEXT: the live run -- watch AOC.log for the
  ch3 open completing without Rep errors and the PC's PlayerState (+0x370) going
  non-null (the v39 BP set still works for this), then BeginPlay firing; if the chain
  mis-walks, the client logs error 77/Invalid at the root block -- flip
  AOC_SEND_PC_ROOT_STATE false to restore the baseline in one run.

> Updated: 2026-10-14e - P2 ROUND 46: THE DELTA PATH IS RPC-ONLY -- A HARD LAW, THREE LIVE
  RUNS DEEP. THE R46 RUN (h13 = the r45-corrected PlayerState write): the wire form is
  PROVEN PERFECT -- the trace's last FOUND line = idx=0 in the AController [13,17) node
  with eidx=0xD (the client read field 13 EXACTLY as our 13<<1 write intended) -- and the
  client STILL rejected it: "LogRep: ReceivedBunch: Invalid replicated field 13" ->
  Replicator.ReceivedBunch failed -> connection closed -> character select. THE GATE,
  pinned by disasm at 0x3F2FCB1: mov rax,[entry_obj+8]; mov ecx,[rax+10h]; shr rcx,14h;
  test cl,1 -- the resolved FProperty must have bit 0x100000 set in the dword at
  FProperty+0x10, and EVERY FProperty entry we have ever touched fails it (h13 AND h14,
  both AController props). THE DECISIVE CROSS-CHECK: the r36 solver's full inventory of the
  GENUINE capture's post-open ch3 handles = 53, 70, 27, 69, 29, 24, 260, 45, 57, 60, 55,
  56, 16 -- ALL UFunctions (every handle >= 19 in the APlayerController RPC range, or the
  AController fns 15/16). THE GENUINE SERVER NEVER WRITES A PROPERTY THROUGH THE [0][1]
  DELTA PATH. Property values ride the ROOT BLOB (the r41 PreInit ordinal-chain initial
  state), which bypasses this gate entirely. CONSEQUENCES: (1) the PS-link bunch is gated
  OFF again (AOC_SEND_PS_LINK default false; the h13 constant stays -- it is the TRUE index
  and will be needed by the root-blob work); (2) the r36-era "property writes via the delta
  grammar" model is RETIRED -- the delta path carries RPCs only; (3) THE PLAYERSTATE
  REFERENCE MOVES TO PHASE A: replicating the genuine's 519-bit root blob (the r41
  skeleton: [flag 0][ordinal 1][62 bits of initial property values][the 128-bit PS guid]
  [~320 more bits]) -- the per-property serializer sweep plus the v45 map's class/property
  order IS the Phase A opening, exactly as GRAMMAR_PARITY_PLAN.md scoped it. Tests 11/11
  green; host rebuilt + MD5-verified; the next run returns to the r40 baseline.

> Updated: 2026-10-14d - P2 ROUND 45 COMPLETE: THE TRUE FIELD SPACE IS DUMPED, THE PLAYERSTATE
  HANDLE IS PINNED AT 13, AND THE R43 KILL IS FULLY EXPLAINED. THE V45 RUN (the host properly
  restarted -- the console shows no PS-link line and the AOC.log has ZERO invalid-field hits;
  the client rode the clean r40 baseline): the three builder BPs logged 221 property entries
  + 1211 UFunction entries + all 1211 function names + 32 list lines -- the full field space
  of every class chain that processed a block, decoded offline by
  Debugging/v45_decode_field_space.py -> Debugging/output/v45_field_space_map.txt.
  THE MAP (the PC chain): AActor [0,13) (13 props) -> AController [13,17) (2 props +
  ClientSetLocation(15)/ClientSetRotation(16)) -> APlayerController [17,98) (2 props +
  79 fns, alphabetically: ClientRestart and friends; live-verified h45/h53 sit here) ->
  AAoCPlayerController [98,1025) -> the BP class [1025,1031) (6 entries; Max = 1032).
  THE R43/R44 DEATH FULLY EXPLAINED (trace + IDA, both directions): the "LogRep:
  ReceivedBunch: Invalid replicated field 14" message lives at sub_3F2F820's TAIL GATE --
  when a resolved entry's FProperty flags lack 0x100000 (CPF_Net), v25 is zeroed, the
  "invalid field" log fires, and the function returns 0 -> Replicator.ReceivedBunch failed
  -> connection close. The v44 trace PROVES the h14 write RESOLVED (the FOUND line: idx=1,
  node start=13, eidx=14 -- the AController [13,17) node!) -- 14 is a valid handle whose
  property lacks the Net flag. Per PcSchema's flags: PlayerState=true, Pawn=false ->
  h13 = PlayerState (passes the gate into the SOFT-FAIL sub_44E4620 apply path, where a bad
  value parse is flagged and the loop continues -- no connection risk), h14 = Pawn (the
  r43 killer). THE FIX LANDED: PlayerStateHandle 14 -> 13 (written 13<<1 = 26; bit0 = 0
  so the shared SIP(155) envelope still holds; the early-stop simulation test asserts the
  client reads 13), and AOC_SEND_PS_LINK flips DEFAULT ON (safe by analysis: the fatal gate
  is behind us; retained as an emergency OFF switch). Focused tests 11/11 green; host
  rebuilt + MD5-verified. NEXT LIVE RUN (defaults, no gates): watch (1) the v45 FOUND line
  idx=0 in the [13,17) node (h13 resolving), (2) no "Invalid replicated field", (3) the PC's
  PlayerState pointer populating (the live object reader / the BEGINPLAY line's ps={}),
  (4) BeginPlay at 0x6A8D2C0 firing -- the prize. OPEN ANOMALY (standing): the PS replicator
  (AoCPlayerStateBP) still NEVER fires the field-loop LIST BP -- its sub_1637400 lookup may
  fail or its open content never reaches the field loop; needs a dedicated look.
  TOOLING NOTE: the property entries' NAMES are absent from the trace (the builder's parent
  node +8 = the FProperty POINTER, not the inline FName -- the v45 name field logged the
  pointer); the SDK schemas supply the names by declaration order; a future v46 could log
  the FProperty's FName via a nested read if ever needed.

> Updated: 2026-10-14c - THE V44 RUN: THE CAPTURE SUCCEEDED DESPITE THE EARLY EXIT -- AND THE
  STALE-HOST TRAP BIT AGAIN. THE RUN DIED THE SAME WAY AS r43 (the server console still
  shows the PlayerState-link bunch -- the standing host process predates the r43 gate
  rebuild; note "ClientKey=3": that host had already served 3 logins before the gate
  landed -- the run-12 stale-binary law applies to long-lived host processes). THE HOST
  MUST BE RESTARTED before the next run; the on-disk binary is verified current.
  THE CAPTURE ITSELF: everything we needed logged BEFORE the PS-link bunch killed the
  connection -- 33 LIST lines (10 distinct replicator heads) + 12 FOUND anchors. THE
  DECODE (the 8-byte reads: the LOW dword = the field at the offset): (1) THE NODE CHAIN
  = THE CLASS HIERARCHY: sub_1637460 recurses into the FRepLayout's parent (a2+96) and
  sets child.start = parent.start + parent.count -- the most-derived class's node is the
  HEAD at the TOP of the handle space, the ancestor classes stack below, the root class
  starts at 0. (2) THE PC: head node = [1025,1031) count 6 (the BP class's own entries),
  so the handle-read Max = head.start+1+head.count = 1032 -- INSIDE the r36 solver's
  clean window [773,1040], closing that question. (3) The [17,98) node (start 17, count
  81 -- the r39 finding) = an ancestor class segment: h45 ClientRestart resolved at
  idx=28, h53 ClientSetHUD at idx=36 (FOUND anchors, eidx +8 = the ABSOLUTE handle 45/53
  -- the entry layout = {+0 obj (FProperty | UFunction<<1), +8 absolute handle, +C name
  hash, +10 byte}). (4) The pawn: head [193,197), second node [84,193) count 109;
  handle 108 resolved 4x (a UFunction). (5) StatsComponent resolved handles 3,5,6,10;
  BaseCharacterInfo handle 28 -- the components' field loops resolve multiple properties.
  (6) THE PS REPLICATOR (AoCPlayerStateBP) NEVER FIRED THE LIST BP -- its sub_1637400
  lookup may fail or its open never reaches the field loop; a data point to watch.
  (7) The HOLE BP stayed SILENT: the "Invalid replicated field 14" check is a DIFFERENT
  site (not the walk-exhaust branch). THE V45 UPGRADE -- THE FULL MAP FROM LOGS ALONE:
  Debugging/x64_bp_setup_v45_field_space_dump.dd64 adds three BPs INSIDE the builder
  (sub_1637460's property-insert complete @0x1637813 [rbx=entry, r12=obj, rdi=node],
  the function-insert complete @0x1637A24 [r14=entry, r12d=handle, r13d=hash], and the
  UFunction name-read @0x163788F [rbx=untagged UFunction, [rbx+18]=FName]) -- one line
  per entry as the list is built (once per class chain, cached), so a single login dumps
  EVERY class's full handle->(property|function, FName) table into the log, immune to
  early exits. The offline decoder Debugging/v45_decode_field_space.py joins the lines,
  resolves FNames via the dictionary, and writes
  Debugging/output/v45_field_space_map.txt. NEXT RUN: restart the host, load v45, log in
  with default args, save the log soon after login, run the decoder -- the true
  PlayerState handle and the whole field space fall out offline.

> Updated: 2026-10-14b - THE V44 SEGMENT-TABLE CAPTURE SCRIPT IS STAGED (Phase B's instrument):
  Debugging/x64_bp_setup_v44_segment_table_capture.dd64 -- four module-relative BPs, all
  log-only (breakCondition 0, silent false, fastResume false, the v39-proven format):
  (A) 0x3F2DC60 sub_3F2DC60 ENTRY: rdx = the channel ACTOR (identifies the replicator; the
  PC's = the CreateReplicator log's AoCPlayerControllerBP_C pointer), r8 = the SEGMENT LIST
  HEAD -- logs the head node inline (start/count/entries/next). Fires per field-loop call on
  every channel, so ONE RUN captures the head of every replicator that processes a block
  (PC ch3, appearance ch19, pawn ch4, PS ch5, world ch14, terrain ch114). (B) 0x3F2E174 the
  FOUND store, enhanced vs v39 with the entry's idx/hash words and the node's ENTRIES
  pointer. (C) 0x3F2E183 the HOLE branch (expect silent with the PS-link gated off). (D)
  0x6A8D2C0 BeginPlay (the standing gate signal). THE RUN: load in x64dbg, run the client,
  log in with DEFAULT args (the PS-link is off -- the session behaves like r40); the spawn
  route logs the PC's LIST + FOUND idx=45/53 lines within seconds of reaching the world --
  SAVE THE LOG SOON (the x64dbg log buffer is a ring; the ch114/ch14 world traffic keeps
  firing BP A). With the client sitting in-world and the MCP bridge up, the walk is
  interactive: from the logged head, read nodes (+0/+8/+0x20/+0x28) via the x64dbg MCP, then
  count x 24-byte entries, resolve each entry's object to its FName (UObject +0x18 ->
  fname_dictionary.tsv), and produce the TRUE handle->(FProperty|UFunction, name) map for
  every replicator. That map unblocks the PS-link (the true PlayerState handle), every
  future property write (Phase C's spine), and retires the SDK-ordinal assumption that the
  r43 run disproved.

> Updated: 2026-10-14a - P2 ROUND 43: THE PS-LINK LIVE RUN = A CLEAN NEGATIVE RESULT, AND A
  NEW HARD LAW. THE USER'S RUN: the client DISCONNECTED before the gameworld and returned to
  character select. THE VERBATIM CHAIN (AOC.log frame 690): "Received: Channel[3]. Seq 683"
  (the PS-link bunch) -> "LogRep: ReceivedBunch: INVALID REPLICATED FIELD 14 in
  AoCPlayerControllerBP_C" -> "UActorChannel::ProcessBunch: Replicator.ReceivedBunch failed.
  Closing connection." -> UNetConnection::Close (Result=ObjectReplicatorReceivedBunchFail)
  -> "Network Failure: Your connection to the host has been lost" -> the character-lobby
  travel. THE WIRE FORM IS PROVEN CORRECT: the client read field 14 EXACTLY as our 14<<1
  write intended (the r36 handle rule holds for property writes too) -- the failure is the
  FIELD INDEX, not the encoding. TWO HARD CORRECTIONS: (1) THE CLIENT'S WIRE FIELD SPACE IS
  NOT THE SDK PROPERTY-ORDINAL SPACE: PcSchema's Prop(14, "PlayerState") is the SDK/RepLayout
  declaration ordinal; the client's live field space has ClientRestart=45 and
  ClientSetHUD=53 (live-proven) and NO valid field 14 -- the true PlayerState index is
  UNKNOWN until the Phase-B live segment-table dump. (2) AN INVALID REPLICATED FIELD IS
  FATAL, NOT BENIGN: "Invalid replicated field" -> Replicator.ReceivedBunch failed -> THE
  CONNECTION CLOSES. The r36-era model ("a failed handle resolution just logs and
  continues" -- derived from the r24 h7 hole) is SUPERSEDED: unresolved/invalid fields in
  property writes kill the connection. EVERY property-write experiment must go through the
  segment-table dump first. THE REST OF THE RUN WAS THE HEALTHIEST YET: the possession
  processed AND the client sent ServerAcknowledgePossession (173 bits) + ServerRequestStorageData
  (201 bits) at frame 690, the HUD exports + HUD-setup RPC processed clean (the SanityCheckExport
  "Package type mismatch" warning on BP_AOCHUD remains, non-fatal), the appearance chain + WP
  streaming + terrain all landed -- the ONLY fatal step was the PS-link bunch. THE FIX: the
  PS-link is gated behind AOC_SEND_PS_LINK (DEFAULT OFF; also requires AOC_SEND_PC_INIT_CHAIN);
  the emitter machinery stays (it is byte-correct), the handle constant awaits the true index.
  Suite: WorldSim route count reverted to +2 (the gate defaults off), 17/17 focused green,
  host rebuilt + MD5-verified. NEXT: the Phase-B segment-table dump on the next live run --
  a .dd64 that walks the PC replicator's segment list at Replicator+528 and logs every entry's
  index + object + FName, resolving the TRUE handle space (the r39 v39 FOUND BP at 0x3F2E174
  fires only for RESOLVED handles; the full-table dump needs the walk) -- then re-emit the
  PS-link with the real index.

> Updated: 2026-10-13e - P2 ROUND 42: THE PLAYERSTATE-LINK EMITTER IS BACK ON THE WIRE (the
  r41 payload applied) + THE GRAMMAR PARITY PLAN. THE LOG REVIEW of the user's run (the
  r38b build, no new emitter -- "no visual change" was expected): ZERO hard errors (all 22
  ReceiveNetGUIDBunch hits are the normal per-bunch export reads), the full replicator
  family spawns (PC, pawn x2, PlayerState, Character, BaseCharacterInfo, CombatInfo,
  OwnerInfo, Ability/Stats/Alignment/ResourceStorage components, Guard + Goblin NPCs), and
  THE NEW FRONTIER IS SEMANTIC: the client SENT ServerRequestStorageData (frame 582),
  ServerAcknowledgePossession (583), then 30s later ServerClientIsReadyToPhaseIn -- and the
  server answers NONE of them (no handlers, not even in RPCTable). The client told us it is
  WAITING AT THE PHASE-IN GATE. Minor: SanityCheckExport "Package type mismatch" warning on
  the BP_AOCHUD package registration (the class still loads + MyHUD was live-verified
  earlier; non-blocking, fix in the export-schema pass). THE EMITTER: the r24 PS-link
  retirement is SUPERSEDED -- it failed because it wrote RAW handle 14 (the client read
  14>>1 = 7 = a hole) BEFORE the r36 handle rule existed; the correct write is 14<<1 = 28,
  and PcSchema's SDK-derived field space already had PlayerState at handle 14. BuildPsLink
  Content/Bunch (PcPostOpenPropertyEmitter) = the live-proven HUD-RPC shape exactly
  ([0][1]+SIP(155) + [14<<1 write][SIP(129)][1][128-bit PS guid], the PS guid minted
  identically to the ch5 PS open's SNA), routed on ch3 at baseSeq+2 after the HUD pair
  (AOC_SEND_PC_INIT_CHAIN, default on). The early-stop simulation test proves the client
  reads handle 14 from our bits; the block walks CLEAN (155b payload) under the client
  reader. TESTS: +2 PS-link facts green; WorldSim route count 9 -> 10; the stale
  LiveDump_PcBunch_WalksUnderClientGrammar (it still demanded the pre-r31 4-component
  topology and only passed via false-positive offsets in the export bytes) now asserts the
  CURRENT genuine shape: exactly [ActorRootRepLayout][gm-commands DynamicSubObject] in the
  partial-final tail. SUITE 426/0/5 GREEN; host rebuilt + MD5-verified. THE PLAN: the user
  asked to stop cycling on small fixes and scope full grammar parity ->
  docs/GRAMMAR_PARITY_PLAN.md: the L0-L7 layer inventory (L0 transport through L4 actor
  streams DONE and live-proven; L5 the per-property serializer layer MISSING (r41's
  discovery); L6 class schemas/segment tables PARTIAL (the SDK schemas exist, the segment
  numbering is only pinned for h45/h53); L7 semantic flows OPEN (the phase-in/storage RPCs
  the client just invoked)), the measurable done-gates (G1 read parity = every genuine
  bunch decodes to zero residual; G2 write parity = BitDiff byte-exact; G3 live = BeginPlay
  + visible pawn), and Phases A-D (A: one IDA sweep over the ~20 serializer types, exit =
  the 519-bit root blob decodes fully; B: the segment-table live dump cross-checking the
  schemas -- the h14 PS-link bunch is the first live probe, watch the 0x3F2E174 FOUND BP
  fire at idx=14; C: the generative spine rebuild -- BuildDelta/PropertyEmitter stubs
  replaced by schema-driven writes, the PS-link becomes WriteProperty(PC,"PlayerState",guid);
  D: the semantic flows from the capture, starting with the phase-in gate). NEXT LIVE RUN:
  watch (1) the FOUND BP at 0x3F2E174 firing idx=14 (the handle resolves), (2) any
  "GetFromIndex failed"-style line (it does not), (3) whether the PC's PlayerState ref
  populates (the user's live object reader) and BeginPlay (0x6A8D2C0) fires.

> Updated: 2026-10-13d - P2 ROUND 41: THE GENUINE ROOT BLOCK DECODED STRUCTURALLY -- AND IT
  CARRIES THE PLAYERSTATE REFERENCE WE NEVER SEND. The dig: the genuine ch3 open's [1][1] root
  block (519-bit payload, chSeq 954/955) vs our 9-bit root = the isolated content gap (the
  open's budget closes to the bit: SNA 508 + root 537 + ONE gm-commands sub-object 269 = 1314;
  we already emit the same shape except the root's 510 extra bits). THE PRELUDE (IDA,
  sub_44E4A40 Mode B decompiled): [1 flag bit][slot51 SIP -> v47] where v47 = the 1-BASED
  ORDINAL of the FRepLayout parent node the walker (sub_44E6570) must process; the walker
  walks the in-memory node table and ONLY the node whose pre-incremented counter == v47 is
  processed; per-node status SIPs OVERWRITE v47, and PreInit returns success iff the FINAL
  status == 0. Our live-proven 9-bit form [0][SIP(0)] = "walk zero nodes" -- now fully
  explained. THE REMAINDER IS NOT THE FIELD GRAMMAR: the round-40 conclusion ("the 519-bit
  payload uses the changelist grammar") is SUPERSEDED twice over -- (a) the sub_44E55B0
  [SIP handle][SIP subLen] pairs form belongs to MODE A (via sub_44E5420), not our Mode B
  connection (the r39 trace proves Mode B: the 0x3F2E174 FOUND store fired); (b) a brute-force
  of the [handle][len][value] field grammar from EVERY start 9..48 under every Max 8..4000
  finds ZERO clean walks. THE ACTUAL CONSUMER (IDA, sub_44E6B90's top): the processed node's
  FProperty serializer via vtable+200 (SerializeItem) READS THE PROPERTY VALUES FROM THE WIRE
  into the actor's live data -- the type-byte switch previously mapped as "the leaf reader" is
  the post-read IDENTICAL check (compare received vs shadow), NOT the read. So the ~494-bit
  remainder = node 0's SERIALIZED INITIAL PROPERTY STATE (per-property serializers), and
  ProcessBunch (sub_3F2A2A0) proves the root block MUST succeed: in Mode B a sub_3F2F820
  return 0 -> error 77 + the WHOLE block loop aborts (the gm-commands block would never
  parse -- it does in the genuine, so the genuine's root block succeeds and the walker
  consumed the full payload). THE BLOB SKELETON (the guid-anchor sweep, TmpPcRootChangelist
  -> Debugging/output/p2_root_changelist_decode.txt): bits 9..70 = 62 bits of small property
  values; bits 71..198 = A RAW 128-BIT FIntrepidNetworkGUID (objLo,objHi,srv,rnd -- the same
  wire order as the SNA/sub-object/RPC-param guids): obj=0x9DCC98, srv=60, rnd=1860730596 --
  THE GENUINE SESSION'S OWN FAMILY (PC actor=0x9DCC9A, gm-commands=0x9DCC9C, pawn=0xD30, all
  srv=60/rnd=1860730596) and obj = PC-2 => almost certainly THE PLAYERSTATE (stock UE spawns
  the PS before the PC). bits 199..519 = 320 more bits of non-object values (secondary
  sweeps: NO other session refs, NO asset-class refs). THE HEADLINE: THE GENUINE OPEN SETS
  PC.PlayerState IN THE ROOT'S INITIAL STATE -- WE NEVER SEND IT (the old round-24 PS-link
  emitter used a wrong handle and was retired in round 36). A PC with a NULL PlayerState is
  the leading candidate for the dead BeginPlay chain. THE STRATEGIC PIVOT: replicating the
  full 494-bit blob needs every per-property serializer form x the PC's whole RepLayout --
  but the load-bearing piece (the PS ref) can instead ride the PROVEN post-open delta-block
  field grammar ([handle][len][value], the r36 machinery) IF we find the PlayerState FProperty's
  segment-list handle: hunt via the SDK's PC class property order or a live segment-table
  dump (.dd64) on the next run. ALSO: the genuine capture's ch5 open (the channel we model as
  "the PS channel") actually carries a REMOTE player's PlayerState (obj 0x9262A, srv=61,
  rnd=961225289 -- a different server's family; srv=53 players exist too) -- our own PS never
  appeared as an open window in the capture; the family inventory is in the decode output.

> Updated: 2026-10-13c - P2 ROUND 38b: THE R39 REGRESSION DECODED AND FIXED (the export-per-bunch
  law). THE LIVE RESULT: the client entered the world but NO PC/pawn/PS spawned (the
  regression the user reported); the log showed the partial form landed everywhere
  ("Bunch Create 3/5: bPartial: 1, bPartialInitial: 1") but the ch3 open DIED at its export
  section: "ReceiveNetGUIDBunch 3 NetGUIDs -> InternalLoadObject: Failed to load path name
  -> InBunch.IsError() after ReceiveNetGUIDBunch -> UChannel::ReceivedRawBunch:
  Bunch.IsError()... ChIndex: 3" -- THE CHANNEL POISONED. THE MECHANISM: the client reads the
  EXPORT SECTION PER BUNCH (ReceiveNetGUIDBunch at each bunch's content head); the round-38
  73% split landed MID-EXPORT (the PC's exports are ~85% of the payload) -> a truncated
  export entry -> the bunch error. THE FIX: the split now lands AT-OR-AFTER the export
  section's end, computed with the canonical StripExportSection walk, with the genuine's
  ~1314-bit final-tail as the floor: max(exportEnd, payloadBits - 1314). THE BONUS
  DISCOVERY: the PC's export section (GM-chain form) measures EXACTLY 3545 bits = THE
  GENUINE chSeq-954's OWN SIZE -- the genuine's 954 = THE EXPORTS-ONLY partial-initial
  bunch and the 955 = THE CONTENT (the region decode's "exportBits=3545 contentBits=1314"
  now fully explained!) -- the new split reproduces the genuine's exact A=exports /
  B=content boundary. THE PS: exports 2433 / content 388, the same rule.

> Updated: 2026-10-13b - P2 ROUND 38: THE BEGINPLAY ROOT CAUSE FOUND AND FIXED -- THE PC/PS
  OPENS MUST BE PARTIAL WINDOWS. THE V39 RUN (the user's BPs + the live MCP reads): (1) the
  FOUND-entry BP fired; the HOLE BP = SILENT (the h53 fix holds); the BeginPlay BP = 0 HITS --
  re-proving the PC's BeginPlay NEVER RUNS. (2) THE LIVE FNAME RESOLUTION: h45's UFunction FName
  0xBF8E = 49038 = ClientRestart and h53's = 0xBFFA = 49146 = CLIENTSETHUD (the pool = stable
  across sessions, resolved via the fname dictionary) -- the round-36 "HUD-setup RPC" = literally
  ClientSetHUD(BP_AOCHUD_C). (3) THE LIVE RE-ENTRY READS (the user backed out + re-entered;
  the new PC 0x200C3C2C010): MyHUD (+0x450) = NON-NULL -- THE HUD ACTOR NOW SPAWNS; Pawn +
  AcknowledgedPawn set; PlayerState (+0x370) = still NULL. (4) THE SMOKING GUN: the client's
  "Bunch Create" lines -- OUR ch3 open: "bPartial: 0, bPartialInitial: 0, bPartialFinal: 0";
  the GENUINE replay: ch3/ch4/ch5 ALL "bPartial: 1, bPartialInitial: 1, bPartialFinal: 0" +
  cont-final continuations. OUR ch4 (pawn) + ch19 (appearance) + ch14/114 (NPCs) were already
  partial -- AND EXACTLY THOSE ACTORS RUN THEIR GAMEPLAY CODE (the NPC relationship warnings!)
  while the PC (BeginPlay 0 hits since round 30) and the PS never begin play. THE CLIENT'S
  POSTNETINIT/BEGINPLAY PATH FIRES ONLY WHEN THE OPEN'S PARTIAL WINDOW CLOSES -- our non-partial
  PC/PS opens starve the entire init chain (BeginPlay -> IntrepidInitialize ->
  RequestInitializeCharacter), the HUD widget rendering, and the character visibility.
  THE FIX (LANDED): the PC open = a 2-bunch partial window (BuildBunch = partial-initial
  73% + BuildOpenFinalBunch = the partial-cont FINAL remainder, the genuine 954/955 split);
  the PS open = the same pair on ch5 (BuildPlayerStateSpawn/BuildPlayerStateFinal); the
  ch3 sequence shifts: possession +1->+2, NameUpdate +2->+3, the init-chain baseSeq +1 more;
  the routed labels updated. TESTS: WorldSimTests/ActorBuilderTests updated for the +2
  bunches (8 non-empty in the sequence). THE TEST-FIX SUB-ROUND (the 9 initially-failing
  tests, all test-side): the possession seq assert +1->+2; NameUpdate expected seqs +2->+3
  (5 sites); AllBunches 6->8; the WireTail walk = now the IDA ContentBlockReader on the
  payload (the old hand-rolled walker had a latent block-grammar mismatch the slack-window
  bunch reader hid) AND skips the EXPORT SECTION FIRST -- the "payload" = [export section]
  [SNA][tail][blocks] (the exports ride the CONTENT stream, NOT the bunch header!); the PS
  guid search = the MERGED A+B stream (the PS export section is so large the SNA lands past
  the 73% split -- the guid lives in the FINAL bunch; the client's merge = concatenation so
  the wire form was always right). FULL SUITE 423/0/5 GREEN; host rebuilt 2026-10-13 12:07.
  NEXT LIVE RUN GATES: the client's "Bunch Create 3/5: bPartial: 1,
  bPartialInitial: 1" in AOC.log; THE PRIZE = the PC's BeginPlay BP FIRES (0x6A8D2C0) ->
  the IntrepidInitialize chain -> the HUD VISIBLE + the pawn mesh + PlayerState set by the
  game's own flow.

> Updated: 2026-10-13 - P2 ROUND 37: THE HUD-SETUP RPC BUNCH CONSUMED CLEANLY (the first
  [0][1] field entry the client processes with ZERO errors). THE LIVE RESULT: ch3 seq 573
  (BP_AOCHUD exports) + seq 574 (the HUD-setup RPC) both received; the log shows the client
  resolved our BP_AOCHUD_C guid through the NetGUID cache and "InternalLoadObject loaded
  BlueprintGeneratedClass /Game/UI/Widgets/BP_AOCHUD.BP_AOCHUD_C ... UPackageMapClient::
  SerializeObject Serialized Object ... as <5884483732493103121>" - the h53 entry's object
  value consumed exactly like the genuine chSeq-956. ZERO LogNet warnings/errors in the
  WHOLE session (the first fully-clean run). The client re-sent ServerAcknowledgePossession +
  ServerRequestClientLoad; the AoC gameplay code now logs (LogAoC_Inventory "TargetStorage
  does not exist on client yet! Replication race condition!!!", the NPC relationship
  warnings) - the game logic is executing deeper than ever. STILL NO HUD: h53's silent
  object-value consumption = consistent with a PROPERTY SET (an HUDClass-ish field now set
  on the PC) rather than an RPC - the actual HUD CREATION plausibly gates behind the init
  chain (BeginPlay->IntrepidInitialize), which still never fires; PlayerState = NULL remains
  the prime BeginPlay blocker candidate. NEXT (v39, Debugging/x64_bp_setup_v39_segment_table
  .dd64): the segment-table dump - BPs at 0x3F2E174 (FOUND: rdx = the resolved 24b entry,
  [rdx] = FProperty* or UFunction|1 - THE prop-vs-RPC answer for h53, rbx = the containing
  node), 0x3F2E183 (the walk-exhausted hole - expect SILENT), and 0x6A8D2C0 (BeginPlay
  entry: dump PC +0x370 PlayerState / +0x3A8 Pawn / +0x450 MyHUD live). The ENTRY node ptr
  seeds a manual post-session chain walk (the entries + FName resolution = the full handle
  table = PlayerState's true handle) while the client idles in-world.

> Updated: 2026-10-12g - P2 ROUND 36: THE FIELD-READER GRAMMAR CRACKED (client-exact; the
  r24 PS-link failure DECODED). THE LIVE RESULT FIRST: the PS-link bunch (ch3 seq 491, 173b)
  reached the client's field reader (ReadFieldHeaderAndPayload) and failed with
  "GetFromIndex failed / Error reading payload OutField: NULL" - the wire handle did not
  resolve in the per-replicator segment list; the HUD class exports bunch (seq 492) landed
  CLEANLY (BP_AOCHUD + BP_AOCHUD_C registered, checksum 0; one benign SanityCheckExport
  "Package type mismatch" warning), the client SENT ServerAcknowledgePossession +
  ServerRequestClientLoad, and pawn/PS/GlobalGMCommands replicators all existed. IDA GROUND
  TRUTH (DB-stable 0x3F region): sub_3F2F820 = the [0][1] delta-block field loop; it calls
  sub_3F2DC60 (ReadPropertyChangeHeader) per entry; Mode B reads the HANDLE via slot50 =
  sub_14F5520 - AN EARLY-STOP BOUNDED SerializeInt (bits LSB-first, stop once
  mask*2+value >= Max; Max = headSegment.start+count+1) - NOT fixed-width; NumPayloadBits =
  slot51 = sub_14F5750 (8-bit chunks, 7 value bits + bit0 continuation, max 5); the handle
  walks a per-replicator SEGMENT LIST (sub_1637400/46/60: a map on Replicator+528 keyed by
  the channel's FRepLayout at +0x70, built recursively via layout+96 = one 208b node per
  class: [+0 start][+8 next][+32 entries(24b)][+40 count]; entry = {ptr, index, hash, byte},
  ptr|1 = UFunction -> ReceivedRPC (sub_3F33E80), plain ptr = FProperty -> the cmd-reader
  (sub_44E4620)). WriteSerializeIntFull IS WRONG FOR HANDLES (the writer's own doc already
  said so) - the write must be the early-exit WriteSerializeInt. THE SOLVER
  (TmpPcFieldReaderSolve -> Debugging/output/p2_field_reader_solve.txt): brute-forcing the
  client-exact reads over ALL genuine ch3 windows (956/958/959/992/997/998) gives a UNIQUE
  clean Max window [773,1040] with EVERY handle exactly 10 bits: 956 h=53 len=129; 958
  h=70/0, h=27/1, h=69/3449; 959 h=29/0, h=24/33, h=260/130; 992 (POSSESSION) h=45 len=129
  (= CLIENTRESTART - its param = 1 export bit + the 128-bit pawn guid = exactly our
  possession form), then h=50/18, h=16/21 (a PROPERTY write - [0][1] blocks carry BOTH RPC
  calls and property writes); 997 h=183/1194; 998 h=257/4. THE POSSESSION'S "90" = AN
  ACCIDENTAL EXACT REPRODUCTION: the block SIP eats the 11-bit write's LSB (0), and the
  remaining bits 101101 0000 read back as 45 under the client's early stop - our full-2048
  write of 90 reproduces the genuine's 10-bit early-stop form of 45 bit-for-bit. THE CLEAN
  RULE: the client's handle = the WRITTEN VALUE >> 1 (the block SIP eats the write's bit 0;
  90->45 ClientRestart, 106->53, 14->7 - all mechanically verified). OUR PS-LINK ("handle
  14") READS BACK AS h=7 - BELOW THE SPACE'S LOW BOUNDARY (h7 = a hole: the walk exhausts =
  the live GetFromIndex failure; the genuine's lowest observed valid handle = 16) - the
  "h14 PlayerState" of the round-31 decode was a 6-bit fixed-width MISREAD of a 10-bit
  early-stop space.
  THE EMITTER SHIPPED (this round): (1) the HUD-SETUP RPC - the genuine chSeq-956 [0][1]
  entry = [h53][len 129][1][128-bit BP_AOCHUD_C guid] (the guid decoded to 8463636446363390223
  = BP_AOCHUD_C, the export-registered class!) - the client-RPC call that CREATES the HUD;
  our round-32 exports bunch only REGISTERED the class. PcPostOpenPropertyEmitter now emits
  it after the exports bunch (write 106 -> the client reads 53; the solver: CLEAN at Max 593
  and 1077, entry h53/len129, bit-faithful to the genuine). (2) the round-35 PS-link bunch =
  RETIRED from the sequencer (its h7 = a hole + the Error-reading-payload noise; returns
  with the true handle). The 959 blk2 ([h260][len 130] an object-ish value) = the PS-link
  candidate - its value's inner form did NOT decode as a plain session guid (no srv=60 at
  any alignment) - queued for the live dump. The segment space = per class [props
  with cmd-span holes (structs/arrays), then NetClient funcs] base-first: ClientRestart =
  45 fits [AActor 11-13 props, AController 2 props (PlayerState is its #0!), APC 3 props +
  53 NetClient funcs at [18,71) with CR at idx 27]; the csv (full_chain.csv, the LIVE chain
  dump) gives the per-class function lists in real order with flags (0x1000000 = NetClient
  family; CR flags 0x10202C2). REMAINING FOR THE EMITTER REWRITE: the exact handle table
  (PlayerState's true handle - AController's prop #0 lands around h=11-17; bReplicates =
  an AActor prop) - derivable offline from the SDK cmd-spans, DEFINITIVE via the live
  segment dump (BP at the range-walk 0x3F2E153 logging the node chain + entries). The
  2026-10-12f entry's "two genuine modes" (6-bit max-37 vs 11-bit 2048) is SUPERSEDED: one
  early-stop space, one Max, 10-bit handles throughout; the "handle 14" transcription is
  RETIRED.

> Updated: 2026-10-12f - P2 ROUND 35: THE PC.PLAYERSTATE LINK EMITTER LANDED (the first piece of
>   the post-open property layer; AOC_SEND_PC_INIT_CHAIN). THE GRAMMAR SETTLED first:
>   TmpPossessionGrammarCompare parsed the GENUINE chSeq-992 possession bunch with the repo
>   reader = [0][1]+SIP(155)+155b (consumed 173), and OUR possession parses IDENTICALLY -
>   byte-identical through the envelope + handle + length region (50 leading bits), diverging
>   only in the guid VALUE bytes. THE POSSESSION'S 17-BIT CONSTANT = THE PROVEN FORM (its
>   1-bit overlap quirk = part of it); the genuine 958 blocks use 6-bit handles (max 37)
>   while the possession uses 11-bit (max 2048) - two genuine modes; ours = the live-proven
>   2048 mode throughout. THE EMITTER (PcPostOpenPropertyEmitter): the PlayerState link
>   (handle 14 = the PcSchema-consistent handle the genuine's 958 block decoded) in the
>   POSSESSION'S EXACT SHAPE (the shared envelope + SerializeIntFull(14, 2048) + SIP(129) +
>   export + the PS's minted guid) - the value = the full 128-bit form (the same
>   SerializeObject reading as the possession's Pawn; the genuine's 32-bit short form = the
>   other legal reading). bReplicates (h6) DEFERRED: the Bool value encoding inside this
>   block form = not yet derived from a proven sample (the genuine's 18-bit h6 payload uses
>   the 6-bit-handle mode) - PlayerState is the load-bearing link (the round-34 live read:
>   PlayerState=NULL vs Pawn/AcknowledgedPawn SET). THE ROUTING: [possession pc+1][NameUpdate
>   pc+2 when minimal][PlayerState pc+2/3][HUD pc+3/4] - strictly increasing (the client drops
>   out-of-order reliable bunches). TESTS: 2 new PcPostOpenPropertyEmitterTests (the content =
>   the possession's exact bit count + the reader parses [0][1] 155b consumed-all + the PS
>   guid present + handle 14 reads at bit 17; the bunch wraps it cleanly - locate-by-scan) +
>   WorldSimTests updated (the routed set = +2); FULL SUITE 422/0/5; host rebuilt 2026-10-12
>   20:40. NEXT (the live run): the gate = PC.PlayerState != NULL (the live read at +0x370)
>   + the IntrepidInitialize/RequestInitializeCharacter prints + the invoker BP (RVA
>   0x37881F0). If the link lands but the event still absent: the next layers = the
>   bReplicates Bool encoding dig, the 958/959 remaining fields, the callout FastArray.
> Updated: 2026-10-12e - P2 ROUND 34 (LIVE FIELD-LEVEL READS): THE MISSING LAYER = THE POST-OPEN
>   PC PROPERTY CONTENT, NOW PROVEN AT THE FIELD LEVEL. The live PC (0x19657258020, the fresh
>   session; the offsets = the user's runtime UE5CEDumper dumps = the compiled truth):
>     PC.PlayerState (+0x370)      = NULL  <- the genuine's 958 content REPLICATES the link
>                                        (h=14, a 32-bit NetGUID value); ours never sent it
>     PC.bReplicates (+0xDB m0x10) = 0     <- the genuine's first 958 block sets it 1 (h=6)
>     PC.MyHUD (+0x450)            = NULL  <- the downstream effect (the HUD init chain)
>     PC.Pawn (+0x3A8)             = SET   <- the possession machinery fine
>     PC.AcknowledgedPawn (+0x428) = SET   <- acknowledged
>     PC.RootComponent (+0x248)    = SET
>   CONCLUSION: the possession/root layer works; the PROPERTY layer (the genuine's 958/959
>   post-open command bunches: [0][1] property blocks - bReplicates h6=1, PlayerState h14=
>   the PS guid, bCanBeDamaged h5, Name_0 h18, bEnableVehicleRecovery h24, bAlwaysRelevant
>   h12, Instigator h8, SummonCooldownTimer h29, + the callout FastArray inside the 3475b
>   command-tree block) NEVER REPLICATED - the fields read as CDO defaults, exactly the set
>   the genuine drives post-open. THE FIX PATH: extend the ch3 post-open flow with the
>   property-change bunches IN THE POSSESSION-BUNCH FORM (the proven [0][1] handle+value
>   emitter - the possession itself = the same form at handle 90); the handles align with
>   our PcSchema (the decode resolved them by it). The PlayerState wire value = a 32-bit
>   NetGUID reference (vs the possession's 129-bit Pawn form) - the exact property-type
>   encoding = the implementation dig. ALSO: the UISave/HUD crash family + MyHUD=NULL all
>   consistent with the init chain starving on PlayerState. NEXT: (1) the 958/959 property
>   emitter (the possession-form extension), (2) optionally the timing experiment
>   (AOC_SEND_APPEARANCE_CHAIN 0) to collapse the open->pawn spread, (3) the callout
>   FastArray element decode for the GMCommands queue data.
> Updated: 2026-10-12d - P2 ROUND 33 (the r23 run): THE INIT CHAIN VERIFIED LIVE AND CLEAN -
>   THE EVENT STILL ABSENT. The round-32 chain processed EXACTLY as designed, first generative
>   session ever: the open (549B, 3 NetGUIDs) -> "GlobalGMCommands has network checksum 0" ->
>   RegisterNetGUIDFromPath (485698175673737329, outer = the minted module 5139539887107604481)
>   -> InternalLoadObject LOADED THE CLASS -> "Instantiating sub-object. Class: GlobalGMCommands,
>   Actor: AoCPlayerControllerBP_C_2147479054" -> RegisterNetGUID_Client bound our minted sub
>   guid (16078096406859423709/60/1471507811) - THE EXACT GENUINE f541 SEQUENCE, reproduced.
>   The BP_AOCHUD bunch (2 NetGUIDs, chSeq pc+2) registered both pairs (the asset's
>   SanityCheckExport warning = the same benign family as the archetype path since r22). THE
>   HEALTH: 0 ContentBlockFail, 0 NOT_IN_CACHE, 0 corrupted, no disconnect, all channels
>   open, the session ended clean. THE EVENT: 0 IntrepidInitialize/RequestInitializeCharacter
>   prints, 0 failure-branch lines -> the dispatch STILL never executes. THE REMAINING GAPS
>   (the only candidates left from the decode): (1) the genuine's post-open ch3 CONTENT - the
>   958/959 reliable command bunches ([0][1] property blocks carrying the PC's initial state
>   incl. the PLAYERSTATE property h=14 and the CALLOUT FASTARRAY: FCalloutQueueInfoMapElement
>   = 0 occurrences in our log vs the genuine's f541 writes - we send NOTHING on ch3 after
>   the possession); (2) the root [1][1] 519-bit initial property payload vs our 9-bit empty
>   changelist (the long-standing KNOWN DIVERGENCE, now a live candidate); (3) TIMING: the
>   genuine completes the whole open window in 1-2 frames (f541->f543 event); ours spans
>   f887 (open+GMCommands) -> f919 (pawn+HUD) = 32 frames apart (the 30-bunch ch19 chain
>   paces between them) - IF the client evaluates init-completeness at the open's completion,
>   the later bunches arrive too late. NEXT (live): read the PC's bActorInitialized flag (the
>   PC pointer 0x1F40E4C4030 from this run's CreateReplicator line; per-run) = the one-read
>   split between "BeginPlay never completes" (0) and "ran but dispatch silently skipped" (1)
>   + the invoker BP (RVA 0x37881F0) + the GMCommands object's queue state.
> Updated: 2026-10-12c - P2 ROUND 32: THE PC INIT-CHAIN EMITTER LANDED (the fix for the
>   round-30/31 findings; AOC_SEND_PC_INIT_CHAIN, DEFAULT ON, flag = the A/B hatch).
>   THE GENUINE-MINIMAL OPEN (includeGmCommands on): the export section = [the CDO chain,
>   the level triple, THE GLOBALGMCOMMANDS CLASS CHAIN] (3 entries - the genuine registers
>   NO component classes; the chain = the class leaf 485698175673737329 pathed onto the
>   MINTED module outer GameSystemsPluginModuleObj, NoLoad=false eager-bind, checksums 0
>   per the 2026-10-10i law), and the content blocks = [1][1 root] + [0][0 THE GMCOMMANDS
>   INSTANTIATION] (sub guid minted via SpawnEmitters.DeriveGmCommandsObjId(pcObj) salt 200,
>   class = the identity constant, payload 0 = the genuine form; its callout FastArray data
>   follows in later bunches). THE BUDGET DISCOVERY: our 3 legacy SDK-component chains
>   (~1950b) + GMCommands measured 8500 bits > the 8191 BunchDataBits cap - WHICH IS WHY
>   the genuine keeps the open minimal. The legacy component chains + [0][0] blocks are
>   CHAIN-OFF ONLY now (the client constructs the default-subobject components itself;
>   the genuine never net-creates them). THE BP_AOCHUD BUNCH: a dedicated exports-only
>   reliable ch3 bunch (PcV3BlockGenerator.BuildHudClassExportBunch; the genuine chSeq-956
>   form) registering the minted HUD asset (0x51A9E2C701D0F010 "/Game/UI/Widgets/BP_AOCHUD")
>   + class (0x51A9E2C701D0F011 "BP_AOCHUD_C" pathed onto the asset), checksums 0; routed
>   LAST on ch3 (seq pc+2, or pc+3 when AOC_SPAWN_MINIMAL rides the NameUpdate) because the
>   client DROPS out-of-order reliable bunches (the possession/nameupdate order lesson).
>   THE OLD "GMCommands POISONS THE BUNCH" FINDING (2026-08-19) = SUPERSEDED on two counts:
>   the stub declared the CAPTURE's checksum 0xCAAAEE3E (a CHECKSUM-LAW violation) and used
>   the unregistered captured module outer; the minted-module form is live-proven by the
>   component chains. TESTS: 3 new PcInitChainEmitterTests (the chain-on open: 3 entries +
>   2 blocks + budget; the chain-off regression: 5 entries + 4 blocks; the HUD bunch
>   locate-and-parse round-trip) + WorldSimTests updated for the 6th routed bunch; FULL
>   SUITE 419/0/5; the host rebuilt explicitly 2026-10-12 18:07. NEXT: the live run - the
>   gate = the invoker BP re-derived per run (RVA 0x37881F0 + the base) + the client log's
>   IntrepidInitialize/RequestInitializeCharacter prints + the GMCommands/HUD registration
>   lines; if the dispatch fires and the pawn activates, P2's activation gate closes.
> Updated: 2026-10-12a-b - P2 ROUNDS 30-31: THE LIVE DISPATCH TEST + THE CH3 DECODE PASS.
>   ROUND 30 (live, x64dbg): THE INSTRUMENTS = PATTERN-DERIVED (the DB-vs-live code drift is
>   PER-FUNCTION and large: wrapper DB 0x4730EC0 -> live 0x7330EC0, invoker DB 0x41881F0 ->
>   live 0x37881F0, iterator +0x80000; .rdata/.data delta-0 held; the getter 0x3A40790
>   unchanged). THE INVOKER (the IntrepidInitialize FindFunction+ProcessEvent dispatcher,
>   47-byte body, sole DB caller = AAoCPlayerController::BeginPlay) found live at
>   0x7FF708C081F0 via the 47-byte pattern with its cache-slot rel32 verified = the
>   perfect condition-free detector. THE RUN: 0 HITS through world entry (entry+result BPs,
>   byte-verified addresses, all quiet at the menu) = THE DISPATCH IS NEVER ATTEMPTED.
>   The old FName-cache watchpoint plan = DEAD (the slot is populated at BOOT by a static
>   name resolution - 0xB302 pre-entry on a fresh client). THE CLIENT-SIDE PREREQS ALL EXIST
>   (verified live in-world): world 0x1C47773F5D0 -> persistent level 0x1C641E432B0 (FName
>   0x330 = "PersistentLevel") -> VALID LSA 0x1C47BEA9BA0 (class FName 0x218705). The fresh
>   run log: 0 failure-branch lines, 0 event prints, 0 NOT_IN_CACHE, all channels open, all
>   components instantiated = the spawn data path is CLEAN; the blocker is 100% upstream.
>   ROUND 31 (the ch3 decode pass, TmpCh3PcChainDecode -> p2_ch3_pc_chain_decode.txt): the
>   genuine ch3 open window fully decoded. THE STRUCTURE: [chSeq 954+955 = the ActorOpen
>   partial chain: export section 3545b (the CDO pair + the level triple + THE
>   GlobalGMCommands CLASS PAIR 485698175673737329/"GlobalGMCommands" outer
>   "/Script/GameSystemsPlugin") + SNA + a 124-bit quantized-loc tail + [1][1] the PC's
>   519-bit initial property block + [0][0] THE GlobalGMCommands INSTANTIATION (sub
>   10341532/60/1860730596, class 485698175673737329, PAYLOAD 0)] then [chSeq 956+957 = a
>   DEDICATED exports-only partial chain: the BP_AOCHUD asset+class pair (7805116325763694055
>   "/Game/UI/Widgets/BP_AOCHUD" + 8463636446363390223 "BP_AOCHUD_C") + a 155b [0][1] command
>   block] then [958 = three [0][1] command blocks incl. a 3475b command-tree block (the
>   callout-queue carrier candidate)] then [959 = three small command blocks] then [960-964 =
>   the 25833-bit chain: the QuestConsumer 10341534 + FTUE 10341536 export delta + THE
>   QUESTCONSUMER INSTANTIATION with a 24361-BIT initial payload] then [chSeq 993 = the
>   XPTracker 10341578 delta]. THE GAP LIST (genuine minus ours): (1) the GlobalGMCommands
>   class export pair, (2) the [0][0] GMCommands instantiation block, (3) the BP_AOCHUD
>   exports-only bunch, (4) the QuestConsumer/FTUE/XPTracker sub-object registrations +
>   instantiations (QuestConsumer = 24361b of initial state), (5) the callout FastArray (the
>   FGuidFCalloutQueueInfoMapElement initial delta - the element decode = the follow-up; the
>   header-scan candidates in the QuestConsumer payload = shift artifacts). OUR ch3 sends
>   NONE of the five: our 5-export open section = the CDO pair + level triple (the genuine's
>   minus the GMCommands pair), our content = [SNA][1][1 props][0][1] with no sub-object
>   blocks at all. THE HYPOTHESIS NOW HAS ITS MECHANISM: a net-spawned actor whose channel
>   never receives its sub-object ecosystem plausibly never completes PostNetInit -> BeginPlay
>   deferred forever -> no IntrepidInitialize -> no RequestInitializeCharacter -> no
>   appearance activation -> THE INVISIBLE PAWN. THE FIX PATH: extend the ch3 chain with the
>   five gaps (synthetic per Option-2, the callout FastArray via the solved FastArrayDelta
>   grammar), then re-run with the invoker BP re-derived (0x37881F0 + base) as the gate.
> Updated: 2026-10-11f - P2 ROUND 28: THE v38 RUN + THE DB-VS-LIVE SHIFT LAW. THE
>   RUN: ONLY the LSA getter (DB RVA 0x3A40797; the live base = 0x7FF704A80000 derived
>   from the fired address) fired - constantly; the other five v38 BPs = ZERO. THE SHIFT
>   LAW (live-verified): the DB code RVAs = live ONLY in 0x3A/0x3F/0x44/0x4F; SHIFTED
>   (the live = different code) in 0x47/0x5C-0x5F/0x6A - never trust a DB code RVA
>   without a live disasm shape check. THE DECISIVE ELIMINATION: the BeginPlay failure
>   log ("Unable to find World or LevelScriptActor when calling Intrepid Initialize")
>   prints at the DEFAULT verbosity (the runtime byte >= 3; the UE default Log = 4
>   passes) => if the else-branch ever ran, the message = in AOC.log - ZERO hits => the
>   else never ran => EITHER the PC BeginPlay never runs in ours OR the dispatch ran
>   with a NULL FindFunction (the wrong-class LSA, the ProcessEvent(null) = a no-op);
>   the event's BP prints = 0 too. THE NEXT RUN (I drive via the MCP, the user enters
>   the world): the getter BP break=1 + the step-out samples at the world-entry window;
>   the BeginPlay wrapper = the caller-shape test (the [rcx+0x50] read + the call); its
>   presence = the BeginPlay runs (then the Verra LSA read = the class check); its
>   absence = the actor-startup dig. TOOLING: the step-out = blocked by a log-only BP on
>   the ret (delete the old log BPs first); the [rsp] read at a leaf entry = unreliable;
>   the GNames guess = stale (the block ptr = NULL); the fname_dictionary = a stale pool.
> Updated: 2026-10-11e - P2 ROUND 27: THE ACTIVATION ROOT CAUSE = THE MISSING
>   IntrepidInitialize CLIENT-INIT CHAIN. THE r22 RUN (the round-26 export fix) = CLEAN
>   END-TO-END (0 "Stably named sub-object not found" / 0 RepObj NULL; 14 NetGUIDs in
>   the first ch19 bunch; every component instantiated; the appearance replicator created
>   DURING the pawn spawn at f466; the genuine checksums verified) - yet bIsActive stayed
>   0x20. THE DIG: (1) the genuine ch19 bunches 984/985/986 decoded from the capture -
>   984 = a 57-bit payload (10-bit header + SIP + payload, never sent by us), 985 = the
>   SAME 5132-bit actor payload as 971 resent 4x, 986 = late - ALL ELIMINATED as the
>   trigger: the replay log's mesh assemblies began at pkt#514 (the Kae_M_Hair line at
>   frame 752 = max PacketId 14783), BEFORE 984 (pkt#620) and 985 (pkt#773) arrived; the
>   notify traces = IDENTICAL in the replay and generative flows (ONREP-AIDs once,
>   ONREP-Shared never) = the notifies are not the discriminator. (2) THE REPLAY LOG
>   WINDOW f541-560 = THE ANSWER: frame 543 prints "[Verra_World_Master_C_0] Client
>   Event IntrepidInitialize" -> "Calling RequestInitializeCharacter" -> "Calling
>   InitializeHUDModeForInGame", then frame 545 the LogAoC_Character MeshSet resolution
>   ({Name: KaeM, Type: 1129970719172867241, Guid: 108136688277113} DecalScale lines) and
>   the KAE_M hair/gear Recreating-Clothing assemblies - the character-init chain the
>   activation rides. THE COUNTS: IntrepidInitialize/RequestInitializeCharacter = 4x in
>   the replay (one per pawn), 0x in EVERY generative run. (3) THE CODE (IDA, the
>   reliable regions): sub_6A8D2C0 = AAoCPlayerController::BeginPlay; at its
>   0x6a8d550 gate: world = sub_3B82890(a1) (GetWorld); if world && !GC-pending &&
>   sub_4730EC0(world,0) -> sub_41881F0(v20, a1) - and sub_4730EC0 = world->Persistent-
>   Level (UWorld+80) -> *(ULevel+0x110) = THE LevelScriptActor; sub_41881F0 =
>   FindFunction(obj, FName "IntrepidInitialize") -> ProcessEvent via the vtable+744.
>   The failure branch logs (Verbose) "AAoCPlayerController::BeginPlay-> Unable to find
>   World or LevelScriptActor when calling Intrepid Initialize". The event = CLIENT-LOCAL
>   (the LSA never rides a net channel in the replay log) = NOT a wire RPC we can emit;
>   the gate = either the PC BeginPlay not running or the LSA missing - indistinguishable
>   offline (the failure log = Verbose). THE PARALLEL DEFICIENCY (the next emitter work):
>   the genuine ch3 chSeq 954-957 registers GlobalGMCommands (a PC SUB-OBJECT, checksum
>   3400199742) + its FGuidFCalloutQueueInfoMap FastArray (the callout queue, active at
>   f541-545) + the BP_AOCHUD/BP_AOCHUD_C class pair - OUR ch3 carries NONE of the three
>   (0 hits), i.e. the PC's initial replication = incomplete. THE V38 INSTRUMENT
>   (x64_bp_setup_v38_intrepid_initialize.dd64, 6 log-only BPs): BEGINPLAY @0x6A8D2C0,
>   BEGINPLAY-WORLD @0x6a8d408, LSA-GETTER @0x3a40797 (rax = the LSA; NULL = the fail),
>   INTREPID-DISPATCH @0x6a8d56a, INTREPID-FAIL @0x6a8d578, PROCESSEVENT @0x4188222 (rax
>   = the found function; NULL = the event missing). THE NEXT LIVE TEST: the same
>   generative run + the v38 DB - the read = which V38 line stops: none (BeginPlay never
>   runs = the actor-startup dig), LSA-GETTER lsa=0 (the LSA dig), INTREPID-FAIL (same),
>   or DISPATCH+PROCESSEVENT fire but the event is missing from the object (the class
>   dig). CAVEAT: the 0x6A/0x41 regions = DB-vs-live unverified (the 0x3A/0x3B/0x44/0x47
>   = verified); if the v38 lines = garbage, re-derive the RVAs live first.
> Updated: 2026-10-11d - P2 ROUND 26: LIVE RUN r21 ANALYZED - THE SPAWN-ORDER FIX
>   WORKED MECHANICALLY (the client log PROVES the ch19 chain consumed in order: the
>   export bunch BitPos 4577, the SNA bunch spawning PlayerPawn_C_2147478732 at f548,
>   the verbatim storage bunches BitPos 513/521/545 = the genuine BDBs exactly, the
>   8-batch BitPos 4209 = the genuine 972; CharacterAppearanceComponent created DURING
>   the spawn with its replicator at f548 - the ownership condition MET) - BUT bIsActive
>   STAYED 0x20 AND MergedMesh STAYED NULL, AND THE LOG NAMES THE REMAINING BUG: THREE
>   "Stably named sub-object not found ... NOT_IN_CACHE -> RepObj: NULL, Channel: 19"
>   DISCARDS - guids 16777230 (= block.BaseCharacterInfo, THE RANDOMCHAR 337b RACE/GENDER
>   BLOCK), 16777228 (= block.CombatComponent, the 90b CombatInfo block) at f548 and
>   16777226 (= block.AlignmentComponent) at f562. ROOT CAUSE: the 2026-10-11a remap
>   table points the ch19 content blocks at the ch4 pawn's BLOCK guids, but only the
>   ch4 export bunch ever registered them - and the new send order runs the ch19 chain
>   BEFORE the first ch4 bunch, so the blocks hit unregistered guids and their payloads
>   (the race/gender data among them) were thrown away. THE FIX: the ch19 export bunch
>   now registers all six block components (Alignment/InteractInfo/BaseCharacterInfo/
>   Combat/Ability/Stats, the BuildPawnExportEntries paths, NoLoad, outer = the pawn
>   actor, checksum 0 per the CHECKSUM LAW) so the pending-outer machinery resolves
>   them the moment the SNA binds the pawn guid; the ch4 re-registration = a no-op.
>   Export count 8 -> 14 (the test updated). ALSO NOTED (benign, unchanged from r20):
>   the ch4 bunch's "SanityCheckExport: Package type mismatch" on the archetype path
>   (processing continued) and the pawn guid's late registration (the first export
>   bunch's 6 'Missing outer ... marking pending' lines all resolved). THE SUITE =
>   PawnAppearanceEmitterTests 6/6 (the full suite = re-running at write time); the
>   host rebuilt 19:48. THE NEXT LIVE TEST: the same run - the detector = the THREE
>   NOT_IN_CACHE lines GONE + bIsActive + MergedMesh; if activation STILL fails the
>   next dig = the genuine ch19 chSeq 971 (5150b ActorReliable, the only unsent genuine
>   bunch) + the pre-955 init for the activation trigger.
> Updated: 2026-10-11c - P2 ROUND 25: THE SPAWN-ORDER FIX - THE CH19 CHAIN NOW
>   PRECEDES THE CH4 PAWN BUNCHES. THE DECODE (TmpMorphBlockPayloadDecode): the ch19
>   region = bisected (the SNA skip = 301 bits; the 10 blocks = the actor root + the
>   332b + 337b + 90b + the 5 empty storages + THE MORPH BLOCK 26950b) and the morph
>   block's payload = THE CHARACTERCUSTOMIZATION SERIALIZE (the morph-name strings:
>   Cheekbone_Protrusion, Chin_Pointy, Lips_Bottom_Thickness, Eyes_UpDown_OuterCorners,
>   Nose_Bridge_Hump, Ears_Scale...) - NO active-state property anywhere = the
>   activation is NOT in the replicated data. THE V37 DETECTOR RUN: the AppearanceIDs
>   notify fires in generative AND the worker ran (the pending = 11 items at the pause
>   = the record lookup + the appends work!); the Shared notify = still silent; the
>   component = still inactive. THE ACTIVATOR HUNT EXHAUSTED LIVE: the setup-copy
>   writer = caught (the SSE block copies into the component's +0x390..+0x428, rdi =
>   the component itself, called from the replication property-apply region) but the
>   hardware BPs = thread-dead in this game and the page guard = fires on every
>   component-field write - the one-byte catch = not instrumentable. THE
>   ARCHITECTURAL ROOT CAUSE (the decode + the replay evidence combined): the genuine
>   ch19 = the PAWN'S SPAWN CHANNEL - the SNA inside it spawns the pawn, the
>   appearance component is created DURING the spawn, and the spawn finalization
>   registers + ACTIVATES it; ours = the ch4 pawn spawned first + the ch19 = an
>   accessory arriving seconds later = the component created post-finalization =
>   nothing ever activates it. THE FIX (the spawn-order swap, flag-gated
>   AOC_SEND_APPEARANCE_CHAIN = ON): the ch19 chain = PRE-BUILT and sent BEFORE the
>   first ch4 (pawn) bunch inside the spawn loop (the ack-paced insert) - the ch19
>   SNA = the FIRST reference to the pawn guid = the actor spawns through the genuine
>   path; the ch4's own pawn SNA = lands on the existing actor and is skipped while
>   its content blocks still apply; the late ch19 send site = removed. THE SUITE =
>   413/0/5 GameServer (+1 = the decode test) + the known live-only ClearTextGrpc;
>   the binaries rebuilt. THE NEXT LIVE TEST: the generative run = the pawn spawned
>   via the ch19 SNA = the component created during the spawn = ACTIVATED -> the
>   MergedMesh -> THE PAWN VISIBLE. The detector = the log line "ch19 appearance
>   chain (...) sent BEFORE the ch4 pawn bunches" + the user's scrape (bIsActive +
>   MergedMesh). RISKS: the ch4's pawn SNA = skipped correctly (the existing-actor
>   path); the NMT pawn-guid assignment = before both; the possession references =
>   unchanged.
> Updated: 2026-10-11b - P2 ROUND 24: THE OWNERSHIP FIX IMPLEMENTED - THE CH19
>   CHAIN NOW CREATES THE COMPONENT FRESH. THE ROOT CAUSE (the replay run named it):
>   our ch4 pawn chain PRE-CREATED the Character Appearance component (the 7th leaf +
>   the 0-payload stably-named block), so the ch19 initial state landed on an EXISTING
>   object -> no change vs the shadow -> the initial-section notify (the
>   SharedAppearanceInfoId family) NEVER FIRED -> no setup copy -> no activation -> no
>   consumer -> no MergedMesh. THE REPLAY SESSION PROVED the genuine flow: the
>   component went inactive+empty at the notify pause to ACTIVATED (0xBD 0x20->0xB4) +
>   9 pending + THE MERGEDMESH BUILT (+0x258 = 0x1ECA85A9280 non-null); the activation
>   driver = the setup-copy write (the record's VFX/material data into the component's
>   +0x390 region) from the REPLICATION property-apply region (the return chain RVA
>   0x436C8D <- 0x411C07) = the initial-section notify family. THE CHANGES: (1) the
>   flag defaults FLIPPED in NativeConnectSequencer: AOC_SEND_PAWN_APPEARANCE = OFF
>   (the ch4 no longer pre-creates; ON = the legacy escape hatch) +
>   AOC_SEND_APPEARANCE_CHAIN = ON (the ch19 chain = the default; 0 = the legacy
>   disable). (2) the ch19 open = the SIXTH registration: "Character Appearance" under
>   the per-spawn block.Appearance guid, NoLoad, outer = block.Pawn, checksum 0 (the
>   2026-10-10i law) - the path registration only; the region's stably-named morph
>   block CREATES the component fresh; the tail's verbatim 972-bundle re-registers the
>   same guid/path/outer = a consistent no-op. (3) the tests: the ch19-open = 8
>   exports (the 2 leaves + the 5 storages + the appearance entry asserted with the
>   block.Appearance guid); the suite = 412/0/5 GameServer + the known live-only
>   ClearTextGrpc; the binaries rebuilt. THE LIVE-RUN PROTOCOL (the success
>   detectors): the v36 set loaded -> enter the world -> the ONREP-AIDs BP pauses
>   (condition 1) -> the log line + the state check: SUCCESS = the V36
>   REPLAY-ONREP-Shared line FIRES (the initial-section notify now dispatches!) + the
>   component's 0xBD flips to 0xB4-ish + the MergedMesh @+0x258 = non-null + THE PAWN
>   VISIBLE. The tooling notes: the hardware BPs = thread-fragile in this game (the
>   4 armed on comp#1 = 0 hits while the watched bytes changed) -> the script-form
>   bpm/bphws with the restore + the memory (page) BPs = the working instruments (the
>   page hits = filtered by the access address: the comp#1's +0x390 SSE copy = the
>   setup writer, rdi = the component itself). REMAINING: the v3 synthetic tables per
>   Option-2 after the visible-pawn gate; the HUD/UI-boot incompleteness (the UISave
>   crash = the controller NULL) = the related client-init workstream.
> Updated: 2026-10-11a - P2 ROUND 23: THE LIVE WALK RESOLVED THE MESH GATE - THE
>   HANDLER WORKS END TO END; THE COMPONENT IS NEVER ACTIVATED. THE PROTOCOL (the
>   client live in x64dbg via the MCP): the ONREP-AIDs BP pauses at the trampoline ->
>   rcx = the fresh comp (0x2331CA4DCC0, verified by the 4-elem AppearanceIDs TArray
>   @0x4D0) -> single-stepped the trampoline's jmp [vtable+0x570] -> LANDED IN THE
>   BODY (the live RVA 0x5F2D80) -> DECODED THE CURRENT BUILD: the body = guard call
>   0x570E70([this+0xC8], 1) -> jz-end; then CALL [vtable+0x690] = THE WORKER (the
>   live RVA 0x5D3290, 283 instrs) + call 0x5D2F10 + set [this+0x200] = 1. THE WORKER
>   DECODED: guard1 = byte [this+0x534] must be 0 (PASSES - read 0); rbx =
>   [this+0x560] = THE RaceGenderAppearanceId STRUCT = {Guid = 108136760497790 (OUR
>   DELIVERED VALUE!), TypeId = 0x55A077F5C133D504 = THE HARDCODED LOOKUP KEY IN THE
>   CODE = OUR DELIVERED TypeId!}; the lookup find(TypeId, Guid) -> guard2 = null ->
>   bail; THE FORK BPs SET (the success 0x7FF70AA53384 vs the bail 0x7FF70AA5363C) ->
>   THE USER RESUMED -> **THE SUCCESS PATH HIT: THE RECORD LOOKUP RESOLVES** -> the
>   worker walks the record's 5 sub-lists ([rec+0x1C8/0x288/0x248/0x268/0x1E8]) and
>   calls the item processor (vtable+0x588 -> the live RVA 0x5D28E0) per item; THE
>   PROCESSOR DECODED = PURE BOOKKEEPING: append a 24-byte item to the pending array
>   [this+0x218] + set the dirty flag [this+0x200] = 1 - NO mesh creation, NO loads.
>   THE STATE: the pending array = 11 items (from the repeated passes), the flag = 1,
>   and NOTHING CONSUMES IT. THE GATE: byte [this+0xBD] = 0x20 = bit4 clear =
>   **bIsActive = FALSE - THE COMPONENT IS NEVER ACTIVATED** (the r17 scrape +
>   re-verified live on the fresh comp) -> the activation-gated consumer (the tick /
>   the init flow) never drains the pending parts = NO MESHES. The held items =
>   unaffected (the direct StaticMesh property path needs no activation). THE UISAVE
>   CRASH = CONNECTED (not deferred): sub_673E1D0 (the r16 crash site, the SAME
>   address in the current DB) = the UISave environment resolver: a1 = the HUD
>   CONTROLLER, the crash = sub_3B82890(NULL) = the controller itself NULL; the
>   neighbor strings = "Controller failed to get UISave" +
>   "AAoCHUDBase::UISaveGetCallback" = **the HUD/UI boot = incomplete = the same
>   client-init failure family as the missing activation** (the env-slot switch
>   v9/Dev/QA/PTR happens AFTER the crash point - the env theory RETRACTED). THE
>   TOOLING: the disk file vs the live image = SHIFTED code at some addresses
>   (0x4FA5E20 = a different function live vs the DB; 0x474E330 = identical) - the
>   live image = the ground truth for the gates; the IDA DB = the semantics + the
>   old addresses. THE NEXT EXPERIMENT (decisive): THE REPLAY MODE + the same BP
>   protocol - the genuine capture ACTIVATES the component in the replay-fed
>   sessions -> arm the [comp+0xBD] write-BP + the [comp+0x218] access-BP at the
>   ONREP pause -> the genuine flow flips the byte -> THE STACK = THE ACTIVATOR =
>   the missing server-side signal identified -> check our generative flow against
>   it -> the emitter fix. CURRENT WATCHERS (the live session): [comp+0x218] access,
>   [comp+0xBD] write, [comp+0x1D8]/[comp+0x1C0] writes; the client = unplayable
>   state (the known generative-session state) - walking = the UISave/HUD crash.
> Updated: 2026-10-10k - P2 ROUND 22: THE NOTIFY CHAIN WORKS (the v35 run + the
>   user's vanilla-semantics reasoning CONFIRMED); the bail = inside the handler; the
>   one missing artifact = the class VTABLE pointer. THE v35 READ: DIRTYMARK @0x44E29B0
>   = 1 hit (fld=0x1CA346F2800 cmd=0); ONREP-AIDs @0x4FA5E20 = 1 HIT (comp=0x1CA630584A0)
>   - the OnRep_AppearanceIDs DISPATCHED; ONREP-Shared @0x474E330 = silent (its
>   property rides the ch19 INITIAL section whose notify dispatch = the walk's separate
>   path - consistent). Per the user's point (a RepNotify fires on initial replication
>   when the value differs from default - all three of ours do): HandleAppearanceDelta's
>   path RUNS in our session and bails downstream. THE DIG (the session b4282e53):
>   (1) sub_597F000 = GetPrivateStaticClass for CharacterAppearanceComponent
>   (qword_D8CE178 = the class cache; ClassSize 2096; the parent getter sub_593D880 =
>   BaseModularAppearanceComponent's). (2) The natives pairs-table off_B22FEA0 (7
>   entries, [name][native]): OnRep_CharacterCustomization -> 0x5980430 = a 21-byte
>   prologue + DIRECT JMP rel32 -> 0x5FF2DD0 = a DELEGATE BROADCAST ONLY (iterates the
>   delegate array at component+0x538 runtime, invokes vtable+96/vtable+40) - the
>   CharacterCustomization notify does NOTHING but broadcast; the work = the
>   subscribers. OnRep_AppearanceIDs -> 0x4FA5E20 = prologue + TAIL-JMP
>   [rcx vtable+0x570] = the body = vtable slot 0x570. UpdateEquipmentAppearanceIds ->
>   0x59805A0. (3) TOOLING LAW: the Dumper-7 SDK offsets = STALE for this build (the
>   SDK says AppearanceIDs @0x6D8; the runtime = 0x4D0 per the user's scrape = the
>   COMPILED truth) - the v35 BP log offsets (SDK-based) read the wrong fields; the
>   scrape offsets are the only valid ones for BPs/memory reads. (4) The static hunt
>   for the body via the field offsets (0x4D0/0x1D8 reads across all modrm forms)
>   = scattered (common displacements across classes) - no class-context filter
>   without the vtable. THE ONE MISSING ARTIFACT: comp = 0x1CA630584A0 (live in the
>   v35 trace) -> [comp+0] = the vtable -> [vtable+0x570] = the OnRep_AppearanceIDs
>   body -> decompile -> HandleAppearanceDelta -> the guards. NEXT: the user reads
>   [comp+0] and [vtable+0x570] (x64dbg at the trampoline: RAX = the vtable; or the
>   memory reader from comp) -> the body dig -> the fix.
> Updated: 2026-10-10j - P2 ROUND 21: THE r20 RUN = CLEAN AND STABLE; THE IDA DIG
>   MAPPED THE NOTIFY CHAIN; THE v35 BPs = WRITTEN. THE r20 VERIFICATION: 0
>   NetChecksumMismatch, 0 parent errors, 1 benign SanityCheckExport line, the FULL
>   ch19 chain delivered (30 bunches, seq 266-295, the ack pacing worked), the client
>   STABLE in-world, MH/OH still render. RESIDUAL: TWO CreateReplicator lines for
>   Character Appearance (frames 185+190) vs the genuine ONE - the two bindings = our
>   ch4 pawn chain + the ch19 chain (a structural artifact, harm unassessed). THE IDA
>   DIG (the session a4a94ec1, rebased to 0 = the addresses = RVAs): (1) THE SDK CLASS
>   MAP: UBaseModularAppearanceComponent carries AppearanceIDs @0x6D8 (Net+RepNotify ->
>   OnRep_AppearanceIDs), SharedAppearanceInfoId @0x6E8 (Net+RepNotify ->
>   OnRep_SharedAppearanceInfo), AssetLoader @0x1A0 = the UASyncAssetLoadingSubsystem
>   pointer (Transient - NOT replicated - set client-side!), MergedMesh @0x2A0,
>   MergeParams @0x2B0 (the async merge runnable), MergeableMeshes @0x4B8,
>   SilhouetteMesh @0x438, UnmergedMeshComponents @0x250 + HandleAppearanceDelta();
>   UCharacterAppearanceComponent adds CharacterCustomization @0x838 (Net+RepNotify ->
>   OnRep_CharacterCustomization) + InitCharacterAppearanceFromIds. THE TRIGGER CHAIN =
>   the RepNotifies -> HandleAppearanceDelta -> the loader -> the merge. (2) THE CHANGE-
>   SECTION DISPATCH (mapped to the end): sub_3F2F820's loop -> sub_3F2DC60 (the field
>   header) -> sub_44E4620 (the command executor: the 48B command table at a1+40, the
>   flags bit-3 gate at rec+44, the per-command vtable+88 executor, and the tail gate
>   rec+40 != -1) -> sub_44E29B0 (THE DIRTY-MARK: the notify-capability gate = the
>   +212 flag on the sub_1741E80(class, field) lookup, then the command idx appended
>   to the pending-notify map at a1+128) -> the drain dispatches the notifies LATER.
>   The OnRep natives = the name->native pairs tables in .rdata (OnRep_AppearanceIDs
>   -> 0x4FA5E20, OnRep_SharedAppearanceInfo -> 0x474E330 - both tiny trampolines that
>   call the component vtable+1392 = the bodies are virtuals). HandleAppearanceDelta =
>   NOT reflected (no string) - a plain C++ function. (3) THE TWO LIVE HYPOTHESES:
>   H-a = the notify chain BREAKS in our session (the +212 capability flag = 0 for our
>   subobject class, or the deltas never reach sub_44E4620); H-b = the notifies FIRE
>   but HandleAppearanceDelta bails on a guard - the prime candidate = AssetLoader
>   NULL (the r17 scrape showed NULL while CharacterCreatorSubsystem = bound - the
>   loader pointer is set client-side, possibly on a path we don't reach). THE v35
>   BPs (x64_bp_setup_v35_appearance_notify.dd64, 3 BPs): DIRTY-MARK @0x44E29B0 (logs
>   the field desc + the cmd idx + the map), ONREP-AIDs @0x4FA5E20, ONREP-Shared
>   @0x474E330 (both log the component + loader/merged/sil/idsN). READ: the ONREP BPs
>   hit = the notify chain WORKS -> dig the HandleAppearanceDelta guards (H-b); the
>   DIRTY-MARK hits but the ONREP BPs never = the drain breaks (H-a mid); neither
>   hits = the deltas diverge earlier (H-a early). NEXT: the v35 live run -> read the
>   trace -> follow the branch.
> Updated: 2026-10-10i - P2 ROUND 20: THE TANGLE FIX VERIFIED, THE CHECKSUMS
>   REVERTED (the 2026-10-10h live run + the fix). THE RUN: the client processed the
>   spawn + the ch19 open and DISCONNECTED to character select; the server never saw
>   it (the ack-paced timeouts dripped into the void; ClientAckOfServerSeq frozen at
>   4024 = the ch19 open was the last acked bunch). THE STRUCTURAL GOALS ALL HELD
>   before the kill: "not in parent actor" = ZERO (the actor remap), SanityCheckExport
>   = ONE line (the known benign Pawn-BP type mismatch; was 4 outer-mismatch pairs),
>   ONE CreateReplicator for Character Appearance (was two) - A1/A2/the A3 dedup
>   WORK. THE KILL = my A4 checksum values: "UEngine::BroadcastNetworkFailure:
>   FailureType = NetChecksumMismatch, GetObjectFromNetGUID: Network checksum mismatch.
>   FullNetGUIDPath: ...PlayerPawn_C_2147479114.InteractInfo, 3806965137, 3257521646"
>   -> Browse Character_Lobby NET_ERROR="Connection to the Realm timed out". THE
>   CHECKSUM LAW (2026-10-10i): the client VERIFIES a declared export checksum against
>   its OWN computed value at FIRST guid resolution and kills the connection on
>   mismatch; declared 0 = the check SKIPS (proven M6 -> r17); the computed value is
>   instance-specific (our InteractInfo computes 0xC24B8DEE vs the remote-pawn decode's
>   declared 0xE2E9AD91) and unknowable without the client's algorithm; the verbatim
>   tail bytes carry real checksums but re-register ALREADY-RESOLVED guids which do
>   not re-verify (r17: 0x864DDE37 declared, no mismatch). THE FIX: all
>   emitter-declared checksums reverted to 0 (the ch4 BuildPawnExportEntries + the ch19
>   open's 5 storage entries; the A3/A4 structure kept, the 2-tuple shape kept); the
>   tail bytes untouched. THE TIMING COROLLARY: the verify fired at 24.887, 66ms after
>   the ch4 exports landed - the first-resolution trigger = the ch19 open's
>   outer-dependent queue flush. TESTS: suite 412/0/5 GameServer (the tail-972 test
>   unchanged - the verbatim checksums still asserted; the leaf test asserts 0), all
>   other projects green except the known live-only ClearTextGrpc. NEXT: the r20 LIVE
>   RE-TEST = the checksum lines must all read 0 and no NetChecksumMismatch; the
>   tangle criteria must hold; and THE REAL QUESTION: does the body mesh build
>   (Recreating Clothing Actors lines in-world); if not -> H2 (the C>S request scan) +
>   H3 (the SDK-seeded IDA dig on the build entry + the x64dbg guard BP).
> Updated: 2026-10-10h - P2 ROUND 19: STEP A SHIPPED (the guid-space tangle fixes
>   A1-A4; A5 = no-change). (1) A1: RemapGuid rewrites ALL occurrences - the tail-972
>   bundle carries the actor guid 8x as export outers; first-match-only left 7/8 raw
>   (10341538 = unresolvable in our session) which fed the frame-574 SanityCheckExport
>   pairs. (2) A2: the Alignment/Ability/Stats remap rules added (10341560/64/66 -> the
>   ch4 block slots) so the tail's re-registrations land on the ch4-registered guids.
>   (3) A3: the ch19 open = 2 leaves + the 5 ch19-local storage entries ONLY
>   (BaseCharacterInfo/CombatInfo/Character Appearance entries DROPPED - the ch4 pawn
>   open registers their block.* guids; the raw duplicates minted replicator set #2)
>   with the genuine per-class checksums decoded from the GUIDExport fragments
>   (OwnerInfo 0xF05C630D, Backpack/Equipment/QuestStorage 0x24E4D927; RewardStorage =
>   no genuine value in any decoded fragment, stays 0). (4) A4: the ch4
>   BuildPawnExportEntries checksums 0 -> the GENUINE possessed-pawn values (Alignment
>   0x3FBD829C, InteractInfo 0xE2E9AD91 = the remote-pawn decode value, BaseCharacterInfo
>   0xAFF9746F, CombatInfo 0xB9F1A7BC, Ability 0x9E63AE5C, Stats 0xF04938D2, Character
>   Appearance 0x864DDE37) - the checksum evidence: Alignment/Ability/Stats =
>   class-constants across pawns, BaseCharacterInfo/CombatInfo = per-character (remote
>   pawns decode 0xCC5F18A9/0x38E78C41), so ours carry the capture character's values =
>   what the tail re-registers for the same guids. (5) A5 RESOLVED NO-CHANGE: the ch19
>   open's archetype/package leaves (0x817231B97E0AE84B + 9839620482321143831) =
>   verbatim-genuine (the replay-fed log proves the pair) and guid-distinct from the
>   ch4's PS-proven pair - both load-bearing, not duplicates. TESTS: the suite =
>   412/0/5 GameServer (+1 = the new Chain_Tail972_ExportBundle_LandsInPawnGuidSpace:
>   the 8-bundle's 7 component entries = the block.* guids with the genuine checksums +
>   EVERY outer = block.Pawn + zero raw captured guids anywhere in the 30-bunch chain),
>   all other projects green except the known live-only ClearTextGrpc (Server 3/4); the
>   host binary rebuilt explicitly. NEXT: the LIVE RE-TEST = the pass criteria:
>   SanityCheckExport = ZERO warnings, ONE CreateReplicator per component (no
>   duplicate), the checksum lines = the genuine values, and THE REAL QUESTION: does
>   the body mesh build (Recreating Clothing Actors lines in-world); if not -> H2 (the
>   C>S request scan) + H3 (the SDK-seeded IDA dig on the build entry + the x64dbg
>   guard BP).
> Updated: 2026-10-10g - P2 FINAL GATE OPENED: the body mesh/material build trigger -
>   the planning round + the evidence pass. (1) THE LOG SIGNATURES: the genuine log's
>   in-world assembly = "Recreating Clothing Actors" for MANY characters at frames
>   723-777+ (hair, waist, back, forearms gear pieces); ours = ONLY the two character-
>   select-preview lines at frames 117/123 (= the genuine's 58/64, client-local). ZERO
>   Silhouette/Merged/AssetLoader/MorphTarget/DECIMATED lines in EITHER log - the
>   pipeline logs only via LogSkeletalMesh + NetTraffic. (2) THE GUID-SPACE TANGLE =
>   THE NEW TOP LEAD: the GENUINE session registers "Character Appearance" ONCE and
>   cleanly (guid 10341554, checksum 2253250103 = 0x864dde37 - the tail-972 8-export
>   bundle's value, outer = the genuine pawn 10341538); SanityCheckExport = ZERO hits
>   in the whole 1.37GB genuine log. OURS registers the 8 sub-objects THREE CONFLICTING
>   WAYS: the ch4 pawn open (synthetic guids, checksum 0 - Checksum never assigned in
>   BuildPawnExportEntries), the ch19 open (RAW captured guids 10341540..54, outer
>   remapped, checksum 0 - HasChecksum=true but Checksum unset in chainExports), and
>   the tail-972 exports (entry guids remapped EXCEPT OwnerInfo 10341544 - no remap
>   rule; OUTERS RAW 10341538 on 7 of 8 entries - RemapGuid rewrites only the FIRST
>   occurrence and fragment 972 carries the actor guid 8x as the export outers;
>   checksums = genuine). CLIENT RESULT: 4 SanityCheckExport warning pairs at frame 574
>   (the raw outer 10341538 = unresolvable in our session - Expected NULL) + TWO
>   replicators created for the ONE component (frame 555, one per registered guid).
>   (3) ch23 (the ActorOpen sharing pkt#118 with the AppearanceIDs final) =
>   Goblin_Gravehide_C_2147476907 NPC - the other-channel trigger candidate = DEAD.
>   THE GENUINE PER-CLASS CHECKSUM TABLE (decoded from the tail exports):
>   Backpack/Equipment/QuestStorage = 0x24e4d927, Alignment = 0x3fbd829c,
>   BaseCharacterInfo = 0xaff9746f, CombatInfo = 0xb9f1a7bc, Ability = 0x9e63ae5c,
>   Stats = 0xf04938d2, OwnerInfo = 0xf05c630d, Character Appearance = 0x864dde37.
>   PLAN: STEP A = fix the tangle (A1 RemapGuid rewrites ALL occurrences; A2 add the
>   missing remap rules Alignment/Ability/Stats -> the ch4 block slots; A3 the ch19
>   open's exports -> synthetic guids + the genuine checksum table; A4 the ch4
>   BuildPawnExportEntries checksums 0 -> genuine; A5 dedupe the chainExports
>   archetype/package leaves vs the ch4 pawnAsset/pawnCdo pair) -> LIVE RE-TEST: the
>   warnings must vanish + ONE replicator per component; if the mesh builds, the tangle
>   WAS the trigger -> v3. STEP B (if not): H2 = scan the fixture's C>S side in the
>   appearance window for client requests; H3 = SDK-seeded IDA dig on the build entry +
>   guards + x64dbg BP the failing guard; fallback = replay-mode stream bisection.
>   MATERIALS: MasterMaterialTables already landed; materials flow from the same build
>   once armed - one gate, verify after meshes appear.
> Updated: 2026-10-10f - ch19 ROUND 17: THE APPEARANCEIDS = THE EXACT GENUINE VALUES;
>   THE HELD ITEMS RENDER. The user's scrape (Character Appearance_2.txt): AppearanceIDs
>   = ArrayProperty [4 x AppearanceId] = Helmet/Chest/Legs/Feet with the EXACT genuine
>   RecordGuids + the shared TypeId 2616523457551378613 - the FastArray deltas = landed
>   AND applied. Everything value-based = the genuine-exact (the Customization
>   RandomSeed=1454, SharedAppearanceInfoId, MasterMaterialTables, RaceGenderAppearanceId,
>   bForceHideHeldItems=false, CharacterCreatorSubsystem = bound). MISSING = exactly the
>   OBJECT-REFERENCE set: SilhouetteMesh = NULL, MergedMesh/AssetLoader/Skeleton/
>   LODSettings/MergeableMeshes = 0. KEY NEGATIVE RESULT: "DECIMATED" = ZERO hits in the
>   GENUINE replay log too - the SilhouetteMesh = never in any server traffic = CLIENT-
>   COMPUTED from the race/gender data (SK-KAE-M = Kaelar Male, derived from
>   RaceGenderAppearanceId which we deliver). The in-world mesh assembly = NOT running
>   in ours: the KAE_M/REN_M "Recreating Clothing Actors" lines = at frames 117/123 =
>   BEFORE the world load = the character-select-preview signature (the M6-era note),
>   while the genuine = the assembly in-world at frames 752+. NEW USER OBSERVATION:
>   teleporting to the pawn shows TWO attached objects = the main-hand + the off-hand
>   items = RENDERING - the held-item appearance data (the weapon regions ~chSeq 972 in
>   the now-emitted tail) = landed and the held-item meshes = drawn = the attach/render
>   pipeline works on the pawn; the body mesh build = the remaining gate. The UISave
>   crash = the separate known client issue (unaddressed; the caller-chain dig =
>   deferred). NEXT: the IDA dig on the appearance component's in-world build trigger -
>   what starts the merge/silhouette pipeline (the RepKey handler, the AssetLoader) -
>   then v3.
> Updated: 2026-10-10e - ch19 ROUND 16: THE ARRAYS LAND, THE CLIENT CRASHES ON THE
>   KNOWN UISAVE NULL-DEREF. The user's run: the client IN-WORLD (no pacing timeouts -
>   the corrected ack compare throttled the chain properly), the pawn = still invisible,
>   the client crashed ~88s after launch. THE WINS: (1) the "not in parent actor"
>   errors = GONE - the actor remap worked; (2) SetChannelActor (ChIndex 19) = the
>   POSSESSED pawn (guid 16777218) - the ch19 channel = the possessed pawn's own channel,
>   matching the genuine semantics; (3) the FULL tail = received (the 30 bunches through
>   chSeq 431 = the AppearanceIDs delta, 259.4B) with ZERO protocol errors; (4)
>   FastArrayDeltaSerialize for EEquipSlotFRepHeldItemAppearanceMapElement = READING -
>   the equip-slot FastArray deltas = APPLYING for the first time; (5) the Sentry user
>   context = Race=Kaelar, Archetype=Mage - the CharacterCustomization = live client-
>   side; (6) the crash screenshot = in-world, the terrain + the name tag + a SHADOW
>   under the tag (something at the pawn = shadow-casting). THE CRASH (the minidump
>   parsed): code 0xC0000005 read at fault_addr=0x8, the RIP = RVA 0x3B82896 = the FIRST
>   instruction of sub_3B82890 (mov eax, [rcx+8]) = rcx = NULL - called from
>   sub_673E1D0 = the UISave ENVIRONMENT RESOLVER (the strings UISave_v9/Dev/QA/PTR)
>   with a NULL object - the SAME client-side UISave null-deref the M6-era run 6 hit
>   (movement-triggered, the mouse-look viewport messages right before the crash) - NOT
>   a new regression. The dump = sentry-native/reports/d76baaeb-6d5e-4845-bbc4-7d71b17e
>   28f6.dmp (the parse = the python minidump walk: the exception stream + the module
>   list + the crashing thread's stack from the Rsp). NEXT: the scrape (the AppearanceIDs
>   = the 4 slots, the SilhouetteMesh = non-null) -> the mesh build -> v3; the UISave
>   crash = the separate known client issue (the M6-era note).
> Updated: 2026-10-10d - ch19 ROUND 15: THE PARENT CHECK REJECTS THE HALFWAY REMAP -
>   THE ACTOR GUID NOW REMAPS TOO. The user's run: the client ENTERED THE WORLD (the
>   pacing held - the ack-paced waits all timed out but continued, so the chain drained
>   slowly and the session survived) - but the pawn = still invisible. TWO bugs found.
>   (1) SendAckPaced compared the carrier against InAckSeq = the client's OWN C>S packet
>   seq (the wrong space - the acks were flowing at 7681-7780 while our carriers = 15804)
>   - FIXED: compare against ClientAckOfServerSeq = parsed.AckedSeq = the client's
>   cumulative ack of OUR sequence space (the same field RetireAckedReliable uses).
>   (2) NEW ERROR 3x "UActorChannel::ReadContentBlockHeader: Actor component not in
>   parent actor" for exactly the three remapped components (PlayerInfo/BaseCharacterInfo,
>   PlayerCombatInfo/CombatInfo, CharacterAppearanceComponent): the log sequence =
>   SetChannelActor (ChIndex 19) = the capture's orphan pawn (2147477717 = guid
>   10341538), then the block's guid resolves to the ch4 pawn's component, then the
>   parent check (the component's owner vs the channel's actor) REJECTS the block. The
>   genuine semantics = ch19 IS the possessed pawn's own channel - the halfway remap
>   (the components = the ch4 pawn's, the channel's actor = the orphan) violates it.
>   FIXED: the actor guid (10341538) now remaps onto block.Pawn in ApplyGuidRemaps (the
>   SNA's actor at bit 0 of the region content + every tail fragment) and the chain
>   exports' outer actorRef = block.Pawn - the ch19 channel rebinds to the possessed
>   pawn, every block passes the parent check, the storage components (the exports'
>   outer = the actor) create on the possessed pawn too, and the orphan pawn disappears.
>   Suite green 411/0/5. NEXT: rerun -> the AppearanceIDs + SilhouetteMesh land on the
>   possessed pawn -> the mesh builds -> the pawn renders -> v3.
> Updated: 2026-10-10c - ch19 ROUND 14: THE TAIL BURST OVERFLOWED THE CLIENT'S
>   RELIABLE BUFFER - THE ACK-PACED SEND FIX. The user's run: the client never entered
>   the world, stuck on the loading screen in a reconnect loop. The log: the ch19 tail
>   WAS received (the sequences 610-617 = through the second GUIDExport, the sizes match
>   the extracted fragments exactly), then the client registered
>   ClosedConnectionsDueToReliableBufferOverflow and DIED - frame 802 = a FRESH
>   InitSequence handshake ("Welcomed by server") = the reconnect; the loop = each
>   reconnect re-bursts and re-overflows. ROOT CAUSE: the 19KB tail (25 bunches) sent
>   back-to-back while the client is on the loading screen (the net driver barely
>   ticked) overflowed its incoming reliable buffer. The client DOES ack during loading
>   (the acks flowed for the spawn sequence), so the fix = throttle to the client's
>   drain rate: SendAckPaced in NativeConnectSequencer - after each ch19 SendReliable,
>   wait (bounded 2s, the 5ms poll) for the client's cumulative ack (session.InAckSeq,
>   the circular 16-bit compare vs the carrier packet seq) to cover the carrier before
>   sending the next; the timeout = a safety valve that logs and continues. The spawn
>   sequence + ch14 + ch114 = unchanged (the proven path). Suite green 411/0/5.
>   NEXT: rerun -> the client in-world -> the scrape (the AppearanceIDs = the 4 slots,
>   the SilhouetteMesh populated) -> the mesh builds -> v3.
> Updated: 2026-10-10b - ch19 ROUND 13: THE USER SCRAPE DECODED + THE APPEARANCEIDS
>   LOCATED AT chSeq 983 - THE CHAIN CONTINUES PAST 958. The user's generative-session
>   scrape (Debugging/output/Appearance/Generated/): CharacterCustomization = FULLY
>   populated (RandomSeed=1454 = the exact genuine value, the colors/hair/eyes, DecalData
>   [2], DecalBlendGroups [2], bIsHelmetVisible/bIsCapeVisible, Gender/Race/Class, and
>   FaceMorphWeightMaps = ALL 84 MORPH ENTRIES + SectionsValues [30]) - the walk's bulk-
>   memcpy branch (sub_44E6B90) applied the whole struct in one shot. The Guid/TypeId
>   struct scalars (SharedAppearanceInfoId, RaceGenderAppearanceId, StatusEffectVFX-
>   MappingId, MasterMaterialTables) + bForceHideHeldItems=false = the genuine values.
>   MISSING (exactly the mesh-building set): AppearanceIDs = [0 entries] (the genuine =
>   4 equip slots Helmet/Chest/Legs/Feet), SilhouetteMesh = NULL (the genuine = SK_KAE_M
>   _A_0_DECIMATED_A_0), MergedMesh/AssetLoader = 0; the pawn's mesh component + the
>   MainHand/Offhand HeldItem components = zeroed (the held items = EXPECTED: their data
>   rides the later weapon-appearance region ~972 which we never emitted). THE DECODE:
>   the TypeId (2616523457551378613, shared by all 4 slots) + the 4 RecordGuids = ZERO
>   bit-level hits in the region-955 probe; the whole-capture byte-aligned scan found the
>   cluster at bytes 85431-85496 (19B wire-packed spacing) = pkt#118 = ch19/chSeq 983
>   (PartialCont-final) - a delta region AFTER everything we emit (we stop at 958).
>   TmpAppearanceIdsLocation (p2_appearance_ids_location.txt) + TmpCh19TailExtract
>   (p2_ch19_tail.txt, 25 fragments, 151108 content bits): the tail = the GUIDExport
>   partial-initials at 959/962/967/972 (pme=1, open=0), the content deltas between them,
>   a FULL reliable bunch at 971, and 983 = the final carrying the AppearanceIDs (the
>   TypeId at content byte 146, the RecordGuids at 154/173/192/211). SHIPPED:
>   AppearanceChainTailProbe (the 25 verbatim fragments) + the emitter extension (the
>   chSeq continuation at chSeqBase+5..+29, the ApplyGuidRemaps refactor applied per
>   fragment, AppendTailFragment mirroring the extracted flags with ExplicitHasPme/
>   HasPmeValue so the export fragments set pme without duplicating the export section).
>   Suite green 411/0/5. NEXT: rerun -> the AppearanceIDs + SilhouetteMesh land -> the
>   mesh builds -> the pawn renders -> then v3 (the synthetic emitter, the probes deleted
>   per Option-2).
> Updated: 2026-10-10a - ch19 ROUND 12: THE REMAPS LANDED, THE WALK NEVER MATCHES -
>   PROPERTY VALUES LIKELY NEVER APPLIED. Live run with the data-block remaps: the
>   remapped guids RESOLVED to the possessed pawn's components (BaseCharacterInfo =
>   PlayerInfo ...PlayerPawn_C_2147479035.BaseCharacterInfo loaded at the ch19 window;
>   Character Appearance = CharacterAppearanceComponent loaded + a SECOND replicator
>   created for it; zero NOT_IN_CACHE/failures). The pawn's CDO spawn creates its
>   components, so no "Instantiating sub-object" lines (the stably lookup = FOUND).
>   BUT: no visual change. IDA dig (the walk machinery fully mapped): sub_44E6570 =
>   the property-application walk - the match path reads the u16 pb (slot 48), calls
>   sub_44E0900 (the value reader = the set), reads the next handle (slot 51 SIP), and
>   recurses per array element (the 32-byte command records: +8 = the next command idx,
>   +10 = the element stride, +12/+16 = the data/value offsets, +22 = the FProperty idx,
>   +28 = the special-command flag -> sub_44E6B90). The match = the iteration counter
>   (state+0x2C, ++ per visit) == the expected handle (context+0x90 = the wire's current
>   handle, updated after each match). sub_44E4A40 = the initial section: the Mode-A
>   flag (*(repLayout+240))&1 -> sub_44E5420; the Mode-B path = the v30 bit + the SIP
>   handle0 + the 4B-if-v30, the walk context v47 = the first handle, the state = [data,
>   base, netguid][idx=0][count=*(a1+64)-1][counter=0]; SUCCESS = walk returns 1 AND the
>   first handle == 0 (the INIT-OK BP path; INIT-FAIL = the walk-0 OR the handle!=0).
>   WVAL/WNEXT = 0 in EVERY round = the walk's match path NEVER fired - even for the
>   ch19's data blocks (the REAL payloads with the properties). The ch3/ch4 chains =
>   the empty/A1 forms (the handle = 0, the commands all skipped = the expected walk
>   behavior), so the property application has NEVER been verified to work at all.
>   Also: the dispatcher's initial-section gate = a4 (the per-block bool) AND
>   !vtable+1200(*(a1+88)+120); the struct reader (sub_44E4620) runs on the same !v68
>   condition; the change section (sub_3F2DC60) always runs. SHIPPED: v34
>   walk-internals BP set (14 bps = the v33 set + WALK-ENTRY @0x44E659D logging
>   Idx/Cnt/Ctr/Exp, WALK-MATCH @0x44E65EC, WALK-EXIT1 @0x44E6A26). NEXT: rerun with
>   v34 -> the walk's runtime state shows why the match never happens (Cnt=0 = the
>   command copy empty; the counter never = Exp = the matching broken; WALK-MATCH
>   fires = the values apply and the visual gap is elsewhere) -> v3.
> Updated: 2026-10-09f - ch19 ROUND 11: ROOT CAUSE OF THE INVISIBLE PAWN FOUND - the
>   ch19 chain = THE POSSESSED PAWN's chain, and ours creates TWO pawns. User visual:
>   no change, no pawn, the default "player" name tag. The genuine session's log (the
>   replay-fed) shows the possession flow: "InternalLoadObject loaded PlayerPawn_C
>   ..._2147476974 from NetGUID <10341538>" IMMEDIATELY followed by "Sent RPC:
>   AoCPlayerControllerBP_C_2147478994::ServerAcknowledgePossession" on the SAME frame -
>   the ch19 chain's SNA creates the pawn, the parked PC Pawn property resolves, the
>   possession completes. The genuine ch4 = the NPC channel (Node_Villager/Goblin/
>   GatewaySentry), NOT the pawn. OUR FLOW: the ch4 chain (a remote-pawn-style chain,
>   component set Alignment/InteractInfo/Ability/Stats - mirrored from the remote pawn
>   chains ch78/94/111) creates the pawn block.Pawn = possessed = MESHLESS (empty
>   appearance, the v2c form); the ch19 chain (the genuine local-pawn chain, component
>   set BaseCharacterInfo/CombatInfo/OwnerInfo/Backpack/Equipment/QuestStorage/
>   RewardStorage/Character Appearance + the 26950b morphs) creates a SECOND pawn
>   10341538 = unpossessed orphan. The morphs process on the ORPHAN's components -
>   nothing the camera looks at. FIX (this round, minimal): the ch19 chain's three
>   data blocks remap onto the POSSESSED pawn's components - BaseCharacterInfo
>   (10341540) -> block.BaseCharacterInfo, CombatInfo (10341542) -> block.CombatComponent,
>   Character Appearance (10341554) -> block.Appearance; all with RandomHash rnds; the
>   same paths BuildPawnExportEntries registers. RemapGuid helper = the bit-level search
>   (the guids sit at non-byte-aligned bits: 839/1323/2247; byte-aligned LE searches miss
>   them). The 5 empty storage blocks + the SNA stay on the ch19 pawn (no ch4
>   counterparts; the orphan pawn is meshless/unpossessed = harmless). Suite green
>   409/0/5. NEXT: rerun -> the morphs land on the possessed pawn -> the pawn renders
>   with the capture's morphs -> then v3 = the full local-pawn chain rework (the
>   genuine 9-block form with the 5 storage components + the synthetic 83-morph table),
>   the probes deleted per Option-2. TERRAIN still broken/missing = the WP-streaming
>   track (separate, not this round).
> Updated: 2026-10-09e - ch19 ROUND 10: THE CHAIN VALIDATED END-TO-END, ZERO ERRORS.
>   Live run with the 8 upfront sub-object registrations: ZERO NOT_IN_CACHE, ZERO
>   ReadContentBlockPayload failures, ZERO quota/RepIndex/disconnect errors (the only
>   warnings = benign client noise: console re-registrations, string tables, player-
>   start fallbacks). ALL 8 sub-objects registered from the ch19 open's exports with the
>   exact capture tuples (BaseCharacterInfo/CombatInfo/OwnerInfo/Backpack/Equipment/
>   QuestStorage/RewardStorage/Character Appearance, all outer=[10341538 sid=60]
>   rnd=1860730596). The components INSTANTIATED and their replicators created:
>   CombatInfo, OwnerInfo, ItemStorageComponent x3 (Backpack/Equipment/QuestStorage),
>   RewardStorageComponent, and CharacterAppearanceComponent ("InternalLoadObject loaded
>   CharacterAppearanceComponent ...PlayerPawn_C_2147479001.Character Appearance from
>   NetGUID <10341554>" + "CreateReplicator ... Character Appearance"). The pawn spawned
>   (PlayerPawn_C_2147479001 on ch19, guid 10341538), session ~108s, clean quit, the
>   Owner remap verified (zero 10341530 references). Trace r8: INIT-OK 7 (the 3 payload
>   blocks' initial sections ran), FH 9 (the change header ran for the appearance
>   component's replicator with its Max-7 range list), WVAL/WNEXT still 0 (the walk's
>   success path evidently does not pass those exact addresses - instrument question,
>   not a blocker). CHAIN = VALIDATED. Remaining unknown: whether the morph VALUES
>   landed (the property sets are not logged) - confirm via the memory-reader scrape of
>   this session's CharacterAppearanceComponent or the visual. NEXT: v3 = the synthetic
>   83-morph table emitter replaces the verbatim region probe (AppearanceChainRegionProbe
>   deleted per Option-2), then the P2 closure.
> Updated: 2026-10-09d - ch19 ROUND 9: THE PAWN SPAWNS, THE 8 SUB-OBJECT BLOCKS
>   DEATH BY NOT_IN_CACHE. Live run with the fixed archetype leaf: the archetype
>   RESOLVED ("InternalLoadObject loaded PlayerPawn_C /Game/ThirdPersonCPP/Blueprints/
>   PlayerPawn.Default__PlayerPawn_C" for 9327572450991073355), the outer package
>   resolved (9839620482321143831), ZERO Unresolved-Archetype/Failed-path errors, and
>   the SNA SPAWNED THE PAWN: PlayerPawn_C_2147478998 on ch19, guid 10341538 (0x9DCCA2,
>   the verbatim SNA's actor), replicator created, alive until quit. The 3 remaining
>   ReadContentBlockPayload failures = the 3 sub-object blocks WITH payloads
>   (BaseCharacterInfo 337b, CombatInfo 90b, the 26950b morph block); the 5 empty
>   dynamics fail the header lookup silently (0-bit payloads - the dispatcher TotalBits
>   gate). ROOT CAUSE: the 8 stably-named sub-object guids were NEVER registered (8x
>   NOT_IN_CACHE). GENUINE STRUCTURE RECOVERED from the capture (TmpCh19OpenExports,
>   p2_ch19_open_exports.txt): the chain = region 955-958 (NO pme, NO ch19 open before
>   it) then GUIDExport partial-initial fragments ONE export each (chSeq 959=
>   BackpackComponent, 962=EquipmentComponent, 967=QuestStorageComponent, all checksum
>   0x24e4d927) then chSeq 972 = 8 exports in one bunch (AlignmentComponent 0x9DCCB8,
>   BaseCharacterInfo 0xaff9746f, CombatInfo 0xb9f1a7bc, AbilityComponent 0x9e63ae5c,
>   StatsComponent 0xf04938d2, OwnerInfo 0xf05c630d, Character Appearance 0x864dde37 +
>   one static asset), all outer=[0x9DCCA2 sid=60] with the shared Randomizer
>   1860730596. The genuine client queues unresolved blocks and re-processes when the
>   exports land ("Stably named sub-object not found" = 0 in the genuine replay log vs
>   8 in ours). FIX (simpler than the retry flow, ch4-chain-proven): register all 8
>   UPFRONT in the ch19 open's exports (path + NoLoad + checksum + actor-outer form,
>   SpawnEmitters.RandomHash-free - the capture tuples verbatim). Also remapped the
>   region's Owner guid (bit 690, the capture's PC 10341530) to block.PlayerController
>   (RandomHash-derived rnd matches the live ch3 registration 1471507811) - was an
>   "ignore (2)" owner miss. Content cloned before mutation. Suite green 408/0/5
>   (GameServer; Server 1 fail = the pre-existing live-only ClearTextGrpc).
>   NEXT: rerun -> 8 sub-objects resolve -> the 3 payload blocks apply (the 26950b
>   morph block lands on Character Appearance) -> the pawn renders with the capture's
>   morphs -> then the synthetic-table emitter (v3) replaces the verbatim region probe.
>   ROUND 17 ADDENDUM - the held items identified: the user's scrape of the
>   MeshComponents = MainHand.StaticMesh = SM_Scepter_1H_Initiate_0, OffHand.StaticMesh
>   = SM_Focus_OH_Copper_0 - the scepter = the EXACT weapon the chSeq-972 region carries
>   (the earlier survey's "Weapon_1H_Scepter") = the tail's weapon-appearance deltas
>   landed, resolved, and rendered end-to-end (the wire -> the components -> the meshes
>   -> the pixels). The held items = the genuine capture character's actual weapons. The
>   body mesh = the same component framework minus the merge pipeline - the remaining
>   gate = the silhouette/merge build trigger.

> Updated: 2026-10-05e (RUN 23 = run 22 on unchanged wire; the interior dig narrowed to the x64dbg ReceiveProperties trace) - run 23 reproduced run 22 exactly (no wire change between them; the disconnect IS the payload envelope). The interior dig state: the TRUE appearance payload ([145,7587), 7442b) (a) does NOT validate as a plain [bounded handle][SIP][value] stream at max 4..128, and (b) the 2.6 prelude walk STRUCTURALLY reads 3 pairs ending at +68 but the first handle = 1814402 (garbage-scale) - the prelude model is also wrong AS READ FROM BIT 0. Candidates: Mode-A named-map handles; a bRepLayout-export section inside the block; a bit shift from the [hasRep] out-param consumption. DEFINITIVE NEXT STEP: the x64dbg ReceiveProperties trace (the v28 instrument pattern) on the appearance replicator while the genuine capture plays - log the exact bit positions and handles the client reads; OR the IDA dig on sub_3F2DC60's caller for the stably-named replicator path. The oracle is sharp: the client itself surfaces the real handles (the Handle=20 error).
> Updated: 2026-10-09c - ch19 ROUND 8: THE ARCHETYPE SOLVED - it was in our own code
>   the whole time. The replay-fed session's AOC.log (16 refs, the client re-entered
>   several times): "RegisterNetGUIDFromPath_Client: ObjectId: 9327572450991073355,
>   PathName: Default__PlayerPawn_C, OuterGUID: ObjectId: 9839620482321143831" ->
>   "InternalLoadObject loaded PlayerPawn_C /Game/ThirdPersonCPP/Blueprints/PlayerPawn.
>   Default__PlayerPawn_C" - the ch19 archetype guid 0x817231B97E0AE84B = 932757245099107-
>   3355 = SpawnEmitters.PawnArchetypeObj = THE PAWN'S CDO (already emitted in the ch4
>   exports!). The ch19 actor = a pawn-class instance at the pawn's spawn location (the
>   decoded transform). The genuine leaf = the SHORT package name + a REAL outer guid
>   (the package object 9839620482321143831, whose registered path composes the full
>   resolution) - NOT the full path with a null outer (both prior forms resolved NULL).
>   FIXED: the leaf = [PawnArchetypeObj + "Default__PlayerPawn_C"] -> outer = [9839620482-
>   321143831 + "/Game/ThirdPersonCPP/Blueprints/PlayerPawn"], noLoad=false. Also: the
>   user's scrape (Debugging/output/Appearance/) = the genuine component's live values
>   (AppearanceIDs 4 equip slots Helmet/Chest/Legs/Feet, CharacterCustomization
>   RandomSeed=1454, SharedAppearanceInfoId, bForceHideHeldItems=false, SilhouetteMesh
>   SK_KAE_M_A_0_DECIMATED_A_0) = the v3 emitter's content inventory. Suite green 405/0/5.
>   NEXT: rerun -> the archetype resolves (the pawn CDO = already in the client's guid
>   table from the ch4 exports!) -> the ch19 actor spawns -> the 9 blocks apply (the
>   26950b morph block) -> the synthetic-table emitter (v3).
> Updated: 2026-10-09b - ch19 ROUND 7: THE ARCHETYPE OBJECT IDENTIFIED. The user's
>   memory-reader dump (Debugging/Default__Objects.txt): Default__CharacterAppearance-
>   Component EXISTS as an object in the client (the /Script class CDOs all exist), and
>   the decompiled PlayerPawn blueprint shows the appearance components = SUB-OBJECTS of
>   the pawn's CDO ("CharacterAppearanceComponent 'PlayerPawn.Default__PlayerPawn_C:
>   Character Appearance'"). UE component-archetype law: a component's archetype = the
>   CDO's sub-object, NOT the bare class CDO - that is why /Script/GameSystemsPlugin.
>   Default__CharacterAppearanceComponent resolved NULL. FIXED: the ch19 archetype leaf's
>   path = /Game/ThirdPersonCPP/Blueprints/PlayerPawn.Default__PlayerPawn_C.Character
>   Appearance (a /Game path, the client's loaded pawn package, the same family as the
>   proven pawn-archetype leaf; guid unchanged = 0x817231B97E0AE84B = the SNA's own
>   byte-exact archetype read; noLoad=false). Suite green 405/0/5. NEXT: rerun -> the
>   archetype resolves (the CDO sub-object = found in the loaded pawn BP) -> the ch19
>   actor spawns -> the 9 blocks apply (the 26950b morph block lands on the component)
>   -> then the synthetic-table emitter (v3).
> Updated: 2026-10-09 - ch19 ROUND 6: TWO FIXES LANDED. (1) The pme declaration: the
>   exports now parse AND register - "ReceiveNetGUIDBunch 1 NetGUIDs. ChIndex 19" +
>   "RegisterNetGUIDFromPath_Client: ObjectId: 9327572450991073355 PathName:
>   /Script/GameSystemsPlugin.Default__CharacterAppearanceComponent" - the archetype's
>   leaf = REGISTERED for the first time. (2) The error CHANGED from "Guid not
>   registered!" to "Unresolved Archetype GUID. Path: <the path>" = the path's OBJECT
>   resolves NULL (the load never attempted): my leaf had NoLoad=1 while the proven
>   pawn-archetype leaf = noLoad: false. FIXED (noLoad: false). ALSO: the complete-chain
>   archetype survey (TmpWeaponChainSna): the deltas' archetype = 0x5BBA1FB9000 (leaf
>   bytes in 12 packets), the character chain's = 0x817231B97E0AE84B (leaf in the LOST
>   bunch 954 only). Suite green 405/0/5. NEXT: rerun -> the archetype LOADS (the
>   /Script CDO resolves) -> the ch19 actor spawns -> the 9 blocks apply (the 26950b
>   morph block) -> the synthetic-table emitter (v3).
> Updated: 2026-10-08d - ch19 ROUND 5: THE CHAIN FULLY OPENED - "ReceivedNextBunch:
>   Channel now fully open. ChIndex: 19" - the alignment fix held (no corrupt-bunch, no
>   byte-alignment error; the 5 bunches = Seq 853-856 + the open all received). New
>   failure: the SNA read guid1 = garbage (0xFC15D09600000002) and "Unresolved Archetype
>   GUID ... ObjectId: 25769803776 (0x600000000)" - with NO ReceiveNetGUIDBunch for ch19
>   in the log. Root cause: the open bunch's header said pme=0 (the rewritten emitter's
>   AppendFragment hardcoded PackageMapExports = []) while the export bytes sat in the
>   payload - the client honors the header, skips ReceiveNetGUIDBunch, and reads the SNA
>   from the exports' bytes. FIXED: the exports are now declared in the header
>   (PackageMapExports = [.. exports], the ch14 pattern) AND carried in the payload.
>   Suite green 405/0/5. NEXT: rerun -> ReceiveNetGUIDBunch parses the leaf -> the
>   archetype registers (RegisterNetGUIDFromPath_Client ... Default__CharacterAppearance-
>   Component appears) -> the SNA's archetype resolves -> the ch19 actor spawns -> the 9
>   blocks apply (the 26950b morph block) -> then the synthetic-table emitter (v3).
> Updated: 2026-10-08c - ch19 ROUND 4: the client's OWN log gave the smoking gun -
>   "Corrupt partial bunch. Initial partial bunches are expected to be byte-aligned.
>   BitsLeft = 841." - the open bunch's 841-bit export payload (841 % 8 = 1) was rejected
>   BEFORE the exports were even parsed (no archetype registration logged); the ch14 open
>   = 923B exactly (7384 bits, aligned), which is why it passed. Also confirmed: the
>   archetype guid the client read = 0x817231B97E0AE84B EXACTLY (= our decoded value; the
>   earlier decimal mismatch was a mental-hex error), and the client's chSeq-520 bunch =
>   our ch19 open (bReliable/bPartial/bPartialInitial all correct, "Created channel 19 of
>   type Actor"). FIXED: the open payload is padded to a byte boundary (841 -> 848 bits,
>   7 zero bits after the export section); the content fragments (7616 = 952B) were
>   already aligned and the final fragment is exempt (the check is initial-only). Suite
>   green 405/0/5. NEXT: rerun -> the exports parse -> the archetype leaf registers ->
>   the SNA's archetype resolves -> the actor spawns on ch19 -> the 9 blocks apply (the
>   26950b morph block lands) -> then the synthetic-table emitter (v3).
> Updated: 2026-10-08b - ch19 ROUND 3: the SNA's actor guid read BYTE-EXACT on the wire
>   ("Unable to read Archetype for NetGUID ObjectId: 10341538 = 0x9DCCA2 | ServerId: 60 |
>   Randomizer: 1860730596" = our probe's actor) - and the failure is now precise: the
>   ARCHETYPE guid (0x817231B97E0AE84B) = "Guid not registered!" - it is NOT pre-known to
>   the client (unlike the level guid, which the client resolved from its own asset data).
>   The archetype = the appearance component's class CDO; the genuine session's leaf rode
>   the lost bunch 954. FIXED: the ch19 open bunch now exports the archetype's leaf
>   ([guid=0x817231B97E0AE84B|0|0 via FromU64][path=/Script/GameSystemsPlugin.
>   Default__CharacterAppearanceComponent][NoLoad][outer=null]). Suite green 405/0/5.
>   NEXT: rerun -> the archetype resolves -> the actor spawns on ch19 -> the 9 content
>   blocks apply (the morph block's 26950b = the 83 morphs land on the component). If the
>   /Script path guess is wrong, the AOC.log names it; the trace (v33 dd64) shows the
>   consumption. Then the synthetic-table emitter (v3).
> Updated: 2026-10-08 - CH19 CHAIN FULLY DECODED + the emitter rebuilt. The decisive
>   corrections: (1) pkt#79's raw bytes = the SNA's 3 GUIDs in a row (the actor
>   0x9DCCA2|60|0x6EE87EE4, the archetype 0x817231B97E0AE84B|0|0, the level
>   0xE42F6AFE6AC5E219|0|0 = the Verra PersistentLevel, the SAME level guid as ch14);
>   (2) the archetype/level = STATIC guids (sid=0, rnd=0) the client resolves from its
>   OWN asset data (the level proved it: "InternalLoadObject loaded Level ... from
>   NetGUID <ObjectId: 16442478405498561049 | ServerId: 0 | Randomizer: 0>") - NO export
>   leaf needed; (3) EVERYTHING decoded as "blocks from bit 0" (incl. the "SIP 7442
>   payload", the h=5/pb=112 reads, the "stably@128") = the SNA's header bytes misread -
>   the SpawnHeaderReader decodes the region PERFECTLY (loc = [-777664.5, 616578.7, 15952]
>   = the pawn's spawn location, rot [0, 90.91, 0], ends at bit 487); (4) the REAL blocks
>   from 487: [ActorRootRepLayout 332b][stably 0x9DCCA4 337b = RandomChar][stably
>   0x9DCCA6 90b][5 empty dynamic 0x9DCCA8..0x9DCCB0][stably 0x9DCCB2 26950b = THE MORPH
>   BLOCK] - 9 blocks, ALL sid=60, stride-2 guids, EXACT END at 29350. The genuine ch19 =
>   this content in 4 fragments at exactly the 7616-bit boundaries (7616*3 + 6502).
>   The emitter rebuilt: AOC_SEND_APPEARANCE_CHAIN 1 -> [open bunch pme=0 no exports]
>   + the region content verbatim in 4 fragments. Suite green 405/0/5. NEXT: live run
>   (the chain validates end-to-end if the client resolves everything in-chain; watch
>   for parked guids on the stably blocks) -> then the synthetic-table emitter (v3) with
>   our decoded 83-morph table.
> Updated: 2026-10-07b - ch19 TRACE ROUND 1: the chain REACHED the client - the ch19 open
>   bunch was parsed as an export bunch but FAILED at "ReceiveNetGUIDBunch: NumGUIDsInBunch
>   > MaxSerializedNetGuids (33554468 / 2048)" - 33554468 = 16777234 << 1 = our appearance
>   ObjectId shifted one bit: the client's export-count read landed ON the guid bytes =>
>   the fragA bunch header was misaligned. Root cause: my context used ExplicitHasPme/
>   HasPmeValue while the proven ch14 open drives the pme bit via PackageMapExports and
>   sets BClose/PartialCustomExportsFinal explicitly. FIXED: AppendFragment now mirrors
>   BuildCh14OpenBunch's context byte-for-byte. Note: the bunch WAS processed on ch19
>   (the header parsed, ReceiveNetGUIDBunch ran) - the transport + channel-open machinery
>   works; only the header bit alignment was off. NEXT: rerun with the same v33 dd64 ->
>   the exports register -> the content block (guid/stably/SIP 7442/payload) applies ->
>   the read-site BPs show the consumption path (INIT vs the change loop vs neither).
> Updated: 2026-10-07 - ch19 CHAIN EMITTER (v3 probe) SHIPPED. The bit dump + hand decode
>   re-confirmed the region-955 form: [guid 128b byte-aligned at bit 0 (obj 0x9DCCA2 sid=60
>   rnd=0x6EE87EE4)][stably@128=1][SIP@129=7442][payload [145,7587)] - the SAME sub-object
>   block form as ch4's, on its own channel. The probe: AOC_SEND_APPEARANCE_CHAIN (default
>   off) -> AppearanceChainEmitter opens ch19 = the exports-only partial-initial (the
>   "Character Appearance" leaf, the ch4 7th-entry form) + the content fragments
>   ([hasRep=0][isActor=0][guid=block.Appearance][stably=1][SIP 7442][genuine payload bits])
>   split at 7616b. The round's question: WHICH client path consumes the ch19 payload (the
>   v31/v32 rounds proved both the initial section and the plain change loop reject it as
>   ch4 data - field 5 invalid / Handle=65; the ch19 context = the missing variable, since
>   the ch19 block's object/class binding comes from ch19's own exports). Trace with the
>   v32 dd64 (INIT/RD50/RD51/PB + INIT-OK/FAIL) + the FH BP. Suite green 401/0/5.
> Updated: 2026-10-06i - STRUCTURAL BREAKTHROUGH (v32 trace + block map). The v32 round
>   proved hasRep=1 ALSO fails on the "7442-bit payload" (INIT-FAIL, Handle=65, 0 walk
>   hits) - BOTH forms fail on bytes the genuine client accepted, so the genuine block was
>   never applied at all: the dispatcher's TotalBits gate SKIPPED it. Re-examining the
>   original region-955 header report shows the "SIP@129=7442 -> payload [145,7587)" was a
>   MIS-SLICE: the region is MANY content blocks (blk0 @0 = the channel-actor block
>   [isActor=1] 20b payload; blk1 @30 = a sub-object; blk2 @279 = a 98b block; ...), the
>   stably "Character Appearance" block on the pawn channel is 0-PAYLOAD (= v2b, FINAL
>   FORM), and the MORPH DATA RIDES THE ch19 BLOCK CHAIN - a channel the emulator has
>   never emitted (the sequencer only opens ch3/4/5/14/114). TmpRegion955BlockMap walked
>   the region with the production ContentBlockReader: ~8 clean blocks then desync (the
>   later "blocks" with ASCII guids = morph-entry bytes misread as headers) - the ch19
>   block grammar (esp. the dynamic class-guid sub-object forms carrying the morph
>   payloads: RandomChar @1153, Nose_Bridge_Hooked @10604, ...) is the v3 decode target.
>   v3 PLAN: open ch19 with the appearance chain (channel-actor block + sub-object blocks)
>   carrying the synthetic morph table. NEXT: decode the ch19 block chain grammar
>   (ContentBlockReader desync at blk5) -> emit the ch19 chain -> the visible pawn.
> Updated: 2026-10-06h - v31 TRACE ROUND 3: the probe worked - the client read our
>   genuine-payload block with Max=7 at Pos=0 Total=7442 (RD50/RD51/PB lines: Max=7, the
>   first entry h=5 pb=112 - matching the hand decode exactly), then FAILED with a NEW
>   error: "ReceivedBunch: Invalid replicated field 5 in CharacterAppearanceComponent".
>   The dispatcher's field-validation site (off_A8AA790 @ 0x3f3039f): a matched handle's
>   property record (24B: FProperty*|tag, fieldIndex@+8, ...) must carry a non-null native
>   FProperty; handle 5's record failed. Since the GENUINE session never failed here, the
>   genuine block was almost certainly NEVER consumed as a pure change stream - the
>   hasRep=1 initial-section hypothesis is back on the table (the v2 live Handle=65 run
>   may have failed on a half-built layout state, or the walk consumes more than modeled).
>   v32 SHIPPED: the probe flag now selects the header form (AOC_SEND_APPEARANCE_GENUINE 1
>   = hasRep 0, 2 = hasRep 1) and x64_bp_setup_v32_init_walk.dd64 instruments the initial
>   section's walk (INIT entry with Ar Total, INIT-OK @ 0x44e4d10, INIT-FAIL @ 0x44e4cb0,
>   WVAL pb @ [rbp+0x6F] via 0x44e6731, WNEXT handle @ [rbp+0x7F] via 0x44e6799) plus the
>   v31 change-loop sites. NEXT: trace round 4 with the flag = 2 -> the walk's actual
>   (pb, nextHandle) consumption of the genuine bytes -> the grammar -> v3.
> Updated: 2026-10-06f - v30 x64dbg TRACE ROUND 1 + v2c. The trace (FH BP @ sub_3F2DC60
>   entry) landed: Mode=0 (ranged) live-confirmed; the FH rows dump full contiguous range
>   lists (the 1032-property pawn/PC class: [0,13) [13,17) [17,98) [98,1025) [1025,1031),
>   encoding Max = head.start+1+head.count = a per-class CONSTANT). Two discoveries: (1) the
>   dispatcher gates the whole apply path on if (subReader.TotalBits != 0) - v2b's 0-bit
>   appearance payload (and the 5 stably blocks) NEVER reach sub_3F2F820/sub_3F2DC60 (that
>   is why they cannot fail); (2) handle 0 = a NULL property, the change stream has NO
>   terminator and ends at exhaustion - the earlier Max sweep aborted valid decodes at
>   handle 0. Corrected sweep (2..4096, run-to-exhaustion) still yields NO exact decode of
>   the 7442-bit genuine payload under a single constant Max - so either the appearance
>   class's Max is outside the sweep, the payload has an initial-section prefix, or the
>   framing differs. v2c SHIPPED: the appearance payload = the 9-bit A1 form [v30=0][SIP 0]
>   (proven safe) - NONZERO, so it crosses the TotalBits gate and sub_3F2DC60 fires for the
>   appearance object: the NEXT trace round captures the appearance class's RepLayout +
>   Mode + range list directly. Suite green. NEXT: trace round 2 (same v30 dd64, no
>   rebase needed) -> the appearance range list -> Max -> decode the genuine stream -> v3.
> Updated: 2026-10-06c - P2 v2b LIVE GATE CROSSED: client in-world, zero terminator errors,
>   CharacterAppearanceComponent binds (RegisterNetGUIDFromPath + InternalLoadObject loaded),
>   ServerAcknowledgePossession sent, ~52s stable session, zero RepIndex/quota errors. NPC
>   replicators also created (Goblin_LanguidGoblin, Guard_Soldier) - the N1 path is alive.
>   Pawn still invisible (expected: v2b sends no appearance data) and terrain still partial
>   (WP streaming, tracked separately). sub_3F2C340 pin: the dispatcher's initial-section gate
>   = the block's FIRST header bit (bHasRepLayout), bit1 = isActor, then GUID, then stably.
>   Consequence: the earlier [1][SIP 65] reading of the genuine payload was a misread - with
>   hasRep=0 the whole 7442-bit payload is a PURE sub_3F2DC60 change stream. v3 decode opened
>   (AppearanceTerminatorWalk.Decode_Genuine_Payload_As_Change_Stream, Max sweep): the
>   change-stream handle Max is layout-derived per range (sub_14F5520 = the variable-width
>   bounded code, value+nextWeight >= Max early exit; Max = rangeStart+1+count from the
>   RepLayout range list = RUNTIME data) - offline decode blocked; max=512 hints [h=261,
>   pb=7087] with 7087+355 = 7442 exactly (one giant morph-blob value) but is unpinned.
>   NEXT = x64dbg trace of sub_3F2DC60 on the live client (log handle+Max+pb per read while
>   the genuine capture plays) to pin the range list, then emit the morph change stream (v3).
> Updated: 2026-10-06b - P2 v2 SHIPPED, live run KILLED it, v2b SHIPPED. Live run with the
>   2026-10-06a 129-bit genuine-shape section: "Invalid property terminator handle -
>   Handle=65" - the client read [v30=1][SIP 65] correctly but the parent-command walk
>   (sub_44E6570) completed WITHOUT matching command 65. The dispatcher dig
>   (sub_3F2A2A0 -> sub_3F2F820) explains everything: (1) sub_44E4A40 (the terminator-checked
>   initial property section) is gated on the bool sub_3F2DA40 writes per content block
>   (bHasRepLayout-derived); (2) after it, the payload continues as a sub_3F2DC60 CHANGE
>   loop (bounded slot50 handle + slot51 payload-bits + value; struct props -> sub_44E4620,
>   function props -> sub_3F33E80 RPC dispatch) - so the genuine 7313-bit tail is the change
>   stream, not ReceivedRPC, and the genuine appearance blocks ride hasRep=0 (regions
>   959/962) = the client SKIPS the initial section entirely for them; (3) any nonzero
>   payload under hasRep=1 must satisfy the class's parent-command walk, which no synthetic
>   payload can (we lack the layout). v2b = the appearance block emits the 5-proven-stably
>   shape byte-for-byte: hasRep=1 + stably=1 + SIP(0) + ZERO payload bits (zeros are safe
>   under both interpretations). Component binds with the DEFAULT appearance; the morph
>   weights = v3 (decode the hasRep=0 change stream: bounded-handle + pb + value entries).
>   Tests: PawnAppearanceEmitterTests 4/4, full GameServer suite 397/0/5. NEXT: live rerun
>   (v2b oracle: no terminator error, binds, default-appearance body renders), then v3.
> Updated: 2026-10-06 - P2 terminator-envelope PIN. IDA: the "Invalid property terminator
>   handle" string xrefs to sub_44E4A40 only (the client's ReceiveProperties: Mode-A flag at
>   (*(repLayout)+240)&1 -> sub_44E5420, else the inline path); vtable slot 51 (off_A8A13A8+408)
>   = sub_14F5750 = the SIP reader. Wire grammar (Mode-B): [1 bit v30][SIP handle0][4B if v30]
>   then per property [u16 payloadBits][value][SIP next][4B if v30] until a 0 handle
>   (sub_44E6570 walks parent commands, reading only when its counter == the current handle);
>   success requires the final handle == 0. RUNS 22/23 EXPLAINED OFFLINE: the v1 morph array's
>   byte0 0x52 (count=82, even) fed the v30 bit, and the first SIP from bit1 = 20 - the walk
>   never matched command 20 and the terminator check failed with Handle=20 (reproduced in
>   AppearanceTerminatorWalk.Walk_Our_V1_Payload). GENUINE payload (region 955, [145,7587),
>   7442b) decodes clean: [1][SIP 65][4B][u16 32][32 zero bits][SIP 0][4B] = 129 bits, then a
>   7313-bit post-ReceiveProperties tail (ReceivedRPC; "RandomChar" at rpc+879, the morph
>   list head; the 83 named morphs sit in later region blocks, unlocated - v3). v2 SHIPPED:
>   WriteAppearanceBlock emits the pinned shape with the two discarded 4-byte words zeroed
>   (dead store in the decompile; Option-2 clean). AppearanceMorphTable kept for v3.
>   Tests: PawnAppearanceEmitterTests 4/4 (payload self-decode under the client grammar,
>   fragment shape back to the run-16 pair), full GameServer suite 397/0/5; DocTests
>   backticked-path fix (ReplicationGrammar.md ch114 lines) 9/9. NEXT: live rerun (v2 oracle:
>   no terminator error, component binds, default-appearance body renders), then v3 = the
>   RPC-section decode for the morph weights.

> Updated: 2026-10-05d (RUN 22: THE APPEARANCE BINDS - the replicator creates; the payload envelope = the last gate) - run 22 (7616-bit fragments): the client received all 4 fragments and AOC.log shows the FULL binding chain: "Character Appearance has network checksum 0" -> RegisterNetGUIDFromPath_Client (16777234|60, path "Character Appearance", outer=pawn) -> InternalLoadObject loaded CharacterAppearanceComponent ...PlayerPawn_C_2147479044.Character Appearance -> CreateReplicator - creating new replicator for Character Appearance. THE DISCONNECT: "LogRep: ReceiveProperties: Invalid property terminator handle - Handle=20" -> UNetConnection::Close. The client parses the stably payload as a PROPERTY STREAM (sub_3F2DC60); our v1 raw morph array lacks the property envelope. The genuine payload ([145,7587), 7442b) does NOT validate as a plain [bounded handle][SIP][value] stream at any max 4..128 (AppearancePropertyEnvelope -> p2_appearance_propstream.txt; max=96 reached 6450/7587, h=72 pb=6032) => the interior opens with the 2.6 NESTED PRELUDE (sub_44E55B0) or the Mode-A named-handle form. NEXT: pin the interior via the client's ReceiveProperties x64dbg trace (the v28 instrument pattern) or the prelude IDA dig; v2 = wrap the morph array in the genuine envelope.

> Updated: 2026-10-05c (RUN 20 = THE MTU LESSON - the fragment cap is 7616 bits, not 8191; fix shipped, suite 393/0/5) - run 20 (AOC_SEND_PAWN_APPEARANCE on): the client STUCK on loading. AOC.log smoking gun: "Malformed_Packet: Received Packet with bytes > max MTU" + "UIntrepidNetDriver::TickDispatch: Socket->RecvFrom: 12 (SE_EMSGSIZE)" - the two 8191-bit content fragments = 1051-byte datagrams; the client DROPS them at the socket; then "Queuing bunch with unreceived dependency: 1003 / 1001" parks ch4 forever (the pawn never opens, the possession's pawn GUID stays unresolved). KEY TRANSPORT FACT: the arrival probe's acks are CUMULATIVE - acked=True is NOT delivery proof (acked THROUGH 7157 covers lost 7150/7151). THE WIRE FRAGMENT CAP = 7616 bits = the genuine region#49 middle fragments (7616+7616+7616+6502, ~980B packets); every bunch the client ever accepted was <= ~950B. FIX: SpawnEmitters fragment Cap 8191 -> 7616 (the export + content fragments), the bit-wise non-aligned split unchanged; PawnAppearanceEmitterTests cap assertions 7616; 4/4 + full suite 393/0/5; the host rebuilt 13:18. The 4-fragment shape stays (7616+7616+~5005 content). NEXT: live rerun - the appearance bind + the mesh-set lines + the body render.

> Updated: 2026-10-05b (P2 EMITTER SHIPPED - the Character Appearance block + the 7th export leaf + the multi-fragment pawn open; suite 393/0/5) - (1) THE GRAMMAR VALIDATED END-TO-END on a COMPLETE region: the chSeq-972 chain (78235b, the weapon-appearance data) walks with the IDA-confirmed block grammar to the EXACT end (78235/78235) with every guid passing the session invariant (sid=60, rnd=1860730596); the guids = the stride-2 range 0x9DCCA4..0x9DCCBE (the same range as the appearance block's 0x9DCCA2); the big payloads = the multi-chunk SIPs (147b/155b = 3-4 chunks) exactly as sub_14F5750 reads them (AppearanceEnvelopeWalk -> p2_appearance_envelope.txt). (2) THE EMITTER SHIPPED: AppearanceMorphTable.cs = the Option-2 synthetic table of the capture character's 83 face morphs (name + weight, entry grammar [u32 len][name+NUL][u32 0][f32 w][1 bit] = 32+8*len+65b; RandomChar's entry wraps the opaque numeric zone and is omitted from v1); PawnV3BlockGenerator.WriteAppearanceBlock = the 8th/FINAL content block [1][0][full128 pawn+18][bStablyNamed=1][SIP(payloadBits)][payload] (the IDA stably early-return form); SpawnEmitters.BuildPawnExportEntries + the 7th leaf ("Character Appearance", the run-6 actor-outer + HasChecksum shape, checksum 0 like the 6 proven components); BuildPawnSpawnFragments extended to the N-fragment partial chain (initial + conts + final, each <= 8191-bit BunchDataBits, the bit-wise non-aligned split, ChName on every reliable fragment). CLI: AOC_SEND_PAWN_APPEARANCE (DEFAULT-ON; OFF = the byte-exact run-16 2-fragment shape). Wiring: NativeConnectSequencer -> PlayerPawnSplicer.Assemble(block, profile, includeAppearance). (3) TESTS: PawnAppearanceEmitterTests 4/4 (the 7th leaf form; the 8-block stream round-trips through ContentBlockReader with the morph payload self-decoding all 83 names+weights; the 4-fragment split under the cap reassembling to the identical 8-block stream; the OFF path = the 2-fragment run-16 shape). Full suite 393/0/5. The Aoc.Server host REBUILT explicitly (the binary timestamp verified). (4) LIVE RUN ORACLE (user): the client binds CharacterAppearanceComponent ("Character Appearance" in AOC.log), the mesh-set recreation lines fire at spawn (the REN_M/KAE_M signature), and the pawn body renders; zero new warnings / zero RepIndex errors. RISK (named): the payload's property envelope is the morph array only (v1) - if the client's CharacterCustomization deserialization rejects it the A/B flag isolates the change and the decode informs v2.

> Updated: 2026-10-05 (P2 ENVELOPE IDA DIG COMPLETE - the client's appearance-payload read grammar fully pinned; the missing-initial mystery solved) - (1) THE CLIENT READ GRAMMAR (IDA, RVA, imagebase 0): ReadContentBlockHeader sub_3F2C340 = [bit bOutHasRepLayout][bit bIsActor][SubObjNetGUID = ALWAYS the full 128-bit IntrepidNetGuid via sub_42740F0/sub_141E960 (NO SIP-index form on the wire; guid ObjectId==1 = the path-follows sentinel: 1 flags byte + recursive outer guid + path FString + optional u32 checksum; guid==0 = null)][bit bStablyNamed] -> stably=1 RETURNS immediately (no bDeleted/class/outer); stably=0 -> version-gated bDeleted+CloseReason byte (ver>=30) + class guid + bOuterIsActor+outer (ver>=18). ReadContentBlockPayload sub_3F2DA40 = channel-actor -> 0-bit sub-reader, else slot-51 SIP(NumPayloadBits) (sub_14F5750 = the LSB-continuation chunked varint, 8-bit chunks, 7 data bits, max 5 chunks) then sub_14F5CB0 = the sub-reader with the payload bits copied BIT-WISE from the parent's current position (no byte alignment). The property loop sub_3F2DC60 (ReadFieldHeaderAndPayload) = [bounded handle][slot-51 varint payloadBits][value sub-reader] x k; the flag (*(context)+240)&1 = the MODE A/B selector (Mode A = the named handle->FProperty hash map with Max=mapCount; Mode B = the range-based bounded handle with Max=rangeStart+1+count) - this REFINES the 2.6 nested-prelude interpretation: that bit is the handle-mode selector, not a separate prelude flag. (2) THE MISSING-INITIAL MYSTERY SOLVED: ch19's chSeq-954 initial fragment is GENUINELY ABSENT from the whole capture (a dropped UDP packet) - ch17 and ch18 pawn opens are 2-fragment chains [954,955-final], ch19 = the LOCAL player's pawn = a 5-fragment chain [954(absent),955,956,957,958-final] = the 2026-08-10 memory's "5 partial fragments" count EXACT; ch17/ch18 = distant players = the CDO-shell opens (no appearance data), ch19 carries the appearance. The region#49 (955-958, 29350b) = the TAIL of the appearance block's payload; the appearance block's guid = 10342562|60|1860730596 (byte-aligned at the region's bit0, the session's ServerId+randomizer byte-exact) with its [1][0] header bits ending the absent initial. (3) THE MORPH ARRAY = contiguous 10604..29343 (84 entries, the strides verified across every candidate block boundary), entries = [u32 len][name+NUL][f32 w1=0.0][f32 w2=weight][1 bit] = 32+8*len+65 bits. (4) REMAINING FOR THE EMITTER: the payload's property envelope - the CharacterCustomization property's handle number and the exact TMap serialization form (the FName-as-FString key form + the 2-float+1-bit value vs TMap<FName,float>) - one more focused decode pass on the FName/TMap SerializeItem, then the Phase-B emitter (the 8th/final stably block + the 7th export entry + the multi-fragment chain + AOC_SEND_PAWN_APPEARANCE).

> Updated: 2026-10-04i (P2 PHASE A: THE APPEARANCE-PAYLOAD DECODE - the morph table extracted; the entry grammar pinned) - P2 (player completeness, the visible pawn) started per the approved plan; morph values = the capture's decoded table (user-confirmed; per-character mapping = M4, deferred). Phase A shipped `src/Aoc.GameServer.Tests/PawnAppearanceDecode.cs` (4 diagnostics -> p2_appearance_decode.txt / p2_appearance_structure.txt / p2_appearance_ch19.txt / p2_appearance_morphs.txt). (1) THE APPEARANCE OPEN = region#49: ch19, the partial chain chSeq 955->958 (4 fragments 7616+7616+7616+6502), reassembles to 29350 bits (3669B) = EXACTLY the 2026-08-10 memory's appearance-open total (that memory's offsets/CRC came from a gone capture; the size was right); the 2026-09-01 "ch114 pawn open" identification is PROVEN WRONG (ch114 ChSeq 954 = the terrain cell, decoded in Ch114OpenDecode). (2) THE MORPH-ENTRY GRAMMAR PINNED: [u32 len][name+NUL][f32 w1][f32 w2][1 bit] = 32 + 8*len + 65 bits = EXACTLY 249 bits for an 18-char name (the 2026-08-10 model confirmed); w1 = 0.0 constant, w2 = the morph weight, the trailing bit = 0; validated across 80+ consecutive entries. (3) THE MORPH TABLE = 84 entries extracted (RandomChar + Nose_Bridge_Hooked..Eyebrows_Shape2, weights Temples_Width=-0.7 / Cheekbone_UpDown=0.74 / Chin_Jutt=0.455 / Lips_Top_Thickness=0.845 / Nose_Broken_Left=0.469 / ...) + a separate weapon-appearance entry ("Weapon_1H_Scepter") in the chSeq-972 region (78235b) = the weapon-appearance sub-object's data. (4) THE CANDIDATE PAYLOADS CONTAIN NO FSTRINGS OUTSIDE THE MORPH ENTRIES (the FString locator = 0 hits in the census candidates) - consistent with the SDK shape: CharacterAppearanceComponent's net props = AppearanceIDs (TArray<FAppearanceId>), SharedAppearanceInfoId, CharacterCustomization (FCharacterCustomizationSaveData), bForceHideHeldItems (SDK/GameSystemsPlugin_classes.hpp:17811); the client's mesh-set assignment keys on record GUIDs (the DecalScale/MeshSet log lookups). (5) REMAINING (THE ENVELOPE): the property-stream structure wrapping the morph array is NOT pinned - the region's block walks desync at the block after blk2 (SIP garbage); the 1153-bit prefix reads like the AppearanceIDs (6x24B entries, first GUID 0x9DCCA2 near the pawn's range); the "RandomChar" entry (the first, @bit1153) carries a 9331-bit non-FString tail that does NOT match the SDK decal arrays at that position. NEXT: the IDA dig on the client's read of the appearance payload (the RepLayout + the property-loop max), then the Phase-B emitter (the 8th/final stably block + the 7th export entry + the multi-fragment chain + AOC_SEND_PAWN_APPEARANCE).

> Updated: 2026-10-04h (IDA DIG ROUND 1: the WP/streaming ground - the client's WP transaction machinery is OFF (IsUsingMakingVisibleTransaction=0, IsServerStreamingEnabled=0); "Newly mapped outer" = pure bookkeeping after the client's own async LoadPackage; the client HAS live streaming-level machinery (the 1EWSRT unload notification = client-side cell loads); the ack-handler thunk = unreachable behind an IDA-misparsed function bound) - (1) THE WP CONTEXT (AOC.log, UWorldPartition::Initialize Context): World NetMode=Client, IsServerStreamingEnabled=0, IsServerStreamingOutEnabled=0, IsUsingMakingVisibleTransaction=0, IsUsingMakingInvisibleTransaction=0 - the client's WP does NOT use the making-visible transaction machinery (the SULV requests = plain level-visibility notifications) and the flag=0 for a client is natural (not a world setting). (2) THE PENDING RESOLUTION (IDA sub_4252970 = UPackageMapClient's guid-resolution tail): "Newly mapped outer (%s) removing from pending" (verbosity 5) = pure bookkeeping - the GUID's object exists because the client's own async LoadPackage completed; NO WP notification in this path; 104-byte stride per GUID entry. (3) THE CLIENT-SIDE CELL LOADS ARE HAPPENING: NotifyStreamingLevelUnload (_Generated_/1EWSRT32BCI11G7JM86X1EJ19) = the client's C>S level-streaming notification - the client HAD a sub-level level instance loaded and unloaded it - its own WP streaming machinery is alive and makes local cell decisions. (4) THE ACK-HANDLER THUNK (0x441e00, the (FName,codeptr) registration table at 0xaa55840) = unreachable: IDA merged it into an ispc physics function (sub_439F50, define_func failed) - the ack handler's match semantics stay unopened (LOW priority now: the A/B proved the acks irrelevant). (5) ASSESSMENT: the server-side streaming contract is fully satisfied by what we already emit (the export chains register, the packages auto-load, the NPCs stream); the terrain render = the client's WP internals - likely the pawn's state driving its local cell decisions. NEXT RECOMMENDATION: P2 player completeness first (the visible pawn = the direct progress marker + proves the world state); the WP dig = background.

> Updated: 2026-10-04g (THE CH114 UPDATES DECODED - the 2026-08 'does not parse' verdict OVERTURNED: all 6,926 updates walk cleanly as CONTENT-BLOCK streams with the modern walker; the contents = ordinary ActorRootRepLayout property deltas (the Guard NPC's state) - NO level-load signal in them; the terrain trigger = the client's WP internals) - (1) THE DECODE (Ch114OpenDecode.Decode_Ch114_Updates -> Debugging/output/ch114_updates_decode.txt): 6,926/6,926 ActorUpdate bunches parse as content-block streams, 6,922 to EXACT exhaustion (4 partial); 7,065 blocks = 6,930 ActorRootRepLayout + 131 DynamicSubObject + 4 StablyNamedSubObject; 6,785 payloads <= 64 bits (small deltas) + the periodic 1,339-bit full re-sends. Attempt 1 (the bare post-V3 field loop) = no-props for 98% (the 2026-08 scan's verdict was an artifact of walking the block payload as a bare field stream). (2) THE CONSEQUENCE: the ch114 cell content = a replicated Guard_Soldier NPC's ordinary property stream - the sub-level-load trigger is NOT in the S>C stream. The genuine server's total sub-level contribution = the export chain registration (the LSP path) + the NPC streams; the packages DID auto-load in run 17 ("Newly mapped outer ... removing from pending" = UPackageMapClient's async LoadPackage completing). The missing step = the client's WP machinery instantiating the cell (the LSP = registered-by-path only, never SNA'd in the capture - the client creates it locally). (3) NEXT = the tightly-scoped IDA dig: what the client does after "Newly mapped outer" on a _Generated_ package - the WP cell-actor spawn path (and whether the m6 gate's ULevel::OnLevelLoaded criterion is even the right metric for WP-loaded cells).

> Updated: 2026-10-04f (RUN 19 A/B CONCLUSIVE: the acks are IRRELEVANT - acks OFF produced byte-identical streaming behavior to acks ON: the same 88-request burst, the same 8 newly-mapped outers, the same 1 NotifyStreamingLevelUnload, zero loads; the acks should be dropped or kept inert - the genuine server never sends them) - (1) THE A/B: AOC_SEND_SULV_ACK absent (OFF) vs run 18 (ON): 88 SULV requests (21:07:12.9-21:07:19.1, a 6.2s burst), 21 _Generated_ lines, 8 Newly mapped outer, 1 NotifyStreamingLevelUnload, 2 OnLevelLoaded (the two main maps), ch114 opened + Guard_Soldier_C bound, zero transport errors - EVERY STREAMING METRIC IDENTICAL. The SULV ack = retired as a variable. (2) THE REQUEST CELL DECOMPOSED (the live dump): [1 hc=0][32 FName number=0x68B818C3][16 tail 0x3861 with the varying bit@46 = 13 of the tail][u32 len=89][the full 88-char path][41 zero bits] - the FName = the number+hash form (the number is CONSTANT across cells - not a name-table index); the flag@46 lives in the 16-bit tail. The cell's exact param mapping vs FUpdateLevelVisibilityLevelInfo stays open. (3) THE REMAINING GAP = the client's cell-load trigger: the client announces 88 wanted cells and waits for content; we stream 1 of 88; even the streamed cell's LEVEL never instantiates (packages map, CDO loads, actor binds - no ULevel::OnLevelLoaded). (4) NEXT = the IDA dig: the client's level-visibility/WP machinery - what consumes the replicated ch114 content and what instantiates the _Generated_ sub-level (and what the 6,926 genuine ch114 update bunches carry).

> Updated: 2026-10-04e (RUN 18: the full-path ack key did NOT close the storm - REFRAMED: the 88 SULV requests = the client's INITIAL VISIBILITY BATCH, not a re-request loop; the genuine contract = the server answers by STREAMING each cell's content; our acks = an invented element the genuine server never sends) - (1) THE DUMP DECODED (Debugging/output/sulv_request_dump.txt): the live request cell = [49-bit header 0x70C2D1703186 (flag@46 set = re-affirmed)][u32 len=89][the FULL 88-char path + NUL][41-bit footer ALL ZERO] = the capture's grammar exactly; the client's VisibilityRequestId = 0 on the wire (the ack's txn=0 echo was always correct) and the PackageName key = the full path (the scanner fix = correct and necessary but insufficient). (2) THE REFRAME: the 88 requests arrive as a 6.3-SECOND BURST at spawn (20:19:18.8-20:19:25.1, all gaps <1s, the same 88 every run) = the client's initial per-cell visibility batch, NOT frustration re-requests. The client announces the cells it wants and WAITS FOR CONTENT. The genuine server's answer = ~350 actor channels opening progressively (the S2 replay diff); ours = 1 ch114 cell. (3) THE ACKS = SUSPECT: the capture sweep proved the genuine server NEVER sends a path-carrying S>C ack (Ack_Wire_Format.md:95-101) - our acks = the C++-RE heritage, an element the genuine client never receives. A/B: AOC_SEND_SULV_ACK=0. (4) THE DEEP QUESTION (queued): what converts the replicated ch114 channel actor (bound to Guard_Soldier_C per the capture's own archetype) into the sub-level LEVEL instantiation - the genuine ch114 = 1 open + 6,926 updates + 1 close per cell; the updates' role unknown (m7_redecode_scan: they do not parse as property streams). NEXT: (a) run 19 A/B acks OFF; (b) if unchanged, the IDA dig = the client's LandscapeStreamingProxy/WP cell-load trigger.

> Updated: 2026-10-04d (THE SULV ACK TRANSACTION KEY FIXED - the ack's PackageName = the FULL 88-char path, not the bare 25-char id; the first-4 live SULV payloads now dump to Debugging/output/sulv_request_dump.txt; run 18 = the streaming gate) - (1) THE MECHANISM (SDK-grounded, Engine_structs.hpp): the client's ServerUpdateLevelVisibility param = FUpdateLevelVisibilityLevelInfo = [PackageName FName][Filename FName][VisibilityRequestId u32][3 flags]; the client's live requests = 834-bit cells (the client log: "Sent RPC ... ServerUpdateLevelVisibility [104.2 bytes]" x88). The 2026-08-25 live cell fixture (BunchScannerLiveSulv) carries an ALL-ZERO footer => the client's VisibilityRequestId = 0 on the wire => the ack's txn=0 echo is CORRECT, and the TRANSACTION KEY = the PackageName FName itself. (2) THE BUG: BunchScanner reported the ack key as the bare 25-char id (the signature scan dropped the 63-char constant prefix), so the ack's PackageName never matched the client's request key -> the transaction never completed -> the client re-requested 88 times with zero _Generated_ level loads (run 17). (3) SHIPPED: BunchScanner reports the FULL path (SulvPathPrefix + the scanned id) in both the byte-aligned and the bit-shifted detectors; the first 4 SULV request payloads dump hex to Debugging/output/sulv_request_dump.txt (always-on, fires 4x per process) so the cell's trailing-bit layout (the Filename FName / the VisibilityRequestId position) can be pinned from live bytes for any follow-up. BunchScannerTests updated (the full-path key). (4) RUN 18 = the gate: m6_streaming_gate.py exit 0 (_Generated_ loads > 0), the SULV re-request storm ENDS (the requests should stop once the transactions complete), terrain visible. If the loads STILL stay 0: decode sulv_request_dump.txt (the cell's tail bits = the Filename/txn layout) and re-examine the ack's param order.

> Updated: 2026-10-04c (RUN 17: the terrain-cell emitter WORKS at the package layer - the ch114 channel FULLY OPENED, the client BOUND the actor to Guard_Soldier_C, the Guard CDO eagerly LOADED, and BOTH _Generated_ pendings RESOLVED ("Newly mapped outer ... removing from pending"); the remaining gap = the sub-level LEVEL loads) - (1) ZERO transport signatures again (overflowed/RepIndex/failure-31/Fault/ConnectionLost/TIMED OUT all 0); the client log: ch114 open (Seq 31, 873.1B = our 6985-bit exports) + final (Seq 32, 48.5B = the SNA) -> "Channel now fully open. ChIndex: 114" -> "SetChannelActor: Actor: Guard_Soldier_C ...:PersistentLevel.Guard_Soldier_C_2147479103" (the class bound from the exports!) -> the replicator created. The package layer came ALIVE: "InternalLoadObject loaded Guard_Soldier_C ... Default__Guard_Soldier_C" (the NoLoad=FALSE entry loaded eagerly), "Newly mapped outer (...0SCCYK8PS0M23WC7XLY6GA1AX) removing from pending" + 3 more chain links, and the ch14 8QBJMDQ chain resolved too; "NotifyStreamingLevelUnload: Level .../_Generated_/1EWSRT32BCI11G7JM86X1EJ19" = the client's WP streaming state machine is ACTIVE (it had a cell loaded and unloaded it). The 175 warnings = the benign console-object re-registration noise (frame 0); the 2 "Errors" = the tether's "unexpected tether message" (pre-connect, cloud services, benign). (2) THE REMAINING GAP: zero ULevel::OnLevelLoaded(_Generated_...) - the packages MAP but the sub-level LEVELS never load. The client sent 88 ServerUpdateLevelVisibility requests (it keeps re-asking = its state machine unsatisfied); our acks echo TransactionId=0 (the builder hardcodes the capture's 0; the C>S parse records only (packageName, chIndex) - NOT the request's txn id). (3) NEXT = the plan's named fallback: the SULV ACK TRANSACTION BOOKKEEPING - parse the client's request txn id and echo it (the transaction match is the likely grant trigger); the server log (on request) names the ack lines + the request paths. Then P2 player completeness.

> Updated: 2026-10-04b (THE TERRAIN-CELL EMITTER SHIPPED - ch114 BitDiff BIT-EXACT vs the capture; AOC_SEND_TERRAIN default-on; run 17 = the streaming gate) - (1) PHASE A (the decode, Ch114OpenDecode -> Debugging/output/ch114_open_decode.txt): the genuine ch114 open (pkt#680, chSeq 954, BDB 6985) = an EXPORTS-ONLY partial-initial (zero leftover bits, the ch14 shape), 8 entries: (0) the Guard_Soldier CDO pair (Default__Guard_Soldier_C ck=0x2CDC5B6 <- /Game/DesignAssets/Population/NPC/PCRaces/Guards/Guard_Soldier, NoLoad=FALSE), (1) the terrain chain (LandscapeHeightfieldCollisionComponent_10584 ck=0xB876932F <- LandscapeStreamingProxy_F031I1MYMUUQ78ZGOAN3J2L1U_1_12_26_0 ck=0xAC6F1251 <- PersistentLevel 0xEE1853A542BF5F99 <- Verra_World_Master <- _Generated_/0SCCYK8PS0M23WC7XLY6GA1AX <- NULL, NoLoad=TRUE on EVERY link - the capture's own flags), (2-7) 6 AoC components of the channel actor 0xD16 (sid=60, rnd=1860730596: Alignment/InteractInfo/BaseCharacterInfo/CombatInfo/Ability/Stats - two more than ch14's set). All 15 ch114 opens decoded clean (the cell re-opens as the player moves: 13 opens/12 closes); the props' full-form SNAs ride the partial chains (the 28 PartialCont bunches); 6,926 ActorUpdates = 33KB total -> the heightfield is cooked client-side, v1 skips the updates. (2) PHASE B SHIPPED: WorldStreamingEmitter.BuildCh114OpenBunch/BuildCh114FinalBunch (the ch14 two-fragment shape: [exports-only partial-initial][partial-final SNA of actor 0xD16 / the Guard_Soldier CDO archetype / the chain's own PersistentLevel 0xEE1853A542BF5F99 - NOT ch14's instance]); wired in OnHandshakeComplete after the ch14 pair; the new CLI flag AOC_SEND_TERRAIN DEFAULT-ON (A/B-able, RUNBOOK row). (3) TESTS: TerrainStreamingEmitterTests 4/4 - THE BITDIFF VS THE CAPTURE'S PKT#680 = 0 DIFFS (the emitter reproduces the genuine ch114 open bit-exactly at chSeq 954), the parser round-trips (ch114/pme/initial/BDB=6985; final: partial-final + the 0xD16 sid=60 SNA), the export-entry census. (4) RUN 17 = the gate: m6_streaming_gate.py exit 0 (_Generated_ loads > 0), terrain visible, zero new warnings. If the loads stay 0: the open's client log + the decode inform step 2 (the SULV ack bookkeeping or the ActorUpdates).

> Updated: 2026-10-04a (RUN 16 = THE M6 TRANSPORT GATE PASSED - the client entered the game world; session stable 54s until user closed; zero faults; the remaining gap = the streaming: 88 SULV requests answered, zero _Generated_ sub-level loads) - (1) THE ORACLE HELD COMPLETELY: zero "Bunch header overflowed", zero "Error reading RepIndex", ZERO "Failed to read extra PacketHeader information" (the sentinel also fixed the keep-alive reader overrun - failure 31 gone), zero NetFaultState escalations, zero ConnectionLost, zero TIMED OUT - the client's handshake completed cleanly (the challenge's ack processed in-packet), Login, "Welcomed by server (Level: Verra_World_Master, Game: AoCGameModeBaseBP_C)", LoadMap 1.55s, and the FULL spawn pipeline replicated with zero errors: ch3 PC open (919.9B, chSeq 422, sub-objects ActionResponse/Leveling/CombatProfile instantiated, replicator created), ch4 pawn open (2 fragments 6.4+552.1/6.1+191.6, fully open, PlayerPawn_C set), ch5 PlayerState (352.6B), the possession RPC dispatched, ch14 goblin (916.1+48.5, fully open, replicator created). The session lived 54s (15:33:47-15:34:41) and closed on the user's exit - NO fault signal anywhere. ONE benign warning remains: LogNetPackageMap SanityCheckExport "Package type mismatch" on the pawn's NetGUID (ServerId=0 1-GUID form; /Game/ThirdPersonCPP/Blueprints/PlayerPawn) - non-fatal, a P2 completeness item. (2) THE STREAMING GAP = the next work item: the client sent 88 ServerUpdateLevelVisibility RPCs (the client REQUESTS visibility updates every tick) and the server answered them (AOC_SEND_SULV_ACK=1), but ZERO _Generated_ sub-levels loaded (m6_streaming_gate.py exit 1; all transport signatures 0). The client's log shows the dependency chain: 4 "Missing outer" pendings on the _Generated_ sub-level NetGUIDs (registered from path via the ch14 exports; the root NetGUID 15607931704507093955 has Outer=ObjectId:0 -> the outer package missing -> the chain stays pending -> no loads). (3) NEXT (the plan's pivot): the capture-proven content-streaming work - the ch114 LandscapeStreamingProxy terrain-cell emitter first (s2_replay_diff.txt), and/or the SULV ack transaction bookkeeping (the granted cells load cooked client-side per the stock-WP model); then P2 player completeness (the pawn's visible body = the pawn renderer + the appearance chain). The M6/M5/M4 transport gates are CLOSED - no more quota feeders.

> Updated: 2026-10-03j (S1-1d CORRECTED - the AoC sentinel is REQUIRED in the genuine S>C packet tail; restored in Finish(); run 15 = the handshake deadlock) - (1) RUN 15: ZERO "Bunch header overflowed" AND ZERO "Error reading RepIndex" (both quota feeders gone; the S1-1d bit-exact bunch delivery + the A1 fix both held) - but the client stalled at the HANDSHAKE: it sent Hello twice and never sent Login, so the emulator (waiting for NMT Login at state 1) sent nothing, and the client timed out, reconnected, timed out again, never reaching the spawn path. The client's own log: it received the 37-byte challenge, logged "Received packet with 0's in last byte of packet" (WARNING - the packet DISCARDED before any bunch read), hit the 1s ack timeout (the challenge's ack inside was never processed), resent Hello, then "Failed to read extra PacketHeader information" on the 16-byte keep-alive and gave up. (2) IDA (AOCClient-Win64-Shipping: sub_42453D0 = UNetConnection::ReceivedPacket + sub_1D4C9D0 = FPacketHandler::ProcessPacket): the receive path strips the 38-bit outer header and the termination bit, byte-aligns (ceil), and DISCARDS the whole packet when the remainder's last byte is 0 (failure 28); a keep-alive parse whose reader overruns logs failure 31. (3) THE GENUINE LAW, PROVEN AT SCALE (Debugging/output/s1d_genuine_challenge_parse.txt): all 28,930 genuine S>C packets with bunches have the gap between the last bunch's data end and the termination = EXACTLY 2 bits = [sentinel '1'][termination '1'] - the AoC sentinel IS in the genuine S>C (the 111/224 no-sentinel reading is SUPERSEDED: wrong bit position measured) and it is REQUIRED: the challenge's FString NUL was our packet's last data byte; with the sentinel removed the post-strip last byte = 0x00 -> the challenge discarded -> the handshake deadlocked. In run 14 the sentinel sat there and the challenge processed (Login arrived). The sentinel sits OUTSIDE the client's bunch window (which ends exactly at the bunch data end), so it feeds NO phantom-bunch warnings - those came from the byte-rounded wholesale bunch copy (BunchBitLength, kept). (4) SHIPPED: GamePacketBuilder.Finish() = WriteBit(1) [sentinel] + AddTermination(); ClientAckUpdateLevelVisibilityTests + ClientAckGoodMoveTests tails = [sentinel][termination][pad]; AckReferenceAssembler comments corrected; new diags S1dChallengePacketDump + S1dGenuineChallengeParse with regression tests NmtChallenge_PostStripLastByte_NonZero + KeepAlive_PostStripLastByte_NonZero (the client's own post-strip check, mirrored). Suite 377 passed / 0 failed / 5 skipped. (5) RUN 16 = the gate: zero warnings/RepIndex AND the client exits character select (Login arrives -> Welcome -> the state machine advances past the handshake); then m6_streaming_gate.py.

> Updated: 2026-10-03i (S2 - THE ACK EXECUTES CLEANLY: 0 Mismatch, 0 bIncompatible, 0 invalid-field; the 6-run wire-form arc is COMPLETE; the remaining blocker = the NetFaultState quota fed by the A1 desyncs + the phantom-ch0 warnings = P2) - (1) RUN 13 (bunchBytes=47 = the txn-8 form self-identified on the wire; my earlier 62/65 prediction forgot the 46-bit header): THE ACK BUNCHES EXECUTED WITH ZERO ERRORS - the mismatch = 0, the bIncompatible = 0 - the client consumed the 285-bit param blob EXACTLY (the v27-verified form: [1][FName 273][1][txn 8][1][bool]) and ran the handler. THE ACK WIRE FORM = DONE (envelope, handle+1-off, flags, widths - every layer measured). (2) The disconnect = NetFaultState QuotaLimit ONLY - the feeders = the 2 A1 RepIndex errors (the PC + the pawn root payloads, P2) + the phantom-ch0 "Bunch header overflowed" warnings (the S1-1d item - now proven NOT benign: they feed the quota). The ch14 exports' "_Generated_ StaticMeshActor = Missing outer, marking pending" = the pre-ack pending state (every run), NOT a feed. (3) The sub-level load = not observed - the quota killed the session ~1s after the acks, likely mid-load. (4) NEXT: P2 = the A1 root-payload fix (the quota's main feeder, also the pawn/PC completeness item) + the phantom-ch0 tail fix -> run 14 = a LONG-LIVED session -> the WP grants + the terrain (m6_streaming_gate.py).

> Updated: 2026-10-03g (S2 - THE PARAM FORM SOLVED BY THE INSTRUMENT: the client consumes 285 of 309 bits = the transactionId = 8 BITS on the wire (not 32); the fix shipped; run 12 = the grant run) - (1) THE v27 NUMBERS: hit 1 = end=129/pos=129 = the possession's param read PASSES EXACTLY (the bare 129-bit object reference - and interestingly the possession DID reach the generic check this run, the short-circuit being conditional); hit 2 = end=309/pos=285 = the ack's read consumed 285 = 3 flags + 273 (the FName) + 8 (the txn!) + 1 (the bool) - THE FNetLevelVisibilityTransactionId = ONE BYTE on the wire despite the 4-byte in-memory size. Every other element verified simultaneously (the 3 flags, the FName's 273, the bool's 1). (2) SHIPPED: the txn = WriteBits(0, 8); paramBits = 3+1+32+8L+32+8+1 = 285 (L=26); NumPayloadBits = 311; BDB = 329 bits (41.1). Suite 372/0/5. (3) RUN 12 = the grant run: AOC_SEND_SULV_ACK 1 - expect the acks to EXECUTE (no Mismatch/bIncompatible), the SULV storm to end, and the WP grants/terrain to become the only open question; m6_streaming_gate.py.

> Updated: 2026-10-03f (S2 - v26's numbers were read at the WRONG offsets: x64dbg expressions are HEX by default, so [rcx+168] = rcx+0x168 not the decompile's decimal 168 = 0xA8; v27 fixed) - (1) The v26 run: 2 check-site hits, but pos/end logged at rcx+0x168/0x160 (wrong fields - the "pos" = the reader's own address, the giveaway). The REAL Pos/End = at +0xA0/+0xA8 (the sub_44E4D20 Pos++ loop's fields). (2) v27 rig (x64_bp_setup_v27_rpc_param_check.dd64): the same BP with {d:[rcx+0xA0]} (End) + {d:[rcx+0xA8]} (Pos). Run 13 = the v27 rig + AOC_SEND_SULV_ACK 1; the pos/end diff = the exact param-form misread. (3) LESSON: x64dbg log expressions = HEX by default - the decompile's decimal offsets MUST be converted.

> Updated: 2026-10-03e (S2 - run 11: the per-param flags did NOT fix the Mismatch (still 1 + 4 skips, "Size 5.8+44.1" = the new build confirmed on the wire); the flag polarity/form question open; v26 instrument staged) - (1) RUN 11: BDB = 353 bits (the new form on the wire), the dispatch still to ClientAckUpdateLevelVisibility, still "ReceivePropertiesForRPC - Mismatch read" (1) + bIncompatible (4) + the quota kill. The flag-form hypothesis (bit=1 -> the value) did not hold. (2) THE INSTRUMENT (v26 rig, Debugging/x64_bp_setup_v26_rpc_param_check.dd64): a BP at the mismatch check site 0x3F34627 (cmp [rcx+0xA0],[rcx+0xA8] in sub_3F33E80; the success path = the branch to 0x3F346E1; the fall-through = the "Mismatch read" log at 0x3F34684) logging pos={d:[rcx+168]} end={d:[rcx+160]} - the reader's position vs its end after the param read. The DIFFERENCE = the exact bit count of the misread -> the fix falls out numerically (309 = the npb2; pos = 3 = the flags-as-skips read; pos = 309+X = an overshoot; pos = 312 = the flags+values with the INVERTED flag semantics...). (3) Also visible in the decompile: a param whose FIELD's class carries the 0x20000 flag is read DIRECTLY without the flag bit (goto LABEL_44 past the bit read) - a possible per-param-type form difference. Run 12 = the v26 rig + AOC_SEND_SULV_ACK 1.

> Updated: 2026-10-03d (S2 - run 10: the dispatch is NOW CORRECT ("Function: ClientAckUpdateLevelVisibility") - the params mismatched; sub_44E4D20 decompiled = the PER-PARAM has-payload flags; the fix shipped; run 11 = the grant run) - (1) RUN 10: the wire handle 21 dispatched to ClientAckUpdateLevelVisibility (the dispatch 1-off VERIFIED + the params reached) - but "ReceivedRPC: ReceivePropertiesForRPC - Mismatch read" on the first ack + bIncompatible skips on the rest. (2) THE PARAM READ FORM (sub_44E4D20 = sub_3F33E80's param read, IDA-confirmed): stock UE5's per-property RPC read - for EACH of the function's params the client reads ONE 1-bit flag first; bit=1 -> the param's serializer reads the value (the property loop over the param's cmd range, the 32-byte FPropertyCmd serializers at v18+56+32*v35), bit=0 -> the param is skipped; the mismatch check = the reader's Pos == its End ([v88+160] == [v88+168]). Our RAW params: the client read the FName's hard bit (0) as param 1's flag -> skipped, 3 of 306 bits consumed -> Mismatch. (3) THE POSSESSION NEVER MISMATCHES because it short-circuits through sub_4265650 (the special ClientRestart handler) - it never reaches the param reader. (4) FIXED: the ack's params = [1][FName][1][txn][1][bool] - paramBits = 309 (3 flags + 306), NumPayloadBits = 335, BDB = 353 bits (44.1). Builder + AckReferenceAssembler + tests; suite 372/0/5. (5) RUN 11 = the grant run: expect NO Mismatch, the acks to EXECUTE (the handler runs -> the transaction completes), the SULV storm to end; then the WP/terrain question; m6_streaming_gate.py.

> Updated: 2026-10-03c (S2 - run 9 ADJUDICATED the dispatch 1-off: written 20 -> ClientAckTimeDilation (the 19-entry); the fix = wire handle 21 = table slot 20 + 1; shipped; run 10 = the grant run) - (1) RUN 9: the CIC probe GONE (the user's code fix; the env-var note moot), the session lived through all 3 arrival probes, and the acks dispatched with the adjudicating logs: "ReceivedRPC: ReceivePropertiesForRPC - Mismatch read. Function: ClientAckTimeDilation" + "FieldCache->bIncompatible == true. Field: ClientAckTimeDilation". THE 1-OFF = REAL AND SYSTEMATIC inside the FUNCTION range: written 19 -> the 18-entry (run 8), written 20 -> the 19-entry (run 9), while the first property range resolves EXACTLY (run 7: written 7 -> "Invalid replicated field 7"). Mechanism: the function-range node's cmds array starts one entry before its range start. FIX: WireHandle = 21 (table slot 20 + the 1-off); suite 372/0/5. (2) THE QUOTA MYSTERY EXPLAINED (run 2 vs run 9): run 2 (no acks; only the 2 A1 RepIndex errors + the phantom warnings) lived ~45s; run 9 added FOUR bIncompatible skips - each feeds the NetFaultState quota -> Fault -> DisconnectCountdown -> Disconnect in ~1.5s. With the ack dispatching cleanly (handle 21 -> the right params -> executed), the skips vanish and the quota returns to the run-2 level. (3) RUN 10 = the grant run: AOC_SEND_SULV_ACK 1 - expect NO bIncompatible logs, the acks to EXECUTE, the SULV storm to end, and the WP grants/terrain question to become answerable; m6_streaming_gate.py.

> Updated: 2026-10-03b (S2 - THE ACK'S TRUE HANDLE = 20, read DIRECTLY from the client's table with names; WireHandle shipped; run 9 = the grant run) - (1) THE v25 DUMP (48KB funcs cluster + the cmds table): the cmds entries resolve BY NAME - 18 = BroadcastRPC (48726), 19 = ClientAckTimeDilation (48733), 20 = ClientAckUpdateLevelVisibility (48745), then 21..96 in perfect alphabetical continuity (77 consecutive named entries: ClientAddTextureStreamingLoc .. ServerViewSelf; the Server* RPC block = 72+). THE TABLE = SORTED ALPHABETICALLY; non-replicated functions occupy no slots; the ack = SLOT 20 read straight from the client's memory (no extrapolation). (2) SHIPPED: WireHandle = 20 (SI(20,1032) = 10 bits); suite 372/0/5. (3) CARRY-FORWARD ANOMALY: run 8's dispatch of written 19 resolved to the 18-entry BroadcastRPC (one slot off, unexplained; run 7's write-7 resolved exactly to 7). Run 9's access-rights log prints the resolved Function and adjudicates: if 20 -> the ack dispatches (grants!); if 20 -> ClientAckTimeDilation = a 1-off (fix = 21); if BroadcastRPC again = the table is per-session-dynamic (new investigation). (4) The CIC probe = gated by an AOC_CIC_HANDLE ENV VAR persisting in the user's shell (echo $AOC_CIC_HANDLE to clear) - NOT a code bug; it feeds the NetFaultState quota every run.

> Updated: 2026-10-03 (S2 pivot data - the REPLAY DIFF: replay works because the capture carries the complete streaming mechanism; the diff vs our emission is on disk; the ack run 8 = handle 19 dispatched to BroadcastRPC (wrong slot, the pre-31 block includes non-Client fns); the disconnect = NetFaultState QuotaLimit fed by OUR parse errors) - (1) RUN 8: the ack bunches parsed + dispatched with ZERO wire errors (the form is DONE) but handle 19 = BroadcastRPC ("Rejected RPC function due to access rights"; later acks = "FieldCache->bIncompatible == true" = skipped, client kept requesting - 4 SULV requests answered). The disconnect = QuotaLimit fed by the PC/pawn A1 RepIndex errors + the CIC probe (AOC_CIC_HANDLE=0 in the launch command). (2) THE REPLAY DIFF (Debugging/output/s2_replay_diff.txt, from replay_full_pc_decode.json = the verified C# walk): 357 channels, 28,662 packets. The capture's streaming = ~350 actor channels opening progressively from pkt 48 (NPC spawns: Node_Villager, Goblin_LanguidGoblin, Skeleton, AmbientVillager, Gravehide, quest props - range-based population streaming) + the TERRAIN = ch114 (Guard_Soldier CDO + LandscapeStreamingProxy = the terrain cell) + the _Generated_ sub-level static meshes riding in several channels' exports (ch14/71/96/110/114/140/211/23/37/123). Plus the PC ch3 handle-520 deltas (7x, 130-bit values = possibly the visibility/transaction bookkeeping as a replicated property). (3) OUR EMISSION vs THE CAPTURE: we send the spawn burst + ch14 open/final (+acks); the capture sends all of the above. Replay streams BECAUSE the capture carries the complete mechanism - the diff = the named, byte-exact work list. (4) NEXT: (a) v25 run (widened 48KB funcs dump) names slots 18..96 -> the ack's true handle -> run 9 = the ack test; (b) if the ack executes and terrain still doesn't stream -> decode ch114 byte-level = the terrain-cell emitter (the capture-proven mechanism); (c) drop AOC_CIC_HANDLE; (d) the A1 root desyncs = the remaining quota feeders (P2).

> Updated: 2026-10-02i (S2 SOLVED - the ack's TRUE HANDLE = 19, capture-grounded; WireHandle shipped; run 8 = the streaming gate) - (1) THE v24 DUMP DECODED (Debugging/output/s2_field_table.txt, decoder = s2_decode_field_table.py): the PC's replicated-field table with the anchor VERIFIED (handle 45 = ClientRetryClientRestart, 49046) and a PERFECT alphabetical run of 40 consecutive Client RPCs: ClientGotoState(31) .. ClientWasKicked(70). The Client-RPC block is sorted by NAME; non-replicated functions occupy no slots. Counting back from the proven anchor through the SDK's alphabetical list (no gaps): 18 = ClientAckTimeDilation, 19 = ClientAckUpdateLevelVisibility, 20 = ClientAddTextureStreamingLoc .. 30 = ClientGameEnded. THE ACK = HANDLE 19. (The C++-RE's "alphabetical + 5" guess had the right idea, wrong offset.) (2) SHIPPED: WireHandle = 19 (SI(19,1032) = 10 bits since 19 >= 8); numPayloadBits = 10+16+306 = 332; BDB = 350 bits. Builder + AckReferenceAssembler + tests; suite 372/0/5. (3) Field-table structure (IDA + dump): 24B cmds, handle@+8, tagged field@+0x18; functions = odd static ptrs, props = even heap ptrs; per-range segments; each cmd self-labels its handle. (4) RUN 8 = the streaming-gate attempt: dotnet run --project src/Aoc.Server -- AOC_SEND_SULV_ACK 1 - expect "Invalid replicated field" GONE, the grants to land, WP unloads to stop, terrain to stream; m6_streaming_gate.py should exit 0.

> Updated: 2026-10-02c (S2 - run 7: the UNTAGGED envelope fix VERIFIED (parse reached the field read) and the client named the remaining bug: "Invalid replicated field 7"; dispatcher decompiled; v22 field-table rig staged) - (1) RUN 7: the ack bunch (ch3 seq 262, "5.8+43.9" = 351 bits) now parses CLEANLY through the envelope and the client logged "ReceivedBunch: Invalid replicated field 7 in AoCPlayerControllerBP_C_2147479054" -> Replicator.ReceivedBunch failed -> ObjectReplicatorReceivedBunchFail -> ConnectionLost. The envelope/param form is PROVEN (runs 3-6 never got this far); the ONLY remaining unknown = the dispatch target. Idx 7 IS a slot in the PC's field table but points at a null/non-replicated field (a HOLE - the handle space has gaps). (2) DISPATCHER DECOMPILED (sub_3F2F820, the Invalid-field log site = 0x3F3039B, log call 0x3F303AD): after sub_3F2DC60 returns the cmd, routing = (cmd->field & 1) == 1 -> the tagged FUNCTION path (sub_3F33E80 = ReceivedRPC) after a registry check; else the property path via the CPF-flag check (0x100000) -> sub_44E4620; both fail -> the invalid-field log printing [cmd+8] = the handle. (3) v22 RIG STAGED (Debugging/x64_bp_setup_v22_field_table.dd64): the v21 RFH sites + the invalid-field site 0x3F3039B logging {handle=[rbx+8], cmd=rbx}. ONE generative run with AOC_SEND_SULV_ACK 1 yields cmd(handle=45) from the possession + cmd(handle=7) from the invalid hit -> the 24B-stride cmd-array base = cmd(7) - 24*7 = cmd(45) - 24*45 (cross-check) -> then the memory reader dumps the array and the whole handle->field->FName map decodes offline via the dictionary -> the TRUE ClientAckUpdateLevelVisibility handle. (4) The C++-RE's own ack = the same "CALV STUB" guess heritage (alphabetical+5, the 8-bit dispatch byte) - no ground truth there either.

> Updated: 2026-10-02b (S2 - v21 TRACE + possession byte-decode = the UNTAGGED envelope root cause; ack fixed; run 7 pending) - (1) v21 TRACE: the ack bunches (ch3 seq 181/182) failed with ZERO RFH hits - they never reached the Mode-B field read - while the possession (identical envelope shape) parsed through (handle=45 -> ClientRetryClientRestart, npb=129). The 27-bit ch3 seq-180 bunch = the CIC PROBE (handle=0, PcRpcProbe diagnostic; one non-fatal RepIndex error; harmless but pollutes gate runs). (2) ROOT CAUSE: the possession byte-decodes as [0][1][SIP(155)][45][SIP(129)][129-bit value] with 155 = 10 + 16 + 129 EXACTLY - the envelope SIP is the UNTAGGED NumPayloadBits, not the "(payloadBits<<1)|1 tagged count" (that was a misdecode of the same bunch, carried since run 5). The tagged builder wrote SIP(667) for a 351-bit bunch - the same bit COUNT (why every BitDiff stayed green) but double the VALUE: the client read NumPayloadBits=667, the payload-bounds check overflowed BEFORE the field read, and the bunch failed silently (run 6's ContentBlockFail with no RepIndex error). (3) FIXED: ClientAckUpdateLevelVisibilityBuilder + AckReferenceAssembler + tests -> envelope = SIP(numPayloadBits), numPayloadBits = handleBits + varintBits(paramBits) + paramBits; BDB stays 351. Suite 372/0/5. (4) STILL UNVERIFIED: the dispatch target (field-table idx 7 = the C++-RE fuzz heritage; see 2026-10-02 entry). Run 7 (AOC_SEND_SULV_ACK 1): grants land = the streaming gate passes; fails at dispatch = re-run under the v21 rig to name field 7.

> Updated: 2026-10-02 (S2 - run 6: the final-form ack reached the wire bit-exact and failed SILENTLY at dispatch; "wire_idx 7" provenance corrected to fuzz heritage; capture sweep = the real server never path-acks, it streams sub-level content; v21 rig staged) - (1) RUN 6: the ack bunch went out ch3 seq 519, client-framed "Size 5.8+43.9" = 351 bits = the builder's BDB EXACTLY (envelope+handle+param math verified on the wire). Unlike every other failing bunch, it produced NO "Error reading RepIndex" - the handle read + field resolution SUCCEEDED, then ReadContentBlockPayload failed SILENTLY (ContentBlockFail -> ConnectionLost). Remaining unknowns: the dispatch target (field-table idx 7) + the post-dispatch param/invoke path. (2) "wire_idx 7" CORRECTED: the C++-RE's game_server.h PM23 (2026-04-28) derives it as "CALV alphabetical pos 2 + 5 reserved offset" with an explicit kHandleFuzzList - a GUESS. The "dispatch table 0x14AA557D0 entry [7]" artifact = the static RPC-name table (the DEAD Mode-A path), not the live Mode-B field table (v20: handle = field-table idx, 45 = ClientRetryClientRestart). (3) CAPTURE SWEEP (S->C stream, 2026-10-02): NO small path-carrying S->C bunch exists anywhere - the real server never sends a ClientAckUpdateLevelVisibility echoing the "_Generated_/" path (39 datagram-level sig hits, all inside large export/content bunches). The real server streams sub-level content instead: per-actor channels whose opens carry the sub-level paths (pkt#222 ch71 = Gravehide NPC chain, pkt#680 ch114 = LandscapeStreamingProxy terrain cell, pkt#346 ch140). The stock-WP ack may still be the client's grant trigger (granted cells load cooked client-side); v21 resolves the true handle. (4) v21 RIG STAGED: Debugging/x64_bp_setup_v21_sulv_ack.dd64 = the v20 RFH sites. Expected on the ack: handle=7, npb=306, name=<field 7's real name>; no npb=306 hit = the failure sits before the field read. (5) New non-fatal bunch: ch3 seq 518 BDB=27 (client "Size 5.9+3.4"), one non-fatal RepIndex error, not from the ack builder (min BDB 143) - origin unattributed. (6) PC + pawn open root payloads each logged one non-fatal "Error reading RepIndex" (frame 394) - the A1 root entry still desyncs the client's handle read; opens complete but root values fail.

> Updated: 2026-10-01 (S2 - v20 TRACE = the field-name breakthrough; the ack's FINAL FORM SHIPPED (the length-dependent envelope); the live-dump guard fixed) - (1) THE v20 TRACE (2 connection attempts, generative + ack ON): the masked field-name read WORKS - per attempt the client read (handle 45 -> ClientRetryClientRestart RESOLVED via the dictionary 0xBF96=49046, npb=129), (handle 1031 -> lookup FAILED, npb=25), (handle 0 -> a heap field, npb=8) - the reads = OUR possession bunch + the CIC probe. THE POSSESSION DECOMPOSED: the client reads our possession's handle as 45 = (90>>1) - the wire carries the field-table IDX directly (the (idx<<1) form's low bit = absorbed by the length varint's stop bit); the field = ClientRetryClientRestart (a tagged function) -> the RPC with the pawn guid = THE POSSESSION (live-proven; the "handle 90 = PC.Pawn" story = the boundary-shift illusion). (2) THE ACK'S FINAL FORM: the content-block envelope is LENGTH-DEPENDENT: [0][1][SIP((payloadBits<<1)|1)][handle idx SI(7,1032) = 11 bits (1024+7=1031<1032)][SIP(paramBits)][soft FName][txn u32][vis 1 bit]. The possession's "17-bit structural envelope" = [0][1][SIP(311)] with the length FROZEN at ITS 155-bit payload - for a different payload the SIP differs - which is why EVERY constant-envelope/bare attempt desynced (the client read NumPayloadBits=311 -> payload=155 bits -> read 155 of our 333 -> desynced into the next block). Shipped: WireHandle=7 (the field-table IDX; the C++-RE's binary-RE'd dispatch-table entry [7]), HandleMax=1032, the tagged count form; AckBitDiff + builder tests 9/9 green. Handle 7 = UNVERIFIED (the real server never reads the ack; the C++-RE dispatch table = the ground truth). (3) SUITE FIX: PcWireClientModelTests.LiveDump_PcBunch_FixReachedWire_Has128BitSna = STALE (it reads the %TEMP% dump - SKIPPED since the S1 fix moved the dump to Debugging/output; the v20 session's write FELL BACK to %TEMP% so it RAN) and hardcodes the first-connection GUIDs - but the NetGuidAllocator MINTS ObjectIds PER CONNECTION (the second attempt = +0xC0 = 0x010000C0, dump-verified). Fixed session-agnostic (scan ANY [obj 0x01000000-0x02000000][sid=60][nonzero rnd] window); 6/6 green. NEXT: user run 6 with AOC_SEND_SULV_ACK=1 - the final-form ack; the grants should stop the World Partition unloads and stream terrain (the final S2 gate).

> Updated: 2026-10-01 (S2 - RUN 4 analyzed: the ROOT CAUSE is the missing 17-bit V3 property-block envelope; the ack REBUILT as the possession-mirror form) - Run 4 (the 1032-bound handle): the client received the first ack and AGAIN logged "Channel 3 Sequence 321: Size 5.8+41.5" - 41.5B = 332 bits = EXACTLY our builder's content (10-bit handle + 16-bit varint + 306 params) - the header+BDB parsed to the bit AGAIN - and the content STILL failed: "ReadContentBlockPayload FAILED" with NO ReadFieldHeaderAndPayload error. IDA: the FAILED log = UActorChannel::ProcessBunch's error-PROPAGATION (sub_3F2A2A0, the log at 0x3F2AEEE fires on the bunch IsError flag [channel+0x48]->+0xF0 bit0) - so the root failure = the bunch got marked IsError during the content parse. ROOT CAUSE IDENTIFIED: the ch3 delta bunches' content = parsed by the V3 PROPERTY-BLOCK path (the same reader as the possession bunch, which works live) - the content's first read = the content envelope; our bare [handle][params] payload got read AS the envelope and desynced (runs 3 AND 4 both: the header+BDB exact, the content parse failing from bit 0). FIX SHIPPED: the ack content = the possession's EXACT 17-bit structural envelope (live-proven constant "01111011000100000") + [handle SI(14, 2048) = 11 bits - the V3 path's OWN bound, proven by the possession's 11-bit handle-90 read (the Mode-B 1032 bound does not apply to this path)][NumPayloadBits chunked varint][soft FName][txn u32][vis 1 bit] - the POSSESSION-MIRROR form. ClientAckUpdateLevelVisibilityBuilder + AckReferenceAssembler + tests updated (9/9 green; suite 372/0/5; DocTests 9/9). The 17-bit envelope varies between contexts in the capture (possession 01111011000100000 vs the handle-520 deltas 01100111000100000) - the possession's constant is used (same bunch family: ch3 delta rel=1 mbg=0); if the ack's envelope differs, the live log shows it and the v19-style trace pins the exact bits. NEXT: user run 5 with AOC_SEND_SULV_ACK=1 - the envelope + 11-bit handle + params; the grants should stop the World Partition unloads and stream terrain (the final S2 gate).

> Updated: 2026-10-01 (S2 - v19 TRACE LANDED: the PC's handle-read bound = 1032, the ack FIX SHIPPED; the real handle->name map + the possession re-attributed) - The v19 replay capture (6,114 handle reads, 2,038 complete groups) + channel attribution via the interleaved UE logs CLOSES the ack: (1) the PC's (ch3) distinctive handles (53/70/27/69/29/260/232/233/209) all read under the v18 range head [1025..1031) -> the PC's Mode-B read bound = 1025+1+6 = 1032 -> a 10-bit handle read (all PC handles < 520). This EXPLAINS run 3 exactly: our 11-bit SI(14,2048) write; the client's 10-bit read got the right value 14, then the NumPayloadBits varint started one bit late -> garbage -> "ReadContentBlockPayload FAILED" -> disconnect. FIX: HandleMax 2048 -> 1032 (ClientAckUpdateLevelVisibilityBuilder + AckReferenceAssembler; AckBitDiff 2/2 + builder tests 9/9 green; suite pending). (2) BONUS: the PC's possession = handle=53 npb=129 via Mode B (a 129-bit GUID property on ch3) - the [17-bit header][SI(90,2048)] possession form parses through the V3 block path, not Mode B; the odd Field pointers (308/2038) = the tagged FUNCTION descriptors (bit0=1 -> ReceivedRPC); the pawn's A1 = handle=4 npb=1565/1533 (ch94); per-class range heads mapped: [2..30) b31 (the pawn x2582), [193..197) b198, [1025..1031) b1032 (the PC), [2..22) b23, [2..19) b20, [2..5) b6, [35..35) b36, [2..13) b14, [13..15) b16, [17..38) b39. (3) The ch3 bunch content = the Mode-B [handle][NumPayloadBits varint][payload] form (npb values 129/241/1281/1311/870/33...), NOT the 17-bit-header form. NEXT: user run 4 with AOC_SEND_SULV_ACK=1 - the 10-bit handle + the C++RE params; if the grants parse, World Partition stops unloading and terrain streams (the final S2 gate).

> Updated: 2026-10-01 (S2 LIVE RUN 3 - the ack FRAMING IS PROVEN CORRECT (BDB matched the client's own log to the bit); the residual = the wire HANDLE INDEX, a runtime value) - Run 3 (AOC_SEND_SULV_ACK=1): the client received the first ack and logged "Reliable Bunch, Channel 3 Sequence 519: Size 5.8+41.6" - 41.6B = 333 bits = EXACTLY our builder's content for the 25-char package ARCXYWAM1O2TOTPN5KA075I3Q (11-bit handle + 16-bit varint + 306 param bits). The bunch header AND BunchDataBits parsed perfectly - the S2 framing (46-bit header, the tagged-handle content length) is CORRECT. The failure is INSIDE the content: "UActorChannel::ReceivedBunch: ReadContentBlockPayload FAILED ... Closing connection" -> ConnectionLost -> character select (no RepIndex error this time - a different, later failure point than the old 8-bit form). IDA narrowed it to sub_3F2DC60's Mode-A handle path: the bound = max(2, [mapEntry+0x20]) and the field resolution = entry+0x18 + handle*40 (40-byte descriptors) then a name-hash walk - BOTH are RUNTIME per-class values (built from the PC's FRepLayout/field table at runtime). So the C++-RE's "wire_idx 7" (handle 14) is UNVERIFIED: if the client's PC field table index 14 is NOT ClientAckUpdateLevelVisibility, the lookup fails exactly as observed. NEXT (two options, both one step): (a) the user's live memory reader dumps the PC's field map (the per-class entry at the connection/channel) - read the true index of ClientAckUpdateLevelVisibility + the bound at entry+0x20; (b) x64dbg bp at 0x3F2DD42 (the slot-50 SerializeInt call in sub_3F2DC60) logging r9=[r9+0x20] (the bound) + the read handle + r14 (the entry) during a run - one hit pins both. Then rewrite the builder's WireHandle (+ possibly the param forms) and re-run. Flag stays DEFAULT-OFF. Transport/gates otherwise unchanged; suite 372/0/5.

> Updated: 2026-10-01 (S2 - the SULV ack REBUILT as a tagged-handle field call; the live-failure mechanism SOLVED) - The 2026-09-30 ack failure is now fully explained and the form corrected. Decode chain: (1) sub_3F2F820 (the actor-channel content loop) dispatches per content block: untagged -> sub_44E4620 (properties), tagged (block ptr bit0=1) -> sub_3F33E80 (ReceivedRPC); (2) every block comes from sub_3F2DC60 = ReadFieldHeaderAndPayload = [handle SI(h, Max)][NumPayloadBits chunked-varint (sub_14F5750: 8-bit chunks, bit0=cont)][payload] - RPCs INCLUDED (the payload = the UFunction params, read by sub_44E4D20 = ProcessEvent's param deserializer from the extracted payload archive); (3) the C++-RE "dispatch table" (0x14AA557D0 -> RVA 0xAA557D0) is in the CLIENT binary - entry [7] = ClientAckUpdateLevelVisibility -> wire handle = (7<<1)|0 = 14; (4) params per the SDK (Engine.PlayerController.ClientAckUpdateLevelVisibility): FName PackageName (soft form: bHardcoded=0 + len32 + ascii + NUL + number32), FNetLevelVisibilityTransactionId (u32), bool bClientAckCanMakeVisible (1 bit); (5) the failure mechanism: the old C++-RE form wrote the dispatch as an 8-bit byte 0x0E, but the client's handle read is bounded SerializeInt(h, 2048) = 11 bits for handle 14 (Max live-proven by the 11-bit possession handle 90 and capture handle 520) - the 8-bit write desynced the read into handle~1294 -> "ReadFieldHeaderAndPayload: Error reading RepIndex" -> content-block failure -> disconnect. NEW FORM (ClientAckUpdateLevelVisibilityBuilder + the AckReferenceAssembler, AckBitDiff 2/2 green): [bunch header as before][SI(14,2048) = 11 bits][varint(paramBits)][soft FName][txnId u32 = 0 (the capture's request footers carry 0)][canMakeVisible 1 bit = 1]; paramBits = 98+8L (L = len+1); BunchDataBits = 11 + varintBits + paramBits. Also found: the emitted bunch is byte-rounded by the send path - the wire carries (8 - bunchBits%8) pad zero bits between the BDB content and the sentinel (the client reads only BDB bits; the pad = the known benign phantom-ch0 warning; the OLD C++-RE form was byte-aligned by construction (160+8N) which is why this never showed). Ack_Wire_Format.md carries the corrected-form section; GameServer/Sequencer comments updated. DEFAULT-STILL-OFF pending live verification. NEXT: user run 3 with AOC_SEND_SULV_ACK=1 - the acks should grant the WP visibility requests and stop the World Partition unloads (terrain); if the form is still wrong the client's log names it (and the run disconnects at the first ack - recoverable, flip the flag back off).

> Updated: 2026-10-01 (S2 LIVE RUN 2 - **THE CH14 CHAIN COMPLETED AND THE GOBLIN BOUND**: "Channel now fully open" + SerializeNewActor END Goblin_LanguidGoblin_C_2147479012 + SetChannelActor(ChIndex 14); sole remaining blocker = the World Partition grant) - The partial-FINAL synthesis worked perfectly: the client logged "Merging Partial Bunch: 388 Bits" -> "Completed Partial Bunch. Channel: 14 ChSequence: 766" -> **"ReceivedNextBunch: Channel now fully open. ChIndex: 14"** -> SerializeNewActor resolved actor 0x92610 (loaded NULL first - unmapped), archetype = Goblin_LanguidGoblin_C LOADED FROM ITS REAL PATH, level = PersistentLevel -> **"SerializeNewActor END: Finished Serializing. Actor: Goblin_LanguidGoblin_C_2147479012"** -> "SetChannelActor (ChIndex: 14)" -> replicator created. The client's AoC character system then ran against it ("ABaseCharacter::GetBaseCombatPermissionsBitmasks - Relationship between PlayerPawn_C_2147479045 and Goblin_LanguidGoblin_C_2147479012 is undefined") - A REAL GOBLIN NPC EXISTS IN THE CLIENT'S WORLD, ~45 s until the user quit (clean exit, all channels incl. ch14 cleaned up). The _Generated_ packages mapped again (+7 s, "Newly mapped outer" x4). New fault path (non-fatal): NetFaultState Fault -> **DisconnectCountdown (Reason: QuotaLimit)** at the possession/name RepIndex-error bunch (the error-rate quota) -> Deescalate -> PersistentFault 15 s later; no disconnect. REMAINING BLOCKER: zero terrain - the client's World Partition still never receives the visibility GRANTS for the cells around the player; the client loads cell levels locally (the _Generated_ packages) and unloads them unconfirmed ~22 s later (NotifyStreamingLevelUnload for a DIFFERENT _Generated_/1EWSR... level than the one we register). The grant mechanism = the next decode: send `ClientAckUpdateLevelVisibility` as a REAL ch3 RPC - the dispatch table (docs/ida/TRACE - ch3 Command Dispatch.md) already names **0xBE97 = ClientAckUpdateLevelVisibility** (16-bit RPC identifiers like 0xBFFA=ClientSetHUD, 0xBF8E=ClientRestart); the failed 2026-09-30 attempt sent the C++RE raw dispatch-byte form as bunch content (client parsed it as content blocks -> ReadContentBlockPayload FAILED), so the missing piece is the RPC-CALL FRAMING on the actor channel: sub_3F33E80 (ReceivedRPC, 3,355 B / 192 blocks, called from the content loop sub_3F2F820 when a content block has bit0=1) - decode how it identifies the function (0xBE97) and reads the ack's params (the C++RE game_server.h params: package name + transactionId + visibility, possibly prefixed by the 0x0E message-type byte). Transport clean again (0 queued / 0 outdated / 0 corrupted). GameServer.Tests 372/0/5. NEXT: decode sub_3F33E80 + the 0xBE97 param layout, build the RPC-form ack, live run 3 - the grant should stop the World Partition unloads and let terrain stream.

> Updated: 2026-10-01 (S2 LIVE RUN 1 - the ch14 open WORKED END-TO-END: exports fully consumed, sub-level packages MAPPED, SULV storm ended; gap = the partial-FINAL continuation, now shipped) - The default-flags live run is the biggest streaming breakthrough yet: the client logged "Created channel 14 of type Actor", "UPackageMapClient::ReceiveNetGUIDBunch end. BitPos: 7329" (the ENTIRE export section consumed bit-exactly), registered ALL 7 entries (Goblin CDO pair with the real DesignAssets paths, map chain, _Generated_/8QBJMDQKE4BW37Y72ZP3JC8D6 chain, 4 AoC components of actor 0x92610 - zero Path-mismatch/checksum faults), and 7s later MAPPED the sub-level packages ("Newly mapped outer ... removing from pending" x4) - the FIRST time the _Generated_ sub-level has ever mapped client-side. THE SULV STORM ENDED EXACTLY AT THE MAPPING (last of the 88 requests at 17:38:19.95, mapping at 19.4-19.5) - the per-request SULV ack is confirmed DEAD as a gate concept; the registration via the ch14 export section is what retires the requests. Remaining failure: the client parked the ch14 chain ("Received New partial bunch. It only contained NetGUIDs. Channel: 14 ... NumBits Total: 0. NumBytes Left: 0. Rel: 1") - we send only the partial-INITIAL (exports); the partial-FINAL never arrives - and at 17:38:42 the client's World Partition UNLOADED an unconfirmed streaming level (NotifyStreamingLevelUnload for a different _Generated_/1EWSR... level) -> zero terrain. KEY REALIZATION: the capture's own ch14 open chain (chSeq=954) ALSO never completes in replay_data.bin (only 3 re-sent mbg partial-MIDDLE bunches chSeq=827, no final) - the final fragment is NOT in the capture, so the chain completion is a FIRST-PRINCIPLES SYNTHESIS from capture-registered GUIDs: new `WorldStreamingEmitter.BuildCh14FinalBunch(chSeq)` = partial-FINAL (reliable, non-open, init=0/final=1, EName[102]) carrying ONLY the SNA of the channel actor: actor 0x92610 (sid 61, rnd 961225289), archetype = the Goblin CDO 0x6D5B8B6E7A3DDD97 (Default__Goblin_LanguidGoblin_C, entry 0), level = PersistentLevel 0xE42F6AFE6AC5E219 (entry 1), no transform, no properties. Decode ground gained this pass: (a) the ch14 deltas = PLAIN PROPERTY-CHANGE streams via sub_3F2DC60 = ReadFieldHeaderAndPayload: [handle SI(handle,Max)][NumPayloadBits chunked-varint (8-bit chunks, bit0=cont)][payload] - the 6227x bdb=31 bunches decode as handle=85 (SI 1024, 10 bits), payloadBits=6/2 (one toggling bit), payload=6/0 - the ~2 Hz update of the channel actor; (b) the ch14 medium bunches (152-228) = the same form, 2-3 property changes; (c) pkt#128's 4923-bit paused+mbg complete bunch = the same property form with GUID-valued properties (must-be-mapped). IDA: sub_3F2F820 = the actor-channel content loop (sub_3F2DC60 per property -> RPC sub_3F33E80 / command sub_44E4620); "It only contained NetGUIDs" lives in sub_3F32E00 (the partial reassembly, mapped 2026-09-13). Tests: WorldStreamingEmitterTests 3/3 (BitDiff open = firstDiff -1; open + final round-trip through the verified parser incl. SNA actor-GUID readback); full suite pending. Transport clean again (0 queued / 0 outdated / 0 corrupted / clean exit). NEXT: live run 2 - does the final fragment complete the chain and bind the Goblin actor (client log should name the class construction); if the client rejects the archetype/actor, its log names exactly what.

> Updated: 2026-10-01 (S2 - the ch14 world-streaming emission SHIPPED, BitDiff byte-exact vs the capture) - New `WorldStreamingEmitter` (src/Aoc.GameServer/Protocol/Emit/WorldStreamingEmitter.cs): `BuildCh14OpenBunch(chSeq)` emits the capture's pkt#62 open bunch EXACTLY - actor-open (ctrl=1 open=1 rel=1 partial-INITIAL pme=1 EName[102] SI(chSeq,1024)) + the 7-entry export section via the live-proven `PackageMapExporter.WriteExportEntry` (the 7 capture-derived entries are Option-2 synthetic data: Goblin CDO pair with the real DesignAssets paths, the map chain, the _Generated_ sub-level actor chain, and the 4 AoC components AlignmentComponent/InteractInfo/BaseCharacterInfo/CombatInfo of actor 0x92610 with their checksums). `WorldStreamingEmitterTests` (2 green): (1) BitDiff vs the capture's pkt#62 bunch region [bsb=162, +7380 bits) = FIRST-DIFF -1 (zero differing bits - one pme-bit bug found and fixed on the way: the EmitContext pme bit derives from PackageMapExports, which the first draft left empty); (2) round-trip through the verified `PacketParser.ParseBunchHeader` = ch=14/rel/open/pme/partial-initial/chSeq=954/EName[102]/bdb=7329. Wired into `NativeConnectSequencer` after the spawn burst + chSeq-tracker seeding: `NextReliableChSeq(14)` + `ReliableDelivery.SendReliable` (resend-until-acked), gated by `AOC_SEND_WORLD_STREAMING` DEFAULT-ON (RUNBOOK + the STATUS gate table updated). Full GameServer.Tests: 371 passed / 0 failed / 5 skipped. NEXT: user live run (default flags) - does the client register the _Generated_ packages and stream terrain? The client log will name whatever is still missing (the pkt#128 content fragment and the bdb=31/medium delta grammar are decoded-adjacent and ready to add if the log asks for them).

> Updated: 2026-10-01 (S2 decode pass 4-5 - framing CORRECTED, ALL 7 export entries PINNED, ch14 population REWRITTEN) - (1) FRAMING CORRECTION: the pass-2/3 record layout was mis-split. TRUE record = [19B header][marker 0x01][datagram, size bytes] - the "one trailing gap byte" is the datagram's LAST byte; bsb/bb/bdb are DATAGRAM coordinates (marker excluded); **bdb is EXACT** (dstart+bdb lands on the sentinel+termination = the final 2 bits 11; pkt#62: 213+7329 = 7542). The "bdb over-counts ~6-7 bits" coordinate model is RETIRED. Walking every packet from bsb: 456,819 clean bunches (4,950 packet-walk failures ~1pct). (2) IDA: sub_42740F0 = UPackageMapClient::InternalLoadObject (sole caller of RegisterNetGUIDFromPath_Client sub_427EF30) - reads [GUID 128b][flags BYTE 8b: bit0 bHasPath / bit1 bNoLoad / bit2 bHasChecksum][if hasPath: recursive outer FIRST, then path FString, then checksum u32]; ObjectId==0 = null-outer terminator (no flags byte); depth cap 16; CDO checksum mismatch = fault code 10. CONFIRMS our PackageMapExporter.WriteExportEntry byte-for-byte. (3) The ch14 open (pkt#62) export section FULLY DECODED - ALL 7 entries (Debugging/s2_decode_export_full.py -> Debugging/output/s2_export_full.txt): 0 = the Goblin CDO pair (0x6d5b8b6e7a3ddd97 Default__Goblin_LanguidGoblin_C ck=0x2cdc5b6 <- 0x80174ae97588a7f3 /Game/DesignAssets/Population/NPC/Humanoid/Goblin/Goblin_LanguidGoblin <- NULL); 1 = the map chain (PersistentLevel <- Verra_World_Master <- /Game/Levels/Verra_World_Master/Verra_World_Master <- NULL); 2 = the sub-level actor chain (StaticMeshComponent0 <- StaticMeshActor_UAID_10FFE031F22CCF2E02_1133202162 <- PersistentLevel <- Verra_World_Master <- _Generated_/8QBJMDQKE4BW37Y72ZP3JC8D6 <- NULL); 3-6 = FOUR AoC COMPONENTS of actor 0x92610 (ObjectId 599568, sid=61, rnd=961225289): AlignmentComponent (0x92616 ck=0x3fbd829c), InteractInfo (0x92618 ck=0xe2e9ad91), BaseCharacterInfo (0x9261A ck=0xcc5f18a9), CombatInfo (0x9261C ck=0x38e78c41), each with outer 0x92610 flags=0x06 (bNoLoad, NO path - 0x92610 itself registered earlier). The ch14 open is EXPORT-ONLY: bdb = the export section exactly, no content blocks. Header verified field-perfect (51 bits: ctrl=1 open=1 rel=1 SIP(14) pme=1 partial-initial SI(954) EName[102] SI(7329,8224)). (4) ch14 population REWRITTEN under the corrected framing (pass-1 "62 x249 / 2816 x220 / 384 x54 / reliable 19..827" = misframe artifacts): open + 1 complete partial init+final UNRELIABLE bdb=4923 (pkt#128) + 3x the SAME partial-middle re-sent (rel chSeq=827 bdb=2965, never acked, no final) + 6,227x unreliable bdb=31 (~2 Hz periodic: [SI(handle=85,1024)][SIP 6 or 2][zero value], one toggling bit - PARTIALLY decoded) + ~159 medium deltas bdb=152..228 (structured, long common prefixes). (5) The 7x ch3-reliable bdb=174 bunches CLASSIFIED (Debugging/s2_decode_deltas.py): [17-bit V3 property header 01100111000100000][handle=520 SI(2048)][SIP(130)][130-bit value = export bit + freshly-minted 128b GUID + 1 trailing bit] - a PC property delta (new dynamic GUID each time), NOT the SULV ack, NOT possession. Tools: s2_decode_export_full.py, s2_decode_deltas.py; notes: Debugging/sulv_s2c_capture_notes.md. NEXT: rebuild the ch14 emission (open ch14 partial-initial actor-open + the 7 export entries via WriteExportEntry, BitDiff vs capture pkt#62 byte-exact), then live-verify - the streaming gate.

> Updated: 2026-09-30 (S2 decode pass 2 - MARKER BYTE cracked [PARTIALLY SUPERSEDED 2026-10-01: pass 4-5 corrected the record split and the ch14 population - see the 2026-10-01 entry]; ch14 = the world-streaming channel) - Pass 1's parse failures were an 8-bit shift: EVERY capture payload = [one 0x01 marker byte][the true datagram] (verified: first-2-byte value 0x0196 across all 29,010 packets); stripping it makes the VERIFIED PacketParser grammar parse everything cleanly - 98,116 bunches (pass 1 found ~314; no version drift, PacketParser is the right grammar). Real server's S>C channel population: ch19 bdb=68 x4,189 (GoodMove acks - our shape CONFIRMED against the capture), ch88 = big asset-path flushes, ch6 bdb=0 x14,781 (walk artifacts, re-audit), and **ch14 = the sub-level/world-streaming channel: 793 bunches**. The ch14 OPEN (pkt#62) = actor-open pme=1 chSeq=954 (the SPAWN-era mirrored base - ch14 opens WITH the spawn) whose export section carries the sub-level actors' path chains (_Generated_/XXX -> Verra_World_Master -> PersistentLevel -> StaticMeshActor_UAID -> components; path-as-FName-list, the RegisterNetGUIDFromPath_Client form); then 787 bunches: unreliable deltas bdb=62 x249 / bdb=31 x168 (actor updates), big flushes 2816 x220, reliable chSeqs 19..827 (open@954 -> wrap -> 0..827). CRITICAL REOPEN: the real server sent only 59 ch3-reliable bunches the WHOLE session while streaming via ch14 - the per-request SULV ack is probably NOT the streaming gate; ch14 IS. Emulator rebuild: open ch14 with the spawn burst + path-chain export, stream sub-level actor updates on it; the C++RE SULV ack stays DEFAULT-OFF. Notes: Debugging/sulv_s2c_capture_notes.md. NEXT: decode the ch14 export/delta grammars exactly (IDA the client receive path if bit work stalls), rebuild the ch14 emission, live-verify.

> Updated: 2026-09-30 (S2 first decode pass - capture framing SOLVED; the world-streaming response FOUND, grammar unpinned) - replay_data.bin (the July capture, the ONLY real-server source in the tree) framing solved: 19B record header + payload + ONE trailing gap byte, bsb = prefix end (152/160/162 variants), all 29,010 records walk to exact EOF (Debugging/s2_extract_sulv_acks.py -> Debugging/output/s2_ack_candidates.txt). Direction: the capture is the real server's SEND stream (client C>S requests NOT in it; the C>S SULV fixtures came from the x64dbg-trace capture - zero bit-phase matches - and that trace was a REPLAY session whose S>C side is our own emulator, per RUNBOOK-trace-capture.md). FINDING: 38 packets (seqs 14327-14643, right after the join) carry '_Generated_' sub-level paths - the real server's world-visibility response riding ch3-reliable bunches (ctrl=0 pause=1 rel=1 SIP(3) verified): [32 zero bits - chSeq region unpinned][GUID ObjectId=0x07000000/0/0][32 zero bits][path FName chain: _Generated_/XXX (num=0) -> Verra_World_Master (19B, num=0) -> PersistentLevel (16B, num=0) -> StaticMeshActor_UAID_... (num varies) -> StaticMeshComponent0 + more] - the path-as-FName-list form the client's RegisterNetGUIDFromPath_Client consumes. This is NOT the C++RE dispatch-byte ack shape (Ack_Wire_Format.md) and NOT the C>S request-cell shape (0x30C2D1703186: zero hits). The verified PacketParser yields no clean first-bunch-header parse in [150,600) (S2CaptureProbe sweep probe). Working notes: Debugging/sulv_s2c_capture_notes.md. NEXT: IDA the client's ch3 receive path (sub_3F2F820 chain) to pin the exact bunch-header grammar, then rebuild the emulator's S>C response as path-chain registration bunches and live-verify - that is the streaming gate.

> Updated: 2026-09-30 23:23 run (S1 fix run #2 - session STABLE, streaming still gated on the SULV ack) - Defaults run (SULV ack off, no NPC): NO disconnect, NO corrupted packets, NO ConnectionLost, clean client exit - the session survived the whole window (world entry 23:23:27, exit 23:24:30). ServerAcknowledgePossession sent at frame 469 (possession works); the input-mode flip to CapturePermanently at 23:24:04 did NOT reproduce the UISave movement crash (client kept running ~25s more, clean exit). Remaining blocker = world streaming: zero _Generated_ sub-level loads, 88 unanswered ServerUpdateLevelVisibility requests, and the client's NetFaultState auto-escalated Fault->PersistentFault ~13s after entry (non-fatal warning, but it is the client complaining its visibility grants never arrive). ReadFieldHeaderAndPayload RepIndex errors at spawn = known graceful noise (possession provably worked). CONCLUSION: the SULV ack is THE streaming gate. S2 ground truth: the capture's own S>C stream - the 2026-09-07 analysis already used the "BDB = 114+8N (mod 8 = 2)" size class to find ack-shaped S>C bunches in the capture, so real server acks ARE decodable from replay_data.bin; decode them bit-exactly, rebuild the C# builder, BitDiff, then re-enable AOC_SEND_SULV_ACK and live-verify.

> Updated: 2026-09-30 (Phase 6 S1 LIVE RUN - transport fix PROVEN; two new fatal findings fixed) - User run with AOC_SPAWN_NPC=1 + AOC_SEND_ACK_GOODMOVE=1 + AOC_SEND_NETGUID_ASSIGN=1: the m6_streaming_gate PASSED the transport checks (zero "Queuing bunch with unreceived dependency", zero "Received outdated bunch" ch>=3, zero PersistentFault; ALL spawn packets delivered in order ch3 28-31 / ch4 28-30 / ch5 28; the resend machinery healed the one unacked bunch; arrival probe acked). But the client disconnected to character select ~1s after spawn via two NEW errors, both first-time-reachable BECAUSE the transport now delivers everything: (1) packet 13358 = the NPC spawn bunch on ch4 -> "Received channel open command for channel that was already opened locally. Actor: PlayerPawn_C" -> "Received corrupted packet data" - ChannelAllocator.FirstChannel was 4 while the sequencer owns 3/4/5 for PC/Pawn/PS; FIXED: FirstChannel 4->6 (test expectations updated). (2) packet 13360 = the SULV ack on ch3 -> "UActorChannel::ReceivedBunch: ReadContentBlockPayload FAILED. Bunch.IsError() == TRUE. Closing connection" -> NetworkFailure ConnectionLost -> character select (ack #1 at packet 13359 also misparsed: "ReadFieldHeaderAndPayload: Error reading RepIndex" - logged, not fatal). The client parses ch3 as the PC's ACTOR channel (content-block stream); the C++-RE-derived dispatch-byte ack format (game_server.h, "no runtime capture of an S>C ACK exists in the repo" per AckBitDiffTests) does NOT fit that parse in our live context. IRONY: the acks were never processed before S1 (parked behind the seq gap), so this was invisible until the transport worked. FIXED: AOC_SEND_SULV_ACK now DEFAULT-OFF (both queue site and both drains; queue site gated so the post-bootstrap list no longer grows when off). S2 is now CONFIRMED required: rebuild ClientAckUpdateLevelVisibility against real evidence (the '~7349-7538' in Ack_Wire_Format.md is game_server.h SOURCE lines, not capture packets - the C++ RE is the doc's only ground truth and the live client rejects it) and re-verify on a live run. NetGUIDAssign (AOC_SEND_NETGUID_ASSIGN=1 this run) was received CLEANLY (8 NMT_NetGUIDAssign lines, no corruption) - exonerated for this run; still not needed (inline exports carry classes). m6_streaming_gate.py now also FAILs on "Received corrupted packet data" and "Network Failure" (verified: exits 1 on this run's log). GameServer.Tests green after the channel-floor + gate-flag changes. NEXT: user live run WITHOUT the SULV ack (default) - does terrain stream with the transport fixed and no acks? If yes: S2 becomes optional/polish; if still stalled: S2 is the blocker.

> Updated: 2026-09-30 (Phase 6 S1 - reliable transport: the streaming stall ROOT-CAUSED and FIXED) - The 2026-09-30 ClientLogs were decoded offline (Debugging/audit_spawn_ledger.py -> Debugging/output/s1_spawn_ledger.txt). Findings: the client received the ENTIRE spawn burst (PC open ch3 chSeq=333, pawn frags ch4 333/334, PS ch5 333, possession ch3 334) but the NameUpdate bunch (ch3 chSeq=335, 25B) was lost in transit and NEVER retransmitted, so the client parked every later ch3 bunch behind "Queuing bunch with unreceived dependency: 340 / 335" (8 parked) and escalated NetFaultState to PersistentFault. The SULV ack stream was ALSO killed: both ACK builders never advanced session.OutSeq (duplicate packet seqs - the client's notify layer discards dups; only ~8 of ~60 acks processed, one per keepalive window). Zero _Generated_ sub-levels ever loaded (0 in AOC.log). Fixes shipped (GameServer.Tests 366 passed / 0 failed / 5 skipped, incl. 9 new ReliableDeliveryTests): (1) ClientSession.NextReliableChSeq - ONE per-channel S>C reliable tracker, seeded from InReliableBase+1 on first use per channel (AoC initializes the client's InReliable[ch] from our server seq for ALL channels - InitSequences comment), and the sequencer seeds it post-burst with each channel's last consumed chSeq so post-spawn senders continue without a gap; (2) ReliableDelivery.SendReliable/DrainResends - every reliable bunch is registered and RESENT until the client's cumulative packet ack covers it (grace 300ms, cap 8/drain, budget 10 sends), drained from the 1s post-spawn keepalive loop AND after every inbound packet (HandleGameData retires on ClientAckOfServerSeq then drains); the ACK builders now route through BuildGamePacket so OutSeq always advances; (3) NPC EmitSpawn chSeq-0 bug fixed: ChannelAllocator.NextChSequence returned 0 on FIRST use, so the NPC spawn bunch went out with chSeq 0 and the client discarded it as "Received outdated bunch (Channel 4 Current Sequence 334)" - the NPC emission DID reach the wire in the sessions-2/3 run; the client dropped it; (4) ack chSeq encoding now uses the ActorBuilder-consistent early-exit SerializeInt(1024) (provably byte-identical to the C++ RE's fixed 10-bit WriteBits for ALL values - both emit exactly bits 0..9; the AckBitDiff value mismatch was the chSeq derivation, and AckReferenceAssembler now mirrors NextReliableChSeq; AckBitDiff green). Dispositions: "Bunch header overflowed" = BENIGN, not fixed by design (the client parses our capture-derived sentinel+termination tail as a phantom ch0 bunch and continues; 7 warnings in 44s, zero functional loss - changing Finish() would deviate from the capture-derived packet format); /Game/ThirdPersonCPP/Blueprints/PlayerPawn = LIVE-RESOLVED by the client (RegisterNetGUIDFromPath_Client + RegisterNetGUID_Client -> PlayerPawn_C_2147479114 created from it), NOT a broken placeholder. Hygiene: DumpSpawnState now writes Debugging/output/aoc_spawn_dump.txt (was %TEMP% - repo dump-location rule) and no longer consumes the real send's OutSeq (restored after the dump). Live gate: Debugging/m6_streaming_gate.py over ClientLogs/AOC.log (verified to FAIL on the pre-fix log: 8 queued / 1 outdated / 1 PersistentFault / 0 _Generated_ loads). NEXT: user live run - gate exit 0 (zero parked, zero outdated, no PersistentFault) + terrain actually renders (user visual); then P2 player completeness.

> Updated: 2026-09-30 (Phase 6, sessions 2-3 combined attempt + REORDER) - **M5 NPC smoke FAILED (the NPC never reached the client) and M4 ACK is unexercisable: the reordered assessment (world streaming first) stands.** The user ran with AOC_SPAWN_NPC=1 + AOC_SEND_ACK_GOODMOVE=1: the client entered the world identically and crashed on movement as before. m7_smoke_gate: frame 950 PASS, zero ContentBlockFail, zero SubObj: Null - but **FAIL: no SerializeNewActor END with an ObjectId in the NPC block [0x3000000, 0x3000100)** and zero NPC/50331648 mentions anywhere. Code audit: the seed path LOOKS correct end-to-end (SeedProofOfLoopNpc at host startup -> Registry.Spawn -> ActorSpawned -> BroadcastManager.OnSpawn -> VisibilityManager.AddActor; the client's world-ready -> AddClient queues ALL known actors as NewlyVisible; the 20 Hz Tick drains -> RealPacketEmitter.EmitSpawn -> NetGuidAssign + BuildSpawn + send) - every guard in that chain is a SILENT return, so the failure is invisible at runtime. **Diagnostics added (build-clean, 24 replication tests green):** RealPacketEmitter.EmitSpawn now logs the session-miss/no-endpoint guards, the channel/chSeq, and the sent-packet size; BroadcastManager.Tick logs every non-empty drain diff (the newlyVisible list) and skips-with-a-log. The next NPC attempt shows exactly where the chain dies. M4 note: AOC_SEND_ACK_GOODMOVE cannot be exercised - the movement crash fires BEFORE any ServerMove reaches the wire (zero ServerMove bunches in the log), so there is nothing to ACK. **Decision (user-approved): P6.4 reorder - world streaming/terrain first, then player completeness (appearance + root values), then NPC smoke as the regression gate.**

> Updated: 2026-09-30 (Phase 6, P6.4 session 1 run 6 - **M6 CLOSED**) - **the run-5 component-outer fix PROVEN live: all 6 pawn component export leaves resolved with real sub-object paths** (`PlayerPawn_C_2147479043.AlignmentComponent`, `.InteractInfo` -> CharacterSecondaryInfo, `.BaseCharacterInfo` -> PlayerInfo, `.CombatInfo` -> PlayerCombatInfo, `.AbilityComponent` -> AoCAbilityComponent, `.StatsComponent` -> AoCStatsComponent - the client log now names the real classes); zero "Stably named sub-object not found" lines. The client entered the world identically (possession ACKed, sentry Location = the exact SpawnProfile coords, 136 s in-world) and crashed **identically** to run 5 (0xC0000005 AV read [0x8], RVA 0x3b82896, sub_673E1D0 "UISave_v9" <- sub_6ADCF80 v8=NULL): the user correlated the trigger with **trying to move** - the log shows the viewport mouse-capture toggle (the input-mode flip) right before the crash and ZERO ServerMove bunches. Disposition: a CLIENT-SIDE null-deref in the UI-save subsystem on incomplete world state (no HUD/UI wiring) - not a wire-grammar bug; named residual, post-M6 scope. **M6 = PASSED + CLOSED.** Next: session 2 = M5 NPC smoke (AOC_SPAWN_NPC + Debugging/m7_smoke_gate.py), session 3 = M4 ACK no-fail (AOC_SEND_ACK_GOODMOVE + AOC_SEND_SULV_ACK).

> Updated: 2026-09-29 (Phase 6, P6.4 session 1 run 5) - **M6 RENDER GATE CROSSED: the client ENTERED THE GAME WORLD.** ch3 PC + ch4 **PlayerPawn_C_2147479043** (the archetype export pair resolved through the static-form registration) + ch5 PS all spawned; zero "Invalid replicated field" failures (the run-4 A1 bTearOff-entry fix eliminated the fatal path - the entry now aborts gracefully at "Error reading RepIndex", non-fatal); the client sent **ServerAcknowledgePossession** (possession fully established); the pawn rendered its presence marker (the PLAYER nameplate - NameplateComponent, a BP SCS component instanced client-side) at the exact emitted spawn coordinates (sentry Location X=-777664.500 Y=616578.700 Z=15952.000 = SpawnProfile). The client ran ~37 s in-world, then crashed: 0xC0000005 AV read [0x8] at RVA 0x3b82896 (sub_3B82890's [rcx+8], rcx=NULL) via sub_673E1D0 (the "UISave_v9" UI-save flow) with v8=NULL from sub_6ADCF80 (a delegate-registered subsystem tick) - a CLIENT-SIDE null-deref on incomplete world state (no HUD/UI wiring), not a wire-grammar bug. Two named residuals: the RepIndex logged noise (the A1 entry's 5-bit handle Max=31 vs the client's RepLayout width - graceful, harmless) and the pawn's 6 component blocks skipped ("Stably named sub-object not found" - the component leaves were bare-name + no-outer = path-without-object; FIXED: the leaves now carry the pawn ACTOR as their outer + HasChecksum, the real server's 0x06/0x07 form - the path resolves relative to the actor once its GUID binds at fragB's SNA). World terrain + UI = post-M6 scope. GameServer 356/5/0. Run 6 = the user re-runs.
> Updated: 2026-09-29 (Phase 6, P6.4 session 1 run 4) — **THE PAWN SPAWNED AS PlayerPawn_C (the archetype pair resolved through the export path; SetChannelActor + CreateReplicator) — then "Invalid replicated field 0 in PlayerPawn_C" on the A1's zero-filled interior → Closing connection. FIXED: A1 = SIP(14) + one real H4 bTearOff=false entry (SIP(0) = the client's V3 terminator and drops every later block; zero fills = the 2026-08-25 PC failure mode); component/D interiors = SIP(0), the PC's live-proven shape. Content stream 1538 bits. GameServer 356/5/0. Run 5 next.** (Prior entry: Updated: 2026-09-29 (Phase 6, P6.4 session 1 run 3) — **The pawn open SPLIT works (fragA exports-only + fragB = 4950 bits reassembled) and the archetype pair registered — but the SNA archetype GUID mismatched the registration (srv=60/rnd=hash vs the static srv=0/rnd=0) — FIXED: the SNA writes the static form; the NMT CDO assignment removed. GameServer 356/5/0. Run 4 next.** (Prior entry: Updated: 2026-09-29 (Phase 6, P6.4 session 1 run 2) — **The NMT flat-path registration does not resolve the archetype (run 2 same failure) — fixed with the archetype export pair + the pawn open SPLIT into two partial bunches (the capture's over-cap shape); re-run pending.** The PS archetype resolves via its export-section pair; the NMT NetGuidAssign flat path does not ("loaded NULL"). The archetype pair (pawnAsset + pawnCdo) rides the pawn's export section; the open splits into exports-only partial-initial + content partial-final; the chName now rides every reliable fragment (the capture's split-open shape). GameServer 356/5/0. Run 3 next. (Prior entry: Updated: 2026-09-29 (Phase 6, P6.4 session 1 run 1) — **The wire path is LIVE (spawn bunches ACKed, PC + PS spawned, SULV/visibility flow working); the pawn failed on an archetype misidentification — fixed, re-run pending.** 0x6D5B8B6E7A3DDD97 ("PawnClassArchetypeObj") = the GOBLIN CDO (Default__Goblin_LanguidGoblin_C; the capture's "player pawn" channels are goblins) → ch4 "Unresolved Archetype GUID" → no pawn → no possession → the client stuck at the loading gate. Fix: minted PawnClassCdoGuid (0x51A9E2C701D0F001) + NetGuidAssign to the PlayerPawn_C CDO path + the SNA writes the same 128 bits; GameServer 356/5/0. Run 2 next. (Prior entry: Updated: 2026-09-29 (Phase 6, P6.2) — **The pawn emitter 7-block rewrite SHIPPED + the dead capture-splice machinery deleted.** Trailing regions resolved (PawnBlockTrailingDiag): the client property loop consumed every pawn block to exhaustion (FieldHeader pos==total: 672/529/153/241/18/202/1563) — no trailing regions; only blk6 emitted Mode-B FH events (Max=23) — the A1 + 5 stably blocks are the per-class command-table path (no FH events; fh + Mode-A-sweep + command-walker all fail to parse the interiors). The rewrite: SNA ends at 680 with the FULL 296-bit transform (loc 81b MAIN + rot 20b quantized yaw + scale 194b full-precision + vel 1b; SpawnProfile.SpawnYawDegrees=330.47) via ActorRuntime.Transform + SpawnHeaderWriter.WriteSpawnTransformTail; A1 [1][1] SIP(672) + 5 stably + D at the capture positions (680/1370/2046/2346/2734/2891/3240; payloads 698/1517/2193/2493/2873/3038/3387), interiors zero-filled at the capture bit-lengths — content stream 4950 bits, bit-length-identical to the capture. Oracles (PawnSpawnEmitterTests 4/4): the SNA decodes back to 680 with the transform round-trip; the decode-back walk = exactly 7 blocks at the client-trace positions; interiors bit-zero. GameServer 356/5/0. P6.2e deleted: PossessionBunch + V3BlockSplicer + the FromCaptured/AssembleWithCapturedTail family (the retired captured-tail model, zero live callers; BuildPlayerStateSpawn transiently caught in the cut and restored HEAD-identical). P6.2d dispositions: PC [01]/PS block omissions stand (live-proven minimal); CloseReason = reader-side only (no deleted blocks emitted); LocationMaxBits = legacy loc-only path (PC/PS), superseded on the pawn by ActorRuntime.Transform. NEXT: the P6.4 live sessions (M6 render → M5 NPC → M4 ACK).
> Updated: 2026-09-29 (Phase 6, P6.1c follow-on) — **The 209-bit raw-group family DECODED (the 1-GUID SNA form); the standalone middle-fragment misaccounting fixed; merged fails 113 → 1, standalone 241 → 23 — both residuals named.** sub_4285F10 asm gates the archetype/level/transform reads on the actor GUID ServerId+Randomizer qword != 0 with bit 0 clear — path-registered actors serialize ServerId=0/Randomizer=0 and the SNA reads ONE 128-bit GUID (trace: 114 SNA entries Total=209 → 115 rets Pos=128; then ONE 71-bit ActorRootRepLayout block = 128+2+8+71). The chunked SIP (sub_14F5750) IDA-grounded: 8-bit chunks, LSB=continuation, 7 value bits, max 5. SpawnHeaderReader gains the 1-GUID branch; the m7 scan standalone accounting gained cross-packet fragment tracking. Oracles: m7 accepted 626 → 742, fully-clean 959 → 1071/1072, Stage-2 raw 446 → 330; full suite 353/5/0 + DocTests 9/9. Remaining residuals NAMED: merged 1 = ch3 seq955 (the confirm-block case); standalone 23 = 3 ch0 control bunches + ~20 partial-INIT fragments the walk reads PartialInitial=0 on (the partial-flag desync).
> Updated: 2026-09-29 (Phase 6) — **P6.3 DONE (the v4 re-capture landed; every oracle re-grounded) + P6.1e DONE (the P2.1 layer re-baselined with the property-less skip).** The re-capture `ClientLogs/x64dbg_TraceExecLogger_v4_20260928.txt` (45 MB, 242k lines, the full corpus; `x64_bp_setup_v4_20260928.dd64` archived alongside per the convention): 1,700 FH pairs + 9,001 FieldHeader + 6,824 HDR/BDB pairs + 13,020 RepLayoutWalk + 12,482 PB + 7,369 RCP/Block + 1,386 Export + 1,202 SNA. **Oracles on the fresh capture:** P2.1 = 4,547/4,904 → **4,587/4,904 (93.5%)** after the P6.1e fix (0-payload GT blocks filtered — the client's FH layer structurally cannot log property-less blocks, P6.1b); P2.3 (fh) = **702/779 (90%), mirror-pos-missing = 0**; the residual = gt-block-missing=77 (ch3 ord16+ = the 1965-bit family's ordinal-join misses — NAMED). One crash fixed en route: `ReplayPerPropertyDiff.CopyBits` IndexOutOfRange on mis-joined windows — made defensive. The m7 scan re-ran with trace-Max grounded (the raw-group property decode now has the per-channel Max; accepted 626/0 + raw 446/113 + 959/1072 unchanged). The sub-family-1 decode + the P6.2 rewrite = the next sessions' work with the grounded data. (Prior entry: 2026-09-28 (Phase 6 opened) — **P6.0 + P6.1a/b/c/d/f + P6.4-part1 DONE (the FastArray 56-fixture residual DISSOLVED; the +233 bits resolved; the M7 metric pinned; the 75 "fails" reclassified; the 113 raw-groups split into two byte-evidenced sub-families; the live runbook refreshed).** (1) **P6.0 — capture-archive hygiene + baseline + pin:** the v4 full-corpus trace capture (2026-09-16, the fh-oracle 904/904 ground truth) was found OVERWRITTEN by a live-client session log — archived as `ClientLogs/x64dbg_TraceExecLogger_liveclient_20260928.txt`; `RUNBOOK-trace-capture.md` now carries a mandatory archive convention (dated trace name + the .dd64 that produced it archived alongside — a trace is only interpretable with its BP database) + a capture log table. Baseline: full-sln GREEN — GameServer **346/5-skip/0-fail** (7m44s), Protocol 154/154, Tether 19/19, Store 7/7, Services 35/35, DocTests 9/9, Server.Tests 3/4 (live-only); the 09-28 handoff's "5 fail" was the 5 documented SKIPS. `FullReplayDecodeTests`' MalformedCount alarm tightened < 45000 → **== 0** (passes 2/2) — the shipped-walk decode has measured 0 since the hsf-gate + fragment-aware fixes; the M7 gate's literal anchor. (2) **P6.1a — the FastArray "alternate-shape family" (56 fixtures) DISSOLVED as a joining artifact:** the carve's fixtures are per-bunch chunks, but the deltas ride REASSEMBLED fragment groups — a mid-fragment is a mid-stream slice (the Phase-1 lesson repeating). Against the fragment-aware merged content (GtContentPath.WalkReplay, the 904/904-validated reassembly model) the run layout locates for 161/162 (ch,seq)-keyed groups; the ground truth re-distilled PER DELTA (`Debugging/fa_distill.py` → `fa_expected_model_deltas.json`: each client num_changed event = ONE delta, 1605 total; the old (ch,seq,prop) grouping concatenated multi-delta bunches — 447 anchors carry >1 same-prop delta) → the gate `FastArrayMergedResidualDiag.Diag_MergedPerDeltaGate_LocateAndReencode`: **163/164 per-delta keyed StatInt32InstRep groups locate, 163/163 BIT-EXACT** (asserted). The 1 miss NAMED: ch19_seq983's nc=335 delta = 331×128-bit elements + a 4-element 192-bit-stride tail (keys 668/390/669/670; full-GUID variant candidate, field split unresolved) — byte evidence in `Debugging/output/fa_merged_residual.txt` + the REASM2 dumps. Matrix FA row → TRACE-VERIFIED; owner doc FastArray_Delta_Wire_Format.md (banner + §5 rewritten). (3) **P6.1f — the +233 bits RESOLVED by IDA** (the last coverage-matrix UNKNOWN row): the flag bytes assemble sequentially in sub_4230D50 (v192 = bunch+232, v193 = +233, v194 = +234) — **+232 bit2 = bIsReplicationPaused** (after CloseReason, before bReliable), **+233 bit0 = bHasRepLayout** (after the 0x80 package-map-exports bit; = sub_3F2F820's a4), **+233 bit1 = PartialHasExports** (the repo's "CEF" bit; functionally the SetData re-scope gate in sub_3F32E00), the ctor sub_3F176F0 clears +233[0:3] per bunch while bits 3–7 persist across buffer reuse (named residual); +234 = CloseReason. Matrix row → IDA-DERIVED; UNKNOWN count now 0. (4) **P6.1b — the 75 accepted-group "fails" RECLASSIFIED (never failures):** the block dumps (FastArrayMergedResidualDiag P6.1b) show clean 8/9-block walks whose only flag = PayloadZero on a legitimate property-less DynamicSubObject block ([GUID][SIP(0)] — the shape the PC emitter writes and the client accepted live); the P2.1 "extra 0-payload block" reading was never a divergence (the client's FH layer logs no property headers for property-less blocks). Fix: `GtBlockFailReasonExtensions.IsRealFail` (PayloadZero + V3Terminator excluded) wired into GtContentPath's both failCount accumulators + the m7 scan's block totals. **Result: accepted failing 75 → 0; fully-clean merged 959/1072; merged blocks clean 4101 (real-fail basis); standalone fails 241 (real-fail basis).** The TRUE merged residual = the 113 raw-group BdbOverflow walks (P6.1c). Trace-existence hard-asserts (GtMergedWindowDiag, ReplayPerPropertyDiff, SnaTrialGuardDiag) converted to the documented skip-with-reason (the archived capture; the P6.3 re-capture un-skips). (5) **P6.1c+P6.1d — the raw-groups split into two sub-families + the standalone triage:** `RawGroupSnaDiag` → `Debugging/output/raw_group_sna.txt` — **sub-family 1 (the 209-bit family, ~111/113): NOT real SNAs** (the recurring pseudo-archetype 0x088000000000123B = the 4667 flag value; garbage actors; level=0) — the trial correctly rejects; the content = property-stream/ActorUpdate-family content walked as V3, decode = P6.3-gated. **Sub-family 2 (ch3 seq955 = the PC's OWN GUID + ch220 seq955): real SNAs mis-rejected by the confirming-block requirement** (their post-SNA content starts with a non-actor-root block = the re-delivery structure); the set-only relaxation was TRIED and REVERTED (net regression 113 → 119 via the actorChannels cascade; the revert restores 626/0 + 446/113 + 959/1072) — the NAMED residual, root-cause = P6.3's fh ground. **P6.1d: the standalone 241 triaged by channel** (ch3 63 dominant, ch168 28, ch19 19, ch6 16, ch122 13, ch121 10, ch126 9, ch118 8, ~25 channels; deeper root-cause = P6.3-gated). (6) **P6.4 part 1 — RUNBOOK-live-client.md refreshed:** the stale P2 note corrected (P2 COMPLETE 2026-08-18); M-labels reconciled (ACK row → M4, NPC gate → M5); **AOC_SEND_SULV_ACK default aligned to the documented default-ON** (both drain points; GameServerHostTests 2/2 after the flip); AOC_SPAWN_MINIMAL docs aligned to the code (default = the 4 proven bunches; =1 adds NameUpdate). (Prior entry: 2026-09-28 — **Phase 5 item 5 CLOSED (the located-corpus gate GREEN; the residual named) + item 4's docs consolidated.** (1) **The semantic ground truth came free:** the client's own decode log `Debugging/output/array_replication.json` (the carve tooling's anchor source) carries per (channel, seq, property type) the `num_changed`/`num_deletes`, the array's total `element_count`, and every changed element's **RepKey in wire order** (`new_element` events) — distilled to `Debugging/output/fa_expected_model.json` (980 delta groups; StatInt32InstRep = 269, 162 with element-id sequences). (2) **The element framing CRACKED:** the delta run = [u32 ArrayElementCount][u64 ZeroField][u32 NumChanged][N x (u32 RepKey, u64 ObjectId, u32 ValueRaw)], all LSB-first, the run bit-aligned; the RepKeys in wire order = the client log's new_element sequence; the values decode as clean f32. Verified: 106 of 162 ground-truth-keyed StatInt32InstRep fixtures locate the run and re-encode BIT-EXACT. (3) **The C# pair:** src/Aoc.Protocol/Replication/FastArrayDelta.cs (the model + FastArrayDeltaReader.LocateAndDecode/DecodeAt) + FastArrayDeltaWriter.cs (the exact inverse, the Option-2 rule); the oracle = FastArrayDeltaWriterTests (4/4; Protocol suite 154/154). (4) **The receive architecture fully mapped** (8 x64dbg rounds v9-v16 + the IDA dive): prelude sub_44E4A40 (1-bit gate + the slot-51 initial next-key + the conditional 4-byte 0xAB8B4D1D) → the walker sub_44E6570 (the command-tree walk, the u16 handle = BE on wire via sub_14E7250, the slot-51 next-key) vs the changelist reader sub_44E55B0 ([SIP handle][SIP subLen][sub-reader] pairs — the +240-bit0 alternate, COLD in every workload); sub_44D5530 fully decompiled (.ida-mcp/sub_44D5530.c) with the two modes; sub_44EC2A0 = the variable-frame field reader ([SIP bit-count][bit-count raw bits] via the slot-392 bulk read) — the alternate-shape family's format, its sites cold in the captures. (5) **The residual (named):** 56 fixtures (the seq956 family ×37) = the alternate-shape deltas riding the walker's variable-width stream (the keys bit-packed with per-element alignment drift); the closure route = the offline frame-parse + the SDK command tree. **The 8-round capture lesson:** the client re-buffers every bunch into per-walk sub-readers whose bytes are never byte-identical to the emulator's per-bunch log — wire-side byte maps are structurally unavailable; offline derivation is the route. (6) Owner docs: wire/FastArray_Delta_Wire_Format.md (NEW) + wire/GrammarCoverageMatrix.md (the FA row → CONFIRMED) + ida/Capture Prep - Items 4 and 5.md (the item-5 architecture + the v10-v16 recipe/results) + the plan change log + the memory fa-changelist-grammar-ida-derived. Remaining (named): the 56-fixture family (offline route, banked); Phase-5 closure = this entry; then Phase 6. (Prior entry: 2026-09-25 — **Phase 5 item 4 CLOSED (the ServerMove typed record model): the move-record grammar RESOLVED field-by-field and the codec restructured.** (1) **The grammar (v6 SM-container probe → 0x3DFC5B0 → decompile-verified):** the records START at payload bit 59 (the old "[59,95) ts + 4-bit tail" framing = rec0's f32 timestamp + the low 4 bits of rec0's accel quantize header); the container (sub_3DFC5B0, vtable RVA 0xB110928 slot 2) = [rec0][I0 = SerializeInt(m0,16) = 4b][f8 = container[8]&1][if container[8] != 0: [f9][rec1][I1 = SerializeInt(m1, 16|8)]][f10][if container[10] != 0: [rec2][I2 = SerializeInt(m2,16)]][f11] — the gate tests the WHOLE container byte while one bit hits the wire (a1[8] = 2 ⇒ rec1 behind a 0 wire bit; the capture: 161 singles / 460 Sticky + 6 Direct two-move / 5 Direct three-move); the record (sub_3DFC1C0) = [u32 ts raw f32][accel vec ×10][loc vec ×100][rot 3×([1b][u16])][flags 1b→u8 def 0][base 1b→objref][bone 1b→FName][byte2 1b→u8 def 1]; the vector (sub_1D31C60 fallback) = [SerializeInt(h,128) = 7b][3×w-bit two's complement], w = h&63, h = w|(precision<<6); the per-record accel flag I = SerializeInt(m,16) after EVERY record, m = 1 ⟺ that record's accel ≠ 0 (two outliers = pre-quantization accel). rec1/rec2 re-send earlier buffered moves verbatim; rec1 = the previous SENT move (the hunt log drops packets). (2) **BASE/BONE: zero occurrences in the capture** (the earlier readings = truncated-grammar artifacts) — the objref/FName value formats stay untested (never emitted in replay). (3) **The 171-bit first-send anomaly = the ONE documented decode failure** (sub_1D31C60's h=0 edge path + frame 433/16/12), pinned in its own test. (4) **The codec:** `ServerMovePayload` restructured to the typed model (`ServerMoveRecord`/`ServerMoveVector`/`ServerMovePendingMode`, two-pass Encode deriving every byte from the model — no opaque carry); a REAL bug found+fixed en route: the decode helpers took the `Ue5BitReader` ref struct BY VALUE (every helper read was discarded — the position never advanced; the old codec worked only because it was all inline). (5) **Gates:** `ServerMoveCaptureDecodeTests` 8/8 (627/628 structured bit-exact + the shape/flag laws + the anomaly pin + the DetectServerMove reconciliation 627/627 with the MODEL); full solution green — GameServer **346/5/0** (+4), DocTests 9/9, Protocol 150/150, Tether 19/19, Store 7/7, Services 35/35, Server.Tests 3/4 (the pre-existing live-only ClearTextGrpc). Owner docs: `wire/CS_Gameplay_Wire_Format.md` (banner CONFIRMED + the record-grammar table + the records-start-at-59 correction) + `wire/GrammarCoverageMatrix.md` row 73 + `ida/Capture Prep - Items 4 and 5.md` (RESOLVED section) + the plan change log. Remaining: Phase 5 item 5 (the FA walk analysis); then the closure pass. (Prior entry: 2026-09-22 (later) — **Phase 5 item 6 DONE (offline IDA + fixture decode): the pawn "residual" OVERTURNED + the +40-reader suspect OVERTURNED + the true post-SNA structures landed.** (1) **The +40 reader hunt:** the UActorChannel vtable FOUND (base `0xA60DE80`; slot 112 = `sub_3F30430` = the bunch dispatcher that calls ProcessBunch — confirmed by decompile: takes (channel, bunch), reads the export section, Actor at +0x88 matches the SDK's `UActorChannel final`); **slot 125 (+1000) = `sub_3F1C7D0` = a FLAG-SETTER, ZERO bunch reads** (clears channel-flag bits 8-9 at +0x50, sets bit 3, tail-calls slot 106 = `sub_1379470` = `return -1`) — **the long-standing "+40 reader = vtable+1000" suspect OVERTURNED.** All direct-window suspects now ruled out: the SNA tail (`sub_4285F10` fully decompiled for the FIRST time — reads nothing after the velocity; the transform order loc→rot→scale→vel confirmed; the rot-has read = bunch vtable+392 + `sub_1438940`/`sub_141ED80`), SetChannelActor (`sub_3F3E000`), the +1000, and the actor-creation path (`sub_41957A0`'s callees are all transform/actor machinery). The +40 reader = UNATTRIBUTED (a deeper path — named residual). **(2) The 40-bit PC tail = PADDING, REQUIRED, retirement NOT safe:** ConstantSemanticsTests (walk from T+40 exact A1 519 + D, from T garbage) re-confirms the 2026-08-24 live proof (the client consumes exactly 40 bits). **(3) The pawn "127-bit residual" OVERTURNED — NO residual:** the current grammar parses the pawn's FULL 296-bit transform (hasRot/hasScale=1, T=680) and the walk from T=680 consumes the region EXACTLY as 7 V3 blocks (A1 root property block + 5×S + D; endPos=4950=contentBits); the walk from T+127 lands on garbage. Same for Variant646 ch90 (7 blocks from 680; A1 681b, block[3] 449b; endPos=5167). The old "residual 680..807 + S0 at 807 + B1–B9" reading = the 2026-08-16 walk's misinterpretation; the real family differences = the A1 payload (672 vs 681) + block[3] (241 vs 449). **(4) The PS-family 3-bit runs = misparse artifacts** (ch130 = a VALID PS parse: the real PS archetype 0xC3E8EE6168429C0D, T=487, zero-run=0, exact 2-block walk A1 407 + S 216; the sweep's ch125 row = a garbage-archetype misparse with spurious hasVel) — the "PC-only" tail claim RESTORED. The sweep's ch80 48-bit run = likely artifact (an S-first walk = not an actor-root-first parse). **(5) Emission impact:** the pawn emitter (`PawnV3BlockGenerator`: the 127 zeros + S0 + B1–B9 + the short has=0 transform) = built on the old misinterpretation — the in-code comments updated to the true structure; the emission rework (the full transform + the 7-block structure) = the M6 emitter phase (the A1 root payload = the per-class handle map, not offline-derivable — the Phase 5 item 3 blocker); NO emission changes this task. The PC's `PostTransformTailBits = 40` stays (REQUIRED). Variant646's dead record KEPT with the verdict in its doc comment (user decision). **(6) Items-4/5 capture prep (user pick):** the ServerMove C→S send path = `sub_5E9B8C0` → **`sub_3DCD0E0` = CallServerMovePacked** (the string + the FName entry; callees incl. `sub_1D32D00`/`sub_3E03300`/`sub_3D67750`) and the FFastArray cluster (the "FFastArraySerializer" FName → 66 referencing functions; the heaviest: `sub_5C54C90`, `sub_5EDAED0`, `sub_61070A0`, `sub_6553900`; the shared callee **`sub_1D32650`** = the delta core — item 5's inversion target) → written to `ida/Capture Prep - Items 4 and 5.md`. **Gates:** ConstantSemanticsDiag 3/3 + ConstantSemanticsTests 3/3; build 0 errors; matrix rows 38/39/84/85 flipped (PADDING / ARTIFACT / IDA-DERIVED ×2); DocTests guard C2 untouched (the dual-anchor framing story is not overturned by the SNA-relative findings). Owner docs: `wire/ReplicationGrammar.md` §1.2/§3.3/§7 + `wire/GrammarCoverageMatrix.md` + `PcV3BlockGenerator`/`PawnV3BlockGenerator`/`PawnSpawnTemplate`/`SpawnHeaderReader` in-code comments + STATUS rows 101/104 + `plans/PLAN - Grammar Completion.md` change log. Remaining (named): the 188 merged fails; Phase 5 items 4/5 (user captures); the AoC command FName gaps (user re-dump); the live-client M7 no-fail gate (user dependency). (Prior entry: 2026-09-22 — **Phase 5 items 3+7 DONE (offline, one IDA session): the [0][1] no-rep actor-root block label CORRECTED + the post-open RPC dispatch path FULLY MAPPED.** (1) **Item 3 (command-tree blocks):** full decompiles (session 78482e2a) of sub_3F2F820 + sub_3F2DC60 + sub_44E4620 + sub_44E4A40 resolve the A0 payload form: the property loop (sub_3F2DC60) runs UNCONDITIONALLY after both a4 paths converge (a4 = the header's first bit = hasRepLayout); the mode selector = the LEGACY FLAG ((connection+240)&1) — Mode A (flag set) = the 40-byte rep-layout command path (entries = *(a4+24) + 40*handle, the FProperty via the name-hash table), Mode B (flag clear) = the range-list form (sub_14F5520 bounded SerializeInt, Max = rangeStart+1+count — the fh-verified grammar); the command tree (sub_44E55B0 = ReceiveProperties_r) is the PreInit PRELUDE (a4=1/hasInit), NOT the [01] payload form — the plan item's "44-bit command-tree" label is a stale preliminary label from the retired force:true decode (the current-model boundary for the PC spawn's A0 block = 19 bits, 98 CC 05). Corpus sweep (new `CommandTreeSweepDiag` → `Debugging/output/command_tree_sweep.txt`): 9623 A0 hits (mostly walk misparses — the boundaries are model-dependent: 19/44/102 bits across three decodes), 282 exact-consumption candidates, the recurring templates (87-bit c53 ×many, 102-bit c21, 24-bit 770200/801080). `CommandTreeDecodeTests` (3/3) snapshots the ambiguity: the 19b PC candidate consumes exactly 19 bits under the cmd-tree grammar but overflows the value read; the property-loop form fires the boundary guard; the 87-bit template parses EXACTLY (the value fits). **The emitters' [01] blocks stay OMITTED** (per-class handle map = the runtime per-channel range table — not offline-derivable; emitting synthesized/zeroed property values would apply wrong values) — the in-code "grammar unknown" comments updated to the IDA-derived story; emission = the M6/P4 emitter phase. (2) **Item 7 (RPC dispatch path):** FULLY MAPPED, no live re-run needed. The dispatch: sub_3F2F820 = the range-table lookup (aborts if null) + the a4 branch → PreInit sub_44E4A40 (the legacy flag (connection+240)&1 → sub_44E5420 = the ReceiveProperties_r chain; non-legacy = 1 bit + vtable+408 SIP + 4B-if-bit-set + sub_44E6570, SIP 0 = success) + the property loop + the resolved-entry bit0 → cmd-reader sub_44E4620 (the 48-byte-stride command table at *(a1+40): +8 = FName, +20 = size, +40 = -1 gate, +44 bit3 valid, the bounds check handle >= entry+48, the rep-command index map 2*(entry+64+handle); the version gate vs the 16×0xFF GUID key skips the delete bit below version 11) vs RPC sub_3F33E80 (the 120-byte-stride RPC record at channel+128: +0 = *(entry+8), +4 = header, +8/+16/+20 = the payload, +32 = driver+1464). **§8.4's RPC names RE-RESOLVED through the authoritative fname_dictionary.json** (stale — 6/6 mismatched; the dictionary's 0xBExx–0xC000 neighborhood = the standard UE APlayerController RPC set in perfect alphabetical registration order, proving the dictionary): **0xBF8E = ClientRestart → ClientRestart WAS dispatched (1 hit, Block 0)** — the prior "ClientRestart is NOT in this set" claim OVERTURNED (the stale table mislabeled 0xBF8E as ClientSetHUD, duplicating 0xBFFA); possession = the PC.Pawn property replication + ClientRestart (the standard UE flow). RPC inventory: `Debugging/output/PC/full_chain.csv` = 2183 distinct resolved FUNC names (the GM-command cluster at 0x55Axx) + 1172 dictionary gaps. cmdtable.bin = the 48-byte table CONFIRMED (RemoteRole/Owner/Role resolve at 48B/+8); the AoC indices = dictionary gaps (user-dependent re-dump); functable.bin identity unconfirmed. The replay capture has NO FName-decodable RPC bunches (rpc_template_probe rpcHits=0, Sep 21). **Gates:** CommandTreeDecodeTests 3/3; matrix rows 48+75 flipped (IDA-DERIVED / IDA-DERIVED+TRACE-VERIFIED); fh oracle 904/904 + P2.1 unchanged (verified in the gate run). Owner docs: `ida/TRACE - ch3 Command Dispatch.md` (banner RESOLVED + §8.4 re-resolution + new §8.5) + `wire/GrammarCoverageMatrix.md` + both emitters' in-code comments + `plans/PLAN - Grammar Completion.md` change log 2026-09-22. Remaining (named): the 188 merged fails; Phase 5 items 4/5/6 (4/5 = user captures, 6 = capture-derived constant semantics); the AoC command FName gaps (0x8C4Fxx — user-dependent re-dump); the live-client M7 no-fail gate (user dependency). (Prior entry: 2026-09-20 (later) — **PropertyValueDecoder reconcile DONE (reader + writer) + Phase 5 item 2 DONE (post-V3 boundary rule class-agnostic).** (1) **The reconcile:** `PropertyValueDecoder` + `ActorRootReader.DecodeProperties` + `PostV3PropertyStream` all reconciled to the fh-verified client grammar (variable-width `ReadSerializeInt` sub_14F5520, termination `Overflowed || handle >= maxHandle` + exhaustion — NO terminator handle; the full-width form + terminator superseded: the real client reads a full-width terminator as a phantom handle-15 entry with Max=31, since the early-exit read of 11111 stops after 4 bits). The SIP(payloadBits) read moved BEFORE the schema lookup (UNCONDITIONAL — the `sub_3F2DC60` grammar; gating it on a known handle spins on unknown handles); `maxHandleOverride` added to PropertyValueDecoder; `PostV3ObjectRefTests` round-trips through the same fh-verified oracle; fresh `PropertyValueDecoderTests` (15 tests: per-type round-trips — the GrammarCoverageMatrix per-type row's previously-dangling oracle — variable-width exact-consumption, garbage-not-consumed, maxHandleOverride, sequential). (2) **Phase 5 item 2:** full `sub_3F2F820` decompile (session 5ca11e6d): NO class-conditional gate — the dispatch keys on the range-table lookup (`sub_1637400`, connection+channel; aborts for any class on failure) + the a4 entry tag (PreInit) + the resolved-entry bit0 tag (cmd-reader `sub_44E4620` vs RPC `sub_3F33E80`); the property loop's only clean exit = `sub_3F2DC60` returning 0 = reader exhaustion. Xrefs corrected: `sub_3F2F820`'s only caller = ProcessBunch `sub_3F2A2A0`; ReceiveProperties_r `sub_44E55B0` reached via PreInit `sub_44E4A40` → `sub_44E5420` (+ FastArray `sub_44D5530` + recursion) — `sub_44E55B0` never calls `sub_3F2F820` (the ActorRootReader header's direction was wrong, fixed). Per-class fh breakdown (new diag section in `client_trace_per_property_diff.txt`): PC 98/98, Pawn 89/89, PlayerState 2/2, NPC-other 708/708, no-arch 7/7 — all 100% agree + 100% exhaustion-closed (PlayerState thin — named). **Gates:** fh oracle 904/904 (100%) unchanged; Protocol.Tests 19/19 (DecodeProperties tests survive the flip — maxHandle=256 byte-aligned); GameServer.Tests 330/5/0 (+15 tests, zero regressions); Protocol.Tests 150/150; DocTests 9/9; P2.1 9874/10169 unchanged. Owner docs: `ida/TRACE - Delta Bunch Grammar.md` §6 item 5 + §8 + `wire/GrammarCoverageMatrix.md` (boundary row → TRACE-VERIFIED all classes; grammar row → TRACE-VERIFIED) + `wire/ReplicationGrammar.md` §3.2/§7 + STATUS open item RESOLVED + `plans/PLAN - Grammar Completion.md` change log 2026-09-20 (later). Remaining (named): the 188 merged fails (all named in `Debugging/output/m7_redecode_scan.txt`); Phase 5 items 3/4/5/6/7; the live-client M7 no-fail gate (user dependency). (Prior entry: 2026-09-20 — **SNA-false-positive fix DONE (Phase 5 item 1 follow-on) — fh oracle back to 904/904 (100%).** Root cause: `SpawnHeaderReader.ReadSerializeNewActor` performs zero validation (3 fixed-384-bit GUID reads always "decode"; `IsValid` never consulted), so the unconditional SNA trial's only check (the confirming actor-root block) false-positives on block-stream bits — ch13 ord4's client applies read blocks from bit 0 with NO SNA entry, yet the trial consumed 581 bits and broke 16 oracle windows (904 → 888). **The guard (widened):** `SpawnHeaderReader.KnownArchetypeObjectIds` (63 nonzero surveyed archetype GUIDs) + `KnownLevelObjectIds` (the dominant 0xE42F6AFE6AC5E219) + `IsValidSpawnHeader` (archetype ∈ set OR level ∈ set, all 3 GUIDs valid) wired into BOTH SNA trials (WalkMerged + WalkPacket); the archetype-only form false-negatived on 85 merged groups whose real SNAs carry unsurveyed archetypes (the level signal recovers them); transform has-bits deliberately NOT validated (they vary per capture). **The Overflowed-flag clear:** the merged walk's walk-raw exits now Restore(0, false) — the trial's fixed GUID reads overflow on short content and a stale flag made the block walk record zero blocks (the ch3 ord3 gt-block-missing signature). **Gates:** fh oracle 888 → 891 → 903 → **904/904 (100%)**; P2.1 9874/10169 unchanged; GameServer.Tests 315/5/0 (+1 diag test, zero regressions); DocTests 9/9. Evidence: `Debugging/output/sna_trial_guard_diag.txt` (widened-guard simulation: zero remaining false positives, 85 false negatives recovered). Remaining (named): the merged fails (accepted-group + raw-group garbage families, all named in `Debugging/output/m7_redecode_scan.txt`); the PropertyValueDecoder ReadSerializeIntFull reconcile (follow-on); the live-client M7 no-fail gate (user dependency). Owner docs: `ida/TRACE - Delta Bunch Grammar.md` §6 + `wire/GrammarCoverageMatrix.md` + `plans/PLAN - Grammar Completion.md` change log 2026-09-20. (Prior entry: 2026-09-19 (later) — **Phase 5 item 1 DONE — Delta-bunch/ActorUpdate grammar (decode side): SNA gate fixed, matrix row flipped.** IDA decompile of `sub_3F2A2A0` (ProcessBunch): the hasInit gate = `bunch+232 bit0`, checked ONLY in the actor-missing branch (non-initial + no actor → log + early-out, content never read; initial + no actor → the spawn path); both paths converge on the pause sync + the content loop (`while(!AtEnd)`: carve sub-reader from bunch+176 → `sub_3F2DA40` reads ONE content block → resolve-or-create → `sub_3F2F820`) — **delta bunches ARE content-block streams** (the raw-property-stream hypothesis is refuted empirically: the fh-grammar property decode of the 626 update groups' merged contents fits 15/521, 0/N per channel). **SNA gate fixed:** the client reads the SNA prelude on EVERY group whose content starts with one — trace-verified (ch117 seq955's SNA entry/postVel fire with Total=5188 = the GT's merged content; re-delivered content on re-established channels) — so `GtContentPath` now attempts the SerializeNewActor prelude for EVERY merged group (harmless trial for groups without one). Result: **merged fails 348 → 143 (−59%)**, garbage blocks 6238 → 4134, PayloadZero 883 → 133, BdbOverflow 199 → 64, fully-clean merged bunches 724 → 929/1072. **ActorPropertyReader reconciled** to the fh-verified client grammar: variable-width bounded handle (`ReadSerializeInt`, sub_14F5520 — the ReadSerializeIntFull doc claim is STALE), termination `handle >= maxHandle` + reader exhaustion, `maxHandleOverride` param (the schema root count excludes children — pawn: ~13 roots vs the client's Max=31); `ActorPropertyReaderTests` wire updated (9/9). **Gates:** P2.1 9874/10169 unchanged; fh oracle 888/904 (98%) — 16 windows regressed by the unconditional SNA trial false-positiving on pure-property-stream content (ch13 ord4: client applies 0/350 + 0/1586 read from bit 0, no SNA entry; the trial consumed 581 bits) — NAMED as the SNA-false-positive family, remaining 143 merged fails all named in `Debugging/output/m7_redecode_scan.txt`; DocTests 9/9; GameServer.Tests 314/5/0. Owner docs: `ida/TRACE - Delta Bunch Grammar.md` (new) + INDEX row + `wire/GrammarCoverageMatrix.md` Delta-bunch row → TRACE-VERIFIED/IDA-DERIVED + `plans/PLAN - Grammar Completion.md` change log 2026-09-19 (later). **Remaining (named):** the 143 merged fails (SNA-false-positive + garbage families); the PropertyValueDecoder ReadSerializeIntFull reconcile (same evidence, follow-on); the live-client M7 no-fail gate (user dependency). (Prior entry: 2026-09-19 — **Grammar Completion plan: Phase 3 residuals RESOLVED — per-property oracle 100% (904/904).** Two fixes, both evidence-backed client-behavior models: (1) `pos-chain` (30 windows, ch8-family multi-run) = the client re-parses the accumulated partial buffer on EVERY fragment arrival (raw trace `=== ApplyContentBlock === pos=0` markers; the FH BPs fire again identically) — the oracle's tail-anchor chain read each restart as a break; fixed by collapsing consecutive identical events within a run before the chain check. (2) `gt-block-missing` (ch126 ord26) = the GT reassembly did not reset the buffer on a SECOND initial fragment (init=2) — the client's final buffer = frag3+frag4 content ONLY (7838 bits, 7 applied blocks, RCP spans sum to exactly 7838); fixed by resetting the open group on a second PartialInit in `GtContentPath.WalkReplay` — the merged walk now matches the client's 7 block starts AND payload totals exactly (failCount=0). P2.1 unchanged 9874/10169 (it always uses the plain walk's blocks). Suite: GameServer.Tests 314/5/0 (3m57s), DocTests 9/9. **PLAN Phase 4 DONE (2026-09-19) — leaf-prop TYPES IDA-derived, name-derived tables retired:** the compile-time FPropertyParamsBase type code at +0x18 per struct, pinned from the PC's 9 SDK-known types (Object=0x52, Delegate=0x1b, Name=0x14, Struct=0x19, Bool=0x0c) and cross-validated on 415 AoC structs by name correlation; 424/424 mapped (PC 9 + AoCCharacter 205 + AoCPlayerState 210; `Debugging/pc_types_ida.json` + `aoccharacter_types_ida.json` + `aocplayerstate_types_ida.json`); folded into `NpcSchema`/`PlayerStateSchema` (114+121 leaf props retyped; object-ref families 0x52/0xe/0x11/0x12 → NetGUID, scalars real widths, structs/arrays/delegates → ByteArray fallback); oracle 904/904 unchanged, suite 314/5/0. Range-node entries also resolved: the 24-byte entries hold tagged `FField*` pointers at +0 (bit0 = tag selecting RPC vs cmd-reader), +16 = deferred flag. Owner docs: `plans/PLAN - Grammar Completion.md` change log 2026-09-19. (Prior entry: 2026-09-18 — **Grammar Completion plan: ch8-family nested-payload prelude RESOLVED.** The client nested-payload reader chain is traced (live IDA, session bfaa07fa) — PreInit `sub_44E4A40` gates on `(*(a2+72)+240)&1` → `sub_44E5420` → the recursive `sub_44E55B0` (slot-51 handle + bit-count reads, `sub_14F3CC0` values, handle == 0 terminator). The GT per-property mirror now ANCHORS the prelude end instead of decoding it (`preludeEnd = PosH − SerializeIntWidth(H, S+1+C)` — a single deterministic computation, not brute-force): oracle 557/904 → **873/904 (96%)**, `mirror-pos-missing` 335→0 (single=0/multi=0), prelude-anchored=374, pos-chain 11→30 — the +19 pos-chain are NON-regressions (advancing past the fixed run-0 reveals pre-existing ch8 multi-run residuals; reported, not tuned). Suite: GameServer.Tests 314/5/0 (was 313/5/0, +1 test, zero regressions), DocTests 9/9, P2.1 unchanged 9874/10169 block-shape. Owner docs: `plans/PLAN - Grammar Completion.md` change log 2026-09-18 + `ida/TRACE - Nested Payload Reader Chain.md`. (Prior entry: 2026-09-12 — **Grammar Completion plan Phase 0 DONE** (`plans/PLAN - Grammar

> **NOTE (2026-09-29):** the section body below the entry chain was rebuilt from the 2026-09-06-era git HEAD after a scripted-edit truncation; the body may lag the entry chain above (the chain is the current state).

> **Possession (CORRECTED 2026-08-28):** the client **fully possesses** in the replay — a complete
> login, NOT a spectator session; PC/Pawn/PS opens are processed and components instantiated
> client-side ✓. Possession is **PC.Pawn property replication**, confirmed from `ClientLogs/AOC.log`
> (frame 575) + capture re-scan (`Debugging/output/pc_pawn_handle_confirm.txt`): a ch3 `ActorReliable`
> bunch (Seq 992) sets the PC's `Pawn` property (**wire handle 90**) to the pawn's `FIntrepidNetworkGUID`
> (`ObjectId 10341538 / ServerId 60 / Randomizer 1860730596`, 129-bit value = 1 export-control bit + bare
> 128-bit GUID). The client's `OnNewPawn` fires and it answers with the C→S `ServerAcknowledgePossession`
> RPC. **The earlier `ClientRestart`/`ClientInitializeCharacter` RPC model is RETIRED** — `ClientRestart`
> is a real UFunction but not on the spawn-possession path (absent from the run-3 RPC capture; the replay
> possesses without it). See `wire/ReplicationGrammar.md` §6.
>
> **2026-08-28 (live run — client launched via launcher in replay mode):** MAJOR — the synthetic
> PC/Pawn/PlayerState spawn pipeline is ACCEPTED by the real client. `ClientLogs/AOC.log` shows the
> client opened ActorChannels 3/4/5 as `AoCPlayerControllerBP_C` / `PlayerPawn_C` / `AoCPlayerStateBP_C`
> with NetGuids `16777216 / 16777218 / 16777220`, exactly matching the server-emitted GUIDs in
> `aoc_spawn_dump.txt`. So SNA + V3 blocks + export/component-subobject emission is wire-correct; the
> M5/M6 spawn-acceptance gate is effectively PASSED for PC/Pawn/PS.
> **Possession mechanism RESOLVED (2026-08-28):** possession = replicate `PC.Pawn` (handle 90) with the
> pawn `FIntrepidNetworkGUID` (129-bit form) on ch3 — see `wire/ReplicationGrammar.md` §6. The old
> `ClientRestart`/`ClientInitializeCharacter` RPC path and the `PossessionBunch` field-command
> (`AOC_SEND_POSSESSION` gate) are RETIRED as the wrong model. Net effect: the spawn-acceptance gate
> (M5/M6) is now fully passed for PC/Pawn/PS in the live run (channels 3/4/5 opened + possessed), and the
> emitter **rewire is DONE (2026-08-29)**: `PossessionEmitter.Build` emits the `PC.Pawn` property change
> (handle 90, 129-bit NetGUID) on ch3 at `PcChSequence + 1`, wired into `PlayerPawnSplicer.Assemble`
> (replacing the retired `PossessionBunch`). Zero captured bytes embedded (only the 17-bit structural
> envelope is a constant). Unit-verified (`PossessionEmitterTests` + spawn-sequence tests green). The
> remaining gate is the **live re-test (F2/M6)**: confirm the real client leaves Spectating + the pawn
> becomes possessed. After that: pivot to the literal 6a goal — spawn ONE NPC (emission spine
> `BroadcastManager`/`ActorRegistry`/`PropertyEmitter` currently dead).
>
> **Root-block fix:** genuine PC-open root = `[1][1] SIP(15)` + payload `000100000010000`
> (flags at payload offsets 3, 10). The old h12/h13/h15/h14 property stream is retired.
> Emitter fixed (`PcV3BlockGenerator.WriteV3Blocks`); client no longer crashes at spawn.
>
> **Transport fixes:** (1) `SIO_UDP_CONNRESET` ioctl stops ICMP-reset spam after client death;
> (2) honest notify history (`session.OutNotifyHistory` shift-register fed by parsed AckedSeq,
> gated post-bootstrap) fixes the ~40 s reliable-window overflow disconnects. Sessions now
> live indefinitely.
>
> **Probe infrastructure:** `PcRpcProbe` env-driven system (`AOC_RPC_HUNT`, `AOC_CIC_SWEEP`,
> `AOC_CIC_HANDLE`, `AOC_CIC_ENVELOPE=dsp|si|sip`, `AOC_CIC_WRAP=root|raw`,
> `AOC_CIC_PACE_MS`) with auto-resume cursor surviving reconnects. All raw-mode coverage VOID.
> Sweep interpretations INVALIDATED by runs 9/10 (stock path unused).
>
> Prior entry: 2026-08-25 (late) actor-open root-payload reader map.
>
> **Milestone/phase tracking** lives in `plans/PLAN - Roadmap.md`.

### 2026-10-20g - E-C round 24: THE BEGIN-PLAY WALL FELL IN THE LIVE SESSION (CATCHUP-1 -> BEGINPLAY-PC -> SETAI(1), the client IN-WORLD: the environment + the pawn render) + THE NAME FIX SHIPPED (ReplaceCharacterName, gated AOC_PATCH_CHAR_NAME default ON) + THE ACTION-BAR LEAD (the pawn channel's unreplayed chSeq 984-986 window)

- THE LIVE PROOF (2026-10-20 23:39 UTC run, AOC_SYNTH_MORPH 1, the v53 instrument
  loaded): the full predicted chain fired in one of OUR sessions for the first
  time - x64dbg trace: V53 CATCHUP-1 (line 1337, world=...A3069520) -> V53
  BEGINPLAY-PC (line 2795, pc=...18FB0040) -> V53 SETAI world=...3E7A0150 val=1
  (line 2822) -> the later GATEC lines read begun=1. AOC.log: "Completed Partial
  Bunch. Channel: 6 ChSequence: 48. NumBits Total: 123841" (= our 127,314-bit
  window: the 3,473-bit exports-only initial + 123,841 content bits), "Channel now
  fully open. ChIndex: 6", SetChannelActor AoCGameStateBP_C (NetGUID
  4608|60|1860730596), then "[Verra_World_Master_C_0] Client Event IntrepidInitialize"
  + "Calling RequestInitializeCharacter" + "Calling InitializeHUDModeForInGame".
  USER-VISIBLE RESULT: the environment around the player was visible and looked
  correct; the player pawn was visible and looked correct. The r23 ch6 GameState
  window fix is CONFIRMED as the begin-play root cause and fix.
- THE TWO REMAINING ISSUES (user report): (1) the player name displayed
  "RandomChar" (the captured data) instead of the configured "MyHero"; (2) the
  action bar was not visible - the class/abilities did not load (zero
  LogAoC_Ability lines in our session vs 100 in the full-replay log; the ability
  system never initialized).
- THE NAME ROOT CAUSE + THE FIX (shipped): the nameplate reads the BaseCharacterInfo
  block's name field in the ch19 region-955 content - the raw-archive FString
  [i32 len incl NUL][len bytes], MEASURED at the block's payload offset +169
  (region bit 1153; the first 169 payload bits are other fields - the dump test
  TmpCharNameAnchorDump pins it). The PC's Name property delta (NameUpdateBunch)
  is NOT what the nameplate shows. MorphBlockSynthesizer.ReplaceCharacterName:
  the same block-walk + SIP-back-decode surgery as ReplaceMorphBlockPayload, one
  level deeper - scans the 0x9DCCA4 block's payload for the exact captured
  [i32 11]["RandomChar ] pattern, replaces it with the new FString, re-encodes
  the block's NumPayloadBits SIP, splices the stream. Fail-safe: ANY anchor
  mismatch returns the content UNCHANGED (patched=false) - never a throw. Wired
  in AppearanceChainEmitter.BuildChain AFTER the morph splice, BEFORE
  ApplyGuidRemaps (the walk anchors on the capture-form guid 0x9DCCA4); gate
  AOC_PATCH_CHAR_NAME DEFAULT ON; the name = SpawnProfile.CharacterName (the
  store-resolved selection - the same source as NameUpdateBunch).
- THE NAME-FIX TESTS (CharacterNamePatchTests, 3, GREEN): the exact patch (the
  anchor decodes as pinned, the name lands at the same head offset, the payload
  tail shifts by the width delta, the downstream walk lands exactly on the new
  region end, the morph block's payload unchanged); the patch-after-morph-splice
  order (the exact BuildChain sequencing); the anchor-mismatch skip. The chain
  test's remap offsets now computed from the field-width delta:
  delta = (len+1-11)*8 bits (a 6-char name moves the later blocks 32 bits
  EARLIER; the 14-char test name 32 bits LATER - the captured-form anchors:
  Owner @690, BaseCharacterInfo @839, CombatInfo @1323, Appearance @2247).
- THE ACTION-BAR ANALYSIS SO FAR: the client's own game flow is ALIVE and asking -
  it sent ServerUpdateAccountCombatSettings, NotifyAntiCheatState,
  ServerRequestStorageData, ServerClientIsReadyToPhaseIn, and a 49x retry loop of
  ServerRequestCurrentSiegeSummary + ServerRequestNodeSummary (unanswered; the
  map/siege UI), plus ServerSetActionbarSlotUseData x4 (the bar machinery exists
  client-side). In-world the CloudServices gRPC channel goes SILENT (no unanswered
  XClient call) - the abilities do NOT come via ICS gRPC. The full-replay log
  shows the ability system logging (LogAoC_Ability: UAoCAbilityComponent
  anim-notify warnings) - the fully-fed client HAS a live AbilityComponent; ours
  has zero. THE LEAD (TmpPostInitInventory): the fixture's ch19 = THE PAWN'S OWN
  channel (PlayerPawn_C, guid 10341538; the fixture's ch4/ch5 are world NPCs, NOT
  pawn/PS), and our ch19 replay covers only the open window (region 955) + the
  chSeq 959-983 tail - the genuine sent 8 MORE bunches past our replay: chSeq
  984..986, 22,309 bits total, arriving at packets 620..7866, including FOUR
  4-16Kb deltas (max 5,150b) + one 1,508b - exactly the size class of a post-init
  pawn state push. NEXT ROUND: extract the ch19 984-986 window (the same
  partial-window extraction pattern as ch6), decode its blocks (the
  ContentBlockReader walk + the FastArray decode), and identify the
  ability/class/ActionBar payload; also re-run the ch3 post-init scan with the
  CORRECT packet bounds (the join window = packets 26..118, not >14312 - the
  first scan's bound was wrong and found 0).
- NOTE (the emitter refactor): the mid-round refactor attempt of
  AppearanceChainEmitter (the AppearanceSubObjects unified table) changed three
  behaviors silently (the archetype/package exports lost the static
  ExportEntry.Asset guid form; "Character Appearance" was registered under the
  captured static guid instead of the per-spawn block.Appearance + RandomHash;
  Ch19StorageExports was removed while the tests still read it) - REVERTED to the
  live-proven form. The consolidation the user wants stays on the TODO: any
  unified sub-object table must model the THREE guid forms explicitly (static
  FromU64, session sid=60+Ch19Randomizer, per-spawn RandomHash) and stay
  gated by the bit-exact tests.

### 2026-10-20h - E-C round 25 (the user's cross-race test): the in-world appearance = the captured bytes BY DESIGN (rung-2); the per-character appearance data ALREADY SITS IN THE STORE - rung-3 = wire CustomizationJson -> AppearanceCustomization -> MorphBlockSynthesizer.Build

- THE USER'S TEST (a different character, a different race): the NAME now displays
  correctly (the round-24 fix CONFIRMED LIVE), but the character rendered like the
  captured one - correct diagnosis: the appearance is hardcoded (the region-955
  content + the rung-2 morph payload = the capture's own data, replayed verbatim;
  the name was the first and only per-session field until now).
- THE DISCOVERY (the store dump, src/Aoc.Server/data/emulator.db): every
  creator-made character carries its FULL semantic appearance - Character.
  CustomizationJson = 41 keys that map FIELD-FOR-FIELD onto the synthesizer's
  AppearanceCustomization model: the ord-6..35 scalars (presetGuid, randomSeed,
  skinColorHue, skinSet, eyeColor/eyeShape/sclera/eyebrows/headHair/facialHair/
  nail color GUIDs as decimal strings, the hair/facial lengths), decalData +
  decalBlendGroups (the ord-36/37 arrays), faceMorphWeightMaps (84 named morphs),
  sectionsValues (the per-body-section FVector scales: none/lowerArms/upperArms/
  clavicle/thigh/calf = THE body proportions), plus race/gender/class and
  bIsHelmet/bIsCapeVisible. The three test characters: myhero (Kaelar M, Fighter,
  skinSet 1, seed 1454), boonthug (Renkai M, Bard, skinSet 1), nerdkiller (Nikua F,
  Rogue, skinSet 2 - THE SKIN SET VARIES BY RACE/GENDER). The creation flow
  (XClient CreateCharacterRequest -> StoredCharacter.CreateInfoRaw -> the store)
  captured it all; the client renders the correct races at character-select from
  the same data, so the race body knowledge is client-side reachable.
- THE RUNG-3 PLAN (the appearance becomes per-character): (1) the json ->
  AppearanceCustomization mapper (the decimal-string GUIDs -> ulong; the morph
  names -> the FaceMorphWeight(name, number, weight) form - the 84-vs-83 name set
  needs the diff check); (2) BuildChain uses the SELECTED character's model for
  MorphBlockSynthesizer.Build instead of DefaultCustomization() (the capture's
  struct bits) - gate AOC_APPEARANCE_FROM_STORE, default OFF until the live test
  (the live-proven rung-2 stays the rollback); (3) THE OPEN QUESTIONS: the
  SharedAppearanceInfoGuid (the ord-4 record; the genuine's 0x5429E4D51CE60000 is
  the capture's - NOT in the json; candidates: race-independent + skinSet as the
  selector, or the race's design-table value - dig the client's resolution
  sub_61D99C0 inputs), and the BaseCharacterInfo head (the undecoded 169 payload
  bits + the 2 body floats after the name - may carry race/class/proportions).
  The SpawnProfile already flows store data into BuildChain (the name), so the
  plumbing exists.
- THE OTHER OPEN THREAD (round 24): the action bar = the fixture ch19 chSeq
  984-986 window (8 bunches, 22,309 bits, four 4-16Kb deltas) we never replay.

### 2026-10-20i - round 26: THE 984-986 EXTERIOR MAPPED (3 distinct post-init pawn deltas + retransmissions; NOT the abilities - no design GUIDs), RUNG-3 STAGED (the store mapper + the gated plumbing, 3 tests) + THE FLAT-NATIVE-ORDER HYPOTHESIS REFUTED (the 0x202 interior = the nested member chain = the next dig), THE PROVENANCE METRIC v1 SHIPPED

- THE 984-986 EXTRACTION (TmpPostInitInventory + TmpCh19PostInitExtract): the fixture's
  ch19 past our chSeq-983 replay = THREE distinct reliable bunches, not eight - the
  inventory's 8 rows are RETRANSMISSIONS of the same seqs (the genuine session's packet
  loss; the server re-sent unacked bunches): seq984 (67b @pkt#620, sent x3), seq985
  (5150b @pkt#773, sent x4), seq986 (1508b @pkt#7866, x1). All are actor-root
  content blocks (ActorRootNoRepLayout); seq984's payload DECODES as h12 NetDormancy
  (a movement/dormancy update, ActorPropertyReader + PlayerPawnSchema). seq985/986's
  interiors match NEITHER the [SerializeInt handle][SIP len] property grammar (Max
  31..34 all garbage) NOR the SIP/SIP changelist form NOR the FA delta form, and a
  full design-GUID scan (the 0x5429E family, all 8 bit alignments) = ZERO HITS ->
  they are NOT ability-design-ID pushes and NOT a customization re-push. The three
  payloads are dumped (src/Debugging/output/ch19_postinit_98{4,5,6}.bin) for the
  interior-grammar dig. THE ACTION-BAR DATA REMAINS UNLOCATED - the remaining
  candidates: the ch3 post-init RPC traffic (the re-scan needs the CORRECT packet
  bounds - the join = packets 26..118; the first scan's >14312 filter was wrong) and
  the client's unanswered ServerRequest* retries pointing at RPC responses.
- RUNG-3 STAGED (the per-character appearance): AppearanceStoreMapper.FromJson maps
  the store's CustomizationJson (the creator's own payload, 41 camelCase keys) onto
  AppearanceCustomization field-for-field - the decimal-string design GUIDs -> ulong,
  gender/race/class -> the SDK enum indices (ECharacterGender Male=0/Female=1;
  ECharacterRace Kaelar=0..Tulnar=8; ECharacterClass None=0..Mage=8 + stages), the
  decal arrays -> DecalData/DecalBlendGroup, the morph map -> FaceMorphWeight(name,
  0, weight) (the json's "_0" suffixes are part of the slider names, not FName
  numbers), the sections -> SectionValue (the EFCharacterCustomizationBodySections
  indices none=0..cCount=29; the ord-42 doubles kept at full precision).
  SharedAppearanceInfoGuid seeds from the captured 0x5429E4D51CE60000 (the per-race
  dig still open). THE PLUMBING: SpawnProfile.AppearanceJson; the sequencer's
  ResolveSelectedCharacter (the ResolveCharacterName refactor) loads it when
  AOC_APPEARANCE_FROM_STORE is armed (DEFAULT OFF); AppearanceChainEmitter.BuildChain
  routes the store model into MorphBlockSynthesizer.Build (parse failures fall back
  to the rung-2 default, never a throw). 3 tests green (AppearanceStoreMapperTests:
  the field mapping, Build-accepts-the-model + the ord-4 guid bit-exact, the
  unknown-enum skip).
- THE FLAT-NATIVE-ORDER HYPOTHESIS REFUTED (TmpNativeStructWalk): the genuine ord-7
  struct slice (26,861b) does NOT begin with the SDK's flat declaration-order member
  serialization - every scalar reads as garbage (PresetGuid=0x34A40000000016BA,
  SkinSet=-1288488276), and the real decal array starts ~773 bits earlier than the
  flat layout predicts (the r24 decal[1]-at-bit-1091 anchor). THE 0x202 INTERIOR =
  THE NESTED MEMBER-CHAIN FORM (the receiver's per-member records) - decoding it
  (the sub_44E6B90 0x202-case walk) = THE RUNG-3 BLOCKER and the next dig. Until it
  lands, arming AOC_APPEARANCE_FROM_STORE would emit the guid-record-only form (the
  rung-2 default remains the safe path).
- THE PROVENANCE METRIC v1 (EmissionProvenance): the generated-vs-captured bit
  counter, the user's explicit directive made measurable. The probe-copy sites tag
  CAPTURED (GameStateChainEmitter per-fragment content; the ch19 region + tail in
  AppearanceChainEmitter; the rung-2 struct bits count as captured); the writer-
  built headers/export sections tag GENERATED; the sequencer prints
  "[Provenance] tagged N bits: GENERATED x% / CAPTURED y%" after the spawn route
  (Reset per session). UNTAGGED EMITTERS = A METRIC BUG, not a free win - new
  emitters must tag their sources. The conversion target = captured trending to 0.

### 2026-10-20j - round 27: THE ACTION-BAR CANDIDATES FOUND (ch3's post-join = 804 bunches / 2.07 Mbit, THREE partial windows immediately post-init at packets 597-606) + THE 0x202-INTERIOR: FIVE FRAMING HYPOTHESES REFUTED (the next step = decompile the struct's OWN Serialize)

- THE ch3 POST-JOIN MAP (TmpPostInitInventory, the corrected bounds - the join ends
  ~packet 118): 804 bunches / 2,068,056 bits on the PC channel after the join, starting
  at pkt#127 (chSeq 997/998) and continuous thereafter (the chSeq wraps 1023->0 at
  pkt#619). IMMEDIATELY POST-INIT (packets 597-606) the genuine sent THREE partial
  windows: chSeq 999-1001 (~13.9Kb), 1002-1006 (~30.4Kb), 1007-1010 (~19.2Kb) - the
  RPC-response/state pushes the client's unanswered ServerUpdateAccountCombatSettings /
  ServerRequestStorageData / the ServerRequest* retries await. THE ACTION-BAR CANDIDATES
  = these windows (extract + decode = the next round, the ch6-window pattern).
- THE 0x202-INTERIOR (the rung-3 blocker): five framing hypotheses REFUTED against the
  genuine 26,861-bit slice - (1) the flat native order with 32-bit floats (every scalar
  garbage; the real decal array ~773b early), (2) the [SIP handle][SIP len] changelist
  form, (3) the [SerializeInt handle][SIP len] property-loop form (Max 32..64 all
  degenerate), (4) the wide presence masks (32..64 bits, only 8 members present, the
  bulk unexplained), (5) the 16-bit presence mask (0x16BA = members {1,3,4,5,7,9,10,12})
  with both float widths - the design GUIDs are VISIBLE as clean 64-bit runs at odd
  offsets (0x9F6C997A550A795F at ~bit 264) but no framing reconstructs the stream. The
  head bytes: BA 16 00 00 00 00 25 2C 41 FB 93 38... - 0x16BA as a mask fits the
  present-member pattern but the values do not follow. THE NEXT STEP (the honest one,
  per the derive-from-IDA rule): decompile FCharacterCustomizationSaveData's OWN
  Serialize function (the struct's registered serializer, reached via the FStructProperty
  vtable - NOT sub_44E6B90, which decompiled to the generic per-property
  receive/compare machinery: the kind switch, the POD memcpy path, the three-double
  FVector compare, the 0x19 map walker).
- The provenance metric + the store mapper/plumbing (round 26) stand; the suite green
  (the round's tmp diagnostics all pass as tests).

### 2026-10-21a - round 28 (THE NEXT-RUN PREP): THE ch3 POST-INIT STORAGE WINDOWS IDENTIFIED + EMITTED - W1=BackpackComponent, W2=EquipmentComponent (THE ACTION-BAR DATA), W3=QuestStorageComponent - the emitter shipped (gated AOC_SEND_PC_POSTINIT default ON, riding after the ch19 tail) + the LauncherFeatures refactor collision fixed

- THE EXTRACTION (PcPostInitWindowTests, GREEN): the three windows = 63,523 bits
  (W1: chSeq 999-1001 = 13,854b; W2: 1002-1006 = 30,427b [the round-27 "~23.4Kb" was
  my arithmetic slip - now corrected everywhere]; W3: 1007-1010 = 19,242b), extracted
  after packet 118 (the join's ch3 bunches SHARE these chSeq numbers - the bound is
  load-bearing), reassembled by plain bit concat, dumped to
  Debugging/output/pc_postinit_window{1,2,3}.bin.
- THE GUID SCAN NAMES THE TARGETS: W1 references the pawn (10341538|60|1860730596) +
  BackpackComponent (10341546); W2 + EquipmentComponent (10341548 - THE EQUIPPED ITEMS =
  the action-bar data); W3 + QuestStorageComponent (10341550). THE PAWN = the ONLY
  session guid needing a remap; the storage component guids resolve through OUR OWN
  ch19 export registrations (AppearanceChainEmitter registers the captured storage
  guids with our pawn as the outer) - they ride VERBATIM.
- THE EMITTER (PcPostInitWindowProbe + PcPostInitWindowEmitter, tests GREEN): the
  three windows verbatim, re-split at the genuine boundaries (12 partial bunches on
  ch3: [513,7616,5725], [521,7616,7616,7616,7058], [545,7616,7616,3465]), the
  captured pawn guid remapped in place (the 128-bit search-and-replace, the ch19
  RemapGuid form). Wired in NativeConnectSequencer AFTER the ch19 appearance tail
  (the Phase D-2 race lesson: the components must exist first; the genuine's own
  timing is post-init, pkts 597-606). Gate AOC_SEND_PC_POSTINIT DEFAULT ON (0 = the
  instant rollback). The provenance metric tags the 63,523 content bits CAPTURED.
- THE LAUNCHERFEATURES COLLISION (the build was broken on arrival): the user's
  in-flight refactor moved the launcher feature enum into the new
  LauncherFeatures.cs (a static class wrapping enum Features) while
  LauncherEmulator.cs still declared the old top-level enum -> CS0101. COMPLETED the
  refactor in the new file's direction: the old enum removed, the emulator's
  dictionary retargeted to LauncherFeatures.Features.
- THE 0x202-INTERIOR (rung-3's blocker): NOT cracked this round (five framings
  already refuted; the honest path = decompiling FCharacterCustomizationSaveData's
  own Serialize via the FStructProperty vtable - its own round). The store gate
  AOC_APPEARANCE_FROM_STORE stays OFF; the live run rides the rung-2 default.
- NEXT RUN: the normal launch (AOC_SYNTH_MORPH 1; AOC_SEND_PC_POSTINIT default ON)
  - watch AOC.log for the ch3 partial-window completions ("Completed Partial Bunch.
  Channel: 3") and the ability system coming alive (LogAoC_Ability lines - zero in
  every prior live run); the [Provenance] line = the baseline captured/generated
  ratio. THE ACTION-BAR PRIZE: the Equipment window (W2) delivering the equipped
  items.

### 2026-10-21b - round 28b (THE LIVE RESULT): THE THREE STORAGE WINDOWS DELIVERED CLEANLY (both sessions; each window's export section resolved its storage component live) + THE pInit BYTE-ALIGNMENT LAW EXTENDED (the genuine's own pInits are non-aligned and client-dropped BY DESIGN - the "Corrupt" lines are benign, genuine-identical noise)

- THE LIVE EVIDENCE (2 sessions in AOC.log, identical): all three windows merged and
  completed on ch3 with our exact conts+final totals (13,341 / 29,906 / 18,697 bits),
  and right after each completion the client processed the content's export section -
  "InternalLoadObject loaded ItemStorageComponent ... .BackpackComponent / .
  EquipmentComponent / .QuestStorageComponent as <ObjectId: 10341546/48/50>" - THE
  WINDOWS' CONTENT LANDED. The client stayed in-world (no disconnect; the
  corrupted-packet flags did not kill the session).
- THE pInit BYTE-ALIGNMENT LAW (the r23 ch19-open law, now measured on the genuine):
  "Corrupt partial bunch. Initial partial bunches are expected to be byte-aligned.
  BitsLeft = 513/521/545" x3 per session - the client DROPS every non-aligned pInit
  fragment. THE GENUINE'S OWN pInits ARE NON-ALIGNED (513 % 8 = 1, 521 % 8 = 1,
  545 % 8 = 1) - the genuine's client drops them the same way: the pInit = the
  window-establishing marker whose content is sacrificial; THE WINDOW CONTENT = THE
  CONTS + FINAL EXACTLY. Our replay reproduces the genuine's behavior bit-for-bit
  (our pInit content = the genuine's [0..513) dropped; the merged stream = the
  genuine's [513..) = what the genuine's client processed). DO NOT "fix" the pInits
  by padding: accepted pInits would merge their 520 bits into the stream, shifting
  the content by +7 mid-records -> desync. The "Corrupt"/"Bunch.IsError()"/"Received
  corrupted packet data" lines = benign, genuine-identical noise.
- THE OPEN QUESTION (no visible downstream effect yet): zero LogAoC_Ability lines,
  zero LogAoC_Inventory processing lines, the siege/node retries continue (that data
  is NOT in these windows - separate unanswered RPCs), ServerSetActionbarSlotUseData
  x4 per session (same as before). THE REMAINING CANDIDATES for the action bar:
  (a) chSeq 1011-1023 = 13 PLAIN reliable bunches at packets 606-618 (3,064-6,380b
  each, ~54Kb more immediate post-init content - NOT yet replayed); (b) the next
  partial windows (chSeq 0-8 at packets 619-627); (c) the action bar may need the
  class/ability DEFINITIONS (a different push) rather than the storage payloads.
- THE TARGETSTORAGE WARNING (x1 per session, 18:47:20.479) = the PRE-EXISTING ch19-
  tail chSeq-971 payload issue (the 10341556 ResourceStorageComponent guid loading
  NULL - the r51-era gap, NOT our windows).

### 2026-10-21c - round 28c (THE CONTINUATION SHIPPED): the FULL post-init conversation now rides the replay - 35 bunches (the 3 storage windows + 17 plains + 2 wrapped-seq windows, 168,668 captured bits), all tests green

- THE EXTRACTION (PcPostInitWindowTests.Carve_The_Plain_PostInit_Bunches): the genuine's
  post-init ch3 conversation continues past the three storage windows with 17 PLAIN
  reliable bunches (chSeq 1011-1023 at pkts 606-618, then the WRAPPED seq 0/1/2 at
  pkts 619-620 and seq 6 at pkt#625) + TWO more partial windows (wrapped chSeq 3-5 =
  19,013b at pkts 623-625; chSeq 7-9 = 17,597b at pkts 626-628). THE GUID SCAN: the
  plains carry NO capture-family guids except seq 1012 = ResourceStorageComponent
  (10341556 - the very guid that loads NULL live, the r51-era gap; it rides VERBATIM
  like the windows' storage guids); the wrapped windows are GUID-FREE. NO remaps
  needed for the continuation.
- THE pInit CONTRAST: the wrapped windows' pInit fragments are BYTE-ALIGNED (7616
  % 8 = 0) - unlike the three storage windows' sacrificial 513/521/545-bit pInits,
  these MERGE FULLY into the window content (the client keeps every bit).
- THE EMITTER EXTENSION (PcPostInitWindowProbe regenerated + PcPostInitWindowEmitter):
  the full conversation in the genuine's send order - [W1 3 frags][W2 5][W3 4][17
  plains][wrapped1 3][wrapped2 3] = 35 bunches, one chSeq each from the session's
  ch3 counter. A new BuildPlainFragment (a plain reliable bunch, non-partial). The
  provenance accounting: 168,668 captured bits + the headers generated. Tests green:
  the 35 headers parse back (the windows' pInit/pFinal patterns, the plains' sizes in
  order, sequential chSeqs) and every fragment stream re-concatenates BIT-EXACT (the
  plains byte-for-byte = the probe; the wrapped windows byte-for-byte).
- NEXT RUN: the same launch (AOC_SEND_PC_POSTINIT default on) - the host line should
  read "35 bunches"; watch AOC.log for the plains' processing (plain reliable bunches =
  no partial-merge lines; the content processes inline) and whether the action bar /
  the class data appears. THE B4 GAP (10341556 loading NULL) now matters directly:
  the seq-1012 ResourceStorage payload references it - the registration fix (why the
  ch19 fragA's ResourceStorageComponent export doesn't resolve live) = a candidate
  quick dig.

### 2026-10-21d - round 29 (THE ACTION BAR POPULATED + THE PAWN DELTAS SHIPPED): one spell appeared on the bar for the first time (all 5 windows + 17 plains delivered); the spell press blocks CLIENT-LOCALLY (no activation RPC) - the ch19-984/985/986 pawn deltas shipped as the granted-ability-state candidate (gated AOC_SEND_PAWN_POSTINIT default ON)

- THE LIVE RESULT (2026-10-21 21:47 run): ALL FIVE windows + the 17 plains delivered -
  the completions at our exact totals (13,341/29,906/18,697 + the wrapped 19,013 and
  17,597 - the wrapped pInits byte-aligned, merged fully as predicted; only the 3
  sacrificial pInits flagged Corrupt). **THE ACTION BAR POPULATED - one spell visible
  for the first time** (the equipment/class data path works). The client phased in
  (ServerClientIsReadyToPhaseIn sent at +28s).
- THE ACTIVATION GAP: the user hovered and clicked the spell - ServerSetHoverTargetGuid
  x4 + ServerSetActiveTarget x2 (on the PAWN channel, new RPCs) - but **NO ability-
  activation RPC was ever sent**: the client's local ability gate blocked the press.
  On a full-replay run the activation DOES trigger client-side - so the missing piece =
  the ability's activation-ready RUNTIME state (the granted-ability data), not the
  bar population.
- THE PRIME SUSPECT + THE SHIP: the genuine's pawn channel (ch19 in the fixture) sends
  exactly three PLAIN deltas after our 959-983 tail - chSeq 984 (67b = the h12
  NetDormancy movement update), 985 (5,150b, @pkt#773 - the granted-ability state
  candidate; its interior matches no known grammar and carries no capture-family
  guids), 986 (1,508b, @pkt#7866). SHIPPED VERBATIM: PawnPostInitDeltaProbe +
  PawnPostInitDeltaEmitter (3 plain reliable bunches on ch19, no remaps), wired after
  the ch3 post-init windows, gate AOC_SEND_PAWN_POSTINIT DEFAULT ON (0 = rollback).
  Tests green (the probe = the fixture extraction byte-for-byte; the 3 headers parse
  back; the bit-exact round trip).
- THE REMAINING KNOWNS: the TargetStorage warning x1 = the pre-existing ch19-tail B4
  (10341556 NULL) gap - the dig stays named; the siege/node retries continue (that
  data = separate unanswered RPCs); LogAoC_Ability still 0 lines (the bar populated
  without the ability-component logging).

### 2026-10-21e - round 29b (THE COLLISION FOUND + FIXED): the pawn deltas' chSeq collided with the appearance tail's PRE-ALLOCATED range (NextReliableChSeq never advanced past it) - the client merged a mangled 78,235-bit window; the fix = continue from the tail's LAST chSeq

- THE 23:11 RUN ANALYSIS: the 5 ch3 windows + 17 plains delivered again (the same
  exact totals), but the ch19 traffic went WRONG: the client received an 11-fragment
  "window" at chSeq 878-889 totaling 78,235 bits (an exports-only pInit + 10 x 7616
  conts + a 2,075 final) - NOT our 3 deltas (6,725 bits). The spell press still
  blocked client-locally (the same SetHover/SetActiveTarget, no activation RPC).
- THE ROOT CAUSE: the appearance tail's chSeqs are a PRE-ALLOCATED contiguous range
  (acSeq + open.Count + idx, assigned at BuildChain time) that NEVER ADVANCES the
  session's ch19 counter - NextReliableChSeq(19) for the deltas returned a value
  INSIDE the tail's range, so the delta bunches interleaved with the tail's in-flight
  paced sends and the client's partial machinery merged the mixture into the mangled
  78,235-bit window. THE FIX (NativeConnectSequencer): the deltas' base chSeq =
  the tail's LAST chSeq + 1 (mod 0x3FF); the counter fallback only when no tail
  exists. THE LATENT NOTE: ANY future ch19 send after the tail has the same hazard -
  the tail's pre-allocation must be the pattern to follow (or the counter must be
  advanced by the tail's length at allocation).
- The library builds; the affected tests green (8/8). THE HOST MUST BE RESTARTED for
  the next run (the standing host holds the old DLL - the r44 law).

### 2026-10-21f - round 29c: THE ABILITY GATE PASSED LIVE - ServerTriggerAbility SENT (the ch19-985 granted-ability delta + the collision fix both proven); the activation now blocked SERVER-SIDE (no execution emulation); the inbound console logger extended to ALL reliable bunches

- THE 23:28 RUN (the host restarted, the deltas at chSeq 266-268 = clean past the
  tail's 265): the ch19 traffic clean (the tail's 972 bundle completed at 78,235b
  as it should - the previous run's "mangled" read was actually the tail's own
  window completing; the collision damage was the deltas being dropped), and at
  23:28:59 **AoCAbilityComponent ...PlayerPawn_C_2147478620.AbilityComponent::
  ServerTriggerAbility [54.6 bytes] WAS SENT** - the client's ability component
  exists, is activatable, and its gate passes. THE ENTIRE CLIENT-SIDE ARC IS CLOSED:
  the bar populates (the ch3 storage/equipment push) AND the activation attempt
  reaches the wire (the ch19-985 granted-ability delta). THE USER'S REPLAY
  OBSERVATION EXPLAINED: the replay carries the genuine's own cast data in its
  stream - the "trigger" there = the genuine's execution bytes, not the press.
- THE REMAINING BLOCK = SERVER-SIDE: our host received ServerTriggerAbility and did
  nothing (no execution emulation). THE NEXT ROUND = the genuine's execution
  response hunt: the ch3 stream past pkt#628 (the RPC pipe), the ch19 state deltas,
  and the client-side IDA of the ServerTriggerAbility handler (what response form
  the client expects). The late-channel scan found NO ability/effect/projectile
  actors (the post-init opens = braziers/gatherables only) -> the execution rides
  EXISTING channels, not new actors.
- THE INBOUND LOGGER (the user's "would received stuff be displayed" - it wasn't for
  ch!=3): the console line now covers EVERY reliable C→S bunch (was ch3-only; the
  decisive inbound RPCs - ServerTriggerAbility/ServerSetHoverTargetGuid/
  ServerSetActiveTarget - ride the PAWN's channel). The ch3 RPC-name decode stays;
  the unreliable movement flood stays filtered. AOC_RPC_HUNT unchanged (the raw
  file dump).

### 2026-10-21g - round 29d: THE 23:43 RUN ANALYSIS (no trigger sent - the interaction sequence, not the session state) + THE AoCAbilityComponent VOCABULARY DECODED (the IDA function-link table): OnRep_RecordsToLoad CONFIRMS the granted-ability property, TriggerAbility = the 149K-char execution engine, the server-response RPCs named

- THE 23:43 RUN: the deltas delivered (the tail's windows completed; the plains/plain
  deltas need no completion lines), the client hovered/targeted (SetHoverTargetGuid x6,
  SetActiveTarget [21.9B]=set + [3.9B]=CLEAR) but NEVER SENT ServerTriggerAbility.
  The contrast with the 23:28 success: there the press came 6s after a target was SET;
  this run the target was CLEARED before the later interactions. THE LIKELY CAUSE =
  the interaction sequence (the press without a valid target held, or no press on the
  icon). The inbound logger works - but non-ch3 bunches print WITHOUT the RPC NAME
  (ch/seq/bits/hex only), so "ServerTriggerAbility" never literally appears even when
  it arrives.
- THE VOCABULARY (the FClassFunctionLinkInfo table at 0xb682c60, the names resolved):
  UseAbilityFromActionbar (the bar-press entry), TriggerAbility (0x5cec60 = A 149K-CHAR
  DECOMPILE - the whole execution engine; its own dedicated dig), ServerTriggerAbility,
  ServerEndAbility, ServerNotifyHeldAbilityCancelled, ServerNotifyLocationTargeted,
  ServerNotifyLocationUpdated, ServerRequestBranchVerification,
  RequestHitVerification_Server, ProxyMulticastHitConfirmation (a NetMulticast!),
  ShowServerHitVerification_Client (a Client RPC!), OnRep_RecordsToLoad (**the
  component has a REPLICATED RecordsToLoad array = the granted-ability records -
  property-level confirmation that the ch19-985 delta carried them**),
  ReleaseAllActiveAbilities, TriggerHit/TriggerHitOnActors/TriggerHitWithTargetingRecord,
  SetRootMotionEnabled, SetupMontageBindings, TryGetAnyAbilityTargetLocation.
- THE EXECUTION-RESPONSE MODEL (now named): the client presses ->
  UseAbilityFromActionbar -> TriggerAbility (the local engine) + ServerTriggerAbility
  (the server leg) -> THE SERVER must respond with: the ability-state property deltas
  (the cooldowns/GCD on the pawn channel), ProxyMulticastHitConfirmation /
  ShowServerHitVerification_Client (the hit-confirmation RPCs), and the ability's
  effects. THE NEXT ROUND = the TriggerAbility decode (the live x64dbg trace of the
  press flow beats the 149K static read) + the genuine's response hunt.

### 2026-10-21h - round 29e (THE BREAKTHROUGH CAPTURE): THE HEAL PRESS ARRIVED AT OUR SERVER - ch4 seq=513, 437 bits = EXACTLY the 54.6-byte ServerTriggerAbility; the sprint/dodge triggers = the 469-bit family; THE ACTIVATION IS NOT BLOCKED - THE SERVER JUST DOES NOT RESPOND. The component's 4 replicated properties named (the response model)

- THE CONSOLE CAPTURE (the user's paste): ch=4 seq=513 bits=437 (= 54.6 bytes = THE
  HEAL'S ServerTriggerAbility - the same size as the 23:28 client log line) with
  hex=1800000400000000F0000000BC730FF11D11F00E8278568C1B8D610000160000000400000000
  0080FF0100000000000000C0FFFFFF7F18; the 469-bit family (seq 514-520, 521-527) with
  the incrementing odd counters (1,3,5,7,9,B,D,F...) = THE SPRINT/DODGE ABILITY
  TRIGGERS (the same RPC, different params); the 250-bit companions = the movement
  data. ALL ARRIVING. (This run's AOC.log lost its verbose client logging - 0 Sent RPC
  lines, a launch difference - the server console is now the ground truth for the
  inbound side.)
- THE SCHEMA (the SDK, UAoCAbilityComponent): FOUR replicated (CPF_Net) properties -
  KnownAbilities (TArray<int64> @0x620, RepNotify), Cooldowns (FCooldownInstArray
  @0x630), ReplicatedActiveAbilities (FReplicatedAbilityArray @0x790, Transient),
  ReplicatedRecordsToLoad (TArray<FDesignDataObjectId> @0x8F0, RepNotify = what
  ch19-985 delivered).
- THE RESPONSE MODEL (named): on ServerTriggerAbility the genuine server writes the
  property deltas on the pawn channel - the ability enters ReplicatedActiveAbilities
  + Cooldowns (the GCD) -> the client's OnReps fire -> the cast animation / the GCD
  sweep; then the effect (the heal = the stats write) + the hit-confirmation RPCs
  (ProxyMulticastHitConfirmation / ShowServerHitVerification_Client) for combat
  abilities.
- NEXT ROUND (the execution-response builder): (1) decode the trigger's params (the
  hex above = the ability handle; the heal vs sprint distinction), (2) the sub-object
  property handle space for the AbilityComponent on the pawn channel (the r46
  field-space form), (3) the Cooldowns/ReplicatedActiveAbilities array serializers,
  (4) the reply emitter (gated) - THE FIRST VISIBLE WIN = the GCD sweep + the cast
  animation on the heal press.

### 2026-10-21i - round 29f (THE TRIGGER DECODED + THE DETECTOR SHIPPED + THE RESPONSE FORMS PINNED): ServerTriggerAbility's full signature from the SDK; the heal guid = 0x0EF0111DF10F73BC, sprint/dodge = 0x2EF0121DF10F73BC; the console detector names the triggers live; the response = FastArray deltas (our item-5 writer covers the form!)

- THE SIGNATURE (SDK GameSystemsPlugin_functions.cpp:19902): ServerTriggerAbility(
  int64 AbilityGuid, int32 ClientInstanceId, int32 AnimationIndex, FVector2D InputVector,
  bool bPvPForceFlag, TArray<UPrimitiveComponent*> Targets, TArray<FVector>
  TargetLocations, FItemAbilityData ItemData). THE CAPTURE DECODE: the heal =
  0x0EF0111DF10F73BC (bytes BC 73 0F F1 1D 11 F0 0E @content+12), sprint/dodge =
  0x2EF0121DF10F73BC; the family low word BC730FF1 = the equipped weapon's ability
  family; the odd counters 3,5,7..F = the ClientInstanceId field.
- THE DETECTOR (GameServer.cs, shipped): every reliable bunch is scanned for the
  family signature; a hit prints "[GameServer] << ** ServerTriggerAbility ch=N seq=M
  abilityGuid=0x... clientInstanceId=K (the HEAL / sprint/dodge)" - the triggers are
  now NAMED in the console live.
- THE RESPONSE FORMS (the SDK structs): Cooldowns = FCooldownInstArray (a
  FastArraySerializer! Items = FCooldownInst {AbilityGuid i64, bCooldownTriggered,
  InitialCooldown f32, CooldownSynchronizedStartTime/EndTime (doubles), Charges, ...});
  ReplicatedActiveAbilities = FReplicatedAbilityArray (a FastArraySerializer,
  FReplicatedAbilityInfo items). BOTH = THE FASTARRAY-DELTA WIRE FORM our item-5
  work already decoded + shipped a bit-exact writer for.
- THE RESPONSE MODEL: on trigger, reply with a sub-object property-delta bunch on the
  pawn channel writing the Cooldowns FastArray delta (a new FCooldownInst: the
  triggered ability's guid + the cooldown window) + the ReplicatedActiveAbilities
  entry -> the client's OnReps -> the cast animation + the GCD sweep. THE REMAINING
  DIG = the ability component's property-handle space (the ords for
  Cooldowns/ActiveAbilities in the component's flattened cmd tree - the ch19-985
  interior IS the component's property-write stream: 5,132 bits of its writes =
  the handle template) + the sub-object block wiring on our pawn channel.
- NOTE: a whole-fixture scan (byte-aligned) found ZERO BC730FF1 hits - the genuine's
  captured player never triggered an ability in the window (or the responses reference
  instances, not guids) - the response must be DERIVED (the 985-interior handle dig +
  the FastArray writer), not replayed.

### 2026-10-21j - round 29g (THE 985 FORM PINNED): the ch19-985 payload = ONE record - [SerializeInt(Max=128) handle=108][SIP 5109][a 5,109-bit array value] consuming the payload EXACTLY; the handle-space Max=128 (the r26 walk failed on 31-64); the handle hypothesis: 108 = ReplicatedRecordsToLoad (the last of the component's 4 arrays by offset), the siblings at 105-107

- THE WIDE-MAX WALK (Tmp985InteriorWalk): the 985's ActorRootNoRepLayout payload (5,132b)
  = ONE property record: handle 108, value 5,109 bits, the walk consuming 5,150 of
  5,150 EXACTLY (the [handle][SIP len][len bits] form, the handle read with
  ReadSerializeInt(Max=128), 7 bits; the SIP = 16 bits; the value at payload bit 41).
  The Max=128 = the pawn's field-space width for the handle field (the r26 walk's
  Max 31-64 was the failure - the same wide-space lesson as the PC's 1032).
- THE HANDLE HYPOTHESIS: the SDK's component property order (KnownAbilities 0x620,
  Cooldowns 0x630, ReplicatedActiveAbilities 0x790, ReplicatedRecordsToLoad 0x8F0) -
  IF the four = consecutive handles, RecordsToLoad (the last) = 108 =>
  KnownAbilities=105, Cooldowns=106, ReplicatedActiveAbilities=107. THE REPLY would
  write handles 106/107.
- THE VALUE (5,109 bits @payload+41) = the array's serialized value - the head bits
  parse as NEITHER the plain [u32 count][items] form NOR the stat-FastArrayDelta
  header NOR a SIP chain; the heal/sprint trigger guids are NOT in it. THE DEDICATED
  DIG = the IDA reader for the struct-array value (the FDesignDataObjectId /
  FCooldownInst element forms - the FCooldownInst layout is known from the SDK:
  {i64 AbilityGuid, bool bCooldownTriggered, f32 InitialCooldown, double SyncStart/
  EndTime, i32 Charges, ...}).
- THE REPLY EMITTER'S REMAINING PIECES: (1) the value form for a FastArray delta of
  FCooldownInst (the element serialization), (2) the handle confirmation (105-107),
  (3) the emitter: on the detector's trigger, reply with a delta bunch on the pawn
  channel [block hdr][SerializeInt(128) 106][SIP len][the cooldown delta] + the
  ActiveAbilities entry - the live test = the GCD sweep + the cast animation.

### 2026-10-21k - round 30 (THE READER SELF-IDENTIFIED + THE LOG LEVER): sub_44E55B0 = ReceiveProperties_BackwardsCompatible_r (the client's own log strings) - the handles are NetFieldExportHandle indices into the class's NetFieldExports table; the r29g SerInt(128) reading was the degenerate single-chunk case (handles = the packed/SIP form); and the client CARRIES compiled-in per-record logging (LogRep + the Net.LogSkippedRepNotifies CVar) that NAMES every property - the 85/107/108 identity + the 984/985/986 replay fate are one instrumented run away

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

### 2026-10-22a - round 31 (THE LOGREP RUN ANALYSIS): the 984/985/986 replays parse CLEAN (zero ReceiveProperties errors at full verbosity); the pawn's COMPONENT FRAME ORDER live-logged (Alignment 2 / [RepHeldItem-owner] / AoCAbility 4 / AoCStats 11 / OwnerInfo 31); THE 985 REINTERPRETED = ClientReceiveStoragePayload(TargetStorage, NewStorageData) PARAMS -> the three deltas are RPC-CALL RECORDS and handles 85/107/108 = FUNCTION EXPORTS; the heal block = CLIENT-LOCAL (the grant state - we never write it); the 0x0EF0 family relabeled Quick Wit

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

### 2026-10-22b - round 32 (THE SMOKING GUN CAUGHT LIVE + THE SPELL MYSTERY SOLVED): the client's own log proves the 985's storage payload DROPS on a NULL TargetStorage (guid 10341556 "Serialized Object NULL" -> "TargetStorage does not exist" in APlayerCharacter::ClientReceiveStoragePayload_Implementation); THE REAL BAR SPELL = Quick Wit (a BARD ability - the r29e "heal" and the round-31 "Quick Wit" guid labels were BOTH WRONG: 0x0EF0 = SPRINT, 0x2EF0 = dodge, 0x10E36381 = the ability END calls); Quick Wit is blocked CLIENT-LOCAL by the missing resource system (Stat_Stamina also absent on our pawn) - free abilities send, resource-cost abilities do not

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

### 2026-10-22c - round 33 (THE PLAYER CONFIGURATION DERIVED FROM THE REPLAY - SHIPPED): the user's two-question round - (1) the dbc dump tool = YES but secondary (the record guids are not stored plain; the reader lives in the client); (2) THE FULLY-CONFIGURED PLAYER = IN THE REPLAY DATA, CONFIRMED - the ch3 config pair (964 the quest state, 996 THE DESIGN-DATA MAP + THE PURCHASED SKILL RANKS) + the ch4/ch5 STAT SETS (955: 9 StatInt32 + 1 StatFloatArray + 22 EffectInst each) now ride the post-init route, gated AOC_SEND_PLAYER_CONFIG default ON; suite 466/5/0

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

### 2026-10-23a - round 34 (THE REGRESSION TRIAGED + ROLLED BACK): the 2026-10-23 run failed back to character select - the client's own log named the killer: "UActorChannel::ReceivedBunch: ReadContentBlockPayload FAILED... Closing connection" on CHANNEL 3 (the PC, seq 439, 373.1 bytes = THE ch3-964 CONFIG BUNCH); THE ROOT CAUSE = the four config bunches are PARTIAL-WINDOW FINALS, not plain reliable bunches - the emitter sent window closers standalone and the reader desynced; gate AOC_SEND_PLAYER_CONFIG DEFAULT OFF (the r32 behavior restored); the full window map banked for the rebuild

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

### 2026-10-23a - side-chat (THE r33 REGRESSION ROLLED BACK + THE LAST-SELECTED-CHARACTER FEATURE): the client bounced to character select before the gameworld - ROOT CAUSE: the five round-33 config bunches are PARTIAL-FINAL window fragments (PartialCont, all five framing-verified) sent as PLAIN bunches -> the client's "InternalLoadObject failed with archive error parsing NetGUID" (00:45:09 frame 676) -> the disconnect; AOC_SEND_PLAYER_CONFIG now DEFAULT OFF (the emitters stay dormant - re-enable only behind the proper pInit..pFinal window framing, the PcPostInitWindowEmitter model); AND the character-select preselect feature: the GameClientInterestEvent carries ONLY StartInterestBitmask (no character id - 43B = the bitmask field), the real selection = the PlayRequest.CharacterId in the 3-phase Play flow -> the selection persists in the SELECTIONS TABLE (the store already wrote it: BuildPlayReplyFinal -> AddSelection(characterId, token) at Play phase 3; the GameServer already reads GetLatestSelection for the spawn) and BuildGetCharacters orders the last-selected character FIRST via GetLatestSelection (the select screen preselects the first roster entry; the in-memory _currentPlayCharacterId covers the storeless mode); NO JSON sidecar (the first cut used a last_selected.json sidecar - removed as the testing-leftover pattern per the user); survives restarts via the store; XClientEmulatorTests 22/22 (the new PlayFlow_PersistsLastSelected_And_RosterPreselectsIt green, store-based with the restart check); NOTE: the pre-existing LauncherEmulatorTests.BuildConnectionInfosReply failure = the round-24 watermark -ExecCmds injection baked into the launcher args, unrelated

### 2026-10-23b - round 34b (THE CONFIG WINDOWS REBUILT + RE-ARMED): the two ch3 windows now replay COMPLETE - nine partial fragments with the fixture's true header flags (the pInits' export sections verbatim, the 7616-bit conts, the finals), window B's four genuine-pawn-guid references remapped to the session pawn (the PcPostInitWindowEmitter.RemapPawnGuid form); the ch4/ch5 stat sets RETIRED from the post-init route (spawn-window data - the open-content program); gate AOC_SEND_PLAYER_CONFIG back DEFAULT ON; suite 468/5/0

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

### 2026-10-23c - round 35 (THE WINDOW FORM PROVEN LIVE + THE END-FAMILY LABELED): the 2026-10-23 04:00 run delivered the nine config windows cleanly (chSeq 876-884, ZERO ReceiveProperties errors - the r33 fatal is fully fixed); Quick Wit still does not trigger (the two known blockers stand: Stat_Stamina still unregistered frame 346, TargetStorage still NULL frame 356); the sprint END triggers now labeled (the 0x??E36381F10F73BC family = ServerEndAbility - the user's catch)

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

### 2026-10-23d - round 36 (THE STAT WRITE SHIPPED - the first synthesized property write): the genuine's pawn stat-array delta carved from the ch4-955 open-window final via our own FastArrayDeltaReader (THE REAL VALUES: 56.37/140.75/1.05/1.0/-1.0 across 9 stats) and re-emitted as the full BackwardsCompatible_r record - [the 986's 18-bit block header][packed handle][packed len][the 1280b delta] as a plain reliable ch4 bunch; the handle CLI-tunable (AOC_STAT_HANDLE, default 59) because the frame arithmetic has one unpinned component; ALSO the round-35 follow-ups: the sprint-END label = python-verified CORRECT but the user's run showed the OLD label -> THE STALE-HOST LAW STRUCK (restart the host!); the ExecCmds DID ride the client command line but produced 0 skip lines (the in-game console = the fallback)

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

### 2026-10-23d - round 36 (THE STAT WRITE SHIPPED - the first synthesized property write): the genuine's pawn stat-array delta carved from the ch4-955 open-window final via our own FastArrayDeltaReader (THE REAL VALUES: 56.37/140.75/1.05/1.0/-1.0 across 9 stats) and re-emitted as the full BackwardsCompatible_r record - [the 986's 18-bit block header][packed handle][packed len][the 1280b delta] as a plain reliable ch4 bunch; the handle CLI-tunable (AOC_STAT_HANDLE, default 59) because the frame arithmetic has one unpinned component; ALSO the round-35 follow-ups: the sprint-END label = python-verified CORRECT but the user's run showed the OLD label -> THE STALE-HOST LAW STRUCK (restart the host!); the ExecCmds DID ride the client command line but produced 0 skip lines (the in-game console = the fallback)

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

### 2026-10-23e - round 36b (THE STAT-WRITE FATAL TRIAGED + THE CALIBRATION MINED + ROLLED BACK): the 2026-10-23 16:57 run - the stat-write bunch (ch4 seq 306, 165.2B) died with "ReceivedRPC: ReceivePropertiesForRPC - Mismatch read. Function: ClientRecieveLocationAndRotationCorrection" -> "ReceivedBunch: Invalid replicated field 0" -> disconnect; TWO LAWS MINED: (1) the 986's 18-bit header = THE RPC-CALL BLOCK TYPE (the record CALLED a function, it did not write a property); (2) handle 59 = ClientRecieveLocationAndRotationCorrection - the 0-1xx export range = THE FUNCTION TABLE; AOC_SEND_STAT_ARRAY DEFAULT OFF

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

### 2026-10-23e - round 37 (THE LOOKUP TABLES - THE USER'S DIRECTIVE IMPLEMENTED): the new Archetypes and Races tables keyed by the WIRE ids; the Characters table slimmed (ClassName/RaceName/GenderName/GenderId dropped, the gender = the IsFemale bit); the archetype/race references = many-to-one into the lookups; the client-facing proto values UNCHANGED; suites Store 6/0 + Services 36/0 + GameServer 471/5/0

- THE SCHEMA: Archetypes {ArchetypeId INTEGER PK = the WIRE id (ArchetypeBase 17747 +
  the class enum), Name} and Races {RaceId INTEGER PK = the WIRE id (the create-info's
  field 4 varint, 2 = the default), Name}. The Characters: ArchetypeId/RaceId = the
  many-to-one references into the lookups; ClassName/RaceName/GenderName/GenderId
  REMOVED; the gender = IsFemale (the bool; the game = male/female only; the wire
  encoding 1 = male, 2 = female).
- THE MIGRATION (CharacterStore.Initialize, the idempotent raw SQL): the legacy
  databases seed the lookups from their own rows (INSERT SELECT DISTINCT
  ArchetypeId/ClassName + RaceId/RaceName) BEFORE dropping the name columns; IsFemale
  = filled from GenderName (the GenderId column was never written - the name was the
  truth); the retired columns dropped (the SQLite 3.35+ DROP COLUMN; the bundled
  provider qualifies); fresh databases = empty lookups (the creation flow upserts).
- THE FLOW: the create = ExtractCreateInfo returns (className, raceName) for the
  UpsertArchetype/UpsertRace calls (the names live on the lookup rows), stamps the
  wire ids + IsFemale on the character; BuildCharacterProto = UNCHANGED wire values
  (the archetype 17747+N, the race field-4 id, the gender 1/2 from the IsFemale bit).
  The JSON sidecar = the is_female bool (the names gone).
- THE GOTCHAS: (1) the SQLite EF provider cannot translate the ulong comparisons -
  the lookups' queries are simple key reads (translatable); (2) the legacy Characters
  rows' GenderId was ALWAYS 0 (never written) - the migration reads GenderName;
  (3) the Character.cs had a pre-existing duplicated ids block (the earlier edit-era
  artifact) - deduped.
- THE SUITES: Store 6/0, Services 36/0, GameServer 471/5/0 (the StoreTests' Sample =
  the new shape; the class-name assert -> the IsFemale assert).
- NEXT: the same program as r36 (the live validation of the select-screen preselect +
  the Quick Wit arc: the stat writes, the ResourceStorage bind, the reply emitter).

### 2026-10-23f - round 36c (THE LABEL BUG FIXED FOR REAL + THE ANCHOR CLASSES PINNED): the sprint-END label bug was MINE - the C# compared the MASKED guid against a FULL 16-digit literal (always false; the earlier "stale host" theory was WRONG - apologies to the user's rebuild); the logic extracted to GameServer.DescribeAbility + pinned by AbilityLabelTests (6/6); THE ANCHORS: handle 59 = ABaseCharacter.ClientRecieveLocationAndRotationCorrection, 108 = UItemStorageComponent.ClientReceiveStoragePayload (the SDK) -> the pawn's export table interleaves the class chain's + the components' RPCs in declaration order -> the IDA func-link tables (the real order, unlike the alphabetized SDK) can enumerate it; the ch114 property-delta templates banked (the seq-0 bunches)

- THE LABEL FIX (r36c): the mask literal 0x00E36381F10F73BC (16 digits) vs the masked
  guid (10 digits max) = never equal. THE FIX: compare against the masked pattern
  0x81F10F73BC; the logic = GameServer.DescribeAbility + the 6-case theory test
  (3 observed ENDs + SPRINT + dodge + an outsider). Build green. THE HONEST CORRECTION:
  the r36 "stale host" diagnosis was wrong - the user DID rebuild; the mask was the bug.
- THE CH114 TEMPLATES (TmpCh114HeaderHunt): the genuine's ordinary NPC property deltas =
  the ch114 SEQ-0 NON-RELIABLE bunches (@pkt#776-778: 2793/7616/3838 bits, heads
  00110000.../11111011.../10010010... = the property-record block family - vs the
  986's RPC header 011000010001010000) + the 955/956 partial window pair - banked to
  Debugging/output/ch114_delta_*.bin for the property-path rebuild.
- THE FUNCTION-TABLE STRUCTURE (the SDK): 59 = ABaseCharacter.ClientRecieveLocationAnd-
  RotationCorrection (a CLASS-chain RPC), 108 = UItemStorageComponent.ClientReceive-
  StoragePayload (a COMPONENT RPC) - the pawn's export table = [the class chain's RPCs
  + the sub-object components' RPCs] in DECLARATION order (the SDK lists are
  alphabetized - the IDA func-link tables' code-pointer order = the real order). THE
  NEXT DIG: enumerate the tables for [Actor..PlayerCharacter + the components] +
  calibrate against 59/108 -> the full function map -> THE REPLY EMITTER's handles.
- THE CVAR (the user's in-game console attempt): also did not produce skip lines -
  the skip-log route = DEAD for now (the error logs remain the working channel).
- NEXT SESSION: (1) the func-link-table enumeration (IDA, the r30 pattern: the
  {NativeFunc, NamePtr} 16B entries, the code-pointer order); (2) the reply emitter
  for sprint/dodge (the RPC-record form = PROVEN - the genuine's own 986 shape); (3)
  the stat write on the property path (the ch114 templates); (4) the ResourceStorage bind.

### 2026-10-24a - round 37b (THE FUNC-TABLE LANDMARKS MAPPED): the run = stable (in-world, zero errors, the two known warnings); the IDA dig found the function-table LANDMARKS: the anchor name "ClientRecieveLocationAndRotationCorrection" @0xb734700 with TWO referencing tables - the per-class {NativeFunc,NamePtr} table @0xb73d6f0-ish (the anchor entry {0x05d75ec0, name}) and the ACCUMULATED {NamePtr,NativeFunc} table @0xb742960-ish (the child class's, the anchor @0xb7429a0) - both spanning KBs back through the class chain; THE ABILITY COMPONENT'S TABLE @0xb682c60 decoded (12+ entries incl. ProxyMulticastHitConfirmation @#2, ServerTriggerAbility @#11, OnRep_RecordsToLoad @#0) BUT its code order = alphabetical (the exec thunks laid out sorted) -> code order IS NOT the declaration order - the REAL order = the Z_Construct_UClass_* call sequences (the next session's dig)

- THE RUN (2026-10-23 late): the client in-world, ZERO ReceiveProperties errors, the
  Stat_Stamina + TargetStorage warnings as expected. The label fix awaits the host
  restart (the mask literal was the r36c bug - fixed + tested).
- THE TABLE LANDMARKS (banked for the enumeration):
  * the anchor name string @0xb734700; its xrefs = 0xb73d6f8 (a per-class {func,name}
    table), 0xb7429a0 (an accumulated {name,func} table - the child's), 0xd362e78 (a
    UFunction param block region).
  * the per-class table region ~0xb73d5f0+ : 16B entries {NativeFunc 0x05d7xxxx,
    NamePtr 0x0b73xxxx}, funcs ascending.
  * the accumulated table ~0xb742960+: 16B entries {NamePtr, NativeFunc} - spans back
    through the whole class chain (KBs).
  * THE ABILITY COMPONENT'S TABLE @0xb682c60 (12+ entries visible): OnRep_RecordsToLoad,
    OnTargetLocationUpdated, ProxyMulticastHitConfirmation, [0xb67e2b8 unresolved],
    RequestHitVerification_Server, [0xb67e5b8 unresolved],
    ServerNotifyHeldAbilityCancelled, ServerNotifyLocationTargeted,
    ServerNotifyLocationUpdated, ServerRequestBranchVerification, ServerTriggerAbility,
    SetRootMotionEnabled.
  * THE CAVEAT: in the ability component's table the code pointers ascend IN STEP with
    the alphabetical names - the exec thunks were laid out sorted -> THE CODE ORDER IS
    NOT THE DECLARATION ORDER. The true declaration order = the Z_Construct_UClass_*
    constructor call sequences (the generated class builders call the UFunction
    constructors in declaration order).
- THE NEXT SESSION'S ENUMERATION: (1) find the Z_Construct_UClass_UAoCAbilityComponent /
  ABaseCharacter / PlayerCharacter builders (via the class-name strings + the construct
  call chain); (2) extract the ordered function lists; (3) the RPC subset + the
  calibration against handle 59 (ClientRecieveLocationAndRotationCorrection) and 108
  (ClientReceiveStoragePayload); (4) THE REPLY EMITTER (the proven RPC-record form,
  ProxyMulticastHitConfirmation + the response functions' handles).
- ALSO QUEUED: the stat write on the property path (the ch114 templates), the
  ResourceStorage bind, the open-content program (the ch4/ch5 stats).

### 2026-10-24b - round 38 (THE PARAM-ARRAY FORMAT DECODED + THE DIG BANKED): the UFunctionParams region = contiguous per-class 48-byte arrays in DECLARATION ORDER (two layouts, both with namePtr + flags, 0x40 = Net); the anchor's block @0xd362e48 located; the region + string pages mapped; the FULL RECIPE banked to Debugging/functable-dig-notes.md - the next session's mechanical extraction (params region + string pages -> offline parse -> the calibration -> the reply handles)

- THE FORMAT (the r38 decode): the generated UFunctionParams arrays at ~0xd362500+ =
  48-byte units, back-to-back class runs (the string-page of each name ptr identifies
  the class: 0xb734xxx = ABaseCharacter, 0xb72exxx/0xb72cxxx/0xb73bxxx = neighbors).
  L1: {8z, name@+8, 8z, 4z, flags@+0x1C}; L2: {typeDesc, exec, 0, name@+0x18,
  outer@+0x20, numParms@+0x28, flags@+0x2C}. THE ANCHOR BLOCK = 0xd362e48 (L2,
  name=0xb734700, numParms=2, flags=0x45). Flags 0x40 = Net -> the RPC filter is
  mechanical; the client-bound subset = the Client*/Multicast* names.
- THE RECIPE (Debugging/functable-dig-notes.md): (1) dump 0xd362000-0xd365000;
  (2) parse the 48B units offline; (3) dump the referenced string pages; (4) group by
  class; (5) count the client RPCs before the anchor -> base = 59 - k; verify against
  ClientReceiveStoragePayload = 108; (6) the reply handles; (7) build the reply emitter
  on the proven RPC-record form. The stat write = the property path (the ch114
  templates - NOT the 986 header).
- THE SESSION STATE: the run = stable; the working config = the r34b/r35 state
  (the config windows ON, the stat write OFF); the label fix awaiting the host restart.

### 2026-10-24c - round 38b (THE SECOND ENUMERATION PASS - the inline-strings discovery): the 0xb733e00 zone = the Z_ConstructUFunction data with BOTH ASCII and UTF-16 names INLINE (incl. the anchor itself in UTF-16) - the names readable directly, no pointer chasing; the params run immediately before the anchor's = very likely ABaseCharacter's array with the anchor ~13 entries in; all raw + implications appended to Debugging/functable-dig-notes.md; the session consolidated (the full parse = the fresh-context job)

- THE RUN (the user's): stable, in-world, the two known warnings; Quick Wit unchanged
  (the three blockers pending the reply-emitter/stat/bind builds).
- THE INLINE-STRINGS DISCOVERY: the construct-data zone at 0xb733e00+ interleaves the
  metadata with plain names AND UTF-16 duplicates (GroupMembers, ServerGetGroupMembers,
  bIsChanneling, HateEntries, ClientDumpHateMap, ClientReceiveHateTowardsTarget,
  ServerInteractWith*, ServerInterruptChannel, and ClientRecieveLocationAndRotation-
  Correction itself) - the whole ABaseCharacter function story is dumpable from
  ~0xd362000-0xd363400 + ~0xb733e00-0xb735000 (~12KB total).
- THE NEXT-SESSION EXECUTION (all mechanical, the recipe + raw in the notes file):
  parse the runs -> count the client RPCs before the anchor -> base = 59 - k -> verify
  vs 108 -> the reply emitter. Then the stat write (the property path) + the bind.

### 2026-10-24d - round 38c (THE RUN INTO THE ANCHOR FULLY CAPTURED): the L2 params run's complete name-pointer sequence from ~0xd362a50 to the anchor @0xd362e48 banked (15 units, in declaration order - and the caution: the pool pointers do NOT ascend; only the array order counts); the string zone confirmed as the mixed name-pool + construct-string zone; the calibration = ~12 targeted name resolutions away (all addresses now known) - banked to the dig notes for the fresh-session finish

- THE RUN (the user's): stable; the labels reading correctly on the rebuilt host.
- THE CAPTURE: the params run into the anchor - names (in order): 0xb72fe78(6p),
  0xb734240(0p), 0xb7344d0(2p), 0xb734650(1p), 0xb7346d0(0p), 0xb734a88(4p),
  0xb734d98(3p), 0xb734f90(1p), 0xb735280(2p), 0xb7352d0(1p), 0xb735348(0p),
  0xb73535b8(0p), 0xb734048(3p), 0xb7343c0(4p), 0xb734700=ANCHOR(2p, 0x45),
  0xb7349b0(1p). The numParms give the parameter counts (useful cross-checks vs the
  SDK signatures).
- THE CAUTION (banked): the run order != the name-pool order (the pointers wrap);
  the class-run ORDER in the params region = the generated-file order (possibly NOT
  the inheritance order) - resolve the names before assuming which class's run this
  is. The HateMap-family strings nearby suggest some runs belong to a CombatInfo-ish
  class, not the pawn chain.
- THE NEXT SESSION (the finish): ~12 get_string calls (addresses known) -> the run's
  names -> the client-RPC count before the anchor -> base = 59 - k -> verify 108 ->
  the reply emitter. THEN the stat write (property path) + the bind.

### 2026-10-24e - round 39 (THE CALIBRATION DERIVED - BASE = 55): ABaseCharacter's complete client-RPC declaration list extracted (the SDK body, order verified against the params run's numParms - all four cross-checks match) and with AActor/APawn/ACharacter contributing zero client RPCs, the anchor's position (5th) gives base = 59 - 4 = 55: THE FIRST SIX HANDLES OF THE PAWN'S EXPORT TABLE ARE NAMED (55=Client_CheckForTeleportComplete .. 60=ClientRecieveLocationCorrection); anchor-1 check PASSED; anchor-2 (108 = ClientReceiveStoragePayload, declared on BOTH APlayerCharacter and UItemStorageComponent) = the remaining verification - APlayerCharacter's declaration-ordered run (61+) then the components' runs complete the map

- THE NAMED HANDLES: 55 Client_CheckForTeleportComplete(), 56 Client_OnTeleportComplete(),
  57 ClientDumpHateMap(3p), 58 ClientReceiveHateTowardTarget(4p),
  59 ClientRecieveLocationAndRotationCorrection(2p - THE CLIENT-VERIFIED ANCHOR),
  60 ClientRecieveLocationCorrection(1p).
- THE NUMPARMS CROSS-CHECK (the params run vs the SDK signatures): DumpHateMap 3=3,
  ReceiveHateToward 4=4, LocationAndRotationCorrection 2=2, LocationCorrection 1=1 -
  ALL FOUR MATCH -> the SDK body's function ORDER (within the client-RPC cluster)
  = the declaration order for this class (the run order confirmed it).
- THE REMAINING STEPS (small): (1) APlayerCharacter's run (find
  ClientCancelPropPlacement's params block; walk the run; the client-RPC declaration
  order 61..~79) + PlayerPawn_C's (61+..); (2) the components' runs in layout order
  (AoCAbilityComponent's ProxyMulticastHitConfirmation family FIRST among the
  components) -> complete to 108 and VERIFY anchor-2; (3) the 984's handle 85 (a
  ~33-bit function) names itself as the third calibration point; (4) THE REPLY
  EMITTER with the named handles. THEN the stat write (property path) + the bind.

### 2026-10-24f - round 39b (THE TWO-ARRAY TRAP DISCOVERED + THE r31 PROP MAP INDEPENDENTLY CONFIRMED): the 0xd375000 run turned out to be UOwnerInfoComponent's ALPHABETIZED lookup array - its OnRep_* names mirror the r31 own-net enum EXACTLY (16/16, an independent confirmation of the property map) but in sorted order; THE LAW: each class has TWO param arrays (declaration-ordered at 0xd362xxx-style + alphabetized lookup) - the export order needs the declaration one (disambiguate by whether neighbors sort); the lookup array doubles as the complete membership+signature list (APlayerCharacter's client-RPC membership grows to ~21: + ClientNotifyHomeAttune, ClientNotifySportFishingEnd)

- THE FINDING SEQUENCE: ClientNotifyPoiDiscovery's name -> 0xb7b2110 -> its params
  block @0xd375798 -> the walk resolved 38 names: the first sub-run = OwnerInfo's
  OnRep_* (16, alphabetical), the second = its functions (alphabetical, AddCurrency
  with NINE params .. ClientNotifyWarEnd). NOT the declaration order.
- THE SILVER LININGS: (1) the r31 OwnerInfoComponent property enumeration =
  INDEPENDENTLY CONFIRMED (the OnRep set matches exactly); (2) the lookup arrays =
  one-dump membership+signature catalogs per class (names + numParms + flags);
  (3) the trap = now a law - check neighbor sort order before trusting a run.
- THE NEXT STEP (unchanged, now safer): APlayerCharacter's DECLARATION array via the
  other xref of ClientNotifyHomeAttune; walk; the client-RPC order 61+; anchor-2
  (108) resolves; the reply emitter builds.

### 2026-10-24g - round 39c (THE BASE UNCERTAINTY CAUGHT - 55 vs 57, DO NOT BUILD YET): the post-anchor continuation walk resolved 13+ names (CopyCombatContribution..GetBaseSpeedClamp) - ASCENDING ALPHABETICAL, and the anchor cluster is alphabetical-compatible too; the r39 numParms cross-checks verified IDENTITY not ORDER (the SDK list was itself alphabetized) - so the intra-class export order is UNPINNED: declaration order gives base 55 (teleports first), alphabetical gives base 57 (anchor 3rd, '_' after letters); BOTH satisfy anchor-1=59; the resolution = one live calibration probe (the [986-hdr][handle 61-63] mismatch error names the function) or the anchor-2 arithmetic under both bases

- THE WALK (0xd362e80+, 2.5KB): ClientRecieveLocationCorrection, CopyCombat
  Contribution, CreateMountPreview, DestroyClientOnlyComponents, DisableSprint,
  DisableWaterPostProcessEffects, DoesCurveExist, EnableWaterPostProcessEffects,
  FaceRotationWithoutMovingCamera, FastSharedMulticastRPC, GetActiveTarget,
  GetBaseMovementModifierClamp, GetBaseSpeedClamp - alphabetical; the pool segment
  0xb7344+ interned alphabetically (compiler emission order) which is why the
  anchor cluster looked ordered.
- THE HONEST RETRACTION: r39's "the SDK body order = declaration order" was never
  established - Dumper-7 alphabetizes; the numParms matched functions to signatures,
  not positions. The two candidate bases both fit anchor-1. Alphabetical (57) is
  the likelier truth (UE keeps native function tables sorted; the replay export
  group iterates them), but pinning = required before the reply emitter's handles
  are trusted.
- THE PIN (next session, ~1 run): the LIVE PROBE - [986-hdr][handle=N][33-bit
  params] for N=61/62/63; the client's ReceivePropertiesForRPC mismatch error names
  the function at each N; 1-3 runs pin the intra-class order (and 85/108 follow).
  The r36b fatal made this look expensive but the probe is a restart-and-retry.
- THE STANDING RULE (new law): identity cross-checks do not verify order; order
  claims need order-specific evidence.

### 2026-10-24h - round 40 (THE RESOURCESTORAGE GUID HUNT + THE BIND SHIPPED): the whole-fixture bit search (62.2M bits, 4 encodings) proves guid 10341556 has NO registration anywhere in the capture - every occurrence is a params-form REFERENCE (the 971/985/ch3-1012 TargetStorage, shifted f=1, + the 983 pair) - because it is the genuine's NEXT guid allocation after the pawn's 8 sub-object guids (10341540..54, stride 2, pkt#78's open stream; 56 = the dynamically-created 6th storage); the five sibling storages resolve via region 955's 139-bit marker blocks ([00][guid plain 128][stably=1][SIP 0] @1550-2245, pure guid markers) + fragA NoLoad paths that hit NATIVE pawn members - and UResourceStorageComponent : UItemStorageComponent (SDK :17033) is NOT a native member, so the r51 invented path "ResourceStorageComponent" lazy-loads to nothing ("InternalLoadObject failed"); THE BIND (gated AOC_BIND_RESOURCE_STORAGE, default ON) = ResourceStorageBind.Splice (a GmCommands-form CLASS-CARRYING DynamicSubObject creation block - [stably=0][deleted=0][ClassGuid=minted static 0x5253435000000056][outer=the channel actor][SIP 0], 269 bits - inserted after the 5th marker by a content walk) + the fragA class chain (the module outer + the leaf "ResourceStorageComponent" under /Script/GameSystemsPlugin, NoLoad=false so the UClass binds) + the r51 dead NoLoad registration for 56 REMOVED (a path registration on the guid would shadow the class-based construct); the ch3 window family also mapped this round: 966-991 = 13x[521b GUIDExport + 1965b cont] (10341548's equipment window, NOT replayed), 999-1010 = W1/W2/W3 (already riding AOC_SEND_PC_POSTINIT), the 1011-1023 plains incl. ch3-1012 (5153b, references 56 f=1 - the PC-channel sibling of the 985, also unbound until now); ResourceStorageBindTests 4/4 + the Chain test updated (16 export entries, the Character Appearance anchor +269); the live test = the "TargetStorage does not exist" line DISAPPEARING + whether Quick Wit activates

- THE GUID FAMILY MAP (the bit search's deliverable): the pawn's open stream (pkt#78) = 8
  sub-object registrations [@2698=10341540 .. @6018=10341554] each preceded by the pawn guid
  (the outer); the tail's h108 payloads target 46/48/50/56 (Backpack/Equipment/Quest/Resource);
  the ch19-959/967 + ch3-999/1002/1007 GUIDExport fragments (513/521/545b) export ONLY 46/48/50;
  56 NEVER gets an export - the genuine client must have received it via a creation we have not
  found (or its own late binding), which is why the replay could never reproduce it verbatim.
- THE LAW REINFORCED (the NoLoad-path form): a path registration resolves ONLY against an
  object the client can already find by name under the outer (a native member); a dynamically
  created component needs the CLASS-CARRYING block (the ch6/GmCommands form) - the five native
  storages + our new 6th now both have theirs.
- THE LIVE CHECKLIST for the next run: (1) LogNetPackageMap "Serialized Object NULL as
  <ObjectId: 10341556>" GONE; (2) LogAoC_Inventory "TargetStorage does not exist" GONE;
  (3) LogNetPackageMap/LogLoadSource lines naming ResourceStorageComponent class resolution
  (the fragA chain binding); (4) whether Stat_Stamina registers (the payload may feed the stat
  table - the second known blocker); (5) the Quick Wit press reaching ServerTriggerAbility.

### 2026-10-23f - round 38 (THE PRESELECT RULE VERIFIED + THE STAMP MOVED TO PLAY): the user's flip test VERIFIED the client's preselect rule = the LAST roster entry (the flip changed the shown character) - the roster order corrected to ASCENDING by LastPlayedMs (the most recently played lands LAST = the preselect); the LastPlayedMs stamp MOVED to the PlayRequest receipt (the XClient's Play flow - the user's directive: the stamp = when the player chooses to enter the game world, NOT at the game-server world entry); suites Services 37/0 + Store 6/0 + GameServer 482/5/0

- THE FLIP TEST (the user ran it): flipping the roster order changed the shown
  character -> the client takes the LAST entry (the r33-era "preselects the FIRST"
  assumption = WRONG; the r36 descending order = the backfires direction).
- THE WIRE VERIFICATION (TmpWireDecode, kept): the decoded GetCharacters reply against
  the LIVE emulator.db = the roster correct per the design (the order + the fresh
  field-11 stamps) - the server side was never the bug; the client's rule was.
- THE CLIENT'S OWN STATE: UISave_Dev.sav contains NO character-selection memory (the
  window/HUD states only) - the preselect = computed per session from OUR reply.
- THE STAMP RELOCATION (the user's directive): MarkPlayed moved from the game server's
  ResolveSelectedCharacter (removed there - the resolver only reads now) to the XClient
  emulator's Play flow (at the PlayRequest receipt, alongside RegisterPlayToken).
- THE SUITES: Services 37/0 (the PlayFlow test rewritten: the Play stamps -> the roster
  ASCENDING -> the played character = the LAST entry; the restart persistence via the
  tail assert), Store 6/0, GameServer 482/5/0.
- NOTE: the user's parallel edits (the Archetypes/Races data population + the real FK
  constraints on the rebuilt Characters table) = verified compatible: the FKs are
  declared-not-enforced (the SQLite pragma defaults off), the create flow orders the
  lookup upserts before the character write, and the Archetypes names the user set were
  MISASSIGNED from 17748 on (the genuine capture's own decode - AOC-ROTP/docs/
  CRITICAL-DATA-SOURCE-INSIGHT.md - proves 17747 = Bard, 17750 = Mage, i.e. the
  XClientEmulator's Archetypes enum order; the data fix = on the user's side) and the
  Races row 0 (Kaelar) is missing its name.

### 2026-10-23i - round 41 (THE r40 LIVE TRIAGE + THE V2 BIND): the run entered the world but the WHOLE ch19 stream (seqs 256-285) queued on an unreceived dependency - the r40 class chain's sid=0 static guids NEVER BOUND (the client path-registered /Script/GameSystemsPlugin + ResourceStorageComponent under its own counter guids 158953490572197689/11144499416456600109, leaving our 0x5253435000000056 dangling) -> the creation block's ClassGuid = the dependency -> the region + tail never processed (default model, no armor, floating, 0 stats, no movement, "RandomChar" nameplate); THE LAW: fragA's export processing binds sid=60 SESSION guids verbatim (12/12 this run: the components, the storages, the appearance) but REPLACES sid=0 static entries with client counter guids (4/4: the archetype pair, our module + class) - a sid=0 guid only resolves client-side when it is a REAL asset guid (the SNA's archetype/level statics resolve locally); THE V2 BIND = both class-chain entries in the sid=60 + RandomHash session form (the block's ClassGuid byte-identical), tests updated; PLUS the r41 second find: window A's sub-object blocks reference the CAPTURED PC guid 10341530 unremapped (4x "Stably named sub-object not found" on ch3, the payloads silently dropped since round 34b) -> BuildCh3 now takes sessionPcGuid + the generalized RemapCapturedGuid (the pawn AND the PC remaps, every fragment); suites pending

- THE SYMPTOM MAP (all one root cause): "customization absent" + "no armor" + "floating"
  + "cannot move" + stats 0/0/0 + "Quick Wit disabled" = the queued ch19 stream; the
  nameplate "RandomChar" = the queued BaseCharacterInfo block (the patched name never
  delivered); the ch3 10341530 not-founds = the separate window-A remap gap (fixed).
- THE MINT LEDGER (the r41 log's registration table, f184-f214): f184 the PC open chain
  (sid=0) BOUND ours - the ch3-open context binds statics; f190-202 the fragA context:
  every sid=60 -> ours, every sid=0 -> minted (the client's counter family
  58844837324931031xx + the hash-like 158953.../111444...); the minted archetype pair =
  PRE-EXISTING and harmless (the SNA's static refs resolve from the client's own asset
  data - the AppearanceChainEmitter comment's form).
- THE LIVE CHECKLIST v2: the ch19 queue GONE (no "unreceived dependency" lines after the
  exports register); OUR sid=60 class guid visible in RegisterNetGUIDFromPath; "Instantiating
  sub-object. Class: ResourceStorageComponent" in ReadContentBlockHeader; the morph/armor
  delivery restored; the two NULL lines gone; window A's 10341530 not-founds gone; then
  the Quick Wit press.

### 2026-10-23j - round 42 (THE REAL ROOT CAUGHT: THE EAGER ASSET-LOAD RACE + THE DETERMINISTIC MINT): the r42 run's ch19 fragA was discarded as a CORRUPTED PACKET - "InternalLoadObject: Failed to load path name" x2 (the archetype pair's EAGER NoLoad=false asset loads; the PlayerPawn package was not yet resident at fragA's arrival, ~6 frames before ch4's identical copy loaded it fine) -> "InBunch.IsError() after InternalLoadObject" -> "Received corrupted packet data" -> THE PARTIAL STATE DESTROYED -> every ch19 continuation queued forever (the visual state identical to r41 = the same corpse); the f841 retransmission reprocessed ALL 16 exports cleanly ("ReceiveNetGUIDBunch end") yet the queue NEVER drained - once the corrupt verdict fires, the partial is unrecoverable; THE MINT LEDGER CORRECTED: the class-chain guid minting is UNCONDITIONAL and DETERMINISTIC (11144499416456600109 for ResourceStorageComponent + 158953490572197689 for the module - byte-identical across BOTH independent runs; also the archetype pair's 5884483732493103104/05) so the r41 sid-form theory was moot - the client's RegisterNetGUIDFromPath assigns path-keyed guids for /Script class paths regardless of the entry's guid form; THE V3 FIX: (1) fragA's archetype pair -> NoLoad=TRUE (the eager bind stays in the ch4 open where it is load-bearing; the SNA's archetype ref = a static guid resolved from the client's own data; the five NoLoad storage siblings = the in-log proof NoLoad entries never error), (2) the creation block's ClassGuid + the export leaf BOTH = the client's deterministic guid (11144499416456600109|0|0, CLI-tunable AOC_RESOURCE_CLASS_GUID) - one identity across the entry, the client's registration, and the block; tests updated (18/18 targeted); the NEW client datum: the Quick Wit press now surfaces "Ability Not Loaded" on the UI (the ability system answers - a new state signal, not in AOC.log)

- THE RACE WINDOW: the fragA bunch is sent immediately at the spawn moment; the client's
  async package load of PlayerPawn may or may not have completed - r35/r37/r38 won the
  race (the package resident), r41/r42 lost it. NoLoad=TRUE removes the race entirely.
- THE CORRUPTION LAW: an archive error inside the export-bunch processing (an eager load
  failure) = "Received corrupted packet data" = the bunch AND the channel's partial state
  destroyed; retransmissions reprocess the exports but the partial never re-establishes.
  NEVER eager-load an ASSET path from the fragA export list (a /Script class path is
  always resident - safe).
- THE MINT LAW (corrects r41's sid theory): the client mints path-keyed deterministic
  guids for /Script class-path registrations regardless of the entry's guid (sid=0 and
  sid=60 entries both minted identically); reference the client's minted value directly
  (stable across runs) instead of trying to bind ours.

### 2026-10-24a - round 43 (THE v3 NO-SHOW + V4: NO ASSET PATHS IN FRAGA): the r43 run reproduced the r42 failure VERBATIM (the archetype pair's "Failed to load path name" x2 -> the corrupt-packet verdict -> 36 queued bunches) WITH THE noLoad=true FLIP PROVABLY ABSENT FROM THE WIRE - the running host was a pre-v3 build (the stale-host law again); the wire "Size 6.4+78.0" ch19 initial MYSTERY CLOSED: that size prints the bunch REMAINDER after the pme export section was carved out (our fragA = 1109B total = ~1025B exports + 84B remainder; measured via a throwaway BuildChain dump) - the wire WAS our fragA; V4 = the archetype pair REMOVED from fragA entirely (14 entries): the pair is redundant (the ch4 open's own eager copy binds the CDO - live-proven; the SNA's archetype/level refs = static guids resolved from the client's own data), and removal kills the asset-residency race under EVERY hypothesis (stale host, NoLoad-ignored-for-statics, or a real load-bearing pair - none can eager-load what is not there); fragA now carries ONLY /Script-relative + pawn-relative paths; the measured fragA = 906B; Chain test re-indexed (14 entries: storage 0-4, appearance 5, components 6-11, class chain 12/13); the NEXT RUN MUST BE A VERIFIED REBUILD (dotnet build the solution, restart the host - confirm the server console prints the AOC_BIND_RESOURCE_STORAGE splice line)

- THE STALE-HOST TELL (this round's): the wire eager-loaded the archetype pair (noLoad=false
  behavior) while the source had noLoad=true; combined with the r40-era 16-entry count on the
  wire, the running binary = r40/r41 vintage. THE USER-FACING RULE: after ANY emitter change,
  rebuild + restart and check the server console for the new [Sequencer] marker lines.
- THE SIZE-PRINT LAW: the client's "Reliable Bunch ... Size H+D" for a pme=1 bunch prints D
  AFTER the export section is consumed - D is the remainder, not the bunch. (Explains the
  78-byte "initial" that matched nothing we emit.)

### 2026-10-24b - round 44 (THE WIRE TRANSFORMED + THE V4 REGRESSION CAUGHT + V5): the verified-fresh run (the splice line on the server console) FIXED the entire r41-r43 failure family - ZERO dependency queues, ZERO failed path loads, fragA processed cleanly ("Received New partial bunch. It only contained NetGUIDs. Channel: 19"), the components + THE CLASS loaded ("InternalLoadObject loaded Class /Script/GameSystemsPlugin.ResourceStorageComponent from NetGUID <11144499416456600109>", checksum 4086463693, the SanityCheckExport outer warning benign), and the full 78,235-bit ch19 window COMPLETED at f708 - but the visuals stayed default because MY V4 REMOVAL BROKE THE SNA: the region's SerializeNewActor hit "failed to find/spawn actor ... NOT_IN_CACHE" for the archetype guid (the SNA's archetype reference NEEDS fragA's guid->path registration; the ch4 open's own eager copy arrives ONE FRAME LATE) - the pair was LOAD-BEARING, not redundant; V5 = the pair RESTORED in NoLoad=true form (exactly v3 - which the r43 stale-host run never exercised); the other r44 find = the PRE-EXISTING W3 pInit alignment bug (ch3 seq 884 "Corrupt partial bunch. Initial partial bunches are expected to be byte-aligned. BitsLeft = 545" - the PcPostInitWindowEmitter's 513/521/545-bit pInits are %8=1; ONE window's pInit lost per run since the r28 era; deferred - the tail carries W3's payloads anyway); tests reverted to the 16-entry layout

- THE V4 LESSON (the honest ledger): 'the statics resolve from the client's own asset
  data' was WRONG for the SNA's archetype ref - the SNA resolves it through the
  REGISTRATION (NoLoad path) + the pending machinery; removing the registration = the
  SNA has nothing to resolve. The pair's two roles: (a) the guid->path mapping for the
  SNA (load-bearing in fragA), (b) the eager CDO bind (ch4's copy's job).
- THE STATE OF THE WIRE after v5 (expected): the SNA resolves (pending until ch4's copy
  binds, then drains), the region blocks process, the creation block instantiates
  ResourceStorageComponent, the morph/armor data lands, and the 985's TargetStorage
  resolves against the created component.

### 2026-10-24c - round 45 (THE NoLoad LAW + THE ORDER FLIP): the v5 run (16 entries CONFIRMED on the wire - the count discriminates v4's 14) proved NoLoad=true DOES NOT prevent the client's eager path load for sid=0 STATIC entries - the archetype pair fired "Failed to load path name" x2 -> corrupt verdict -> the eternal queue AGAIN (the SNA itself fixed: zero NOT_IN_CACHE; v5's other win = the PC's ClientReceiveStoragePayload handler RAN for the first time - the ch3-1012 bunch processed, TargetStorage still NULL at f533); THE RACE LEDGER across four runs: the ch19-first position lost the pawn-package residency race 3 of 4 (f502/f627/f822), while the ch4 open's eager pair (a few frames later, after the client's map-load async completes) won it in EVERY run -> THE FIX = the ch19 CHAIN now sends AFTER the full spawn route (merged into the tail site): by then ch4's open has registered + loaded the pair, so fragA's registrations resolve from the BOUND CACHE with no loads at all (the same Phase D-2 logic the tail already used); fragA keeps its NoLoad pair (harmless once the guid resolves from cache) + the SNA reference stays registered

- THE NoLoad LAW: NoLoad only defers the load for entries the client resolves lazily;
  a sid=0 STATIC guid whose asset-registry entry is not loaded gets its PATH LOADED at
  registration processing REGARDLESS of NoLoad - and a failed asset load there = the
  archive error = the corrupt verdict = the destroyed partial state. The only safe
  static-asset export = one whose object is already loaded (or guaranteed resident).
- THE ORDER LAW (empirical, 4 runs): anything referencing pawn-asset paths must ride
  AFTER the ch4 open's eager registration; before it = racing the client's async map
  load with a 75% observed loss rate.
- THE EXPECTED NEXT-RUN SHAPE: ch19's Bunch Create happens post-spawn; fragA's
  archetype pair load-misses hit the cache (no path loads); the SNA resolves; the
  region blocks process; Instantiating ResourceStorageComponent; the morphs land.

### 2026-10-24d - round 46 (THE ORDER FLIP'S LESSON + THE PAWN-ARCHETYPE WARM-UP): the r45 flip rode cleanly (ch19's create now after ch4's) - and the race moved with it: CH4'S OWN eager archetype pair lost the residency race this time (6 "Failed to load path name" + 3 corrupt verdicts right after ch4's Bunch Create; 32 queued bunches; no ch19 window) - THE REINTERPRETED LEDGER: ch4 never won the race on its own; ch19's earlier FAILED attempt was the warm-up (the failed eager load TRIGGERS the client's async package load; ch4 processed after it completed); remove the warm-up and the first eager reference dies wherever it sits; THE FIX (AOC_SEND_ARCHETYPE_WARMUP, default ON): a DEDICATED exports-only reliable NON-PARTIAL ch3 bunch (the genuine chSeq-956/HUD form, generalized to BuildExportsOnlyBunch) carrying the eager archetype pair, inserted BETWEEN the PC open and the first ch4 bunch - a failed load there corrupts only ONE packet (a plain bunch has NO partial state to destroy) and the reliable RETRANSMISSION reprocesses the exports a few frames later into the now-resident package (the r42 f841 recovery pattern), after which BOTH the ch4 open's pair and fragA's pair resolve from the bound cache; the possession/name ch3 seqs shift +1 (gapless); the WorldSim count test updated (13 bunches); suite pending

- THE WARM-UP LAW (the general form): the FIRST eager static-asset reference in a
  session must sit on a RECOVERABLE bunch (plain reliable, non-partial) so the
  corrupt-then-retransmit cycle can bootstrap the async load; every LATER reference
  then resolves from the cache. Partial-initial bunches are NEVER the right first home
  for an asset-path export (the corrupt verdict destroys their channel state).
- THE EXPECTED NEXT-RUN SHAPE: possibly ONE "corrupted packet" line (the warm-up's
  first attempt - HARMLESS and expected), then the retransmission registering the pair,
  ch4's open resolving from cache (no load-fail lines), the ch19 chain clean, the SNA
  resolving, Instantiating ResourceStorageComponent, the morphs landing.

### 2026-10-24e - round 46b (THE STALE-HOST STRIKE #3 + THE BUILD STAMP): the loading-loop run's log = a PRE-r45 BINARY - ch19's fragA arrived WITH the spawn burst at f174 (the pre-flip order) and the corrupt verdict = the old fragA pattern (not the warm-up's single-packet corruption); the r46 source is correct (the tail-site send + the warm-up both verified in place); the loading loop = the old corpse shape on a session that also lost ch3 continuity (a possession-slot hole at ch3 765 + 82 queue lines across ch3/ch19); THE FIX FOR THE FAILURE MODE ITSELF: the [HOST] BUILD STAMP - a one-line version print at GameServerHost construction naming the round ('r46 (the pawn-archetype warm-up + the ch19 post-route order)') so a stale host is visible in ONE glance at the server console before any client launch; the run cost = one user round (the third to staleness - r43, r46, r46b)

- THE STALE-HOST CHECKLIST (for every live round): (1) rebuild the SOLUTION (not one
  project), (2) restart the host, (3) read the [HOST] BUILD STAMP line - it must name the
  CURRENT round, (4) then launch the client. A run against a wrong stamp = wasted.

### 2026-10-24f - round 47 (THE WARM-UP PROVEN + THE BAKED-SEQ LAW + V7): the r46 run RODE (the BUILD STAMP verified) and the warm-up WORKED - its bunch processed cleanly (ch3-214, 2 NetGUIDs registered incl. the CDO guid for the SNA), ch4's open registered its own pair with ZERO path failures (the residency race is GONE), and ch19's fragA resolved the pair FROM CACHE (the first cache-hit walk) - but TWO parks remained: (a) THE BAKED-SEQ LAW: the possession bunch's header bakes PcChSequence+2 AT BUILD TIME and the client reads THAT (not the route's seq) - with the warm-up at pc+2 the possession arrived carrying the warm-up's seq and the client dropped it ("Received outdated bunch (Channel 3 Current Sequence 214)") -> the ch3 reliable stream gapped at 215 -> 49 queued bunches -> THE LOADING LOOP; fix = PossessionEmitter.Build takes chSeq (+ the NameUpdate shifted the same way); (b) the fragA pair STILL failed its walk even on cached guids (invalid-0 + 2 "Failed to load path name" after the two cache-hit loads) - the NoLoad=true + cached-guid form is ITSELF broken; the r44 14-entry form = the only fragA shape that ever processed cleanly, and the warm-up now registers the CDO guid BEFORE the SNA walks (the r44 NOT_IN_CACHE cannot recur) -> V7 = the pair REMOVED from fragA (14 entries, final); tests updated; suite pending

- THE BAKED-SEQ LAW (the round's general lesson): every bunch's header ChSequence is
  written into the bytes by its BUILDER; a route-level resequencing is cosmetic. ANY
  builder that hard-allocates a slot must be updated when the slot map changes - and
  the possession (pc+2) + the name (pc+3) both were.
- THE FRAGA PAIR LAW (final, 7 runs of evidence): the archetype pair processes cleanly
  ONLY as (eager NoLoad=false) on a fresh context (the warm-up bunch, the ch4 open);
  in fragA it fails in EVERY form (unresolved+eager = the r41-43 race; unresolved+NoLoad
  = the r45-46 walk failure; cached+NoLoad = the r47 walk failure). fragA carries 14
  entries; the pair lives in the warm-up + ch4's open.

### 2026-10-24g - round 48 (THE BIND LANDED LIVE + THE r40 SPLICE BUG): the v7 run TRANSFORMED the wire - ZERO corrupted packets, ZERO path-load failures, ZERO queues (the whole r41-r47 failure family closed) - AND THE BIND WORKED END-TO-END: the warm-up bunch registered the archetype, ch4's open processed with zero fails, the possession arrived (the baked-seq fix), the ch19 window completed, and the block walk hit THE FULL DREAM SEQUENCE - "loaded Class /Script/GameSystemsPlugin.ResourceStorageComponent from <11144499416456600109>" -> "Instantiating sub-object. Class: ResourceStorageComponent, Actor: PlayerPawn_C_xxx" -> "RegisterNetGUID_Client: ObjectId: 10341556, Object: ResourceStorageComponent_xxx" (the r40 goal ACHieved: the component created + bound on the pawn); THEN the fatal: "ReadContentBlockPayload FAILED ... RepObj: CharacterAppearanceComponent ... Closing connection" - THE r40 SPLICE BUG FOUND: the Splice call updated `content` but NEVER `contentBits`, so the fragment split ran at the PRE-SPLICE size and truncated the spliced content by EXACTLY the creation block's 269 bits - the morph block's payload lost its tail (the client walked the creation block fine, then the morph's 26950-bit read ran out of bits); LATENT SINCE r40 (the r44-era runs never reached the walk - the SNA failed first; r41-47 died earlier still); the r48 fix = contentBits += resourceStorageBindBits (one line) + ChainWindowWalkTests (the emitted window reassembled + walked: 29603 bits consumed exactly, the morph 26950b intact, the bind block before it) + the BUILD STAMP bumped to r48 (it still said r46 - misleading this round)

- THE LATENT-BUG LAW: a splice that grows the content MUST grow the size variable in
  the SAME statement block; the printout that "looks right" (29334 -> 29603) while the
  split uses the stale value = the classic silent-truncation shape. The r40 console
  line was CORRECT and the wire WRONG - the log's size print (the client's window
  total) is the ground truth, not the server's own narration.
- THE ARITHMETIC THAT PINNED IT: the client's completed window = 29334 bits; the
  spliced content = 29603; the difference = 269 = the creation block = the truncation.
  (The r44 window 78235 = the truncated region + the tail's fragments merging into
  the same partial window - the tail = partial continuations of the open window.)
- THE NEXT RUN = the full chain: the morph payload intact -> the appearance pipeline
  -> the 985's TargetStorage resolving against the BOUND ResourceStorageComponent ->
  the resource payload landing -> the Quick Wit press.

### 2026-10-24h - round 49 (THE MILESTONE: IN-WORLD, CORRECT MODEL, LIVE STATS, QUICK WIT ACTIVATED): the r48 run entered the gameworld - the pawn renders CORRECTLY (the morphs + the armor landed), the player HAS health/mana/energy (the stats landed - the storage payloads resolved against the BOUND ResourceStorageComponent), and QUICK WIT ACTIVATED - four ServerTriggerAbility captures with the guid 0x3EF01A9DF10F73BC (QUICK WIT's own design guid - the first resource-cost ability to reach the wire; labeled in DescribeAbility + the test; clientInstanceIds 9/11/13/15 = the client's counter stepping by 2 per press); the remaining two nametag issues triaged + fixed: (1) the UI tag 'RandomChar' = the DESIGN-DATA name inside the ch3-996 window's final fragment (byte 182, the UE FString [i32 11]["RandomChar\0"]) - the BaseCharacterInfo patch DID apply (the console: "patched to 'boonthug'") but the UI reads the design data - fixed with a SAME-LENGTH NUL-padded rewrite in PlayerConfigEmitter (the r48 lesson: no size changes; >10-char names degrade to verbatim + a warning); (2) the pawn tag 'Player' = the unset PC name (the UE default) - the NameUpdateBunch now routes ALWAYS (it was gated behind AOC_SPAWN_MINIMAL - backwards; the r24-era runs proved it live-safe), the init chain shifted +1 (baseSeq = pc+4+(warmup?1:0)); WorldSim = 14 bunches; suite pending

- THE NEXT ARC (the reply emitter): the ability press now ARRIVES (ServerTriggerAbility,
  the 613-bit bunches) and the server must REPLY - the cooldown/GCD records (the ability
  component's Cooldowns FastArray + ReplicatedActiveAbilities) or the
  ProxyMulticastHitConfirmation RPC - blocked on the export-handle enumeration (the
  55-vs-57 base pin, the deferred r39c instrument).
- THE NAME LAW (the r49 form): the character name rides in AT LEAST THREE wire sources -
  the BaseCharacterInfo block (patched), the design-data map (the ch3-996 window,
  now rewritten), and the PC/PS name property (the NameUpdateBunch). A name change must
  consider ALL of them; the UI surfaces differ in which they read.

### 2026-10-24i - round 50 (THE NAME-BUNCH REVERT + THE ABILITIES REFACTOR RECONCILED): the r49 run FATAL'd back to select - "ReadContentBlockHeader FAILED ... ConnectionLost ... Channel: 3" at the NAME BUNCH (ch3 seq 885, 21.1B): the bunch's payload = the pre-content-block "property command" form ([hasRepLayoutExport=0][NumGUIDs=0][cmdIndex][FString]) and the client parses EVERY bunch on an open actor channel as a CONTENT-BLOCK STREAM -> the payload desynced into a garbage guid read (ObjectId 0x7FFFFFFFFFFFFFFF|4|...) -> the archive error -> the fatal; the r24-era "live-safe" note was WRONG for the current channel state (the r24 runs predated the strict content-block processing); REVERTED to the r48 route (the name bunch gated behind AOC_SPAWN_MINIMAL again, baseSeq = pc+3+(warmup?1:0)); the DESIGN-DATA NAME REWRITE STAYS (byte-identical same-length, innocent - the windows never processed this run); the pawn tag = deferred to a PROPER content-block form (the Phase-A root blob's Name property or the ch114 property-record template); ALSO reconciled the EXTERNAL refactor (the user's parallel edit): the new World/Abilities.cs (the AbilityIds enum + GetAbilityName) - completed it (the END family needs the MASK compare - a plain enum cast only matches a guid whose high 24 bits are zero, none of the observed ENDs; the labels carry the " (Name)" form) - the detector now calls GetAbilityName directly (DescribeAbility retired); WorldSim back to 13 bunches; the BUILD STAMP = r50

- THE BUNCH-CONTENT LAW (the round's general lesson): on an open actor channel, EVERY
  reliable bunch's payload = a content-block stream ([hdr][SubGuid][stably][class]...)
  - a payload in ANY other form (the old property-command form, a bare RPC envelope
  without the block header) = the walker desyncs into a garbage read = the archive
  error = the corrupt verdict = the connection lost. The ONLY valid payloads = the
  content-block forms (the property records / the RPC-call records / the root chains).
- THE EXTERNAL-EDIT LAW: the test file + the World/Abilities.cs landed from a parallel
  edit BETWEEN suite runs (the r49 suite passed 484/0/5 with the old labels); before
  editing a file, re-read it - the on-disk state may have moved.

### 2026-10-24j - round 51 (THE r50 RUN VERIFIED + THE SPACE-PAD): the r50 run = CLEAN - in-world, the bind instantiating, ZERO ConnectionLost/queues; the UI nametag now reads the character name (the design-data rewrite LANDED live) but displayed 'BoonThug[][]' - the two NUL pads RENDERED AS GLYPH BOXES: the design-data UI reads the string by the LENGTH PREFIX (11 bytes), not NUL-termination, so the pads must be visible-safe -> the r51 fix = SPACE-pad (0x20) instead of NUL-pad (the emitter + the test helper); the one corrupt packet = the KNOWN pre-existing W3 pInit alignment bug (BitsLeft=545, deferred since r44, the client survives it); the pawn tag 'Player' = the known deferred item (the name as a proper content-block record)

- THE FString LAW (the design-data form): a length-prefixed string renders ALL its
  bytes on UI surfaces that trust the prefix - NUL padding displays as boxes; pad with
  spaces when the length must stay fixed.

### 2026-10-25 - round 52 (THE r50/r51 RUNS VERIFIED + THE DBC TOOL + THE ARCHETYPE PLAN): the user verified the r50/r51 fixes live - the UI nametag = 'boonthug' CLEAN (the space-pad landed); the client handles the Quick Wit cooldown CLIENT-LOCAL (the ability activates, shows the cooldown, returns) - the SERVER REPLY DEFERRED per the user until a genuine spell-activation capture exists; the pawn tag 'Player' triaged: the whole-fixture bit search (ASCII + UTF-16 + the account name) = the name rides in ONLY TWO gamewire sites (the BaseCharacterInfo block + the design data - BOTH rewritten) + 4 character-select-phase hits (irrelevant - our character list = the store's) - the pawn tag reads the LOCAL PlayerState.PlayerName (the UE default 'Player'), which the genuine sets CLIENT-SIDE from its login (never on the gamewire) - the proper fix = the PS name as a content-block property record (needs the APlayerState engine-field ordinal - an IDA dig); THE DBC TOOL SHIPPED (Debugging/dbc_dump.py): the record form [u32 nameLen][name+NUL][u32 payloadSize][payload], the CHAIN walk (the back-to-back candidates only - the naive walk derailed into the payload text), 294,627 records mapped to Debugging/output/dbc/records.tsv (Gear/CSQ/Recipe/Consumable/the hash-named design records; the tail name table = 22,433 quest/narrative names = the LAST section's); the ARCHETYPE finding: the store carries the class per character (boonthug=Bard 17747, nerdkiller=Rogue) but the appearance payload rides the CAPTURED SharedAppearanceInfoId (0x5429E4D51CE60000 = the bard's design id - ONE reference in the whole dbc, inside an ability record) so every character renders the bard; the mapper maps the store's class into the CC struct but AOC_SYNTH_MORPH/AOC_APPEARANCE_FROM_STORE = default OFF; R52-C CORRECTION (the user): the archetype/class determines ONLY the abilities and stats - INDEPENDENT of the appearance (the creation data); the appearance pipeline = correct as-is. THE ABILITY DELIVERY TRIAGED: the ability guids NEVER ride the S->C fixture (the F10F73BC family = ZERO bit-level hits - the KnownAbilities list = client-local, derived from the archetype + the design records); the client cache CARRIES the stat/skill records (Stat_Constitution etc.) + the skill-tree UI per archetype + the GetSkillPurchased expressions with the INLINE SKILL IDS ("$#<A>:<B>$" - the Quick Wit expression references the same id families); the per-archetype delivery = the ch3-996 design-data map + the purchased skill ranks (currently the captured bard's) rebuilt per archetype with the ids from the dbc expressions - the id->record index (the 369-section header) = the remaining dig. NO "Spell" record family in the client cache (the Spell names = the animation/armor assets only); the ability definitions = the ABLT uassets + the server-side SQL design_data DB (10.10.1.217, not shipped).

- THE DBC LAWS (the tool's): the record names = full asset paths OR bare design names OR
  [md5-hex] OR <name>_<int64 design id> (the id-suffixed family!); the expression payloads
  carry the inline guid references in the "$#<int64>:<int64>$" form; the ids = NOT stored
  plain next to the records - the id->record index = the client's own resolution machinery
  (the undecoded header table).
- THE NEXT-SESSION QUEUE: (1) the synth-arming experiment (the archetype), (2) the PS
  PlayerName ordinal dig (the pawn tag), (3) the reply emitter (deferred - needs the
  genuine capture), (4) the W3 pInit alignment (one corrupt packet per run, benign).

### 2026-10-25b - round 53 (THE DESIGN-MAP DECODE): the ch3-996 window walked with the record grammar (Debugging/walk_996_records.py): the content = [the export section (3 entries: CollisionCylinder/XPTracker/QuestConsumerComponent - the pawn sub-objects, the parse = the recursive-outer form fixed)][the content blocks (the 2.1 grammar)]; the design maps = INSIDE the PC ROOT BLOCK (the actor-root RepLayout payload, 9,544 bits - the Phase-A root blob!) as its property records; THE ENTRY STRUCTURE DECODED: [the guid 64 (the raw LSB-first int64, NOT shifted)][the 73-bit CONSTANT type-prefix per group = the TypeId + the framing][the value tail 0/16/32 bits] - two type groups interleaved (A = the skill-rank map incl. THE QUICK WIT SKILL ID 6064629885900499588 = the EXACT id from the ability's GetSkillPurchased expression! = the map = the purchased-skill ranks; B = the second design map); the values = small ints (6/8/10/12... = the ranks); the 0-value entries = the key-only (the purchased flag); THE REBUILD = extend PcV3BlockGenerator's root-state writer with the map properties per archetype: the keys = the skill ids (the dbc GetSkillPurchased expressions per class!) + the SAME 73-bit type-prefix constants (reusable verbatim per group) + the values = the ranks; the remaining precision = the exact record framing inside the root blob (the changelist grammar walk) + the count/head form

- THE WALK INSTRUMENT: Debugging/walk_996_records.py (the export section = the
  recursive-outer form; the content blocks = the 2.1 grammar; the root block's payload =
  the maps' container). The export parse fix: the outer = a recursive entry OR the
  128-bit null (NOT a length prefix); the FString = i32.
- THE ABILITY CATALOGUE COMPLETE (r53-G, the user pointed to Extracted/Exports): the
  pak contents = ALREADY EXTRACTED to D:/DEV/AOC/Extracted/Exports (the FModel JSONs +
  the .ueanim animations); 00_ABLT/<Class>/ = ALL classes with the full kits - Bard 114
  exports / Cleric 107 (Barrier/Beacon/BlessWeapon/CleansingWave... - the dbc = a slice!)
  / Fighter 52 / Mage 93 / Ranger 74 / Rogue 78 / Summoner 46 / Tank 77 = 642 rows; the
  catalogue = Debugging/output/dbc/abilities_by_class.tsv (the class/ability/stem) +
  ablt_exports_by_class.json; the names = the CM_[MF]_ABLT_/ABLT_<Class>_ prefixed stems;
  the trigger GUIDS = still the separate space (the 3 live-confirmed + the family mask -
  the derivation = the open dig); the skill ids (the progression space) = the dbc
  GetSkillPurchased expressions.
- THE R62 LIVE RUN + THE R62B BOUNDARY CORRECTION: the truncation LANDED (the window
  completed at 4812 bits, the SNA + Alignment/Ability/Stats all resolved, AND THE STAT
  FASTARRAYS READ CLEANLY - StatInt32InstRep [25/0] NumChanged 9 (IDs 17-25) +
  StatFloatArrayInstRep [3/0] NumChanged 1 (ID 3)) BUT the client still closed: the walk
  after the stats block read the NEXT block's header and the guid read hit the bunch end
  ("InternalLoadObject failed with archive error parsing NetGUID ... 0|0|0" ->
  ReadContentBlockHeader FAILED -> Closing connection). ROOT: the r62 cut at 4812 was 7
  bits INTO the map block's header - the canonical own-bit scan (the earlier merged scan
  used the PADDED initial 2808 bits, shifting everything 15) pins the map block at
  [type @4805..4807][guid 958|60|0x6EE87EE4 @4807..4935][stably/deleted @4935..4937]
  [class 0x4487050C8BBC876F @4937..5065][payload -> 6905], and the DELETE-958 block at
  [type @2004..2006][guid @2006][deleted=1 @2135]. The client's walk = the stats block
  ends EXACTLY at 4805, the type bits read, the guid read crosses 4812 = the error.
  R62B = LastBlockStartBit 4812 -> 4805 (the TRUE boundary: the r61 run read this header
  fine - only the payload's map read was the fatal). BUILD STAMP r62b; 16/16 targeted
  tests GREEN. EXPECT: the walk ends cleanly at the stats block's end, no disconnect,
  the client stays in-world with the stat records applied.
- THE R62 ROOT CAUSE + THE CLOSER TRUNCATION (the map block dropped): the IDA dig
  (ReceiveProperties_r sub_44E6570 -> the entry sub_44E4A40 -> the dispatch sub_44E0900
  -> the block caller sub_3F2F820) pinned the r61 crash exactly. The property-group walk
  = [1 prefix bit][SIP first-handle = 3 = ExperienceFastMap (1-based; CmdIndex 2 = 0-based)]
  [per changed property: raw16 (the new ArrayNum) + the reads][SIP next handle ... 0 = the
  clean end]; handles ascend, 0 closes the group (the log's ReadHandle = that chain value).
  The map property = a TYPE-0 parent cmd (cmd+28 = the cmd TYPE byte, not a custom flag):
  the dispatch (sub_44E0900) resizes the destination TArray via sub_1498120 ONLY when the
  iterator's +32 shadow-state ptr is non-null - and the entry fn (sub_44E4A40) provides it
  (a4+0x14) ONLY when the caller's a9&1 gate is set (sub_3F2F820: vtable1304(connection,
  component)); our fresh component + the gate off -> ArrayNum stays 0 -> v57 <= 0 with the
  count field nonzero -> "Array Property Improperly Terminated" (the error string's ONLY
  xref = sub_44E6570). THE CLASS HYPOTHESIS DEAD: the Dumper-7 dump = ExperienceFastMap
  (FMapFDesignDataObjectIdint64) lives on /Script/GameSystemsPlugin/LevelingComponent
  EXACTLY as we registered it (all 5 FastMaps = StructProperty CPF_Net 0x4010000100000020).
  THE GENUINE'S OWN STREAM PROVES THE PRE-EXISTING STATE: the window contains a DELETE-958
  block at merged bit 4804 (the genuine deleted its existing component) then the re-create
  at 4812 - a state our session never had (the component guid 958 fresh-unknown). THE FIX:
  the closer truncated at the last block's type bits (955-own bit 4812; the block = [type
  @7605 merged][SubGuid 958 @7607..7735][stably/deleted @7735-7737][ClassGuid @7737..7865]
  [SIP 1823][payload @7875..9698] - anchored by the guid scans). THE STAT EFFECTS SURVIVE:
  the +1.0f/-1.0f spell-effect records (r53-F) = at bits 4128-4640, INSIDE earlier blocks -
  only the XP/leveling map block is dropped. Gate AOC_CH77_FULL_CLOSER=1 = the verbatim
  6905-bit closer for diagnostics (default OFF = truncated). The emitted bunches: 4209 +
  4812 bits (was 4209 + 6905); the BUILD STAMP = r62; the tests = the probe + 16/16
  Ch77/Ability/ChainWindow GREEN (the closer bdb = 4812 asserted).
- NEXT (r63): the live test - trigger Quick Wit: EXPECT no loading-screen revert + the
  "map block dropped" AbilityReply line; check whether the bar/stats move (the +/-1.0f
  stat modifiers landing). The map block's proper fix stays queued (the pre-seed delivery
  of the component's initial state on the design channel BEFORE the trigger window, or the
  maps emitter in the 996-proven form).
- THE R61 LIVE RUN - THE LAST BLOCKER IS INSIDE THE FFMAP READ (r62 next): the class
  chain REGISTERED (RegisterNetGUIDFromPath: ObjectId 4937921067877173103 ->
  LevelingComponent, checksum 0) + the class LOADED + the component INSTANTIATED on the
  spawned pawn ("Instantiating sub-object. Class: LevelingComponent"; RegisterNetGUID_
  Client: 958 -> LevelingComponent_2147473610; the replicator created) - then
  "ReceiveProperties_r: Failed to receive property, Array Property Improperly Terminated
  - Property=ExperienceFastMap, Parent=2, CmdIndex=2, ReadHandle=35" -> "Replicator.
  ReceivedBunch failed. Closing connection"; the walk entered the payload at the node
  idx=3 (the prelude [magic=0][idx=3] - CmdIndex 2 = the FIRST read = the Experience
  map); the remap false-positive check = CLEAN (the archetype pattern 1x @128 only, the
  class guid 1x @4937 intact - the payload = the genuine's verbatim); THE NEXT: (a) the
  IDA dig on the FFMap's receive form (the ReceiveProperties_r array path for the FFMap
  type) + (b) the comparison against the ch3-996 map form (the SAME FFMap delivered via
  the PC root blob, which the client processes CLEANLY) - the difference between the two
  deliveries = the terminator expectation.
- THE R60 LIVE RUN - THE DESIGN RECORDS APPLYING (r61): the SNA COMPLETED (the actor
  586 spawned as PlayerPawn_C_2147473702, SetChannelActor ch77, the archetype remap
  WORKED), the components resolved (Alignment 592 / Ability 600 / Stats 602 OK; the
  InteractInfo 594 / BaseCharacterInfo 596 / CombatInfo 598 blocks dropped - the
  Default__PlayerPawn lacks them), AND THE STATS FASTARRAYS READ - StatInt32InstRep 9
  new elements (IDs 17-25) + StatFloatArrayInstRep 1 (ID 3) = THE GENUINE'S STAT
  RECORDS APPLYING LIVE; THE FATAL = the LAST block of the closer: [SubGuid 958]
  [stably=0][deleted=0][ClassGuid 0x4487050C8BBC876F|0|0][outer=actor][SIP 1823] -
  a DYNAMICALLY created sub-object whose 1823-bit payload = THE DESIGN MAPS (13
  design-id hits + the 0x6E7CF7 keyed records) = ULevelingComponent (the r53-D maps
  owner!); the class guid registered only in the genuine's join-phase bunches (the
  fixture: 6 byte-aligned hits, the same non-path form as the archetype) ->
  "Unable to read sub-object class" = FATAL; THE R61 FIX = the class chain appended
  to the initial's export section (count 6 -> 8: [the module outer][the leaf: the
  genuine's guid 0x4487050C8BBC876F -> "LevelingComponent" under
  /Script/GameSystemsPlugin], the r40-bind form); the initial grew 2793 -> 4209 bits;
  the emitted bunch verified [ch=77, open=True, init=True, bdb=4209].
- THE R59 LIVE RUN + THE R60 OPEN FIX: the client IN-WORLD + CONFIGURED (the user's
  calibration data: Str 24 / Dex 24 / Con 30 / Int 60 / Wis 36 / Men 30 + the quest
  "Welcome to Verra lvl 1" = the captured bard's design records applying) + THE PAWN
  WORLD NAMETAG NOW DISPLAYS THE CORRECT NAME (the user's report - the nametag fixed
  this run); the ch77 window still errored pre-SNA BUT THE LOG PINNED THE TRUE CAUSE:
  our v4 initial printed NO "bOpen Bunch" line and the client logged "OpenPacketId.
  First: -1" -> THE WRITER ONLY EMITS THE bOpen BIT INSIDE THE IsControl-GATED FIELD -
  the v4 emitter set IsControl=false (all our other open bunches set IsControl=true
  alongside BOpen=true; the genuine's header = 6.4 bytes vs our 6.1 = the missing
  open bits); R60 = the initial's IsControl=true (one line) + the test asserts
  bunch[0].IsOpen (the parse-back now shows open=True on the initial).
- THE ARCHETYPE IDENTIFIED + THE R59 REMAP SHIPPED: the ch77 SNA's archetype = the guid
  0x1CB486316E8BBB21 (sid=0 rnd=0, a STATIC CDO guid) - NOT 0x1C6D316E7CF7 (the r58b
  report carried a decimal-to-hex conversion error, corrected); the level = 0xE42F6A
  FE6AC5E219 = THE SAME level guid as the ch19 SNA (the consistency check); the
  archetype appears in the genuine fixture 11x byte-aligned - 6 join-phase packets
  (seq 14290/14335/14386/14395/14426/14432) each carrying it at rel ~41 in a
  NON-PATH form (no ASCII strings - the genuine's NPC-channel registration, not our
  replayable export form); the ch77 sub-object names (Alignment/InteractInfo/BaseChar
  acterInfo/Combat/Ability/Stats) = ALL PAWN COMPONENTS -> THE FIX = the remap to the
  live-proven Default__PlayerPawn_C (SpawnEmitters.PawnArchetypeObj 0x817231B97E0AE84B,
  registered eagerly every session by the warm-up + the ch4 open): the in-place 128-bit
  rewrite in the closer's content (the AppearanceChainEmitter.RemapGuid form); the level
  stays verbatim (the client resolves it from its own asset data - the ch19 proof);
  the test asserts the emitted closer's SNA archetype = the pawn CDO bit-exact; the
  actor guid 586 stays verbatim (the sub-objects 592-602 already registered under it).
- THE R58B LIVE RUN: THE WINDOW COMPLETED (the v4 headers accepted - our session seqs,
  "Completed Partial Bunch. Channel: 77" + the exports registered the 6 design sub-objects
  AlignmentComponent/InteractInfo/BaseCharacterInfo/CombatInfo/AbilityComponent/
  StatsComponent under the outer ObjectId 586, ZERO disconnects) BUT the process errored
  PRE-SNA: "Reliable bunch before channel was fully open... OpenPacketId.First: -1" +
  "Bunch.IsError() after ReceivedNextBunch" with NO SerializeNewActor START on ch77; the
  SNA itself = VALID (the full read: actor 586|60|1860730596 + the CLASS guid
  0x1C6D316E7CF7 (the LevelingComponent class, sid=0) + the level 0xE42F6AFE6AA6F9) -
  THE BLOCKER = the class guid UNREGISTERED client-side (the genuine registers it
  elsewhere; the fix = the class export entry in the reply PME - the next round);
  THE PREDICTION TRAP SHIPPED (the user's ask): the first press = the PREDICTED guid =
  the confirmed HIGH-32 minus 0x20000100 (the QW pair 0x3EF01A9D vs 0x1EF0199D) - the
  GetAbilityName trap: [guid + (0x20000100<<32)] names the ability -> " (Name - the
  client-predicted first press)"; the family fallback -> " (an unrecognized ability
  instance - likely a first-press prediction)"; the AbilityLabelTests = 9/9.
- THE R58 LIVE VERDICT + V4 SHIPPED (r58b): the reply FIRED on every trigger (the console
  confirmed; the ch77 bunches ARRIVED - "Bunch Create 77" + ZERO disconnects) BUT THE
  PARTIAL WINDOW PARKED: the client dropped the genuine's 954/955 seqs as "outdated"
  (every trigger's re-send = the same seqs) and "Completed Partial Bunch. Channel: 77"
  NEVER appeared - THE BASE-SEQ LAW (the r46-era lesson re-learned): the first reliable
  bunch on a NEW channel must carry the SESSION's base sequence, not the capture's;
  ALSO the new client finding: THE FIRST ABILITY PRESS ALWAYS CARRIES A PREDICTED guid
  (the user's catch: the first Quick Wit = 0x1EF0199DF10F73BC vs the subsequent
  0x3EF01A9DF10F73BC - the client-side prediction; the server reply = what adopts the
  confirmed guid; our reply fires on BOTH); V4 = the captured CONTENT bits (the 51/49-
  bit headers stripped) wrapped in OUR ActorBuilder headers with the session's
  NextReliableChSeq(77) + the ReliableDelivery (the resend-until-acked) - the packet-
  level parse-back verifies [ch=77, the session seqs, init/final, bdb 2793/6905, the
  pme flag, the open]; suite 487/0/5; the stamp = r58b.
- THE ABILITY REPLY EMITTER SHIPPED (r58, live-pending): the genuine's ch77 bunches
  extracted VERBATIM at the TRUE client-parsed starts (the K-sweep, self-test-verified):
  the seq 954 initial @pkt#235 K=872 = 2844 bits (a 51-bit header w/ the pme FLAG - the
  earlier "3,800-bit PME" = WRONG; the exports ride the CONTENT not the header!), the
  seq 955 final @pkt#236 K=151 = 6954 bits (the -1 legacy bias confirmed); the v1
  [38..] extraction = MISALIGNED (the 38 = the C->S outer law!) - the parse-back caught
  it (ch=28); Ch77ReplyProbe (the v3 bytes) + the ServerTriggerAbility detector wiring
  (the reply fires on the trigger print) + the gate AOC_SEND_ABILITY_REPLY (default ON)
  + Ch77ReplyProbeTests (the round-trip + the S->C parse-back: the seq/ch/init/final/bdb
  all verified); the first cut = VERBATIM (the captured records = the bard's = correct
  for the bard character); the per-archetype id swap = the refinement.
- THE CH77 SNA + THE ROOT BLOCK (r57): the merged region = [the SNA (the ACTOR =
  ObjectId 0x24A=586, sid 60, rnd 0x6EE87EE4 - the SESSION family; the SNA = the
  standard 487-bit form, reads CLEAN via SpawnHeaderReader)][the ACTOR-ROOT BLOCK
  payload 669 bits @505 (the prelude magic=0/idx=1 - the A1 form + THE NODE CHAIN =
  the design records = the 23 design-id hits!)][the second actor block 40 bits][...];
  the export section = in the bunch HEADER (the PME), not the content - the earlier
  "18 exports" read = misparsed; THE EMITTER FORM = REPLAY-THEN-ADAPT: the captured
  669-bit root payload VERBATIM + the swapped design ids/ranks - no per-ord type
  table needed for the first cut (the node-chain type table = the refinement).
- THE CH77 EXPORT FORM (r56): the paths = NOT [i32][ASCII] (the length-prefixed scan =
  ZERO hits - unlike the ch3/ch19 exports!) - the paths = FNAME-INDEXED (the UE net FName
  form = the index into the CLIENT's name table); the resolver = ClientLogs/
  fname_dictionary.json (the banked tool!); the next pass = the [guid][flags][FName]
  entry form with the dictionary decode.
- THE CH77 STRUCTURE (r55, the merged region dump Debugging/output/ch77_merged_954.bin):
  the ch77 first region (chSeq 954, 6,905 bits = the PARTIAL REASSEMBLY across the
  packets via PartialReassembler) = an ACTOR-OPEN bunch: [the export section (the SIP
  count = 18 - the design-record path registrations)][the content blocks]; the export
  entry form = partially decoded (the guid/flags/outer-chain parse = walks 4-5 entries
  then derails - one more form pass); the blocks after = the records. The ch77 = THE
  SAME open family as the ch3/ch19 (the exports + the blocks) = OUR EXISTING
  PackageMapExporter + the block writers apply - the reply emitter = the ch77 open +
  the delta records replayed with the swapped ids.
- THE CHANNEL PINNED (r54, TmpGameplayRecordDecode): the gameplay ability-state records
  ride CHANNEL 77 (a dedicated channel opened in the gameplay phase - the walker: ONE
  partial bunch per packet, 864 bytes, seq 955+); the content = the BIT-SHIFTED design
  ids (the byte-aligned scan = 0 hits - the ids sit at the non-byte-aligned bit offsets!):
  23 hits / 20 unique ids per packet = the character's design-record set (the
  stats/skills/effects); the ch77 = the reply emitter's TARGET channel (the activation
  records = the ch77 bunches replayed with the swapped ids/ranks).
- THE GAMEPLAY RECORD TYPES (r53-F, pkt#236 seq=14501): the design-id records =
  (a) the FLOAT STAT MODIFIERS: [pre32 = the consecutive index 24/25][the stat design
  id 64][the float 32] - 0x3F800000 (+1.0f) and 0xBF800000 (-1.0f) = THE SPELL EFFECT
  DELTAS (the buff applied/removed) = the activation records, in the capture; (b) the
  152-bit-stride keyed records (the shared 24-bit pre 0x6E7CF7 + the consecutive-family
  design ids 0x5429E4B16ED5xxxx) = the Experience/map deltas; (c) the int records
  (the pre32 = 0/2/3, the post32 = the small values); the reply emitter's templates =
  THESE record forms (the next session: the per-record-type decode + the channel/bunch
  mapping + the replay-then-adapt emitter).
- THE CAPTURE SATURATION (r53-E, the user's insight: "if there's a spell activation,
  it's going to be in the capture"): the design-id family (the 0x5429E4xx top bits) =
  27,249 bit-level hits across 10,555 fixture packets - select 17,856 / spawn 1,381 /
  GAMEPLAY 8,012; the gameplay packets carry the RECURRING stable ids (the character's
  design records) + the ability-state updates = the spell-activation/cooldown records =
  IN THE FIXTURE, keyed by the design ids (NOT the F10F73BC instance guids - that search
  was the wrong family!); the reply emitter's template = extractable from the
  gameplay-phase packets (the next-session dig: the ability-state record framing around
  the recurring ids).
- THE MAPS IDENTIFIED (r53-D, the SDK pin): the maps = ULevelingComponent's net
  properties (the PC's own sub-object, in PcComponentScriptPaths!): ExperienceFastMap
  (int64) / SkillPointFastMap (UINT16 = the type-A group - the 16-bit values!) /
  ExperienceDebtFastMap (int64) / LevelingCertificationsFastMap (int64) /
  SkillTreePurchasesFastMap (FPurchasedSkillRanks = the type-B group - the 0/32-bit
  values); the component's net chain (the jsonl, the CHAIN order - the Dumper-7 props =
  NOT alphabetized, the ordinal source!): bReplicates/bIsActive/the 5 maps; the maps ride
  in the PC's flattened RepLayout gap [98..1025) (the 927-entry sub-object region); the
  computed ords ~102-106 (the ActionResponse = 2 net fields first); the head region =
  zeros before the first key - the framing = the emitter's UE-standard [count][pairs]
  form, the live run = the arbiter, the r36b probe = the ord fallback.
- THE MAP CHAIN (r53-C): the first map = 16 entries chained exactly (6x type-A prefix
  01100101... with the 16-bit values + 10x type-B prefix 00110111... with the 0/32-bit
  values), ending ~bit 11238; the map = the purchased-skill ranks (the Quick Wit id = the
  first A entry); a SECOND map follows in the payload tail (the same B-prefix, the
  ~368-bit strides = the big-value entries = the design-data records proper); the head
  count form = NOT decoded offline (the candidates don't fit) - the emitter uses the UE
  standard [count][pairs] form (our writer + the client parser match by construction;
  the live run = the arbiter); the map node's ordinal = the IDA dig or the r36b probe
  (the emitter's blocker).
- THE ROOT-BLOB WALK (the follow-up): the block = hdr@3591=[11] (hasRep+actor), the
  SIP plen@3593=9544, the payload=[3609..13153]; the prelude = [magic=0][SIP firstDataNodeIdx=5]
  (the A1 = the idx 1, this = 5 - the changelist's entry point into the class's data-node
  chain); the node chain = [SIP ord][the field's serialization]... until the ord=0 terminator
  (the r53-era root-chain grammar); the maps = the big nodes deep in the chain (the first
  map key @8758); the head/count form = the emitter-work detail (our writer's own map form
  = the reference the client parses).
- THE ARCHETYPE DELIVERY SPEC (the working model): the per-archetype difference = THE
  MAP ENTRIES (the skill ids + the ranks + the design references); the client resolves
  its abilities/stats from these + the archetype id. The bard's map = the capture; the
  other archetypes' ids = the dbc GetSkillPurchased expressions (the per-class skill
  node ids - extractable).

### 2026-11-08 - round 63 (THE GOVERNANCE RATCHET + THE r62b CALIBRATION VERDICT): (1) THE CALIBRATION RUN (user, 06:24 UTC, AOC.log): the r62b truncation FRAMING WORKED - "Completed Partial Bunch. Channel: 77 ChSequence: 235. NumBits Total: 4805", the SNA resolved (SetChannelActor 77 -> PlayerPawn_C_2147473631), AND THE STAT RECORDS APPLIED LIVE (StatInt32InstRep [25/0] 9 new IDs 17-25 + StatFloatArrayInstRep [3/0] 1 new) - then the run still FATAL'd on the NEXT unowned state: the closer's blocks reference the captured components 594/596/598 (InteractInfo/BaseCharacterInfo/CombatInfo) under their CAPTURED checksums; the client recomputes over its fresh Default__PlayerPawn_C components -> "GetObjectFromNetGUID: Network checksum mismatch ... InteractInfo, 3806965137, 3257521646" (the exact numbers of the 2026-08-25 law) -> NetChecksumMismatch -> connection close -> character select. THE ADAPTATION PATH IS DECLARED DEAD (archetype r59 -> class r61 -> map-gate r62 -> checksums r63: every layer reveals the next); AOC_SEND_ABILITY_REPLY default flipped OFF (restores the stable in-world path); REPLACEMENT = G2 (the generative ch77 emitter, docs/archive/PLAN - Generative Emission Conversion.md). (2) THE RATCHET: EmissionProvenance v2 (region-keyed per-region scoreboard lines + total), ConversionLedger.cs (the declared debt inventory, default-path 536,875 measured, baseline constant) + ConversionLedgerTests.cs - the repo's FIRST source-scanning tests: completeness (every capture array declared; stale entries fail), NO-GROWTH ratchet, tag-coverage (probe-copying files must tag; stale proxy-exemptions fail). The audit found the metric's own holes: Ch77ReplyEmitter + the login-response values shipped untagged since r58 (now tagged). NOTE: the rung-2 morph slice was verified to ALREADY count as captured (AppearanceChainEmitter.cs:279-298 carves only the generated head/bind/name bits) - an explorer claim to the contrary was checked and refuted. (3) G1a DELETIONS: StatArrayWriteEmitter+Probe (the r36b-dead route; stats land via ch77 per the calibration), AppearanceGenuinePayloadProbe + AOC_SEND_APPEARANCE_GENUINE route (v31/v32 trace relic), NameUpdateBunch V1+KPrefix (the r50-law fatal form; V2 stays gated), enum entries removed; PawnSpawnTemplate flagged by the ratchet and declared (test-only doc blobs - move or delete). (4) G1b PARTIAL: ClientSetTime DECODED + made generative - the SDK signature (GameSystemsPlugin_classes.hpp:15066) + the fixture pin the form [1-bit raw][f64 NewGameTime][1-bit raw][f64 NewSynchronizedTime] = 130 bits (fixture: 174,944,068.07 / 15,061,647.01); now built from the session clock x GameTimeScalar 6.0. The h69 3,449b blob is signature-pinned (ClientUpdateMultipleLevelsStreamingStatusCompressed(const TArray<uint8>&) - a compressed level-status codec; decode entry = the client handler) and the camera 18b is an FName (engine signature; packed-index candidate 1331 unresolved) - both stay declared captured debt (baseline now 536,745). (5) G1c RE-TIMED to G4 with evidence: the probe's own header shows 985 = the ClientReceiveStoragePayload RPC (inventory - needs the G4 storage model) and 986 = undetermined; only 984 (67b NetDormancy) is trivially generative - no half-decoded conversion shipped. Suite: ConversionLedger 7/7, DocTests 9/9. (6) LIVE RUN #2 CONFIRMED (2026-11-08, stamp r63 verified): the stable in-world path is RESTORED - clean AOC.log, zero checksum/ReceivedBunch failures, no revert; the only wire error remains the known pre-existing ch3 pInit alignment (BitsLeft=545, deferred since r44, survived). G2 (the generative ch77 design-channel emitter, archive/PLAN - Generative Emission Conversion.md) is the active frontier.

### 2026-11-08 - round 64 (G2 STEP 1 - THE DESIGN-MAP ENTRY GRAMMAR PINNED): the shared `MapEntryWriter` primitive LANDED (`src/Aoc.GameServer/Protocol/Emit/MapEntryWriter.cs` + `MapEntryWriterTests` 6/6). The r53 entry form re-derived from the fixture bits (`Debugging/extract_map_prefixes_g2.py`): the 16 bard window-B entries CHAIN EXACTLY over 2,480 bits as `[guid 64 raw LSB-first][73-bit group prefix][0/16/32-bit tail]` (widths 137/153/169; no inter-entry framing). THE FULL 73-BIT CONSTANTS (grammar per the boundary - zero variance 16/16): group A (16-bit skill rank) low64 = 0x04224F3ACCDD26A6, group B (key-only/32-bit purchase) low64 = 0x434767EE0D8559EC; both groups' top 9 bits = 0x001 (the prefix = [TypeId low64][1-bit flag=1][8 zero bits]). GEOMETRY CORRECTION: in the canonical BIT-CONTIGUOUS window the chain rides bits 8751-11231 - the r53-era 8758/11238 were byte-boundary artifacts (the 1,449-bit 993 pInit pads 7 bits in a byte-joined stream). The bard table is pinned in the test (entry 0 = Quick Wit 0x5429E4BFDB512A84 rank 1; B32 values 2/3/4/5/6 + 41366136 = the G2.2 semantic dig; the interleaved A/B order is the fixture's own). Tests use the reader-direction oracle (walk the capture, rebuild with our writers, bit-exact over the whole region); the ConversionLedger ratchet untouched (no new capture arrays, debt steady at 536,745). NEXT (G2.2): decode the table to a semantic per-archetype C# model (skill ids from the dbc GetSkillPurchased expressions); then the channel-open emitter behind `AOC_CH77_GENERATIVE` with the three live-probe framing blockers (root-blob record framing, map-node ordinal ~102-106, fresh-component initial-write acceptance). G2.2 SAME DAY (SEMANTICS CRACKED): the 73-bit prefix low64 = the design-data TABLE type id - CONFIRMED from the
CacheDB inline reference form `$#<typeId>:<objectId>$` in every GetSkillPurchased guard expression:
297887639323616934 = 0x04224F3ACCDD26A6 = the Skill table, 4847957796014348780 = 0x434767EE0D8559EC = the
SkillRank table; an entry = FDesignDataObjectId{ObjectId, TypeId} + the map value, the [1][8 zeros] = the FName
tail (name none on the wire, the client resolves by id). Group A = SkillPointFastMap (skill id -> points),
group B = SkillTreePurchasesFastMap (tree-node id -> per-node value; key-only = the purchased flag). ALL 16
bard rows NAMED from the design-data cache - Quick Wit 1, Mining/Herbalism/Lumberjacking 1, Hunting/Fishing 3,
the five *_SurveyPylon nodes (3/4/5 + two key-only), Destiny_Novice_Gathering_01 41366136, + 4 unnamed
Weapon-tree binary nodes (no name record exists; values kept opaquely) - the semantic state model + tests
landed: src/Aoc.GameServer/World/LevelingDesignMaps.cs + LevelingDesignMapsTests 3/3 (model->wire projection
bit-exact against the capture). ARCHITECTURAL FINDING: a bit-level scan of the ch77 954-open region + BOTH
Ch77ReplyProbe blobs found ZERO A/B map entries - the design maps ride ONLY the ch3 window-B root blob;
MapEntryWriter's consumer is G4 (window-B rebuild), and the ch77 open/closer records (the 669-bit root block,
the r53-F effect records, the r62-domain FFMap deltas) use their own grammar = the dig EXECUTED in round 65 below (the r53-F effect records proved to be the
PRESS-reply family, NOT the open window - see round 65).

### 2026-11-08 - round 65 (G2 STEP 2a - THE ch77 WINDOW TOPOLOGY DECODED): the design-actor channel is
fully mapped (`Debugging/g23_ch77_topology.py` + `src/Aoc.GameServer.Tests/TmpCh77CloserDecode.cs`, green). The
genuine window (Initial 2793 || Final 6905 = 9698 bits, ONE content-block stream walked across the fragment cut
- the client's r62b live proof) = owner actor **586** + a **component set** created in the initial (**594, 596,
598, 600, 602**, each header referencing outer 586) + the terminal **958 ULevelingComponent** (class guid
**0x4487050C8BBC876F**, outer bit=1=channel actor, payload SIP=1823 ending EXACTLY at 9698=EOF, bit-verified
independently of the reader) + a **DELETE-958** marker. All ids ServerId 60 / Randomizer 0x6EE87EE4 (the genuine
session - OUR mints in the generative path). The **602 stat-component** delta (payload SIP=1563, 6035..7598) is
the block whose FastArrays applied LIVE at r62b (StatInt32 InstRep NumChanged 9). TWO DECISIVE FINDINGS: (1) a
bit-scan of the WHOLE window finds **ZERO** MapEntryWriter-form A/B design-map entries - the ch77
LevelingComponent map is a DIFFERENT representation from the window-B root-blob maps, so `MapEntryWriter` is a
**G4** asset, confirmed; (2) the component **class guids ride as SIP INDICES** into the export section (the
client `SerializeObject` known-object form), NOT 128-bit - this is exactly why the `forceUnconditionalGuid`
walk desyncs on the INITIAL creations (fixed-128 skip misaligns); the two tail blocks re-align because their
payload SIPs self-describe. **G2 SPLITS into 2b** (the world-entry OPEN - SNA 586 + component creations +
initial state; the per-component payload interior = property changelist + the FFMap resize-gate initial-write
form, the r62 sub_1498120/sub_44E4A40 a9&1 IDA path, = the remaining blocker, shared with G4's map-node ordinal)
and **2c** (the per-press REPLY = a separate delta bunch on ch77 carrying the r53-F effect records
[pre32][stat design id 64][float 32] - that record form LOOKS decoded but see the G2.4 correction below). No emitter code changed (ratchet steady 536,745; suites green).

**G2.4 CORRECTION (same day, 2026-11-08): 2c is NOT self-contained and cannot ship before 2b.** Reopened to
build the 2c per-press emitter, but a bit-scan of the window found only FIVE ±1.0f floats, four at a STRIDE
OF 128 (6921/7049/7177/7305; 5th @7835) - the r53-F effect records are FastArray delta ELEMENTS (128-bit
[u32 key][u64 obj][u32 val]) INSIDE component 602's property payload, keyed by the consecutive stat index
(element keys 22/23/24/25), NOT a standalone bunch. So a per-press stat write is a DELTA ONTO 602 and only
resolves on an ALREADY-OPEN ch77 (the 2b dependency; else NOT_IN_CACHE/ContentBlockFail - the replay-killer
class). Worse, 602's payload CONTAINER starts with a [0] bit (not the r62 [1] property-group form) and the
walk desynced - the SAME undecoded-container blocker as 2b. There is no clean offline 2c; the property-group
container (sub_44E6570/sub_44E4A40/sub_44E0900, live bytes) is the single blocker for BOTH 2b and 2c. I had
conflated 'the element bit-shape is recognizable in a raw scan' with 'the container is decoded' - corrected.
NEXT REAL UNIT = 2b's stat-only sub-piece (open + 602 + one stat-array write), gated on that IDA/live-probe
decode. Docs corrected (plan G2 items 2-4 + the TOPOLOGY note); no emitter code touched; suites still green.
### 2026-11-08 - round 66 (G4 STEP 1 - THE ch3 CONFIG WINDOWS WALK + WINDOW B'S MAP HOST): the
window-level oracle for the generative rebuild LANDED (`src/Aoc.GameServer.Tests/PlayerConfigWindowWalkTests.cs`
3/3 + the `TmpWindowBGeometry` scratch). Both config windows reassembled bit-contiguous, the pInit inline
export section PARSED (ANSI paths - NOT the ch77 FName-indexed form), content-block stream walked EXACTLY to
the last bit with `ContentBlockReader`: window A (960-964) = 26,842b, exports@1009, 3 blocks; window B
(993-996) = 23,271b, exports@1449, **3 blocks**: [ActorRootRepLayout PC root 1449..3001][DynamicSubObject
XPTracker=10341578 3001..11199 - the ULevelingComponent instance (r53-D maps SkillPointFastMap +
SkillTreePurchasesFastMap), payload 3148..11199 ENDS with the design-map chain][DynamicSubObject
QuestConsumerComponent=10341534 11199..23271]. **THE DELIVERY-SURFACE FINDING**: the design maps ride the
LEVELING COMPONENT'S OWN object-channel block (instance name "XPTracker" exported in the pInit) - the SAME
surface as the G2 ch77 closer - a cleaner initial-write (creation + full FFMap state in one block), NOT the
r53 "PC root-blob node" model. The XPTracker head = the universal [0][SIP(ord)] root walk-chain (E-B/Phase-A,
ordinal ~25); the map-node visit ordinal + the FFMap initial-write framing = the remaining live-probe/IDA
blocker (shared with G2 item 4). **BOUNDARY FIX (corrects round 65 / G2.1)**: `ReadChain` had no region bound,
so its width disambiguator read 169 bits at the payload edge and fabricated entry 16 (`Destiny_Novice_
Gathering_01`) as a 32-bit value `41366136 = 10341534 << 2` = literally the NEXT block's header (2 type bits +
the QuestConsumer sub-guid low30). Entry 16 is KEY-ONLY; the true chain = 6 A + 5 B32 + 5 key-only = **2,448
bits ending flush at 11199** (the payload end), NOT 11231. `MapEntryWriter.ReadChain` now takes the region end
+ applies the REGION-END LAW; the fixture row (LevelingDesignMaps) + all geometry consts updated + a
`TrailingKeyOnly_TheRegionEndLaw` regression asserts the << identity. No emitter change (the default path is
still the r34 splice); `ConversionLedgerTests` debt steady at 536,745.
(SAME ROUND - WINDOW A + the offline-branch verdict): window A (960-964) is likewise a clean 3-block stream
(`TmpWindowAGeometry` + `PlayerConfigWindowWalkTests.WindowA` asserts it): [exports 0..1009, 2 entries]
[ActorRootRepLayout PC root 1009..1850 (head [0][SIP(ord=51)])][DynamicSubObject QuestConsumerComponent=
10341534 1850..26366 (payload 24,361b = the objective array)][StablyNamedSubObject 10341536 26366..26842] -
the QuestConsumer is the SAME object window B registers. **UNIFIED BLOCKER**: both windows' map/objective
arrays are walk-chain [0][SIP(ord)] payloads whose value widths need the FFMap/SerializeItem framing = the
SAME r47 Phase-A walker head decode (sub_44E6570/sub_44E4A40/sub_44E6B90 + the FFMap initial-write) that
gates G2-2b. G4 window A + window B + G2 ch77-2b collapse to ONE IDA task. **PER-ARCHETYPE IS OFFLINE-
UNAVAILABLE** (verified 2026-11-08, did NOT fabricate): the bard's class-specific rows (Quick Wit + weapon/
destiny tree nodes) key on Skill/SkillRank tree ObjectIds whose per-class config lives in the SERVER-side
design_data SQL DB, not the shipped client dbc (records.tsv / ablt_exports_by_class.json give export STEMS
only, no 0x5429 map-key link); the gathering rows are class-independent. So other-archetype seed tables
cannot be derived offline without inventing ids - deferred to server-side config or a per-class live capture.
The offline G4 branch is now exhausted to the block level; the next real unit is the shared IDA head dig.

### 2026-11-08 - round 67 (THE IDA HEAD DIG - THE CONTAINER BLOCKER PARTLY DISSOLVES, REDIRECTED):
opened `AOCClient-Win64-Shipping.exe.i64` (hexrays; the prior-round addresses sub_44E6570/44E4A40/44E0900/
44E6B90/44E4620 + sub_44ECCC0/44EC2A0 are ALL INTACT = the IDB matches this build, contrary to the stale-IDB
worry). DECOMPILED sub_44E6B90 (0xe74) + sub_44E0900 + sub_1498120. VERDICT: the 'single opaque property-group
container to crack' model is WRONG. (1) sub_44E6B90 + sub_44E0900 are the RepLayout APPLY/MIRROR path
(memcpy + virtual CopyValueComplete vtable+240 + a dirty-mark call), NOT bitstream readers. (2) The wire
value width is a VIRTUAL FProperty::SerializeItem (vtable+200) - each FProperty class supplies its own, so
there is NO single width dispatch table to lift. (3) sub_1498120 = Set::AddUnique (find-or-append, grow via
sub_131EC90) = the server-side dirty/notify list - NOT the FFMap wire terminator (CORRECTS the r61
'FFMap resize-gate sub_1498120' attribution). (4) sub_44E6B90's type-byte switch gives the DELTA compare
widths: 6/0x15=byte, 4=float, 5/9=i32, 7/0x14=i64, 8/0x19=objref(GetObject v+512), 0xA/B/D/10/11/12=FVector
(3 doubles), 0xC/0xE/0xF/0x13=custom, 2/3/0x16/0x18=struct/array/map (v+184). CONSEQUENCE: generative
window-A/window-B/ch77-2b head emission is an SDK-GROUNDED AUTHORING task (walk the Dumper-7 flattened
property order - the r53-D ordinal source - emitting each value with the serializers we ALREADY have:
scalars, 128-bit objref, FVector, FastArray 106/106, MapEntryWriter), arbitrated offline by exact-
consumption vs our capture; only the exact per-instance VISIT SET needs one live run, not the encoding.
The 5,603-bit XPTracker head is the OTHER ULevelingComponent FFMaps (Experience/Debt/Certifications) as
FastArray bulk writes = the next decode target. No code touched (docs only); suites unchanged (GameServer
511/5/516, DocTests 9/9). Plan doc G4 item 3 updated with the full verdict.

### 2026-11-09 - round 68 (THE MAP-NODE-ORDINAL CAPTURE SET AUTHORED - the emitter's last unknown is
now a one-run read): runtime-located the data. The ULevelingComponent (XPTracker) FastMap walk ordinals
are FRepLayout field-space HANDLES, assigned by the segment builder sub_1637460 at 0x1637813 ([rbx+8]=the
assigned handle, [r12+8]=the property FName) and consumed on the wire by ReadPropertyChangeHeader
sub_3F2DC60 (handle @0x3F2E0A6 [rbp+0x77]; payloadBits + resolved FProperty* @0x3F2E2D4 r15). AUTHORED
`Debugging/x64_bp_setup_v55_leveling_ordinal.dd64` (4 log-only BPs; module-relative so no rebase; oldbytes
from the round-45 proven field-space dump guard against a stale-RVA mis-hit) + a README. The read is
NAME-FREE (the on-disk ClientLogs/fname_dictionary.json is a sparse subset, no *FastMap entries): the wire
handle whose payload spans the known 2,448-bit design-map chain IS the map-node ordinal. NOT the r34
WALK-MATCH sub_44E65EC (never fired). World entry alone builds the component field space - one capture,
then G4 window-B's sparse XPTracker emit is fully determined. No client run performed (user-driven); no
code changed. DocTests 9/9.


### 2026-11-09 - round 69 (THE V55 CAPTURE RUNS - THE MAP-NODE ORDINAL IS 6, THE STREAM GRAMMAR
CONFIRMS, THE EMITTER IS UNBLOCKED): the user ran the v55 set (all 4 BPs fired, zero oldbytes
rejections; ClientLogs/x64dbg_TraceExecLogger_v55_leveling_ordinal.txt) - every prediction of the
name-free recipe landed. THE CAPTURE DECODES: (1) BUILDER NODE == WIRE HEAD POINTER per component -
the MAP-B1 builder group for the XPTracker is node 0x...73410, exactly the head= logged by MAP-A when
its block parses (identity proven at runtime, not inferred): ULevelingComponent built FIVE replicated
handles 2..6 = its five Net *FastMap members IN SDK DECLARATION ORDER - Experience=2, SkillPoint=3,
ExperienceDebt=4, LevelingCertifications=5, **SkillTreePurchases=6 = THE MAP-NODE ORDINAL** (MAP-H 6 +
MAP-P 2609 @ the chain's pos, flush at the 8051-bit payload end - the 2,448-bit chain inside it).
(2) The DynamicSubObject payload IS the PostV3PropertyStream grammar: [SerializeInt(handle, bound)]
[SIP(payloadBits)][payload] x n, NO terminator, ends flush - every captured width reproduces at bound
13 (2->4b, 3->4b, 4->4b, 5->3b, 6->3b); the "3-bit gaps" from the r66 walk were the next entry's
handles all along. (3) THE FFMap DELTA HEADER (G4 fact (b)): [u32 AllocCount][u64 0][u32 NumChanged]
[1b][u32] then elements - h6 SkillTreePurchases = 25/0/12/0/1 landing EXACTLY on chain @8751; h2
Experience = 3/0/0+1b=1 (cleared-empty map); h5 Certifications = 89/0/44/0 + 22x233b records - the
r67 "233-stride XP ledger" is IDENTIFIED as LevelingCertifications, CONFIRMING the r67 head-decode
(the head = the character's own h2+h5 FFMap state). (4) QuestConsumer likewise (builder node == wire
head, 7 handles 2..8): window A payload = [h2:5643][h3:11905][h4:6753], window B = [h3:11905] flush
(h3 = the objective array; the class is ABSENT from the on-disk SDK dump - runtime counts authoritative).
Also cross-verified against known state: h69/3449 + SetTime 260 login writes + the PC field-space
start=1025 all appear in the same trace. DURABLE: two new walk Facts (PlayerConfigWindowWalkTests)
assert the ordinal stream + the h6 header + the flush; TmpXpTrackerStream scratch kept as the decode
record. Suite 517/5/522 + DocTests 9/9. CONSEQUENCE: the window-B generative XPTracker write is FULLY
DETERMINED - [SerializeInt(6,13)][SIP(len)][25/0/12/0/1 + our LevelingDesignMaps chain] - sparse for a
fresh bard (skips h2/h5; r47 sparse-precedent says the client tolerates it - the live run confirms).
EMITTER SHIPPED OFFLINE IN THIS ROUND: src/Aoc.GameServer/Protocol/Emit/LevelingComponentEmitter.cs (the
full DynamicSubObject block generator WriteXpTrackerBlock + FFMap delta-header writer + named-grant
constants 25/12/1) with LevelingComponentEmitterTests (3 green): exact-consumption parse back through the
production ContentBlockReader (block 147+2,628b, h6 entry 3+16+2,609 parity), single flush entry at
ordinal 6, and the rendered bard map payload BIT-EXACT vs capture bits 8590..11199 (reader-side oracle =
the canonical conversion pattern). Suite now 520/5/525. Default path unchanged, no capture shipped.
Next: gated PlayerConfigEmitter integration (swap the 8,198b captured XPTracker block for the 2,775b
generative one + re-fragment to valid bunches per the probe-framing + 7,616b-cap laws, session-remapped
XPTracker guid) -> ONE confirming live run.


### 2026-11-09 - round 70 (WINDOW B GO GENERATIVE-BEHIND-THE-GATE: THE XPTRACKER SWAP + RE-FRAGMENT
SHIPS, DEFAULT OFF): PlayerConfigEmitter gains the gated path (AOC_WINDOW_B_GENERATIVE, default OFF =
byte-identical replay, instant rollback). ReplaceWindowBWithGenerativeBlock splices the generative
XPTracker DynamicSubObject block (2,775b: 147 hdr + sparse [SerializeInt(6,13)][SIP(2609)] +
25/0/12/0/1 header + the 16-row LevelingDesignMaps chain) for the captured 8,198b block at merged bits
3001..11199, and RE-FRAGMENTS window B to [1449 pInit w/exports][7616][7616][1167 final] (the MTU cap +
the captured 993/994/996 flag trio cloned per role; the per-fragment remap loop is a no-op inside the
generative region). Provenance is split honestly per fragment (captured 15,073 + generative 2,775). The
XPTracker block references (10341578, srv 60, rnd 0x6EE87EE4) = the id the window's OWN pInit export
section registers (never remapped - MINT-law analogue: reference the registration, do not re-derive).
INTEGRATION ARBITRATION (offline, gate-path test): the swapped stream walks through the PRODUCTION
readers exact to the last bit (17,848b: exports@1449 + PC root + [Dynamic 10341578 stably payload 2628]
+ QuestConsumer 10341534 payload 11925), the middle block re-reads as ONE flush entry at ordinal 6 with
the delta header + 16-entry chain flush, and head+tail are BIT-EXACT vs the capture. Two bugs caught by
the test en route: a tail-mapping sign error and the stamp/interpolation syntax slips (test-first paid
off before a single byte hit a socket). Suite 521/5/525->521/526 + DocTests 9/9 + host builds (stamp
r70 - RESTART the host and check the [HOST] line before the next live run). The sequencer logs
windowB=GENERATIVE|spliced. REMAINING: (1) the user-driven confirming live run (sparse-skip tolerance +
the skill/UI state), then flip per policy; (2) converting the still-spliced head (pInit exports + PC
root 1,552b) and the QuestConsumer objective array (11,925b, ordinals 2/3/4 now known) - each further
shrinks ledger entry G4. 
LIVE PROOF r70 (same day, the user's run, ClientLogs/AOC.log 04:52-04:54): CLEAN PASS. The client
registered the XPTracker path guid (ObjectId 10341578 - "XPTracker has network checksum 58091985"),
InternalLoadObject loaded the LevelingComponent under our PC, CreateReplicator ran, and THE DECISIVE
LINE: "FastArrayDeltaSerialize for FDesignDataObjectIdFPurchasedSkillRanksMapElement - Reading" - the
client's OWN SkillTreePurchasesFastMap delta deserializer consumed the generated 25/0/12/0/1 + 16-entry
chain from our sparse write (the element-type name independently CONFIRMS the FFMap delta = FastArray
delta grammar). NO Improperly-Terminated/checksum/payload errors; in-world stable; error profile
IDENTICAL to the pre-change baseline (the 6 errors = 2 ICS-tether + 2 audio-ZOI noise + the single KNOWN
BitsLeft=545 ch3 pInit residual, present since before r63; the "outdated bunch" lines = benign duplicate
retransmits per the baked-seq law). THE SPARSE SKIP (no Experience/Certification writes) is TOLERATED -
the r47 precedent held. FLIPPED DEFAULT ON (r70b, stamp text updated); rollback = AOC_WINDOW_B_GENERATIVE 0.
Measured default-path captured debt DROPS 536,745 -> 528,547 (-8,198 - the first ledger reduction on the
ch3-config region since the ratchet shipped; ratchet ceiling unchanged, may only shrink).
Committed as scheduled: r63 a1f845f, r64-66 310e1b5, r67-70b 00b8985; round 71 UNCOMMITTED.

### 2026-11-09 - round 71 (BOTH CONFIG WINDOWS GO GENERATIVE: THE QUESTCONSUMER SPARSE + THE
PINIT EXPORTS WITH MINTED IDS AND CLIENT-VERIFIED CHECKSUMS): the r70 conversion completes across
the whole ch3 config pair. DECODE (offline, TmpQuestConsumerHeadDecode): the wB pInit export
section = 3 entries [guid][flags=7 path+NoLoad+checksum][outer flags=6 no-path][ANSI path]
[class checksum] - CollisionCylinder(outer=PAWN, 3094778671)/XPTracker(outer=PC, 58091985)/
QuestConsumerComponent(outer=PC, 11800912); wA = 2 entries QuestConsumer + 'FTUE Component'
(852285457). ALL FOUR checksums cross-verify against the client's own log lines ("X has network
checksum N", AOC.log r70/r71) - build-pinned grammar constants under the r63 NetChecksum law, and
our existing PackageMapExporter.WriteExportSection reproduces the captured table SIZES bit-exact
(33+480+416+520 = 1,449 / 33+520+456 = 1,009). The QuestConsumer h3 = the client-named FastArray
("FastArrayDeltaSerialize for ObjectiveMarkerItem") header [u32 alloc=129][u32 num=64][u32
changed=64][1b=0][u32=1] + 11,744b of VARIABLE-width elements (183.5b avg - the captured
character's 64 map markers; wA h2 5643b/h4 6753b = the quest-instance arrays, alloc 3/changed 2
and 7/2). Fresh character = zero quests, zero markers: the r47 sparse law says write NOTHING ->
QuestComponentEmitter emits the SPARSE registration block (139b: hdr + SIP(0), DynamicSubObject
stably=1, client instantiates + CreateReplicators and keeps CDO-empty state) in BOTH windows; the
captured FTUE block keeps its 329b payload under a fresh [1][0] header (scan: payload and both
root chains carry NO XPTracker/QC/FTUE id references; wB root references the pawn x3 - existing
remap - and CollisionCylinder x1 @bit 1651 - remapped in-swap). HEAD DECODE: the root is NOT a
length-framed stream (no SerializeInt bound 13..8192 tiles 1,534b; v55 MAP-H never fires on it -
the ActorRoot initial-state path is the r47 walk-chain driver sub_44E4A40/sub_44E6570/sub_44E6B90)
- anchors: [flag0][SIP 9][pawn guid@1476]...[SIP 53][design-name FString@2873][SIP 0] flush; the
visit table is runtime-side, the v56 BP dig closes it (Debugging/x64_bp_setup_v56_pcroot_chain.dd64
+ README). ReplaceWindowBWithGenerativeBlock BECOMES ReplaceWindowsWithGenerativeBlock(fragments,
sessionPawn, sessionPc): component ids MINTED via DeriveComponentObjId salts 300-303 (export entry
== block header triple, windows fully self-register + self-reference; the captured ids
10341578/58/34/36 + the window randomizer 1860730596 are GONE from the wire); streams re-fragment
wA [1009][1456] = 2,465b (from 26,842) and wB [1449][4466] = 5,915b (from 23,271), r39 export-
boundary split + 7,616 MTU cap + captured flag trio per role. Nine fragments become FOUR.
Arbitration: both converted streams walk the PRODUCTION readers exact to the last bit (wB: root +
[minted XP 2,628 payload, ord-6 flush, 16-row chain] + [minted QC 0]; wA: root + [minted QC 0] +
[minted FTUE 329]); kept regions bit-exact vs capture modulo the in-swap cylinder remap; a
BuildCh3-level test asserts ZERO captured triples (components + pawn + PC) and the same-length
design-name rewrite survive on every emitted bunch. Provenance: generative 5,658 of 8,380 window
bits; the measured default-path captured debt ~528,547 -> ~489,354 (the ch3-config region:
50,113 -> 2,722 kept-captured = both PC-root chains + the FTUE payload). Suite 527/5/532 +
DocTests 9/9 + Protocol 154/154; stamp r71 (RESTART the host, check the [HOST] line). SAME GATE
(AOC_WINDOW_B_GENERATIVE, default ON; 0 = the full captured replay) - the r70 stage already
carried the live-proof obligation for the shared mechanics (sparse sub-object writes +
re-fragmentation); the NEW live obligations this round adds: the minted-id path registration
(RegisterNetGUIDFromPath under our session ids + our checksum values), the empty-payload QC block
tolerance, and the FTUE header swap - the confirming run is next.
LIVE PROOF r71 (2026-11-10T17:37 run, user - CLEAN): all THREE new obligations verified by the client's own
lines - RegisterNetGUIDFromPath_Client bound QuestConsumerComponent(5504504932547471959)/FTUE Component
(17052162701813204517)/XPTracker(10314181656272713407)/CollisionCylinder(3368401105736568749) - OUR minted
ids, outer = session PC 16777216 / pawn 16777218 - with ALL FOUR checksums matching (11800912/852285457/
58091985/3094778671); QuestConsumerComponent + FTUEComponent InternalLoadObject-loaded from their NetGUIDs;
XPTracker CreateReplicator + FastArrayDeltaSerialize FDesignDataObjectIdFPurchasedSkillRanksMapElement x4 =
the generative chain applied under the minted registration; ZERO ObjectiveMarkerItem activity + zero errors =
the EMPTY-PAYLOAD QC block tolerated (component exists at CDO-empty; no CreateReplicator - lazy, nothing to
replicate; quest UI = correctly empty for a fresh character). ZERO critical net errors (no checksum/termination/
ReadContentBlock/ReceivedBunchFail); LogNet warnings = the known r4x-era family + the BitsLeft residual PAIR
(521/545 = the two byte-unaligned captured pInit bunch sizes 1,009-488 / 1,449-904 - same known geometry,
windows reassemble + apply correctly). In-world confirmed by the user. r71 conversion = LIVE-PROVEN, default
ON unchanged. Measured kept-captured ch3-config = 2,722 bits (wA root 841 + FTUE payload 329 + wB root 1,552;
generative 5,658) -> default-path captured debt ~528,547 -> ~489,354 ([-39,193] - to be confirmed against the
next host [Provenance] line; the earlier ~481,300 was a subtraction error corrected here).

### 2026-11-10 - round 72 (P1 EXECUTED - THE v56 CAPTURE + THE PC-ROOT WALK-CHAINS GO GENERATIVE,
GATE AOC_PC_ROOTS_GENERATIVE DEFAULT OFF): the user ran the v56 BP set (capture:
ClientLogs/x64dbg_TraceExecLogger_v56_pcroot_chain.txt). FINDINGS: (a) CH-W fires ONCE per chain at the
walker entry - the wB window-root chain's first Key = 9 CONFIRMS the fixture anchor (18 walk-chain
preludes across the session = every [1][x] block incl. our open roots); (b) the hoped-for per-entry
visit table did NOT come: CH-A's reader-offset read ({d:[[rsp+0x28]+0xA0]}) returns garbage in this
function's frame (v32's proven prelude form is {p:[rsp+0x30]}) and CH-S's CmdIdx offset is stale;
(c) a static tiling solve (TmpPcRootChainSolver, anchored DFS + FString self-description) PROVED the
offline tiling impossible: chain values are per-type SerializeItem outputs (TArrays/structs dynamic,
the rest layout-sized) - without the runtime table no size-candidate search closes; WVAL/WNEXT never
fire (the r34 law). RESOLUTION - MINIMAL-CHAIN STRATEGY (the r47 precedent: the LIVE-PROVEN open root
[flag0][SIP19][PS][SIP22][FVector][SIP0] simply omits ordinals 1/24/52): emit only entries whose
values we can build from session state - wB root chain = [flag0][SIP 9][session pawn triple 128b]
[SIP 53][FString characterName][SIP 0] (257b for 8-char names; the two anchors are FIXTURE-proven:
pawn guid @1476, ord-53 'RandomChar' FString @2873); wA root + FTUE payload = the 9b EMPTY chain
[flag0][SIP 0] (the r40/r28 A1 form - zero data nodes, clean exit, live-proven on actor-opens). All
other captured-chain visits are CDO-default-able for a fresh session (their state arrives via the
possession route + the exports; the UI tag is the one non-redundant property - kept). NEW:
PcRootChainEmitter.cs; ReplaceWindowsWithGenerativeBlock(fragments, pawn, pc, characterName,
rootsGenerative) swaps the three kept regions under the new gate (their headers already generative);
sequencer passes AOC_PC_ROOTS_GENERATIVE (default false per flip policy) + logs roots=GEN|spliced.
WITH THE GATE ON THE CONFIG WINDOWS ARE 100% GENERATIVE: wA 1,315b / wB 4,638b, every fragment bit
generative (test asserts genBits == ContentBits per fragment), captured config debt 2,722 -> 0
(default-path ~489,354 -> ~486,632 once proven + flipped), zero captured triples anywhere in either
window. Integration arbitration: wB chain re-reads flag/9/pawn-triple/53/"TestChar"/0 EXACT-flush;
both windows walk the production readers to the last bit (roots parse as ActorRootRepLayout/Stably
named with the new payload SIPs). Stamp r72; suite 528/5/533. REFUTATION SIGNAL for the minimal model
(in the live run): any UI/HUD/quest-panel/character-state anomaly that the spliced roots used to cover
-> re-run v56 with the v32 prelude form ({p:[rsp+0x30]}) + a per-entry reader-Pos trace inside
sub_44E4A40's loop (README v56 notes) to get the full table, then add the missing visits.
LIVE PROOF r72 (same day, the user's run with AOC_PC_ROOTS_GENERATIVE=1, stamp verified): the client
completed BOTH windows at EXACTLY the new all-generative sizes - ch3 Seq 592 (1,009b pInit) + Seq 593
'Completed Partial Bunch total=306' (= wA 1,315) and Seq 594 (1,449b) + Seq 595 'Completed total=3,189'
(= wB 4,638) - with the XPTracker 'FastArrayDeltaSerialize for FDesignDataObjectIdFPurchasedSkillRanks
MapElement' x4 applied DOWNSTREAM in the same stream (a root framing error would have desynced it), QC x3
+ FTUE loaded at their minted ids, all four class checksums matched, ZERO Error/Fatal lines. The two
'Corrupt partial bunch' warnings (BitsLeft 521/545) belong to the STORAGE windows' pInits (they complete
at Seq 600/604 with ItemStorage payloads applied) - pre-existing, different region, untouched by r72.
FLIPPED DEFAULT ON (r72b): sequencer default true + log roots=GEN, stamp r72b; rollback =
AOC_PC_ROOTS_GENERATIVE 0 (or AOC_WINDOW_B_GENERATIVE 0 for the full captured replay). THE ch3-CONFIG
REGION IS CLOSED: default-path captured config bytes 50,113 -> 0. Ledger governance note: the row keeps
LedgerState.Splicing BY DEFINITION (the ratchet's NoConvertedEntry test marks Converted only when the
probe entry itself is removed) - the entry + PlayerConfigWindowProbe leave together when the rollback
obligation releases (G5).

### 2026-11-10 - round 73 (P2 LOGIN LEFTOVERS: THE h69 RETIRE-GATE + THE CAMERA FName INVESTIGATION):
the login cluster's last captured bytes = the h69 streaming-status blob (3,449b) + the h50 camera
FName (18b). h69 DECODE attempt: the value is NOT an opaque compressed blob - bit inspection shows a
shift-1-packed-ASCII list of the CAPTURED world's streaming-object/level paths
("Game/...NodeWorld...Platforms..." with 0x5E='/' and 0xBE='_' delimiters, char = code<<1) trailed by
per-entry state tables - the real server's streaming-REGION state (which level cells are loaded).
Full codec decode did not close, and even decoded it would be capture-session map state: the honest
fresh-session emission is "server-streamed: nothing". Per the plan's pre-decided fallback
(decode-or-retire; the blob predates the r49 milestone): NEW GATE AOC_SEND_H69_STATUS (default ON =
the captured blob; 0 = voice pair only - value-less grammar RPCs - zero captured bits from the
block). Builders take the flag (BuildVoiceAndStatusContent(sendStreamingStatus)/
BuildLoginResponseBunches(..., sendStreamingStatus)); gate test: OFF = 57 bits (voice pair, a
bit-exact PREFIX of the ON content), delta = 3,493 (whole h69 block incl. envelope). CAMERA h50:
packed-FName candidates re-derived (leading 1 + varint -> 665; raw alternatives 1331/2663) and the
CURRENT on-disk fname_dictionary.json (851,279 entries, max index 14,984,256) has NO entry at ANY
candidate - sparse subset; resolution needs the client FName unpacker (sub_1637EE0); stays declared
captured debt (18 bits). LIVE OBLIGATION (one question): run with AOC_SEND_H69_STATUS 0 - confirm
the environment/terrain activates identically (the r41 note called h69 the 'environment-activation
candidate' - the A/B tests exactly that) + no new LogNet errors. Clean -> flip default OFF: login
captured 3,467 -> 18 (camera only), h69 blob retires at G5; activation fails -> the decode becomes
mandatory (v57 + the FName unpacker). Suite 532/5/537 CONFIRMED green post-gate (+ gate test; DocTests 9/9); stamp r73.

### 2026-11-10 - round 74 (P2 CLOSED - THE h69 RETIRE IS LIVE-PROVEN, FLIPPED DEFAULT OFF):
the r73 A/B obligation ran clean on a stamp-r73 host. ClientLogs verdict (AOC.log + aoc_spawn_dump.txt,
run 23:59): config windows IDENTICAL generative totals (ch3 Seq 679 total=306 / Seq 681 total=3,189);
XPTracker LIVE (checksum 58091985 -> InternalLoadObject LevelingComponent -> CreateReplicator -> the
decisive FastArrayDeltaSerialize FDesignDataObjectIdFPurchasedSkillRanksMapElement Reading lines);
storage windows complete (Seq 686 total=29,906); ch6 gamestate 123,841 complete; the ONLY residual
warnings are the TWO known storage-pInit retransmit copies (BitsLeft 521/545 + their benign
'corrupted packet' drops of the stale copies - the r70b-identical profile, P4 scope); Stat_Stamina
= the known client-local resource blocker; the pawn possessed, NodeAudio BeginPlay fired (the
environment ACTIVATES without the h69 push), ~1 min stable in-world, clean shutdown. VERDICT: h69 was
never load-bearing for activation - the r41 'environment-activation candidate' label was a correlation,
not a dependency. FLIPPED: AOC_SEND_H69_STATUS default OFF (1 = the captured blob until G5 deletion).
Login cluster captured 3,467 -> **18** (camera FName only - stays declared debt pending sub_1637EE0);
default-path debt ~486,632 -> **~483,183**. Stamp r74. P2 CLOSED (P1 was closed at r72); NEXT = P4
storage windows (168,668 - the inventory-model kickoff decision).

### 2026-11-11 - round 75 (P4 KICKOFF SWEEP: THE POST-INIT CONVERSATION'S HEAD GRAMMARS RECONNACED - the idx2 packed-ref law strikes again):
new scratch instrument TmpStorageWindowSweep (4 tests, all pass, prints only). VERDICTS:
(1) THE THREE STORAGE WINDOWS share one head shape inside the DROPPED pInit: [u32=2] then the
component guid as FOUR U32-EACH-TIMES-TWO (W1 raw 0x013B9954 = 2x10341546; the rnd appears as
0xDDD0FDC8 = 2x0x6EE87EE4) then [u32=120] + a SECOND component ref (bit-33-aligned triple
10341546|60|1860730596) + [15-byte shift-1 name "BackpackComponent"/"EquipmentComponent"/
"QuestStorageComponent"] + numeric name-bits + the pawn triple (10341538) @169. THE IDx2/PACKED-REF
FORM = the r54 ch77 bit-shift family again (a byte-aligned scan MISSES every id here - Sweep2 had to
scan every bit offset). (2) The PROCESSED content [pInit..) repeats the component triple at
558/582/606 (bit-aligned, non-byte) then W1/W3 = small head + a HUGE zero-filled body = the fresh
character's EMPTY containers (the sparse-emission precedent applies!); W2 = the dense one (the bard's
equipped gear - the action-bar data). (3) THE 17 PLAINS are NOT inventory: head = 64-bit id + a
~48-byte FF-mask (a BITMASK/changed-array field) + u32 count + record bodies with ~192-200-byte
periods carrying place/person names in BOTH raw ASCII and shift-1 (Miraleth, Lionhold, Winstead,
Aithanahr, Southern Harbor, Jundark South Harbor, Kzreemzu's Camp, Wandercave, Bonfire) = a
world/zone/name registry push; plain #1 (chSeq 1012) carries the ResourceStorageComponent triple.
(4) WRAP1/2 = dense binary records, ZERO guid triples, names embedded shift-1. NO window walked as a
ContentBlockReader block-stream from the export parse point (the export-shaped read at @0 was the
idx2 id masquerading: [0][1]+count=1+triple). NEXT (sweep 2): hypothesis battery at the exact
record boundaries - [0][1] delta-block vs RPC-call envelope with packed refs vs FastArray
bitmask arrays - + the SDK ClientReceiveStoragePayload signature + the live AOC.log lines the client
prints when it PROCESSES W1-W3 (LogAoC_Inventory/LogNetPackageMap) as the naming oracle.
No production code touched; stamp stays r74.

### 2026-11-11 - round 75b (P4 SWEEP 2: THE STORAGE-WINDOW ENVELOPE FULLY RESOLVED - the 971 precedent + THE PIN CONFIRMATION + the W1-DROP REGRESSION):
TmpStoragePayloadDecode (scratch, T1-T14). (1) THE ENVELOPE = the SAVED 971 decode's (Debugging/output/
tail_structural_decode.txt): ActorRootNoRepLayout block [0][1] + SIP(payload=blockBits - tiles the window
EXACTLY: 513+18+13323=13854) + changelist entry [SerializeInt h][SIP len][value]; value =
[1-flag][TargetStorage 128-bit guid][FItemStorageData]. The RPC ordinal per the 971 precedent = h108
(ClientReceiveStoragePayload); my first handle reads (630/758/1654) were SerializeIntFull-variant misaligns -
the T1 blockBits TILING + the flag@tripleAt-1=1 + guid anchors are the verified facts. (2) THE STRUCT BODY
4-byte-aligned: [i32 ContainerName len=1][' '+pad][u32 at +64 = PINNED MaximumItems: W1=140 Backpack /
W2=166 Equipment / W3=200 QuestStorage - the G4-pinned values CONFIRM LIVE + A SECOND PIN COPY at +546
(the struct appears twice per window - mapping owed) + a 985 ResourceStorage=48 precedent]. (3) W2's item
region: six+ 0x5429E5xx-family design u64s at ~1,273-bit stride (@1452/2725/4354/5627/8324/9597) = the
CAPTURED character's equipped gear records; W1/W3 = zeros after the head (empty containers - the fresh-
character emission = config fields + EMPTY item arrays, the r47 sparse precedent). (4) THE CLIENT-LOG ORACLE
(r74 run): the client SENDS ServerRequestStorageData PER CONTAINER (x4) right before the windows; on W2
completion it builds [ItemStorageNode:ItemData]+[ItemStorageData:Dimension] rep layouts and loads
EquipmentComponent - the windows ARE the storage-data response. (5) THE REGRESSION: the r74 log shows ONLY
TWO windows completing (29,906 W2 + 18,697 W3; BitsLeft warnings 521/545 only) - THE BACKPACK WINDOW (W1,
13,854b) NEVER ARRIVES on the current default path (baked-seq collision suspected, r58-era); pre-existing
since ~r28c, harmless so far (empty container) - MUST be fixed in the P4 emission. (6) THE 17 PLAINS =
World NAME/WAR registry (WarDisplayData/SiegeParticipantDisplayData AddPropertyCmds fire right after the
seq-691 bunches; place/person names, ~200B records) - a SEPARATE, deferrable track from the 3 containers.
NEXT (r76): map the full struct field grid (the second-copy semantics + zero-tail grammar = the container's
slot-mask capacity?), then the StoragePayloadEmitter: minted container ids (salts 304/305/306 + the ch19
export registration replacing captured 10341546/48/50), [0][1][SIP][h108][SIP][1][guid][struct] per
container, fresh-character values (config ints + EMPTY items + zeros written by OUR writers), gate default
OFF, walk-oracle + live A/B (empty inventory visible, no LogNet regressions, ServerRequestStorageData
answered). Stamp stays r75-era (scratch round).

### 2026-11-11 - round 76 (P4a SHIPPED: THE THREE STORAGE WINDOWS GO GENERATIVE - gate AOC_STORAGE_GENERATIVE default OFF):
StoragePayloadEmitter (new) + StoragePayloadEmitterTests (6/6 GREEN). Envelope (r75b T16 matrix, unique
split): [0][1] + SIP(blockBits) + SerializeInt(237, max 1040) [ClientReceiveStoragePayload in the PC
flattened space; ch19 counterpart h108 = the 971 precedent] + SIP(valueBits) + [1][TargetStorage triple]
[FItemStorageData grid: i32 len=1 + NUL][u32 f1 @body+64 = 140/41/200][u32 MaximumItems @body+546 =
140/166/200][zeros]. Geometry SELF-VERIFIED: the writer computes blockBits = hBits+lenBits+valueBits and
asserts the tile == the captured processed totals (13,341 / 29,906 / 18,697 - ALL THREE EXACT, incl.
matching the captured blockBits 13323/29880/18671). Fragments: pInit heads (513/521/545) = ZEROS (the
client drops the non-byte-aligned initial fragment by design, r28b) + 7616-conts + final; splits
[513,7616,5725]/[521,7616,7616,7616,7058]/[545,7616,7616,3465] = the genuine. MINTING: block
+20/+22/+24 (PlayerNetGuidBlock fields BackpackComponent/EquipmentComponent/QuestStorageComponent);
AppearanceChainEmitter registers the trio under the MINTED ids (Ch19StorageExports, gate-aware) and
ApplyGuidRemaps rewrites 10341546/48/50 -> minted THROUGHOUT the captured ch19 region/tail bytes when the
gate is on (the 959/962/967 pushes + 972 re-registrations land on the same objects); 10341552 (Reward) +
10341556 (Resource/bind) intentionally UNTOUCHED (P4b/P6). Provenance: 63,523 -> GENERATED on the gate-on
path (continuation 105,145 still CAPTURED = the war/name-registry track). THE W1 REGRESSION (r75b): the
emission always carries all three windows -> the lost Backpack window returns with the gate. Fresh-char
values: EMPTY containers (the all-zero grid IS the captured shape of the item-free Backpack/QuestStorage/
ResourceStorage - the client parsed those clean r28b). f1 semantics open (sibling config field; 41 for
Equipment vs 166 MaximumItems - carried as captured constants). LIVE OBLIGATION (one A/B): host with
AOC_STORAGE_GENERATIVE 1 (verify stamp r76): expect the THREE 'Completed Partial Bunch' ch3 totals
13,341/29,906/18,697 (W1 BACK, count THREE BitsLeft drops), the RegisterNetGUIDFromPath lines now carry
the block-minted ids for the trio, the pawn still lives, NO new LogNet errors, inventory UI opens EMPTY.
Clean -> flip default ON (ledger Ch3PostInit 168,668 -> 105,145; debt ~483,183 -> ~419,660).

### 2026-11-11 - round 76b (THE r76 A/B + THE W1 ROOT CAUSE FIXED):
Gate-ON run (stamp r76, user): ENTERED WORLD, equipment appearance unchanged (ch19/983 territory), the
TWO delivered windows parsed PERFECTLY - after ChSequence 904 (29,906 = my generative Equipment window)
and 908 (18,697) the client built the ItemStorageNode/ItemStorageData rep layouts (the genuine's exact
processing signature), all THREE minted components resolved (InternalLoadObject ItemStorageComponent
.Backpack/.Equipment/.QuestStorage from NetGUID 16777236/38/40 = block+20/22/24), ZERO TargetStorage
drops, error profile = baseline. THE CATCH (r75b regression CONFIRMED + ROOT-CAUSED): the Backpack
window STILL never completed - and the log proves why: the config-window send loop (r71 wiring) never
advanced the session ch3 counter, so piSeq (NextReliableChSeq) RE-USED the config range (896..899) ->
the first three storage bunches (W1: pInit+2) arrived OUTDATED (11 'Received outdated bunch' ch3 drops
logged, 'Current Sequence 899') and were silently discarded - the same bug the capture-replay path had
since r28 (explains why only 29,906+18,697 EVER completed). FIX: SeedReliableChSeq(ch3, pcSeq+count)
after the config loop (+ hygiene seed after the storage loop) - fixes BOTH paths; targeted 8/8 green,
full suite running. THE QUEST OBSERVATION (user: the replay-era player had 1 quest, now none): EXPECTED -
that quest was the CAPTURED SESSION's QuestConsumer objective array (h3, 11,905b), dropped BY DESIGN at
r71 when both config windows went generative with the SPARSE QuestConsumer (fresh-character premise: no
quests; the QuestStorage CONTAINER was item-free in the capture too). Restoring a STARTER quest is a
generative design choice (write our own QC objective records), not a regression - P4b/G-track, user's call.
NEXT: user re-run on stamp r76b -> expect THREE ch3 completions (13,341/29,906/18,697, three BitsLeft
pInit drops, ~6 corrupted-packet retransmit lines) + everything else unchanged -> then FLIP
AOC_STORAGE_GENERATIVE default ON (debt ~483,183 -> ~419,660).
### 2026-11-11 - round 76c (THE r76b RUN: SEED OFF-BY-ONE CAUGHT BY THE CLIENT LOG; SPELLS EXPLAINED):

- The r76b run entered the world (config windows + XPTracker + skill map all processed: "FastArrayDeltaSerialize
  for FDesignDataObjectIdFPurchasedSkillRanksMapElement ... Read NumChanged: 6", six New Elements) but the user
  saw NO spells on the bar. Log verdict: the r76b seed (pcSeq + COUNT) violated SeedReliableChSeq semantics -
  ClientSession stores the value VERBATIM as the LAST USED seq and NextReliableChSeq returns stored+1. The
  burned sequence 429 made the client PARK every ch3 post-init bunch: 35x "Queuing bunch with unreceived
  dependency: N / 429" - storage trio (430-441, exact geometry 513/7616/5725 + 521/7616x3/7058 +
  545/7616x2/3465), the 17 plains (442-458, hdr 5.8) and the two wrapped windows (459-464) received, queued,
  never processed. ch19 clean (pawn postinit 446/447/448 = 67b/5150b/1508b delivered); no other dependency
  queues anywhere.

- SPELLS = NOT a lost feature: the action bar populates when the ch3 ClientReceiveStoragePayload windows are
  PROCESSED at all (the captured windows were item-free too; the r76 gate-ON run had the bar on the GENERATIVE
  empty W2/W3; every replay run since r28 had it on the replayed W2/W3). r76b processed NONE -> no bar. The
  r76b run also ran gate-OFF (the plains+wrapped were present = the replay branch) - the launch was missing
  AOC_STORAGE_GENERATIVE 1.

- FIX (r76c): both seeds -> last-used (base + count - 1); stamp r76c; targeted 24/24 green (StoragePayload|
  PcPostInitWindow|PlayerConfig|ChainWindowWalk). Full suite = r76b result (the only deltas are the two seed
  lines + stamp text).

- NEXT: user re-run on stamp r76c WITH AOC_STORAGE_GENERATIVE 1 -> expect THREE ch3 "Completed Partial Bunch"
  totals 13,341 / 29,906 / 18,697 (no "dependency: ... / 42x" lines, no outdated storm) + the spell bar back
  (it rides the window completion) -> then FLIP AOC_STORAGE_GENERATIVE default ON (debt ~483,183 -> ~419,660).


### 2026-11-11 - round 77 (P4a CLOSED: THE STORAGE WINDOWS FLIPPED DEFAULT ON - LIVE-PROVEN ON r76c):
- The r76c run (gate ON): ch3 'Completed Partial Bunch' 747=13,341 / 752=29,906 / 756=18,697 EXACTLY the
generative geometry; the MINTED trio registered client-side (RegisterNetGUIDFromPath 16777236/38/40 =
block+20/22/24 Backpack/Equipment/QuestStorageComponent); ItemStorageNode:ItemData + ItemStorageData:Dimension
rep-layout builds after the payloads (the genuine signature); ZERO TargetStorage drops, ZERO dependency-queue
lines, ZERO malformed/checksum lines; outdated = ch19 x4 + ch6 x3 (the benign duplicate-retransmit baseline);
the user confirmed the SPELL BAR + Quick Wit BACK. No BitsLeft corruption lines at all this time (the zero
pInit heads dropped silently - even cleaner than the captured era).
- CORRECTION to the round-76c note: the plains + two wrapped windows are emitted on BOTH branches (the r76
restructure keeps the continuation outside the gate - PcPostInitWindowEmitter.cs:83+) - the r76b wire
topology did NOT prove the run was gate-OFF; retracted. The W1-fix + r76c seed story stands.
- SUITE NOTE: PawnAppearanceEmitterTests.Chain_OpenExports_RegisterStorageSubObjects_AndRemapOwner asserted the CAPTURED 10341546 in the export entries (written pre-flip) -> updated to expect StoragePayloadEmitter.ContainerObj(block, captured) (the minted ids; genuine per-class checksums kept). Suite 554/0/559 expected.
- FLIPPED: AOC_STORAGE_GENERATIVE default ON in all three readers (sequencer + AppearanceChainEmitter
registration/remaps); stamp r77; targeted 21/21 (ConversionLedger|StoragePayload|PcPostInitWindow|
ResourceStorageBind|AppearanceChain). Ledger Ch3PostInit row: live emission from the region = 105,145b only;
63,523 stays listed until the probe Window1/2/3 fields are deleted (G5). DEBT ~483,183 -> ~419,660.
- NEXT: full suite green -> commit (r75-r77 batch, user go-ahead) -> board: P4b decision (the 105,145
war/name-registry plains - generative-own-registry vs defer), P5 ch6 127,314, P6 appearance tail 180,458
(triage first), camera 18b FName, G5 probe deletion.

### 2026-11-11 - round 78 (P5 SWEEP: the ch6 GameState join window 127,314b - FULLY STRUCTURED, the FRepLayout DECISION):
- Instrument TmpCh6GameStateSweep.cs (S1 head / S2 changelist matrix / S3b blocks-after-SNA /
S4 guid+ASCII census / S5 block-interior discovery). Scratch, prints, asserts nothing.
- BLOCK-LEVEL STRUCTURE VERIFIED (the merged 127,314b = exports 3,473 + SNA 388 + ONE block):
  * [0..3473) exports trio (recursive ReadExportEntry, exact): [0] Default__AoCGameStateBP_C
    (outer /Game/GameBlueprints/AoCGameStateBP) ck 0x1442053; [1] PersistentLevel <- Verra_World_Master
    <- /Game/Levels/Verra_World_Master/Verra_World_Master (all NoLoad); [2] AoCGameModeBaseBP_C
    (outer /Game/GameBlueprints/AoCGameModeBaseBP) ck 0xAC6F1251. STATIC assets - fully ownable.
  * [3473..3861) SNA (388b): actor 4608|60|1860730596 (kept VERBATIM - the ONLY session-family guid in
    the whole window; the 2 extra S4 hits are misaligned-read artifacts over the FX string/float bytes),
    archetype 8237483582406389987 (= the Default__ export), level 16442478405498561049 (= PersistentLevel).
  * [3861..127314) ONE ActorRootRepLayout block (bHasRepLayout=1 bIsActor=1, SIP 123,427) -> exact FLUSH.
- GRAMMAR VERDICT: the block payload is NOT the [handle][SIP] ActorRootNoRepLayout changelist the storage
windows used (S5 changelist-matrix found NO valid max). It is the FRepLayout SerializeChangedProps form -
the SAME family as the PC/pawn root walk-chain (ReplicationGrammar 3.2b; empty changelist = [magic=0][SIP(0)]
9b; per-property FRepLayout::Cmds index + FProperty::SerializeItem). Head bytes 07 02 00.. with an embedded
/Game/Effects/.../M_PP_DamageVignette string at payload+401 (one of few strings; the bulk is binary map data).
- SEMANTIC INVENTORY (from SDK AoCGameStateBP_C : AAoCGameStateBase, GameSystemsPlugin_classes.hpp:18325-18344,
the replicated set = exactly the r23-named maps): GlobalPvpState(enum) bAllowCombatSprint bEnableCombatABTesting
(bool) GameTimeScalar=6.0 + GameTimeNightAccelerationScalar(float,RepNotify) CombatSettings(FGameCombatSettings
0xD10!) EstateIDToOwnerGuid(FFMapint64FGuid) NodeIDToClientNodeData(FFMapint64FClientNodeData - the VERRA NODE
REGISTRY: per-node CurrentLevel/Culture/Mayor/Parent/Bounty/Tags) bVassalshipProtectionEnabled(bool)
NodePercentLevelCompleteFastMap(FFMapuint8uint8) NodeNumberOfCitizensFastMap(FFMapuint8uint32)
GuildWarRewards+CityNodeWarRewards(FLightweightWarRewardArray) ReplicatedGlobalQuestCache(FGlobalQuestDataArray
= the GlobalNarrativeInstance) ServiceConnectionFlags(uint16). The ~123kb is dominated by the NodeIDToClientNodeData
registry + CombatSettings + the quest cache.
- DECISION POINT (user): the FRepLayout field-space handle ORDINALS for this class are UNMAPPED (memory offsets
!= rep-layout handles; the PC space needed the v45 live field-space capture). Two paths -
  (A) SPARSE-MINIMAL: own exports+SNA + emit the ActorRootRepLayout with a SPARSE changelist touching the
      RepNotify handles with EMPTY maps (the r70 XPTracker / r72b empty-chain / r76 empty-grid precedents).
      DEBT: kills ~120k of the 127k. RISK: HIGHEST in the program - this window IS world-entry (break it -> no
      BeginPlay -> no game); the sparse hypothesis (driver fires on the maps being APPLIED, not on content) is
      consistent with the splice already NULL-resolving the world-actor refs on our sessions, but UNPROVEN.
      First cheap step: a v45-style live field-space capture on the GameState class to pin the handle ordinals,
      THEN a gate-OFF sparse build + one live A/B on whether sub_47BB130 still drives BeginPlay/SetActorsInitialized.
  (B) FULL WORLD-STATE RECONSTRUCTION: build our own node registry (needs the node design-data the client also
      has) - the biggest job, entangled with P4b (the war/name registry). NOT recommended as the next move.
- RECOMMENDATION: (A), staged - field-space capture round first (read-only, no emission change), then the sparse
build behind AOC_GAMESTATE_GENERATIVE (default OFF), one live A/B. If the driver needs content, fall back to the
splice and re-scope P5 as a P4b-class reconstruction (defer).
- CAPTURE TOOLING READY (this round): Debugging/v78_decode_gamestate_handles.py decodes a v45-instrument
x64dbg trace into the GameState rep-layout handle table. VALIDATED on the old trace (finds the known
non-GS chain nodes 0/13/17/98, correctly reports NO GS candidate). CONFIRMED: the trace's PROP name field
[r12+8] is the FProperty POINTER not an FName index (0/221 resolve) - so naming uses the v45 DECLARATION-ORDER
method: cluster props by node-start, align the ordered SDK AAoCGameStateBase Net list (the 15 names in the
decoder) to the candidate node's sorted handles; a FN/FNAME hash oracle names functions. The offline wire-decode
of the ActorRootRepLayout changelist is the KNOWN-HARD wall (No Max in [2..1200] closes it) - which is exactly
why the BP route is used, not byte-decoding.
- CAPTURE PROCEDURE (user, RUNBOOK-live-client.md): (1) rebuild + start the host (current build; the ch6
GameState window rides the DEFAULT path, no flag needed); (2) launch AOCClient under x64dbg, load
Debugging/x64_bp_setup_v45_field_space_dump.dd64, run to the world; (3) SAVE the x64dbg log soon after reaching
the world to ClientLogs/x64dbg_TraceExecLogger_v78_gamestate.txt (the BPs keep firing on world traffic - the
GS builder lines appear in the first seconds after the ch6 window applies); (4) I run v78_decode_gamestate_handles.py
on it -> the handle map -> P5.2 sparse build (gate OFF). This is READ-ONLY: zero emission change, the default
path is untouched, no regression risk to the live-proven world entry.
build behind AOC_GAMESTATE_GENERATIVE (default OFF), one live A/B. If the driver needs content, fall back to the
splice and re-scope P5 as a P4b-class reconstruction (defer).

### 2026-11-11 - round 79 (P5 CAPTURE RUN + the handle-naming decision):
- User ran the v45 BP setup on a live login (log = ClientLogs/x64dbg_TraceExecLogger_v78_gamestate.txt).
The v78 decode shows the ch6 GameState field space is CAPTURED: a class-chain node at nstart=18 with
EXACTLY 16 property entries spanning handles 18..33 - the signature of AAoCGameStateBase (15 Net props:
GlobalPvpState bAllowCombatSprint bEnableCombatABTesting GameTimeScalar GameTimeNightAccelerationScalar
CombatSettings EstateIDToClientNodeData... ServiceConnectionFlags + the BP's LevelMinimap), sitting directly
after AGameStateBase's ~18-handle space. STRONG candidate, but NOT yet name-confirmed.
- THE NAMING OBSTACLE (decisive finding): (1) the trace PROP name field [r12+8] is the FProperty POINTER,
not an FName index (0/221 resolve; the v45 note anticipated this); (2) property-name hashes are NOT in the
FN/FNAME oracle (it holds function names only); (3) UE's FName hash here is CityHash-based (NOT crc32/adler/
fnv - 0 matches over 400 known pairs) and property names are a separate namespace anyway; (4) nstart is REUSED
across every actor of the same class lineage in a busy log, so PROP-line clustering cannot uniquely isolate the
GS node's 16 handles. => handles 18..33 at nstart=18 are almost certainly the GS props IN DECLARATION ORDER
(the builder inserts FRepLayout parent props in SDK order), but ordering-by-convention is not proof.
- RECOMMENDED NEXT (user's call), cheapest-first:
  (A) v79 ONE-LINE BP ENHANCEMENT (the v45 note's own suggestion): at the PROP-insert site 0x1637813, also log
      the FProperty's real FName index ([[r12+8]+18], FField::NamePrivate) -> resolves to the true name via
      fname_dictionary -> DETERMINISTIC handle->name map, zero ambiguity. One short re-run (same instrument, one
      added BP line). This is the surgical, reliable fix. I can write the v79 .dd64.
  (B) ACCEPT the declaration-order hypothesis (handles 18..33 = GS_PROPS[0..15] in order) and VALIDATE it the
      way this project validates everything: BUILD the sparse ActorRootRepLayout (AOC_GAMESTATE_GENERATIVE, gate
      OFF) and let the live A/B be the proof - a wrong handle ordering shows immediately as a wrong RepNotify / no
      BeginPlay. Cheaper (no extra capture) but a live run either way, and a mis-order could crash the apply.
  (C) crack UE CityHash for FName (deep, not recommended).
- RECOMMEND (A) then (B): the 1-line BP makes the sparse build deterministic instead of hoped-for. This window IS
world entry - a name-confirmed handle map is the responsible foundation. The v78 decoder is updated to read v79's
name= lines when present.
- STATUS: P5.2 (the sparse generative ActorRootRepLayout) is READY to implement once the GS handle map is
name-confirmed. No emission-path change made this round; the default path is untouched and live-proven (r77).

### 2026-11-11 - round 80 (P5: the v79 NAME-BP instrument is READY - awaiting one short re-run):
- Built Debugging/x64_bp_setup_v79_gamestate_names.dd64 = the v45 BP set with the B1 PROP line
augmented to log the FProperty's real FName index. Since FField::NamePrivate.Index is at +0x18 (v45 B3
proved [UFunction+0x18] resolves names) but the builder's r12 may be the property itself OR a wrapper
holding it at +0/+8/+0x10, B1 logs SIX candidate columns: n18/n20/n28 (r12-as-FField) + dn0/dn8/dn10
(deref wrapper +0/+8/+0x10, then +18). One re-run covers every layout case.
- Debugging/v78_decode_gamestate_handles.py updated: auto-selects the column that resolves to real
fname_dictionary names for the count=16 GameState node (handles 18..33 - present in the v78 trace) and
emits the NAME-CONFIRMED handle map. Smoke-tested: parses old traces without the new columns, reports
'run v79' gracefully. The count=16 / handles 18..33 node is confirmed present; it only lacks names.
- USER RE-RUN (short, read-only, default path, NO emission change): load x64_bp_setup_v79_gamestate_names.dd64
in x64dbg on AOCClient, login to the world, save the log to
ClientLogs/x64dbg_TraceExecLogger_v79_gamestate.txt. I run the decoder -> confirmed GS handle->name map -> P5.2.
- If a v79 trace STILL yields no resolving column, the FName offset differs - I then read the raw n18/dn*
values for the count=16 node and align to fname_dictionary by the known GS property names (GameTimeScalar etc.).

### 2026-11-11 - round 79b (THE GAMESTATE HANDLE MAP CRACKED - P5 capture DONE, the offline-decode unlock):
- The v79 x64dbg run landed. THE FIELD MODEL: x64dbg {p:} prints QWORDS (8 bytes LE) - the meaningful
32-bit is the LOW dword. The PROP line field n20.lo = the FProperty NamePrivate FName INDEX -> resolved
via fname_dictionary.json (168/255 entries name cleanly; the dd64's n18/n28/dn* columns are
double-indirection artifacts, unused). h.lo = the rep-layout handle; node = the class-node ptr;
nstart.lo = node base handle (child.start = parent.start + parent.count, the r45 builder rule).
- GAMESTATE NODE located = 0x...5A5E50, nstart=18, handles 18..33 (16 entries). The complete field-space
handle map (artifact Debugging/output/v78_gamestate_handles.txt): h18 MaxNumberOfSiegeTeamParticipants,
h19 GlobalPvpState, h20 bAllowCombatSprint, h21 bEnableCombatABTesting, h22 GameTimeScalar (=6.0, the
number-tagged FName unresolved in the dict but confirmed by SDK declaration order), h23
GameTimeNightAccelerationScalar, h24 CombatSettings, h25 EstateIDToOwnerGuid, h26 NodeIDToClientNodeData,
h27 bVassalshipProtectionEnabled, h28 NodePercentLevelCompleteFastMap, h29 NodeNumberOfCitizensFastMap,
h30 GuildWarRewards, h31 CityNodeWarRewards, h32 ReplicatedGlobalQuestCache, h33 ServiceConnectionFlags.
field-space handle Max ~34/35 (head.start+1+head.count) vs PC 1032 - the ch6 changelist SerializeInt width.
- THE UNLOCK: the ActorRootRepLayout changelist was un-decodable offline (handle width + names unknown).
Now BOTH known -> decode the captured 123,427-bit payload [SerializeInt(h,Max)][value] per entry to learn
the exact wire grammar per property + which handles the genuine writes, THEN re-emit a SPARSE set behind
AOC_GAMESTATE_GENERATIVE. P5.2 = decode-then-sparse, gate OFF, one live A/B on sub_47BB130 BeginPlay.
- P5.2a FINDING (2026-11-11): the ActorRootRepLayout payload does NOT tile as the [SerializeInt(h,Max)][SIP]
changelist the ActorRootNoRepLayout/storage windows use - hand tiling lands handles 0..1 / 0..96, not the real
18..33. It is the UE5 CONDENSED REP-CACHE framing (the "changelist records" at 0xa8aa7b0, the grammar doc's
hardest section): a rep-cache bitmask + FRepLayoutCmd-indexed delta stream. No generative writer for this form
exists (ActorBuilder deliberately emits NO root payload). => P5.2 = decode the condensed rep-cache changelist
(handles+Max now known makes it tractable but non-trivial) THEN a sparse re-emitter. Highest-risk conversion in
the program (it IS world completion); the handle map is banked regardless as a reusable asset + GameState
field-space documentation.
- Instruments (uncommitted, fold into P5.2 commit): Debugging/x64_bp_setup_v79_gamestate_names.dd64,
Debugging/v78_decode_gamestate_handles.py, ClientLogs/x64dbg_TraceExecLogger_v79_gamestate.txt, the artifact.

### 2026-11-11 - round 81 (P6 TAIL TRIAGE: the 151,108b decomposed - a storage-reuse lever found, P6 re-scoped):
- Instrument TmpCh19TailTriage.cs (T1 fragment inventory / T2 window-block walk / T3 region / T4 guid census).
Scratch. The tail fragment-level inventory is clean; the windows are NOT generic content-block streams (T2's
ContentBlockReader walk degenerates - they are [export pInit][FItemStorageData / component delta] regions, the
generic walk reads the storage payload as 0-payload sub-objects) - expected, the point was the SIZE buckets.
- TAIL (151,108b) = 4 partial windows + 1 standalone, by chSeq:
  * W1 959-961 = 13,851b  (pInit 513) -> PAWN Backpack storage payload   (ch3 P4a W1 was 13,341; +~510 = ch19 handle width)
  * W2 962-966 = 30,424b  (pInit 521) -> PAWN Equipment storage payload  (ch3 W2 was 29,906)
  * W3 967-970 = 19,239b  (pInit 545) -> PAWN QuestStorage payload       (ch3 W3 was 18,697)
  * 971 standalone = 5,150b -> the pawn ResourceStorage/Reward ClientReceiveStoragePayload (the r32 TargetStorage-NULL push)
  * W5 972-983 = 82,444b  (pInit 972=4209 re-registrations; conts 7616x10; 983 final=2075 the AppearanceIDs equip delta)
  T4 census confirms W1/W2/W3 target 0x9DCCAA/AC/AE = 10341546/48/50 = the SAME storage trio P4a generativized;
  10341538 = the pawn (x11); 10341556 = ResourceStorage; 10341552 = Reward.
- RE-SCOPE: the tail splits into a LOW-RISK storage chunk (959-971 = 68,664b = ~45%) and a HARD component chunk
  (972-983 = 82,444b = the Ability ~13.9k + Stats ~57.5k flag-1 component-state deltas + the equip delta).
  The storage chunk is P4a-ADJACENT: same FItemStorageData grid, minted TargetStorage ids, sparse-empty - just
  retargeted to the PAWN's ch19 components instead of the PC's ch3. Reusing StoragePayloadEmitter there is the
  best first P6 cut (validated machinery, ~45% of the biggest region), NOT the FCharacterCustomizationSaveData
  IDA job or the Stats decode.
- REGION (29,350b) = SNA 487 + 8 small blocks (~2.4k) + THE MORPH BLOCK 0x9DCCB2 26,950b (FCharacterCustomization
  SaveData, 83 named morphs) - already partly generative: AOC_SYNTH_MORPH splices MorphBlockSynthesizer output and
  AOC_APPEARANCE_FROM_STORE builds from the store's CustomizationJson (rung-2 uses genuine struct bits until the
  ord-7 FStructProperty IDA job closes rung-3).
- RECOMMENDATION for the next build: P6-a = generative PAWN ch19 storage windows (959/962/967 via StoragePayloadEmitter
  retargeted to block.BackpackComponent/Equipment/QuestStorage, minted +20/22/24 already exist) behind a gate, live A/B
  (the pawn storage components + the ResourceStorage bind must still resolve). THEN assess 971 (is the pawn ResourceStorage
  push load-bearing or droppable like the ch3 was?) and the 972-983 component decode. Triage instruments uncommitted.

### 2026-11-11 - round 82 (P6-a SHIPPED GATE-OFF: generative PAWN ch19 storage windows - the ch3 grid retargeted to pawn space h108):
- GEOMETRY, correcting the round-81 estimate: the ch19 windows' PROCESSED totals = 13,338/29,903/18,694 -
3 bits SMALLER per window than ch3's 13,341/29,906/18,697 (the 13,851 figure counted the pInit - apples/oranges).
The delta source: the interleaved SerializeInt read - h=108 consumes 7 bits vs h=237's 10
(Ue5BitWriter.SerializeIntBitCount's mask+written form; the pawn-space bound is pinned to [109,236] by the
tiling of all four pushes - test-pinned incl. the 236/237 boundary). The VALUE grids are IDENTICAL to ch3:
lenses 13,297/29,846/18,637, pins f1 140/41/200 @body+64 + f2 140/166/200 @body+546, zero-filled capacity -
tail_structural_decode.txt decodes 959/962/967 with the 971-identical envelope. The pInits (513/521/545)
carried the trio path-registration export sections - already provided by the ch19 open's Ch19StorageExports
(minted ids), so the generative heads go zero (the r28b sacrificial-fragment law) with pme SUPPRESSED.
- EMITTER: StoragePayloadEmitter generalized (BuildWindowFrom(block, table, handle, max); Ch19Containers =
the same trio with the ch19 splits [513,7616,5722]/[521,7616,7616,7616,7055]/[545,7616,7616,3462];
Ch19StoragePayloadHandle=108, Ch19HandleSpaceMax=128; Ch19WindowIndex 959/962/967->0/1/2; BuildCh19Window).
AppearanceChainEmitter.BuildChain(+bool generativeCh19Storage=false): the tail loop swaps the three windows
for the generative buffers sliced at the PROBE's own split sizes (asserted equal), keeping the probe's per-
bunch flag pattern (topology = the live-proven replay; all fragments reliable+partial) and the chSeq
allocation EXACTLY (same 12 slots -> the sequencer's continue-from-the-tail and the r76c seed law intact).
Provenance tags the swapped content GENERATED; the heads' pme bit is dropped in the generative form.
- 971 STAYS VERBATIM: decodes as a full 5,150b reliable bunch pushing h108 onto TargetStorage 10341556 =
THE r40 BIND'S ResourceStorage object (grid f2=48). Dropping/generativizing it risks the resource system
that gates Quick Wit (r32); re-assess as a cheap follow-up once the windows are live-proven. 972-983
(the 82,444b Ability/Stats component chunk) untouched - that decode remains the P6 hard rung.
- GATE: AOC_STORAGE_CH19_GENERATIVE (new CommandLineArgs entry), read by the sequencer, passed to
BuildChain; [Sequencer] line prints "storage windows GENERATIVE (h108, minted trio)" vs "captured replay".
DEFAULT OFF = byte-identical replay. Stamp r82.
- TESTS: Ch19StorageWindowsTests x13 GREEN - the width theory (108@109/128/236 -> 7, 108@237 -> 8,
237@1040 -> 10); per-window grammar re-parse tiling EVERY bit (h108, minted triple + RandomHash, pins,
zero grid); ONE ActorRootNoRepLayout block through ContentBlockReader to the exact window end; zero
captured-family guids; and the chain-level swap: ON/OFF both 25 tail bunches, indices 12.. byte-identical,
window re-concat == BuildCh19Window bit-exact, heads pme=false ON vs pme=true OFF, 972 keeps its exports.
Ledger tail-row note updated (row stays Splicing - probe deletion at G5).
- SUITE: Aoc.GameServer.Tests 577 passed / 5 skipped / 0 failed (13 new Ch19StorageWindows included); Protocol 154 / 0; DocTests 9 / 9; targeted rebuild 53 / 0 after the figure fix (63,514 - an early r82 draft reused the ch3 total 63,523 for ch19; corrected wherever ch19, ch3 refs left right).
- NEXT: LIVE A/B per docs/RUNBOOK-live-client.md (stamp r82, run with AOC_STORAGE_CH19_GENERATIVE 1):
expect the spell bar populated, ZERO TargetStorage drops, ZERO dependency-queue lines, the minted trio
resolving on ch19, error profile = baseline. If clean: flip default ON (r83) - the tail's generative
share becomes 63,514/151,108 and the remaining tail debt = 971 + the 972-983 chunk.

### 2026-11-12 - round 83 (r82 LIVE A/B VERDICT: ch19 generative PROVEN on W1/W3; the Equipment zero-fill is INVALID - Mismatch-read root-caused; interim scope shipped, NO flip):
- THE RUN (user, stamp r82, AOC_STORAGE_CH19_GENERATIVE 1): in-world, everything looked the same - but the
error grep this round was EXHAUSTIVE (every Error-severity line classed), and it found what r76c/r77's targeted
greps (TargetStorage/dependency classes only) missed: 'ReceivedRPC: ReceivePropertiesForRPC - Mismatch read.
Function: ClientReceiveStoragePayload' - once per channel: pawn (ch19 W2) and PC (ch3 W2). CORRECTION, honest
record: the ch3 half means the r77-verified default-ON path has carried this error since r76b; my 'zero errors'
claims for r76c/r77 were scoped by class and simply did not include it. The known-baseline families are
otherwise exactly preserved (6x corrupted-packet/IsError pairs at seq 15968-16005, tether/node-audio/StringTable
benigns); zero TargetStorage drops; zero dependency queues; ability triggers present; no disconnect.
- ROOT CAUSE (TmpW2Diff.cs, the non-zero run map): the captured ch19 W1/W3 bodies carry ONLY the two pin u32s
(f1@body+64, f2@body+546) = exactly our zero grid - that is why they parse CLEAN generatively (and why
completions 13,338/18,694 landed with the minted trio resolving: the envelope h108/128 + 7-bit read + grid
machinery is FULLY PROVEN). The captured W2 (Equipment) body carries 1,563 non-zero runs - real item records
(~1,273b stride, the r75 datum). FItemStorageData's client read is CONTENT-SHAPED (header + records), so an
empty grid does NOT occupy the captured valueBits length: the client consumes less than the declared length ->
Mismatch read -> marks the field cache bIncompatible -> EVERY later ClientReceiveStoragePayload on that actor is
silently skipped (in the r82 run that dropped the pawn's 971 ResourceStorage push - the only functional delta
vs baseline, invisible to the user but real).
- INTERIM SHIPPED (r83): Ch19WindowIndex maps 959/967 ONLY - W2 (962, 30,424b) stays verbatim-remapped (which
has parsed clean in every prior session) so the pawn cache stays healthy and 971 lands again. Gate stays DEFAULT
OFF. Ch19Containers[1] + the W2 grammar/walk tests stay (the geometry is decoded and pinned; only the
CONTENT semantics are missing). Chain test re-scoped: gate ON swaps 7 bunches, 3..7 + 12..24 byte-identical.
- SUITE: Aoc.GameServer.Tests 580 passed / 5 skipped / 0 failed (TmpW2Diff x3 diagnostic + the re-scoped
chain swap test); targeted 53/0.
- NEXT (the combined re-verify, stamp r83, flag 1): expect in-world + bar + Quick Wit + ZERO 'Mismatch read'
ANYWHERE + ch19 completions 13,338 (959) + 18,694 (967) + 29,903 (962 verbatim, clean) + 5,150-then-chunk as
baseline. If clean: ch19 flips at 33,090 generative bits; full trio (63,514) + the ch3 W2 repair both wait on
P6-b = the FItemStorageData item/slot grid decode (FastArray-delta semantics, r69 header form; W1/W3 zero-grid
+ the r82 client log as the control oracle). The ch3 W2 known-defect note rides the ledger until P6-b.

### 2026-11-12 - round 84 (r82 A/B VERDICT + W2 root-cause + CORRECTION + interim + flip: ch19 W1/W3 generative DEFAULT-ON, confirmation run pending):
- THE RUN (user, stamp r82, AOC_STORAGE_CH19_GENERATIVE 1): in-world, functionally unchanged, 6 ability-trigger
lines, no disconnect. Exhaustive Error-severity census (the lesson this round): known baseline families ONLY,
plus a NEW class x2 - 'ReceivedRPC: ReceivePropertiesForRPC - Mismatch read. Function: ClientReceiveStoragePayload'
once per channel: PlayerPawn (ch19 W2, NEW) and AoCPlayerController (ch3 W2, PRE-EXISTING since r76b).
- CORRECTION (honest record): the r76c/r77 'zero errors' claims were grep-class-scoped (TargetStorage/dependency/
error-line counts by those patterns) - this Mismatch class was not in the scan. The ch3 W2 defect has shipped
default-ON since r76b. Functional impact so far: none observed (the bar law - W1 completes first; the functional
trio is ch19's), but the defect poisons the PC ClientReceiveStoragePayload field cache (r82 timeline: W1 clean ->
W2 Mismatch -> W3 SKIPPED via FieldCache bIncompatible).
- ROOT CAUSE (TmpW2Diff run-map, offline): the captured W1/W3 bodies carry ONLY the two pin u32s (@64/@546) =
exactly our zero grid (hence they parsed CLEAN generatively - completions EXACT 13,338/18,694, minted trio
resolved: envelope h108/128 + grid machinery FULLY PROVEN live). The captured W2 body carries 1,563 non-zero runs
(item records, the ~1,273b stride from r75) -> the client's FItemStorageData read is CONTENT-SHAPED: a zero-filled
Equipment consumes LESS than the declared valueBits -> Mismatch read. LAW: a captured storage window's length
survives zeroing ONLY if the capture was itself empty.
- INTERIM (r83 scope, shipped r84): StoragePayloadEmitter.Ch19WindowIndex = 959/967 ONLY; Equipment (962, 30,424b)
+ the 971 ResourceStorage push + the 972+ chunk ride verbatim-remapped (the bytes that parsed clean in every
session up to r82). Ch19Containers[1] + its grammar/walk tests KEPT (the geometry is decoded; only the content
semantics are missing - they are P6-b's). Chain test re-scoped: ON swaps 7 bunches, 3..7 + 12..24 byte-identical.
- FLIP (r84): AOC_STORAGE_CH19_GENERATIVE DEFAULT ON, justified by component-wise live proof (every byte set of
the new default path has parsed clean live in its own slot sequence; the poison mechanism is removed by
construction). THE CONFIRMATION RUN IS PENDING: stamp r84, NO flag needed. Pass = ch19 completions
13,338/29,903/18,694 + PAWN-side ZERO Mismatch/zero bIncompatible + zero TargetStorage/dependency + bar/Quick
Wit as baseline. The 2 PC-side bIncompatible lines = the known ch3-W2 defect - not regressions. Rollback: gate 0.
- DEBT: tail 151,108 -> 118,018 captured (-33,090 generative); session debt ~419,660 -> ~386,570 (ledger rows
hold until probe deletion, G5). NEXT: P6-b = the FItemStorageData item/slot grid decode (FastArray-delta
semantics, r69 header form; controls = the proven W1/W3 zero grids + this run's log timeline) -> EMPTY-BUT-VALID
Equipment on BOTH channels -> full 63,514 + the ch3 repair (PC cache healthy, ch3 W3 lands). Then 971
assessment, the 972-983 component chunk, morph rung-3 IDA, P4b, P5 revisit, P7.
- SUITE: Aoc.GameServer.Tests 580 passed / 5 skipped / 0 failed (Ch19StorageWindowsTests x14 incl. the re-scoped chain swap + the W2-not-generative pin); host builds (stamp r84).

### 2026-11-12 - round 84b (r84 CONFIRMED DEFAULT-ON, no flags - P6-a interim CLOSED LIVE):
- THE RUN (user, stamp r84, NO flags): in-world, functionally unchanged. Pre-registered pass criteria met EXACTLY:
ch19 completions 13,338 (W1 gen) / 29,903 (W2 verbatim) / 18,694 (W3 gen); PAWN-SIDE ZERO Mismatch read, ZERO
bIncompatible (PlayerPawn_C absent from the whole error ledger -> field cache healthy -> the 971 ResourceStorage
push parses again, zero TargetStorage drops); zero dependency-queue lines. The PC side shows EXACTLY the known
ch3-W2 footprint (1 Mismatch + 2 bIncompatible - the documented pre-r76b defect awaiting P6-b, not a regression).
All remaining Error lines = the pre-existing baseline families (IsError/corrupted-packet x5, tether x2, node-audio x2).
- P6-a (interim scope) IS NOW DEFAULT-ON LIVE-PROVEN: the ch19 tail rides 33,090 generative bits (W1 Backpack +
W3 QuestStorage, h108 pawn space, minted trio); 962/971/972-983 verbatim. Tail captured 118,018; session debt
~386,570. Gate rollback remains AOC_STORAGE_CH19_GENERATIVE 0.
- NEXT = P6-b (the Equipment unlock): decode the FItemStorageData item/slot grid semantics from the captured W2
(controls: the now-triply-proven W1/W3 empty grids + the r69 FastArray-delta header form; TmpW2Diff run-map as
the index) -> emit EMPTY-BUT-VALID Equipment -> W2 generative on BOTH channels (+60,851 captured bits removed:
ch19 30,424 + ch3 30,427) -> the PC field-cache defect DIES -> ch3 W3 lands + full 63,514/63,523 trio. Then:
971 assessment, 972-983 component chunk, morph rung-3 IDA, P4b, P5 revisit, P7.

### 2026-11-12 - round 85 (P6-b: THE STORAGE GRID LAW CRACKED - empty-but-valid Equipment on BOTH channels + generative 971; the r82 defect closes):
- THE LAW (from the SDK + three-point capture arithmetic): FItemStorageData on the wire = valueBits
837 + 89 x SlotCount - [flag 1][guid 128][fixed body 708][SlotCount x 89-bit FItemStorageNode records;
the server sends ONE NODE PER SLOT and an EMPTY node is 89 zero bits]. Verified: Backpack 13,297 = 837+89x140,
Quest 18,637 = 837+89x200, 971 Resource 5,109 = 837+89x48 - three containers, one line. Equipment's captured
29,846 = the same base + 14,235 of item payload (14 design-id records; FItemInstance is the variable part,
SDK structs :17677 FItemStorageData / :11623 FItemStorageNode). The client's RPC read consumes EXACTLY the
base + records - so the r82 zero-filled Equipment (29,846 declared) left 14,235 bits over -> Mismatch read.
- SECOND FIX en route: the shipped Equipment f1=41 was an r75 read artifact - every capture has f1(@body+64)
== f2(@body+546) == SlotCount. Equipment = 166/166 on both channels.
- SHIPPED (r85, DEFAULT path): law-length empty Equipment windows - ch3 W2 processed 15,655 splits
[521,7616,7616,423], ch19 W2 15,652 [521,7616,7616,420]; the 971 push GENERATIVE (single full reliable bunch,
5,150 bits = law-exact size, TargetStorage = the r40 bind contract 10341556|60|1860730596 - not a fixture
reference, the bind key); Ch19WindowIndex 959/962/967/971 -> trio + single. The tail swap now handles
span!=emit (Equipment consumes the probe's 5 captured fragments, emits 4 with role flags: head=962, mid=963,
final=966's pattern; AppendTailFragment bitsOverride). ch3 storage 12->11 bunches (sequencer seeds by Count -
r76c law intact); ch19 tail 25->24 (contiguous; pdSeq continues from the LAST emitted chSeq - verified).
MTU: every emit fragment <= 7616 (asserted at build).
- EXPECTED LIVE (stamp r85, no flags): completions ch3 13,341/15,655/18,697 + ch19 13,338/15,652/18,694;
ZERO 'Mismatch read' and ZERO bIncompatible ANYWHERE (the PC field-cache poison dies with this - the ch3 W3
lands for the first time since r76b); bar + Quick Wit + loot-UI paths as baseline. Rollbacks:
AOC_STORAGE_GENERATIVE 0 (ch3 trio -> captured) and/or AOC_STORAGE_CH19_GENERATIVE 0 (ch19 -> captured).
- TESTS: StoragePayloadEmitterTests W2 row -> law (166/166/15,655 + 4-split), BuildWindows 12->11;
Ch19StorageWindowsTests W2 row -> law, chain test ON-tail 24 with content+flag-identical 972-983 chunk (one
chSeq slot lower BY DESIGN), W2 + 971 merge-to-buffer, Ch19WindowIndex map asserts; NEW law regression lock
Captured_Containers_Follow_The_Grid_Law (three empty containers exact; Equipment base + payload floor).
Targeted 58/0; full suite below. Instruments: TmpP6bGrid.cs (the run-map forensics), Debugging/output/w2diff.txt.
- DEBT AFTER CONFIRM: ch19 tail captured 151,108 -> ~102,366 (the 972-983 component chunk remains - the
Ability/Stats decode); the ch3 W2 known-defect ledger note CLOSES; session debt ~386,570 -> ~371k. NEXT:
the 972-983 component chunk decode, morph rung-3 IDA, P4b registry, P5 rep-cache revisit, P7.
- SUITE: Aoc.GameServer.Tests 583 passed / 5 skipped / 0 failed (law lock + re-scoped chain tests included); host builds (stamp r85).

### 2026-11-12 - round 85b (r85 CONFIRMED LIVE, no flags - the storage windows are FULLY GENERATIVE on both channels; + debt erratum):
- THE RUN: in-world, everything normal. EVERY pre-registered criterion met EXACTLY: ch3 trio completions
13,341/15,655/18,697 + ch19 trio 13,338/15,652/18,694 (every window at its GRID-LAW length); ZERO 'Mismatch
read' and ZERO bIncompatible ANYWHERE - the field-cache poison that ate ch3 W3 since r76b and the pawn's 971
push in r82 is DEAD; the ch3 QuestStorage window lands for the first time; the 971 push parses (no
TargetStorage/field-cache lines; the 5,150-bunch law-exact ResourceStorage window needs no completion line -
it is a single full bunch). Remaining Error categories = the known benign set only (LogNetTraffic
corrupted-packet/IsError family x12 = baseline retransmit variance, node-audio x2, tether x2).
- ERRATUM (honest book - the ledger is sacred): round-85's forward numbers "tail ~102,366 / session ~371k"
were wrong - they subtracted the EMITTED law length of Equipment (15,652) instead of the REPLACED CAPTURED
fragment total (30,424 + 971's 5,150 = 35,574). CORRECT after r85-confirmed: ch19 tail captured =
151,108 - 68,664 = 82,444 (exactly the 972-983 component window - the storage chunk 959-971 is FULLY
generative); session debt = 419,660 - 33,090 (r84b W1/W3) - 35,574 (r85 W2+971) = ~350,996. Stamp prose
corrected in source (text only, behavior unchanged; the r85 binary you ran stands as proof of behavior).
- LEDGER STATE: ch3 storage + ch19 storage trio + 971 = GENERATIVE DEFAULT-ON LIVE-CONFIRMED (rows stay
Splicing until probe deletion at G5 per policy; notes carry the r85/r85b truth). The P6-a/P6-b arc is CLOSED.
- NEXT (board): (1) the ch19 972-983 COMPONENT WINDOW decode (82,444b: the 4,209b 25-export re-registration
pInit + the pawn component-state changelist stream - Ability ~13.9k + Stats ~57.5k property writes + the 983
AppearanceIDs equip delta - the last tail capture); (2) morph rung-3 IDA (ord-7 FStructProperty); (3) P4b
registry (105,145b); (4) P5 rep-cache revisit; (5) ch77 reply functional track; (6) P7 certification.

### 2026-11-12 - round 86 kickoff (P6-c OPENED: the 972-983 component window - complete block inventory recovered; committed 3647a89 = the r85/r85b storage arc):
- COMMITTED: 3647a89 (the grid law, law-length Equipment both channels, generative 971, live-confirmed; tail
captured now ONLY this window). Then P6-c sweeped: TmpP6cComponentSweep / BoundaryScan / ChainScan (scratch).
- THE TRUTH (r75's decode, re-validated this round - the blk consumed sizes sum EXACTLY to 78,235): the window
= 4,209b GUIDExport pInit (25 re-registrations) then NINE blocks -
  [0] ActorRootRepLayout pawn-root payload 477 (the r53 self/PS/Controller root-chain);
  [1] StablyNamed Alignment 977; [2] StablyNamed BaseCharacterInfo 2,868; [3] StablyNamed CombatInfo 18;
  [4] StablyNamed Ability 13,891 (the granted-abilities initial state - the 985-lineage semantics);
  [5] DynamicSubObject Stats 57,551 (CREATE + initial attributes - the FastArray-delta grammar family, cf. the
      r60/r61 ch77 ULevelingComponent precedent + r69 header form; calibration values known: Str24/Dex24/...);
  [6] StablyNamed OwnerInfo 466; [7] StablyNamed Appearance 649 (the equip/AppearanceIDs delta);
  [8] StablyNamed ResourceStorage 22 (class = the minted 0x9AA9372C55719A2D).
- SWEEP FINDING (diagnostics-side, flagged not blocking): the production ContentBlockReader with
forceUnconditionalGuid MIS-SIZES block[0] ActorRootRepLayout at this stream position (read 17,574 vs the true 477
- the RepLayout-block header sizing form in our reader disagrees with the r75 hand-parser; the client parses the
verbatim bytes fine). Affects only offline walks; P5's ActorRootRepLayout wall likely shares this reader gap -
RESOLVE IT FIRST inside P6-c (it may UNLOCK the P5 rep-cache revisit for free).
- PLAN: (1) reconcile the RepLayout header sizing in ContentBlockReader against this window + the ch6 block
(small IDA pass on ReadContentBlockHeader's bHasRepLayout branch); (2) decode the four SMALL blocks
(root-chain 477 known-form, CombatInfo 18, OwnerInfo 466, Resource 22) -> first generative sub-window slice;
(3) Ability + Stats = the v80 x64dbg capture job (component-state parse tree, per the iteration-economy law -
ONE instrumented run resolves the framing + per-handle widths, reuse the v45/v55 BP family);
(4) emit behind AOC_COMPONENTS_GENERATIVE gate-OFF -> A/B -> flip. Scratch: TmpP6c*.cs + output/p6c_*.txt.

### 2026-11-12 - round 86 (P6-c: content-block framing GROUND TRUTH via IDA + the TRIAGE gate AOC_DROP_CH19_COMPONENTS ships OFF):
- IDA (session on AOCClient-Win64-Shipping.exe.i64; imagebase 0 - use RVA): the content-block machinery is
  now fully mapped - `sub_3F2C340` = ReadContentBlockHeader (bit0 bHasRepLayout -> out a4, bit1 bIsActor ->
  return the channel actor; sub-object guid via the vtable+832 object serializer; deleted/outer bits per
  EngineNetVer 0x1E/0x12), `sub_3F2DA40` = ReadContentBlockPayload (**payload size = SIP via archive
  vtable+408 ONLY for non-actor blocks; the actor flag (archive byte 41 bit 1, set by the header) takes the
  zero-bit sub-reader branch**), `sub_3F2A2A0` = the block iterator (ReplicateContentBlock): blocks read
  back-to-back until the archive is exhausted (no outer wrapper), and an ACTOR-flagged block BREAKS the
  loop - outside the actor-open path (conn+240 bit 0 clear) it enqueues CONNECTION ERROR 78; apply failure
  = error 77. FACTS: (a) our ContentBlockReader's ActorRoot payload-SIP model cannot be what the client
  does for this window; (b) the anchor scan proves the component guid triples (0x9DCCxx = 103415xx,
  |60|1860730596) occur ONLY in the 972 pInit EXPORT region (bits 33..2769, ~450b apart = the entries'
  path+guid+outer records) - content refs there are NOT full-128-bit form; (c) heuristic AND forced walks
  agree (@4209: 17,574 + 11,784 root blocks then garbage at 33,611, not a bunch boundary) - the r75 nine-block
  map and the production reader DISAGREE; the window's offline walk stays unresolved.
- DECISION (iteration economy + r74 h69 playbook): stop reverse-engineering the framing of bytes we may not
  even need. The 972-983 chunk is the LAST tail capture (82,444 b); its semantic question is "what does it
  deliver beyond ch4 spawn state + ch77 stats + the pawn deltas?" -> answer it LIVE with ONE A/B: new gate
  **AOC_DROP_CH19_COMPONENTS (DEFAULT OFF = today's verbatim replay)**; ON = zero bunches for 972-983
  (AppearanceChainEmitter tail loop skips ChSeq>=972; no chSeq slot consumed -> pdSeq continues contiguously,
  r76c seed law intact; PawnPostInitDeltaEmitter verified guid-free, cannot strand refs; component ch19
  registrations were only ever CONSUMED inside the dropped chunk - minted trio rides Ch19StorageExports,
  the 971 bind is self-contained). EXPECTED ON: in-world + model + bar + live stats + Quick Wit + no new
  error classes; ANY regression names the exact block (root-chain 477 / Alignment 977 / BaseCharInfo 2,868 /
  CombatInfo 18 / Ability 13,891 / Stats 57,551 / OwnerInfo 466 / Appearance 649 / Resource 22).
- If CLEAN -> delete the chunk + the TailProbe component-region replay (debt -82,444 -> session ~268,552)
  and P6-c CLOSES as a retirement, not an emitter. If NOT clean -> the breakage scopes the generative
  window to the required block(s); the v80 capture job applies only to the survivors.
- Wiring: CommandLineArgs + gate read + log in NativeConnectSequencer; BuildChain(..., dropCh19Components);
  test BuildChain_DropComponentsTriage_RemovesThe972Chunk (24->12 ON / 13 replay-drop / last bunch = the
  5,150-bit 971 push / window bunches byte-identical). BUILD STAMP r86b. Scratch: TmpP6cFragGeometry.cs
  (fragment map: window = frags 13..24 = 4,209 + 7,616x10 + 2,075; all-reliable; pInit only at 972,
  pFin only at 983).

### 2026-11-13 - round 87 (r86 TRIAGE VERDICT LIVE: the 972-983 chunk is LOAD-BEARING in four distinct ways - the conversion is a GENERATION job, not a retirement):
- Run: r86 build + AOC_DROP_CH19_COMPONENTS 1. In world, but broken: (1) NO stat values (Str/Dex/Int...), (2) NO armor/weapons rendered,
  (3) pawn stuck in FALLING animation, unmovable, (4) Quick Wit on the bar but DISABLED. Default path (gate OFF) unaffected.
- Log forensics (AOC.log 2026-11-13): ZERO new error classes - only the known benign families (IsError-after-ReceivedNextBunch x6,
  corrupted-packet acks, node-audio ZOI, tether sink). All four failures are SILENT missing replication state, not wire violations.
- KEY STRUCTURAL FACT (LogNetPackageMap): ALL component OBJECTS exist and load fine WITHOUT the chunk - AlignmentComponent / BaseCharacterInfo /
  CombatInfo / AbilityComponent / StatsComponent / Character Appearance / OwnerInfo / ResourceStorageComponent all get path registrations
  (checksum 0) + InternalLoadObject from the ch4 spawn path (pawn outer = 16777218 / PlayerPawn_C_2147479045). => the chunk does NOT create
  components; it carries their INITIAL VALUE STATE.
- SYMPTOM -> BLOCK map: no stats = StatsComponent attributes (the 57,551b block; ch77 applies MODIFIERS, the BASES ride here);
  no equipment = AppearanceIDs delta (649b block + the 983-only equip slots - r52 law); falling/immobile = Alignment (977) and/or
  BaseCharacterInfo (2,868) locomotion mode state; Quick Wit disabled = AbilityComponent state (13,891b; the icon rides the 985 push, the
  system init/inputs live in the dropped block). Root-chain 477 + CombatInfo 18 + OwnerInfo 466 + Resource 22 = still unassessed (masked
  behind the loud four).
- P6-c SCOPE LOCKED: generate the component initial-state values. Emission pattern = the LIVE-PROVEN LevelingComponentEmitter precedent
  (DynamicSubObject/StablyNamed block + PostV3PropertyStream records over client-registered path guids) - NOT bit-replays of the capture.
  Next = the v80 x64dbg instrumented capture (v45/v55 BP family): with the DEFAULT full replay, dump per-block (component, property handle,
  len, value) tuples while the client applies the 972-983 payloads -> the semantic inventory + per-handle widths in ONE run
  (iteration-economy law). The drop gate stays OFF by default and is kept as a triage instrument.

### 2026-11-13 - round 88 (v80 CAPTURE DELIVERED: nine-block geometry CLIENT-VERIFIED bit-exact; payloads = walk-chain form (r72 law holds) - the generative path = SDK-typed chain construction):
- v80 run (r86b, no flags, BPs: HDR/PAY/APPLY/LIST/HANDLE/LEAF/BEGINPLAY). THE 972-983 APPLY ARCHIVE = tot 78,235 (post-pInit) and the
  client's OWN ReadContentBlockHeader positions tile it EXACTLY at r75's consumption table: 495/1,124/3,015/157/14,038/57,706/613/796/291.
  => r75 framing CONFIRMED by the client; our production ContentBlockReader is the mis-framer for this window family (compact-ref headers).
  Header bits per block (consumed-payload): root 18 ([1][1]+SIP), sub-objects 139-155 (tag + guid-form + stably + SIP), Resource 269 (+class ref).
- Per-block APPLY+LIST correlation (Debugging/output/v80_block_geometry.md): root-chain -> LIST actor=PlayerPawn_C (cnt 4); Alignment (cnt 6);
  BaseCharacterInfo (cnt 21); CombatInfo (cnt 10, 1 record); Ability (231 LEAF value-applications, cnt ~30); Stats (0 LEAFs - array-delta
  family, cnt ~21); OwnerInfo (cnt ~33); Appearance (cnt 2); Resource -> ResourceStorageComponent (cnt 1). LIST cnt = field-space size per
  component = the SerializeInt handle maxes for construction.
- Bonus client-observed geometry captured for free: ch19 OPEN region tot=29,603 = SNA 0..487 + 350/468/229/139x5/269/27,105(morph) blocks;
  window-B generative archive 3,189 = [275][2,775 XPTracker][139] (r70 block live-confirmed at the client level); W1/W2/W3 ch3+ch19 single-
  block archives = exactly our emitted completions (13,338/15,652/18,694 + 13,341/15,655/18,697); ch77 tot=123,841 SNA@0..388 + one 123,453b block.
- Offline decode attempt (TmpP6cDecodeNine.cs -> v80_decode.txt): flat PostV3 [SerializeInt(h,max)][SIP][val] tiling finds NO max on 8 of
  9 payloads (CombatInfo vacuous) => payloads are WALK-CHAIN records (r72 law: runtime SerializeItem widths; static tiling impossible without
  per-type knowledge). CONSTRUCTION PATH = SDK-typed chains: component property lists from the Dumper-7 class dumps (r53-D law: Dumper-7 decl
  order = chain ordinals, functions excluded; r45 map method for the flattened space + the v45/v79 builder-insert BPs available as v81 if a
  live ordinal dump is needed). Independently-known semantics ALREADY exist for FOUR blocks: root-chain (r53's exact form - currently only
  remapped, not built), OwnerInfo (r31 16/16 prop map), Appearance + 983 equip (r52 record structure + the store's equipment), Resource (22b).
  The four SYMPTOM blocks (Stats bases, Ability init 14k, Alignment, BaseCharacterInfo) need the typed construction; known calibration
  (Str24/Dex24/Con30/Int60/Wis36/Men30) + dbc design data feed it.
- NEXT (no user run yet): SDK offline pull of the component class property tables + first typed chain build for the SMALL blocks behind a new
  gate; v81 (builder-insert fname dump filtered to these components' LIST node pointers) ONLY if the ordinal bases can't be pinned offline
  (r39c law: identity does not verify order - the pin may need the one live run).

### 2026-11-13 - round 89 (P6-c GRAMMAR CRACKED: 7 walk-chain blocks + 2 property streams; the STATS FASTARRAY form decoded offline to the bit - h3 = THE SIX PRIMARY STATS at calibration values):
- IDA (session 885c0200): sub_3F2DC60 ReadPropertyChangeHeader + sub_3F2F820 APPLY driver fully decompiled. APPLY: bHasRepLayout -> walk-chain sub_44E4A40 over the WHOLE payload, then the LIST loop; else straight to the loop. Header mode B: handle = bounded SerializeInt Max = firstRange.start + 1 + firstRange.count (range nodes: start@+0, next@+8, props@+0x20, count@+0x28 - the v80 LIST BPs were printing r8 = a3 = these nodes), then NumPayloadBits varint (sub_14F5750), SetData window; NO terminator - streams end at exhaustion; unknown-handle records = length-skipped applies.
- GRAMMAR CLASSIFICATION from the v80 log (per-block LIST/HANDLE/LEAF correlation): 7 of 9 blocks are pure WALK-CHAIN (1 LIST + 0 HANDLE = walk-chain ate everything): root(PlayerPawn_C)/Alignment/BaseChar-prelude/Combat/Ability(231 LEAFs)/Owner/Appearance/Resource. LEAF counts: 6/1/6/1/231/0/3/4/1. Stats = PURE PROPERTY STREAM; BaseChar = 164b walk-chain prelude + ONE record.
- LIST dword decode = per-component field ranges: root 193/4, Alignment 2/6, BaseChar 17/21, Combat 17/10, Ability 2/30(+28), Stats 2/21(+20), Owner 2/34(+31), Appearance 4/2, Resource 14/1. HANDLE h-values: the high dword is stack garbage (0x2B), the LOW dword is the real handle - Stats = {3,5,6,10}, BaseChar = {28}.
- STATS STREAM TILES EXACTLY (offline, flush + all four client anchors bit-exact): [SerializeInt(h,24)][SIP(bits)][window]; h3=43,265b h5=12,417b h6=1,537b h10=241b; handles 3/5/6/10 vs range [2,23) = flattened UAoCStatsComponent net space (base UAoCActorComponent contributes 2). SDK: the 9 own Net props = 4x FStatInt32Rep + 4x FStatFloatArrayRep (all FFastArraySerializer) + CurrentEffects(FEffectInstArray, RepNotify) + CrowdControlState(RepNotify).
- FASTARRAY WINDOW FORMAT (engine = UE5.6 FastArraySerializer.h per binary strings; R69's 161b header form VERIFIED to generalize): window = [u32 alloc][u64 0][u32 changed][1b 0][u32 tail] = 161 bits, then N x 128-bit records [u64 recordGuid][float32 value][u32 instanceId], then a 96-bit trailer [u64 guid][float32]. LAW: changed = 2N + 2 (exact on all four windows). zero64 check passes on all windows.
- SEMANTIC HIT: h3 r0..r5 = the six primary stats AT CALIBRATION: 30/24/24/30/60/36 (Con/Str/Dex/Men/Int/Wis), instanceIds 4,6,8,10,12,15, recordGuids = instance-family 0x0000634d499c567a-7f (predicted-form ids, NOT design ids); 330 further records mix design ids (0x5429E3-E7 family) + instance ids; h5 (95 recs) / h6 (10 recs, values 80.0/1.0 + design ids) = the secondary rep scopes; h10 = header + trailer only (changed=2, N=0).
- CONVERSION PLAN (first increment): StatsStreamEmitter behind gate AOC_CH19_STATS_GENERATIVE (ship OFF): emit the Stats block as our own stream = h3 record set built from our state model (the six primary stats at the calibration/creation values + fresh-session-minted instance ids) + sparse-skip h5/h6/h10 (r47 sparse tolerance precedent; XPTracker r70b live-proved sparse chains); header fields from the changed=2N+2 law. A/B = stats appear with the tail capture dropped for that block.
- Scratch this round (throwaway, not shipped): bit-level window probes vs ch19_tail_fragments.json; fname decode of the LIST names (PlayerPawn_C/BaseCharacterInfo/CombatInfo/ResourceStorageComponent named; the other five component names absent from the sparse dict dump).
- SHIPPED increment 1 (same day, gate `AOC_CH19_STATS_GENERATIVE` DEFAULT OFF, stamp r89): StatsStreamEmitter.cs - WriteStatsBlock = [0 bHasRepLayout][0 bIsActor][minted StatsComponent 128-bit guid][1 bStablyNamed][SIP(payload)] + sparse payload h3-ONLY ([SerializeInt(3,24)][SIP(windowBits)][161b fastarray header (alloc 16 / changed 2N+2 = 14 / tail 2) + 6 x [u64 recordGuid][f32 value][u32 instanceId] at the r60 calibration values + 96b trailer]); h5/h6/h10 sparse-skipped (r47/r70b precedent). AppearanceChainEmitter.EmitComponentWindowWithStats: merge the 12 captured window fragments (82,444b), ApplyGuidRemaps, splice the generated block into merged bits [23,038..80,744), re-fragment captured-head-first (4,209) then 7,616 units -> 12 bunches -> 4 (~25.9k total; ~77,244 captured bits retired); roles clone the capture's per-position flags (the head keeps its pInit pme export section); AppendTailFragment gains genBitsOverride for the per-bit provenance split. NativeConnectSequencer passes the gate (+ [Sequencer] 'STATS BLOCK GENERATIVE' marker; takes precedence over the drop gate). Tests StatsStreamEmitterTests x6: fastarray grammar flush decode, mode-B block decode to the exact end, no-captured-guids scan, gate-OFF byte-identical, the swap replaces EXACTLY the stats range (head/tail regions bit-identical to the remapped replay), role/seq geometry. Suite 599+154+9 green. TEST-ENGINEERING NOTE: Ue5BitReader is a STRUCT - any helper taking it must use ref or the position advance is lost into the copy (this bit the first test draft).


### 2026-11-14 - round 90 (P6-c r89 POST-MORTEM: THE TRUE FAST-ARRAY DELTA GRAMMAR (IDA sub_33CD100 + THE LIVE CLIENT TRACE); STATS BLOCK REBUILT BIT-EXACT - SAME-SIZE SWAP, FULL h3/h5/h6/h10 OP TABLES):
- LIVE A/B VERDICT (r89 run): entered the world but NO stats visible (empty stat bar, Quick Wit not enabled, broken movement - jump floated away). THE CLIENT LOG WAS DECISIVE: LogNetFastTArray "Received [8/0]." / "Read NumChanged: 7 NumDeletes: 0." / "New. ID: 2/4/6/8/10/12/15. New Element!" - our six stat records PARSED (7th op = the r89 'trailer' read as a dup op); the framing survived, the CONTENT was insufficient: the stat state renders from the captured character's FULL op set (h3's 337 ops + h5 + h6 + h10), all sparse-skipped in r89.
- GRAMMAR CORRECTION (IDA session 2bb6feea: sub_33BF980 generic FastArrayDeltaSerialize entry -> (a3+256)&4 dispatch -> sub_33C14A0 variant dispatcher; sub_33CD100 header reader = 4 x u32 + N x u32 repid table): TRUE window = [u32 A][u32 0][u32 0][u32 D][1b 0] (129 bits; A/D = advisory server bookkeeping - captured values preserved: h3 835/670, h5 339/192, h6 43/22, h10 5/2) then ops x [u32 NetId][u64 Record][f32 Value] (128 bits each) bounded by WINDOW EXHAUSTION (D is NOT the count bound); NO trailer. The r89 model (161b header + changed=2N+2 law + 96b trailer) was a byte-pattern fiction: the 'stray 33 bits' = op0's NetId (=2) and the 'trailing instanceIds' = the NEXT op's NetId.
- RECORD SEMANTICS CONFIRMED: Record = opaque int64 design-encoded stat key, session-independent (0x0000634D499C567C -> STR 30.0, resolved BOTH by the r60 calibration and the r89 live client trace). h10 = 112-bit special element [u32 NetId=2][u64 Record=0x5429E401E1D60000][u16 0x0000] (the earlier '0x32a1 tail' was an over-read into the following block's bytes).
- CONVERSION (canonical pattern = extracted op tables re-encoded through OUR writers, r57 ch77 precedent): BaseCharacterStatOps.cs generated from ch19_tail_fragments.json - H3 337 ops (six primaries at the r60 calibration + sentinel NetId=670 last), H5 96 ops, H6 11 ops (first = the 90.0 bases), H10. Python mirror re-encode = 57,706 bits, ZERO mismatches vs the capture's Stats range [23,038..80,744). StatsStreamEmitter rewritten to the true grammar; WriteStatsBlock no longer takes a records param (the full tables are the content model; per-character stat STATE comes when the stat model lands - the block content is the character's replicated fast-array DELTA, currently the captured default-character set).
- SAME-SIZE SWAP: gen block size == captured block size (57,706) so the 972-983 window keeps its exact 12-bunch geometry (sizes [4,209, 7,616 x10, 2,075]); the wire is IDENTICAL to the working remapped replay except the block guid triple (written as the MINTED StatsComponent id - the same value ApplyGuidRemaps produced). Debt: 57,706 captured bits retired WHEN LIVE-PROVEN; 24,738 remain in the window (pInit head 4,209 + the eight other blocks = increment 2).
- TESTS: StatsStreamEmitterTests rewritten x7 - window-grammar flush decode, all four members decode to the exact end (57,706 / payload 57,551 / windows {43265, 12417, 1537, 241}), calibration anchors + table sizes, no-captured-session-ids, gate-OFF byte-identical, FULL swapped window BIT-IDENTICAL to the remapped gate-OFF window (the r90 same-size property; the flagged risk that ApplyGuidRemaps could rewrite inside the capture-identical payload did NOT materialize), capture roles/contiguous seqs. Suites 600+154 green (5 pre-existing skips). Fixups: the generated BaseCharacterStatOps.cs carried 3 cp1252 em-dash bytes (non-ASCII source) + `0x0000u` -> `(ushort)0x0000` (CS0029) - both fixed; sequencer marker + gate comments restated for r90. BUILD STAMP -> r90.
- A/B HANDOFF: rebuild, verify `[HOST] BUILD STAMP: r90`, run with `AOC_CH19_STATS_GENERATIVE 1`. EXPECT EXACTLY the baseline: in-world, stat bar populated (Con 30/Str 24/Dex 24/Men 30/Int 60/Wis 36), Quick Wit usable, movement normal, identical error profile. Rollback = drop the flag. Do NOT combine with AOC_DROP_CH19_COMPONENTS.

### 2026-11-15 - round 90b (R90 LIVE A/B PASSED -> AOC_CH19_STATS_GENERATIVE FLIPPED DEFAULT ON; THE FIRST ch19 COMPONENT-WINDOW BLOCK IS GENERATIVE):
- USER VERDICT (r90 run, flag ON): entered the world; STATS PRESENT (bar populated), QUICK WIT ENABLED + USABLE, movement normal, gear renders on the body. The known-OPEN character-window equipment LISTING (no item rows) is UNCHANGED behavior, not an r90 regression: our generative Equipment storage grid is intentionally EMPTY (r85b law-length empty-but-valid) and the per-item rows = the inventory-model decision tracked in the conversion plan (G4/P4b); body gear rides the still-captured Appearance/983 blocks which r90 does not touch.
- CLIENT LOG CONFIRMATION: the stats window fully consumed by the client's OWN deserializers - "Read NumChanged: 335 / 96 / 11" (the h3/h5/h6 member windows; the 335-vs-337 delta = two ops served via the rep-id-table pass) + "FastArrayDeltaSerialize for StatFloatArrayInstRep. ... Reading" lines = the same decisive-log pattern as the r70b XPTracker proof. Error classes x5 / 16 total: 6x corrupted-packet+IsError pairs (seqs 14980..15015, in-game steady state), 2x unexpected tether message, 2x Wwise node-guid - ALL pre-existing baseline families; CANNOT be swap-introduced (the r90 ON wire is bit-identical to the working remapped replay except the 128-bit minted guid - asserted by BuildChain_StatsSwap_ReplacesExactlyTheStatsBlock).
- FLIP: NativeConnectSequencer default true (0 = rollback to verbatim replay); enum comment + BUILD STAMP r90b. DEBT BANKED: -57,706 captured bits (~350,996 -> ~293,290); the 972-983 window keeps pInit head 4,209 + the eight other blocks (~20,529) = P6-c INCREMENT 2 (walk-chain construction of root/Alignment/BaseChar/Combat/Ability/Owner/Appearance/Resource per the r88/r89 classification, StatsStreamEmitter as the worked pattern). Tests: stamp-quote fix (double quotes inside the WriteLine string broke the build - caught immediately, single-quoted); suites green.
### 2026-11-15 - round 91 (P6-c INCREMENT 2a: THE COMBATINFO BLOCK GOES GENERATIVE - first WALK-CHAIN component conversion; THE CHAIN SOLVER + THE SIP BIT-ORDER TRAP):
- BLOCK MAP (v80 client-verified geometry + the 972 pInit export decode from the r89 tool run): the 82,444-bit window = pInit head [0..4,209) registering 7 named components (AlignmentComponent/BaseCharacterInfo/CombatInfo/AbilityComponent/StatsComponent/OwnerInfo/Character Appearance, outer = the pawn 0x9DCCA2) + the 8-entry marker + nine content blocks: root 495 [4,209), Alignment 1,124, BaseCharInfo 3,015, CombatInfo 157 [8,843), Ability 14,038, Stats 57,706 (r90b DONE), OwnerInfo 613, Appearance 796, Resource 291. All mint ids already exist (block.* fields; the ch4 pawn opens register them - SpawnEmitters.BuildPawnExportEntries).
- CHAIN SOLVER (Debugging/p6c_chain_solve.py): the walk chain [flag 0][SIP visit][typed value]*[SIP 0] with LEAF-count entry counts, strictly-ascending ordinals, typed value candidates, EXACT consumption. UNIQUE solves: CombatInfo (18b) = visit + 1-bit bool 0; Resource (22b) = visit + 5-bit field 0b01011. The other six: 0 or ambiguous solutions offline - they need the SDK-typed rep layout / v81 live ordinal dump (r39c law: identity does not verify order; the 14k Ability chain 231 LEAFs is the heavyweight).
- THE SIP BIT-ORDER TRAP (why the python solver said 'visit 10' and the C# test caught '5'): our WriteSip emits byte = (v & 0x7F) << 1 | cont - the CONTINUATION BIT IS FIRST on the wire, value bits follow; reading the 7-bit groups LSB-first (the offline solver's model) DOUBLE-SHIFTS every ordinal. The first C# bit-exact run failed on exactly that one sextet; CombatVisit 10 -> 5 fixed it and the full-window BIT-IDENTITY test passed. LESSON: python mirrors are exploration; the C# bit-exact-vs-capture assert is the arbiter (the r90 workflow, now with the SIP-layout caveat).
- SHIPPED (gate AOC_CH19_COMBAT_GENERATIVE, DEFAULT OFF, stamp r91): ComponentChainEmitter.cs (WriteCombatInfoBlock = [1][0][minted 128 guid][1 stably][SIP 18][flag 0][SIP 5][bool 0][SIP 0], 157 bits); AppearanceChainEmitter EmitComponentWindowWithStats refactored to a REGION LIST (Combat + Stats swaps compose, overlap-checked, still same-size so the 12-bunch split is untouched); sequencer gate + [Sequencer] 'COMBAT BLOCK GENERATIVE (r91 walk chain)' marker. Tests CombatBlockSwapTests x4: emitter flush-decode (157 bits, all fields), full swapped window BIT-IDENTICAL to the remapped replay (the r90 strongest oracle) + region-vs-independent-rebuild + minted-id scan (captured 10341542 absent), stats+combat BOTH swaps identical, gate-OFF byte-identical. Debt when proven: -157 captured bits (the region becomes our emitter's output).
- NEXT (increment 2b): Alignment (1,124) / root (495) / BaseChar (3,015) / OwnerInfo (613) / Appearance (796) / Ability (14,038) = ~20,081 bits left in the window + pInit 4,209; per-block = decode the chain to typed entries (SDK-typed rep layout; Appearance shows a repeating 152-bit element rhythm + a constant 0x489F847183A7516A = the equipment records the r52 record structure predicts), then emit + bit-exact + swap. The A/B for r91 = flag ON: expect EXACTLY the baseline (wire is bit-identical to the working replay - any deviation is a swap bug, not a semantics risk).
### 2026-11-15 - round 92 (P6-c INCREMENT 2b: THE RESOURCESTORAGE BLOCK GOES GENERATIVE - dynamic sub-object header + the bind-contract identity; class-guid identity PROVEN on the wire):
- THE BLOCK: the ch19 972-983 window's LAST content block, window bits [82,153..82,444) (291 bits).
  Header = the DYNAMIC sub-object form [1 bHasRepLayout][0 bIsActor][obj 10341556|60|1860730596]
  [0 bStablyNamed][0 bDeleted][class guid][1 bOuterIsActor][SIP 22]; chain (r92 offline-unique
  solve with the corrected cont-first SIP reader): [flag 0][SIP 3][5-bit 0b01011][SIP 0].
- THE IDENTITY CONTRACT: the object triple = ResourceStorageBind.CapturedObjId/ServerId/Randomizer -
  the value the ch3 bind CREATES, the TargetStorage of the ch3 storage windows, referenced by the
  971 push and the OwnerInfo chain (window bit 81,213); renaming it is a family task, NOT this
  block's. The class guid = ResourceStorageBind.ClassGuid() = the CLIENT'S deterministic
  RegisterNetGUIDFromPath mint for /Script/GameSystemsPlugin.ResourceStorageComponent
  (0x9AA9372C55719A2D|0|0 = 11144499416456600109) - the resource tests went GREEN FIRST RUN,
  independently proving captured header == client mint == our constant (and the
  AOC_RESOURCE_CLASS_GUID override keeps this block + the fragA export entry consistent by
  construction, the r42/r46 laws intact).
- SHIPPED: ComponentChainEmitter.WriteResourceBlock + region list in EmitComponentWindowWithStats
  (r91 refactor pays off: regions sorted + overlap-checked, generic assembly); gate
  AOC_CH19_RESOURCE_GENERATIVE DEFAULT OFF (batched live A/B - see the process note); stamp r92.
  ResourceBlockSwapTests 4/4: field-by-field flush-decode to the exact 291-bit end; full-window
  BIT-IDENTITY vs the remapped replay + region-vs-independent-rebuild cross-check; stats+combat+
  resource all-on identity; gate-off byte identity vs the untouched default path.

### 2026-11-15 - round 93 (P6-c INCREMENT 2c: THE PAWN ROOT CHAIN GOES GENERATIVE - the window's FIRST content block; the r52 structure re-derived bit-exactly, 477/477; BATCHED-A/B PROCESS IN EFFECT):
- THE BLOCK: window bits [4,209..4,704) (495 bits) = the [1][1] actor-root block right after the
  pInit head. Offline decode with the corrected cont-first SIP model consumed the payload EXACTLY:
  [flag 0][SIP 1][52-bit AActor state constant 0x4210600000000 - five one-bits at offsets
  33/34/40/45/50, NO session-dependent bits (scanned)][SIP 18][pawn triple][SIP 21][PlayerState
  triple][SIP 22][PlayerController triple][SIP 0]. Same epistemic status as the Combat bool /
  Resource 5-bit field: capture-constant, conservatively re-asserted.
- WHY THE SWAP IS BIT-EXACT: the three guid fields are EXACTLY what ApplyGuidRemaps rewrites
  (0x9DCCA2->block.Pawn, 0x9DCC98->block.PlayerState, 0x9DCC9A->block.PlayerController) with the
  standard sid-60 + RandomHash construction, so WritePawnRootBlock(minted trio) reproduces the
  remapped capture bit-for-bit - confirmed by the window-identity test (all four swaps together
  still bit-identical). This block is the r52-era pawn->PlayerState link (the fix for the
  no-body state); a wrong ordinal would have shown as a window mismatch, not a clean pass.
- TRAPS RESOLVED (test-side, not wire-side): (1) Ue5BitReader is a STRUCT - helper decode fns
  must take `ref` or the caller's Position freezes (the first run's 'expected 21 got 1' = the
  frozen reader re-reading a minted lo-word byte); (2) ReadSip CONFIRMED the exact inverse of
  WriteSip (cont bit at group bit 0) - the r91 solver note stands.
- SHIPPED: ComponentChainEmitter.WritePawnRootBlock + RootBlockStart/End region + gate
  AOC_CH19_ROOT_GENERATIVE DEFAULT OFF; stamp r93. RootBlockSwapTests 4/4. FULL SUITES GREEN:
  GameServer 612/617 (5 skipped pre-existing) + Protocol 154/154.
- PROCESS (user directive 2026-11-14): live tests are GROUPED - increments bank behind
  independent gates; ONE consolidated run sheet at a milestone. This batch =
  COMBAT + RESOURCE + ROOT (each independently rollback-able by omitting its flag; all three are
  same-size bit-exact swaps so the expectation is EXACTLY baseline in-world behavior).
  Debt on PASS: 82,444 - 57,706 (r90) - 157 - 291 - 495 = 23,795 captured bits remain in the
  window (pInit 4,209 + Alignment 1,124 + BaseCharInfo 3,015 + Ability 14,038 + OwnerInfo 613 +
  Appearance 796); repo ledger ~293,290 -> ~292,347.

### 2026-11-15 - round 94 (P6-c INCREMENT 2d: THE ALIGNMENT BLOCK GOES GENERATIVE - the map-delta solver CRACKS the 977-bit payload; BATCH = 4 GATES SHIPPED, consolidated run sheet delivered):
- THE CRACK: the Alignment block (window bits [4,704..5,828)) = stably-named header + walk chain
  visit 4 carrying a TMap DELTA, not a struct: [u32 added=4] + 4 x [design key 64][u32 flag=1]
  [FGuid 128] (stride 224, keys at value bits 32/256/480/704 - design-id scan verified) +
  [u32 removed=0]; 32+896+32+8(sip0) = 968 = payload-flag-ordinal exactly. The keys are the
  session-independent 0x5429E4xx design family (r60/r89 record law); rec2 carries a nonzero
  128-bit instance guid (conservative re-assert). SDK note: FAlignmentContainer's members are
  RepSkip-TAGGED yet the map clearly rides the wire - cooked rep layouts, not Dumper tags
  (the r89 lesson again). The minted block.AlignmentComponent is registered by the ch4 pawn
  opens, so the header resolves exactly as the remapped capture does.
- SHIPPED: ComponentChainEmitter.WriteAlignmentBlock + DefaultAlignmentRecords table + region
  [AlignmentBlockStart..End); gate AOC_CH19_ALIGNMENT_GENERATIVE DEFAULT OFF; stamp r94.
  AlignmentBlockSwapTests 4/4 (field flush-decode to the exact 1,124-bit end; full-window
  bit-identity vs the remapped replay + region cross-check; ALL FIVE swaps compose; gate-off
  byte identity). FULL SUITES GREEN: GameServer 616/621 (5 skipped) + Protocol 154/154 + DocTests 9/9.
- OWNERINFO SOLVER CLOSED NEGATIVE (this round): the 466-bit chain does NOT tile under the
  walk-chain grammar with any typed candidate set (bool/u8/16/32/64/guid128/triple192/FString/
  arrays+map-deltas; ascending or free; sip-0-terminated or exhaustion) - 0 solutions; first
  ordinal 63 reads clean but no value width continues to the end. Its ordinals/encodings need
  the v81 live builder-insert dump (x64dbg, same instrument family as v80). Owner (613) /
  Appearance (796) / BaseChar (3,015, walk-chain prelude + h28 record) / Ability (14,038, 231
  LEAFs) + pInit 4,209 = 22,671 captured bits stay in the window; on batch PASS the debt
  ~293,290 -> ~291,223 (root 495 + combat 157 + resource 291 + alignment 1,124 = 2,067 banked).

### 2026-11-15 - round 94b (THE BATCH RUN PASSED -> COMBAT+RESOURCE+ROOT+ALIGNMENT FLIPPED DEFAULT ON; THE FIRST GROUPED-TEST MILESTONE, ONE RUN FOR FOUR GATES):
- THE RUN (user, 2026-11-15, stamp r94, four flags ON): client entered the world, consistent with previous
  runs in every observed respect (stats bar, gear render, Quick Wit, movement).
- CLIENT-LOG CONFIRMATIONS: ch19 'Completed Partial Bunch ... NumBits Total: 78,235' = the apply archive
  containing all four generated blocks completed at the EXACT v80-verified total; ZERO bIncompatible; ZERO
  dependency queues; error profile = the known benign families only (6 corrupted-packet + 6 IsError pairs =
  the pInit BitsLeft residual, 2 tether, 2 Wwise node-guid; the 2 'Mismatch' hits = the pre-existing benign
  SanityCheckExport pair on PlayerPawn/BP_AOCHUD package types).
- BONUS DATUM for the next dig: the client's OwnerInfoComponent replicator build logged AddPropertyCmd
  'Falling back to default type' lines naming Int64Property MayorNode / CitizenNodeGuid /
  PlayerKnownRecipeIds / StructProperty NodeStabledVehicleStorageCache / CitizenCooldownEndDate - concrete
  rep-layout member evidence feeding the v81 ordinal dig (the r94 solver's 0-tilings on that block).
- FLIPPED: the four gates default ON in the sequencer; stamp r94b; suites re-run green 616/621 + 154 + 9.
  DEBT BANKED -2,067 (root 495 + combat 157 + resource 291 + alignment 1,124): ~293,290 -> ~291,223.
  The ch19 component window now emits 59,773 generated bits of 82,444 (Stats 57,706 + the batch
  2,067); 22,671 captured remain (pInit 4,209 + BaseChar 3,015 + Ability 14,038 + Owner 613 +
  Appearance 796) = the increment-3 program (v81 capture first).

## End-to-end state

Current default-path picture (r107p, 2026-11-27 - supersedes the r106 framing;
the round log below carries the full arc):

- Full flow reaches in-game and STAYS there: launcher REST login (5000) -> tether UDP (19021) ->
  gRPC (5001) -> `GetWorlds`/`GetCharacters`/`Play` -> UDP handshake (7229) -> spawn route
  (PC ch3 + pawn ch4 + PS ch5 + possession, all synthetic) -> the ch19 chain + the ch3 windows +
  the ch6 GameState window -> in-world: correct model, live stats, the configured UI nametag,
  the action bar. EVERY region is generative on the default path and the EMITTED-captured total reads ZERO (r105b proved the ch19 region-955 wrapper live; G5/r106 DELETED every replay rollback - the production assembly holds NO captured bytes: the probes live only in src/Aoc.GameServer.Tests/Oracle/ as reader-side oracles): the ch6 GameState window flipped
  engine-head generative r99b; the ch3 post-init registry continuation ships as the sparse-omit
  + generative actionbar law-form trailer r102b; the pawn deltas sparse-omit r101b; the r108 world-state
  fidelity layer: the generative ch3 NODE summaries are DEFAULT ON since r108c (r108b LIVE PASS - the client
  registers the NodeSummary property-cmd tree, error profile = baseline; AOC_WORLD_STATE_FIDELITY=0 kills);
  the ch19 zero-war/zero-org records ride the CRACKED r110 record law ([0][1][SIP N][7-bit handle][SIP
  paramBits][params], N computed - the old artifact 17-bit headers were the r108 FATAL) and are DEFAULT ON
  since r110b (r110 VALIDATION LIVE PASSED 2026-11-29: world entry good, the client registers the
  WarDisplayData property-cmd tree, zero fatal lines; AOC_WORLD_STATE_FIDELITY_WAR=0 kills); the ch19
  972-983 component window closed all eleven regions r97b; the camera h50 law-form converted
  bit-identically r103. The ch19 morph block rides the generative M1 struct by DEFAULT (r104d;
  r104c LIVE PASSED 2026-11-20 - ch19 29,638b completed, zero errors; the SYNTH_MORPH gate and
  its rollback retired at G5 (r106)). THE 3D PAWN
  NAMETAG SHOWS THE CHARACTER NAME (r107p LIVE PASSED 2026-11-27: the r107n/r107o traces
  root-caused 'Player' as a STALE PAINT - the tag record IS the replicated BaseCharacterInfo
  (@pawn+0x7C8, display FString +0x130) and the nameplate paints at actor-creation binds, so the
  name now rides the ch3 spawn-route BCI block as a visit-8 walk chain, DEFAULT ON, kill-switch
  AOC_BCI_NAME=0; see the closed program row).
- Ability presses: the ch77/server reply = the GENERATIVE actionbar law-form (RPC handle 213,
  [has][u16 5][5x495b][ReturnValue]) live-proven castable and DEFAULT ON since r102b (the r63
  era's captured-reply DEFAULT OFF is retired).
- Characters persist across reloads (SQLite store); the per-character appearance rides the
  store's CustomizationJson through the rung-3 mapper + the M1 generative struct writer (DEFAULT ON since r104d; a json-less row falls back to the SPARSE generative default model = the client's own template face - the rung-2 genuine-bits slice retired at G5).
- The generated-vs-captured scoreboard prints per session: `[Provenance] <region>: ...` lines
  + the ratchet (`ConversionLedger.BaselineDefaultPathDebtBits` = ZERO since G5/r106 - the closed form: `CaptureCertificationTests` pins the production assembly to NO capture arrays and NO decoder blobs, forever).

## Open items (dated)

| Item | Since | Owner doc | Status |
|------|-------|-----------|--------|
| **Generic Ability Catalog cooldown ATTRIBUTION** (M5 dig: which expression IS the Cooldown - the parsed SelectFloat 2.0/1.0 is a CONFIRMED MISS vs the user-measured native 8 s; plus SharedCooldownTag + CooldownCharges, GCD prototypes exist) | r121/r121b | plans/PLAN - Generic Ability Catalog.md | **CLOSED-NOT-USED (r122): the exporter NULLS every cooldown base** - attribution CLOSED by the D2 DECISIVE NEGATIVE (all 8 accessor exec-thunk BPs + the widget binder COLD on hover AND cast: the client computes NO per-ability cooldown, it PAINTS the replicated CooldownInst; per-ability Cooldown @record+0x298 is a compiled FAoCExpression, never dbc plain text). Gate FROM_CATALOG stays OFF and inert; knob 8.0 = character GlobalCoolDown correct-by-mechanism. Historical: RUN DONE 2026-12-08: mechanism PASSED, attribution MISSED; flip parked - D2 STATIC PASS (night): Cooldown = expression-eval; QW has NO per-ability CD expr => 8 s = character GlobalCoolDown (ABaseCharacter+0xBE8); knob default 8.0 correct-by-mechanism; ONE live hover remains (thunk base+0x5CD4120: xmm0 + char+0xBE8 + record 0x2E8/0x340); D3 = expr-bytecode schema via evaluator sub_6089080; gate stays OFF |
| **Generative Emission Conversion program** (G2 ch77 generative reply; G3a the morph-interior IDA job; G3c the ch19 wrapper; G4 the ch3/ch6 windows + storage model + skill-id extraction; G5 certification) | 2026-11-08 | `archive/PLAN - Generative Emission Conversion.md` | **CLOSED r106 (2026-11-21)** - the whole G1-G5 program shipped: default-path EMITTED-captured = ZERO and the rollback machinery is DELETED; `ConversionLedgerTests` + `CaptureCertificationTests` enforce the closed set (both ledger lists empty, ratchet 0/0, production capture arrays empty). Post-r71 ORDERING = plan section `Remaining-program plan P1-P7` (2026-11-10): P1 v56 walk-chain capture -> config 100% generative (kept 2,722 = roots 2,393 + FTUE 329; rule: bHasRepLayout=1 payloads are walk-chains - roots AND FTUE, MAP-H silent); P2 login leftovers CLOSED r74 (h69 retired default-OFF live-proven; camera 18b declared debt pending the FName unpacker); P3 pawn deltas 6,725 (rides P4); P4 storage windows 168,668 (KICKOFF DECISION: inventory model, recommended bard-gear table + empty containers); P5 ch6 127,314; P6 appearance 180,458 (tail TRIAGE first, then the struct-serializer dig); P7 certification. Debt 489,354 (measured r71 split in plan ledger). P1 EXECUTED r72: v56 captured (walker-entry confirms ord 9; per-entry table unavailable offline - static tiling PROVEN impossible), minimal generative root chains LIVE-PROVEN + FLIPPED DEFAULT ON (r72b) - ch3-config region CLOSED (0 captured bits on the default path; measured total debt ~486,632; r74: login h69 retired default-OFF live-proven -> debt ~483,183, P2 CLOSED). NEXT = P4 storage windows (needs the inventory-model decision). PROGRESS SINCE: P4a CLOSED r77 (storage windows generative live-proven); P6-a/P6-b CLOSED r84b/r85b (ch19 storage chunk + the GRID LAW; the ch19 tail = the 972-983 component chunk only); P6-c r89-r97: 7 of the window's 11 regions DEFAULT ON (Stats r90b, Combat/Resource/Root/Alignment r94b, pInit head r95b) and the LAST FOUR (Owner 613 + Appearance 796 + Ability 14,038 + BaseChar 3,015) shipped ZERO-BIT-DIFF gate-OFF at r97 (ELEVEN-SWAP window identity) - THE r97 BATCH RUN PASSED 2026-11-16 (stamp r97, all four flags: in-world per baseline, ch19 Completed 78,235 bits, ZERO Mismatch/bIncompatible/ConnectionLost) -> ALL FOUR FLIPPED DEFAULT ON at r97b = THE COMPONENT WINDOW IS CLOSED ON THE DEFAULT PATH (0 captured bits; emitted debt ~287,014 -> ~268,552); then the r99b-r103 arc: ch6 GameState engine-head CLOSED r99b; pawn deltas sparse-omit CLOSED r101b; ch3 registry CLOSED r102b via the generative actionbar law-form (RPC 213); camera h50 law-form converted bit-identically r103 -> debt ~29,350 = the ch19 morph region ALONE. G3a CLOSED WITHOUT IDA 2026-11-20 (the M1 struct law decoded from the Dumper-7 order + the v31 memory dump; record Debugging/output/G3-header-law-2026-11-19.txt); G3b SHIPPED r104 (WriteStructValue/ReadStructValue + the store mapper, bit-exact vs the genuine payload offline, MorphStructLawTests) behind AOC_SYNTH_MORPH + AOC_APPEARANCE_FROM_STORE (default OFF). r104 LIVE FAILED (fabricated helmet/cape present-form desync - BunchIsError Cmd=8) -> r104c FIXED + the r104c RERUN LIVE PASSED 2026-11-20 (ch19 29,638b completed, zero errors, 'working as it was before') -> FLIPPED DEFAULT ON r104d. CONTENT CONVERSION CLOSED r104d. G3c CLOSED r105b 2026-11-21: the generative ch19 region wrapper (Ch19WrapperEmitter, AOC_CH19_WRAPPER_GENERATIVE DEFAULT ON) LIVE PASSED (ch19 864 completed 29,638b, zero property-receive errors, on-par with baseline) - the default-path EMITTED-captured reads ZERO; the 536,727 ratchet is now purely PROBE bytes (gate-0 rollback replay + oracles) awaiting the G5 deletions (G5-i shipped r105: CaptureCertificationTests pins the production capture-array inventory). |
| **Pawn 3D nametag shows 'player'** (the UI tag shows the character name; the floating tag reads the client-LOCAL `PS.PlayerName`) | r52 | `Protocol/Emit/PcRootChainEmitter.cs` (WritePsNameChain) + `Protocol/Emit/PlayerStateV3BlockGenerator.cs` | **r107 IMPLEMENTED gate-OFF (2026-11-22); ORDINAL A/B RUN OWED**: the v81d fixture-replay trace (11.12) decoded CLEAN - the genuine PS open (client ch193, NetGUID 10341528/60/1860730596, merge = 1,177b exports + 1,453b SNA) fired ZERO ReadContentBlockHeader/PAY/property-narration events (the co-ar 1,453b Goblin ch169 open 1.6s earlier shows the full PAY+HDR+root-walk pattern), and the ENTIRE 7.77MB capture contains the character name in ZERO encodings (ASCII/UTF-16/+/-1 shifts) - H2 CONFIRMED: the genuine sets PS.PlayerName purely client-side, never on the gamewire (the old ch129 'PS carve' was a REMOTE player's PS - SNA actor 7638104968020412622, not the session guid). Fix = INTRODUCED write: AOC_PS_NAME=1 appends a [1][1] actor-root block on our PS open carrying the proven wB walk chain [flag0][SIP visit-ord][FString SpawnProfile.CharacterName][SIP0] (PlayerNamePrivate IS CPF_Net - r43 gate satisfied; law-form tests PlayerStateNameChainTests 7/7). RUN 1 (ord 23, 2026-11-23) WAS the designed arbitration: the walk was READ (chain form + CNTB read-path PROVEN live) and the client NAMED the landing property - BoolProperty PlayerState:bIsABot ('corrupted serialization', terminator Handle=2, restartable ConnectionLost). THE ENGINE ANCHOR: walk ordinal 23 = bIsABot; the dump's net order puts PlayerNamePrivate +5 entries after it (bIsInactive/bFromPreviousLevel/StartTime/UniqueID/PlayerNamePrivate) => RUN 2 ord=28 CONSUMED CLEAN, tag STILL 'player'; RUN 3 ord=28+29 died on 'Invalid property terminator handle - Handle=29' (no corrupted-serialization line) => 29 is PAST the property-cmd array end, 28 = the LAST net prop = PlayerNamePrivate - THE VALUE LANDS. ROOT CAUSE of the stale tag: PC.PlayerState is NULL in our sessions - zero `FGuidReferences ... PropName: PlayerState` lines vs the genuine's unmapped->RESOLVED pair (the shipped wB chain skipped visit 19; the [0][1] PS-link path is dead per the r46 RPC-only law). RUN 4 (AOC_PS_NAME=1, REBUILD): the wB chain gains the [SIP19][PS-triple] ref entry (r47 live-proven form) alongside the 28 name write; RUN 4 mis-rode (env law - fixed: 28 is the COMPILED default); RUN 5 WIRE-CLEAN + the FGuidReferences resolve pair PRESENT (Offset 880) but THE TAG STILL READ 'Player' -> PS hypothesis OUT. Phase 2: the tag = NameplateComponent -> CharacterNameplate (CharNameText UTextBlock); its data source CharacterInfo/PlayerInfo.CharacterName is ALREADY written by our ch19 BCI block at the EXACT genuine slot (v81b cmd 7 / wire 8) - value on the wire, tag unchanged -> the read path is BP-side. Phase 3 (R107TagProbe, r107e/f/g runs): the widget FTexts all read EMPTY with 'Player' visible; the player_session_state cache theory CLOSED (r107f armed the active character_id, client parsed+stored, tag unchanged). PHASE 4 = THE LIVE-CLIENT TRACES (r107n 9 pins + r107o 7 proven-operator pins, docs/RUNBOOK-trace-r107n-nameplate.md): ROOT CAUSE PROVEN = STALE PAINT - the tag record is the replicated BaseCharacterInfo; 'Player' (Num=7) is baked in at BOTH bind paints (ch3 seq-395 consumption 29.742 + ch19 receipt 33.965), our ch19 name write lands 34.351 (works, threaded right) and NEVER re-triggers a push (WPUSH=2; NAMESET setter zero-fires - replication-core in-place FString writes bypass the revision-bumping setter). THE FIX r107p: PawnV3BlockGenerator.WriteBciNameBlock - CharacterName rides the ch3 spawn-route BCI block as the sparse visit-8 walk chain (the r105b live-proven Ch19Wrapper law form), DEFAULT ON (kill-switch AOC_BCI_NAME=0), PawnV3BciNameChainTests + the r107p console marker. LIVE 2026-11-27 (stamp r107p): TAG READS 'boonthug' AT WORLD ENTRY, error profile line-for-line = baseline (the known 513/521/545 residuals only), ClientLogs/AOC-r107p-tag-fix.log. **CLOSED r107p** - the r107 program's LAST open cosmetic is gone; PS-name (AOC_PS_NAME) + session-state + -PLAYERNAME= tracks all retired as non-causal (probe mod R107TagProbe stale/off by choice) |
| **ch77 ability reply** | r58/r63 | same plan, §G2 | **REPLAY DEAD + default OFF** (2026-11-08 calibration: the 4805 truncation framing held and the stat FastArrays APPLIED, but captured component checksums -> NetChecksumMismatch FATAL); generative replacement = the r102b actionbar law-form; the replay + probe DELETED from production at G5 (the Oracle copies keep the forensic decode) |
| Live-client re-test after P5 writer parity (pawn spawn location + render) | 2026-08-09 | `wire/V3_Spawn_Wire_Format.md` §1 | **CLOSED** - superseded by M6 (runs 5/6, 2026-09-30: in-world at the exact SpawnProfile coordinates + render) and the r49-r51 in-world milestones |
| Chat novel-message emission + live render gate (M3 follow-on): mapping `field0`/`field1`/`field2` + 3/11-bit gap + 26-bit `0x32` tail for an arbitrary message (vs the GameSystemsPlugin SDK header `FClientSendChatData`), and the real-client chat render gate | 2026-08-15 | `wire/Chat_Wire_Format.md` §7 | **DEFERRED** — M3 closed on byte-fidelity only; writer is reader-inverse (round-trips decoded capture values), not a from-scratch encoder |
| V3 → post-V3 boundary rule (no explicit terminator; hand-off after actor-root block) not formally proven for all actor types | 2026-08-12 | `wire/ReplicationGrammar.md` §3 | Open — IDA trace of `sub_3F2F820`→`ReceiveProperties_r` pending for Pawn/PlayerState |
| Post-V3 root property substream: handle maps for PC/Pawn/PlayerState not extracted from `Z_Construct_UClass_*` (symbols stripped; using SDK headers) | 2026-08-12 | `wire/ReplicationGrammar.md` §5, `schema/PhaseB_Schema_Extraction_AoCPlayerController.md` | Partial — **PC: handle map derived from the genuine capture decode and a working synthetic emit now exists** (`PcV3BlockGenerator.Build`, 2026-08-18): emits `NetDormancy(13)=114` + `bAlwaysRelevant(12)=True` via the OPEN no-SIP grammar; `SpawnLocation(17)` and NetGUID/struct root props (PlayerState/Pawn/CaravanLaunchNode 14/15/20) are deferred (partial root stream is valid). **Pawn derived** (`APlayerPawnSchema.cs` + `PhaseB_Schema_Extraction_APlayerPawn.md`, 2026-08-14, 31 root props base-first AActor→APawn→ACharacter→ABaseCharacter) — but note the pawn *spawn* carries no post-V3 stream (§3.3), so the root map is only testable against future delta captures; **PlayerState emitter RESOLVED 2026-08-18** (synthetic `PlayerStateV3BlockGenerator`, no captured bytes). The 2026-08-15 a.m. claim "72-bit ObjectRefCodec byte-exact vs ch78 PlayerState ref" is **superseded** (misparse; codec kept as round-trip unit only). **[H-FIX 2026-11-27] the PawnSpawnTemplate claim is SUPERSEDED**: P2 completed 2026-08-18 and the template moved to `src/Aoc.GameServer.Tests/Oracle/` at G5 (r106) - production embeds NO captured blobs (`CaptureCertificationTests` pins it). |
| Pawn post-V3 end-to-end validation (M2 follow-on): full **delta-bunch** BitDiff first-diff-bit = −1 + V3→post-V3 boundary proof via IDA trace `sub_3F2F820→ReceiveProperties_r` (actor-root decode on pawn/PS capture) | 2026-08-15 | `wire/ReplicationGrammar.md` §5/§7 | **RESCOPED 2026-08-15 p.m.** — the *spawn* side of this row is CLOSED: pawn spawn BitDiff `Passed=true` (FirstDiffBit −1, 619 B) on ch78+94+111 (`PawnSpawnBitDiffTests`) with GUID-remap + export-stripped frame alignment (preconditions (c)+(d) done). The earlier "72-bit ref / post-V3 stream" mechanism claim was a misparse (superseded in ReplicationGrammar). Remaining gated parts: (a) IDA session (0 open), (b) a **delta** capture byte file (none exists), (e) delta-bunch distinction. |
| `SpawnTailResidualBits` (127) / `CloseReason` / `LocationMaxBits` are capture-derived, not first-principles | 2026-08-09 | `wire/ReplicationGrammar.md` §1.2 | **Partial — the live synthetic PC path (`PcV3BlockGenerator.Build`) emits NO captured residual; since 2026-08-24 (evening) it writes the genuine-proven `PostTransformTailBits` (40 zero bits, PC-only) after the transform.** The shared `ActorBuilder.WriteSerializeNewActor` still calls `SpawnHeaderWriter.WriteSpawnTailResidual` (127 captured bits) on the **legacy captured-replay** paths only (`BuildPcSpawnFromCaptured` / `BuildPawnSpawnFromCaptured`); those are the byte-faithful replay mode, not the synthetic run path. **ELIGIBLE FOR RETIREMENT** now that P2 (2026-08-18 p.m.) landed the synthetic pawn — no captured-byte writer must survive on the run path; retirement is a cleanup step (low priority). |
| NetGUID export interaction with V3 blocks: SIP-peek/rewind discriminator retained as heuristic | 2026-08-04 | `wire/ReplicationGrammar.md` §4 (open items) | Open |
| **Possession / character-init signal:** client reaches spectating but never possesses. C→S RequestInit → S→C ClientInitializeCharacter handshake identified (both parameterless per SDK); FName indices known (CIC=0x553AB, RIC=0x1DCD1). **2026-08-26:** the RPC dispatcher is **FOUND** — `sub_3F33E80` (`UActorChannel::ReceivedRPC`): reads the RPC **FName** from the bunch, resolves `UFunction` via `sub_1741E70`, invokes via `sub_44E4D20` (ProcessEvent). It is FName-based (not index-based), so the emulator's `PcRpcProbe` `ClientRestart=36` maps 1:1 to the client's FName `"ClientRestart"`. Separately, `sub_34E4620`→`sub_34E4620` is the **property-replication** command processor (not RPC). `ClientRestart` (Possession) sits as an **RPC command** on ch3, dispatched by `sub_3F33E80`. Canonical trace: `ida/TRACE - ch3 Command Dispatch.md`. **Run-2 capture (2026-08-26) was BROKEN** — all three bps read wrong slots (CMD bp inside the `0x9E3779B9` hash loop; RPC bp at `[rsp+0x50]` instead of `[rsp+0x48]`; READER bp on an array-init loop). No FNames recovered; corrected bp set in TRACE §3 / §9. | 2026-08-25 | `wire/V3_Spawn_Wire_Format.md` (supersession banner), `wire/ReplicationGrammar.md` §6, `ida/TRACE - ch3 Command Dispatch.md` | **SUPERSEDED - CLOSED (H-FIX 2026-11-27)**: possession is SYNTHETIC on the default path (PC ch3 + pawn ch4 + PS ch5 + possession; in-world stable since the r40s era, the ClientRestart login-response generative since the Phase-D cluster). The dispatcher anatomy above stays valid reference; the run-2 corrected-bp replay is MOOT - in-world has passed live many times since. |
| Pawn / PlayerState spawn V3 topology unverified (only PC has verified 2-block topology) | 2026-08-09 | `wire/ReplicationGrammar.md` §7 | **PlayerState RESOLVED 2026-08-18** (synthetic `PlayerStateV3BlockGenerator`, 5 content blocks + `[0][1]` terminator, no captured bytes, wired via `BuildPlayerStateSpawn`). **Pawn RESOLVED 2026-08-18 p.m.** — 9-GUID V3 topology now emitted first-principles (`PawnV3BlockGenerator`, zero captured bytes, 4950 b / 619 B standard path), replacing the old `PawnSpawnTemplate` captured-constant blobs. **P2 COMPLETE.** |
| **P2 — Pawn emitter rework (IDA-grounded, first-principles)** replaces `PawnSpawnTemplate` captured-constant blobs (`B1Tail`/`B4Pre`/`B5Payload`/`B7Payload`/`B8Tail`/`B9Payload`, transform `Residual`, `Hash64`) with generated content. Approved 2026-08-18 (user chose "IDA-grounded full rework") to honor the standing Option-2 no-captured-bytes rule. Requires: pawn V3 block topology from the binary, pawn `RepLayout` handle map (root + 6 component sub-objects) + 72-bit `ObjectRefCodec` + 5-bit post-V3 handle width — all derivable via IDA MCP on `AOCClient-Win64-Shipping.exe` (same approach that resolved PC SNA `sub_17740E0` and the content-block grammars). | 2026-08-18 | `wire/ReplicationGrammar.md` §3.3, `schema/PhaseB_Schema_Extraction_APlayerPawn.md` | **COMPLETE (2026-08-18 p.m.)** — `PawnV3BlockGenerator` rewritten zero-captured: preserves the genuine 9-block V3 topology + per-block bit lengths (from `PawnSpawnTopologyTests`, 4950 b / 619 B standard path), emits the spawn location from `SpawnProfile` (MAIN ÷10), mints sub-object GUIDs via `FIntrepidNetworkGUID{ObjectId,ServerId,RndFor}`, and uses the well-known class constants `PawnClassArchetypeObj`/`PawnClassLevelObj` (cf. `PcArchetypeObj`/`PcLevelObj`). Every captured value region (127 b SNA residual, 64 b S0 hash, all component tails/payloads B1–B9) is emitted as ZEROS of identical bit length so the client's block walk stays aligned. **Capture-comparison gates retired**: `PawnSpawnBitDiffTests` / `PawnSpawnFullBunchTests` / `PawnVariant646Tests` deleted (they required byte-faithful capture, incompatible with the no-captured-bytes rule); replaced by `PawnSpawnEmitterTests` (first-principles: structural fidelity at genuine offsets, location round-trip, and explicit zero-value-region assertions). GameServer.Tests 236/236 pass. **Handle-map correction (2026-08-18):** the player-pawn post-V3 handle map is `APlayerPawnSchema` (31 handles, SDK+ch78 grounded) — NOT 205. The 205-handle repindex map (`Debugging/aoccharacter_repindex_map.json`) is the C++ `AoCCharacter` base class, a DISTINCT class absent from the `APlayerPawn_C` chain, so its props are not the player pawn's. The legacy `PawnSchema` (10 guessed props) is marked SUPERSEDED in-code; `PlayerPawnSchema`/`APlayerPawnSchema` is authoritative. The 72-bit `ObjectRefCodec` was already unit-verified (`PostV3ObjectRefTests` 2/2). |
| Character appearance emission (pawn channel, stably-named sub-object) | 6a | `archive/PLAN - Emit Character Appearance.md` | **CLOSED-SUPERSEDED (H-FIX 2026-11-27)**: appearance shipped 100% generative - component window r97b + store-driven M1 morph struct r104d + region-955 wrapper r105b; live PASS on the r107p baseline. The plan-doc header flipped accordingly. |
| Full-replay oracle parity: MALFORMED count + channel parity vs 362, `actor_class_path` resolution + named-property decode | Phase 3 | `wire/ReplicationGrammar.md` (full-replay section) | **RESOLVED 2026-08-27** — `actor_class_path` resolved for 48/373 channels (see 2026-08-25 entry). **NPC/PlayerState repindex extraction DONE 2026-08-27:** `NpcSchema.Build()` and `PcSchema.BuildPlayerState` (now delegating to `PlayerStateSchema.Build`) carry base-first handle maps built from `Debugging/aoccharacter_repindex_map.json` (205 leaf props, handles 32–236) and `Debugging/aocplayerstate_repindex_map.json` (210 leaf props, handles 25–234); the base chain is verified against `APlayerPawnSchema`/`Engine_classes.hpp` (NPC: AActor14+APawn3+ACharacter11+ABaseCharacter3 = 31 → leaf starts 32; PS: AActor14+AInfo0+APlayerState10 = 24 → leaf starts 25). **Result:** 30/47 NPC+PS channels now decode named properties (was 0 — pure command-tree); PC ch3 unchanged at 46 named; total named-prop coverage 2→31 channels. Base props decode correctly (e.g. `bHidden=0`); leaf component refs mapped to the fixed-width 128-bit `NetGUID`. **REMAINING GAP (type accuracy):** leaf-prop TYPES are name-derived — the SDK dump available here lacks the `AoCCharacter`/`AoCPlayerState` class headers, so leaf VALUE decode is partial/best-effort and the stream desyncs after the first mis-typed leaf prop. Full semantic leaf decode needs IDA `.rdata` `PropPointers` type recovery (scaffold: `Debugging/ida_recover_pc_repindex.py`). `numGuids > 4096` bound added earlier to `DecodeActorClassPath` kills a fatal infinite loop on mis-framed open bunches. |
| vtable[832] / GlobalGMCommands "SubObj: Null" root cause | 2026-08-03 | `ida/TRACE - ReadSubObject Registration.md` §7 | Untraced |
| Movement replication beyond spawn needs live-client `NetTraffic` iteration | 2026-08-09 | `wire/CS_Gameplay_Wire_Format.md` | Open — C→S **SULV** grammar now decoded + BitDiff-verified (2026-08-17); C→S **ServerMove** emitter added but its wire layout is heuristic-derived and its `BitDiff` oracle is deferred pending a movement capture (still needs a live-client `NetTraffic` iteration for the full movement stream) |
| **M4 live no-fail re-test (GoodMove + SULV ACK):** emit bytes first-principles BitDiff-verified 2026-08-16, but the real `AOCClient.exe` accepting the ack without fail is **unconfirmed** — needs a live run per `docs/RUNBOOK-live-client.md` (gated by `AOC_SEND_ACK_GOODMOVE` / `AOC_SEND_SULV_ACK`). GoodMove `funcId 0x0aa846e9` is UNVALIDATED vs the real server (C++ RE disclaims it). | 2026-08-16 | `wire/Ack_Wire_Format.md` | **r122 INSTRUMENTED** - one-shot [ACK] markers at the FIRST emission of each path (GoodMove + SULV, both drain sites); short gated segment (both ack gates =1) in the next live session: marker + ZERO client fail lines afterwards = ACCEPT -> flip decision. r122b: the 2026-12-09 marker silence is EXPLAINED - the scanner only knew the 230-bit standing form, walking moves were invisible; detection widened to the packed grammar LIVE-REJECTED 2026-12-09 (r122b run A, gates ON): the grammar detection WORKED (fired on the client's first ch19 ServerMovePacked RPC) and emitted - the client then parsed our raw 68-bit funcId bunch AS A PAWN CONTENT BLOCK: garbage NetGUID 5703416746055700922 -> ReadContentBlockHeader FAILED -> ContentBlockHeaderObjFail -> ConnectionLost (ClientLogs/AOC.log 20:18:24.902Z). The r50 bunch-content law strikes again: EVERY payload on an open actor channel must be a content-block stream. funcId 0x0aa846e9 + the raw-bunch form (Ack_Wire_Format.md's own UNVALIDATED warning) are DEAD. SDK truth: ACharacter::ClientAckGoodMove(float Timestamp) is a NET RPC. M4b RESOLVED 2026-12-09 (same session, after run A): the GENUINE ack stream IS in the fixture - 4,189 UNRELIABLE ch19 bunches of exactly 68 payload bits, world entry (17.2 s) to capture end (918 s), median gap 228 ms = NetworkMinTimeBetweenClientAckGoodMoves; missed for a year because no scan looked for that shape. FIELD LAW (offline brute-force of all samples + IDA sub_3F2DC60 ReadPropertyChangeHeader / sub_3F33E80 RPC dispatch): [0][1] bIsActor block (NO guid), SIP 58 NumPayloadBits, 8-bit bounded-SerializeInt handle 35 (first range-node Max=256 - the unique width that consumes the stream) = PlayerPawn_C flat netcache index 35 = ClientAckGoodMove(float), SIP 42 param bits, CONSTANT 10-bit param framing 0x285, then the raw f32 = the client's OWN move timestamp (seconds since (re)possession; the same bits ServerMovePacked carries at [59,91)). The "0x15508DD2 constant" first-pass reading = the [0][1]+SIP preamble misread as a u32; funcId 0x0aa846e9 exists NOWHERE in the exe (byte-scanned). Builder REWRITTEN to the genuine law + policy copy of the fixture: ONE ack per 228 ms window, latest move ts only, only after WorldBootstrapComplete. Pins: ClientAckGoodMoveTests.Reencodes_Genuine_Fixture_Sample_BitIdentically (2 real samples, byte-for-byte); AckBitDiffTests GoodMove case RETIRED (fixture pin supersedes the C++-RE self-diff; its "no S>C ACK capture exists" premise was wrong). RERUN C LIVE PASSED 2026-12-09 (user run, stamp r122b (M4b), gate ON, ~30 s walk): one [ACK] GOODMOVE marker, echoed ts=0.473 s, client stayed in-world, profile = baseline - the GENUINE ack law is CONFIRMED on the wire. Gate stays DEFAULT OFF until the user's flip word, keeping the position-authority path the user asked for (ClientAdjustPosition correction = same envelope, wider params - post-r122 item; SULV ack still unvalidated live). |
| **Stage 6 v3 client-trace re-capture** (user x64dbg session): produce an identity-bearing trace so the per-bunch join oracles (HdrTotal==DeclaredBDB, block-start seq delta, export-span, SNA-span, CheckSeq) are validated against a REAL trace — the pipeline is currently exercised on the sample fixture only | 2026-09-06 | `RUNBOOK-trace-capture.md`, `Debugging/x64_breakpoints.csv` | Open — procedure is fully prepared (14-BP set generated by `Tools/x64dbg/gen_bp_setup.py` → `scriptcmd 0 Debugging\x64_bp_setup_v3.txt`, module-relative, no rebase); v2 trace baseline (91.4% block-seq exact / 43.9% not observed) stays reproducible via the v2 fallback mode until the new trace lands |

## Resolved (recent)

- **2026-10-03 (night, run 15): S1-1d CORRECTED - the AoC sentinel '1' is REQUIRED in the genuine S>C packet tail; restored in `GamePacketBuilder.Finish()`.** Run 15 passed the oracle (zero `Bunch header overflowed`, zero `Error reading RepIndex`) but the client deadlocked at the handshake: it never sent `NMT Login`, so the emulator never sent Welcome and no spawn bunches flew. The client log shows why: the 37-byte challenge packet was received and DISCARDED (`Received packet with 0's in last byte of packet`, IDA sub_42453D0: the receive path strips the 38-bit outer header + the termination, byte-aligns, and drops the whole packet when the remainder's final byte is 0), so the challenge's ack was never processed, the client hit the 1s ack timeout and resent Hello, and the emulator (expecting Login at state 1) only answered keep-alives. The genuine capture proves the law at scale: all 28,930 genuine S>C packets with bunches carry EXACTLY a 2-bit gap between the last bunch's data end and the termination = [sentinel '1'][termination '1'] (`Debugging/output/s1d_genuine_challenge_parse.txt`); the genuine challenge packet's final byte = 0x03 = sentinel + termination, ours was 0x04 = termination only (the challenge's FString NUL was the last data byte). The sentinel sits OUTSIDE the client's bunch window ([BunchStreamStartBit, TotalBits-1) ends exactly at the bunch data end), so it never triggers the phantom-bunch parse - the phantom warnings came from the byte-rounded wholesale bunch copy (the BunchBitLength bit-exact delivery, KEPT). The 111/224 no-sentinel reading from the earlier S1-1d measurement is SUPERSEDED (wrong bit position). Shipped: Finish() = WriteBit(1) + AddTermination(); the SULV/GoodMove tail tests = [sentinel][termination][pad]; AckReferenceAssembler comments; two new diags with the client's post-strip check mirrored as regression tests. Suite 377/0/5. RUN 16 gate: zero warnings/RepIndex AND the client exits character select.

- **2026-10-03 (night): S1-1d SOLVED - the phantom-ch0 `Bunch header overflowed` root cause = two trailing-bit bugs in the S>C packet path; fix shipped.** Measurement (`Debugging/s1d_packet_tails.py` + the new `S1dPacketTailDump` diag -> `Debugging/output/s1d_genuine_packet_tails.txt`): **all 29,007 genuine capture packets have the bunch stream ending EXACTLY at the client's bunch window end** (= the UE5 termination-bit position, StripTermination semantics: the client's window = `[BunchStreamStartBit, TotalBits-1)`), zero parse failures with the validated `PacketParser` grammar, so the client never attempts a phantom bunch header on genuine traffic. The genuine S>C = bit-exact bunch concatenation (each bunch = `[header][BDB bits]`, no per-bunch array padding), then `[termination '1'][zero pad]`. The bit immediately before the termination is NOT always 1 (111/224 split over 335 sampled packets) - the genuine S>C carries **NO AoC sentinel** (the C>S direction's trailing `[1][1]` in `ClientSulvEmitter` is the client's own outbound convention, capture-faithful, untouched). OUR packets carried three leftover-bit sources inside the client's window after the BunchDataBits: (1) the **AoC sentinel '1' `Finish()` wrote before the termination**, (2) the **byte-rounded bunch array copied wholesale** (`WriteBitRange(bunch.Length*8)`) so the array's trailing pad bits sat inside the window, (3) (same mechanism) - the packet loop then attempted a phantom bunch header on the leftover >= 1 bit once per packet = the 12 warnings -> NetFaultState QuotaLimit escalation ~96ms after the opens (runs 13/14). **FIX (GamePacketBuilder.cs): `Finish()` drops the sentinel (the packet = `[bunches][termination '1'][zero pad]`, the termination = the file's last bit) and `BuildGamePacket` delivers the bunch BIT-EXACT - `BunchBitLength(bunch)` parses the bunch's own header (header bits + declared BunchDataBits, the bunch is self-describing) and copies only those bits; falls back to the whole array if the header does not parse.** The C>S reader side and the C>S emitters are untouched. Tests updated: `AckReferenceAssembler` (the byte-pad block removed - it mirrored the old wholesale-array copy), `ClientAckUpdateLevelVisibilityTests.Payload_TerminatesWithSingleSentinel` + `ClientAckGoodMoveTests.Payload_TimestampRoundTrip` (the sentinel assertion -> termination-only). `Aoc.GameServer.Tests` = **373 passed / 0 failed / 5 skipped**. **LIVE RUN 15 = the gate: zero `Bunch header overflowed` in AOC.log; expect the first session to survive past the streaming wait (the WP grants + terrain become testable via `Debugging/m6_streaming_gate.py`).**

- **2026-10-03 (late, run 14): P2-A1 LIVE GATE PASSED - zero `Error reading RepIndex` in AOC.log.** The 9-bit empty-changelist A1 is consumed cleanly on both the PC and pawn opens (0 RepIndex / 0 ReceiveProperties FAILED / 0 terminator errors / 0 invalid-field lines; all opens + the NPC channel reached `Channel now fully open`, the goblin replicator created). The disconnect remains (`Fault -> DisconnectCountdown` ~96ms after the opens, `Result=BunchHeaderOverflow`) and the **only remaining net warning = the 12 `Bunch header overflowed` lines - one per packet, each after the packet's real bunches, parsing a phantom `Channel[0]. Seq 0` header from the trailing byte-alignment pad bits** (our packets = transport 21B + byte-rounded bunches; 12/12 packets warned). This is now the ONLY known quota feeder = **S1-1d is the next task**: (a) measure the genuine capture's S->C packet tails (leftover bits per packet - do the real server's packets land byte-exact?), (b) IDA the client's packet-loop guard (find `Bunch header overflowed` xref -> the AtEnd/remaining condition) to learn what tail shape avoids the phantom header, (c) fix the emitters' post-bunch padding accordingly. Run-14 census: every other Warning/Error = benign startup noise (console-object re-registrations, physics decals, DLSS); `FindPlayerStartInAuthorityRegion` x6 = the client reaching player-start resolution (progress signal).

- **2026-10-03 (night): P2-A1 v28 trace analyzed -> ROOT CAUSE pinned -> the 9-bit empty-changelist A1 SHIPPED (both PC + pawn).** The v28 generative run (`ClientLogs/x64dbg_TraceExecLogger_v28_a1_read.txt`) settled every residual question: (1) `modeflag=0` -> **Mode B** on both opens; (2) the PreInit reader `End=15`/`End=14` = EXACTLY our NumPayloadBits -> **the A1 property processing reader is CARVED** (not bunch-level); (3) **PREINIT FIRED on both opens and SUCCEEDED**, consuming 10 (PC) / 12 (pawn) bits = the 9-bit prelude `[0][SIP(2)]`/`[0][SIP(1)]` + 1/3 bits eaten by the walker's data-node read; (4) **the smoking gun: the first field-read call logged the reader error byte with bit1 ALREADY SET** (`errb` low byte 0x03 at Pos=10/12) - the field loop never read a bit; it INHERITED the archive error from PreInit's walk (our A1 heads declare data nodes whose `[u16][...][slot-51]` reads overrun the carved remainder) and reported it as `ReadFieldHeaderAndPayload: Error reading RepIndex` - one per open, the run-13 quota feeder; (5) control: the End=155/End=311 field-loop runs (the possession family) show bit1 CLEAR and exit at Pos==End - clean. **FIX:** both A1s emit `[1][1] + SIP(9) + [magic=0][SIP(0)]` = the 9-bit EMPTY changelist - zero data nodes, the walk's skip path reads nothing, PreInit succeeds, the field loop starts at Pos==End and exits immediately (no handle reads, so the per-class Max is moot). `PawnV3BlockGenerator`: `A1PayloadBits=9` (`A1EntryBits=14` retired; block starts shift 5 bits up: 699/838/977/1116/1255/1394; content 1538->1533 bits); `PcV3BlockGenerator`: `PcA1PayloadBits=9`, the **verbatim 15-bit constant DELETED** (Option-2 violation + phantom-fixture provenance). Tests: `PawnSpawnEmitterTests` (new block starts + the A1 changelist decode-back) and `PcV3BlockGeneratorTests.GeneratePc_RootBlock_IsEmptyChangelist` (replaces `IsGenuineFifteenBitShape`). `Aoc.GameServer.Tests` = **372 passed / 0 failed / 5 skipped** (the 5 = pre-existing env skips). **LIVE RUN 14 = the gate: zero `Error reading RepIndex` in AOC.log.**

- **2026-10-03 (late): P2-A1 Phase 1+2a - the actor-root (A1) read chain pinned in IDA; reconcile run; v28 instrument staged.** All addresses in `AOCClient-Win64-Shipping.exe` (RVA). (1) **Error taxonomy** (`sub_3F2DC60` = ReadFieldHeaderAndPayload, decompiled; string block `0xA8A8A80`-`0xA8A9170`): run 13's `Error reading RepIndex` = the **Mode-B slot-50 bounded handle read (`sub_14F5520`) setting the archive error bit** (an overrun inside the handle read) - NOT a range rejection: an out-of-range handle walks the range list and lands as a null property + payload-skip (soft, `GetFromIndex failed`, verbose-only). Siblings: `RepIndex too large` (beyond the head range), `Error reading numbits` (slot-51 `sub_14F5750`), `Error reading payload` (SetData `sub_14F5CB0`). (2) **Slot-50/51 pinned bit-exact**: slot-50 = bounded SerializeInt (`value |= mask` per set bit, continue while `(mask<<1)+value < Max`, overrun = error); slot-51 = chunked varint (8-bit chunks, LSB continuation, 7 value bits, max 5) - both already mirrored by `Ue5BitWriter.WriteSerializeInt`/`WriteSip`. Mode-B Max = `headRange.start + 1 + headRange.count` (range nodes `[start +0][next +8][base +0x20][count +0x28]`, FProperty at `base + 24*(h-start)`). Mode dispatch = flag `*(*(conn+72)+240)&1`; Mode A = the NetFieldExportGroup path (`a4` = `sub_3F24AD0`), Mode B = the RepIndex path (`a3` = the per-class cache via `sub_1637400`) - the genuine capture ran **Mode B** (the fh-verified delta decode). (3) **Dispatcher** (`sub_3F2F820`): PreInit (`sub_44E4A40`) on the hasInit gate BEFORE the field loop; the loop = two unrolled `sub_3F2DC60` call sites (`0x3F2FB8C` first, `0x3F30152` loop-back); a field-read failure is **SOFT** (the dispatcher returns 1 and the block walker continues - matches run 13's sub-objects instantiating after the errors). (4) **PreInit (stock) = `[1 magic bit][slot-51 firstDataNodeIdx][raw 32-bit 0xABADF00D if magic][sub_44E6570 cmd-tree walk]`**; the walk's per-data-node wire form = `[u16][sub_44E0900][slot-51 nextIdx]` (leaf nodes route through `sub_44E6B90`), terminating when the final nextIdx = 0; success = walker-OK AND the final slot-51 value == 0 (the `ReceiveProperties: Invalid property terminator index` check `off_AA7BFE0`). The **magic constant is 0xABADF00D** (the memory-recorded `0xABADBE0D` was a misread). The genuine pawn A1 prelude = `[0][SIP(1)]` = ONE data node, identical on all 31 reassembled pawn channels. (5) **Offline reconcile negative** (`Debugging/s2_a1_reconcile.py` -> `Debugging/output/p2_a1_decode.txt`): both plain-field models (fields-from-bit-0 with Max scanned 33..4096, and prelude+fields) FAIL exact exhaustion on all 31 payloads -> the A1 interior is the **changelist walk**, not a plain property stream; full interior decode needs the client's per-class cmd tree (runtime), so the emitter target is the **minimal well-formed empty A1: `[1][1] + SIP(9) + [0][SIP(0)]`** (magic=0, zero data nodes -> PreInit succeeds reading nothing -> the field loop exits clean at Pos==End). (6) **Residual discriminator = the reader scope for the A1 property processing** (carved to NumPayloadBits vs bunch-level End) - both static models contradict one observed fact each (`ReceiveProperties FAILED` is verbosity-gated so its absence proves nothing); **`Debugging/x64_bp_setup_v28_a1_read.dd64`** (4 log BPs: PreInit entry `0x44E4A40` [reader End/Pos + mode flag], both field-call sites [End/Pos + rstart/rcount = the Max], post-slot-50 `0x3F2E016` [per-entry Pos + error byte]) answers it in one generative run; the emitter rewrite gates on that run.

- **2026-09-06: Stage 6 v3 client-trace capture pipeline — per-bunch identity join.** The v2 capture (2026-09-05, `ClientLogs/x64dbg_TraceExecLogger_v2_20260905.txt`) was 91.4% block-seq exact at population level but carried **no per-bunch identity**: its HDR BP (`0x0991C93`) was dead — mid-instruction (last byte of a `vmovupd` at 0x991C8D) inside unrelated AVX-512 function `sub_98F770`, 0 hits — and it had no SNA/export/channel-actor events, so 43.9% of GT bunches were "not observed". **v3 BP set** (`Debugging/x64_breakpoints.csv`, 14 log-only BPs, every argument register/offset IDA-verified): per-bunch identity at the header-dispatch merge point **`0x4231CAB`** (reached by ALL bunch kinds; Ch = `dword [rbp+0x68]` — machine bytes `44 89 5D 68` at 0x42311E5 are the ground truth, IDA renders the misleading `[rbp+3F0h+var_388]` —, Seq = `[rbp+0x74]`, flags = `byte [rbp+0x78]`, Total/Pos from `r12` = FInBunch/FBitReader @+0xA0/+0xA8), plus ProcessBunch entry, SNA entry/return/post-velocity, per-block loop top, export-section entry/exit (`0x427E810`/`0x427E9EA`), and SetChannelActor. `ClientTraceReader` parses the 8 new event kinds; `GtBunchRecord` gains `ExportBits`/`SnaBits`/`CheckSeq`; `ClientTraceAligner` v3 joins per bunch on **(channel, ordinal)** — both sides count EVERY parsed header (control/close/BDB-0/partial fragments) so the per-channel ordinal streams line up; (Ch,Seq) is a cross-check only (CheckSeq), not the join key, because IDA shows `var_37C` (Sequence) is written on the reliable path only. Per-pair oracles: `HdrTotal == DeclaredBDB`; client block-start seq == GT (delta 0 = exact; constant positive delta = prelude residual, REPORTED via `TailShiftHistogram`, not tuned — the PC +40 all-zero wire field is genuine, not a parser divergence); export-span and SNA-span matches; CheckSeq cross-check. The v2 population oracle is retained (traces with no HDR events fall back to v2 mode, so the 91.4% baseline stays reproducible). Sample run exercises the v3 window path (`Debugging/output/client_trace_diff_sample.txt`); the real v2 trace still reports in v2 mode (0 HDR events, unchanged numbers). **The v3 re-capture itself is a user x64dbg session — `docs/RUNBOOK-trace-capture.md`** (move the v2 trace aside → `dotnet run --project src/Aoc.Server -- SPAWN_REPLAY 1` — SPAWN_REPLAY is a CLI-arg-only gate (bare token check at `NativeConnectSequencer.cs:101`), env var does NOT arm it → launcher → attach x64dbg → `scriptcmd 0 Debugging\x64_bp_setup_v3.txt` (generated from the CSV by `Tools/x64dbg/gen_bp_setup.py`; module-relative addresses, no rebasing) → Run until `[Replay] REPLAY COMPLETE` → `dotnet test --filter ClientTraceDiffTests`). **Suite fixes in the same pass:** `GetCommandLineArg` now falls back to a same-named environment variable (CLI wins) and bool gates accept `1/true`/`0/false` — the documented "env-var gates" convention (this file + `RUNBOOK-live-client.md`) now actually works; latent out-of-bounds fixed when a key is the last arg. `PcRpcProbeTests` no longer sets an env var the probe never read — it passes `maxHandle` through the new optional parameter on `BuildParameterlessRpcBunch`. Timer-driven GameServer tests (`HostServesSpawnBunchesAfterHandshake`, `ReplayLoopTests.OutSeqAdvancesOnlyForDataPackets`) flaked under xunit's default collection parallelism (the multi-GB real-trace parse starved the in-process server's spawn/tick timers) → assembly now serialized via `xunit.runner.json` (`parallelizeTestCollections: false`), and the host test's drain is deadline-based (10 s, early exit at 3 bunches) instead of a 20-datagram budget keepalives could exhaust.

- **2026-08-27 (night): full-replay decode extended to Pawn / PlayerState / NPC channels + value-decode hardened.** `Aoc.GameServer.Replay.FullReplayReader` now routes each actor channel by its **real class CDO path** instead of channel-number guessing. Mechanism: the channel's FIRST hasPath export (captured in `OnExport` into `ChannelState.ExportPaths`) is the class CDO path — verified across the capture (`ClassPathFromExports` keyword-matches it to `PcSchema` / `PcSchema.BuildPlayerState` / `PcSchema.BuildPlayerPawn` / `PawnSchema` / `NpcSchema`). The SNA archetype GUID's ObjectId does **NOT** equal that export's path key, so the old archetype-GUID map (`_pathByObjId`) was removed; routing is now purely export-path-driven in the post-pass (after `reassembler.AbandonAll()`, once every export is seen). Verified transcript (`Debugging/output/replay_full.json`, gated by `AOC_SPAWN_V3_JSON=1`): 373 channels, 48 resolved `actor_class_path` — ch3 `AAoCPlayerController` (46 named+typed props), 46 NPC channels (`Goblin_*`/`Node_Villager_*`/`Skeleton*`/`Guard_*`/`AnimatedArmor_*`), 1 `APlayerState`. **Task 1 value-decode**: `PropertyValueDecoder.ReadTypedPropertyValue` FString path is now desync-safe (reads `SerializeInt(1<<20)` length, guards `len<=0`→`""` and `len>1024`→`(FString too long)`, then `ConsumeRemainder` forces alignment to `propStart+payloadBits`); the 72-bit `ObjectRef` decode (64-bit LSB-first ObjectId + flag byte) likewise ends with `ConsumeRemainder` so a misread length can't desync the stream. `DecodeActorClassPath` now bounds `numGuids` (`> 4096` → return null), killing a previously-fatal infinite loop on mis-framed open bunches. **Caveat — SUPERSEDED 2026-08-27 (later same day):** the NPC/PlayerState `ActorSchema` handle maps are NO LONGER placeholders — `NpcSchema.Build()` and `PcSchema.BuildPlayerState` (delegating to `PlayerStateSchema.Build()`) now carry base-first maps built from `Debugging/aoccharacter_repindex_map.json` (205 leaf props, handles 32–236) and `Debugging/aocplayerstate_repindex_map.json` (210 leaf props, handles 25–234); 30/47 NPC+PS channels decode named properties (see RESOLVED row above). Remaining gap is leaf-prop TYPE accuracy (name-derived; full semantic decode needs IDA `.rdata` `PropPointers` type recovery). Full `Aoc.GameServer.Tests` = 231 passed / 3 pre-existing env failures (missing `ClientLogs\x64dbg_TraceExecLogger.txt`) / 4 skipped — no regressions.

- **2026-08-29: FName dictionary wired into decode + emit pipelines.** `Aoc.Protocol.Wire.FNameResolver` (bidirectional; configurable path: explicit arg → `AOC_FNAME_DICTIONARY` → exe-local `fname_dictionary.json` → walk-up to `docs/reference/fname_dictionary.json`) resolves FName ComparisonIndex ↔ name for both READ and WRITE. `Ch3FNameDecoder` resolves ch3 property-replication command FNames (`StatRepInt32EveryoneProxy`, `StatRepFloatArrayEveryoneProxy`, `CurrentEffects`, `IndexedStates` — corrected from the `TRACE - ch3 Command Dispatch.md` preliminary labels) and RPC FNames via `FNameResolver.ReadFName`. Read-side wired into `ClientSulvReader` (`CsSulvDecoded.Name`), `ClientServerMoveEmitter`/`Reader` (`CsServerMoveDecoded.Name`), `ParsedBunch.ChannelNameResolved`, and `FullReplayReader` actor-class resolution; write-side `ActorBuilder` FName property case routes through `FNameResolver.Write`. 16 FName/Ch3/replay-resolution tests green (`FNameResolverTests`, `ReplayFNameResolutionTests`, `Ch3FNameDecoder` round-trips); dictionary consumption documented in `docs/ida/FName_Pool_Dump.md` (Consumed by).
  - **Tier 1 (channel-name resolution in `ActorBuilder.WriteBunchHeader`):** `EmitContext.ChName` lets the generative pipeline name a channel by human-readable EName (e.g. `"Actor"`) instead of a numeric index. It resolves through new `FNameResolver.TryGetHardcodedIndex(name, out idx)` (reverse of `HardcodedNames` — returns **EName 102**, NOT the pool index 531 that `TryGetIndex` returns) and emits the `ParseStaticName` channel-name wire form (`WriteBit(1)+WriteSip(idx)`); falls back to the existing numeric `ChNameENameIdx`/`ChNameString` path when the name isn't a hardcoded EName. Verified wire-identical to the legacy numeric path and round-trips back to `"Actor"` via `PacketParser.ParseBunchHeader` + `FNameResolver.ResolveEName`.
  - **Tier 2 (RPC-by-name emit):** `PcRpcProbe.BuildRpcBunch(rpcFName, chSequence, channel=3)` emits a named ch3 RPC bunch — the inverse of `Ch3FNameDecoder.ReadRpcFName`. It resolves the name via `FNameResolver.TryGetIndex`, measures the `FNameResolver.Write` (generic `FName::Serialize` form, used by `UActorChannel::ReceivedRPC`/`sub_3F33E80`) bit length, writes the bunch header via `ActorBuilder.WriteBunchHeader` with `ChName="Actor"`, then appends the measured FName bits + byte termination. Round-trip test builds `BuildRpcBunch("ClientMoveResponsePacked", 1)` → `ParseBunchHeader` → `ReadRpcFName` == `"ClientMoveResponsePacked"`. `BuildRpcBunch` is the human-readable entry point for emitting RPCs by name in the generative pipeline.

- **2026-08-25 (night): possession hunt — root-block fix, transport stabilization, dispatch-path
  disproven, FName mapping built.** Seven live runs + IDA + bit-scan + capture decode.
  (1) **Root block:** genuine PC-open root = `[1][1] SIP(15)` + payload `000100000010000`
  (flags at payload offsets 3,10; zero GUID material). Old h12/h13/h15/h14 stream retired;
  emitter fixed; client no longer crashes at spawn. Test: `GeneratePc_RootBlock_IsGenuineFifteenBitShape`.
  (2) **Possession:** NOT pushed S→C as PC.Pawn (bit-scan: zero pawn/PC/PS refs in 29,010
  frames). C→S RequestInit → S→C ClientInitializeCharacter handshake (both parameterless).
  FName indices from full_chain.csv: CIC=0x553AB, RIC=0x1DCD1. .rdata ordinals: CIC=181,
  RIC=941 (AoCPC); SULV=132, ClientRestart=36 (APC). Wire calibration: SULV cells decode
  `[SI(134)][SIP(49)]` ⇒ wire=ordinal+2 within APC.
  (3) **Stock RPC path unused:** probe handle=85 verified sent → ZERO hits at sub_44E4D20 or
  sub_44E4620-name-store ⇒ Intrepid uses a custom dispatcher (unknown; THE blocking unknown).
  (4) **Transport:** honest notify history fixes ~40 s reliable-window disconnects; sessions now
  indefinite. SIO_UDP_CONNRESET ioctl stops ICMP-reset log spam.
  (5) **Probe infrastructure:** PcRpcProbe (sweep/single-shot/pacing/envelope/wrap modes,
  auto-resume cursor, progress file). All raw-mode coverage VOID.
  Artifacts: `Debugging/output/PC/` (live pulls, walk_chain.py, full_chain.csv),
  `Debugging/output/{cmdtable,functable}.bin`, `Debugging/scan_function_links.py`,
  `Debugging/analyze_rpc_hunt.py`, `Debugging/function_link_scan_full.json`.
  Tests: GameServer 215/3(pre-existing)/4; DocTests 9/9. Next gate: find Intrepid's real
  post-open command dispatcher via IDA PreInit→ReceiveBunch trace.

- **2026-08-25: live re-test #6 — ALL THREE ACTOR OPENS SUCCEED on the real client
  (PC + Pawn `PlayerPawn_C` SetChannelActor ch4 + PlayerState ch5), and the client SENT
  GAMEPLAY RPCs back on ch3** (28/241/834-bit bunches). New failure decoded to one field:
  while serializing those RPC references, `GetObjectFromNetGUID` hit
  `Network checksum mismatch … [pawn]InteractInfo, 3806965137(stored), 3257521646(computed)`
  → `NetChecksumMismatch` → disconnect. Our six pawn component chains replayed CAPTURED
  checksum constants; those hash runtime object identity, which differs for our freshly
  instantiated components. Fix: omit the checksum field entirely (flags 0x03 hasPath|noLoad)
  — binding without checksums is proven by the PS archetype/level chains. Keepalive kept
  the session alive well past the old 60 s starvation point. Next gate: live re-test #7 —
  the emulator must now HANDLE the client→server RPCs (possession/ClientRestart territory,
  P4) instead of failing bunches.

- **2026-08-24 (late night): live re-test #5 — NO bunch failures at all; connection survived
  world entry; failure mode changed to a 60 s starvation timeout, root-caused + fixed.**
  PC and PS opens stable; pawn open processed but `Unresolved Archetype …
  9327572450991073355` — decoding OUR OWN sent bunch (spawn dump) showed its export section
  carried ONLY the six component chains: `BuildPawnExportEntries` was capture-derived
  (genuine resolves archetype via cache assigns) and never bound the SNA identities. Fixed:
  arch+level chains prepended (PC-shaped; identities = PawnArchetypeObj/PcLevelObj, path
  CONFIRMED genuine from the unpacked exports
  the unpacked export at D:DEVAOCxtractedxportsAOCContentThirdPersonCPPBlueprintsPlayerPawn.json, which also
  verifies all six sub-object names). ALSO fixed en route: the pawn generator's hand-rolled
  transform wrote 296 bits that do NOT match the client grammar (84) — pawn SNA now goes
  through `ActorBuilder.WriteSerializeNewActor` (the live-proven path). Pawn legacy block
  stream (residual+S0+9 blocks) retired as pre-recalibration. **Starvation fix:** the server
  sent nothing after the spawn burst, so the client's packets went unacked and
  `UNetConnection::Tick` killed the session at its 60 s threshold ("waiting for async
  loading" → back to character select). Continuous post-spawn keepalive loop added (1 s).
  Tests reconciled. Next gate: live re-test #6.

- **2026-08-24 (late night): live re-test #4 — the fresh-channel sequence rule CONFIRMED
  (pawn/PS opens processed for the first time); PS open SUCCEEDED end-to-end; two new
  defects decoded and fixed.** (1) Pawn (ch4): `Unresolved Archetype GUID … 7880045279628352919`
  → Actor NULL/NOT_IN_CACHE — the pawn SNA wrote the unexported "well-known" class constants
  (`PawnClassArchetypeObj`/`PawnClassLevelObj`) while the bunch's export section binds
  different identities. RULE: an actor-open's SNA archetype/level MUST be GUIDs its own
  export section registers. Fixed: SNA now writes `PawnArchetypeObj` + `PcLevelObj`
  (both bound by `BuildPawnExportEntries`). (2) PlayerState (ch5) open SUCCEEDED
  (SetChannelActor + replicator), then its stub stably-named block ("DefaultSceneRoot",
  hypothesized class) failed client resolution → "Stably named sub-object not found" →
  engine `RequestExit` = the hard crash. Fix: PS emitter is now P3-minimal
  exports(arch+level)+SNA ONLY — stub sub-object chains/blocks removed (the genuine PS
  topology remains unverified; root props are P4). Tests reconciled
  (`PawnSpawnEmitterTests` archetype/level expectations, PS test rewritten to the
  SNA-only contract). Next gate: live re-test #5 — expect all three opens to process;
  remaining unknowns are the pawn's capture-derived stably-named blocks against the real
  PlayerPawn BP and post-spawn state.

- **2026-08-24 (late night): live re-test #3 — the PC open SUCCEEDS END-TO-END on the real
  client** (class chains bind via the level-chain shape; `Instantiating sub-object.
  Class: ActionResponseComponent/LevelingComponent/CombatProfileComponent` + instance-GUID
  registrations in AOC.log frame 541), and the failure moved PAST the PC bunch entirely.
  Two new defects decoded and fixed: (1) **fresh-channel sequence rule** — IDA
  `sub_3F34BA0` (`UChannel::ReceivedNextBunch`): a reliable bunch is processed only when
  `ChSequence == *(conn+5232)[chIdx] + 1`; every fresh channel initializes to the same
  connection base, so ALL three opens must carry the identical first sequence
  (`InReliableBase+1`, e.g. 253) — our pawn(+1)/PS(+2) offsets queued them forever
  ("unreceived dependency: 254 / 253"). Pawn/PS now use `profile.PcChSequence` directly.
  (2) **Possession bunch retired from default emission** — its raw ClientRestart RPC bytes
  arrive on the PC channel AFTER the open, i.e. in DELTA mode where ProcessBunch parses
  them as V3 content blocks → garbage sub-object GUIDs → ContentBlockFail. Genuine
  delivers possession inside the RepLayout RPC stream (P4); gated behind
  `AOC_SEND_POSSESSION=1`. Emission set is now PC/Pawn/PlayerState (3 bunches).
  Tests reconciled. Next gate: live re-test #4 (expect pawn+PS opens to process).

- **2026-08-24 (night): live re-test #1 — the 40-bit tail fix CONFIRMED on the real client;
  failure advanced from "SNA desync" to "component class resolution", then fixed.** The client
  now consumes our PC open cleanly through the SNA: archetype + level GUIDs resolve from the
  inline exports, `RegisterNetGUID_Client` spawns `AoCPlayerControllerBP_C_…`, `SetChannelActor`
  fires (AOC.log frame 581 — previously impossible). The new failure decoded exactly:
  `ReadContentBlockHeader: Unable to read sub-object class` with SubObj/ClassObj = our minted
  component GUIDs. IDA (`sub_42740F0` InternalLoadObject export mode) explains both halves:
  (a) UNPATHED export entries can never yield an object (cache lookup only) — the standalone
  unpathed INSTANCE exports are retired (the genuine carries none; the client constructs each
  component FROM ITS CLASS and binds the SubObj GUID itself); (b) PATHED entries pass flags
  bit1 (bNoLoad) into the resolver (`sub_427EF30`) — with NoLoad=true the class paths were
  registered but never loaded. Fix: component CLASS exports are now pathed + **NoLoad=false**
  with a bare `/Script/GameSystemsPlugin` module-GUID stub outer (genuine GMCommands-chain
  shape). **Budget discovery:** BunchDataBits is `SerializeInt(8192)` (13-bit cap) — the first
  cut of the class chains pushed the payload to 8489 bits, which silently wrapped to 297 and
  the bunch header underflowed; stub outers brought it back to 7017 bits and `BuildBunch` now
  throws past 8191 instead of shipping corrupt wire. Also: the NMT-18 `NetGuidAssign` control
  bunches are an unvalidated construct (client registered ZERO of the 11 assignments; flagged
  their packet corrupted at seq 6762) and are DISABLED by default (`AOC_SEND_NETGUID_ASSIGN=1`
  re-enables). Tests 203/3/4 (3 fails = deleted trace file, env loss). Owner:
  `wire/Game_Packet_Wire_Format.md` §Spawn Debugging + `evidence/2026-08-23_postSNA_trace.md`.
  Next gate: live re-test #2.

- **2026-08-24 (evening): PC ContentBlockFail root cause PROVEN from the genuine capture — the
  missing 40-bit post-transform tail.** The ChSeq=954 PC open in `replay_data.bin` carries a
  40-bit ALL-ZERO field between the SNA transform end (bit 468, SNA-relative) and its first
  content block (bit 508); the live client consumes exactly those 40 bits (x64dbg: post-velocity
  trap @6445 → block-loop call site @6485 on our emitted bunch). A full-replay sweep (~150 opens)
  shows the tail is PC-channel-specific — every pawn/PlayerState/NPC open has tail = 0. The
  genuine decode also forced two structural corrections: **the genuine stream has NO terminal
  marker** (the client's block loop exits on reader exhaustion; our `[0][1]`+SIP(0) terminator is
  retired) and **genuine opens are root-first** ([1][1] ActorRootRepLayout carrying a real
  RepLayout payload — PC: 519 bits — followed by sub-object blocks; our component-only topology
  is an accepted P3 divergence, root-first restructure = P4 follow-up). Fix shipped:
  `PcV3BlockGenerator.PostTransformTailBits = 40` written after the transform; tests reconciled.
  The same-day-earlier "remaining desync is runtime state / dual-cursor" conclusion below is
  **superseded** by this proof (the dual-cursor offset IS the bunch header; the +40 was this tail).
  Owner: `wire/ReplicationGrammar.md` §3 + `evidence/2026-08-23_postSNA_trace.md`.
  Next gate: live-client re-test (P3 no-fail), then the client-exact decoder oracle.

- **2026-08-24: post-SNA reader trace — the actor-open grammar facts F1/F2/F3 are
  settled by IDA; the live `ObjectReplicatorReceivedBunchFail` mechanism is now
  understood.** Owner: `wire/ReplicationGrammar.md` §2–§3 +
  `evidence/2026-08-23_postSNA_trace.md`. (F1) `ProcessBunch` (`sub_3F2A2A0`)
  consumes ALL post-SNA bits via its content-block loop — there is no separate
  ReceiveProperties pass; the "ReceiveProperties: Invalid property terminator
  handle" log site is inside `ActorRootPreInit` (`sub_44E4A40`), the channel-actor
  inline handler. (F2) Content-block sub-object refs are **raw 128-bit
  FIntrepidNetworkGUIDs** (`sub_42740F0` opens with an unconditional 4×u32 read;
  export-mode flags byte is scoped strictly inside `ReceiveNetGUIDBunch`;
  SNA resolves through the same vtable+832 live). The 2026-08-19 small-SIP
  `(idx<<1)|1` conclusion below is **superseded**. (F3) The channel-actor tail is
  `[magicBit][SIP cmdCount][tree]` and succeeds only when cmdCount==0; the logged
  `Handle=54384` IS a garbage cmdCount read from out-of-bounds memory (bit-scans:
  not present in any emitted byte under any encoding). The current emitted PC bunch
  parses CLEAN end-to-end under the traced grammar. ~~Next gate: x64dbg logging-breakpoint
  session (P1.2)…~~ — **superseded same day (evening entry above): the desync was the missing
  40-bit PC post-transform tail, proven from the genuine capture and fixed in
  `PcV3BlockGenerator`.**

- **2026-08-17:** **Prereq B (character-selection linkage) RESOLVED.** The char-selection token now
  resolves the correct character end-to-end. The write side already persisted the `GuidToHex`-swapped
  token (`CharacterStore.AddSelection` → `NormalizeToken`); the read side `GetSelectionByToken` was
  comparing the raw `PlayReply.game_connection_token` literally and missing, so the live handshake
  path (swapped `session.Token`) could silently fall back to `GetLatestSelection`. Fix:
  `GetSelectionByToken` now matches the token OR its swapped form. `XClientStoreTests
  .Play_Writes_Selection_And_Character_To_Store` is GREEN (Services 35/35); `SpawnNameResolutionTests`
  (token-hit over latest + fallback warning) stay green. The silent-fallback warning and the
  token / byToken / charId / name log line were already present in `NativeConnectSequencer
  .ResolveCharacterName`. `Selection.ClientKey`/`CharId` remain empty at `AddSelection` time (the UDP
  CharId is only known later in the handshake — captured where available, per plan item #4).
- **2026-08-17:** **C→S gameplay grammar — `ServerUpdateLevelVisibility` (SULV) decoded + first-principles BitDiff oracle GREEN.**
  The client→server `SULV` RPC (reliable, channel 3) is fully reverse-engineered from 11 captured
  datagrams (6×964B + 5×130B) and re-encoded byte-faithful: 152-bit game-data transport + 45-bit
  C→S bunch header (no `IsPaused`; check seq `SerializeInt(1024)` = 10 bits; `EName[102]` = Actor;
  BDB `SerializeInt(8192)` = 13 bits) + N×834-bit visibility cells (49-bit header with a single
  varying flag bit @46, 32-bit len=89, 88-char `_Generated_` sub-level path + NUL, 41-bit zero
  footer) + the 9-bit `0x3` sentinel/termination. **No explicit cell count** — `N = BDB / 834`.
  `BitDiff.Compare(fixture, emit, …, startBit:0)` → `Passed=true`, `FirstDiffBit=−1`,
  `TotalDiffBits=0` over the **full** datagram on all 11 fixtures (`CsGameplayBitDiffTests`; the
  fixtures are the real captured bytes — not emitter output, so this is not a tautology).
  `ClientSulvReader` round-trips the same fixtures. **`ServerMove` C→S emitter**
  (`ClientServerMoveEmitter`/`ClientServerMoveReader`) added: unreliable non-control bunch,
  BDB=230, 36-bit timestamp at payload bits `[56,92)` — only the timestamp is ground-truthed
  (via the pre-existing `BunchScanner.DetectServerMove` heuristic); the other 194 payload bits,
  the exact channel, and the name-field presence are assumptions. **No movement capture exists,
  so the ServerMove `BitDiff` oracle is deferred** — its tests are self-consistency only. The
  `BunchScanner` detection heuristics are the pre-existing ground truth this doc documents (not
  superseded). Canonical wire doc: `wire/CS_Gameplay_Wire_Format.md` (new). The server→client
  replies are `wire/Ack_Wire_Format.md`.
- **2026-08-16:** **BunchFramingWalker off-by-one framing fix — closeout (overturns the gate=1
  RepLayout-export misdiagnosis).** Root cause: `BunchFramingWalker.FramePacket` framed each
  server→client replay packet from the capture tool's `BunchStartBit`, which is **off by one
  bit on a subset of packets**. From a one-bit-off start the walk frames a **phantom**
  unreliable partial-initial+FINAL bunch (~4900 bits) that swallows the real reliable partial,
  so the export gate read at that misaligned position reported a spurious **gate=1** where the
  real bit is 0 (IDA-grounded truth: gate=0 in all real captured export sections). That
  phantom gate=1 is what the 2026-08-16 archetype survey read as "every NPC cluster opens with
  gate=1 RepLayout export" — it was never a wire flavor. Fix: `FramePacket` now tries shift
  candidates {0, −1, +1, −2, +2} around `BunchStartBit` and keeps the parse whose last-bunch
  content-end lands within 8 bits of `start + BunchBits` (window exhaustion), falling back to
  the legacy shift-0 parse. Evidence: `FramingPhantomTests` (3/3 green); re-measured A/B over
  the full replay — **channels 208 → 373** (opened 113 → 193) and FullReplay malformed
  **28,614 → 37,942** (+9,328). Both deltas are the same root cause: the buggy walker's phantom
  frames had swallowed the real reliable bunches, so the fixed walker now feeds the
  (incomplete, analysis-only) reader far more real content — malformed counts reader
  completeness, not framing correctness. The re-measured NPC survey clusters by clean archetype
  (e.g. `0x6D5B8B6E7A3DDD97`×53 pawn, `0xC3E8EE6168429C0D`×18 PlayerState) — no misparse-
  signature clusters. **M5 "spawn ONE NPC" is therefore blocked by the missing non-player
  fixture/emission, not by export grammar** (T3/T5 gate=1 reader/emitter stay deferred — no
  gate=1 section exists in this capture). Owner docs: `wire/NetGUID_Exports_Wire_Format.md`
  (gate=1 section flipped to OVERTURNED + Overturned-claims item 5) and
  `ida/IDA_Functions_And_Offsets.md` §10 (dispatcher `sub_427E810` + gate=1 branch
  `sub_427E120`, capture-absent).

- **2026-08-16:** **M5 Prereq A — PC ContentBlockFail resolved (gate green).** Root cause:
  the V3 content-block walk did not stop at the channel-actor `[0][1]` root block, so it
  re-walked the 492-bit post-V3 RepLayout as a phantom block → overflow (the 7 prior
  `GameServer` PC-spawn/V3 walk failures). Fix (Option A — root-cause, per DoA constraints):
  `V3PostV3Validator.Validate` now `break`s the block loop when `ContentBlockReader.ReadBlock`
  returns an `ActorRoot*` block; `ReadBlock` termination was left untouched (Option B forbidden —
  it would feed the MALFORMED metric). Full-bunch `BitDiff` over the **entire** 4864-bit
  payload → `Passed=true`, `FirstDiffBit=−1`, `TotalDiffBits=0`, 608 B = 608 B
  (`PcSpawnFullBunchTests.FullBunch_RemappedVsEmit_Passes`). Live-client re-test deferred to
  M6 (per Prereq A DoA). Diagnostic note: `AppendCaptureV3Region` VERBATIM mode clips the SNA to
  bit 4126 before appending the capture tail (emit[4126..4850] == cap[4140..4864]), so verbatim
  replay does not reproduce the capture's pre-V3 SNA — flagged for the M6 live-client slice.
  Full-sln run: GameServer 224/224 (was 200/207).

- **2026-08-16:** **pawn FULL-BUNCH parity + Variant646 family + archetype survey.**
  (a) `PartialReassembler` gained `preserveExports`; full-bunch fixtures re-extracted
  (`captured_pawn_fullbunch_ch*.bin`); the real export section decoded (2793 b, six
  component entries, pawn as recursive outer — owner `wire/NetGUID_Exports_Wire_Format.md`
  pawn table) and replaced the synthetic entries (`SpawnEmitters.BuildPawnExportEntries`);
  **full-bunch BitDiff `Passed=true` (7743 b end-to-end) on ch78/94/111**
  (`PawnSpawnFullBunchTests`). (b) Variant646 spawn family (ch90/100/101/104/108/110,
  session rnd=0x6EE87EE4 = the PC session): same 10-GUID topology, residual 136 b,
  B3 +18 b per-player region, B6 post +207 b; `PawnSpawnTemplate.Family.Variant646`;
  gates green in BOTH frames on ch90/ch100 (`PawnVariant646Tests` 5/5) — the template
  generalizes across sessions. (c) Archetype survey of all actor-open channels
  (`NpcArchetypeSurveyTests`): pawns×12, PlayerState×8 (clean read; topology in-flight).
  The same-day claim that "every NPC cluster opens with gate=1 RepLayout export sections"
  is **superseded (2026-08-16)** — it was a `BunchFramingWalker` off-by-one framing
  artifact, not a wire flavor (see the Resolved entry below and
  `wire/NetGUID_Exports_Wire_Format.md` "Overturned claims" item 5); M5 "spawn ONE NPC"
  is not blocked by export grammar.
- **2026-08-16:** **M4 ACK emit-side first-principles BitDiff oracle GREEN.** `AckBitDiffTests`
  (`src/Aoc.GameServer.Tests/`): `GoodMove_AckBitDiff_Passed` + `Sulv_AckBitDiff_Passed` both
  `Passed=true`, `FirstDiffBit=-1`, `TotalDiffBits=0`, equal length, over the **full** packet.
  Capture-side is `AckReferenceAssembler` (independent re-derivation of the C++ RE in
  `AOC-ROTP/src/net/game_server.h`); emit-side is the real builders. The SULV builder was
  fixed during this work: `BunchDataBits` `115+8N` → `114+8N` and a double-sentinel (manual
  in-bunch sentinel + `Finish()` sentinel) → single `Finish()` sentinel, matching the C++ RE.
  Canonical wire doc: `wire/Ack_Wire_Format.md`. **Live-client no-fail gate remains deferred**
  (below) — M4 stays PARTIAL. GoodMove `funcId 0x0aa846e9` is UNVALIDATED vs the real server
  (C++ RE disclaims it); the live re-test is its only confirmation.
- **2026-08-15 (p.m.):** **pawn spawn BitDiff gate GREEN** — `PawnSpawnBitDiffTests`:
  `BitDiff.Passed=true`, `FirstDiffBit=-1`, `TotalDiffBits=0`, 619 B = 619 B, on ch78 AND
  siblings ch94/ch111 (three different players from one parameterized template). T1: real
  pawn ActorOpen topology decoded (`PawnSpawnTopologyTests`; 9 sub-object GUIDs at
  pawn+{0,2,2,6,8,10,12,14,16}, B5/B7/B9 stably-tails close the stream at exactly 4950 b).
  T2: `PawnGuidRemap` value-based capture→emulator GUID substitution (independent of the
  emitter). Emitter rebuilt on `PawnSpawnTemplate` (+ `includeExports:false` export-stripped
  frame). **Supersedes** the same-day a.m. "post-V3 stream / 72-bit ref" reading — it was a
  misparse (see ReplicationGrammar Superseded); `PostV3ObjectRefTests` remains a round-trip
  test only. Semantic decode of the B1–B9 tail field streams remains open (template
  constants are byte-faithful, meanings pending).
- **2026-08-15:** pawn post-V3 object-ref emission built + unit-verified. 72-bit `ObjectRefCodec`
  NEW-ref encoder (byte-exact vs captured ch78 `PlayerState` ref `0x26968802A14F38FD` →
  `FD 38 4F A1 02 88 96 26 01`); `PostV3PropertyStream` generator (handle `SerializeIntFull` +
  `WriteSip` + value + terminator) wired into `PawnV3BlockGenerator.Build`; `PlayerPawnSchema`
  (31 handles, 10/13/15/16 = `ObjectRef`) derived from `APlayerPawnSchema`. `PostV3ObjectRefTests`
  2/2 pass. **Closes M2 (post-V3 RepLayout, Pawn) this phase** — oracle redefined from "BitDiff −1 on a
  delta bunch" to the captured-byte oracle (encoder byte-exact vs ch78 `PlayerState` ref + post-V3
  framing round-trip, `PostV3ObjectRefTests` 2/2). The full delta-bunch BitDiff + `sub_3F2F820` IDA
  boundary trace is tracked separately as a gated end-to-end validation (see open items).
- **2026-08-15 (M3):** chat envelope **writer** built + BitDiff-verified vs all 9 `chat_p*.bin`
  fixtures. `ChatWireFormatWriter.WriteChatEnvelope` is the exact inverse of
  `ChatWireFormatReader.Decode` (emits `[0][1]` + SIPs + 3/11-bit `GapBits` verbatim + NUL-inclusive
  FStrings + 26-bit `0x32` tail). Oracle `BitDiff.Compare(captureRegion, emit)` → `Passed=true`,
  `FirstDiffBit=-1`, `TotalDiffBits=0` for all 9 (`ChatWireFormatWriterTests`, 19 assertions). Closes
  M3 on **byte-fidelity only**; novel-message emission + live-client render gate stay deferred (the
  header fields `field0`/`field1`/`field2` + gap + tail remain unmapped — see open items).
- **2026-08-12 (Phase A):** client-exact V3 content-block start = **bit 4140** in
  `captured_pc_spawn_reassembled.bin` (127-bit `SpawnTailResidualBits`); 4126 = fixture
  walker anchor (113-bit `FixtureResidualBits` = 4140 − 14). Code: `SpawnHeaderReader.cs`.
- **2026-08-09 (P5):** SNA writer parity; 2-block PC content topology (destroy 140b +
  actor-root 106b, ends @4372); "pawn spawns at V(0)" claim retired.
- **2026-08-07 (T2):** replay↔client PacketId closed form: `clientPacketId =
  InitialSeq(14265) + 4 + nonKeepaliveIndex(pkt)`. Supersedes the "measured +2 drift"
  (that's only the asymptotic value). Details: `evidence/replay_alignment_T2.md`.
- **2026-08-04:** NetGUID export grammar RESOLVED (`gate(1)+count(int32)`, null-GUID
  entry end; 15/15 oracle chains). Overturns the `<<1` shift / 411-bit mask / uint16-count
  claims. Owner: `wire/NetGUID_Exports_Wire_Format.md`.
- **2026-08-03 (live x64dbg):** 15,685/15,685 content-block batches close exactly to the
  bit; every `[0x]` block reads `SIP(NumPayloadBits)` then carves the payload sub-reader.
  This **supersedes** the 2026-07-30 "no block-level SIP" claim (which is archived with
  the correction noted in `wire/ReplicationGrammar.md` §2.2).
- **2026-08-01:** `PcV3BlockGenerator.cs` compiles; no trailing block SIP in
  `WriteSubobjDynamic`. (Earlier "does not compile" claims are stale.)

- **2026-08-18 a.m.:** **PC spawn emitter rewritten — fully synthetic, no captured data (Option 2).** `PcV3BlockGenerator.Build` no longer clones the pawn emitter (its `V3StartBit=4126` pawn start) nor replays the 608 B `captured_pc_spawn_reassembled.bin` fixture / 492-bit baked `PcPostV3` substream. It now emits: (a) a clean `SerializeNewActor` (3 GUIDs + MAIN location + rot/scale/vel has-bits = 0) with **no pawn-only SNA residual**; (b) one `[1][1]` actor-root V3 block carrying the two scalar root props whose exact wire encoding is known — `NetDormancy(13)=114` (UInt8) and `bAlwaysRelevant(12)=True` (Bool) — using the **OPEN no-SIP grammar** (`WriteSerializeInt(37)` + `ActorBuilder.EmitProperty`, terminating on block exhaustion); (c) a `[0][1]` zero-payload block as the content-block-walk terminator. `SpawnLocation(17)` (client serializes it as 93 wire bits, not the naïve 96-bit `EmitProperty` form) and all NetGUID/struct root props are intentionally omitted — UE5 reads properties until block payload exhaustion, so a partial root stream is valid. **Ground truth:** the genuine PC ActorOpen in `replay_data.bin` (pkt#22) is 444 B / 8 V3 blocks / content @1230 (clean SNA, no residual); the 608 B / 4126 fixture was a hand-stitched reassembly never present in the raw capture, and its `PcPostV3` used the *update* `[SIP(payloadBits)]` grammar — wrong for an actor-OPEN. The retired `PcSpawnFullBunchTests` 608 B BitDiff gate was **circular** (fixture == emitter output) and is deleted; the `AOC_SPAWN_V3_VERBATIM` / `AOC_SPAWN_REPLAY` / `verbatimCapturePath` paths are removed. New oracle: `PcV3BlockGeneratorTests.GeneratePc_*` (block-structure assertion + a no-SIP round-trip that decodes `NetDormancy=114` and `bAlwaysRelevant=True`). Owning doc: `wire/ReplicationGrammar.md` §3.1. **Live no-fail gate (`ObjectReplicatorReceivedBunchFail`) deferred to M6** (`docs/RUNBOOK-live-client.md`) — the running emitter now carries zero captured bytes.

- **2026-08-18 p.m. — PAWN SPAWN EMITTER REWRITTEN FULLY SYNTHETIC (P2 COMPLETE, Option 2).** `PawnV3BlockGenerator.Build` no longer embeds `PawnSpawnTemplate` captured-constant blobs. It preserves the genuine 9-block V3 topology + per-block bit lengths (from `PawnSpawnTopologyTests`, 4950 b / 619 B standard path) and emits: SNA actor GUID minted per-player + well-known class constants `PawnClassArchetypeObj` (0x6D5B8B6E7A3DDD97) / `PawnClassLevelObj` (0xE42F6AFE6AC5E219) [cf. `PcArchetypeObj`/`PcLevelObj`, both ServerId/Randomizer=0]; spawn location from `SpawnProfile` (MAIN ÷10, 24-bit); nine sub-object GUIDs via the genuine stride pawn+{2,0,2,6,8,10,12,14,16} mapped onto the emulator NetGUID block, each `FIntrepidNetworkGUID{ObjectId,ServerId,RndFor}`. **Every captured value region is ZEROED** at identical bit length (127 b SNA residual, 64 b S0 hash, B1–B9 component tails/payloads) so the client's block walk stays aligned (empty/default property streams, like the PC emitter). **Capture-comparison gates retired:** `PawnSpawnBitDiffTests` / `PawnSpawnFullBunchTests` / `PawnVariant646Tests` + `PawnGuidRemap` deleted (they required byte-faithful capture, incompatible with the no-captured-bytes rule); replaced by `PawnSpawnEmitterTests` (first-principles structural fidelity at genuine offsets, location round-trip, explicit zero-value-region assertions). GameServer.Tests 236/236 pass. **Handle-map correction:** the player-pawn post-V3 handle map is `APlayerPawnSchema` (31 handles, SDK+ch78 grounded) — NOT 205. The 205-handle repindex map (`Debugging/aoccharacter_repindex_map.json`) is the C++ `AoCCharacter` base class, a DISTINCT class absent from the `APlayerPawn_C` chain (AActor→APawn→ACharacter→ABaseCharacter→APlayerCharacter→APlayerPawn_C), so its 205 props are not the player pawn's. Legacy `PawnSchema` (10 guessed props) marked SUPERSEDED in-code; `PlayerPawnSchema`/`APlayerPawnSchema` is authoritative; the 72-bit `ObjectRefCodec` was already unit-verified (`PostV3ObjectRefTests` 2/2). **Live no-fail gate deferred to M6** (`docs/RUNBOOK-live-client.md`).

- **2026-08-18 p.m. — GENUINE PC ACTOR-OPEN STRUCTURE RE-DERIVED (overturns the "2-block partial stream is valid" assumption above):** re-running the client-truth decode over the raw capture (`PcGenuineCaptureRepLayoutTests` → `genuine_pc_ground_truth.txt`) shows the real PC spawn is **8 V3 blocks + 6 export entries**, NOT 2 blocks. Exact topology (from `replay_data.bin` pkt#22, 3552 bits):
  - **Exports (6):** `obj=7007512969639917670 f=0x0A`, `obj=8148170414286792914 f=0x0A`, `obj=0 f=0x00` (terminator), `obj=15763318180128227436 f=0xCA`, `obj=6818626336930588388 f=0xE8`, `obj=14040148339446669030 f=0xDE`. **None set `hasPath` (bit0=0)** — the client resolves component/sub-object CLASSES from the *global* package map (assigned earlier in the level-load / prior NetGUIDAssign bunches), NOT from these export paths.
  - **Blk0 `[1][1]`** @1230: `CaravanLaunchNode(h20, NetGUID) = 31b`.
  - **Blk1 `[0][1]`** @1276: 44b command-tree (RPC / script struct).
  - **Blk2 `[0][0]`** @1330: sub-obj `subGuid=9475573615987523584` `cls=16140901064495857664` — 5b payload.
  - **Blk3 `[0][0]`** @1612: sub-obj `subGuid=246290604621824` `cls=114841790497947648` — 24b payload.
  - **Blk4 `[1][0]`** @1905: **stably-named** sub-obj `subGuid=7021800548587238252` — 88b payload.
  - **Blk5 `[1][1]`** @2132: `NetDormancy(h13)=114`, `bAlwaysRelevant(h12)=True`, `SpawnLocation(h17)=FVector 93b`.
  - **Blk6 `[0][0]`** @2259: **stably-named** sub-obj `subGuid=11284144349597664448` — 0b.
  - **Blk7 `[0][1]`** @2414: 0b terminator.
  - **Handle map VERIFIED:** `PcSchema` (h12=bAlwaysRelevant, h13=NetDormancy, h17=SpawnLocation, h20=CaravanLaunchNode) matches the genuine wire handles exactly → the schema handle ordering is correct; the open `[1][1]` no-SIP grammar is confirmed.
  - **Root cause of the live `ContentBlockHeaderNoSubObjectClass → ContentBlockFail` is now narrowed:** the genuine actor-open carries **4 component/sub-object blocks (Blk2/3/4/6)** whose `cls=` GUIDs must be resolvable in the client's package map. Our 2-block emitter produces none, and our single `[1][1]` block omits `SpawnLocation(17)` + `CaravanLaunchNode(20)`, so the client's `ReceiveProperties` overruns the payload and misreads the tail as a phantom `[0][0]` sub-object → class-resolution failure → disconnect. The "partial root stream is valid" claim is **WRONG for an actor-OPEN**: the real server emits the full block set.
  - **Pure-first-principles P0 plan (gates):** (1) emit the genuine 8-block topology with **synthesized** GUIDs (mint fresh actor/archetype/level/sub-obj/component-class GUIDs; do NOT copy capture GUIDs — per Option 2); (2) pre-populate the **global package map** with the 4 component sub-object class GUIDs → their blueprint/asset paths (from the SDK/AssetRegistry) so the client resolves `cls=` refs; (3) derive the 4 component sub-object identities + their RepLayouts (handle maps) from `Dumper-7 SDK header` / `Z_Construct_UClass_AAoCPlayerController` `PropPointers` — this is the IDA/SDK work the user authorized; (4) emit root `[1][1]` props via verified handle grammar: `CaravanLaunchNode(20)=null-NetGUID`, `NetDormancy(13)=114`, `bAlwaysRelevant(12)=True`, `SpawnLocation(17)=FVector(spawn point)`. The 6-export section must carry the synthesized component-class GUIDs with `no-path` flags matching the genuine `0x0A/0xCA/0xE8/0xDE` shape. **Oracle:** P3 = live client no-fail on all spawn bunches; P4 = client enters world + renders pawn.

- **2026-08-18 (late) — PlayerState spawn emitter rewritten fully synthetic (Option 2, no captured bytes).** `PlayerStateV3BlockGenerator.Build` now emits the genuine PS ActorOpen topology derived from the raw capture (`replay_data.bin` pkt#22 PC-adjacent channel): Blk0 `[0][0]` stably-named (DefaultSceneRoot) · Blk2 `[0][0]` dynamic sub-object (class export #0) · Blk3 `[1][1]` EMPTY rep-layout root (must NOT terminate the walk) · Blk4 `[1][0]` dynamic sub-object WITH rep layout (class export #1) · Blk6 `[0][0]` dynamic sub-object (class export #2) · `[0][1]` 0-payload terminator. The two genuine `[0][1]` command-tree blocks (Blk1 127b, Blk5 82b) and the Blk7 tail artifact are omitted (Blk7 was a 35-bit desync artifact — a real `[0][0]` sub-object needs ≥261 bits). GUIDs are **minted** (never captured); the SNA is exactly 388 bits (3×128 GUIDs + 4 has-bits loc/rot/scale/vel all 0), with NO location and NO `WriteSpawnTailResidual` (the 127-bit captured residual is a PC-only artifact and is correctly absent for PS). The 3 dynamic sub-object **class** identities are hypothesized to mirror the PC's component classes (`/Script/GameSystemsPlugin.{ActionResponseComponent,LevelingComponent,IntrepidSocialComponent}`) — `AAoCPlayerState` (SDK) has ZERO component members, so the real class names are unknown and documented as a hypothesis to resolve via IDA (`PlayerState::ReplicateSubobjects`) or the live client. **Wired into the spawn path:** `PlayerPawnSplicer.Assemble` → `SpawnEmitters.BuildPlayerStateSpawn` (channel `PcChannel+2`). Oracle: `PlayerStateV3BlockGeneratorTests.Build_EmitsGenuinePsTopology_NoOverflow` — round-trips the synthetic payload through `FindV3Boundary` + `WalkV3`, asserts 5 content blocks + correct `[bHasRep][bIsActor]` types + no overflow. The emitter carries **zero captured bytes**. Known limitation (same as PC/PS): the per-sub-object class identity is modeled, not yet verified — the live P3/P4 run is the oracle.

- **2026-08-19 — PC/PS sub-object wire desync FIXED (client `ContentBlockFail` root cause, first-principles).** The sub-object references inside the V3 content blocks must be written as **SMALL SIP package-map export indices**, NOT full-128-bit `FIntrepidNetworkGUID`s. The export section (`PackageMapExporter.WriteExportSection`) assigns indices 0..N-1 in array order, and the genuine AOC wire has the client read `ReadSip()` first, expanding to a full 128-bit `FIntrepidNetworkGUID` only when the value exceeds 65535. The previous writer emitted full-128 GUIDs inline; the client then interpreted the trailing bits as `bHasPayload=1` + a bogus ~121-bit payload, desyncing `ReadContentBlockPayload` → `ContentBlockFail` (the live failure the 2026-08-18 a.m. analysis in the P0 entry narrowed to "client overruns payload and misreads the tail as a phantom sub-object"). Both generators were fixed to the same rule: `PcV3BlockGenerator.WriteSubObjectDynamic` (Blk2–Blk5, export indices 3–6) and `PlayerStateV3BlockGenerator.WriteSubObjectDynamic`/`WriteSubObjectStably` (Blk0 stably=export 2, Blk2 export 3, Blk4 export 4, Blk6 export 5) now emit `WriteBit(bHasRepLayout) + WriteBit(0 bIsActor) + WriteSip(exportIndex) + stable/dynamic/hasPayload` — no inline GUID. The inline export sections (`BuildPcExportEntries` / `BuildPlayerStateExportEntries`) carry the component instance GUIDs + paths + PS/PC outer so the client resolves each `cls=`/`sub=` ref from the same index. **No captured bytes** — indices and GUIDs are minted. Regression oracle: `PcV3BlockGenerator_BuiltSpawnsParseWithoutOverflow` (builds the synthetic PC spawn → skips header+SNA (no residual) → consensus V3 walk → asserts `!overflow`, `foundEndMarker`, `blockIndex >= 6`). The PC/PS test `WalkV3` decoders were updated to the SIP sub-ref rule (stable==1 reads NO payload field; full-128 only if value >65535). All substantive legs green (GameServer 237 passed / 5 skipped, 0 attributable failures).

  > **SUPERSEDED (2026-08-19 evening) by the entry below.** The "SMALL SIP export index" rule alone is *necessary but not sufficient*: the genuine sub-object refs are **global** package-map indices (they reach 4873 in the genuine capture), assigned at level load — NOT indices into this bunch's handful of exports. Our refs at 2–5 therefore pointed at the wrong objects in the client's global cache → `SubObj: Null` → `ContentBlockFail`. The corrected fix references each component by its **full 128-bit GUID value** (resolved from the global cache we populate via `NetGuidAssign`) and sets the component export `hasPath=0`.

- **2026-08-19 (p.m.) — GlobalGMCommands export UNHOOKED from the default PC spawn (gated on GM flag).** Root cause of the 2026-08-19 client disconnect (`InternalLoadObject: Unable to resolve object from path. Path: GlobalGMCommands, Outer: NULL` → `Bunch.IsError()` → `ReadContentBlockHeader` fails → `ContentBlockFail`): the PC export section shipped a `GlobalGMCommands` entry (ObjectId `485698175673737329`, bare path, outer = GmCommandOuter module GUID `158953490572197689`) with `noLoad: false`, so the client eagerly tried to instantiate it, failed (the module NetGUID is never assigned — we only `NetGuidAssign` the 3 actor GUIDs), and poisoned the bunch before any content block parsed. **Fix:** the GMCommands export is *kept* in `SpawnEmitters.BuildPcExportEntries` but is now **omitted by default** and only appended when `includeGmCommands: true`. The flag threads `ClientSession.IsGm` → `SpawnProfile.IsGm` (set in `NativeConnectSequencer.OnHandshakeComplete`) → `PlayerPawnSplicer.Assemble` → `PcV3BlockGenerator.Build(includeGmCommands)`. (The PC component V3 refs are now resolved by **GUID value**, so no per-bunch export index tracks the GM gating.) No captured bytes. Oracle: `PcSpawn_ExportsGlobalGmCommandsClassGuid` now asserts 2 entries (no GM) by default and 3 (with GM) only when requested. **Known limitation (GM path, NOT fixed here):** a GM-flagged account still cannot resolve the GMCommands export on the client, because the `GmCommandOuter` module NetGUID + `GlobalGMCommands` path are never `NetGuidAssign`-ed (only the 3 actor GUIDs are). To make the GM path actually work, `NativeConnectSequencer.AssignPlayerGuids` (or an equivalent) must also assign that module/object path — a follow-up, out of scope for the "unhook it" ask.

- **2026-08-19 (evening) — PC sub-object `ContentBlockFail` ROOT CAUSE RESOLVED (IDA-confirmed, first-principles).** The client disconnect at frame 538 (`ContentBlockHeaderObjFail | ContentBlockHeaderFail | ContentBlockFail`, cascade from `ReadContentBlockHeader` → `SerializeObject` returning `SubObj: Null`) is now fixed. **IDA evidence chain:** `UActorChannel::ReadContentBlockHeader` (sub_3F2C340) calls the package-map `SerializeObject` (vtable+832) for each sub-object; that reader reads the NetGUID via the standard `FNetworkGUID` wire format (`[1 bit exported][index if exported / full 128-bit GUID if not]`). The genuine capture's block table confirms it — `sub=63 → index 31` is exactly `exported=1 (bit0) + index 31` (`63>>1=31`); genuine refs reach `sub=4873 → index 2436`, i.e. they are **global** package-map indices assigned at level load, not indices into this bunch's ~6 exports. `UPackageMapClient::InternalLoadObject` (sub_42740F0) confirms bit0 of the export flag byte = `hasPath`: with `hasPath=0` the client resolves the GUID from the **global** package-map cache (sub_4288D60); the genuine PC exports carry `hasPath=0` (flags `0x0A/0xCA/0xE8/0xDE` all have bit0=0). **Why our emitter failed:** it set `hasPath=1` + `/Script/...` paths on the component exports AND referenced the components by local export indices 2–5 — but those indices resolve against the client's *global* cache (which in our emulator holds only the 3 actor GUIDs), so the ref landed on the wrong object / Null → `SubObj: Null`. **Three-part fix (all minted, no captured bytes):**
  1. `NativeConnectSequencer.AssignPlayerGuids` now `NetGuidAssign`s the 4 PC component instance GUIDs (minted via `SpawnEmitters.DeriveComponentObjId(pcObjId, salt)`) + their `/Script/GameSystemsPlugin.*` class paths to the client's **global** package-map cache during the spawn handshake — mirroring the genuine level-load assignment.
  2. `SpawnEmitters.BuildPcExportEntries` component entries now set `HasPath = false` (no path), matching the genuine `hasPath=0`; the client resolves them from the global cache populated in step 1.
  3. `PcV3BlockGenerator.WriteSubObjectDynamic` references each component by its **full 128-bit GUID value** via `EmitGuidHelper.EmitSubGuid` (the canonical SerializeObject "new GUID" form: `WriteSip(0x10000)` sentinel + full GUID). The client resolves it from the global cache by GUID value — the same `SerializeObject` path the SNA uses for the archetype/level full-GUID refs (which already resolve). This sidesteps the global-index ambiguity entirely. **Tests:** `WalkV3` / inline walkers in `PcV3BlockGeneratorTests` and `SpawnWireTailDecodeTests` were corrected to read the `WriteSip(0x10000)` sentinel + full GUID from the *current* position (not reset to before the sentinel, which previously mis-read the sentinel bytes as GUID). All substantive legs green (GameServer **237 passed / 5 skipped**, 0 attributable failures). **Oracle:** P3 = live client no-fail on all spawn bunches; P4 = client enters world + renders pawn. (Cannot run the live client here — the live P3/P4 re-test is the remaining gate.)

- **2026-08-19 (final) — PC/PS sub-object wire REVERTED to SMALL-SIP-with-packing, superseding the evening "full-128 GUID value" decision (entry above).**
  > **SUPERSEDED (2026-08-24, IDA):** the `(index<<1)|1` small-SIP conclusion below is
  > **wrong** — `sub_42740F0` reads an unconditional 128-bit IntrepidNetGuid; the
  > export flags byte exists only inside `ReceiveNetGUIDBunch`'s scope or for
  > ObjectId==1; SNA resolves raw-128 through the same vtable+832. The genuine-capture
  > "sub=63 → index 31" readings were reassembly-framing artifacts. See Resolved
  > 2026-08-24 and `evidence/2026-08-23_postSNA_trace.md`. The shipped emitter's
  > raw-128 encoding is correct. The evening full-128 decision was itself a misread: the genuine AOC content-block sub-object reference is a **SMALL SIP package-map export index**, and AOC folds the `isExported` flag into the **low bit of a single `SerializeIntPacked` value** — `[value = (exportIndex << 1) | 1]`. The original oracle evidence (`sub=63 → index 31` = `(31<<1)|1`; genuine subGuids 0/31/2436/24 far too small to be 128-bit GUIDs) is decisive; plain `WriteSip(index)` (low bit 0) makes the live client read `isExported=0` and treat the next bits as a full 128-bit GUID → desync. **Final wire format (`WriteSubObjectDynamic`):**
  - `[bHasRepLayout=0][bIsActor=0]` + `WriteSip((instanceExportIndex<<1)|1)` + `bStablyNamed=0` + `bIsDynamic=1` + `WriteSip((classExportIndex<<1)|1)` + `bHasPayload=0`.
  - The component **instance** export stays `HasPath=false` (resolved via the global NetGUID cache, matching genuine `hasPath=0`); the component **CLASS** export is now `HasPath=true` (with the `/Script/...` path, PC as outer) so the inline class SIP resolves through the local export section. `BuildPcExportEntries(pcGuid, compInstance, includeGmCommands)` appends both the 4 instance and 4 class exports after PC/Level/[GM].
  - `PlayerStateV3BlockGenerator.WriteSubObjectDynamic`/`WriteSubObjectStably` got the identical `(index<<1)|1` packing fix for the same reason (PC and PS share the content-block sub-object serialization). PS Blk4's `bHasRepLayout=1` sub-object structure is a *separate, documented* unverified assumption, not changed here.
  - **No captured bytes** — every GUID/export index is minted (Option-2 pure first-principles). Regression oracle: `PcV3BlockGenerator_BuiltSpawnsParseWithoutOverflow` (synthetic PC spawn → consensus V3 walk → `!overflow`, `foundEndMarker`, `blockIndex >= 6`) now GREEN; full GameServer suite **237 passed / 5 skipped**, 0 attributable failures. **Remaining gate:** live client P3 (no-fail on all spawn bunches) + P4 (enters world + renders pawn) re-test — cannot run here.

## Test status (single home for counts)

Verified on this box:

- **2026-12-16 (checkpoint C1-C8, r121b-r131):** `Aoc.GameServer.Tests` **795 passed / 5 skipped / 0 failed** (800 total; TempVek scratch test removed) + `Aoc.Store.Tests` **11/11** + `Aoc.Services.Tests` **47/47** + `Aoc.Protocol.Tests` **154/154** + `Aoc.Tether.Tests` **19/19** + `Aoc.DocTests` **9/9**. Known live-only: `Aoc.Server.Tests.ClearTextGrpcTests` (needs live :5001). Repo hygiene checkpoint: r121b-r131 feasibility sources/plans/tests archived and stale plan paths updated.

- **2026-12-09 (r122b-M4b, GENUINE move-ack law):** `Aoc.GameServer.Tests` **764 passed / 5 skipped / 0 failed** (+4 net: ClientAckGoodMoveTests rewritten to the fixture law - Reencodes_Genuine_Fixture_Sample_BitIdentically x2, Payload_Carries_The_Envelope_Fields, Cadence; AckBitDiffTests.GoodMove RETIRED in favour of the fixture pin; temp recon test removed). DocTests 9/9 after PLAN sec 8/9 + this file update.
- **2026-12-09 (r122c, FRAGMENT-ROLE LAW - Mage run-B fix):** `Aoc.GameServer.Tests` **766 passed / 5 skipped / 0 failed** (+2: MageComponentWindowRoleLawTests - the REAL shipped SeedData catalog through the production seam reproduces the run-B host's numbers (known=98 groups=98 blockBits=24,583) -> 13-fragment component window [4,209 + 11x7,616 + 5,004] with flags bound to the STREAM ENDS (head=PartialInitial+pme / middle=plain / last=PartialFinal), Bard 12/12 arbiter unchanged). The law: ch19 partial-chain roles NEVER index the captured topology positionally - the old clamp stamped PartialFinal on frag 11/13 = the run-B corrupted-packet death (PLAN sec 9 postmortem); both tail sites now ride PickFragmentRole. HYGIENE (same round): ClientSetTime's (game, sync) pair now derives from ONE clock sample (SharedWorldClock.GameSecondsFromSync) - the old double sample could straddle a DateTime.UtcNow tick and violate the r119 ONE-CLOCK invariant; the r122c full-run pass re-settles the LoginResponse_SetTime flake this exposed. DocTests 9/9 after PLAN sec 9 + this file update.
- **2026-12-10 (r122d, IDENTITY THREADING - run-B2 follow-up):** `Aoc.Services.Tests` **46 passed** (+1: ResponseArchetypeOverride_DrivesField5_StoreUntouched - GetCharacters nested field 5 answers the forced class while the stored record + LastCharacterArchetypeId stay honest); `Aoc.GameServer.Tests` **766 / 5 skipped / 0 failed** re-run clean (the SetTime clock-pair fix now twice full-run stable), DocTests 9/9, Protocol 154, Store 9, Tether 19; Aoc.Server.Tests live fail = environmental. RUN B2 (user, r122c): WIRE CLOSED - client in-world with the mage emission fully consumed; identity gap (Bard displays + class-filtered empty spellbar) = the XClient record archetype law, fixed by ResponseArchetypeOverride (response-only). Rerun B3 owes the assumption-3 verdict (guessed bar castsable under class=Mage).
- **2026-12-10 (r122e, IDENTITY CARRIER CORRECTION - run-B3 falsification):** `Aoc.Services.Tests` **47 passed** (+1: ResponseArchetypeOverride_PatchesCreationPayloadClass - the forced class rewrites the CREATION PAYLOAD's embedded "class" JSON text in the response (CustomizationDataKey blob = the client's true identity carrier, verified byte-for-byte in boonthug's genuine 5,542-byte CreateInfoRaw; bottom-up LEN rebuild covers any name length; store verbatim), field-5 pin kept); `Aoc.GameServer.Tests` **766 / 5 skipped / 0 failed** (re-run standalone - the first r122e solution pass was killed mid-suite by the user, not a failure), DocTests 9/9, Protocol 154, Store 9, Tether 19; Aoc.Server.Tests live fail = environmental. Rerun B4 owes the identity verdict; if the patched payload STILL renders the old class the carrier is client-local - x64dbg class-string-read trace is banked (PLAN sec 9).
- **2026-12-09 (r122g-B7, THE GENERIC-ID DIFFERENTIAL: ord-4 = the base BODY, NOT race):** the user booted --AOC_ARCHETYPE_DRIVE 1 --AOC_ORD4_OVERRIDE 0x5429E86273BB0001 and played TESTVEKMAGE + boonthug. RESULT: both rendered a STANDARD MALE MODEL with the same very-purple skin - TESTVEKMAGE 'no customization', boonthug WITH HIS FACIAL HAIR CORRECT. READ: (a) the ord-4 field verifiably drives rendering (the override changed the body for everyone) but selects only the generic RACE-LESS MALE BASE record; (b) the generative CC-struct rides and APPLIES (the beard proves the morph channel end-to-end); (c) the [ORD4] APPEARANCEIDS dump (mod extended) = count 0 on ALL components incl. the creator pawn -> the AppearanceIDs array is NOT the race carrier, ruled out. In-world fields again held exactly the forced value (wire->field->renderer loop re-confirmed). Next: where does the genuine in-world pawn get race at all? -> solved in r122h.
- **2026-12-10 (r122l, B11 ORD-4 SWEEP RESULT + THE RACEGENDERAPPEARANCEID CARRIER FIND):** user ran the four unseen section-16 ids on TESTVEKMAGE (r122j flags + one --AOC_ORD4_OVERRIDE each). Results: D3D50D0000 = standard male, NORMAL color, weapons attached incorrectly, legs compressed/wobbly; DE51B1008D = head/torso/hands MISSING, weapons on ground, floating ghost-animation; E5141B20156F = standard male, normal color, weapons wrong, legs EXTENDED, very slow walk; E90A16B9004E = standard male, normal color, no armor, weapons CORRECT, animation GOOD. READ: all four parsed clean (every section-16 id is a live-valid record - the section grammar holds); the records are body PRESETS carrying proportions/sockets/materials; NONE is Vek or female => ord-4 NEVER carries race/gender (the B7 base-body law, WIDENED); purple occurred ONLY with the generic sub-record E86273BB0001 (bad material refs) => default ord-4 for no-record characters = E90A16B9004E (policy decision, ships with the user-word flips). THE NEW CARRIER (ObjectDump offline): CharacterAppearanceComponent (BaseModularAppearanceComponent grandchild; the pawn component) owns RaceGenderAppearanceId @0x560 - a FDesignDataObjectId slot our wire has NEVER written - plus CharacterCustomization @0x690 (our CC channel), Skeleton @0x160, MergedMesh @0x258; CharacterCreatorSubsystem holds BaseCharacterDataTable @0x50 (candidate race->appearance map) + CachedDataManager @0x58; CCAppearanceComponent.ApplyCharacterCustomizationBP is the callable repaint. Ord4ReaderMod v5 (installed; read-only) prints RACEGENDER/BODY/PCINFO/DTTABLE lines every 2 s. B12 = USER: boonthug 30 s (his RACEGENDER Guid = the genuine Kaelar-M record - opens the id domain) + TESTVEKMAGE w/ --AOC_ORD4_OVERRIDE 0x5429E90A16B9004E 30 s (expect RACEGENDER=0x0 -> fill-it-or-repaint-it fix shape). No production code changed this sub-round.
- **2026-12-10 (r122k, B10 SPLIT PASS -> THE ORD-4 UNIVERSE IS 5, offline):** B10 live (stamp r122j, --AOC_ARCHETYPE_DRIVE 1 --AOC_BCI_IDENTITY 1 --AOC_ORD4_OVERRIDE 0x5429E86273BB0001): TESTVEKMAGE race DISPLAYED VEK, client log had ZERO BunchIsError/ReadContentBlockPayload-FAILED lines - handle 11 consumed exactly 2 bits, the r122j ordinals + 4b/2b widths are PROVEN. Remaining defects: generic-male body + purple skin + class shows bard. Log forensics: every MeshSet (KaeM/RenM/VekF) + Vek_F_Hair clothing line sits at frame 137 (04:23:09, the select screen); world entry is frame 945 (04:23:27+) - the IN-WORLD pawn resolves NO MeshSet: the preview builds the body from the customization data locally, the game body comes from the ord-4 RECORD (still boonthug's constant). Class display = the r122e/f CLIENT-LOCAL law (separate banked suspect: the ch19 wrapper PrimaryClassId constant 0x000062CEC20F5679). STATIC DECODE (python -I over the shipped dbc, mtime 2026-07-06 - never rewritten): corrected section-table fields [u64 typeHash][u64 strOff][u32 byteSize][u32 count][u32 crc], sections contiguous; section 16 = SharedAppearanceInfo = 23 x 216 B records, each keyed-tailed [u64 hash][u64 0x23C75FB2DCB21FEE][u32 99]; own ids at tail-32 = EXACTLY 5: 0x5429E90A16B9004E / 0x5429E4D3D50D0000 (the fixture Chain-A = Hatemost) / 0x5429E4D51CE60000 (v31 = boonthug) / 0x5429E4DE51B1008D / 0x5429E5141B20156F; the other 18 = stubs (u32 pool ref at tail-32); all records reference the same 3 section-11 ids + 0x5429E3C7D27D0000 and differ only in the u32 sub-entry table. REFINES r122g: ord-4 is NOT minted per character and NOT a (race,gender) lookup - it is one of 5 shipped body presets (Hatemost and boonthug = 2 presets, 2 pawns). The Humanoid_* name chain at 130.68 M is the NPC side (payload = the next string, the r52 artifact) - no name->id table exists and none is needed. NEXT = run B11 (USER): sweep --AOC_ORD4_OVERRIDE over 0x5429E4D3D50D0000 / 0x5429E4DE51B1008D / 0x5429E5141B20156F / 0x5429E90A16B9004E on TESTVEKMAGE; if none renders Vek-female, ord-4 alone does not carry body race/gender and the SharedAppearanceInfoId -> MeshSet consumer becomes the next IDA dig. No production code changed this sub-round (docs/runbook/memory only).

- **2026-12-10 (r122j, THE ORDINALS DERIVED OFFLINE - ObjectDump closed B9 with ZERO extra client runs):** the re-run Lua SCHEMA dump printed NOTHING (no SCHEMA line, no miss-log) - the ExecuteInGameThread callback swallows errors in this fork; moot, because the Nov-24 UE4SS_ObjectDump.txt (the 122 MB F10 dump; ue4ss/Game/) carries the live property tables directly: grep 'GameSystemsPlugin.CharacterInfo:' -> CharacterGuid 118 / CharacterType 128 / CharacterName 130 / **CreatureOwnerName 140** / **Race 150** / **Gender 151** / ServerId 154 (renamed) / Level 158 / DynamicLevelAmount 15C / +bGmNoClip/bIsPhasedOut/PhasedOutStartTime/bRessurectOnTeleport/TeleportState/DeferredTeleportData; PlayerInfo grew too (bShouldSendOrgsAtWarWithToast, 3x MountCosmeticItemGuid, HeldItems @340 0x1F0-wide, SportFishingData, CurrentFishingGrounds, HomeAttunementLastUsed, DuelGuid...). THE WALK: 2 base bools + Guid(4) + Type(1) = Name@8 (v81b anchor); Name(1) -> CreatureOwnerName@9 (the B8 client-named landing site - INDEPENDENT corroboration); zero-gap scalars -> **Race@10, Gender@11**. The [em:] addresses resolve to /Script/GameSystemsPlugin.ECharacterRace + ECharacterGender => widths 4b/2b (ceil(log2(MAX+1))) stand. SHIPPED: defaults 10/11 (SpawnProfile, sequencer CLI fallbacks, WriteBciNameBlock params), docs+tests re-pinned (BCI 15/15; suite re-run below); the ordinals are ALSO the three-way method for ANY future walk-ordinal derivation (v81b-style live anchor + client-named misfire + ObjectDump offsets) - NEVER SDK order. B10 = USER live: rebuild, same B8 command line, TESTVEKMAGE expected Vek-female body, boonthug unchanged; suspect #2 if the right handle still bunch-errors = enum width (mitigate via a race-only single-entry run: --AOC_BCI_GENDER_ORD unset cannot happen - use a row w/o gender... simpler: the SCHEMA-ENUM names= count cross-check stays open).
- **2026-12-09 (r122i, THE B8 LIVE FAIL - THE LIVE PLAYERINFO SCHEMA LIES vs THE STALE SDK):** the user booted --AOC_ARCHETYPE_DRIVE 1 --AOC_BCI_IDENTITY 1 --AOC_ORD4_OVERRIDE 0x5429E86273BB0001 and played TESTVEKMAGE. Server side rode clean (BUILD STAMP r122h, [Sequencer] >> BCI IDENTITY ON: Race=2 (SIP 9) + Gender=1 (SIP 10), morph synthesized race=2 gender=1 class=8 morphs=84, ch19 wrapper generative 29280b, 13 spawn bunches sent). The client backed out to character select. THE ONE DECISIVE CLIENT LINE: 'ReceiveProperties_r: Failed to receive property, BunchIsError - Property=CreatureOwnerName, Parent=5, Cmd=8, ReadHandle=9'. DIAGNOSIS: the r107p name@SIP8 parsed cleanly (the chain envelope is right) but my [SIP9][race 4b] landed where the LIVE schema expects CreatureOwnerName - a pet-era replicated property that does NOT EXIST in the SDK dump (grep CreatureOwnerName across all .hpp = ZERO hits; the r104 RacialHorns trap reproduced: the on-disk Dumper-7 SDK PREDATES the running client build). So the live UCharacterInfo/PlayerInfo has properties INSERTED after CharacterName, and Race/Gender sit at higher handles (9..60, bounded above by the v81b LIVE anchors CurrentBreathingTime=61 - which confirms the insertions are all between Name and BreathingTime, i.e. in exactly the region the SDK got wrong). NOT a splicing/replay issue and NOT the wire grammar (the chain form is r107p-live-proven); it is a SCHEMA ORDINAL gap. SHIPPED r122i (gate-OFF, offline): (a) AOC_BCI_RACE_ORD/AOC_BCI_GENDER_ORD re-target the two walk handles with ZERO rebuild (WriteBciNameBlock gains raceOrdinal/genderOrdinal params, SpawnProfile.BciRaceOrdinal/BciGenderOrdinal default 9/10; the new Identity_Ordinal_Knobs test proves a retype changes ONLY the two SIP fields, length + values bit-identical); (b) UE4SS Ord4ReaderMod v4 dumps the LIVE class schema at client LOAD via ForEachProperty (documented in the local UE4SS Docs/lua-api/classes/ustruct.md) - [ORD4] SCHEMA <PlayerInfo|CharacterInfo> <idx> <TypeClass> <Name> off=.. flags=.. (CPF_Net=0x4000 decoded offline), NO world entry needed. B9 = the user boots the client once and pastes the [ORD4] SCHEMA lines -> simulate the IntrepidNet walk offline (validate against the Name=8 / Breathing=61 anchors, which are live-build facts) -> the true Race/Gender handles -> B10 = same boot + AOC_BCI_IDENTITY 1 with corrected ords. Residual suspect #2 if ords alone don't fix it: the enum WIDTH (4b/2b from ceil(log2(MAX+1)); if the live build grew ECharacterRace/Gender MAX the width shifts - the SCHEMA dump's Type column is the cross-check). PawnV3BciNameChainTests 15/15; full GameServer suite re-run owed before the commit.
- **2026-12-09 (r122h, THE BCI IDENTITY LAW - THE RACE CARRIER IS FOUND):** offline close of B7's open question with ZERO new live probes - three existing artifacts + the SDK. (1) The client log names the BCI record's class: 'InternalLoadObject loaded PlayerInfo ...PlayerPawn_C_....BaseCharacterInfo' -> UPlayerInfo : UCharacterInfo. (2) UCharacterInfo (SDK GameSystemsPlugin_classes.hpp 11808) declares CharacterGuid/CharacterType/CharacterName/**Race @0x128/Gender @0x129**/ServerID/Level/bHideNameplate/bGmHidden - ALL Net+RepNotify; UPlayerInfo adds the rest (Current-BreathingTime last). The morph struct's Race/Gender/Class remain RepSkip-ABSENT on the wire (r104 M1 tiling zero-slack; r122f's 'identity is client-local' REFINED: appearance identity rides BCI). (3) Ordinals: Debugging/output/v81b_walk_table_ch19_region.md names the genuine ch19 BCI leaves - CharacterGuid x4 (cmd 2, SIP 3..6), CharacterName (cmd 4, SIP 8 = the r107p live anchor), CurrentBreathingTime (cmd 35, SIP 61) - so cmd order = SDK declaration order (bReplicates 0, bIsActive 1, Guid 2, Type 3 ABSENT in the genuine sparse chain, Name 4) => RACE = SIP 9, GENDER = SIP 10. Widths: IntrepidNet bit-packs enums to ceil(log2(MAX+1)) - ERole rides 3b in the bit-exact G3c root tiling (29,603b closes with zero slack, Ch19WrapperEmitter RemoteRole/Role constants) - ECharacterRace MAX 10 => 4b, ECharacterGender MAX 3 => 2b. WHY ch3: the r107p lesson - values inside the ch3 spawn-route block are present BEFORE any bind/consumer runs (the name fix rode the same block; the ch19 duplicate stays harmless). SHIPPED (gate AOC_BCI_IDENTITY DEFAULT OFF): SpawnProfile.BciIdentityOnRoute/BciRace/BciGender; WriteBciNameBlock gains the ascending [SIP9][4b]/[SIP10][2b] entries (nulls = sparse skip = byte-identical r107p); NativeConnectSequencer resolves the row's CustomizationJson through AppearanceStoreMapper (RaceByName/GenderByName - the r122g enum domains) with loud markers; GameServerHost AOC_BCI_IDENTITY + stamp r122h. Tests +7 (PawnV3BciNameChainTests 14/14): exact decode incl. width ceilings (10/3) and 'Z'/'Boonthegreat' chain-SIP crossings, sparse race-only (+12b) / gender-only (+10b), gate-OFF byte-identity with unarmed values, 7-block exact stream consumption. Suite 785/0/5 GameServer.Tests (the Aoc.Server.Tests ClearTextGrpc fail = the live-5001 integration test with no server up - environmental, pre-existing); DocTests 9/9. B8 = the USER differential: --AOC_BCI_IDENTITY 1 (override stays per B6 - the generic base IS what the creator uses): TESTVEKMAGE -> Vek-female body expected; boonthug -> unchanged. PASS -> flip default ON on the user's word.
- **2026-12-10 (r122g-B6, THE ORD-4 READOUT LANDED - creator id is GENERIC, lever live-proven):** the user logged in, browsed 4 characters, CREATED a female Vek mage (store rowid 7 'TESTVEKMAGE', 17750, authentic client payload, 84 morphs) and played. UE4SS Ord4ReaderMod: [ORD4] CREATOR actor=CharacterCreatorPawn_BP_C Guid=0x5429E86273BB0001 TypeId=0x030FB117541C5ABD Name=None - STABLE across all browsing AND the new creation (dedup would print any change) => the creation flow's SharedAppearanceInfo is ONE generic player record (the dbc's typo'd PlayerCharacter_SharedAappearanceInfo family - 'no Vek row' now EXPLAINED: ord-4 is NOT per-race). TypeId 0x030FB117541C5ABD = the SharedAppearanceInfo design type (constant); Name=None (in-memory ids resolve by Guid, the Name member rides empty). LEVER PROVEN: every in-world component field (PlayerPawn 'Character Appearance' x2 + BP_EquipmentPaperdoll) carries EXACTLY our wire constant 0x5429E4D51CE60000 - the field IS what the game renders from. The 0x5429E8-vs-0x5429E4 high-24 split (generic client-side vs server-issued per-pawn ids, cf. D3D50D/D51CE6) is noted; the decisive test is B7: boot --AOC_ORD4_OVERRIDE 0x5429E86273BB0001, play TESTVEKMAGE + boonthug. If TESTVEKMAGE renders Vek-female with her customization (her CC-struct morphs already ride generative) -> flip the default constant to the generic id (keep D51CE60000 for the legacy rows if boonthug regresses). R111KCooldownProbe's TArray-index error in the same log = old diagnostic mod noise, unrelated.
- **2026-12-10 (r122g, THE ORD-4 DIG: wire law, id domain, dead static paths, live readout tool):** run B5 (client-UI-created FemalVekMage) rendered her NAME correctly but the BODY of the first-captured character -> the ord-4 constant (0x5429E4D51CE60000) was the whole explanation. Bit-level fixture scan (LSB-first stream, 8-phase regex on the 0x5429E4 pattern + sip(4)/sip(7) chain framing) found exactly ONE genuine Chain-A morph block: guid 0x5429E4D3D50D0000 (x8 retransmits) - the constant is NOT in the fixture (byte-scan misses: the block is bit-packed at offset 2399). Id domain cracked: 48-bit design ids in the dbc (single hit for D51CE6 as 6-byte LE @11688978), wire = id<<16; the whole 0x5429E4__________0000 family shares this space (abilities/vendors/appearances - shape scans alone mislabel, context decides). IDA (new session on the existing .i64): 'cachedb' string -> sub_104B200; magic 'IDB' immediate -> loader sub_5810C20 + 28B envelope reader sub_58188D0 [u64 id][u64 off][u64 x][u32 size][u32 crc]; header 40B read + 369x32 section table @0x3C; entry0's typeHash = the r121 record TAG (0x198CB7F1DD552CB7). The section->record->name grammar still needs a focused subproject; the runtime readout bypasses it. SHIPPED: AppearanceChainEmitter.Ord4Override + ApplyOrd4Policy (OVERRIDE > table > constant) applied to BOTH store and default models (fresh default instance - the pre-r122g shared singleton could leak a rewrite), AppearanceStoreMapper.RaceGenderOrd4 table (empty, documented keys), GameServerHost AOC_ORD4_OVERRIDE parse + reset-on-build + markers; Ord4PolicyTests 6/6; full suite 778/0/5 (Server.Tests live fail environmental). UE4SS Ord4ReaderMod installed + Debugging/ord4_reader_runbook.md. NOT committed (user's word); flips still pending too.
- **2026-12-10 (r122f, IDENTITY IS CLIENT-LOCAL - run-B4 falsification closes it):** run B4 (patched creation-payload response) STILL rendered Bard -> all three server-side identity carriers eliminated (game wire: r104 M1 law Gender/Race/Class RepSkip; ICS record field-5: B3; ICS payload class text: B4) - identity = the client's OWN creation-flow state (user-confirmed: a client-UI-created Mage rendered correctly; injected characters show no saved customization). SHIPPED r122f: PROFILE-AT-SPAWN (NativeConnectSequencer - with DRIVE ON the wire profile re-resolves per session from the played row's archetype; FORCE knob overrides; startup line = marker/fallback). Suite: GameServer 766/5/0, Services 47, DocTests 9/9, Protocol 154, Store 9, Tether 19 (Server.Tests live fail = environmental). RERUN B5 = CREATE a Mage in the CLIENT'S OWN creation UI + play it (no FORCE knob; marker [Sequencer] PROFILE-AT-SPAWN class=Mage) - assumption-3 + identity verdict together.
- **2026-12-09 (r122b, KNOWN-COUNT law + M4 grammar detection):** `Aoc.GameServer.Tests` **762 passed / 5 skipped / 0 failed** (same counts as r122: the field-by-field ability-block walker now asserts the raw u16 knownCount for EVERY shape - Bard byte-identical, Mage 98; DeltaScalarGroupA/B removed; BunchScanner ServerMove detection rewritten to the packed grammar); DocTests 9/9
- **2026-12-08 (r122, Archetype Profile + keyed-header law, gate-OFF ship):** `Aoc.GameServer.Tests` **762 passed / 5 skipped / 0 failed** (+10 `ArchetypeProfileTests`: Bard-verbatim pins, geometry-law equality 14,038, Mage synthetic + FromCatalog-mage exact-consumption walks, ClassKeyForArchetype, FromCatalog null/pinned cases; the 752 bit-exact predecessors UNMODIFIED except one mechanical .Length->.Count in `AbilityBaseCharSwapTests`); Store 9, Protocol 154, Services 45, DocTests 9/9, Tether 19; exporter determinism pair sha256 8a3af70a...; dev DB 212 keyed guids numeric-verified
- **2026-12-08 (r121b, one-shot import command - user decision: importing must not be part of running the server):** `Aoc.GameServer.Tests` **752 passed / 5 skipped / 0 failed** (+2 import-command-surface tests: token first-position/case-insensitivity, positional-path precedence) + `Aoc.DocTests` **9/9** + Protocol 154 / Store 9 / Tether 19. Command smoke PASSED offline: built exe `import-abilities` -> 1032 rows / exit 0 / NO port bound; `import-abilities ./nope.json` -> NOT FOUND / exit 1. The boot NEVER imports now (store read + EMPTY hint; explicit store.Initialize() moved to boot - the import did it implicitly). Suite-at-r121-ship was 750/5/0 (the bullet below).
- **2026-12-08 (r121, Generic Ability Catalog M1-M4 gate-OFF ship):** `Aoc.GameServer.Tests` **750 passed / 5 skipped / 0 failed** (+14 `AbilityCatalogTests`: snapshot indexing, import mapping + DetailJson verbatim + guid-conflict downgrade + missing-artifact tolerance, the precedence matrix knob/catalog/default, trigger-set extension, catalog-first naming) + `Aoc.DocTests` **9/9** + Protocol 154 / Store **9 (+3: Abilities round-trip, update-in-place, DesignGuid unique-when-present)** / Tether 19. Server 3/4 = the known live-only XClient_GetWorlds_works_over_clear_text_HTTP2 (never chase). NOTE: the first full run under concurrent foreground test-build contention logged 1 failure (748/754); the idle re-runs came back 0 failed - final count after the last test addition (the real-artifact end-to-end pin) **750 passed / 5 skipped / 755 total / 0 failed**. The flaking test name was filtered from that run's captured output - re-attribute on recurrence.
- **2026-12-08 (r120, G2-4 CLOSED - AOC_CH77_GENERATIVE default ON):** `Aoc.GameServer.Tests` **736 passed / 5 skipped / 0 failed** (0 new; the flip re-pins in place: `EffectiveSettingsLine` GENERATIVE=True default + the r119 one-clock/settime/push pins unchanged) + `Aoc.DocTests` **9/9** + Protocol 154 / Services 45 / Store 6 / Tether 19. Server 3/4 = the known live-only `XClient_GetWorlds_works_over_clear_text_HTTP2`.
- **2026-12-07 (r119, ONE-CLOCK LAW - the genuine clock excavated):** `Aoc.GameServer.Tests` **736 passed / 5 skipped / 0 failed** (+4 pins: `SharedWorldClockTests` x4 - the 8-pair genuine table fits period 120.0 s / sync-rate 1.0 / game = 9x + 39,389,244.94 / clock-vs-cooldown-rung consistency; defaults rewired: SetTime content + push-default 120 + CLOCK=world) + `Aoc.DocTests` **9/9** + Protocol 154 / Services 45 / Store 6 / Tether 19; Server 3/4 = known live-only XClient_GetWorlds (do not chase)
- **2026-12-07 (r118, periodic ClientSetTime knob):** `Aoc.GameServer.Tests` **732 passed / 5 skipped / 0 failed** (+1 pin: `SetTimePushSeconds_Defaults_0_And_The_Knob_Enables_r118`) + `Aoc.DocTests` **9/9** + Protocol 154 / Services 45 / Store 6 / Tether 19; Server 3/4 = known live-only XClient_GetWorlds (do not chase)
- **2026-12-07 (r117, bootwall anchor at the h260 send):** `Aoc.GameServer.Tests` **731 passed / 5 skipped / 0 failed** (0 new; r116 pin made anchor-aware) + `Aoc.DocTests` **9/9** + Protocol 154 / Services 45 / Store 6 / Tether 19; Server 3/4 = known live-only XClient_GetWorlds (do not chase)
- **2026-12-06 (r116, bootwall clock - the FOUND domain):** `Aoc.GameServer.Tests` **731 passed / 5 skipped / 0 failed** (+1 pin: `Bootwall_Clock_Is_BootWall_Plus_The_Pushed_SetTime_Sync_r116`) + `Aoc.DocTests` **9/9** (first r116 run tripped 8/9 on my own hygiene note quoting the (end-C)/60 token back - un-backticked, re-verified) + Protocol 154 / Services 45 / Store 6 / Tether 19; Server 3/4 = known live-only XClient_GetWorlds (do not chase)
- **2026-12-06 (r115, probe-ladder clock mode):** `Aoc.GameServer.Tests` **730 passed / 5 skipped / 0 failed** (+1 ladder pin: `Ladder_Mode_Emits_Backdated_Paint_Probes_And_Clamps_r115`) + `Aoc.DocTests` **9/9** + Protocol 154 / Services 45 / Store 6 / Tether 19; Server 3/4 = known live-only XClient_GetWorlds (do not chase). NOTE: the first r115 DocTests run failed 8/9 on backticked (end-C)/60-style tokens reading as dangling paths - un-backticked, 9/9 re-verified
- **2026-12-06 (r114e, boot-seconds default + window-entry margin):** `Aoc.GameServer.Tests` **729 passed / 5 skipped / 0 failed** (0 new tests; clock pins re-pinned in place) + `Aoc.DocTests` **9/9** + Protocol 154 / Services 45 / Store 6 / Tether 19; Server 3/4 = the known live-only XClient_GetWorlds failure (do not chase)
- **2026-12-06 (r114d, sync-clock domain default + compact stamp):** `Aoc.GameServer.Tests` **729 passed / 5 skipped / 0 failed** (0 new tests; two clock tests re-pinned in place) + `Aoc.DocTests` **9/9** + Protocol 154 / Services 45 / Store 6 / Tether 19; Server 3/4 = the known live-only XClient_GetWorlds failure (do not chase)
- **2026-12-06 (r114/r114b/r114c, key CLOSED live = design AbilityId + EPOCH_OFFSET calibration + CLI-arg unification incl. NAME=value + TRUTH LINES):** `Aoc.GameServer.Tests` **729 passed / 5 skipped / 0 failed** (baseline 726 + `EpochOffsetSeconds_Defaults_0_Shifts_The_Sync_Clock_Bracket_Ignores_r114` + `GameServerHostArgTests.FindArgValue_Pair_Form_Single_Token_Form_And_Edge_Cases_r114b` + `GameServerHostArgTests.EffectiveSettingsLine_Reflects_The_Resolved_Knobs_r114c`; the r112 `CooldownSeconds...` test renamed `CooldownSeconds_Defaults_To_8_And_The_Knob_Overrides_r112_r114`) + `Aoc.DocTests` **9/9**.
- **2026-12-04 (r113, priority invert - the AbilityId key NOW tested + the session-variability law):** `Aoc.GameServer.Tests` **726 passed / 5 skipped / 0 failed** (baseline 724 + 2 new: `RealBarCast_Carries_Both_Ids_And_Runtime_Guid_Is_SessionVariable_r113` pins the runtime guid 0x3EF01A9DF10F73BC @byte12 + design AbilityId 0x5429E58601CD0000 @byte21 in the SAME verbatim cast bunch + inst 5/7/11 + the per-session low-dword difference vs the earlier session's 0x3EF01A9C230AB47C; `CooldownKeyPrefersGuid_Default_False_And_Guid_Forces_The_Fallback_r113` pins the AOC_CH77_COOLDOWN_KEY=guid override) + `Aoc.DocTests` **9/9**. The r112 test `DesignAbilityId_..._Disjoint_From_GuidFamily_r112` was renamed (coexistence falsified the disjointness claim; the old capture's absence-pin stays).
- **2026-12-04 (r112, THE SERVER-WAS-NEVER-SILENT correction + design-AbilityId detector + cooldown-key fix):** `Aoc.GameServer.Tests` **724 passed / 5 skipped / 0 failed** (baseline 722 + 2 new `GameplayCooldownReplyEmitterTests`: `DesignAbilityId_Trigger_Form_Detected_At_Variable_Offset_Disjoint_From_GuidFamily_r112` pins Quick Wit's AbilityId 0x5429E58601CD0000 detected at byte 21 of the real pasted 613-bit cast bunch + the BC730FF1 family absent + form disjointness; `CooldownSecondsFromEnv_Defaults_To_8_And_Env_Overrides_r112`) + `Aoc.DocTests` **9/9** + Protocol 154 / Services 45 / Store 6 / Tether 19. `Aoc.Server.Tests` **3/4** - the sole failure remains the known live-only `ClearTextGrpcTests.XClient_GetWorlds_works_over_clear_text_HTTP2` (needs a running plaintext-h2c listener; unrelated to r112, which touched only Aoc.GameServer).
- **2026-11-27 (r107p, nametag FIXED + the r107 program CLOSED):** `Aoc.GameServer.Tests` **668 passed / 5 skipped / 0 failed** (new PawnV3BciNameChainTests: chain decode + name read-back x4 name lengths, gate-OFF byte-parity at 1533, gate-ON grows only the BCI block, fragment cap; PawnSpawnEmitterTests layout pins updated to the 1694-bit stream, block starts {680,699,838,977,1277,1416,1555}); DocTests 9/9 (the r107n/o runbooks indexed + 3 dangling backticked tokens fixed); Protocol 154, Tether 19, Services, Store green; Server 3/4 (the known live-only ClearTextGrpc). THE ARC THIS ROUND: r107n/r107o x64dbg traces (client-side, log-only pins) root-caused the tag as a stale paint (above row), and r107p shipped the fix default-ON with a LIVE PASS the same day (tag 'boonthug', baseline error profile). x64dbg TOOLCHAIN LAWS LEARNED: the `{w:}` string operator is DEAD in this build (proves '[Formatting Error]' even on valid data - read FStrings as `{p:[x]}` Data ptr + `{d:[x+8]}` Num/Max qword, e.g. 34359738375 = Num7/Max8); tail-jmp'd functions' `[rsp]` ret logs show the OUTER frame, not a call site. Stamp r107p.
- **2026-11-21 (r106, G5 CLOSED - rollback machinery deleted):** `Aoc.GameServer.Tests` **650 passed /
  5 skipped / 0 failed (655 total)** + `Aoc.DocTests` **9/9** + Protocol 154 / Services 37 / Store 6 /
  Tether 19. Delta vs r105b's 670: ~25 replay-parity/gate-corner tests DELETED together with the
  mechanisms they guarded; 12 retargeted to the generative law form (window laws, determinism,
  per-block writer bit-exactness through the live path, the M1 ReadStructValue round-trip).
  `ConversionLedgerTests` + `CaptureCertificationTests` now enforce the CLOSED set (both ledger lists
  empty, ratchet 0/0, production capture arrays empty, no decoder blobs). Server 3/4 - the sole
  failure remains the live-only `ClearTextGrpcTests` (needs a plaintext-h2c listener on :5001).
- **2026-11-20 (r104d, the morph flip):** `Aoc.GameServer.Tests` **658 passed / 5 skipped / 0 failed (663 total)** + `Aoc.DocTests` **9/9** + Protocol 154 / Services 37 / Store 6 / Tether 19. r104c added the three store-form tests (helmet/cape never emitted, the FName pairing, the store-model round-trip); post-flip the appearance/ledger/morph cluster is 57/57 (the json-less default path stays bit-identical by the rung-2 reconstruction gate).

- **2026-11-20 (r104, the rung-3 generative morph struct):** `Aoc.GameServer.Tests` **655 passed / 5 skipped / 0 failed (660 total)** + `Aoc.Protocol.Tests` **154/154** + `Aoc.Services.Tests` 37 + `Aoc.Store.Tests` 6 + `Aoc.Tether.Tests` 19 + `Aoc.DocTests` **9/9**. Adds `MorphStructLawTests` 4/4 (the M1 window re-encode BIT-IDENTICAL + memory-dump value oracle + the generative Build == the genuine 26,950b payload bit-exact + the sparse store shape); baseline was 651/5/0 at r103 (camera law-form identity tests). `ConversionLedgerTests` green (ratchet 536,727, no probe changes); emitted-captured ~29,350 = the ch19 morph region ALONE, rung-2 on the default path until the r104 live A/B flips the store path.
- **2026-11-15 (r97, the window-closing batch):** `Aoc.GameServer.Tests` **632 passed / 5 skipped / 0 failed (637 total)** + `Aoc.Protocol.Tests` **154/154** + `Aoc.DocTests` **9/9**. Adds `OwnerAppearanceSwapTests` 6/6 + `AbilityBaseCharSwapTests` 6/6 (incl. THE ELEVEN-SWAP whole-window identity + per-field flush EXACT decodes). `ConversionLedgerTests` 7/7 after the named-constants fix (the ratchet heuristic counts two-hex literals file-wide - keep them named in ComponentChainEmitter). Ledger ratchet steady (536,745 probe-byte basis); emitted-captured debt ~287,014 -> ~268,552 pending the four r97 flips.
- **2026-11-08 (r66, G4 step 1):** `Aoc.GameServer.Tests` **511 passed / 5 skipped / 0 failed (516 total)** - adds `PlayerConfigWindowWalkTests` 3/3 (the ch3 config window A+B block-level walk oracle) + `TmpWindowBGeometry` (the window-B topology: 3 blocks, the XPTracker/ULevelingComponent map host) + `MapEntryWriterTests.TrailingKeyOnly_TheRegionEndLaw` (the boundary fix, entry 16 key-only, chain 2,448b flush at 11199); `Aoc.DocTests` 9/9; ledger debt steady at 536,745.
- **2026-11-08 (r65, G2 step 2a):** `Aoc.GameServer.Tests` **506 passed / 5 skipped / 0 failed (511 total)** — adds the scratch diagnostic `TmpCh77CloserDecode` (the ch77 window topology + the verified 602/958 tail-block anchors); `ConversionLedgerTests` 7/7 re-confirmed (no emitter change, debt steady at 536,745). `Aoc.DocTests` 9/9.
- **2026-11-08 (r64, G2 steps 1+2):** `Aoc.GameServer.Tests` **505 passed / 5 skipped / 0 failed
  (510 total)** — new green: `MapEntryWriterTests` 6/6 (the design-map entry grammar: fixture
  walk-back + our-writer rebuild bit-exact over the whole 2,480-bit chain + prefix-constant
  asserts vs the captured followers + round-trip + guards) + `LevelingDesignMapsTests` 3/3
  (the semantic progression state model projects to the captured chain bit-exactly) +
  `ConversionLedgerTests` 7/7 re-confirmed (no new capture arrays, debt steady at 536,745).
  `Aoc.DocTests` 9/9.
- **2026-11-08 (r63, the governance-ratchet round):** `Aoc.GameServer.Tests` **496 passed / 5 skipped /
  0 failed (501 total)** — the 2 deletions are `StatArrayWriteTests` (route removed at G1a); new green:
  `ConversionLedgerTests` 7/7 (the ratchet: completeness / no-growth / tag-coverage / region-consistency)
  and the converted `LoginResponse_SetTime_IsGenerative_CarriesSessionClockDoubles` (structural oracle,
  replaces the capture-parity assertion). `Aoc.Protocol.Tests` 154/154. `Aoc.DocTests` 9/9 (incl. the new
  plan doc's INDEX listing). The 5 skips remain the retired PcSpawnGroundTruth topology asserts + the
  trace-file-gated probe diagnostics.

- **2026-09-06 (v3 trace pipeline):** full-sln — DocTests 9/9, Protocol 150/150, Tether 19/19,
  Services 35/35, Store 7/7, **`Aoc.GameServer.Tests` 306 passed / 4 skipped / 0 failed
  (310 total)** — two consecutive full runs green; Server 3/4 (sole failure is the known
  live-only `ClearTextGrpcTests`, needs live :5001, CI-excluded). Both 2026-09-01 documented
  failures are now FIXED: `PcRpcProbeTests.ParameterlessRpcBunch_UniqueCleanParse(handle: 1205)`
  (was: needs `AOC_CIC_MAXHANDLE=2048` env the probe never read → explicit `maxHandle`
  parameter) and `GameServerHostTests.HostServesSpawnBunchesAfterHandshake` (16 s timer test,
  flaked under xunit parallelism → assembly serialized + deadline drain). The 3
  `FramingTraceAlignmentTests` env failures from 2026-09-01 pass again (the v2 trace file
  returned to `ClientLogs/` on 2026-09-05). The 4 skips are the retired 608 B / 4126 / 4372
  topology assertions in `PcSpawnGroundTruthTest`.
- **2026-08-25 (night, post possession-hunt):** `Aoc.GameServer.Tests` **215 passed /
  3 failed / 4 skipped (222 total)** — the 3 failures are ALL pre-existing
  `FramingTraceAlignmentTests.*` (missing trace file). New tests:
  `PcRpcProbeTests` 3/3 (round-trip + unique-clean-parse),
  `PcV3BlockGeneratorTests.GeneratePc_RootBlock_IsGenuineFifteenBitShape`,
  `CaptureAckScan`, `ReplayPcRpcScan`, `ReplayPcPawnBitScan`, `ReplayPcPawnHandleFinder`.
  `Aoc.DocTests` **9/9**.
- **2026-08-24 (evening, post 40-bit-tail fix):** `Aoc.GameServer.Tests` **203 passed /
  3 failed / 4 skipped (210 total)** — the 3 failures are ALL
  `FramingTraceAlignmentTests.*` hard-requiring `ClientLogs/x64dbg_TraceExecLogger.txt`,
  which is no longer on disk (environment loss; the file was absent before the tail-fix
  commit). Includes the new `GenuinePostTransformProbe` (2 tests: post-transform window
  decode + all-opens tail sweep).
- **2026-08-24:** `Aoc.GameServer.Tests` **204 passed / 4 skipped / 0 failed (208 total)**;
  `Aoc.DocTests` **9/9**. Supersedes the 2026-08-19 totals below for GameServer
  (237/5/242 and the later "246/5/251" bullet were both stale — suites changed since).
- Full-sln run 2026-08-19 (other projects, not re-run since): Store 7/7, Protocol
  141/141, Tether 19/19, Services 35/35, Server 3/4. The only known failure is
  pre-existing and infra-only — `ClearTextGrpcTests` (needs live :5001, CI-excluded).
- The GameServer skips are the retired 608 B / 4126 / 4372 topology assertions in
  `PcSpawnGroundTruthTest` — superseded by the synthetic emitter;
  `PcV3BlockGeneratorTests.GeneratePc_*` is the current oracle.
- Deleted with the P2 pawn rework (2026-08-18): `PawnSpawnBitDiffTests`,
  `PawnSpawnFullBunchTests`, `PawnVariant646Tests` (capture-comparison gates,
  incompatible with the no-captured-bytes rule). Historical bullets about them
  below describe retired oracles.

- `FramingPhantomTests` (2026-08-16): 3/3 pass — the `BunchFramingWalker` off-by-one framing
  fix (shift-candidate {0, ±1, ±2} window search); closes the gate=1 RepLayout-export
  misdiagnosis. FullReplay re-measure on the fixed walker: 37,942 malformed / 373 channels
  (buggy walker: 28,614 / 208). See Resolved entry 2026-08-16.
- ~~`PawnSpawnBitDiffTests` (2026-08-15): 3/3~~ — **file deleted 2026-08-18 (P2)**; was the
  capture-parity pawn oracle (619 B = 619 B on ch78/94/111), retired with the no-captured-bytes rule.
- `PawnSpawnTopologyTests` (2026-08-15): anchors/deltas/stably-tail closures — file still present;
  capture-derived assertions retained as diagnostics only.
- M5 Prereq A content-block walk fix RETAINED (`V3PostV3Validator` break on
  `ActorRoot*`, §3.1 `ReplicationGrammar.md`); the circular 608 B BitDiff gate
  (`PcSpawnFullBunchTests`) is deleted; `PcV3BlockGeneratorTests.GeneratePc_*` is the current oracle.
- **RESOLVED 2026-08-17 (Prereq B — character-selection linkage):** the 1 remaining `Services` failure `XClientStoreTests.Play_Writes_Selection_And_Character_To_Store` is now GREEN (Services 35/35). Root cause was read-side: `CharacterStore.GetSelectionByToken` compared the raw `PlayReply.game_connection_token` literally, but `AddSelection` persists the `GuidToHex`-swapped form (matching the live handshake's `session.Token`). Fix: `GetSelectionByToken` now matches the supplied token OR its `NormalizeToken` swapped form, so both the direct PlayReply-token lookup and the live swapped handshake lookup hit. The silent-fallback warning and two-character token-hit tests were already present (`NativeConnectSequencer.ResolveCharacterName` + `SpawnNameResolutionTests`). See Resolved entry 2026-08-17.
- The 1 `Server` failure is `ClearTextGrpcTests` (needs a live :5001 server; CI-excluded).
- `PostV3ObjectRefTests` (2026-08-15): 2/2 pass — round-trip only; the former
  "byte-exact vs ch78 `PlayerState` ref" interpretation is superseded (misparse — see
  ReplicationGrammar Superseded).
- `AckBitDiffTests` (2026-08-16): 1/1 pass — M4 SULV ACK first-principles BitDiff oracle
  (`Sulv_AckBitDiff_Passed`); proves the emitted SULV ACK bytes match the C++ RE reference
  (`wire/Ack_Wire_Format.md`). The GoodMove BitDiff case was RETIRED r122b-M4b: the fixture
  replay_data.bin carries 4,189 REAL move acks, so `ClientAckGoodMoveTests
  .Reencodes_Genuine_Fixture_Sample_BitIdentically` is the stronger oracle.
- `CsGameplayBitDiffTests` (2026-08-17): **26/26 pass** — C→S gameplay grammar oracle. 11
  `Sulv_FullDatagram_BitDiff_Passed` (full-datagram `BitDiff startBit:0`, `Passed=true` /
  `FirstDiffBit=−1` on all 11 captured SULV fixtures: 6×964B + 5×130B) + 11
  `Sulv_ReaderRoundTrip_MatchesFixture` (reader vs the same fixtures: 9-bit `0x3` termination,
  per-cell flag@46 + 88-char path) + 4 `ServerMove_SelfConsistency_TimestampRoundTrip`
  (self-consistency only — the ServerMove wire layout is heuristic-derived and its `BitDiff`
  oracle is deferred pending a movement capture). Owner doc: `wire/CS_Gameplay_Wire_Format.md`.

## Env-var gates (single owner)

| Var | Default | Effect |
|-----|---------|--------|
| `AOC_SPAWN_MINIMAL` | unset | unset/default = the 4 proven bunches {PC, Pawn, PlayerState, Possession} (the live-accepted set); `=1` ADDS NameUpdate (the full 5-bunch sequence) ? doc/code inversion fixed 2026-09-28 |
| `AOC_SPAWN_NPC` | unset | 6a proof-of-loop: spawn ONE NPC at the fixture ground-truth location |
| `AOC_SEND_WORLD_STREAMING` | **on** (2026-10-01, S2) | after the spawn burst, open the world-streaming channel ch14 with the capture's pkt#62 open bunch (partial-initial actor-open, pme=1, EName[102]) carrying the 7-entry export section (Goblin CDO pair, map chain, `_Generated_` sub-level chain, 4 AoC components of actor 0x92610) - BitDiff byte-exact vs capture (`WorldStreamingEmitterTests`). THE streaming gate; `=0` disables |
| `AOC_SEND_ACK_GOODMOVE` | off | reply to client ServerMove acks (M4). REBUILT r122b-M4b to the GENUINE fixture law (ch19 unreliable, [0][1][SIP58][handle35][SIP42][const 0x285 10b][f32 echo of the client move ts]; ClientAckGoodMoveBuilder.WritePayload + bit-exact fixture pins) with fixture policy (one ack per 228 ms, latest ts, post-bootstrap). r122 [ACK] marker prints the echoed float. The old 0x0aa846e9 raw form is DEAD (run A live-rejection, 2026-12-09). RERUN C LIVE PASSED 2026-12-09 (echoed ts=0.473 s, ~30 s walk, client stays in-world); flipping default ON awaits the user's word | |
| `AOC_SEND_SULV_ACK` | **off** (flipped 2026-09-30) | ack level-visibility (SULV) changes (M4). The C++-RE-derived bunch is NOT parseable by the live client on the PC's ch3 actor channel (first live delivery = instant disconnect); the July capture then showed the real server barely uses ch3-reliable during streaming. Set `=1` to experiment. BitDiff-verified 2026-08-16 (`AckBitDiffTests.Sulv_AckBitDiff_Passed`) |
| `AOC_ARCHETYPE_DRIVE` | **off** (r122) | select a catalog-derived ArchetypeProfile instead of the pinned Bard (KnownAbilities walk + guessed bar); OFF = byte-identical Bard baseline; unresolvable classKey keeps Bard + loud line (r122b known-count fix, r122c fragment-role fix, r122f profile-at-spawn; the r122g-r122l identity/body dig closed via `AOC_ORD4_OVERRIDE` + client-local identity - see STATUS r122g-l + `archive/PLAN - Archetype-Driven Emission.md`) |
| `AOC_ORD4_OVERRIDE` | unset (r122g) | hex u64; forces every morph block's ord-4 SharedAppearanceInfoId (base-body selector). Precedence OVERRIDE > RaceGenderOrd4 table > captured constant 0x5429E4D51CE60000 (unset = byte-identical r122f). [Sequencer] ORD4 line names the source. r131 census CLOSED the data lever (row0 = KaeM genuine KAELAR row, row2 = degenerate; RaceGenderOrd4 stays EMPTY - do NOT fill it). See `Debugging/ord4_reader_runbook.md` |
| `AOC_FORCE_CLASSKEY` | unset (r122) | test override for the profile classKey (Bard/Cleric/Fighter/Mage/Ranger/Rogue/Summoner/Tank); without it the XClient wire archetype id (17747 + enum) selects. r122d/e: with DRIVE ON it ALSO drives the GetCharacters RECORD responses - field-5 archetype AND the creation-payload embedded "class" text (r122e: the client's true identity carrier; response-only, store records untouched) |
| `AOC_CH77_COOLDOWN_FROM_CATALOG` | **off** (r121) | Generic Ability Catalog cooldown seam: per-cast sweep duration + extended bar-trigger set come from the catalog (precedence EXPLICIT `AOC_CH77_COOLDOWN_SECONDS` > catalog > 8 s default). The exported catalog ships cooldown bases NULL (r121 D2 + r122 attribution resolved: no per-ability seconds are claimed; 8 s = character GlobalCoolDown), so gate ON resolves to knob/default; off = byte-identical baseline |
| `AOC_DUMP_CS` | off | dump first 30 post-handshake C→S packets to `Debugging/output/cs_capture_<ts>.log` |
| `AOC_SPAWN_V3_DUMP` / `AOC_SPAWN_V3_JSON` / `AOC_SPAWN_V3_DUMP_FILE` | off | V3 per-block dump pipeline (CSV/JSON) |
| `AOC_SPAWN_V3_VERBATIM` | **removed** | *Retired 2026-08-18* — the PC spawn no longer splices captured V3 bytes; `PcV3BlockGenerator.Build` is fully synthetic. The `SPAWN_REPLAY` command-line arg and `verbatimCapturePath` path are also removed. |
| `AOC_SPAWN_V3_DIFF_REPLAY` | off | offline re-gen of V3 dump from replay without a running server |
| `AOC_SPAWN_V3_REPLAY_FILE` / `AOC_SPAWN_V3_SPAWN_FILE` | default | fixture paths for the V3 dump pipeline |
| `AOC_SPAWN_REPLAY_MAX_PACKETS` | unset | cap packets in replay mode |
| `AOC_SPAWN_BUNCH_KINDS` / `AOC_SPAWN_BUNCH_KINDS_CPP_DECODED` | off | test-only bunch-kind histogram gates |
| `AOC_RPC_HUNT` | off | `=1`: dump every post-bootstrap C→S bunch (reliable + unreliable ch3) to `Debugging/output/live_rpc_hunt_<ts>.log` |
| `AOC_CIC_SWEEP` | off | `=start:count`: sweep parameterless ClientInitializeCharacter probes across handle range; auto-resume cursor survives reconnects |
| `AOC_CIC_HANDLE` | off | `=n`: single-shot probe at handle n (mutually exclusive with sweep; sweep takes priority) |
| `AOC_CIC_MAXHANDLE` | 512 | SerializeInt max for the handle field (raise to 1024/2048 for large candidates) |
| `AOC_CIC_ENVELOPE` | dsp | `dsp`=dispatcher native `[del0][SIP(h)][SIP(0)]`; `si`=fixed-width; `sip`=legacy no-del-bit (crashes, A/B only) |
| `AOC_CIC_WRAP` | root | `root`=wrap body as channel-actor block (safe); `raw`=bare body (INVALID — block walker reinterprets bits) |
| `AOC_CIC_PACE_MS` | 400 | minimum ms between sweep probes |
| `AOC_SEND_PC_INIT_CHAIN` | **on** | the PC ch3 open-window init-chain follow-up bunches (rounds 32+36+42) |
| `AOC_SEND_PC_ROOT_STATE` | **on** | the ch3 open's actor-root block carries the synthetic 345-bit root state (Phase A) |
| `AOC_SEND_PC_LOGIN_RESPONSES` | **on** | the Phase-D login-response cluster: voice pair (h70/h27) + SetTime + Restart/Camera - ALL generative since G5 (the h69 blob DELETED at r106; camera FName law-form r103) |
| `AOC_SEND_GAMESTATE_CHAIN` | **on** | the ch6 GameState join window (the r23 begin-play fix) - generative engine-head walk chain since r99b (the captured window deleted at G5) |
| `AOC_SEND_PC_POSTINIT` | **on** | the ch3 post-init stream = generative storage trio + the r102 actionbar law-form trailer (the 168,668b replay + the registry continuation deleted at G5) |
| `AOC_SEND_PAWN_POSTINIT` | **on** | the ch19 984-986 pawn post-init deltas (round 29/33) the r101 SPARSE-OMIT law: ZERO bunches by default (985 was a byte-exact dup of the generative 971 push; the replay deleted at G5) |
| `AOC_SEND_PLAYER_CONFIG` | **on** | the two ch3 config windows (round 34) the two ch3 config windows, fully generative since r72b (the 50,113b replay deleted at G5) |
| `AOC_SEND_APPEARANCE_CHAIN` | **on** | the ch19 appearance chain (region 955 + tail 959-983) - generative end-to-end since r105b (region wrapper + component window + sparse-omit tail); all replays deleted at G5 |
| `AOC_SEND_ARCHETYPE_WARMUP` | **on** | the r46 exports-only ch3 warm-up bunch (the WARM-UP LAW: first eager static-asset reference rides a recoverable plain reliable) |
| `AOC_CH77_FULL_CLOSER` | off | =1 restores the verbatim 6,905-bit ch77 closer (r62 diagnostics; direct env read). OUT OF PRODUCTION since G5 - the replay lives only in the test oracle |
| `AOC_APPEARANCE_FROM_STORE` | **ON (r104d)** | FLIPPED DEFAULT ON (r104c live-proven): the selected character's store CustomizationJson drives the morph synthesis through the mapper (GenerativeStruct, FName number mapping, helmet/cape + presetGuid-0 skipped); rows without json fall back to the SPARSE generative default model (the rung-2 slice retired at G5) |
| `AOC_BCI_NAME` | **ON (r107p)** | the ch3 spawn-route BaseCharacterInfo block carries the CharacterName visit-8 walk chain (the stale-paint fix, live-proven 2026-11-27); `=0` restores the byte-identical SIP(0) empty-interior stream |
| `AOC_BCI_IDENTITY` | **off** (r122h) | extends the r107p ch3 BaseCharacterInfo chain with **Race (4b, handle 10) + Gender (2b, handle 11)** - UCharacterInfo's Net+RepNotify identity props (THE race carrier, r122h; ordinals derived r122j; B10 split r122k proved the 4b/2b consume zero-error). Handles re-targetable via AOC_BCI_RACE_ORD / AOC_BCI_GENDER_ORD; values from the store row's CustomizationJson; unresolved row = name-only; off = byte-identical r107p. Needs AOC_BCI_NAME (default ON) |
| `AOC_BCI_IDENTITY_WORLD` | **off** (r123) | W5 world carrier (requires AOC_BCI_IDENTITY armed + resolved values): the SAME `[SIP raceOrdinal + 4b][SIP genderOrdinal + 2b]` entries ALSO ride the pawn's bound ch19 region-955 BCI block (Ch19WrapperEmitter block 1 between name and breathing - the appearance-component construction-time seed reads them). Gate OFF = bit-identical (W1 capture-form probe test green); gate ON pinned by `WorldBciIdentityTests` x5 (chain walk + exact delta + untouched suffix + knob A/B + 10-block walk). W6 discriminator = a post-world-entry `found for MeshSet: VekF` log line (live owed, user) |
| `AOC_BCI_RACE_ORD` / `AOC_BCI_GENDER_ORD` | **10 / 11 (r122j)** | the two BaseCharacterInfo walk handles the identity entries ride (ascending, both > 8). DERIVED THREE WAYS: v81b Name=8 + B8 client-named handle 9 = CreatureOwnerName + ObjectDump zero-gap table 130->140->150->151. Knobs stay for future A/Bs; Identity_Ordinal_Knobs proves a retype changes only the two SIP fields |
| `AOC_FNAME_DICTIONARY` | auto | path to fname_dictionary.json (FName index<->name; exe dir -> docs/reference fallbacks) |
| ~~`AOC_SEND_STAT_ARRAY` / `AOC_STAT_HANDLE`~~ | — | **REMOVED r63 G1a** (the r36b-dead route; stats land via ch77) |
| ~~`AOC_SEND_APPEARANCE_GENUINE`~~ | — | **REMOVED r63 G1a** (v31/v32 trace probe route; AppearanceGenuinePayloadProbe deleted) |

**r129 (2026-12-14):** `AOC_REALM_ENVIRONMENT` and `AOC_WORLD_ID_PROD_SHAPE` were DELETED - the realm name itself is the setting (`RealmWorldId.Default` carries the case-sensitive `release` token; no env gates remain).

**G5 (r106, 2026-11-21): the entire conversion-era generative-gate family is REMOVED** (25
`CommandLineArgs` members - the `AOC_CH19_*_GENERATIVE` window swaps, `AOC_STORAGE_(CH19_)GENERATIVE`,
`AOC_WINDOW_B_GENERATIVE`, `AOC_PC_ROOTS_GENERATIVE`, `AOC_GAMESTATE_GENERATIVE`,
`AOC_PAWN_DELTAS_GENERATIVE`, `AOC_CH3_REGISTRY_GENERATIVE`, `AOC_CH19_WRAPPER_GENERATIVE`,
`AOC_SYNTH_MORPH`, `AOC_PATCH_CHAR_NAME`, `AOC_BIND_RESOURCE_STORAGE`, `AOC_RESOURCE_CLASS_GUID`,
`AOC_DROP_CH19_COMPONENTS`, `AOC_SEND_H69_STATUS`, `AOC_SEND_ABILITY_REPLY`): those paths are
unconditional-generative and the captured bytes they could roll back to now live only in
`src/Aoc.GameServer.Tests/Oracle/`. Everything listed above is a route kill-switch or a diagnostic.

`AOC_SPAWN_SOURCE` is **retired** (2026-08-09): the generated path is the only spawn source;
captured-replay paths exist for diagnostics only.

## Verified-correct — do NOT touch

- Export section + `SerializeNewActor` + bunch bit-length framing (`payloadBits` /
  `bunchDataBits`). PME=1 on PC bunch.
- Wire-fidelity rules 1–13 in `AGENTS.md` / `src/Aoc.GameServer/DOX_AGENTS.md`
  (sentinel bit, jitter 1023, 48-bit custom field, bControl rules, fixture deployment…).

- **2026-09-01: Layer 1 read-only full-replay decoder shipped (Approach C, locked plan).**
  No emitters touched — pure read-only decode over the captured `replay_data.bin` fixture
  (29010 packets, 373 channels). The post-V3 property stream is now decoded for every bunch on
  every routed channel via `Aoc.GameServer.Replay.ActorPropertyReader.Decode(channel, bunchIdx,
  pktSeq, payload, schema)`. IDA-confirmed wire form (`sub_3F2DC60` + `sub_14F5CB0`): every
  property = `SerializeIntFull(handle, maxHandle)` + `WriteSip(payloadBits)` + carved
  sub-reader of `payloadBits` bits, terminated by `handle == maxHandle`. Per-type readers mirror
  `ActorBuilder.EmitProperty` exactly (Bool/Int*/UInt*/Float/Double/FString/FName/FVector/
  FRotator/FQuat/NetGUID/FGuid/ByteArray/CustomDelta/ObjectRef). `PropertyValueDecoder
  .DecodeRepLayout` rewritten to use the same `[SIP(payloadBits)] + carved sub-reader` shape
  for the actor-root block payload decode path (was previously no-SIP — the IDA ground truth is
  SIP-prefixed). `FullReplayReader.Run` post-pass captures every actor-channel bunch payload and
  runs `ActorPropertyReader` against it; `ReplayJsonEmitter` gains a `decoded_bunches` field per
  channel in `Debugging/output/replay_full_decoded.json`. **`SchemaRegistry.GetByClassPath`
  added** — keyword table moves from `FullReplayReader.ClassSchemaFactories` to the registry;
  inline list retained as a fallback for paths the registry doesn't yet cover.
  **Verified 2026-09-01:** 373 channels / 195 routed; ch3 = `AAoCPlayerController` with 100
  decoded properties across bunches (e.g. `bReplicates`, `Instigator`, `ReplicatedMovement`,
  `SummonCooldownTimer`, `CurrentSurveyingSearchResults` — all real PC properties from
  `PcSchema`); NPC family (Goblin/Node/Skeleton/Guard/Armor) decodes 20–190 properties per
  channel via `NpcSchema`. **Tests:** 270 total / 261 passed / 5 pre-existing env failures
  (`FramingTraceAlignmentTests` ×3 need `ClientLogs/x64dbg_TraceExecLogger.txt` not present;
  `PcRpcProbeTests.ParameterlessRpcBunch_UniqueCleanParse(handle: 1205)` needs
  `AOC_CIC_MAXHANDLE=2048` env; `GameServerHostTests.HostServesSpawnBunchesAfterHandshake` is
  slow at 16s — passes alone). New green: `ActorPropertyReaderTests` 9/9 (Int32/FString/FVector/
  FRotator/Bool round-trip + terminator + out-of-range stop); `FullReplayDecodeTests` 2/2
  (full-replay + ch3-specific). **Routing gaps** (pre-existing, NOT a Layer 1 regression):
  ch4/ch5 (player pawn + PS) and ch129 don't route because their export sections carry
  component paths, not the class CDO path — `ClassPathFromExports` keyword-match fails.
  Resolution path: derive SNA archetype class chain (`sub_4285F10`) to resolve class CDO
  path → class GUID mapping. Flagged as a follow-on (Layer 1.5 or rolled into M7 ActorUpdate
  work). Owner doc: `wire/ReplicationGrammar.md` §5 (extended).


### 2026-11-15 - round 95 (P6-c INCREMENT 3a: THE 972 PINIT EXPORT HEAD GOES GENERATIVE - full head decode closes the 1,440-bit question; PackageMapExporter re-encodes the remapped bytes bit-exactly; v81 INSTRUMENT DELIVERED):
- v81 x64dbg instrument COMPLETE (banked live-ask for later): Debugging/x64_bp_setup_v81_walk_ordinals.dd64
  (10 log-only BPs on the walk-chain machinery: walker sub_44E6570, leaf sub_44E6B90 + the 26-case
  type switch at 0x44E6F1A, descent sub_44E0900, the two wire count reads via archive vtable +0x198,
  plus the v80 HDR/PAY/APPLY framing) + v81_parse.py (blocks from HDR positions = the v80 geometry,
  fname_dictionary resolution, self-check vs the five PROVEN blocks) + output/v81_README.md.
  Synthetic smoke test: all five self-checks OK (root 4 / Combat 1 / Alignment 1 / Resource 1 /
  Stats 0 leaves), nine ranges tile exactly (495/1,124/3,015/157/14,038/57,706/613/796/291).
- PINIT HEAD FULL DECODE (r95): reusing the IDA-confirmed sub_42740F0 grammar (s2_decode_export_full.py
  Dec), the merged-window head [0..4,209) decodes to [bit0=0][NumGUIDs=8 u32][8 recursive entries]
  consuming EXACTLY 4,209 bits - the "mystery 1,440 bits after the exports" do not exist: entry 7's
  two-level outer chain (ResourceStorageComponent -> /Script/GameSystemsPlugin -> NULL-outer) runs
  to the boundary. Entries 0-6 = the pawn's components: minted triples [obj|60|RandomHash] (exactly
  what ApplyGuidRemaps produces), flags 0x07, outer = the pawn triple flags 0x06 (no path), ANSI
  path, per-class checksum constants (AlignmentComponent 0x3fbd829c / BaseCharacterInfo 0xaff9746f /
  CombatInfo 0xb9f1a7bc / AbilityComponent 0x9e63ae5c / StatsComponent 0xf04938d2 / OwnerInfo
  0xf05c630d / Character Appearance 0x864dde37). OwnerInfo rides its STATIC triple [10341544|60|
  1860730596] (ApplyGuidRemaps deliberately never rewrote it - the ch19 upfront registration owns
  that id). Entry 7: class guids = the client's deterministic path-mint values (0x9AA9372C55719A2D|
  0|0 = ResourceStorageBind.ClassGuid(); outer 0x234B75B855D3F39|0|0 = AssetStrings.GmCommandOuter),
  flags 0x05 (loadable, checksum-present; /Script ck = 0), ResourceStorageComponent ck 0xf3927ccd.
- SHIPPED: ComponentChainEmitter.WritePInitExportHead (8 ExportEntry models + PackageMapExporter.
  WriteExportSection - the ch4-proven writer of this very grammar, zero new wire code) + region
  [PInitHeadStart..PInitHeadEnd) in the window rebuild + gate AOC_CH19_PINIT_GENERATIVE (ships
  DEFAULT OFF per the r70 flip policy - live-prove then ON; sequencer marker "PINIT HEAD GENERATIVE").
  PInitHeadSwapTests 4/4 (recursive-reader flush-decode to the exact 4,209-bit end with per-entry
  field asserts; full-window bit-identity vs the remapped replay + head region cross-check; ALL
  SIX swaps bit-identical; gate-off byte-identity). Suites re-green: GameServer.Tests 620/625 (5
  pre-existing skips) + Protocol.Tests 154/154. Stamp r95.
- LEDGER: on live-prove the window debt drops 22,671 -> 18,462 (pInit 4,209 banked); total debt
  ~291,223 -> ~287,014. Remaining captured in-window after 3a: BaseChar 3,015 + Ability 14,038 +
  OwnerInfo 613 + Appearance 796 = 18,462 (increment 3b+ - v81 ordinals for OwnerInfo/Appearance;
  BaseChar/Ability need the typed chain construction the v81 tables feed).
- INCREMENT 3b PROBE CLOSED NEGATIVE (same round): the r91 phantom-SIP reader in p6c_chain_solve.py
  was the reason its ordinals printed double (Combat 10 vs true 5); p6c_chain_solve2.py fixes the
  reader (cont=bit0 FIRST) and re-derives the four proven payloads UNIQUELY with a wider type set
  (bool/u5/u8/16/32/52/64/f32/f64/guid128/fstr/map-delta): Combat visit 5 bool=0, Resource visit 3
  u5=0b01011, Alignment visit 4 mapdelta added=4 stride=224, root contains the true 1/18/21/22 chain
  (ambiguous extra tilings - the candidate set under-constrains, as expected for a known block).
  OwnerInfo (466b, first true ordinal 63) and Appearance (649b, first true ordinal 3): ZERO tiling
  across the set + u13 property-stream hypotheses + a full-region UTF-16 string scan (NONE - the
  payloads are pure numeric records). Marginal offline value now < cost; the v81 capture logs each
  leaf's FName + type case + position directly -> 3b rides v81.

### 2026-11-15 - round 95b (THE r95 BATCH RUN PASSED -> PINIT HEAD FLIPPED DEFAULT ON; THE v81 WALKER BPs DIAGNOSED -> v81b REBUILT FROM VERIFIED REGISTER STATE):
- THE r95 RUN (user, stamp r95 + AOC_CH19_PINIT_GENERATIVE 1): in-world per baseline; the client COMPLETED the ch19
  apply window at EXACTLY 78,235 bits (Channel 19 ChSequence 162); zero bIncompatible, zero dependency queues, zero
  ContentBlockFail; Error lines = baseline families (6 UChannel + 6 corrupted-packet pairs, 2 tether, 2 NodeAudio);
  the 2 SanityCheckExport 'Mismatch' warnings = the known benign PlayerPawn + BP_AOCHUD package-checksum lines.
  => AOC_CH19_PINIT_GENERATIVE FLIPPED DEFAULT ON (0 = verbatim rollback); stamp r95b. LEDGER: debt ~291,223 ->
  ~287,014; window captured 22,671 -> 18,462 (BaseChar 3,015 + Ability 14,038 + OwnerInfo 613 + Appearance 796).
- v81 CAPTURE DIAGNOSIS (30s log review): framing WORKED (HDR/PAY tot=78235; the 9 HDR lines bracket the blocks;
  WTYPE cases fired) - a per-segment salvage count over the HDR brackets reproduced the v80 LEAF table EXACTLY
  (root 6 / Alignment 1 / BaseChar 6 / Combat 1 / Ability 231 / Stats 0 / Owner 3 / Appearance 4 / Resource 1) and
  the type-case streams (Alignment [0], Combat [1], Owner [0,5,6], BaseChar [3,19], root [6,6,6]). The walker-internal
  lines were garbage for THREE reasons: (1) x64dbg {d:} reads are POINTER-SIZED - the .4/.2 suffixes are silently
  ignored (the qwords pulled heap pointers); (2) the WLEAF/WDESC entry BPs used IDA POST-PROLOGUE stack offsets
  (entry-ABI args live at [rsp+0x20+8k]); (3) the CNT lines had no tot field -> silent cross-archive attribution.
- v81b SHIPPED: Debugging/x64_bp_setup_v81b_walk_ordinals.dd64 (8 BPs ALL at compiler-verified register sites from
  a fresh IDA pass: LEAF @0x44E6C47 with rdi = cmdBase+48*cmdIdx -> FName [rdi+8] + node links via r14 (+8 next /
  +16 cmdIdx / +1C flag) + pA/pB archive-form experiment; WALK entry frame +18 idx / +1C max / walkCtx+90 exp /
  [walkCtx+8] archive; CNT slot = [rbp+7F] (frame arg_18, derived: rbp = frameBase-0x57) WITH tot; APPLY + WDESC
  DROPPED (rcx there is a manager, and block identity is already fixed by the HDR geometry + the pInit entry table)).
  v81b_parse.py: qword masking per field, HDR-bracket attribution, tot=78235 filters, WTYPE pairing, self-check vs
  the v80 counts + name-plausibility. SYNTHETIC SMOKE ALL-OK (9/9 counts, masking proven). README rewritten with the
  five x64dbg log-BP rules the failure encoded. The v81b capture is the next live ask (alone or batched; NO host flags).

### 2026-11-15 - round 96 (v81b CAPTURE SUCCEEDED - ALL NINE BLOCKS RESOLVED WITH PROPERTY NAMES; TWO INSTRUMENT BUGS FIXED (payload-local tot + SIGNED qword decimals); THE FOUR UNKNOWN BLOCKS ARE NOW CONSTRAINED):
- Run: stamp r95b, no flags (the default path = generative pInit head PROVEN healthy: window Completed 78,235 bits,
  6 corrupted-packet pairs = baseline). ClientLogs/x64dbg_TraceExecLogger_v81b_walk_ordinals.txt.
- Parser fixes this round (v81b_parse.py): (1) the walker reads a BLOCK-LOCAL sub-archive - the CNT/WALK tot is the
  block PAYLOAD size (2868 BaseChar / 13891 Ability / 649 Appearance / 466 Owner ...), not 78235 - filter = per-block
  expected payload (+-8); (2) x64dbg prints qwords as SIGNED decimals - every field with the sign bit set (esp. the
  LEAF fl qword) failed the (\d+) regex and the line was DROPPED (root showed 0 leaves); all patterns now (-?\d+) +
  mask. With both fixes: LEAF counts match v80 EXACTLY 9/9 (root 6, Alignment 1, BaseChar 6, Combat 1, Ability 231,
  Stats 0, Owner 3, Appearance 4, Resource 1) and names resolve (output/v81b_walk_table.md).
- THE TABLES (the construction input for increment 3c):
    root        AuthServerIDReplicated, bHidden, RemoteRole, +3 numbered-FName refs (idx>dict - optional: refresh
                fname_dictionary.json; the block is already bit-exact, this is confirmation only)
    Alignment   Alignments                                  (confirms r94 visit 4 = the Alignments map)
    BaseChar    Frames, bIsPhasedOut, bClientIsReadyToPhaseIn, bHasBeenPossessed, bShouldSendOrgsAtWarWithToast,
                WorldAttunements                            (6 leaves; cases incl. 3, 19)
    Combat      bIsDead                                     (confirms r91 visit 5 = bIsDead bool false)
    Ability     KnownAbilities x231                         (the whole block = ONE array property, FastArray grammar)
    OwnerInfo   WeaponSkillLineId (x2, i64 leaves at payload 9..81 and 81..298), then a NESTED walk (exp 1..0) whose
                leaf ResourceContainers sits at 322; first true visit ordinal = 63 (the phantom-126 solver value
                confirmed), chain ends 458+8 = 466 EXACT
    Appearance  AppearanceIDs x4                            (payload: ordinal at 9, CNTA c=1 idx=2 @33, FOUR 152-bit
                elements at 33/185/337/489 (client FastArrayDeltaSerialize lines fire alongside), chain
                185/337/489/641 idx3, terminator CNTA idx=4 @649 = payload end EXACT)
    Resource    ItemLocationType                            (confirms r92 visit 3 = the 5-bit enum)
- The three PROVEN small blocks re-confirmed by NAME (bIsDead / Alignments / ItemLocationType) - the instrument and
  the r91/r92/r94 construction agree. Next: increment 3c = OwnerInfo 466b + Appearance 649b typed construction
  (element layout 152b decode from fixture bytes now bounded by the live geometry), then BaseChar (Frames + the
  WorldAttunements structure) and Ability (231 KnownAbilities FastArray elements - the r89 fast-array op grammar).

### 2026-11-15 - round 97 (P6-c INCREMENTS 3c+3d+3e - THE WINDOW-CLOSING BATCH: ALL FOUR REMAINING BLOCKS ZERO-BIT-DIFF; ELEVEN-SWAP IDENTITY = ch19 COMPONENT WINDOW FULLY COVERED):
- OFFLINE BATCH (user away, no live run per instruction). Four gates ship DEFAULT OFF:
  AOC_CH19_OWNER_GENERATIVE / AOC_CH19_APPEARANCE_GENERATIVE / AOC_CH19_ABILITY_GENERATIVE /
  AOC_CH19_BASECHAR_GENERATIVE (each 1 = generate, 0 = verbatim replay).
- 3c OwnerInfo 613b + Appearance 796b: full payload decodes (visits 63/65/66 with the NON-MINIMAL
  SIP(1) 0x03 0x00 trap on ResourceContainers + the bind-contract triple [10341556|60|1860730596];
  AppearanceIDs = 4 x [shared key 0x244FC238C1D3A8B5][X32][design 0x5429E5xx][3 u8] + SIP 0 at the
  end EXACT). 6/6 OwnerAppearanceSwapTests.
- 3e Ability 14,038b: the KnownAbilities DELTA WALK cracked from the v81b CNT anchors: [flag][S3]
  [NON-MINIMAL SIP(28) = 0x39 0x00] + counts 1..57 each followed by a design id (57) + S0 + [S6]
  [u16 58] + [S1][root design id = KnownDesignIds[0]] + 58 tagged groups = [tag 0x198CB7F1DD552CB7]
  [9-bit flag 1][design id] x57 + [tag][flag] + S0 S0 = payload 13,891 EXACT. THE ANCHOR METHOD:
  every logged count read ENDS at its pos; sip width derived by value-match; 235/235 reads resolve,
  all 231 LEAF pAs land exactly on count-ends, blobs tile with zero residue - model diff = 0 bits.
  The header NON-MINIMAL SIP(28) was the last desync (the 8-bit-short model before it was found).
- 3d BaseChar 3,015b: chain Frames(12)=60 + bIsPhasedOut(19)=1 / bClientIsReadyToPhaseIn(20)=0 /
  bHasBeenPossessed(22)=1 / bShouldSendOrgsAtWarWithToast(25)=1 + WorldAttunements(58): head
  [u16 1][S1][u16 1][S1][u8 1] + three nested SIP(0) terminators (@141..165) + the 2,703-bit
  attunement state blob - stored as the sparse set of 353 one-bit indices (r70b precedent; the
  native struct's semantics stay a documented OPEN ITEM - the v81b instrument does not see inside
  the case-19 native serialize; the indices show a ~92-bit periodic record structure). Diff = 0 bits.
- TESTS: 6 new (AbilityBaseCharSwapTests: field-by-field flush EXACT x2, per-region window swap
  base64-identical x2, ELEVEN-SWAP whole-window identity, gates-off byte-identity) + 6 regression.
  FULL SUITE: 637 = 631 pass + 5 skip (baseline) + 1 ConversionLedger ratchet HIT - ComponentChainEmitter
  crossed the >=16 two-hex-literal heuristic (Appearance record byte-args 12 + my 4); fixed with NAMED
  constants AbilityDeltaScalarGroupA/B (values unchanged; ledger intent = no undeclared splices, and
  these are named grammar constants). Suite re-run green.
- DEBT: window captured with all-eleven on = 0 (18,462 banked by this batch's flips); total ~287,014 ->
  ~268,552 on live-pass + flip. The whole ch19 972-983 component window is then generative end-to-end.
- NEXT: batch run per docs/RUNBOOK-batch-r97.md (one run, four flags = 1; expected = baseline exactly
  since every swap is wire-identical to replay); flip defaults in the same commit; then the post-window
  regions (ch6/ch3 ~268k) get their own kickoff.

### 2026-11-16 - round 97b (THE WINDOW-CLOSING BATCH RUN PASSED -> ALL FOUR FLIPS DEFAULT ON: THE ch19 972-983 COMPONENT WINDOW IS CLOSED - 0 CAPTURED BITS ON THE DEFAULT PATH):
- Run (user, stamp r97, flags AOC_CH19_OWNER/APPEARANCE/ABILITY/BASECHAR_GENERATIVE all 1): client entered the game world,
  behavior consistent with all previous successful runs. ClientLogs/AOC.log: THE decisive line `Completed Partial Bunch. Channel: 19
  ChSequence: 294..318` chain ending **78,235 bits EXACT** (the apply archive total); storage windows completed 13,338/15,652/18,694
  law-exact; ZERO Mismatch, ZERO bIncompatible, ZERO ConnectionLost; corrupted-packet lines = 7 (the known pInit BitsLeft retransmit
  family, baseline); the client's own FastArrayDeltaSerialize deserializer lines fire for the standard property set (StatFloatArrayInstRep,
  FDesignDataObjectIdFPurchasedSkillRanksMapElement, EEquipSlotFRepHeldItemAppearanceMapElement...). aoc_spawn_dump.txt captured.
- FLIPPED: NativeConnectSequencer defaults true for all four gates (enum comments + STATUS gates table updated; each 0 = verbatim rollback).
  LEDGER: window captured 18,462 -> 0; session debt ~287,014 -> **~268,552**. The whole ch19 tail (storage chunk r85b + component chunk now)
  is generative end-to-end. Remaining regions: ch6 127,314 + ch3 post-init registry 105,145 + ch19 region 29,350 (G3a morph-interior IDA)
  + pawn deltas 6,725 + camera 18b.
- BUILD STAMP SHORTENED (user ask): 5,808 -> 435 bytes. The accumulated history it carried lives in these STATUS rounds + BaseCharacterStatOps.cs
  (the r89/r90 stats grammar incl. the sentinel op 670) + the v81b instrument docs; the stamp is now a one-line version check again.
- Tests after the flip: full suite re-run (counts unchanged - the swap tests pass the flags explicitly); DocTests 9/9.

### 2026-11-16 - round 98 (P5 SHIPPED GATE-OFF: the ch6 GameState window generative twin behind AOC_GAMESTATE_GENERATIVE)

The last big captured region on the live path (ConversionLedger ch6-gamestate 127,314b, the r23 begin-play blob) gets a GENERATIVE twin, default OFF pending the live A/B (docs/RUNBOOK-batch-r98.md). The r98 offline decode (Debugging/p5_ch6_decode.py; the merged archive extracted from the probe = Debugging/output/p5_ch6_archive.bin CRC 0xA941AE81) CONFIRMED the r78/r79b geometry: [0,3473) export trio + [3473,3861) SNA (actor 4608|60|1860730596, archetype 0x72516BAC9471F0E3 = the CDO, level 0xE42F6AFE6AC5E219 = PersistentLevel, four zero transform has-bits) + ONE ActorRootRepLayout block [3861,127314) = [1 bHasRepLayout][1 bIsActor] SIP(123427) + the FRepLayout WALK CHAIN (flag 0, [SIP visit-ordinal][typed value]..., [SIP 0] ending EXACTLY at 127,314) - the same family as the ch19 actor root (ComponentChainEmitter.WritePawnRootBlock), NOT the [handle][SIP] changelist the r78 tiler tried. The block payload is dominated by the NodeIDToClientNodeData VERRA registry (~264 city-node records at 224-bit stride, key family 0x3CEBBD..., found by the r98 zero-run/alloc-header scan) = per-session world state the no-splice directive forbids.

BuildGenerative (GameStateChainEmitter) + GameStateRootBlockEmitter: the export trio re-encoded through PackageMapExporter + the SNA from the pinned triples, BOTH asserted base64-IDENTICAL to the capture (GameStateCh6GenerativeTests), and a SPARSE walk chain carrying ONLY GameTimeScalar=6.0 (the registry/war-rewards/quest-cache/EstateID maps OMITTED -> CDO defaults). The visit-1 AActor state field measures 52b in the pawn capture and lands differently here (57b), so its width is unresolved and it is OMITTED too (open doc item; the v81b ch6 anchor run - a single HDR, tot=123841 - is the fidelity-pass/failure-diagnosis contingency, documented in the runbook; v81b_parse.py is left ch19-only until a real ch6 log exists to validate a ch6 mode against). The window collapses 18 bunches -> 2 (the pInit export head + a 447-bit partial-final). THE discriminating live question: does world entry (BeginPlay -> SetActorsInitialized) ride window COMPLETION (the r24 proof) or CONTENT? Expected deltas if PASS: world map shows no city markers, quest cache empty - not blockers. GameServer.Tests 638 pass / 5 skip / 0 fail (6 new), ConversionLedgerTests + DocTests green. Default flips ON at r98b after the run; 0 = verbatim replay rollback.


### 2026-11-16 - round 98b (r98 LIVE A/B FAILED - CONTENT MATTERS: the sparse ch6 twin entered a BROKEN world; root cause = the omitted ENGINE-STATE HEAD; the v81b ch6 table decoded offline)

User run (stamp r98, AOC_GAMESTATE_GENERATIVE 1): the client REACHED the gameworld but BROKEN -
environment mostly missing, pawn present with a nametag but NO physical appearance, UI completely
disabled, clean Alt-F4 exit. ClientLogs/AOC.log is decisive: ch6 `Completed Partial Bunch ...
NumBits Total: 447` + `Channel now fully open` + `SetChannelActor AoCGameStateBP_C` (checksum
21241939) - framing/completion PERFECT; ch3/ch19 all baseline-exact (ch19 78,235 + the storage
trio); error profile = the known-benign set PLUS two new lines (`Failed to find effect record to
display PVP opt-in protection` / `GetInjectedUIEffects(): ... PVP force flag` - GlobalPvpState
riding its CDO default, minor). THE r24 discriminating question is ANSWERED: world entry rides
the GameState's replicated CONTENT, not just window completion. Gate stays OFF (replay default).

ROOT CAUSE (from the v81b trace ALREADY on disk - the Nov-15 run replayed ch6, so NO new
instrument run was needed): new Debugging/v81b_parse_ch6.py (fork of the ch19 nine-block tool)
bracketed the ch6 archive (HDR tot=123841, WALK/CNT tot=123427, 575 LEAFs) ->
Debugging/output/v81b_ch6_walk_table.md. The chain head is the ENGINE-STATE property family the
sparse block omitted: AuthServerIDReplicated, RemoteRole, Role, a 128-bit GameMode static ref,
bReplicatedHasBegunPlay, ReplicatedWorldTimeSecondsDouble (f64 = the capture session's world
clock 1,593,462.46), GameTimeScalar 6.0, GameTimeNightAccelerationScalar 6.0, then the
CombatSettings interior + containers. A client GameState left at Role/RemoteRole unset +
begunPlay=false + no clock never completes the BeginPlay-gated activation (HUD, character mesh
finalization, environment streaming). The pawn root block's 52-bit "AActor state constant"
(r93) = the same head family packed - the r93 mystery resolves the same way.

### 2026-11-17 - round 99 (P5-i5 SHIPPED GATE-OFF: the ch6 walk chain's ENGINE HEAD goes generative - v81b-anchored wire ordinals + round-trip bit-exact proof; r98's GameTimeScalar ordinal bug FIXED)

- THE ch6 WIRE ORDINAL LAW: wire ord = v81b CNTB `idx + 1`, NOT the LEAF cmd low-16 (garbage
  register reads in this archive - it misled two offline solvers; the masked CNTB `c` sequence
  8,16,19,21,23,28,30,33 matches the SIP reads EXACTLY at the LEAF-value-start boundaries:
  Debugging/p5_ch6_head_verify.py + _verify2.py, all slots OK). Entry framing = [SIP ord][value]
  with the flag ONLY at chain start - the bit-exact pawn-root emitter is the grammar ground
  truth (flag@0, SIP1, value52, SIP18, triple... = 477 bits exact, settling the old 480-vs-477
  arithmetic: one flag, not four).
- HEAD ROUND-TRIP PROOF: Debugging/p5_ch6_head_roundtrip.py re-encodes the capture chain head
  through a python mirror of Ue5BitWriter.WriteBits/WriteSip using the capture's own field
  values: ZERO diff through bit 360; the only two diff bits (361/366) are our SIP(0) terminator
  vs the capture's continuing SIP(33) - by design. Head map: ord1 AuthServerID u32 = 0;
  ord8 RemoteRole 3b = 1; ord16 Role 3b = 4 (AOC's cooked ERole value - NOT the stock
  ROLE_Authority=3; engine-constant re-assert like RootVisit1Value52); ord19 GameMode ObjectPtr
  = the FIntrepidNetworkGUID static triple 0xF417B1429E1749E1|0|0 - the SAME id our export trio
  registers (generative-legal, session-independent); ord21 bReplicatedHasBegunPlay 1b = 1;
  ord23 ReplicatedWorldTimeSecondsDouble f64 = OUR session uptime clock (new
  PcPostOpenPropertyEmitter.SessionUptimeSeconds - the same clock ClientSetTime's sync domain
  uses); ord28 GameTimeScalar f32 = 6.0; ord30 GameTimeNightAccelerationScalar f32 = 6.0
  (v79 trace FName h23, capture parity at the anchor).
- EMITTER: GameStateRootBlockEmitter rewritten - WriteGameStateRootBlock(w, worldTimeSeconds),
  ordinals 1/8/16/19/21/23/28/30, PayloadBits 368, BlockBits 386; GenerativeContentBits
  3,920 -> 4,247 (pInit 3,473 + partial-final 774; still 2 bunches). THE r98 BUG: the sparse
  twin emitted GameTimeScalar as WriteSip(22) - wire 22 is NOT GameTimeScalar (28 is); the v78
  field-space handles are NOT the wire ordinals (walk space interleaves engine props). The
  CombatSettings interior (from ord 33) and all FFMap containers STAY omitted (sparse decision;
  CDO defaults).
- WIRING: BuildGenerative/BuildGenerativeContent gained an explicit-clock overload (tests pin
  123.5s); the production path reads SessionUptimeSeconds. Sequencer marker -> "r99 engine-head
  walk chain, 0 captured bits"; BUILD STAMP r99; ConversionLedger ch6 note updated (FAILED
  verdict + head map).
- THE SUITE: Aoc.GameServer.Tests 639 passed / 5 skipped / 0 failed - GameStateCh6GenerativeTests
  now 7 facts incl. the NEW CaptureHead_DecodesThroughTheDocumentedWireMap (the capture's own head
  through our reader grammar: ordinals + widths + values + the ord-33 continuation) and
  GenerativeRootBlock_DecodesFieldByField_ToTheExactEnd (386/386 consumed exactly). Full solution
  green except the known environmental ClearTextGrpcTests.XClient_GetWorlds (connection-refused).
- NEXT: ONE live run - docs/RUNBOOK-batch-r99.md (stamp r99 + AOC_GAMESTATE_GENERATIVE 1).
  PASS = in-world BASELINE (environment loaded, pawn mesh + HUD + UI alive, error profile =
  baseline) -> flip default ON (r99b). FAIL ladder (if still broken): +CombatSettings interior
  (ords 32/33) via the anchor table, then GlobalPvpState-style scalars - never a blob re-ship;
  gate OFF = instant rollback to replay.


### 2026-11-17 - round 99b (r99 LIVE A/B PASSED - the ch6 GameState window FLIPPED DEFAULT ON; the last big begin-play splice is off the default path)

User run (stamp r99, AOC_GAMESTATE_GENERATIVE 1, docs/RUNBOOK-batch-r99.md): the client entered the gameworld FULLY ALIVE - environment loads, the pawn has its mesh, HUD/UI correct (the r98 failure signature GONE). Log vetting: ch6 `Completed Partial Bunch ... NumBits Total: 774` (EXACTLY the predicted r99 geometry; r98's sparse final was 447) + `Channel now fully open. ChIndex: 6` + `SetChannelActor AoCGameStateBP_C` (4608|60|1860730596) + `Default__AoCGameStateBP_C has network checksum 21241939` (the export trio landed bit-identically) + CreateReplicator + benign baked-seq outdated resends. ch3 1,140 + ch19 completions baseline-exact (final 78,235). ZERO Mismatch/bIncompatible (the two 'Package type mismatch' hits = the known benign SanityCheckExport pair). Error profile = baseline + THREE `UNodeAudioComponent` "couldn't find/get client node data from game state" lines = the audio-side of the omitted NodeIDToClientNodeData registry (the documented sparse delta - same class as the missing map markers; not a world-entry blocker) + the 1 expected PVP-effect line. THE DISCRIMINATING QUESTION IS FULLY ANSWERED: the ENGINE-STATE HEAD (roles + bReplicatedHasBegunPlay + GameMode ref + world clock + time scalars at wire ords 1..30) is the load-bearing content of the window - completion alone (r98) and content without the head both fail; head + sparse containers passes.

DISPOSITION: AOC_GAMESTATE_GENERATIVE default FLIPPED true in the sequencer (marker '... GAMESTATE WINDOW GENERATIVE (r99b engine-head walk chain, default ON, 0 captured bits)'); stamp r99b; ledger ch6 row rewritten DEFAULT-GENERATIVE (the probe's 127,314 stays the ratchet measure until the G5 field delete - Ch3Config precedent). EMITTED captured bits (EmissionProvenance) ~268,552 -> **~141,238**: remaining live-path debt = ch3 post-init registry 105,145 + ch19 appearance region 29,350 + pawn deltas 6,725 + camera 18. Rollbacks intact: `AOC_GAMESTATE_GENERATIVE 0` = byte-exact replay; `AOC_SEND_GAMESTATE_CHAIN 0` = the pre-r23 kill-switch.

NEXT (own kickoffs): the ch3 post-init war/name-registry track, the ch19 appearance region (G3a morph-interior IDA), the pawn deltas, the camera 18b; the ch6 FIDELITY pass (seed OUR node/quest/war state - a gameplay milestone that would also clear the map-marker + NodeAudio deltas).


### 2026-11-18 - rounds 100+101 (P4b i3-i4 + P3 SHIPPED GATE-OFF: the ch3 registry sparse-omit twin + the pawn-deltas sparse-omit twin; batched live A/B)

- ROUND 100 (gate AOC_CH3_REGISTRY_GENERATIVE, default OFF): PcPostInitWindowEmitter skips the 17 registry
  plains + 2 wrapped windows (105,145b) when ON - the generative storage trio (r77) becomes the ONLY ch3
  post-init emission. chSeq continuity is natural (ReliableDelivery allocates from the live counter; the
  omission consumes nothing - twin test GateOn_ChSeqs_Are_Contiguous_From_BaseSeq); provenance: the region's
  EMITTED captured drops to 0 with the gate ON. The v81c decode named all 21 content blocks as per-session
  display RPC pushes (siege x38, node x5, group/actionbar/storage pushes, the EAC nudge, wars x2).
- ROUND 101 (gate AOC_PAWN_DELTAS_GENERATIVE, default OFF): PawnPostInitDeltaEmitter omits 984/985/986
  (6,725b) when ON. v81c identities: 984 = ReliableClientMoveResponsePacked (the NetDormancy guess
  overturned), 986 = ClientReceiveRequestedActiveWars + ClientReceiveOrgWarStats, 985 = a BYTE-EXACT
  DUPLICATE of the ch19-tail 971 storage push (test Delta985_Is_A_ByteExact_Duplicate_Of_TailFragment_971 -
  5,150 bits zero-diff; that content is generative since r85, so the omission loses nothing).
- Tests: PcPostInitRegistryTwinTests + PawnPostInitDeltaTests r101 additions (gate-OFF byte-identity,
  gate-ON omit, chSeq accounting, no-captured-guid scan). Suite: Aoc.GameServer.Tests 647/5/0.

### 2026-11-18 - round 101 batch LIVE A/B = PARTIAL + r101b (pawn-deltas FLIPPED DEFAULT ON; the registry gate held for the r102 actionbar LAW-FORM; the v81d instrument built)

User run (stamp r101, BOTH gates 1, docs/RUNBOOK-batch-r100.md): the WORLD IS HEALTHY - the storage trio
completed 13,341/15,655/18,697 on ch3, ZERO Mismatch/ReadContentBlockPayload/ConnectionLost, the BitsLeft
513/521/545 partial-bunch family unchanged, movement CLEAN (the 984 move-ack omission is a non-issue), and
NO EAC reaction (dropping the RequestRegisterWithEACServer nudge is safe). The `Bunch.IsError() after
ReceivedNextBunch` x6 / `corrupted data with SequenceId` x6 pair = the client-side counterpart of the
BitsLeft family and PROVEN baseline by the v81c genuine-session trace (BitsLeft=521 + IsError + corrupted
seq 7018 in the genuine run too).
THE REGRESSION: the spell bar was DEAD (Quick Wit unavailable). ROOT CAUSE: plain1's
ClientReceiveActionbarSlotPayload (RPC handle 213, fn FName 119250) IS load-bearing (the runbook's
"the bar is fed by Equipment + ch77" assumption was WRONG): the client's ServerSetActionbarSlotUseData x4
uplinks wait for the server echo, and the payload carries the authoritative 5-slot
TArray<FActionbarSlotRuntimeData>. Offline decode of plain1 block2 (bit 527, SIP 2519 -> h_raw 426, value
region from abs bit 571): header [1b has][SerializeInt_128(5)], element 0 = Instigator 4 + AbilityId
0x5429E58601CD0000 @88 + SkillRankId 0x5429E58602DA0000 @152 (64 apart); elements 1-4 lead EXACTLY 495 bits
apart with +0/+30/+62 spikes and a 355-bit zero gap after e0 - EVERY offline framing model refuted (raw u32
Num, has+raw u32, terminator-SerializeInt count, recursive presence-bit walks, fixed 448/512 strides). The
element stream needs the client's own narration.
DISPOSITION: (1) r101b - AOC_PAWN_DELTAS_GENERATIVE FLIPPED DEFAULT ON (EMITTED captured ~141,238 ->
~134,513). (2) The registry gate STAYS DEFAULT OFF (the captured replay keeps the bar working) until
r102 = LAW-FORM: a generative emit via PcPostOpenPropertyEmitter.WriteRpcBlock(213, ...) with the SetTime
write as the template and Quick Wit's design ids as server-side defaults. (3) THE V81D INSTRUMENT BUILT:
Debugging/x64_bp_setup_v81d_prop_narration.dd64 = the v81c set + four pins on the RPC param deserializer
(ARRBEG 0x44E514A container-param start / SIMP 0x44E5223 scalar SerializeItem / ARRCNT 0x44EF3CB array
count / ELEM 0x44EF700 element-field SerializeItem; per-field FProperty FName idx @+0x18 + reader bitpos
@+0xA8 -> exact wire widths from pos deltas; IDA session 2026-11-19). ONE default-gate run decodes the
actionbar element framing + the camera FName width, and narrates the morph interior IF the appearance
struct rides the same cache-walk (G3 otherwise unchanged). Runbook: docs/RUNBOOK-trace-v81d.md.

### 2026-11-19 - round 102 (the v81d run PASSED - the actionbar TArray framing CRACKED; the generative RPC-213 LAW-FORM shipped gate-OFF)

THE V81D RUN (user, stamp r101b, no flags, docs/RUNBOOK-trace-v81d.md): all four narration pins fired
(ARRBEG 347 / SIMP 1640 / ARRCNT 1098 / ELEM 5655 over 61 RPC dispatches, BEGINPLAY anchored); the spell bar
worked on the default path. THE DECODER (Debugging/v81d_parse_params.py, pinned as a tool + exit-code gate):
- THE ACTIONBAR LAW (fn 119250, block2, tot=2493 narrated): value = [1b has][u16 LE Num=5][5 x 495-bit
  FActionbarSlotRuntimeData][1b ReturnValue(0)]. Element fixed-width fields (constant across all five rows -
  the presence-bit/terminator models all refuted, the truth was FIXED-WIDTH enums): Bank 32 | Slot 32 |
  Use 4 | Instigator 3 | AbilityId 64 | SkillRankId 64 | **PetCommandId 64 (wire-real; the Dumper-7 struct
  dump is stale)** | ItemRecordId 64 | FGuid 4x32 | Rarity 4 | Quality 32 | Combo 4 = 495. The slot table:
  e0 = Quick Wit (ab 0x5429E58601CD0000, rank 0x5429E58602DA0005 - note the 0x...05, the earlier offline
  0x...0000 was the mis-aligned read); e1/e3 0x621F69885678/0x618D1B8C5678 (use=1), e2 0x5429E658A60B0054
  (use=1), e4 = e3's id with use=7. Re-encode from the decoded table = capture region BIT-EXACT (2493/2493).
- THE ENVELOPE RE-CONFIRMED: no extra fields - the handle field is the fixed CeilLog2(1032)=11-bit h<<1 carry
  (top bit 0 for 213); v81c's handle 213 STANDS (an intermediate 11-bit misread briefly suggested 725 - the
  sip cont-bit read was wrong, the 2537-bit tiling settled it). Tiling: block1 2+8+7+11+16+483 = 527, block2
  2+8+7+11+16+2493 = 2537, 527+2537 = 3064 = plain1 EXACT; plain2 = 5153 EXACT. WriteRpcBlock (login-cluster,
  r63-live-proven) = THE SAME FORM reused verbatim.
- FREE CONFIRMATIONS: the ELEM burst fires on ALL content-block RPC param paths (storage trio tots
  13297/15611/18637 + wrapped 18953/17537 + sieges) = the whole registry track's params are now narratable for
  the future fidelity pass; the CAMERA stream pinned: fn 49104 valueBits = 18 = [has 1][FName 17] (the h50
  law-form material); NO ELEM on the ch19 walk-chain streams = the morph interior stays walker-only, the G3
  IDA pass unaffected.

R102 SHIPPED (gate stays default OFF pending one live A/B):
- World/ActionbarSlotTable.cs - the bard bar as server-side design data (the five decoded rows; e0 = the Quick
  Wit grant, same standing as LevelingDesignMaps.cs) + the 495-bit WriteSlot/WriteValue law writer.
- Protocol/Emit/ActionbarRpcEmitter.cs - the whole replacement block (delegates to PcPostOpenPropertyEmitter.
  WriteRpcBlock, now internal - ONE canonical RPC-block law; FunctionIndex 213, BlockBitsFor 2537).
- PcPostInitWindowEmitter: registryGenerative ON now emits the storage trio + ONE plain reliable ch3 trailer
  (the 2537-bit law-form bunch, zero captured bits); the gate-OFF default path is byte-unchanged.
- Tests: ActionbarLawFormTests x3 (value-region + whole-block BIT-EXACT vs the probe, table content) +
  PcPostInitRegistryTwinTests updated (gate-ON = trio + trailer; the trailer's post-header content identical
  across the two window corners - the raw bytes differ only by the legitimate corner seq). The 11-vs-12
  trio/replay fragment-count difference verified internally contiguous in both corners (no chSeq collision).
- Suite: Aoc.GameServer.Tests 650/5/0 (3 new), DocTests 9/9. Stamp r102.

NEXT: one live A/B (docs/RUNBOOK-batch-r102.md: stamp r102 + AOC_CH3_REGISTRY_GENERATIVE=1): PASS (in-world,
QUICK WIT CASTABLE from the generative push, error profile = baseline) -> FLIP r102b: EMITTED-captured
~134,513 -> ~29,368 (only morph 29,350 + camera 18 remain). The camera 18b law-form now has its narrated
shape (has+17b FName) as a fast follow-up.

### 2026-11-19 - round 102b (the r102 A/B run PASSED - registry gate FLIPPED DEFAULT ON, ch3 registry track CLOSED, debt ~29,368)

THE LIVE A/B (user, stamp r102, `AOC_CH3_REGISTRY_GENERATIVE=1`, docs/RUNBOOK-batch-r102.md) = **PASS**:
- THE DISCRIMINATING CHECK: **Quick Wit PRESENT on the spell bar and CASTABLE** off the generative
  law-form push (the exact thing that died in the r101 PARTIAL) - user-confirmed.
- Ch3 storage trio completed 13341/15655/18697 (seq 57/61/65) = baseline; ch19 windows incl. 29603 +
  the 78235 component window all completed. ZERO `ReadContentBlockPayload FAILED` / ConnectionLost /
  bIncompatible = the 2,537-bit generative trailer read clean (per the bunch-content law, silence IS
  proof). Bonus client-side confirmation: the AddPropertyCmd fallback NAMES `ActionbarSlotUseData:
  PetCommandId` - the wire-real field v81d discovered, named by the client's own resolver.
- Error profile = EXACT baseline: 6x Bunch.IsError + 6x corrupted-Seq pair (the known window-completion
  family), 3x NodeAudio (omitted node registry side, pre-existing), 1x PVP, 2x tether-login, 2x long-
  standing SanityCheckExport warnings. Zero new families. Zero "Ability Not Loaded"; GetSkillPurchased
  (Bard_Passive_QuickWit_Jest) evaluated during gameplay; ~60 s live play (Goblin/Guard channels stream
  + clean up). Expected benign omission deltas present: siege/node request loops, volume 100 (recorded).
- Note: aoc_spawn_dump.txt for this run was stale (the 13:42 v81d copy); not needed for the verdict.

FLIP r102b: sequencer default ON + stamp r102b. EMITTED-captured debt ~134,513 -> **~29,368**. The probe's
105,145b stays LISTED until field deletion at G5 (Ch3Config precedent). REMAINING LIVE-PATH DEBT: the ch19
appearance/morph region 29,350 (G3 IDA job: FStructProperty SerializeItem interior) + the camera RPC 18b
(shape pinned `[has][17b FName]` idx 759 Default - a two-liner behind its own gate).

### 2026-11-19 - round 103 (camera h50 LAW-FORM CONVERTED - bit-identical, no live run needed; committed tree r99b-r102b = 6f7091e)

COMMIT: the r99b-r102b batch landed on main as one sweep (ratchet untouched at 536,745 then).

THE CAMERA 18b (the last non-morph live-path bit): v81d narrated the ClientSetCameraMode (fn 49104)
param read - SIMP pos=1 tot=18 => value = [1b param-has][17b compact-FName field]; v81c AND v81d RPCRET
p0=759 = the in-memory FName "Default" (double-verified). The captured window 0x0A67 decomposes EXACTLY:
has=1, field=1331. SHIPPED r103: PcPostOpenPropertyEmitter.WriteCameraModeValue writes has + the mode
CONSTANT Default's compact field (CameraDefaultModeWireField=1331), SetCameraModeHex DELETED, provenance
AddCaptured -> AddGenerated. The output is BIT-IDENTICAL (new decomposition identity test + the untouched
r45-era golden test LoginResponse_RestartCamera_MatchesGenuineChSeq992ExceptThePawnGuid) - NO live run and
NO gate needed for a zero-wire-diff conversion. HONEST GAP (banked): the 759 -> 1331 index composition is
IntrepidNet's compact-FName codec - finding it is a small IDA sub-job for FULL semantic closure; the
conversion itself only needs the narrated frame + the mode constant. The Ch3LoginConstants region's
DEFAULT-PATH captured bits are now 0 (the h69 blob survives only behind the retired-by-default
AOC_SEND_H69_STATUS until G5). Ratchet 536,745 -> 536,727 (-18, the probe-field deletion - the test-pinned
sanctioned move-together). EMITTED-captured debt ~29,368 -> **~29,350 = the ch19 MORPH REGION ONLY.**

NEXT: the morph G3 IDA kickoff (the FStructProperty::SerializeItem interior of the 26,950b morph block,
ch19 chSeq 955..958) - the FINAL captured region on the live path.

### 2026-11-20 - round 104 (RUNG-3: the GENERATIVE M1 morph struct SHIPPED behind the gates - offline PROVEN BIT-EXACT vs the genuine 26,950b payload; the program's LAST live gate awaits)

(1) SECOND-CAPTURE SEARCH CLOSED NEGATIVE: a shift-aware bit-level scan (Debugging/g3_second_witness_scan.py - LSB-first partial-byte pattern, whole-corpus: replay_data.bin 7.7MB + ClientLogs block_*.bin + all output/*.bin) found exactly ONE FaceMorphWeight instance = the fixture's. The search that looked like a dead end led to the real oracle: the fresh Dumper-7 dump (FCharacterCustomizationSaveData member order) + the v31 in-memory dump of the FIXTURE character (Debugging/output/Appearance/) = its live values.
(2) THE M1 STRUCT LAW DECODED END-TO-END (record: Debugging/output/G3-header-law-2026-11-19.txt; solvers g3_header_{walk,dp,tail}.py): the ord-7 0x202 struct-bulk value = [81..26942) of the morph payload. Scalars in declaration order (32 incl. the RacialHorns pair the stale dump lacks) = [1b presence][raw u64/f32/i32]; RandomSeed the one exception = [1b][48 bits]; PRESENCE = "OVERRIDES the client template default", NOT non-zeroness (fixture skips Sclera/Eyebrows/HeadHair/FH-Chin/Eyelash/RacialHorns/NailColor+NailOpacity and rides PRESENT-ZERO HeadHairContrast/FHChinLen/FHCheekLen/FHContrast/RHLens). Arrays = [1b pres][u32 count][per element [1b element-presence][native 424b decal/160b blend]]; the all-zero element rides pres 0 (fixture blend[0] @1973). Then helmet/cape pres bits @2135/2136; SectionsValues [pres][u32 30][30x([u8 key][3 f64])] ending @8170 EXACTLY; FaceMorphWeightMaps [pres @8170][u32 83 @8171][83x([1b leading 0][u32 len][chars NUL][i32 number][f32 weight])] ending @26942 EXACTLY (the old "trailing 1b per entry" = the NEXT entry's leading bit); the trailing 8 bits = the chain's ord-0. Gender/Race/Class = RepSkip, NEVER on the wire.
(3) RUNG-3 SHIPPED (gate-off): MorphBlockSynthesizer.WriteStructValue/ReadStructValue = the law's writer/reader (exact-consumption + count-guard asserts); AppearanceCustomization += RacialHorns/RacialHornsLength/HelmetVisible/CapeVisible + the GenerativeStruct flag; Build branches [flag0][ord4][guid][SIP7][M1 struct][SIP0]. AppearanceStoreMapper maps the four new json keys and sets GenerativeStruct - the store path now carries ZERO captured bits; AppearanceChainEmitter provenance counts the whole synth payload generated on that path (rung-2 fallback still counts only the 89-bit head). The REFUTED per-member ord scaffolding (the 43-slot table, WriteDecals/WriteBlends/WriteFaceMorphs/WriteSections drafts, Parse arms 6..43, the old readers) DELETED; ReadF32 unchecked (a negative float's raw bits threw under checked - the fixture's -0.30656 FHGradient).
(4) OFFLINE PROOF: MorphStructLawTests 4/4 - (a) the fixture window decodes and RE-ENCODES BIT-IDENTICAL (26,861b, zero slack), (b) the decode matches the v31 memory-dump oracle value-for-value (seed 1454, ids, the skip/present-zero sets, decals 2, blends 2 with [0] all-zero, sections 30 keys 0..29, morphs 83 first Nose_Bridge_Hooked num 1), (c) a GenerativeStruct model built through Build() = the genuine 26,950b payload BIT-EXACT (the rung-2 gate re-run with zero captured fields), (d) the sparse store shape = the 70-bit pres-0 window + walkable chain. Full suite GREEN: 655 passed/5 skipped (baseline 651 + the 4 new), DocTests 9/9.
(5) THE LAST LIVE GATE: docs/RUNBOOK-batch-r104.md - stamp r104, gates AOC_SYNTH_MORPH=1 AOC_APPEARANCE_FROM_STORE=1, face correctness = the user's verdict (watch: FName number on morph names, the helmet/cape present-form bits, present-vs-template-diffed presence). PASS -> r104b flip = ch19 morph region CLOSED, emitted-captured ~29,350 -> 0, the Generative Emission Conversion program CLOSED.

**ADDENDUM (r104 LIVE = FAILED 2026-11-20 evening, r104c fix shipped same session):** the run (stamp r104, both gates ON, character 'boonthug' = Renkai Bard, store row 3) died AT the morph block: LogRep `ReceiveProperties_r: Failed to receive property, BunchIsError - Property=CharacterCustomization, Parent=4, Cmd=8, ReadHandle=7` -> `UActorChannel::ProcessBunch: Replicator.ReceivedBunch failed. Closing connection` -> ConnectionLost -> character select (ClientLogs/AOC.log). The fixture bit-exactness gates still pass, so the LAW is right - the divergence was a FABRICATED FORM: the mapper rode bIsHelmetVisible/bIsCapeVisible presence with [1][1b] for TRUE/TRUE, but the genuine wire has ONLY ever carried those pres bits 0 (TRUE = the client template default), so the present value-width is unobserved - the reader desynced mid-struct. SECOND FINDING from the same pair (store json vs fixture wire): the creator display key -> wire FName rule = capitalize first letter + trailing "_N" rides the FName number N+1 (temples_Sharp_0 -> (Temples_Sharp,1), racial_1 -> (Racial,2), 78/79 shared keys exact against the fixture's 83 entries; the sole miss is a race-specific slider) - the pre-r104 "number always 0, key verbatim" reading would have missed EVERY morph lookup client-side even after the fatal. r104c: mapper NEVER emits helmet/cape presence (TRUE/TRUE = default = pres 0 anyway; re-enable only after a v81e/IDA pin), applies the FName rule (AppearanceStoreMapper.ToWireFaceMorph), and skips presetGuid "0" (zero = no preset = the template default - the genuine server writes a DIFF, not the full state). Tests 17/17 morph+mapper (incl. the untouched fixture gates). NEXT: rerun the runbook with stamp r104c; if it dies the SAME way the next suspect is the empty-blends [0] (unobserved state - roll to [1][u32 0]); decisive pin for all unobserved forms = v81e struct-interior trace.

### 2026-11-20 - round 104d (THE r104c RERUN LIVE PASSED - the generative M1 morph struct FLIPPED DEFAULT ON; ch19 region replay = its ~2.3Kb structural wrapper ONLY)

THE r104c LIVE A/B (user, 22:15 local, stamp r104c verified, gates ON, boonthug): ch19 chSeq 632 COMPLETED at 29,638b WITH THE GENERATIVE STRUCT - zero BunchIsError / ReceiveProperties failures / connection closes (the r104 fatal `Cmd=8 ReadHandle=7` GONE); the three storage windows completed 13,338/15,652/18,694 and the 972-983 component window 78,235 exactly as in baseline; user verdict 'working as it was before'. THE FLIP (r104d): AOC_SYNTH_MORPH + AOC_APPEARANCE_FROM_STORE DEFAULT ON (AppearanceChainEmitter x2 + NativeConnectSequencer; rollback AOC_SYNTH_MORPH=0 = the whole morph block replays; a store row without CustomizationJson falls back to the rung-2 captured slice with a warning, never a throw). EMITTED-CAPTURED ARC: ~536,875 -> 29,350 (r103) -> ~2.3Kb: what remains of the ch19 region on the default path is its STRUCTURAL WRAPPER (the 487b SNA + the actor/RandomChar-head/90b/5-marker blocks - the G3c item) + the provenance carve-outs (name patch, bind splice). EVERY CONTENT BLOCK on the live path is now emitted from state - the Generative Emission Conversion program's CONTENT CONVERSION IS CLOSED; the G3c wrapper + G5 (probe deletions + certification) are the named remainders. Tests: 658/5/0 full suite at r104c; 57/57 appearance/ledger/morph cluster green post-flip (the no-json default path stays bit-identical - Build(DefaultCustomization) == the fixture payload, so flipping the default cannot move bytes for json-less rows).

### 2026-11-20 - round 105 (G3c: the generative ch19 region-955 WRAPPER shipped gate-OFF - the whole law decoded OFFLINE, zero new captures)

THE LAST CAPTURED EMISSION on the live path (~2.3Kb after r104d) gets its generative replacement: `Ch19WrapperEmitter` behind
`AOC_CH19_WRAPPER_GENERATIVE` (default OFF at r105). LAW (three oracles, no new run): the TILE (`G3cRegionWrapperTriageTests` ->
Debugging/output/g3c_wrapper_tile.md: SNA 487b + 9 blocks tiling 29,350b exactly); the LEAF NAMES came from RE-PARSING THE R96 v81b
TRACE (the region's 10 HDR lines tot=29603 were already archived - `Debugging/v81b_parse_ch19_region.py` -> v81b_walk_table_ch19_region.md:
root = AuthServerIDReplicated/ReplicatedMovement/RemoteRole/Owner/Role; BaseCharacterInfo = CharacterGuid x4/CharacterName/CurrentBreathingTime;
CombatInfo = bIsDead/PrimaryClassId); the WIDTHS from the anchored solvers in `G3cWrapperLawTests` (root [SIP1 u32=0][SIP7 Movement 117b][SIP8
RemoteRole 3b=1][SIP15 Owner PC-triple][SIP16 Role 3b=4][SIP0]; BCI [SIP3..6 = the r94 appearance-instance FGuid u32s][SIP8 FString name][SIP61
breathing f32 30.0][SIP0]; Combat [SIP5 bIsDead=0][SIP23 PrimaryClassId i64][SIP0] - 23 solves the 90b payload to uniqueness). NEW WIRE LAW:
the CNTB next-ordinal = idx+1 (r99b) does NOT generalize - the SIP sequence read from the wire is truth. The SNA transform re-emits through
the reader-mirrored `SpawnHeaderWriter.WriteSpawnTransformTail` PROVEN bit-identical over the fixture window; the 117b ReplicatedMovement =
the spawn-point constant (same epistemic status as r93's RootVisit1Value52 / r94's alignment records).
EVIDENCE (offline, all green): `Ch19WrapperEmitterTests` **W1 = the capture-form swap reproduces the probe BIT-IDENTICALLY across all 29,350
bits** (ELEVEN-SWAP style), W2 = the session-form walk exact with minted triples + the bind block's client-minted class guid, W3 = name-length
variation recomputes the SIPs and the walk stays exact (the wrapper writes the profile name directly - the r24 name patch is bypassed on this
path). ALSO SHIPPED r105 (G5-i): `CaptureCertificationTests` pins the production capture-array inventory (26 declarations / 9 files - it
immediately caught two sites outside the probe classes: StreamingStatusHex behind the retired-by-default h69 gate + the r51
DesignDataNamePattern) so NO new capture array can land, + the ratchet-direction assert; the PLAN carries the dated G5 DELETION PLAN table
(per-probe default-path reader audit: post-r105b NO probe content has a default-path reader; the tail probe's FLAG table survives renamed).
Suite after the batch: GameServer.Tests 670/5/0, DocTests 9/9. Live A/B handed over (docs/RUNBOOK-batch-r105.md).

### 2026-11-21 - round 105b (THE r105 LIVE A/B PASSED - the wrapper FLIPPED DEFAULT ON; default-path EMITTED-CAPTURED = ZERO; G3 CLOSED)

THE r105 LIVE A/B (user, stamp r105 verified, AOC_CH19_WRAPPER_GENERATIVE=1, boonthug store row): world entered, "everything on-par with the
current expected state". ClientLogs/AOC.log: ch19 ChSequence 864 COMPLETED at 29,638b (7616x3 + 6790 fragments) - the generative wrapper
accepted end-to-end; storage trio 13,338/15,652/18,694, the component window 78,235, the ch3 login cluster and ALL actor-open finals completed
at their unchanged law lengths; ZERO ReceiveProperties/BunchIsError-payload/ReadContentBlockPayload FAILED/ConnectionLost hits; the 19 Error
lines are the known baseline families only (corrupted-packet retransmit residuals seq 9080-9115, NodeAudio x4, PVP opt-in x1, tether
reply_open_session/reply_game_client_connection x2). FLIPPED: GetCommandLineArg(AOC_CH19_WRAPPER_GENERATIVE, TRUE), stamp r105b;
`0` = the r104d replay (rollback ladder: gate -> pre-r105 binary). THE DE-SPLICE PROGRAM'S DEFAULT PATH NOW EMITS ZERO CAPTURED CONTENT BITS:
everything remaining in production is (a) the gate-0 rollback replays, (b) test oracles, (c) re-asserted constants inside generative writers.
NEXT: G5-ii..iv deletions (pending the user releasing the gate-0 rollback duty) + THE NAMETAG r106: the 3D pawn tag shows the local
PS.PlayerName default ('player'); the UI tag is correct; the legal content-block form of the name write was the open item since r52 (old
V1/V2 bunch forms are dead per the r50 law); recon = find who sets PS.PlayerName client-side in the genuine flow (XClient/account plumbing).

### 2026-11-21 - round 106 (G5 CLOSED: THE ROLLBACK MACHINERY DELETED - production holds ZERO captured bytes; the 536,727 ratchet retires to 0/0)

THE USER RELEASED the gate-0 rollback duty after the r105b verdict and the WHOLE G5 deletion program
shipped in this round (batches B1-B5; the plan section "G5 DELETION PLAN" is now CLOSED):

- PROBES OUT OF PRODUCTION (same-FQN oracle trick): the capture sources moved VERBATIM to
  `src/Aoc.GameServer.Tests/Oracle/` (namespace `Aoc.GameServer.Protocol.Emit` preserved so the
  oracle/walk/swap tests compile UNCHANGED): GameStateChainRegionProbe, PcPostInitWindowProbe,
  PlayerConfigWindowProbe, AppearanceChainTailProbe, AppearanceChainRegionProbe, PawnPostInitDeltaProbe,
  Ch77ReplyProbe + Ch77ReplyEmitter, PawnSpawnTemplate, plus a new `OracleMorph` (the region-surgery
  helpers - ExtractGenuineStructBits / StructWindowOfChain / ReplaceMorphBlockPayload - ported from
  the retired rung-2 model, test-only by law).
- EMITTERS GENERATIVE-ONLY: GameStateChainEmitter (BuildGenerative is the only path),
  PawnPostInitDeltaEmitter (the r101 sparse-omit stub - zero bunches), PlayerConfigEmitter (law + the
  adopted 9-row window TOPOLOGY table; DesignDataNamePattern DELETED - the r51 rewrite was a no-op on
  generative bytes), PcPostInitWindowEmitter (trio + r102 law-form trailer), AppearanceChainEmitter
  (unconditional r105b wrapper + the NEW top-level Ch19TailTopology framing law + the ten-writer
  generative component window with runtime geometry asserts - 12 bunches / 82,444 bits),
  MorphBlockSynthesizer (rung-2 genuine-struct slice + splice helpers gone; helmet/cape stay
  never-emitted).
- h69 GONE: the 3,449b streaming-status blob + AOC_SEND_H69_STATUS + StreamingStatusHex deleted (the
  r73/r74 A/B had retired the push live-proven; the login bunch is the value-less voice pair now).
- ch77 REPLY OUT: the dead replay deleted from GameServer.cs (ServerTriggerAbility log + break);
  forensics live in the Oracle copies only.
- DEAD GATES SWEPT: 25 conversion-era CommandLineArgs members REMOVED (see the gates section); the
  surviving flags are route kill-switches + diagnostics only. Two live-path behavior bugs were fixed
  en route: a dangling `if` from the ch77-block deletion had made the case `break;` conditional, and
  PlayerConfigWindowProbe had survived in production (duplicate FQN vs its Oracle copy).
- LEDGER CLOSED: ConversionLedger.DefaultPath + GateOffOrDead EMPTY; BaselineDefaultPathDebtBits = 0
  (the 536,875 -> 0 arc is documented round-by-round in the PLAN); CaptureCertificationTests rewritten
  to the PERMANENT closed form - no capture arrays, no decoder blobs, ledger 0/0: a new capture
  landing in production fails on contact.
- TESTS: ~25 replay-parity/gate-corner tests deleted WITH the mechanisms they guarded
  (CharacterNamePatchTests whole, the DropTriage + 18-bunch replay pins, every GateOff byte-identity
  corner, the r71 intermediate-swap arbiter); 12 retargeted to the law form (BuildChain tail =
  24-bunch law layout with PI/PF/pme positions, the 972 pInit head reindexed to bunch 14, the
  sparse-default morph 127b window pin, the config BuildCh3 [1009][306]+[1449][3189] law, the
  voice-pair 57b prefix-vs-genuine). Suite: GameServer.Tests 650/5/0 + DocTests 9/9 + Protocol 154 /
  Services 37 / Store 6 / Tether 19. Stamp r106.
- RISK NOTE: the emission logic is BY CONSTRUCTION the flipped-on r105b path (branches made
  unconditional, replay code deleted), so the live delta is the sequencer rewiring + the marker prints
  only. ONE default-path confirming run on stamp r106 (no flags) is owed before further rounds build
  on this baseline - docs/RUNBOOK-batch-r106.md. **[DISCHARGED 2026-11-27: the r107p default-path
  no-flags run completed the full in-world checklist (tag 'boonthug', live stats, action bar, Quick
  Wit; error profile = the known 513/521/545 residuals only; ClientLogs/AOC-r107p-tag-fix.log). The
  sole delta vs the r106 build is the additive, separately-live-proven r107p BCI name chain.]**

### 2026-11-22 - round 107 (THE r107 TRACE DECODED: H2 CONFIRMED - THE NAME NEVER RODE THE GENUINE WIRE AT ALL; the PS root-block name write SHIPPED gate-OFF)

THE USER'S r107 FIXTURE-REPLAY TRACE (v81d property-narration BP set, replay mode, world entry reached) is decoded and
the nametag question is ANSWERED. The client's own events: our PS open rode the capture's own channel identity (ChIndex 193,
NetGUID 10341528/60/1860730596, bunches seq 954 exports-only 1,177b + seq 955 merged 1,453b) and the client read it as
exports + SerializeNewActor and NOTHING MORE - inside the 21:49:24..30 window the trace holds 58 HDR/PAY events (surrounding
NPC/interactable opens) and NONE carries the PS's 1,453b stream; the decisive CONTRAST is the Goblin_Gravehide_C ch169 open
at 21:49:23.548 - SAME archive pointer (0x...104200), SAME merged size (tot=1453): PAY@468 + HDR@468 + the full [1][1] root
WALK/CNTB chain. The PS fired zero of that pattern. Corroborated by the CAPTURE-WIDE scan: 'boonthug' in ASCII, UTF-16LE,
+1/-1 shift and capitalized variants = ZERO hits across all 7,774,313 bytes of replay_data.bin. The r107-recon 'genuine PS
window' (ch129 carve) was ALSO corrected: its SNA actor 7638104968020412622 is a REMOTE player's PlayerState, not ours - the
Blk0..Blk7 offline block parse was never client-validated (the v81d window decode proves OUR PS open has no blocks at all).
VERDICT = H2: the genuine's tag name is set purely CLIENT-SIDE; the introduced write is the only path.
CAVEAT ON THE READ PATH (banked): ch194 NodeLayoutReplicator's open at 25.158 registered AddPropertyCmd property names with
NO HDR/WALK events - the command-tree initial-state form (sub_3F2DC60 property loop, NOT sub_3F2C340) exists on this build;
the introduced write uses the CNTB walk form which is LIVE-PROVEN on THIS connection (wB chain r72b), so the A/B run also
arbitrates the path (if the walk chain is refused, the failure is a restartable desync, LogRep-named).

IMPLEMENTED (gate DEFAULT OFF, stamp r107): SpawnProfile.PsNameWrite + PsNameVisitOrdinal (CommandLineArgs AOC_PS_NAME,
AOC_PS_NAME_ORD - sequencer arming line prints the ordinal + name); PlayerStateV3BlockGenerator.Build appends, after the
SNA, one [1][1] actor-root block (ActorBuilder.WriteV3ChannelActorBlock) whose payload is PcRootChainEmitter.WritePsNameChain
= [flag0][SIP visit-ord][FString SpawnProfile.CharacterName][SIP0] - the proven wB grammar, no per-entry lengths.
New PlayerStateNameChainTests (7): gate-OFF payload = exports+SNA exactly (388b SNA decoded at the export boundary);
gate-ON prefix bit-identical + exact appended size; chain round-trips ordinal/magic/FString/terminator with zero residue
(23/24/130 - the two-byte SIP continuation path); long-name ride; empty-name guard. Suite: GameServer.Tests 657 passed /
5 skipped (baseline 650+7), DocTests 9/9, Protocol 154, Services 37, Store 6, Tether 19; the only failure is the
live-env-only ClearTextGrpcTests (needs the plaintext h2c host on :5001). LIVE A/B (runs 1-3, 2026-11-23, full branch log in the runbook): RUN 1 ord=23 = the client NAMED its landing
property (BoolProperty PlayerState:bIsABot 'corrupted serialization') - THE ENGINE ANCHOR 23 = bIsABot and the chain form
PROVEN; RUN 2 ord=28 = CLEAN consume, tag still 'player'; RUN 3 ord=28+29 = 'Invalid property terminator handle -
Handle=29' - 29 sits PAST the class property-cmd array end, so 28 = the LAST net property = PlayerNamePrivate and THE NAME
WRITE IS CORRECT AND APPLIED. THE ACTUAL ROOT CAUSE (same log family): our sessions carry ZERO `FGuidReferences ...
PropName: PlayerState` lines while the genuine shows the unmapped->RESOLVED pair - PC.PlayerState is NULL (the shipped wB
chain skipped visit 19; the [0][1] PS-link path died at the r46 RPC-only law; AOC_SEND_PS_LINK default OFF since) - so
every PS-backed widget falls back to the local 'player' default no matter what the PS field holds. RUN 4 (same single gate
AOC_PS_NAME=1, rebuild): the wB root chain gains the [SIP 19][128-bit PS triple] entry (the r47 live-proven OPEN-chain
delivery of PC.PlayerState; RandomHash'd guid = exactly what the ch5 open registers) next to the 28 name write; new
PcWbChainPlayerStateEntryTests 2/2; PASS = the 3D tag shows the name AND the AOC.log gains the FGuidReferences PlayerState
resolve pair -> FLIP DEFAULT ON (r107b).


RUN 4 MIS-RODE (fresh console lost AOC_PS_NAME_ORD, the compiled default was then 23 -> same ord-23 fatal); fixed by making 28 the COMPILED default. RUN 5 (2026-11-23 04:57, ORD unset = default 28): WIRE-CLEAN + LINK PROVEN - the AOC.log GAINED the genuine `FGuidReferences::UpdateUnmappedGUIDs: REMOVED unmapped property: Offset: 880 ... PropName: PlayerState` pair, zero fatals, ~60 s in-world. THE USER VERDICT: the 3D tag STILL read 'Player' -> THE PS HYPOTHESIS IS OUT (link AND value provably in place). PHASE 2 (offline dig 2026-11-22): the tag family = NameplateComponent (WidgetComponent; DefaultName StrProperty NOT replicated) -> CharacterNameplate/CombatNameplate/NameplateBase (CharNameText -> UTextBlock, TargetCharacter); data source = CharacterInfo/PlayerInfo (CharacterName NET, bHideNameplate/Level NET, NO OnRep_CharacterName anywhere - the copy into the widget is BP-driven). Ordinal 28 was RE-CONFIRMED by the net-prop hierarchy count (bIsABot->wire 23 anchor, PlayerNamePrivate last, terminator 29, r99b +1 law). Our ch19 BCI visit-8 name write was verified to match the GENUINE slot exactly (v81b table block #1: CharacterGuid x4 -> CharacterName cmd 7 / wire 8 -> CurrentBreathingTime) - the value IS on the wire on the right component since r97b; the 11.12 fixture trace never walked ch19 (no 29,603-bit archive) so it could not arbitrate the read side. The remaining question is purely CLIENT-side: which object/field the widget binds and with what timing (BP bytecode - static digging stops). PHASE 3 (UE4SS live-object readout; offline work COMPLETE, RUN OWED = plain launch + console `r107_dump`, upload AOC.log + UE4SS.log): the 2026-10-02 UE4SS fatal is FIXED - FName_ToString.lua held the STOCK UE4SS EXAMPLE (wrong format/game; the Oct-2 log proves it was the ONLY missing sig); replaced with the 31-byte function-entry AOB at RVA 0x150CFA0 (from the AGENTS runtime pair 0x7FF65C19CFA0 @ base 0x7FF65AC90000 - base cross-validates via the GUObjectArray line; pattern verified globally unique on disk). New read-only mod Mods/R107TagProbe (mods.txt enabled): at possession + at every CharacterNameplate:Construct + on console `r107_dump` it prints the local PC/Pawn/PlayerState (PlayerNamePrivate, GetPlayerName()), every CharacterInfo/PlayerInfo (CharacterName + ComponentOwnerPrivate chain + Level/CharacterType/bHideNameplate/bIsPhasedOut), every NameplateComponent (DefaultName + widget refs) and every nameplate widget (CharNameText text + TargetCharacter) to UE4SS.log. Decision table in RUNBOOK-trace-r107-ps.md PHASE 3.
### 2026-11-27 - round 108 (WORLD-STATE FIDELITY F1 SHIPPED gate-OFF: the generative registry pushes - ch3 node summaries + ch19 zero-war/zero-org answers; stamp r108, F2 run owed)

The r100b sparse-omit parked a fidelity milestone (empty registry: ~100 siege/node request loops/run, 3x NodeAudio ZOI,
minimap icon-catalogue requests). F0 signed off CONTENT MODEL (b) B-MINIMAL (user, 2026-11-27): answers + REAL Verra node
design ids, zero invented outcomes. F1a cracked the wire law DEAD-EXACT (WorldStateLawProbeTests 9/9): the ch3 registry blocks
are [0][1] RPC-CALL content blocks (handles NodeSummary=232, SiegeSummary=233, UpdateGroup=300, EAC=369; Actionbar=213 pre-existing);
the pd986 pair is the RECORD grammar - [17-bit type+flags header (constant low byte 01100001; the r36c 18-bit string was off-by-one,
bit 17 = the handle's first bit)][SIP export handle][SIP window][window] with exports 107/106 beside StoragePayload=108. THE
NODESUMMARY VALUE LAW = 429 b: the client's LIVE FAoCNodeSummary is 17 net fields - the SDK dump (10) is STALE - [has][Node i64]
[Layout i64][NodeLevel i32][Culture u4][3x cnt16][A i64][I i32][B i64][3x u8][2x cnt16]; unowned constants Layout=0 Level=0 all
counts 0 A=0 I=0 B=MAX_int64 b=0,0,0 (triple-verified: fixture arithmetic + v81d fn=119588 narration + v81c RPCRET registers
(p2=0x900000000 = the Culture=9 half)). THE ARRAY-PARAM LAW: [has 1][count u16][elements], NO trailer (both pd986 windows decode
dead-exact to the last readable bit: 1 war Vhalgadim/Joeva 4-0, 4 orgs). CHANNEL CORRECTION pre-wiring: the v81c 'last RECV before
bracket' column is the PRECEDING ch3 bunch, not the archive's own channel - the oracle pins pd986 at the PAWN channel ch19 (the
record grammar on a plain ch19 bunch is live-proven via the pre-r101 pd985 dispatch); UpdateGroup PARKED (483 b NOT all-zero,
marker bits, no symptom - pin stands). THE NODE SET = the genuine plain17 triple (p0 registers 0x5429E89C7DCF02C6/0x5429E57211280029/
0x5429E89C7ABB0012, dbc: Verra_RVR_Dungeon_BefallenForge + its cluster refs) - empty summaries (uninhabited = state, not fiction).
IMPLEMENTED (DEFAULT OFF): World/WorldStateRegistry.cs (seeds + the two value writers) + Protocol/Emit/WorldStateRpcEmitter.cs
(WriteNodeSummaries x3 via WriteRpcBlock; WriteWarRecords with the fixture headers replicated per position as framing constants
10374/12678); PcPostInitWindowEmitter.Build(block, baseSeq, worldStateNodes) appends ONE plain ch3 bunch after the actionbar
trailer (the plain17 position); PawnPostInitDeltaEmitter.Build(baseSeq, worldStateWar) replaces the empty r101 track with ONE
plain ch19 bunch (the pd986 position) + the ch19 counter seed hygiene; sequencer reads the master + sub-flags and marks
NODES=/WAR/ORG=GENERATIVE r108; CommandLineArgs += AOC_WORLD_STATE_FIDELITY/_NODES/_WAR; stamp r108. Provenance: zero captured
bits added (the pushes are generated; captured ledger stays 0). Tests: WorldStateFidelityTests 7/7 (node/war read-back per the
law, exact tiling, gate-OFF parity both tracks, fragment-cap 1419/100 << 7616, G5 captured=0 pins). Suite: GameServer.Tests
684 passed/5 skipped (+16 this program: 9 law probe + 7 fidelity), DocTests 9/9, Protocol 154, Services 45, Store 6, Tether 19;
the one Aoc.Server.Tests failure = the pre-existing live-only ClearTextGrpcTests (needs :5001). NEXT = F2 (user):
docs/RUNBOOK-batch-r108.md - master gate ON, MEASURE the loop/NodeAudio/PVP deltas vs AOC-r107p-tag-fix.log, partial flip
allowed per sub-flag (the record headers are the expected-most-suspect; the 9 flag-bit semantics = the banked IDA sub-job).

### 2026-11-28 - round 108b (F2 RUN = PARTIAL: the NODES half LIVE-GOOD, the WAR half FATAL (record-header framing) - _WAR default FLIPPED OFF; nodes-only re-run owed)

THE USER'S r108 RUN (stamp r108, AOC_WORLD_STATE_FIDELITY=1, log ClientLogs/AOC.log 2026-11-28 05:45): the client FAILED back to
character select - ConnectionLost. THE LOG BISECTS IT CLEANLY IN ONE RUN: (a) THE NODES ARE GOOD - the ch3 node bunch (seq 966,
"Size 5.8+177.4" = the 3 x 473b = 1419b) processed and the client fired the FULL NodeSummary param command-tree (AddPropertyCmd
AoCNodeSummary:AvailableWars/TimeUntilNextMaintenance/NextMayorMessageEditTime/WarDeclarationChargesOnCooldown, AoCNodeSummaryPlot:
Plot/Building/BuildingTimeEnd/InProgressExpansionId/ExpansionProjectTimeEnd, AoCNodeResourceContribution:Resource, RelicInstance:*)
- the EXACT signature family the v81c fixture table lists for the genuine node pushes; ZERO errors on ch3 anywhere in the run.
(b) THE WAR BUNCH IS THE KILLER - ch19 seq 970 ("Size 5.8+12.5" = the 100b pair, framing parsed) died with UActorChannel::
ReceivedBunch: ReadContentBlockPayload FAILED. Bunch.IsError() == TRUE. Closing connection (RepObj PlayerPawn_C, Channel 19),
then the reliable-retransmit corrupted-packet cascade (seq 946/947 reread - the BitsLeft=513 line is the PRE-EXISTING baseline
residual family: identical 6 corrupt-partials in AOC-r107p-tag-fix.log, NOT r108-caused). So the ch19 RECORD header law is wrong
for our emission: the r31-era live proof covered the REPLAYED fixture bytes; a re-encode with the fixture headers but different
window sizes (ours 17b vs the fixture's 633/793b) does NOT frame. OFFLINE SAMPLE TABLE (the law probe's 17b+SIP+SIP+window tiling,
3 records): hdr 10374 (export 107, window 633), 12678 (106, 793), 82022 (108, 5109 - pd985, the ONE extra sample; its low byte is
01100110, NOT the 01100001 constant - even the "type byte" varies). Shared wire bits {1,2}; the rest content/size-dependent.
LEADING HYPOTHESIS (unproven - tiling is necessary-not-sufficient): the header packs a size/flag the client re-derives. THE DIG:
the reader is the UE5 FObjectReplicator content-block dispatcher sub_4230D50 (HDR log site 0x4231CAB, HDR-ENUM 0x423189D per
Debugging/x64_breakpoints.csv) - EngineNetVer>=6-gated branch, 9KB/471 blocks; cracking the field order needs a LIVE v81d-style
register trace, not blind static reading. SHIPPED r108b: _WAR default FALSE (sequencer + host comments + stamp r108b; the emitter
header rewritten: fix = CRACKED law, never replayed bytes), _NODES stays default-ON under the master; tests re-green 16/16
(WorldState* only; full suite owed with the re-run). NEXT = r108b NODES-ONLY RUN (user, same runbook): world entry + MEASURE the
node deltas (ServerRequestNodeSummary loop volume, NodeAudio x3, minimap catalogue, PVP 1) vs AOC-r107p-tag-fix.log -> the nodes
fidelity verdict; the war half joins when the header law lands.

### 2026-11-28 - round 108c (the r108b NODES-ONLY RUN LIVE PASSED -> the ch3 node summaries FLIPPED DEFAULT ON; the loop-silencing hypothesis CLOSED as REFUTED)

THE USER'S r108b RUN (stamp r108b, AOC_WORLD_STATE_FIDELITY=1, war off by default, log ClientLogs/AOC.log 2026-11-28 22:39): the
client ENTERED THE WORLD and "performed as expected" (user) - 5 x ServerTriggerAbility casts, stable session, 6811 log lines vs
the 6780 baseline. THE MEASURED TABLE vs AOC-r107p-tag-fix.log (the runbook's ask): ReadContentBlockPayload FAILED /
ConnectionLost = 0/0 (the r108 fatal GONE); corrupted-packet + Corrupt-partial lines 6/6 = the identical baseline family (same
spacing pattern); ServerRequestNodeSummary 49 vs 49 and ServerRequestCurrentSiegeSummary 49 vs 49 - THE REQUEST LOOPS DO NOT DROP:
the PLAN §3 "unsolicited world-entry summaries silence the loops" hypothesis is CLOSED AS REFUTED (the loop is a refresh cadence,
not an unsatisfied-request retry); NodeAudio ZOI 2 vs 2 (unchanged - wants something beyond node summaries, banked); PVP 1 vs 1;
minimap icon-catalogue 1 vs 1. THE ONLY DELTA IS THE GOOD ONE: AddPropertyCmd AoCNodeSummary/AoCNodeSummaryPlot/RelicInstance
registrations 0 -> 11 - the client parsed our three node RPC calls and built the param command-tree = THE NODE DATA IS LIVE IN
THE CLIENT'S REGISTRY. ERROR PROFILE = BASELINE ON EVERY METRIC -> per the r70 flip-policy cycle the nodes push EARNED ITS KEEP.

SHIPPED r108c: AOC_WORLD_STATE_FIDELITY master default FLIPPED TRUE (sequencer + host comment + stamp r108c; =0 restores the
byte-identical sparse baseline), _WAR stays default FALSE. Full suite after the flip: GameServer.Tests 684 passed / 5 skipped
baseline, DocTests 9/9, all projects green (the lone failure = the known live-only ClearTextGrpcTests). The default path now
carries THREE ch3 post-init pushes: storage trio + actionbar law-form + node summaries (14 bunches).

OPEN (this program): the WAR half = the banked live-trace dig (the 17-bit record header field order; sub_4230D50 HDR-ENUM
0x423189D; 3-sample table hdr 10374/h107/w633, 12678/h106/w793, 82022/h108/w5109) -> then WriteWarRecords fix + _WAR run.
The NodeAudio/ZOI and the siege-loop volume are NOT node-summary problems (measured unchanged) - they join the generic "needs
genuine siege/registry depth" backlog, not blockers.

### 2026-11-28 - round 109 (TRACE INSTRUMENT for the 17-bit record-header law: the genuine-vs-generative CONTROL PAIR ships behind AOC_TRACE_WAR_CONTROL; the genuine servers are retired - Bundle B DEAD)

THE USER CLOSED THE GENUINE-SERVER DOOR (2026-11-28: "shutdown ... never be an option"): every banked "needs a genuine capture" item now resolves to
EXISTING FIXTURES + TRACING THE CLIENT AGAINST OUR EMULATOR. For the r108 war-half blocker that becomes BUNDLE A (one x64dbg session, our server):
the host rides the GENUINE pd986 record pair as a plain ch19 bunch IMMEDIATELY BEFORE our generative pair, so the client's content-block dispatcher
logs a clean genuine read and our FATAL re-encode BACK-TO-BACK - the per-block diff IS the header law (hdr samples 10374/h107/w633, 12678/h106/w793).

SHIPPED r109 (stamp r109, NO default-path behavior change): `Protocol/Emit/TraceWarControl.cs` (external control-file loader, format magic 'AWC1'+ver+totalBits+packed
bits; a load failure LOGS and continues - a trace instrument never breaks a session) + `PawnPostInitDeltaEmitter.Build(.., traceControl)` (control bunch FIRST at
baseSeq, generative second; control-only legal = arbitrates the BUNCH FORM before the record bits; control bits accounted CAPTURED - honest ledger) + sequencer wiring
on the VALUE-arg `AOC_TRACE_WAR_CONTROL=<path>` + the generated file Debugging/trace/war_control_records.bin (201B = 12B header + the 1508-bit pd986 slice, extracted
OPT-IN from the test oracle by WorldStateTraceControlTests with AOC_TRACE_WAR_GEN=1 - production STILL embeds zero captured bytes, G5 intact).
Tests: WorldStateTraceControlTests 7/7 (slice = oracle verbatim, two-record walk h107/633 + h106/793 dead-exact, loader rejects bad magic/missing file, control-first
ordering + seqs 900/901, trace-absent = the r108 bytes bit-identical, provenance honesty). Runbook + BP set: docs/RUNBOOK-trace-bundle-A.md (HDR 0x4231CAB, HDR-ENUM
0x423189D + Pos extension, NodeAudio guid-dump site - IDA-sourced; the x64dbg set ships as
Debugging/x64_bp_setup_r109_war_control_trace.dd64 (r107n/o JSON schema, 4 BPs, oldbytes IDB-verified; per the trace-capture discipline the
exact dd64 that produces the log gets archived with it). OWED: the user's trace session -> crack the law -> WriteWarRecords fix -> _WAR re-arm run.

### 2026-11-28 - round 109c (TRACE RUN 1: the CONTROL pair PARSED CLEAN on our wire; the generative pair never sent = wsWar gate bug, FIXED; the v81-era HDR-ENUM sites are DEAD - instrument RELOCATED to the true content-block path)

THE USER'S r109 SESSION (ClientLogs/x64dbg_TraceExecLogger_r109_war_control_trace.txt + the client's DebugString mirror + the host console). THREE VERDICTS:
(1) THE CONTROL IS LIVE-GOOD: the client Received ch19 Seq 128 "Size 5.8+188.5" (1508b), registered AddPropertyCmd WarDisplayData:WarRecordID/DeclaringOrgScore/
TargetOrgScore = the genuine record pair PARSED with its real war element, ZERO errors, the session ALIVE 60 s+ (ch14/ch114 opened, gameplay RPCs flowing). The
BUNCH FORM is PROVEN on our wire: records ride a standalone plain bunch fine, NO partial-window context needed, the fixture realm references harmless.
(2) THE GENERATIVE PAIR NEVER REACHED THE WIRE (no ch19 Seq 129 HDR line anywhere in 11.5k trace lines): MY GATE BUG - the pawn block read the master flag with
r108b's explicit `false` default while r108c had flipped the ch3 read to `true`, so `_WAR=1` WITHOUT the master no-oped (my r109 runbook told the run to set only
_WAR). FIXED r109c: master default-true in the pawn block, `_WAR=1` stand-alone effective, master=0 still kills all; stamp r109c; the "2 bunches" console marker
is now the fix's proof point. (3) THE v81-era sub_4230D50 SITES ARE DEAD BRANCHES: HDRBEG 0x4231897 / HDRENUM 0x423189D fired ZERO times (grep across ALL archived
traces: the old HDR-ENUM never fired in any run); sub_4230D50 is not the actor-channel content-block loop. The HDR line 0x4231CAB fired 75x and stays.

THE RELOCATION (direct IDA after the run): the real path is UActorChannel::ReceivedBunch sub_3F2A2A0 (holds the r108 fatal strings) -> ReadContentBlockPayload
sub_3F2DA40 -> ReadContentBlockHeader sub_3F2C340 (same function as the "NewObject with empty name..." string). Reader = 2nd arg (rbx in sub_3F2DA40):
[+0x90] buffer, [+0xA0] total bits, [+0xA8] bit pos, [+0x29] error flags. THE LEADING NEW HYPOTHESIS FROM THE DECOMPILE: per block the header reads TWO bits
(v9, v15) and with v15=1 - exactly our fixture's `01` start - returns EARLY (channel object); the caller then reads ONE SerializeInt ([vf+0x198]) =
NumPayloadBits and hands the N-bit window to sub_14F5CB0. So the true law is plausibly block = [0][1][SerializeInt N][N-bit RPC payload] and our "17-bit header"
wrote 15 EXTRA BITS before the size int = the r108 death; our decoded "SIP export handle 107/106" lives INSIDE the payload (the function ref read by sub_14F5CB0).
THE r109c RE-RUN CONFIRMS OR KILLS IT: new instrument Debugging/x64_bp_setup_r109c_war_control.dd64 = HDR + HDRPOS 0x3F2DA69 (pre-header pos) + HDRRET 0x3F2DA6E
(post-header pos + resolved object + Err byte) + PBITS 0x3F2DB60 (the reader's N + pos) + NA2 0x5F9086F (NodeAudio helper CALL SITE: rcx=ZOI, rdx=&stack FVector -
the run-1 component derefs printed ??? once, the stack form is safe). Expect: control triple tiles (block2 HDRPOS = block1+674), generative N = garbage, then the
death. N-encoding (UE bitwise SerializeInt modes vs our byte-wise SIP) decodes offline BY SCRIPT. If confirmed: WriteWarRecords -> [0][1][N][payload], the
RecordHeaderA/B fixture constants get DELETED. NodeAudio mechanism stays as the r109 dig found it (position -> AOI grid -> guid OUTPUT); the NA2 lines give the
WHERE. Gates: build green + WorldState suite 23/23 after the gate fix.

### 2026-11-28 - round 110 (THE ch19 RECORD LAW CRACKED OFFLINE + WriteWarRecords SHIPPED LAW-FORM - no third trace; _WAR still DEFAULT OFF pending the validation run)

THE r109c RE-RUN IN (ClientLogs/x64dbg_TraceExecLogger_r109c_war_control.txt): BOTH ch19 bunches rode the wire (Seq 783 control Pos/Total 1678 = 1508+170; Seq 784 generative 270 = 100+170) - the gate fix WORKED, the control parsed clean again, and the client died AT THE GENERATIVE BUNCH as expected (back to character select; the client didn't make it to the gameworld). The dd64 Pos/N/Err lines ALL printed ??? - x64dbg EXPRESSION-STYLE bug (h-suffix hex + qword: prefixes unsupported; only the CSV-proven {d:...[reg+0x..]} / {d:dword:...} forms work; banked in memory for the next dd64). NO third trace was spent: THE LAW LANDED OFFLINE.

THE CRACK (scratch tiling harness + bit-aligned search for the two RPC-name string anchors; UNIQUE solution):
    record = [bit 0][bit 1][SIP N][handle: SerializeInt max 128 = fixed 7 bits][SIP paramBits][paramBits params]
    N = 7 + sipBytes(paramBits)*8 + paramBits
Fixture: block1 N=656 = 7+16+633 (h107 ClientReceiveRequestedActiveWars), block2 N=816 = 7+16+793 (h106 ClientReceiveOrgWarStats) - both anchors agree at the same relative offsets and the tiling is unique inside the 1508b span. Fully consistent with the r109c IDA relocation: sub_3F2DA40 reads the TWO header bits (bit1=1 -> early channel-object return), then the N SerializeInt, then sub_14F5CB0 consumes [7-bit function ref][SIP paramBits][params].
THE ARTIFACT EXPLAINED: the old 17-bit "header" consumed bits 0..16 = [0][1] + the first 15 bits of the N-SIP; the old "constant type byte 01100001" = [0][1] + N=656 SIP byte0 (0x21) low six ("01"+"100001"); since 17+8 == 2+16+7 the artifact decoder landed on the SAME handle/paramBits offsets and tiled FIXTURE bytes perfectly - it broke only when our writer COPIED the fixture headers over 17-bit empty params (garbage N -> overrun -> BunchIsError -> the r108 fatal).

SHIPPED (stamp r110): WorldStateRpcEmitter.WriteWarRecords builds the law form from OUR params (N computed, never copied); RecordHeaderA/B DELETED; WarRecordPairBits 100 -> 84 (empty [has 1][count u16 0] -> N=32 -> 1-byte SIPs). TESTS: WorldStateFidelityTests ReadRecord now ASSERTS the N-relation + exact framing (2 x 42 tiling); new RecordLaw_Reproduces_The_Fixture_N_Anchors pins 656/816 + the artifact math; WorldStateLawProbeTests.Pawn_Tail_986_Carries_Wars_And_OrgStats reads the fixture with the TRUE LAW first (N 656/816, h107/106, paramBits 633/793, tiling 674/1508 exact) keeping the artifact decode as a cross-check. WorldState suite 24/24; sequencer marker now WAR/ORG=GENERATIVE-LAW r110.
NEXT: the user VALIDATION RUN - fresh console, ONLY AOC_WORLD_STATE_FIDELITY_WAR=1 (no trace flags); stamp r110 + the "1 bunch ... GENERATIVE-LAW r110" line confirm; EXPECT survival through the war bunch + world entry. PASS -> flip per policy (r110b); FAIL -> the remaining suspect is the N-field coding itself (UE bitwise SerializeInt vs our byte-wise SIP) and one corrected-style dd64 run settles it.



### 2026-11-29 - round 110b (THE r110 VALIDATION RUN LIVE PASSED -> _WAR FLIPPED DEFAULT ON; WORLD-STATE FIDELITY COMPLETE - nodes + war/org ALL baseline)

THE USER RUN (fresh console, ONLY `AOC_WORLD_STATE_FIDELITY_WAR=1`, stamp r110): "the client made it into the world in the expected state." THE CLIENT LOG CONFIRMS CONSUMPTION: `AddPropertyCmd` WarDisplayData:WarRecordID / DeclaringOrgScore / TargetOrgScore registered (frame 499, 01:52:25Z) - the client's OWN RPC-param deserializer walked our law-form records (the identical signature the genuine CONTROL pair produced in the r109 trace); the player then sent `ServerGetAllOrgWarStats` in-world (frame 365 @ 01:52:59Z). ZERO `ReadContentBlockPayload FAILED`, ZERO `BunchIsError`, ZERO `ConnectionLost` (the r108 fatal line is GONE); error profile = baseline (BitsLeft 6 / corrupted 7 / PVP 2 - all pre-existing families). FLIP (stamp r110b): the sequencer `_WAR` read default `false` -> `true` (the emitter's own `worldStateWar` param stays false - callers opt in; the gate lives in the sequencer); `=0` restores the no-war-push baseline. Comments + enum doc refreshed (the dead sub_4230D50/HDR-ENUM theory text swept out of the production path; the trace instrument stays kept-for-re-use, closed). Gates: full suite re-run with this round. THE WORLD-STATE FIDELITY PROGRAM IS NOW COMPLETE ON ITS B-MINIMAL SCOPE: ch3 node summaries (r108c) + ch19 war/org law-form records (r110b) DEFAULT ON, zero captured bits; OPEN LEFTOVERS unchanged: UpdateGroup parked (483b), NodeAudio = ch14 streaming-depth backlog, siege loops = refresh cadence (refuted).

### 2026-11-29 - round 111 (GAMEPLAY REPLY G2-1+G2-2 SHIPPED gate-OFF: the ch77 design-actor mint registry + the GENERATIVE identity window)

THE USER SIGNED OFF content model (b) 2026-11-29 (identity window + per-cast stat deltas; 958/map
sparse-omitted). G2-1: `src/Aoc.GameServer/World/GameplayActorRegistry.cs` - the design-actor +
six-component MINT TABLE (player-block slots +26..+38 in `NetGuidAllocator`, our ServerId +
`RandomHash` randomizers - never the genuine 60|0x6EE87EE4 family, checksums 0 = the skip
sentinel (M6->r17 law, PLAN S4 Q-CHECK CLOSED), pawn-CDO archetype in the static 0|0 form the
r59/r63 run PROVED on ch77) + `GameplayActorRegistryTests` 4/4 (slot discipline / mint law /
checksum law / export-section writer-reader round-trip). G2-2:
`src/Aoc.GameServer/Protocol/Emit/GameplayActorEmitter.cs` - the TWO-BUNCH r58b-v4 window on ch77
(INIT = control+open+partial-initial+PME, content = the export section ONLY; CLOSER =
partial-final, SNA (actor/archetype/level + the pawn-shaped transform tail) + the 9-bit A1
actor-root empty changelist + six component blocks (5 stably + Stats dynamic, all SIP(0) =
identity only); wiring rides AFTER the ch3/ch19 post-init tracks, seqs via
`NextReliableChSeq(77)`, marker `ch77 design-actor window GENERATIVE r111`; gate
`AOC_CH77_GENERATIVE` DEFAULT OFF). OFFLINE ARBITRATION (`GameplayActorEmitterTests` 3/3): the
artifact walks with the PRODUCTION readers - both headers flag-exact (51/49 bits, the same
sizes as the genuine 954/955), export section consumed EXACTLY, SNA + 7-block walk ends EXACTLY
at the bunch end, fragment cap held. NEW READER LAW PINNED: client-model walks need
`ContentBlockReader.ReadBlock(forceUnconditionalGuid: true)` (raw-128 `SerializeObject` =
sub_141E960) - the default SIP-peek heuristic desyncs on our own raw-128 streams (same symptom
family as Q2's fixture-walk stop). Provenance region `ch77-gameplay-actor` (100% generated).
Suite: GameServer 706/711 0-fail (+7 new), DocTests 9/9, lone red = the known live-only
ClearTextGrpc baseline. LIVE A/B OWED: `docs/RUNBOOK-batch-r111.md` (stamp r111 +
`AOC_CH77_GENERATIVE=1`; PASS = world entry + zero NetChecksumMismatch/ReadContentBlockPayload/
BunchIsError/ConnectionLost + the server marker, profile = baseline). Next on a PASS: G2-3 the
per-cast 602 FastArray deltas off the live ServerTriggerAbility detector (128-bit element law,
design-row keys), same gate.


### 2026-11-29 - round 111c (r111 LIVE A/B: WINDOW PERFECT + GHOST PAWN -> THE GHOST LAW + CLASS-REVEAL RUN OWED)

THE USER RUN (stamp r111, `AOC_CH77_GENERATIVE=1`, `ClientLogs/AOC.log` 2026-11-29 23:10): world entry
in the expected state AND the window did its job end to end - INIT logged `Received New partial bunch.
It only contained NetGUIDs` (the genuine signature), closer `Completed Partial Bunch ... Total: 1533`
(our exact emitted size), `SerializeNewActor END` + replicator, ALL SIX components resolved by real
class name (AlignmentComponent / CharacterSecondaryInfo / PlayerInfo / PlayerCombatInfo /
AoCAbilityComponent / AoCStatsComponent); checksum-0 PASS, stably-form PASS; ZERO ch77 errors (the six
`Bunch.IsError()` lines = the baseline ch3/ch19 residual, count-identical to AOC-r107p-tag-fix.log).
G2-2 = LIVE-VERIFIED-GOOD on the identity half. THE ARTIFACT: a visible second pawn (unarmored, tag
'Player', class readout mage/elementalist) - OUR design actor rendered by the pawn-CDO archetype.
THE GHOST LAW (forensics banked in PLAN S2.5-S2.6): the genuine archetype 0x1CB486316E8BBB21|0|0 is a
client-known STATIC /Script class - 11 actor SNAs in the July capture share it (objects 560/586/750/802/
828/880/3376/3402/3428/3454/3610, family 60|0x6EE87EE4, all Verra PersistentLevel, normal coords) and
NO path registration for it exists anywhere in replay_data.bin -> the client already knows the class;
invisibility = a bare C++ character CDO (no skeletal-mesh asset). The SDK puts the six component members
on C++ BaseCharacter (PlayerCharacter inherits) -> the two candidates. R111C SHIPPED (same gate):
(1) the design actor spawns +200,000 Z (2 km above the spawn point; no movement stream -> stands still);
(2) the INIT export section grew 6 -> 9 with the CLASS-REVEAL trio (module entry + PlayerCharacter +
BaseCharacter leaves, NoLoad chain form = the live-harmless r61 LevelingComponent precedent) - the
client's RegisterNetGUIDFromPath_Client LOGS its own deterministic ObjectId per path (the r41
ResourceStorage reveal pattern; the mint mixer is NOT cracked - CityHash64/FNV-1a/Murmur64A/xxHash64/
crc32c all refuted against the known pairs, IDA sub_427EF30 chain too deep). TESTS UPDATED 7/7 (INIT
9-withPath export order pin + Z-offset pin). THE r111c RUN IS OWED (runbook 'r111c run' section):
grep RegisterNetGUIDFromPath for the two leaf mints; match == 2068425675736070945 (0x1CB486316E8BBB21)
-> r111d flips GameplayActorRegistry.ArchetypeGuid to the revealed class (named client-known constant,
like ResourceStorageBind.ClientClassObjId), keeps the reveal chain, optionally restores near-spawn
coords, then G2-3. NO match -> the pair still maps candidate->mint; next candidates off the SDK dump.


### 2026-11-30 - round 111d (r111c RUN: ECHO LAW + Q9 CLOSED via the GENUINE LOG -> archetype flip to meshless BaseCharacter, RUN OWED)

THE USER RUN (stamp r111c, `AOC_CH77_GENERATIVE=1`): "client behavior was consistent with the
expected 'normal' state" - profile = baseline (ZERO fatal families; the 6 `Bunch.IsError` = known
residual; ch77 closer `Completed Partial Bunch ... Total: 1533` again). THE REVEAL DATA (the log
lines we shipped the trio for): `PlayerCharacter` -> ObjectId 5884483732493103361 and
`BaseCharacter` -> 5884483732493103362, OuterGUID 5139539887107604481 - ALL THREE are OUR OWN
declared constants (`0x51A9E2C701D0F101/F102`; `SpawnEmitters.GameSystemsPluginModuleObj` =
"GSPL"+1). THE ECHO LAW: the client registers a not-yet-known path under the SERVER-DECLARED
ObjectId verbatim; there is NO client-side mint mixer - the r41-era "client mints" all trace to
values WE declared or the splice-era genuine streams (second module value 158953490572197689 =
`AssetStrings.GmCommandOuter`; `ResourceStorageBind.ClientClassObjId` 11144499416456600109 =
captured-header constant; the r107p log's "pre-echo" registrations = our own ch3 warm-up first).
Capability unlocked: WE mint any client-loadable path at any ObjectId. Q9 CLOSED a DIFFERENT way:
`ClientLogs/AOC_replay.log` (2026-10-09 genuine session, frame 543) registers
`2068425675736070945 | 0 | 0 = Default__Node_Villager_F_C` (outer 10364690816643129101 = the asset
package) then loads `Node_Villager_F_C /Game/DesignAssets/Population/NPC/PCRaces/Node/Filler/
Node_Villager_F.Default__Node_Villager_F_C` - the genuine ch77 "design actors" are POPULATION-NPC
villager Blueprint instances (visible fillers; the July capture just missed their export bunch).
The emulator deliberately does NOT copy that: r111d flips `GameplayActorRegistry.ArchetypeGuid` to
`BaseCharacterClassObjId` (0x51A9E2C701D0F102|0|0 - the meshless C++ class whose CDO carries no
skeletal-mesh asset and which declares the six component members; registered by the INIT trio,
r61 ordering, echo-proven by this very run), restores GROUND coords (2 km mitigation retired), and
renames the trio to `BuildClassRegistrationExports` (LOAD-BEARING - never renumber). Marker
`GENERATIVE r111d`. Tests 7/7 updated (archetype pin + static form + registration-coverage pin +
ground-Z pin). Fallback if `Unresolved Archetype`/`Failed to load path name`: one-line revert to
`PawnArchetypeObj` + re-apply the altitude. THE r111d RUN OWED (runbook): decisive positive grep =
`SerializeNewActor END ... Channel: 77` must say `BaseCharacter_<n>` (r111/r111c said
`PlayerPawn_C_...`); decisive visual = no entity beside the avatar. Then G2-3.


### 2026-11-30 - round 111e (r111d LIVE CRASH -> minidump ROOT-CAUSE -> REVERT to the r111c-PROVEN geometry; CONFIRMATION RUN OWED)

THE USER RUN (stamp r111d, BaseCharacter archetype + ground coords): "game client crashed completely
when trying to enter the gameworld." MINIDUMP TRIAGE (new tools `Debugging/mp_triage.py` +
`Debugging/mp_stack.py` on the Sentry dump `%LOCALAPPDATA%/AOC/.sentry-native/reports/de274fcc-...dmp`):
`EXCEPTION_ACCESS_VIOLATION_READ` of `0xFFFFFFFFFFFFFFFF` at `AOCClient-Win64-Shipping.exe+0x269B8DE`
inside `sub_269B8C0` (component/render-init: reads `this + 0x1A8`/`this + 0x1B8`, 360-degree angle
wrapping, tail-calls `sub_3EB1F10`) with a GARBAGE `this`; the client log shows the ch77 INIT+closer
parsed AND `InternalLoadObject loaded Class /Script/GameSystemsPlugin.BaseCharacter from NetGUID
5884483732493103362|0|0` - the ECHO-LAW registration RESOLVED (PLAN S2.7 mechanism SOUND) - but
`SerializeNewActor END` NEVER printed: death INSIDE actor construction. TWO LAWS BANKED (PLAN S2.8):
(1) BARE-C-CHARACTER-NETSPAWN LAW - the genuine only net-spawns BLUEPRINT classes (all 11 ch77 actors:
villager BP CDO); raw native classes lack what the construction/render-init path assumes -> raw-C++
invisibility route DEAD (a BP route = eager /Game asset loads = r42/r45 territory, not worth it).
(2) STABLY-NAMED BINDING LAW - the six component blocks (bStablyNamed=1, no class on the wire) bind to
the OWNER CLASS'S CDO subobjects by name -> the host must be BaseCharacter-derived regardless. r111e
SHIPPED = exact r111c geometry restored: `ArchetypeGuid` -> pawn CDO, `GhostAltitudeOffset` re-applied
(2 km), scale back to (1,1,1), INIT export section back to the 6 minted components (the class-
registration trio removed - no longer load-bearing; the ECHO-LAW findings stay banked). ZERO-SCALE
mesh-killer considered + DEFERRED (unverified; engine transform math divides by scale; the altitude
already delivers the user-verified 'normal state'). Tests 7/7 updated (6-export INIT pin, pawn-CDO
archetype pin, altitude + scale-1 geometry pins); GameServer 706/711 0-fail, DocTests 9/9 (learned:
backticked slashy offset tokens trip the DocTests path-token scanner - separate the slashes). THE
r111e CONFIRMATION RUN OWED (stamp r111e; expect = r111c result: world entry clean, marker
`GENERATIVE r111e`, `SerializeNewActor END ... Channel: 77` says `PlayerPawn_C_*` again). On a PASS:
G2-3 (component-GUID-targeted deltas - archetype-independent, this detour does not block it).

LIVE VERDICT (user run 2026-11-30, stamp r111e): PASSED - "client behavior was consistent with the expected 'normal'
state." Log proof: ZERO crash/fatal families (Screenshot/ConnectionLost/NetChecksumMismatch/ReadContentBlockPayload/
Unresolved Archetype all 0), Bunch.IsError 6 = baseline residual, ch77 `Completed Partial Bunch ... Total: 1533`, and
`SerializeNewActor END ... Channel: 77` = `PlayerPawn_C_2147474099` at our design-actor mint 16777242|60 (the client
names the instance after the archetype class - the construct-proven pawn CDO). **G2-2 identity half CLOSED-STABLE.**
Next = G2-3 (the deltas), first step the offline Q2 walk of the 602 block prefix from the fixture anchors.

### 2026-11-30 - round 111f (G2-3: THE 602 DELTA LAW - Q2 CLOSED + THE PER-CAST PULSE EMITTER SHIPPED gate-OFF; LIVE RUN OWED)

- Q2 WALK CLOSED (offline, fixture only; pinned by the 8th Ch77GameplayReplyLawTests test
  Payload_of_the_602_block_is_the_r90_property_stream_to_the_block_end). The mystery 22-bit prefix
  = the r90 Stats property-stream ENTRY FRAMING: the 602 block ([hasRep 0][isActor 0][raw-128
  602][stably 1][SIP 1563] @3095) carries [SerializeInt(handle,24)][SIP(windowBits)][window] per
  entry with NO terminator - handle 6 -> window 3263..4544 (the pinned 9 ops), handle 10 -> window
  4564..4805 FLUSH with the block end. The '261-bit tail' = the h10 special-member entry (112-bit
  element; its record decodes to 0x5429E401E1D60000 = r90's OWN captured h10 key - independent
  confirmation of the bit model). WINDOW FORM = [1b=1][u32 alloc][u32 0][u32 0][u32 changed] +
  changed x [u32 key][u64 design-record][f32 value]; the 1b is LEADING (the dword alignment -
  alloc @3264, ops @3392 - forces it; r90's 'trailing delta-kind bit' is the shift-equivalent
  reading of the SAME 129-bit header, so the shipped ch19 wire stays byte-identical either way -
  ch19 untouched; only FRESH windows must place the bit first). Client cross-check (AOCClient IDB:
  IntrepidRepKeyComponent wrapper readers, stats instantiation sub_5C59110 + foliage template
  cousin sub_33CD100): four u32 header fields bounded by GetMaxNumberOfAllowedChangesPerUpdate
  cvars, ops consumed to the SIP window end (r90 exhaustion law; A/D advisory bookkeeping).
- SHIPPED (gate AOC_CH77_GENERATIVE still DEFAULT OFF): src/Aoc.GameServer/Protocol/Emit/
  GameplayStatDeltaEmitter.cs - ONE plain reliable ch77 bunch per detected cast (the r110-live-
  proven plain-bunch grammar): our OWN StatsComponent block (the closer's mint - one guid one
  client object) + one h6 window = the genuine closer's own APPLY +1.0 (record 0x5429E7C0562F018E,
  key 24) then REMOVE -1.0 (record 0x5429E594439B0079, key 25), alloc bookkeeping 25, changed 2.
  TRANSIENT NET-ZERO PULSE - no fabricated durations, no cooldown authority (PLAN S2.10 semantics;
  the sustained-effect upgrade waits for a genuine sustained record). Wiring: the sequencer arms
  ClientSession.Ch77StatsComponent (the mint triple) when the window is sent; the GameServer
  ServerTriggerAbility detector fires NextReliableChSeq(77) + ReliableDelivery.SendReliable and
  logs '>> ch77 stat-effect pulse GENERATIVE r111f'. BUILD STAMP r111f.
- OFFLINE ARBITRATION: GameplayStatDeltaEmitterTests 3/3 (plain-reliable ch77 header - no open no
  partial; block walk to the EXACT bunch end, forceUnconditionalGuid; stream + window re-parse
  with ZERO slack; net-zero sign-flip pin) + the Q2 law test (walks 3095 -> 4805 EXACT, meets the
  pinned op anchors mid-way); suite GameServer 710/715 0-fail, DocTests 9/9 (Aoc.Server 3/4 = the
  live-only ClearTextGrpc test - needs a running host on 5001, environmental, unchanged).
- NEXT (user run, runbook r111f section): stamp check r111f, AOC_CH77_GENERATIVE=1, world entry,
  2-3 casts. PASS = baseline behavior + ONE pulse console line per cast + ZERO new error families
  (esp. no ReadContentBlockPayload FAILED on ch77, no checksum fatal, Bunch.IsError 6 = baseline).
  Then G2-4 (flip the model-(b) gate default ON + close-out docs).

LIVE VERDICT (user run 2026-11-30, stamp r111f): PLUMBING PASSED / SEMANTICS OVERTURNED - window identical to
r111e, error profile = baseline; every pulse bunch consumed CLEAN client-side (LogNetFastTArray 'Received [25/0]',
first press 'New. ID: 24' + 'New. ID: 25', later presses 'Changed. ID: 24 -> Idx: 0' = idempotent re-assert - the
pulse was EXONERATED as corruption). But QuickWit was castable ONCE, then the action bar froze at max 8 s (the
FIRST round the cooldown UI engaged at all - the ch77 view made casts server-authoritative). The 602 pair = the
closer's SESSION-START STAT SNAPSHOT, not a cast recipe (r104's lesson relived); the frozen sweep is the client's
PREDICTED cooldown awaiting a server Cooldowns entry. Root cause + cracked law + replacement = round 111g / PLAN
S2.11. The stat pulse moved behind AOC_CH77_STAT_PULSE=1 (emitter + law tests kept as diagnostic).

### 2026-11-30 - round 111g (G2-3 Q3 CRACKED: THE COOLDOWNS FAST-ARRAY LAW + THE PER-CAST COOLDOWN REPLY SHIPPED; LIVE RUN OWED)

- ROOT CAUSE (SDK GameSystemsPlugin): UAoCAbilityComponent.Cooldowns (FCooldownInstArray, Net @0x630 - the net
  member right after the live-proven KnownAbilities @0x620) with RepNotifies OnPostReplicatedCooldownAdd/Change/
  Remove; FCooldownInst (0x38) = AbilityGuid i64 @0x10, bCooldownTriggered bool @0x18, InitialCooldown f32 @0x1C,
  CooldownSynchronizedStartTime f64 @0x20, CooldownSynchronizedEndTime f64 @0x28, Charges i32 @0x30;
  bExpiredOnClient @0x34 / EPredictedCooldownState @0x35 = RepSkip, NEVER on the wire. No server entry -> the
  predicted cooldown never resolves -> sweep frozen at max.
- THE DELTA LAW (from the CLIENT'S OWN reader - IDA clones: generic FastArray delta serializer sub_1D43620,
  Cooldowns instantiation sub_59D0030 -> sub_59D6960; log tells 'Received [A/B].' / 'Read NumChanged: %d
  NumDeletes: %d.' / 'New. ID: %d. New Element!' / 'Changed. ID: %d -> Idx: %d'): window = [1b=1][u32 A Max]
  [u32 B][u32 C NumDeletes][u32 D NumChanged] + C x [u32 deletedElementId] (AFTER the four u32s, BEFORE the ops)
  + D x [u32 elementId][element struct] consumed to SIP EXHAUSTION. ElementIds are SERVER-ASSIGNED (client
  MaxAssignedId = max(existing, received); deletes resolve via the client rep-id hash -> OnPreReplicatedCooldown
  Remove). C/D bounded by the GetMaxNumberOfAllowedChangesPerUpdate cvars; any element-layout error stays
  CONTAINED inside the SIP-bounded window (never a stream desync).
- TARGETING: our ch77 600 AbilityComponent. The GENUINE 600 payload is ZERO bits (new closer-walk probe:
  598@2799 h=20 sip=0, 600@2956..3095, 602@3095, 958@4805->6905) -> NO genuine Cooldowns capture EXISTS anywhere
  -> pure law-form emission (G5-clean by construction). Property stream = r90 dialect [SI(ordinal,bound)][SIP]
  [window]; ordinal 4 (KnownAbilities = 3 live-proven via ComponentChainEmitter.AbilityVisitKnownAbilities;
  Cooldowns is the next declared net member); bound 24 = in-bucket (our WriteSerializeInt math matches any
  client bound in (20,36]; v80 builder LIST cnt 0x1E/0x1C suggests 28/30; per-class bounds are REAL - Stats 24,
  958 only 32).
- SHIPPED (gate AOC_CH77_GENERATIVE still DEFAULT OFF): src/Aoc.GameServer/Protocol/Emit/GameplayCooldownReply
  Emitter.cs - per detected ServerTriggerAbility ONE plain reliable ch77 bunch = 600 block + one ADD window:
  element [u32 fresh id][i64 designGuid | u8 Triggered=1 | f32 InitialCooldown 8.0 | f64 start | f64 end |
  i32 Charges=1]; designGuid = predicted + 0x20000100<<32 (prediction law; QuickWit 0x1EF0199DF10F73BC ->
  0x3EF01A9DF10F73BC); times off session epoch Ch77EpochMs (wrong basis = self-reporting artifact: instant-clear
  vs frozen). Expiry REMOVE (C=1 D=0, the elementId) ~8.2 s later from the post-spawn keepalive drain
  (ClientSession: Ch77AbilityComponent armed from the closer mint slot +4, Ch77EpochMs, element counter,
  pending-removals queue under Ch77CooldownLock; chSeqs under _reliableLock). Markers '>> ch77 COOLDOWN ADD
  GENERATIVE r111g' / '>> ch77 cooldown REMOVE GENERATIVE r111g'. BUILD STAMP r111g.
- OFFLINE ARBITRATION: GameplayCooldownReplyEmitterTests 4/4 (prediction law; ADD/REMOVE plain-reliable ch77
  <= 7616; block walk EXACT to bunch end forceUnconditionalGuid; full element re-parse incl. window exhaustion;
  REMOVE walk). Suite GameServer 715 passed/5 skipped/0-fail, DocTests 9/9.
- NEXT (user run, runbook r111g section): stamp check r111g, AOC_CH77_GENERATIVE=1, world entry, QuickWit 3+
  casts spaced a few seconds apart + ~10 s tail. PASS = baseline profile + ONE ADD per cast + ONE REMOVE ~8 s
  later + (UX) the sweep RUNS and QuickWit RECASTABLE after ~8 s. Triage: zero ADD = casts not reaching server;
  consumed-but-stuck = bar binds the POSSESSED PAWN's component -> r111g.2 carrier move (ch19 pawn walk
  dialect); instant-clear/frozen = time basis; FastArray truncation warnings = OrdinalBound bisect 24->28->32;
  element read error = bool width (1-byte assumption). Then G2-4 (flip default ON + close-out docs).

LIVE VERDICT (user run 2026-11-30, stamp r111g, ClientLogs/AOC.log): THE WHOLE MECHANICS CHAIN PROVEN - 'Received: Channel[77]. Seq 73' -> our 600
guid RESOLVED (InternalLoadObject loaded AoCAbilityComponent ...PlayerPawn_C_2147474205.AbilityComponent) -> CreateReplicator -> the window CONSUMED
as a FastArray delta ('Received [8/0].' / 'Read NumChanged: 1 NumDeletes: 0.' / 'New. ID: 1. New Element!') -> the REMOVE arrived at Seq 74 ~9 s
later -> error profile = baseline (ZERO fatal families); the element read error stayed CONTAINED inside the SIP window exactly as modeled. The sweep
still froze; the log named BOTH defects: (a) WRONG ARRAY - 'FastArrayDeltaSerialize for ReplicatedAbilityInfo' + the contained 'NetSerializeStruct:
Reader.IsError()' = handle 4 resolved to ReplicatedActiveAbilities, not Cooldowns; (b) WRONG CARRIER - the cast is SENT FROM PlayerPawn_C_2147479153
.AbilityComponent (the ch19 PAWN component, block+6): the action bar binds the CASTING pawn's component, the ghost's is inert for the UI. Both CLOSED
as laws (PLAN S2.11): HANDLE LAW = CPF_Net decl order sans bReplicates (bIsActive=1, KnownAbilities=2 [v81b cmdIdx 2], Cooldowns=3,
ReplicatedActiveAbilities=4 [live-probed]; reproduces XPTracker 2..6 + r111f 602 h6/h10; the off-by-one source: AbilityVisitKnownAbilities=3 is the
WALK visit-count, not a handle); CARRIER LAW = write the ch19 pawn's component. Round 111h implements both.

### 2026-11-30 - round 111h (G2-3 Q3 LIVE-VERDICT FIXES: HANDLE 3 + DUAL CARRIER ch19-PAWN-PRIMARY; LIVE RUN OWED)

- HANDLE LAW (above): GameplayCooldownReplyEmitter.CooldownsOrdinal 4 -> 3. The r111g handle-4 probe (consumed as ReplicatedAbilityInfo) + the v81b
  cmdIdx 2 for KnownAbilities + the jsonl net-decl order + the XPTracker/r111f anchors all agree.
- CARRIER LAW (above): r111g wrote ONLY the ch77 ghost 600 (read clean, UI inert); the binding component = the ch19 CASTING pawn's AbilityComponent
  (client log: the ServerTriggerAbility sender). r111h DUAL-FIRES every cast: ch19 PRIMARY + ch77 ghost CONTROL - same handle-3 window, same element
  ids (independent per-array id spaces), per-carrier chSeqs; the expiry REMOVE fans out to both from the keepalive drain.
- SHIPPED (gate AOC_CH77_GENERATIVE still DEFAULT OFF): emitter gains a channel parameter + PawnChannel(19); ClientSession.Ch19PawnAbilityComponent =
  (block.AbilityComponent, ServerId, SpawnEmitters.RandomHash) armed beside the ghost triple; NativeConnectSequencer.CooldownCarriers(session) shared
  by the detector fire + the drain; markers '>> ch19 COOLDOWN ADD GENERATIVE r111h' + '>> ch77 COOLDOWN ADD GENERATIVE r111h' (+ the two REMOVE
  forms). Provenance: pawn-carrier bits ledger under ch19-pawn-delta (generated). BUILD STAMP r111h.
- OFFLINE ARBITRATION: GameplayCooldownReplyEmitterTests 6/6 (+ handle-law pin =3/+PawnChannel=19; + pawn ADD/REMOVE plain-reliable ch19 bunches
  walking EXACT to bunch end with the full element re-parse + REMOVE delete-window).
- NEXT (user run, runbook r111h section): stamp check r111h, AOC_CH77_GENERATIVE=1, QuickWit 3+ casts spaced + ~10 s tail. PASS = baseline profile +
  2 ADD lines per cast (ch19 + ch77) + 2 REMOVEs ~8 s later + (UX) the sweep RUNS and QuickWit RECASTABLE after ~8 s; positive client greps:
  'CooldownInst' delta lines (NOT ReplicatedAbilityInfo) + New. ID. Triage: CooldownInst-consumed-but-stuck = predicted-resolution gap (banked ->
  offline trace of OnPostReplicatedCooldownAdd consumers); IsError with CooldownInst = ELEMENT LAYOUT (bool 1-byte vs 1-bit, contained, flip+rerun);
  instant-clear/frozen = TIME BASIS; truncation = OrdinalBound bisect. PASS -> G2-4 flip default ON + close-out (+ trim the unused control carrier).

LIVE VERDICT (user run 2026-11-30, stamp r111h, ClientLogs/AOC.log): HANDLE + CARRIER LAWS CONFIRMED - 'Received: Channel[19]. Seq 107' + ch77
Seq 79, BOTH read 'FastArrayDeltaSerialize for CooldownInst' + 'Received [8/0].' + 'Read NumChanged: 1 NumDeletes: 0.' + 'New. ID: 1. New
Element!' - no FastArray-layer error. The sweep still froze via ONE residual: LogNet Error 'FRepLayout::ReceiveCustomDeltaProperty:
NetDeltaSerialize - Mismatch read. Property: Cooldowns, Object: AoCAbilityComponent' + 'FieldCache->bIncompatible' = the element struct's bit
count was wrong: the reader stopped 7 bits SHORT of our window end = exactly the 8-byte bCooldownTriggered (native bool = 1 BIT in net
serialization); RePlayout rejected the property write (contained - profile = baseline otherwise). THE ELEMENT LAW CLOSED: every numeric is FIXED
RAW width (r90 stat fixture rows pin it: 128-bit op = id32+i64+i32 EXACT, 112-bit h10 = id32+i64+u16 EXACT) - no zero-bit optimizations; bool is
the only variable. The op loop is COUNT-driven (D ops) so surplus bits surface exactly as this Mismatch-read. Round 111i implements the 257-bit
element.

### 2026-12-01 - round 111i (G2-3 Q3 ELEMENT LAW fix: bool = 1 BIT, element 257 / window 418 pinned; LIVE RUN OWED)

- ELEMENT LAW (above): element = i64 designGuid (64) + 1b Triggered + f32 InitialCooldown (32) + f64 SyncStart (64) + f64 SyncEnd (64) + i32
  Charges (32) = 257 bits; 1-op ADD window = 1 + 4x32 + 32 + 257 = 418 bits (pinned). The r111h 'Mismatch read' arithmetic (264-257 = 7) IS the
  proof; the SerializeInt-bucket risk is RETIRED (r111h consumed the property-stream header clean on both carriers).
- SHIPPED (gate AOC_CH77_GENERATIVE still DEFAULT OFF): GameplayCooldownReplyEmitter element write WriteBits(1,8) -> WriteBit(1); markers now
  '>> {ch19|ch77} COOLDOWN ADD/REMOVE GENERATIVE r111i'. BUILD STAMP r111i.
- OFFLINE ARBITRATION: GameplayCooldownReplyEmitterTests 6/6 (bool re-parse 1 bit; explicit 418-bit window pin). Suite GameServer 717/5-skip
  0-fail, DocTests 9/9.
- NEXT (user run, runbook r111i section): stamp check r111i, AOC_CH77_GENERATIVE=1, QuickWit 3+ casts spaced + ~10 s tail. PASS = baseline
  profile + NO 'Mismatch read. Property: Cooldowns' lines + 2 ADDs per cast + 2 REMOVEs ~8 s later + (UX) the sweep RUNS ~8 s and QuickWit
  RECASTABLE. Triage: accepted-but-frozen = TIME BASIS (or the Add-notify consumer trace next); instant-clear = basis the other way; Mismatch
  again = element law still off -> x64dbg trace of the serializer callback; sweep-runs-but-blocked = prediction reconciliation. PASS -> G2-4
  flip default ON + close-out (+ trim the unused control carrier).

### 2026-12-01 - round 111j (G2-3 Q3 payload SEMANTICS: canonical design guid + boot-seconds time basis; LIVE RUN OWED)

- r111i LIVE VERDICT (ELEMENT LAW CONFIRMED above): residual = NEVER cooled. Both root causes read
  straight off the round's server output: (A) confirmed presses arrive carrying
  abilityGuid=0x3EF01A9DF10F73BC (already the design guid) and the detector applied the prediction
  offset AGAIN -> phantom designGuid=0x5EF01B9DF10F73BC (the bar's OnPostReplicatedCooldownAdd
  cannot resolve it = no cooldown ever painted); (B) the sync doubles rode (TickCount64 -
  Ch77EpochMs) near-zero = ancient past in the client's comparison clock -> instant expiry.
  Decisive tell: element 1 (first press, CORRECT guid) still never blocked - six presses inside 8 s.
- LAWS: THE CANONICAL-GUID LAW - the Cooldowns array is keyed by the confirmed DESIGN guid; a
  trigger arrives as the predicted first-press (design - 0x20000100<<32) OR the design itself;
  both map to design; emission GATED on resolution (never fabricate a key; bar-cooldown set =
  {QuickWit} until design cooldown data lands). TIME BASIS (boot-seconds - hypothesis pinned for
  live arbitration): CooldownSynchronized* ride seconds-since-boot (client FPlatformTime::Seconds
  = Windows QPC, same origin as GetTickCount64; client + emulator share the machine) ->
  Environment.TickCount64/1000 absolute.
- SHIPPED (gate AOC_CH77_GENERATIVE still DEFAULT OFF): Abilities.TryGetCooldownDesignGuid
  (World/Abilities.cs); the GameServer detector gates on it + emits the canonical guid;
  boot-seconds basis at the call site; Ch77EpochMs RETIRED (ClientSession + sequencer); markers
  r111j (ADD prints start=/end= for the round read); BUILD STAMP r111j. Wire form + element +
  handle + dual carrier UNCHANGED from the live-proven r111i.
- OFFLINE ARBITRATION: new pin CanonicalGuid_Law_Confirmed_And_Predicted_Triggers_Both_Map_To_
  The_Design_Guid (confirmed idempotent, predicted maps once, phantom + sprint + dodge resolve
  to NOTHING); GameplayCooldownReplyEmitterTests 7/7; suite GameServer 718/5-skip 0-fail.
- NEXT (user run, runbook r111j section): stamp check r111j, AOC_CH77_GENERATIVE=1, QuickWit 3+
  casts spaced + ~10 s tail. PASS = every ADD carries designGuid=0x3EF0... + start/end in the
  thousands (boot-seconds) + the sweep RUNS ~8 s, QuickWit BLOCKED during it, RECASTABLE after.
  Triage: instant-clear again / frozen forever = the boot-seconds domain is wrong -> consumer
  clock trace (IDA/x64dbg); sweep-runs-but-press-during-it-casts = prediction reconciliation.
  PASS -> G2-4 flip default ON + close-out (+ trim the unused control carrier).

### 2026-12-08 - round r120 (G2-4 CLOSED: THE ONE-CLOCK LAW LIVE-PROVEN -> AOC_CH77_GENERATIVE FLIPPED DEFAULT ON; GAMEPLAY REPLY ch77 PROGRAM COMPLETE)

THE r119 LIVE PASS (user run 2026-12-08 00:04 UTC, ClientLogs/AOC.log): GENERATIVE=1 + design cooldown
120 s -> the bar showed a TRUE 2-MINUTE cooldown on Quick Wit. THE DECADE-OLD CLOCK SAGA ENDS: the root
cause of every prior failure was the pushed-clock VALUE SCALE - the genuine stamps everything (h260 x2,
ch6 ord23, the cooldown doubles) with ONE server world-uptime clock, and SharedWorldClock now feeds all
three sites so end - clientNow == duration by construction. Error profile = baseline: 0 fatal families;
the 6 corrupt lines at world entry (frames 202-213, seqs 3570/3573/3577) are the known load-storm/r46
warm-up trio; 45 CooldownInst FastArrayDeltaSerialize reads (casts 00:05:45/00:07:33, last clear 00:09:44).

THE r120 SHIP - G2-4 flip: NativeConnectSequencer gate AOC_CH77_GENERATIVE default false -> true
(kill-switch =0 restores the byte-identical baseline; blast radius = the ch77 identity window + carriers,
r111e CLOSED-STABLE); EFFECTIVE COOLDOWN line prints the resolved GENERATIVE value; stamp r120. Plain run
= server-authoritative cooldowns at the design 8 s. Pins updated in place (EffectiveSettingsLine asserts
GENERATIVE=True with env clean). Suite GameServer 736/5/0, DocTests 9/9 - the whole r111-r120 batch green.

PROGRAM STATE: ch77 GAMEPLAY REPLY CLOSED - G2-1/2 window+identity+echo laws (r111c-e), mechanics chain
+ handle/carrier (r111g-h), the KEY = design AbilityId (r113), the CLOCK (r114-r119, one-clock law), the
FLIP (r120). Backlog (non-blocking, on docs/archive/PLAN - Gameplay Reply ch77.md): real per-spell design
cooldown seconds (currently the server pushes 8 s; the client display is PROVEN to follow the pushed
value), cooldowns for the other bar spells, ch77 stat-delta rows on real gameplay events.

### 2026-12-07 - round r119 (THE ONE-CLOCK LAW: THE GENUINE CLOCK FULLY EXCAVATED FROM THE CAPTURE - 8 ClientSetTime PAIRS, PERIOD 120.0 s, sync = WORLD-UPTIME SECONDS, game = 9x + 39,389,244.94; h260 + ch6 ord23 + cooldown doubles now ride ONE SharedWorldClock)

THE USER'S QUESTION (2nd clock question): "do we know if the captured data used for replay contains
any of this data?" TWO ANSWERS, BOTH DECISIVE. (1) NO GENUINE COOLDOWN ROWS: a shape-scan of the
capture master AOC-ROTP/fixtures/replay_data.bin (29,010 pkts, YLPR container) found ZERO
design-id-keyed double pairs + ZERO Quick Wit guid (0x5429E58601CD0000) + no CooldownInst fixture -
the capture session never entered a cooldown (why this field was guesswork since r111). (2) THE CLOCK
ITSELF: the h260 value region = [1b][f64 NewGameTime][1b][f64 NewSynchronizedTime] (130 bits). A
two-double bit-window scan found ALL EIGHT pushes (ch3 bunch bit 252; pkts 23/5128/8807/12400/15994/
19587/23179/26773). THE LAWS: period 120.0 s EXACTLY (r118's guessed 10 superseded); sync = SERVER
WORLD-UPTIME seconds (~15.06e6 = 174 days shard uptime) rate exactly 1.0 (not epoch/boot/session);
game = 9.0 x sync + 39,389,244.94 (mean 8.9998 + sub-second sim skew; NOT the ini 6.0). Cross-
confirmed in-capture: ch6 GameState window @13957 = 15,055,990.515 (ReplicatedWorldTimeSecondsDouble,
ord 23, same domain) + StatInt32InstRep rows stamp 15,061,647.568 = THE SAME SECOND as the login h260
- the genuine stamps EVERYTHING with this one clock.

THE r118 LIVE VERDICT (ClientLogs/AOC.log): pushes SENT + PARSED - the 6-error corrupted burst
(02:09:47-48, seqs 5004-5039) is the load-storm trio family (r46 warm-up corrupt-then-retransmit),
NOT push cadence, and NO ch3 cursor collision (flush seeds before the pump starts). Yet display
stayed frozen '2,784m'. Conclusion: the client ignored our SESSION-SCALE clock claims; the never-
tried experiment is the GENUINE SCALE.

THE r119 SHIP - ONE-CLOCK LAW: new World/SharedWorldClock.cs (sync = 15,000,000 + host wall seconds,
rate 1.0; game = 9.0 x sync + 39,389,244.9399627; PushPeriodSecondsGenuine = 120). Wired into ALL
THREE sites so end - clientNow == duration by construction: (a) h260 BuildSetTimeContent x2 doubles;
(b) ch6 GameState ord 23 default BuildGenerative paths (GameStateChainEmitter now reads the clock);
(c) cooldown clock DEFAULT RUNG 'world' (AOC_CH77_COOLDOWN_CLOCK; legacy bootwall/boot/sync/epoch/
bracket/ladder stay for A/B, no margins on 'world'). Push period DEFAULT now 120 s (knob override;
0/negative off). Marker bumped to PUSH r119. Pins: SharedWorldClockTests x4 (the law fits the 8-pair
table itself); rewrote default-rung (world, genuine scale) + SetTime-content (9x+offset law, in-range
sync) + push-default (120 unset) tests. Stamp **r119**; suite GameServer 736/5/0 (+4), DocTests 9/9.
NEXT RUN (defaults): GENERATIVE=1 SECONDS=120 -> expect ~'0,120m' + reset 2min = G2-4 CLOSED; if the
display is STILL frozen-scale-wrong despite genuine-scale pushes, the comparator is client-local for
the cooldown path -> the banked x64dbg read-BP (I drive, software BPs only) is the one-shot arbiter.

### 2026-12-07 - round r118 (THE USER'S QUESTION FOUND THE MISSING MECHANISM: THE SHARED CLOCK IS A STREAM - FIXTURE h=260 x8 ClientSetTime ON ch3; WE SENT ONCE PER SESSION SINCE PHASE D - NEW KNOB AOC_SETTIME_PUSH_SECONDS)

THE ARCHITECTURAL INSIGHT (user: "the client & server have a shared clock on connection, yes? is
that timer supposed to be updated, and are we doing that?"): the fixture's ch3 per-channel handle
tally (phased_responses_decode.txt) reads **h=260 x8 ClientSetTime** across the capture window - the
genuine re-pushes the shared clock repeatedly. Our emu sends it EXACTLY ONCE at login (Phase D,
chSeq 959 shape) and never again. The r117 anomaly - the client's comparator clock frozen at a stale
value the send-moment anchor could not move (error ~51.6k unchanged between runs) - is exactly what
a never-refreshed sync clock predicts. Engine corroboration: UE's own GameState.
ReplicatedWorldTimeSecondsDouble/GetServerWorldTimeSeconds + ServerWorldTimeSeconds UpdateFrequency/
Delta cvars - clock sync is a stream by design. (This does not fully explain the "survives fresh
logins" strength of the staleness - the read-BP stays banked - but it is the FIRST mechanism that
predicts the observed insensitivity AND is fixable server-side.)

THE SHIP: knob AOC_SETTIME_PUSH_SECONDS (default 0/off). Post-spawn keepalive pump (1 Hz) re-emits
BuildSetTimeContent on ch3 every N s (ReliableDelivery + NextReliableChSeq - the spawn-route flush
already maintains the ch3 cursor). Each push RE-ANCHORS the client clock and refreshes the bootwall
model ATOMICALLY (BuildSetTimeContent re-records sync + boot-wall at the same instant) so cooldown
comparisons ride the FRESHEST push. Pin SetTimePushSeconds_Defaults_0_And_The_Knob_Enables_r118;
stamp r118; suite GameServer 732/5/0 (+1), DocTests 9/9. NEXT RUN (warm client fine):
GENERATIVE=1 SECONDS=120 CLOCK=bootwall AOC_SETTIME_PUSH_SECONDS=10; wait ~30 s in-world (>=2 pushes
per the new [Sequencer] >> ClientSetTime PUSH r118 lines), cast twice (>130 s): '0,120m' + reset ~2
min = G2-4; '0,8XXm' despite push lines => banked x64dbg read-BP as arbiter.

### 2026-12-07 - round r117 (BOOTWALL LIVE: COOLDOWN ENTERS + CLEARS AT EXACTLY 60 s - THE MECHANISM IS PROVEN; '0,862m' DECODED AS THE LAST ERROR TERM (BOX SLEEP SINCE THE CLIENT'S LAUNCH-MOMENT CLOCK FREEZE); ANCHOR MOVED TO THE h260 SEND)

THE r116 LIVE RESULT (user, 2 casts): both entered cooldown and reset at the 60 s mark - the
server-driven LOCKOUT WORKS end-to-end (ADD paints, frozen comparator accepts the window, scheduled
REMOVE clears on duration). The display read '0,862m' identically both times. FORMAT LAW nailed from
the r115 corpus: the bar prints a zero-filled two-group 'N,NNNm' ('0,438m' WAS 438 min; a
decimal-seconds reading never fits the r115 cluster, integer minutes always does). So remaining =
862 min => C_model ran 60*862-60 = 51,660 s ~ 14 h 21 m ahead of client-now - the identity of the
term: the client freezes (wall - QPC) ONCE at ITS PROCESS LAUNCH; r116 sampled the same expression at
CAST time and ate the overnight sleep (constant within the session because the box stayed awake -
consistent with everything).

THE SHIP: BuildSetTimeContent ALSO records LastSetTimeBootWallSeconds = (UtcNow - TickCount64/1000)
AT THE SEND; the bootwall rung prefers the RECORDED anchor (live fallback only pre-login); pin made
anchor-aware in place. Stamp r117; suite GameServer 731/5/0, DocTests 9/9.

R117 LIVE FOLLOW-UP (2026-12-07, SECONDS=20 per user): BOTH casts entered cooldown and reset at the
20 s mark - mechanism re-verified at a second duration (ADD paints, scheduled REMOVE clears on the
server's number). BUT the display read '0,860m' = 860 min AGAIN (862 at the r116 run): the r117
anchor-at-send moved the error term E by only ~80 s, NOT by the 14 h it was supposed to cancel -
so the client's frozen clock is NOT anchored at today's h260 push: something stale carries into the
session (the client process being up across server sessions is the prime suspect - a survives-
reconnect state exactly like the r107p nameplate paint). Consistency: E(r116) 51,660 vs E(r117)
51,580 s across runs hours apart also says the error is ~session-invariant, not sleep-accumulating
this session. DECISIVE NEXT TEST (no code): COLD-START THE CLIENT (fully quit the process), relaunch,
enter world, cast with SECONDS=120 - if the frozen clock anchors at launch the display must read
'0,120m' (2 min) and reset at ~2 min; if it reads '0,8XXm' again, the staleness survives process
restart and the banked x64dbg read-BP on the element fires as the one-shot arbiter. NEXT = THE RE-RUN
(runbook r117): same command -> expect '0,001m' (1 min in the bar's format; any small residual group
= launch-to-login sleep, harmless if minutes) + reset at ~60 s. PASS => flip DEFAULTS (clock
bootwall + AOC_CH77_GENERATIVE ON) + G2-4 close-out: the ch77 GAMEPLAY REPLY program ends with a
server-authoritative, generative, live-verified cooldown.

### 2026-12-06 - round r116 (THE LADDER CRACKED THE CLOCK: 7 PROBES AGREE +-60s - CLIENT COOLDOWN-NOW = MACHINE BOOT WALL + OUR h260 SYNC PUSH, FROZEN; 'bootwall' CLOCK SHIPPED; ONE VERIFICATION RUN = G2-4)

THE r115 LADDER RUN (user, 8 casts - textbook): all 8 probes PAINTED, every row cleared at exactly
60 s (the scheduled REMOVE). Solving C = end - 60*displayed-minutes per cast from the MARKER end=
values: casts 1,2,4,5,6,7,8 land on 1,795,915,057..1,795,915,189 - SEVEN independent probes agreeing
to +-60 s with NO time trend over the session (514 s of casts) = client-now C is FROZEN. Identification:
UtcNow - TickCount64/1000 on this box = the machine's boot wall-time (2026-11-28 ~21:40Z) - and C is
that anchor plus a small offset = EXACTLY the sync double ClientSetTime h260 pushes at login
(session uptime at the push). THE K-SAGA DECODES COMPLETELY: every r113/r114 'K' (578-640k) was
machine-uptime-minus-anchor, advancing only while the box stayed AWAKE (the 4.63 h growth over 11.0 h
was sleep) - which is why no wall/epoch/boot/sync domain ever matched and the anchors never re-seated
consistently. Cast 3 (bd 700k) painted ~14k past the cluster without solving - banked as a clipped-
digits artifact (its probe was BEYOND the paint boundary per the cluster; boundary semantics revisited
only if the bootwall run misses).

THE SHIP: `PcPostOpenPropertyEmitter.LastSetTimeSyncSeconds` (the h260 push value, RECORDED at
emission) + clock mode `bootwall`: C_model = (UtcNow - TickCount64/1000) + LastSetTimeSyncSeconds -
both terms server-side on the shared box, NO margin (start never gates the paint; display lands ON
the duration). Pin `Bootwall_Clock_Is_BootWall_Plus_The_Pushed_SetTime_Sync_r116`; stamp r116; suite
GameServer 731/5/0 (+1), DocTests 9/9 (after un-backticking one token in a doc note). NEXT = THE FINAL VERIFICATION RUN (runbook r116):
CLOCK=bootwall SECONDS=60, two casts -> ~1m display + ready at ~60 s = PASS -> flip the DEFAULT to
bootwall + G2-4 close-out (default ON at the real duration + PLAN/STATUS/memory). The ch77 GAMEPLAY
REPLY program (r111-r116) closes one run away.

### 2026-12-06 - round r115 (REGROUP AT THE USER'S CALL: CAST 5 ELIMINATED BOOT - 6th DOMAIN; THE BAR-TEXT CHANNEL IS RETIRED AS EVIDENCE; THE PROBE LADDER MEASURES K MODEL-FREE FROM PAINT/NO-PAINT ONLY)

THE LEDGER (honesty first, per the user's "we're not making progress - regroup?"): five live rounds
(r114..r114e) tried to infer ONE scalar - the client cooldown comparator-now C - from clipped bar
digits against shifting offline models. Cast 5 (CLOCK=boot PROVEN on the server via the truth lines)
painted NOTHING = boot eliminated; the pipeline itself was again PERFECT (consumed +18 ms, zero real
errors). The digits cannot carry this weight: clipped containers, transcription, per-session anchor
re-seating, and my r114d "8-digit" reinterpretation was itself WRONG (cast 1's visible tail '0,382'
fits '10,382' exactly). WHAT STANDS THROUGH ALL OF IT: the KEY law (design-AbilityId rows consumed;
ADD paints / REMOVE clears - r113 live), the full generative wire mechanics (element/window/handle/
carrier), the ch77 identity half (G2-2), the CLI knobs + truth lines, and a 729/5/0 green suite.

THE r115 PIVOT (user chose it): measure C with the ONE signal that never lies - PAINTS vs NOT (a
single comparison C < end). NEW clock mode `ladder`: start = 0 ALWAYS (re-read of the matrix: casts
1-3 painted with start far ABOVE C, so start never gates the paint), and the Nth cast emits
end = epoch_now - table[N]; the paint set {bd < K = epoch - C} is MONOTONE in the backdate, so the
Y/N pattern BOUNDS K with zero arithmetic against rendered numbers. Default table 0/400k/700k/550k/
625k/660k/640k/630k bisections the cast 1-3 anchor zone; probe 0 is the CONTROL (must paint or the
session regressed - abort + report). `AOC_CH77_COOLDOWN_LADDER=0,400000,...` overrides the table for
round 2 with NO rebuild. THE RUN: one world entry, 8 casts >=70 s apart (scheduled REMOVE clears each
row at 60.2 s), report only the Y/N sequence (+ the marker end= values from the console if handy) -
docs/RUNBOOK-batch-r111.md r115 section. NEXT after the bound: emit end = C + 60 -> a REAL ~1-minute
sweep = G2-4 (default ON + close-out). If K lands outside the grid: round-2 ladder, one knob change.
Stamp r115; suite GameServer 730/5/0 (+1 pin), DocTests 9/9 (after the backtick-path hygiene fix).

### 2026-12-06 - round r114e (CAST 4: SYNC DOMAIN ELIMINATED - NOTHING PAINTED WITH CLOCK=sync PROVEN ON THE SERVER; SURVIVING MODEL = MACHINE BOOT SECONDS, THE ONLY CLOCK THAT FITS ALL FOUR ABILITYID-KEYED CASTS; DEFAULT -> 'boot' + WINDOW-ENTRY MARGIN)

THE CAST-4 DATA (user): truth lines proved `CLOCK=sync EPOCH_OFFSET=0` on the server process; the
spell NEVER entered cooldown. A CLEAN elimination: the sync window [~uptime, +60] does not contain
the client's comparator-now. THE MATRIX (only the ABILITYID-keyed rounds count - r113 closed the key
law; all r111i-l clock verdicts ran guid-keyed = INERT, including r111j's boot-seconds DEATH): with
client-now ~= MACHINE BOOT SECONDS (~622k s, box booted ~Nov 29) every observation fits AT ONCE -
epoch windows PAINT with display (end-C)/60 ~ 29.9 MILLION min = the clipped 8-digit tails the user
read three times (offset shifts stay invisible inside 8 digits - why cast 3 looked offset-invariant);
the sync window is FAR past (C ~ 622k >> 260) = nothing; the bracket paints forever until our REMOVE.
(The ClientSetTime domain insight of r114d STANDS as a finding about the world clock - it just is not
the cooldown comparator's clock.)

THE SHIP: `AOC_CH77_COOLDOWN_CLOCK` default `sync` -> **`boot`** (TickCount64/1000 - same box, same
origin as UE `FPlatformTime::Seconds`) + `WindowEntryMarginSeconds = 10.0` backdating the boot/sync
start (receipt can never read "not started yet", r111o law; a 60 s sweep displays ~50 s). Pins
re-pinned: `SyncNowSeconds_Defaults_To_Boot_Seconds_r114e_And_Sync_Explicit_Rung_Honors_The_Margin`,
the sync-arm margin fix in `EpochOffsetSeconds_...`, `CLOCK=boot` in `EffectiveSettingsLine_...`.
Stamp r114e (short); suite GameServer 729/5/0 (unchanged - pins re-pinned in place), DocTests 9/9, Protocol 154, Services 45, Store 6, Tether 19. NEXT = BOOT-DISCRIMINATOR RUN
(runbook r114e): ~50-60 s TICKING sweep = BOOT IS THE DOMAIN + first-ever client-side expiry datum
(does it self-clear before the 60.2 s REMOVE?) -> G2-4; clipped digits = filetime ladder re-opens
KEY-VALID (`CLOCK=filetime_ms`); nothing = report verbatim (window-semantics revisit).

### 2026-12-06 - round r114d (CAST 3: PARAMS PROVEN ON THE SERVER, STILL CLIPPED -> DIGIT FORENSICS CLOSED; THE CLOCK DOMAIN ROOT-CAUSED TO OUR OWN ClientSetTime PUSH; COOLDOWN NOW EMITS IN THAT DOMAIN, DEFAULT `sync`; STAMP COMPACTED)

CAST 3 VERDICT (r114c): the TRUTH LINES did their job - `CMDLINE:` carried all three tokens and
`EFFECTIVE COOLDOWN: ... SECONDS=60.0 CLOCK=epoch KEY=abilityId EPOCH_OFFSET=639540` proved the
server resolved them - yet the bar read a clipped "?0,438m" AGAIN. The "read M off the bar" program
is EXHAUSTED: three readings (~10,382m / ~10,660m / ~10,438m) were offset-INVARIANT to a degree no
anchor model fits.

THE INSIGHT (offline, same night): the container clips the LEADING digits and we kept interpreting
"?0,382m" as ~10,382 MINUTES - the user's own report was "the FIRST PART of the number is cutoff".
Refit as EIGHT-digit values: remaining = (epoch_end - C)/60 ~ 19-30 MILLION min for C ~ small - every
reported clipped shape is consistent within transcription error, while the "K ~ 620k min invariant"
reading never was. And C ~ small is no coincidence: the client's `GetSynchronizedTimeSeconds` IS OUR
OWN `ClientSetTime` (h260, `BuildSetTimeContent`, generative since r63): sync = session uptime
seconds (the genuine fixture's 15,061,647 = a world-uptime value, same DOMAIN, never wall-clock; the
ch6 GameState clock shares the source via `SessionUptimeSeconds`). Our cooldown doubles rode
Unix-epoch the whole program: every "K" was the gap between OUR OWN two pushes, re-anchored at every
host restart - unmodelable BY CONSTRUCTION (retroactively voids the r111i-l ladder AND the r114
calibration design - historical evidence stands, their interpretation is superseded).

THE SHIP: `AOC_CH77_COOLDOWN_CLOCK` default `epoch` -> **`sync`** in `SyncNowSeconds` /
`DurationInClockUnits` / `EffectiveSettingsLine` (start = `PcPostOpenPropertyEmitter.SessionUptimeSeconds`,
end = start + duration, x1 scale; bracket/epoch/boot/filetime* stay explicit rungs);
`EpochOffsetSeconds` doc RETIRED (knob kept, default 0); BUILD STAMP COMPACTED to one line per user
feedback (round history lives here, not in the stamp). Tests re-pinned in place:
`SyncNowSeconds_Defaults_To_The_ClientSetTime_Sync_Domain_r114d`, the sync-scale offset arm in
`EpochOffsetSeconds_Defaults_0_...`, and `CLOCK=sync` in `EffectiveSettingsLine_...`.
NEXT = VERIFICATION RUN (runbook r114d section): `AOC_CH77_GENERATIVE=1 AOC_CH77_COOLDOWN_SECONDS=60`
(no offset, no clock arg) -> expect ~`1m` TICKING down to ready at ~60 s = the sweep is server-driven
in the client's OWN clock domain -> G2-4 (flip default ON + close-out). Paints-but-static = report
(pins the per-frame-clock half); a wall of digits STILL = report verbatim -> banked x64dbg read-BP on
CooldownSynchronizedEndTime. Stamp r114d; suite GameServer 729/5/0 (unchanged - pins re-pinned in place), DocTests 9/9.

### 2026-12-05 - round r114 (THE COOLDOWN KEY IS CLOSED - DESIGN ABILITYID CONFIRMED LIVE; the CLOCK gets a self-calibrating offset; ALL ch77 knobs unified onto the command line)

THE r113 LIVE VERDICTS (user, three legs): B (AbilityId key + epoch + 60 s) displayed cooldown "9644m",
never returned (the 60.2 s REMOVE was not waited out); A (AbilityId key + bracket) PAINTED the cooldown
("7968m" - bracket length is meaningless by design) and returned to ready AFTER 8 SECONDS = our REMOVE;
C (guid key + bracket) showed nothing. **KEY LAW CLOSED: the client's Cooldowns array consumes rows
keyed by the CLIENT'S OWN DESIGN AbilityId (0x5429E58601CD0000) - our ADD paints the bar and our REMOVE
clears it: the FULL server-driven cooldown lifecycle WORKS. Runtime-guid-keyed rows are inert** (two
witnesses: Leg C + the r111q guid-keyed bracket; A alone clinches engagement even if C's session missed
the BC730FF1 grep and emitted nothing). THE CLOCK FINDING: displayed_remaining = our_end - client_now;
B's 9644m for end = epoch + 60 s puts client_now ~= epoch - 578,580 s (~6.7 days, fits a boot-epoch
anchor: displayed = uptime + duration) - every r111i-l clock-domain verdict was measured under the
INERT guid key and is moot. THE r114 SHIP: (1) PARAMETER UNIFICATION (user standing instruction 2026-12-05:
command-line args, not env vars, so no clean-console sessions are needed): all five cooldown knobs
(SECONDS/CLOCK/KEY/REMOVE/EPOCH_OFFSET) become CommandLineArgs entries read via GetCommandLineArg
(precedence CLI > env > default; env fallback retained for historical runbook lines);
`CooldownSecondsFromEnv()` -> `CooldownSeconds()`; every active arg echoes at startup
`[HOST] NAME -> value`. (2) `AOC_CH77_COOLDOWN_EPOCH_OFFSET` (seconds, subtracted from SyncStart/End,
domain-scaled; bracket mode unaffected) = SELF-CALIBRATION: cast 1 at offset 0 READS the error K off
the bar (displayed minutes M), restart with offset = M*60 - duration; a ~60 s sweep on cast 2 =
SERVER-AUTHORITATIVE COOLDOWN ACHIEVED -> G2-4 (default-ON at the real 8 s duration + close-out);
8 s = prediction drives after all; any other number = the two displayed values pin the domain RATE.
Pins: `EpochOffsetSeconds_Defaults_0_Shifts_The_Sync_Clock_Bracket_Ignores_r114`,
`CooldownSeconds_Defaults_To_8_And_The_Knob_Overrides_r112_r114` (renamed). Stamp r114; suite GameServer
727/5/0, DocTests 9/9. CAST 1 RAN 2026-12-06 06:20Z (r114 build): the CLIENT LOG closed the loop - `Sent RPC ...
ServerTriggerAbility [76.6 bytes]` -> **+17 ms** `FastArrayDeltaSerialize for CooldownInst` (both
carriers) + `Recreating Items map ... Items.Num: 1` + ZERO `Mismatch read`; the bar displayed
"?0,382m" (leading digit clipped) = **10,382 m** => K ~ 622,860 s (grew from r113 Leg B's 578,580 as
the anchor model predicts; anchor identity stays empirical - the calibration does not depend on it).
r114b FOLLOW-UP: the user's cast-2 start failed on the `<M*60-60>` FORMULA PLACEHOLDER in the runbook
(my fault) AND the pair-only `NAME value` parsing ignored `NAME=value` - shipped
`GameServerHost.FindArgValue` (accepts BOTH spellings, pair wins, exact case) + `GameServerHostArgTests`
pin + startup echo verification; stamp r114b; suite GameServer 728/5/0, DocTests 9/9. NEXT = CAST 2:
`dotnet run --project src/Aoc.Server -- AOC_CH77_GENERATIVE=1 AOC_CH77_COOLDOWN_SECONDS=60
AOC_CH77_COOLDOWN_EPOCH_OFFSET=622860` - ~1 m displayed + cleared on our 60.2 s REMOVE =
SERVER-AUTHORITATIVE COOLDOWN ACHIEVED -> G2-4 (default-ON at the real 8 s duration + close-out);
any D minutes = iterate (new offset = previous + D*60 - 60).
CAST 2 RAN 2026-12-06 17:21Z (r114b, client log mined): row pipeline PERFECT again (`Sent RPC ...
ServerTriggerAbility [76.6 bytes]` -> +16 ms `FastArrayDeltaSerialize for CooldownInst` both carriers +
`Items.Num: 1` + ZERO `Mismatch read`) BUT the bar still showed a clipped 5+-digit number - the display
was the UNSHIFTED `K + duration` (with offset 622,860 applied it would have read ~279 m, no clipping) =>
**EPOCH_OFFSET never reached the server process** (GENERATIVE still reaching it - a stale env leak, which
is exactly what masked the failure). Also learned the anchor is NOT wall-1:1 (K grew 4.63 h over 11.0 h
real between casts) -> re-read M every session before computing the offset. **r114c SHIPPED: the two
TRUTH LINES** - `[HOST] CMDLINE:` (the exact process command line; args sent to the wrong process - e.g.
the game launcher's client args - simply are not there) and `[HOST] EFFECTIVE COOLDOWN: GENERATIVE=..
SECONDS=.. CLOCK=.. KEY=.. REMOVE=.. EPOCH_OFFSET=..` (the RESOLVED set after CLI>env>default, so leaks
are visible too); pin `EffectiveSettingsLine_Reflects_The_Resolved_Knobs_r114c`; stamp r114c; suite
GameServer 729/5/0, DocTests 9/9. NEXT = calibration re-run (docs/RUNBOOK-batch-r111.md r114c section):
paste the 4 verification lines (STAMP r114c / CMDLINE has all three AOC_CH77_* tokens / EFFECTIVE
EPOCH_OFFSET=<N> / the bar), then ~1 m + on-schedule clear = SERVER-AUTHORITATIVE COOLDOWN -> G2-4.

### 2026-12-04 - round r113 (THE r112 RUN STILL MEASURED THE OLD KEY: SHADOWING + SESSION-VARIABLE runtime guids; priority inverted - the AbilityId key NOW gets tested)

THE RESULT (user, r112 legs A+B): the spell never entered cooldown. The server console proved WHY: every
cast was caught by the OLD r29 guid detector (`<< ** ServerTriggerAbility ... abilityGuid=0x3EF01A9DF10F73BC`)
and both legs emitted `COOLDOWN ADD GENERATIVE r112 (key=0x3EF01A9DF10F73BC designGuid ...)` - the new
AbilityId path NEVER RAN (the guid loop matched first and the `!emittedCooldown` guard silenced it):
**the key hypothesis was never exercised**. THE TWO NEW LAWS, pinned from the verbatim seq-862/863/918 hex
(`RealBarCast_Carries_Both_Ids_And_Runtime_Guid_Is_SessionVariable_r113`): (1) COEXISTENCE - the real
bar-cast bunch carries the runtime ability guid at byte 12 AND the stable DESIGN AbilityId
0x5429E58601CD0000 at byte 21 (instance dword 29; the 3->5->7->9->11 step law re-confirmed deep in the
session) - the two "trigger-id forms" are NOT disjoint. (2) SESSION-VARIABILITY - the byte-12 guid's LOW
DWORD IS PER-SESSION (0x3EF01A9C230AB47C in the earlier client-log session vs 0x3EF01A9DF10F73BC in this
one; the r29f "per-weapon, re-arm" note was really per-session): the `BC 73 0F F1` grep is
session-fragile, AND whenever the family DID match, r29 echoed the guid THE CLIENT ITSELF SENT - so the
r111i-l clock verdicts were measured under the RUNTIME-GUID hypothesis (P2) and their elimination logic
may stand (r112 validly adds epoch-seconds-dead under P2, 8 s AND 60 s durations); the DESIGN-ABILITYID
hypothesis (P1 - r112's actual bet) remains UNTESTED. THE FIX SHIPPED (all behind AOC_CH77_GENERATIVE,
default off): `GameServer.cs` PRIORITY INVERT (TryDetectBarTriggerAbilityId checked FIRST, the guid loop
is the guid-only-bunch fallback) + env `AOC_CH77_COOLDOWN_KEY=guid` (`CooldownKeyPrefersGuid()`) forces P2
keying in the same build - the two keying hypotheses are now ONE ENV APART and bracket mode arbitrates
engagement for each. Marker `COOLDOWN ADD GENERATIVE r113 (key=... abilityId ...` = proof-of-run. Stamp
r113; +2 pins (coexistence/session-variability + the env override), stale `..._Disjoint_From_GuidFamily`
name retired; suite GameServer 726/5/0, DocTests 9/9. NEXT = the r113 three-leg run in
docs/RUNBOOK-batch-r111.md (Leg B authority / Leg A bracket-P1 / Leg C bracket-P2; the verdict matrix ends
in either G2-4 server-authority, a bounded domain hunt, or the client-local close-out).

### 2026-12-04 - round r112 (THE SERVER WAS NEVER SILENT - DETECTOR BLINDNESS + the cooldown KEY was an uncaptured inference; fixes shipped, discriminator run owed)
- USER CORRECTION + client LogNetTraffic proof (ClientLogs/AOC.log): every cast reached the server as a ch19
  reliable AoCAbilityComponent::ServerTriggerAbility ([76.6B]=613b seq 469/470/471 = the '1'-key casts,
  [54.6B]=437b seq 468 first-press), right after ServerClientIsReadyToPhaseIn seq 467. The r111q 'server
  silent' matrix was WRONG - it was DETECTOR BLINDNESS (the entry below is kept only as a superseded record).
- DECODE (Debugging/r112_trigger_decode.py): the 613b trigger names Quick Wit by DESIGN AbilityId
  0x5429E58601CD0000 = u64 at byte 21 (ActionbarSlotTable e0; design family 0x5429E586...), instance id in the
  dword right after (steps 3/5/7). The BC730FF1 runtime-guid family is ABSENT at every byte/bit offset in both
  bit orders -> the r29 byte-grep never fired on a real bar-spell cast, so GENERATIVE never emitted on the
  sweeping casts (it only ever fired on the seq-958 first-press F10F73BC form).
- KEY FINDING: the genuine Cooldowns capture is ZERO bits (law-form), so CooldownInst:AbilityGuid =
  0x3EF01A9DF10F73BC was an r49 INFERENCE, never captured. Live trigger + action-bar key Quick Wit by the
  AbilityId -> every r111 ADD was likely mis-keyed (the fast-array delta was accepted structurally, Items.Num++
  but never matched the predicted entry = 'never cools'). This VOIDS the r111i-l clock-domain eliminations
  (they measured a mis-keyed no-op, not the domain).
- CLIENT CooldownInst schema CONFIRMED (LogRep AddPropertyCmd): {Int64Property AbilityGuid, DoubleProperty
  CooldownSynchronizedStartTime, DoubleProperty CooldownSynchronizedEndTime} - our element shape is right.
- SHIPPED r112 (ALL behind AOC_CH77_GENERATIVE default OFF): Abilities.TryDetectBarTriggerAbilityId (byte-scan
  the design-AbilityId form; disjoint from BC730FF1) + GetDesignAbilityName; GameServer.cs SINGLE emission path
  EmitGenerativeCooldownReply(cooldownKey) fired by EITHER trigger form (per-bunch emittedCooldown guard); the
  design-AbilityId form ECHOES the client's OWN AbilityId (no canonicalization - design ids carry no prediction
  offset); AOC_CH77_COOLDOWN_SECONDS env (default 8) + the expiry REMOVE delay now follows it; stamp r112.
  Pins: GameplayCooldownReplyEmitterTests +2 (AbilityId detected @byte21 + disjoint-from-guid; CooldownSecondsFromEnv).
- USER FORK DECISION: (B) SERVER-AUTHORITATIVE (not the client-local close-out).
- NEXT (runbook r112 section): Leg A AOC_CH77_GENERATIVE=1 only -> expect NEW 'ServerTriggerAbility
  (design-AbilityId form)' + 'COOLDOWN ADD GENERATIVE r112 (key=0x5429E58601CD0000 abilityId ...)' lines (proves
  the detector now sees the real casts). Leg B discriminator AOC_CH77_COOLDOWN_SECONDS=60 -> bar 60s = OUR row
  drives the sweep (authority achieved + epoch domain right -> G2-4 flip ON); bar still 8s = client prediction
  overrides; instant-clear/error = right key wrong domain, resume the ladder WITH the corrected key.
- HONESTY: November no-rows baseline also showed no sweep (state delta unknown); the r111o heap datum
  (bExpiredOnClient=0 on every element) still argues the array may not be the sweep source at all - Leg B is the clean arbiter.

<!-- SUPERSEDED 2026-12-04 by r112: the 'ZERO server participation / server silent' framing below is WRONG. The casts arrived as ch19 ServerTriggerAbility EVERY time; the r29 BC730FF1 detector was simply blind to the design-AbilityId trigger form. Kept as a record, not truth. -->
### 2026-12-04 - round r111q-live2 (BEHAVIOR MATRIX: the working sweep had ZERO server participation - cooldown looks CLIENT-LOCAL; keepalive-crash hotfix)

- Matrix (one night): the ONLY cast where the server detected the trigger and emitted a Cooldowns
  row (clean epoch, end-start EXACTLY 8.000) showed NO cooldown - and that session later timed out
  to char select. Every cast that DID sweep (stuck-8s once, then PERFECT 8->0 twice) had the server
  silent: no ServerTriggerAbility received, nothing emitted. Leading hypothesis (pending the clean
  GENERATIVE 0/1 A/B): the Quick Wit sweep is client-local, and our replicated row was actively
  suppressing it - retroactively explaining r111i-r111q ("every round we emitted, every round no
  cooldown"). Kept honest by the November baseline (no rows EVER, also no sweep) - an open
  contradiction: something in current client/account state differs.
- x64dbg session 2 (software BPs only, anchors live-byte-verified): the two AoCExpression cooldown
  tails (0x6A56F2C/F41 + f32 result 0x6A56F2E; mirror 0x6A486CC/E1/CE) - ZERO hits on cast+hover =
  the bar does NOT consume via AoCExpression. The CooldownInst delta serializer sub_59D0030
  (thunk: Cooldowns member @ component+0x108) also zero hits even on an emitted cast.
- SERVER BUG FIXED: the post-spawn keepalive loop `break`ed on ANY exception - one transient fault
  permanently stopped keepalives -> client timed out to char select (observed live). Now
  logs-and-continues. GameServer builds 0 errors (full suite rerunning).
- RUNBOOK "r111q-LIVE2 + DEBUG SESSION 2" carries the matrix table, the forensics and the decisive
  A/B procedure. G2-3 is now an EMPIRICAL question (does the client need us at all?), not a
  clock-domain question.

### 2026-12-03 - round 111q (offline ship between live rounds: BRACKET engage detector + r111p_drive.py software-BP automation)

- r111q SHIPPED (stamp r111q): env `AOC_CH77_COOLDOWN_CLOCK=bracket` emits the element window
  [0, `BracketWindowEnd` = 1e19) - CONTAINS every candidate clock (QPC/TSC 7e12-2e15, FT-ms/us,
  epoch-us, FT-ns 1.344e18, epoch-ns 1.796e18) - so the verdict is TWO-SIDED by construction (the
  r111o window-semantics law made the point ladder un-convergeable): bar grays/holds = the consumer
  DOES evaluate our replicated rows -> bracket-halving bounds the domain run by run; bar unchanged =
  second witness (with the r111o bExpiredOnClient=0 heap datum) that the array is NOT the sweep
  source -> the resource theory + the r111p virtual body become decisive. Pin
  `Bracket_Mode_Is_A_Whole_Domain_Engage_Detector_r111q`; runbook section "r111q ALTERNATIVE
  INSTRUMENT" carries the procedure.
- r111p automation: `Debugging/r111p_drive.py` drives the software-BP session over the x64dbg-MCP
  HTTP endpoint (hello/base/arm/wait/harvest -> prints "VIRTUAL RVA = RDI - base"/armvirtual/
  harvest2/run/clear/raw); SOFTWARE breakpoints only (the r111o crash law) + UE4SS inert mandate.
  `x64_http.py` copied into the repo Debugging/ dir (both drivers version-kept).
- Hygiene: the dead r111o watchpoint-watcher shell stopped. Suite GameServer 722/5/0
  (the +1 = the bracket pin), DocTests 9/9.

- **r111q LIVE VERDICT 2026-12-03 = NOT ENGAGED (the two-sided verdict delivered its negative).**
  Wire exact (`start=0.000 end=1e19 endLE=003D9160E458E143`, fresh binary proven by the bracket
  values themselves). User: "spell greyed out momentarily ~1 second, no timer" - but an engaged
  bracket MUST STICK (1e19 unreachable), so the flicker cannot come from our doubles; reading =
  client press-prediction, second witness (with bExpiredOnClient=0) that the bar never consumes
  our rows. Prime suspect reframed = LOOKUP-KEY MISMATCH: the IDA-verified expression call sites
  pass RDX = a resolved key into the +0x648/+0x650 virtuals - our design-guid rows may simply be
  queried under a different key domain. Bracket CLOSED. ANCHOR FIX (prevented a burned session):
  the banked call-site 0x6A57481 was WRONG (epilogue); real = 0x6A56F2C/0x6A56F41 calls +
  0x6A56F2E XMM0 float result (mirror 0x6A486CC/0x6A486E1/0x6A486CE); r111p_drive.py arms all six
  and captures RDI-virtual-RVA + 32B key dump + XMM0 in ONE pause.

### 2026-12-03 - round 111o-live (HW-READ session: elements CAPTURED in heap + verified vs SDK; debugger itself aborted; r111p redo = software-BP plan banked)

- Live heap proof: both carrier arrays held the elements at 0x38 stride; EVERY field read back byte-exact (guid/Triggered=1/Initial=8e7/start/end/Charges=1). KEY SEMANTIC DATA: bExpiredOnClient stayed 0 on all elements ~20 min after cast — no expiry verdict ever ran over the rows (consistent with not-started-or-unwatched); PredictionState 1 on the pawn comp vs 0 on the ghost (per-carrier local residue).
- CRASH FORENSICS: CrashDumps/x64dbg.exe.39504.dmp = 0xC0000409 fastfail-code-1 = x64dbg called abort() itself; the game died on detach with the debugger — our wire data exonerated; suspects = the 4 hardware DR watchpoints x MCP event path (historic UE4SS VEH/DR interference pattern). UE4SS proxy now INERTED for all debugger sessions (also closes the dead probe program).
- r111p REDO (runbook): software-BP ONLY — BP module+0x6A57481 (the call to vtable+0x648 inside expression get_remaining_ability_cooldown; RDI = the runtime virtual) -> one cast/hover names the virtual RVA -> BP the virtual -> RIP+xmm capture -> IDA decompile = the FULL clock + expiry law in one function. Driver: Debugging/x64_http.py (plugin HTTP 10.10.10.10:3000/mcp). UTF-16 + FName-index static pinning re-confirmed dead (pool-neighbor hits only).

### 2026-12-02 - round 111o (LADDER RETIRED via IDA dig; x64dbg HW-READ instrument shipped)

- RUNG 2 FORENSICS: the filetime_ms paste was TICKS-scale (start 1.344e17, gap 8e7) = rung 3 ran accidentally and DIED (consumed clean, no sweep); filetime_ms never delivered; NOT re-run.
- SEMANTICS LAW: a dead rung proves only client-now NOT-IN [start,end) - a start ABOVE the clock (not-started) ALSO paints nothing; the ladder cannot decide WHICH -> point-sampling retired at six domains.
- IDA DIG (AOCClient .i64 on disk, imagebase 0): property names exist only as embedded FName-pool strings (CooldownSynchronizedEndTime 0xb29f068, bExpiredOnClient 0xb29f178, GetSynchronizedTimeSeconds 0xb398dc8), ZERO code xrefs; reflection tables 0xd3xxxxx = {classStaticGetter, name, meta} with NO native pointers (UTF-16 + FName-index-immediate scans also empty) -> comparator not statically pinnable. Consumer chain mapped: AoCExpression registry sub_63E82A0 registers get_remaining_ability_cooldown = sub_6A56D80 / get_initial_ability_cooldown = sub_6A48520; both call AbilityComponent VTABLE +0x648 (remaining) / +0x650 (initial); bar path = AAoCPlayerController::GetActionbarCooldownPercent + UActionBarSlotBase::HandleCooldown (BP).
- r111o SHIPPED (stamp r111o): markers print startLE/endLE (little-endian double = paste-ready x64dbg heap-search pattern, WireHex + pin WireHex_Is_The_LittleEndian_Bytes...); AOC_CH77_COOLDOWN_REMOVE=0 suppresses the +8.2 s REMOVE so the element survives the session; runbook r111o section = full HW-READ session procedure (bphws A,r,8 on the endLE hits; log RIP+compared-operand+stack; the compared value NAME the domain). Cooldown suite 10/10.

### 2026-12-02 - round 111n-live RUNG 1 (epoch_ms) RAN + DIED CLEAN — the valid ms test: markers showed start=1.796e12 and end-start=8000.000 exactly (duration scaling proven live, fresh binary), consumed clean on both carriers, bar UNCHANGED — client sync-now EXCEEDS 1.796e12. Five domains dead (session-~0/boot/epoch-s/FT-s/epoch_ms); NEXT = env-only rung 2 filetime_ms (~1.344e13, gap 8000), then rung 3 filetime_ticks (~1.344e17, gap 8e7); both dead = wire-value space formally EXHAUSTED — offline IDA dig (bExpiredOnClient writer via the sub_59D0030 caller chain, .i64 on disk at Win64/AOCClient-Win64-Shipping.exe.i64) + at most one x64dbg BP session

### 2026-12-01 - round 111n (G2-3 Q3 ladder VOID-CHECK: the r111m epoch_ms round shipped end=start+8 UNITS = an 8-MILLISECOND cooldown — its instant-clear proved nothing; duration now scales with the clock units + filetime_ticks (1.344e17) added; pins 9/9, stamp r111n; ladder epoch_ms -> filetime_ms -> filetime_ticks, all env-only on this build; all dead -> IDA dig + one x64dbg BP)

 r111l filetime-seconds DEAD too = FOUR seconds domains eliminated LIVE; MILLISECONDS family shipped into the env switch)

- r111l RAN (filetime, start/end ~1.337e10 delivered exactly, consumed clean, zero Mismatch): bar behavior UNCHANGED — client "now" exceeds 1.337e10. Re-audit: every observation is ALSO true for a MS-scale sync clock (epoch-s/FT-s/boot/session are all ancient past at ms-now) — the MILLISECONDS family was never sent. ICS flavor supports it (the entire launcher web API is ms-stamped).
- r111m SHIPPED: SyncNowSeconds env now epoch|boot|filetime|epoch_ms|filetime_ms (pins extended, cooldown suite 8/8; stamp r111m; markers r111m). NOTHING else touched — carrier/element/guid laws stay CONFIRMED, client tree untouched, no probe tooling this round.
- LADDER: (1) epoch_ms run -> sweep = domain found, flip default + G2-4; (2) dead -> filetime_ms rerun (env-only); (3) both dead = wire-value space FORMALLY EXHAUSTED -> offline IDA dig (bExpiredOnClient writer via sub_59D0030 caller chain; no log-string breadcrumbs exist) + at most ONE x64dbg BP session. ZERO further live guessing.

round 111k-live + PROBE CLOSE (G2-3 Q3: epoch delivered EXACTLY, behavior unchanged; in-process UE4SS measurement abandoned)

- r111k RAN three times (4 rounds total counting the i6 crash): every COOLDOWN ADD carried the canonical guid + epoch doubles (start=1796151742.214); QuickWit still instantly recastable; wire layer stays PERFECT (24 consumptions/session, zero Mismatch, clean exits).
- THE PROBE PROGRAM (R111KCooldownProbe, 7 iterations i1-i6): v4.0.0 migration fully mapped (scripts/main.lua layout, RegisterTimerCallback/import gone, async ENUMERATION-ONLY law) but the game-thread path AVs TWICE at the identical UE4SS.dll+0xB0C10E while entering the world (i3: mid spawn after 52 s of working reads; i6: first worker tick, settled-heuristic defeated by mid-load component counts). Deterministic fork incompatibility — in-process probing PERMANENTLY DEAD HERE.
- GAME TREE RESTORED: mods.txt probe : 0 (dir kept for the record until close-out), HookEngineTick=0 both settings.ini copies, console 0; optional: rename dwmapi.dll back to inert.
- NEXT (r111l, runbook r111l section): AOC_CH77_COOLDOWN_CLOCK=filetime ladder run (NO rebuild, NO client tooling). Sweep engages => FILETIME is the domain (flip default, G2-4). Instant-clear => all named domains eliminated LIVE; move to the offline IDA dig (OnPostReplicatedCooldownAdd / bExpiredOnClient writer; name strings survive in this build) and at most ONE x64dbg BP session.

round 111k (G2-3 Q3 cooldown CLOCK: epoch basis + UE4SS clock probe; domains boot/world ELIMINATED; LIVE RUN OWED)

- r111j LIVE VERDICT (above): canonical guid DELIVERED EXACTLY (zero phantoms - CANONICAL-GUID   LAW CONFIRMED at the wire layer) + boot-seconds doubles in the thousands + behavior UNCHANGED   (4 casts in ~13 s, no sweep, no block). Decisive elimination: the element now reaches a clock   comparison and EXPIRES -> client sync-now > boot-seconds(740,630+).
- CLOCK SURFACE pinned offline: `GetSynchronizedTimeSeconds` string -> UAoCGameplayStatics   (BlueprintFunctionLibrary, BlueprintCallable, takes WorldContextObject); engine-side   GetServerWorldTimeSeconds + cvars ServerWorldTimeSecondsDelta/UpdateFrequency (the ack-header   server-time protocol); FCooldownInst fields bExpiredOnClient + PredictionState (RepSkip = the   client's own expiry/merge state). bCooldownPersistenceDirty => wall-clock domain.
- STATIC-ADDRESS routes CLOSED (banked so we do not retry): the repo-root idc/dd64 'symbols' are   heap-object/script-bytecode pointers from the dumper run (idc functions = UFunction::Script   arrays - NOT code; dd64 = heap-minus-base offsets), the mirror table entries near the name   strings carry no code pointers, and UE4SS RegisterHook is BROKEN on this fork (mods.txt   2026-11-23 law). The decisive instrument = poll-only UE4SS Lua.
- SHIPPED r111k (gate AOC_CH77_GENERATIVE still DEFAULT OFF): GameplayCooldownReplyEmitter.  SyncNowSeconds() default UNIX EPOCH SECONDS + env AOC_CH77_COOLDOWN_CLOCK=epoch|boot|filetime   kill-switch (domain reruns WITHOUT rebuild); call-site + markers r111k (start/end printed);   BUILD STAMP r111k; UE4SS mod R111KCooldownProbe INSTALLED+ENABLED (Mods/R111KCooldownProbe/  mod.lua + enable.txt + mods.txt line; READ-ONLY 400ms poller, every call pcall-wrapped, no   hooks; logs [R111KP] ARRAY ... EXPIRED=/PRED= on change + [R111KP] CLOCKS sync= srvWorld=   ~5s heartbeat into UE4SS.log).
- OFFLINE ARBITRATION: new pin SyncNowSeconds_Defaults_To_Unix_EPOCH_Seconds_And_The_Kill_  Switch_Selects_Boot (epoch range + boot<epoch/100 domain-distinctness); GameplayCooldownReply  EmitterTests 8/8; suite GameServer 719/5-skip 0-fail.
- NEXT (user run, runbook r111k section): stamp r111k check; PROBE CHECK = UE4SS.log shows   '[R111KP] R111KCooldownProbe loaded' at startup; cast QuickWit 3+ spaced + ~10 s tail; after   exit save BOTH ClientLogs/AOC-r111k-cooldown.log and the UE4SS.log -> ClientLogs/  UE4SS-r111k.log. PASS = sweep ~8 s + blocked-during + recastable-after (epoch law banked ->   G2-4 flip + probe retirement). FAIL = the CLOCKS line pins the domain outright (e.g. ~1.33e10   = FILETIME -> rerun with AOC_CH77_COOLDOWN_CLOCK=filetime, no rebuild) and the ARRAY lines   show the client's per-element verdict. If UE4SS itself faults: remove the mods.txt line and   run probe-less (still valid).

### 2026-10-16a — E-B: the SCHEMA-DRIVEN + IDA-GROUNDED component-state grammar (the morph block cracked)

**Schema source found (no more guessing):** the Dumper-7 live dump
Extracted/AOCClient-Win64-Shipping-dump-20260801-154126.jsonl (repo-external) (7,806 classes with
raw property flags; `CPF_Net = 0x20` calibrated against ResourceContainers/Pawn.PlayerState/
Actor.Owner/Character.ReplicatedMovement). All 12 pawn components identified:
'BaseCharacterInfo' = `CharacterInfo`, 'CombatInfo' = `PlayerCombatInfo` (super
`CharacterCombatInfo`), plus AlignmentComponent/OwnerInfoComponent/CharacterAppearanceComponent/
AoCAbilityComponent/AoCStatsComponent/ItemStorageComponent/ResourceStorageComponent —
super `IntrepidRepKeyComponent` → `ActorComponent`. The SDK hpp files supply the struct
schemas + enum cardinalities.

**Serializer laws (empirically pinned, then confirmed by IDA):**
- walk-chain command = flat Net-prop index + 1 (components) / + 6 (actor channels);
  verified: pawn Instigator=18/PlayerState=21/Controller=22, PC PlayerState=19/
  SpawnLocation(Vector)=22, CombatInfo ord5=bIsDead (1-bit, EXACT 18/18), ResourceStorage
  ord3=ItemLocationType (5-bit = ceil(log2(19)) — the PACKED-ENUM law), 972 BaseCharInfo
  chain1 = [ord 12 bHideNameplate][s15][bGmNoClip][s0].
- bool=1b, i32/u32/f32=32b raw, i64=64b raw, FVector=3×f64, objref = raw 128-bit
  IntrepidNetGuid, FGuid net-form = 32b (CharacterGuid 0xD8B2FE19 + status 4=CharacterType
  probe), FString = [i32 len incl NUL][ANSI 8b LSB] ('RandomChar' = the capture player's
  name @bit 169 of the 955 BaseCharacterInfo).

**IDA grammar dig (2026-10-12, per the user's "derive from IDA, not guesses" callout):**
- `sub_44E4A40` (driver): [1b flag][slot-51 ord][if flag: skip 32 raw bits] → walker.
  Success requires the walker's LAST status = 0 (the same stack slot). The 32-bit
  skip-fields are read and DISCARDED (never validated).
- `sub_44E6570` (walker): ords/statuses = VISIT-COUNTS along a 32-byte command
  linked-list (+8 = next+1); the counter pre-increments per visited node; per processed
  leaf cmd the value is read via the FProperty's vtable+200 (SerializeItem), then
  [slot-51 status][if flag: +32b]. Array/parent cmds (cmd+28==0) read a RAW u16
  (element count) then recurse per element — the "high commands" (64..187) are
  visit-counts inside element/member sub-ranges. Status 0 = skip the rest of the list.
- `sub_3F2F820`: ONE driver chain per block payload, then the changelist loop.
- `sub_3F2DC60` = ReadPropertyChangeHeader: [slot-50 handle = sub_14F5520][slot-51
  NumPayloadBits = sub_14F5750 varint][NumPayloadBits payload sub-reader] until the
  reader is AtEnd (the bunch length is the terminator — no wire count).
- `sub_14F5520` (slot 50): LSB-accumulating bits, early-stop when mask+value >= Max
  (Max = the record count); NOT a plain varint. `sub_44E4620` (cmd-reader): per entry
  [1b flag (net-version ≥ 11)][slot-51 handle unless single-candidate][params via the
  record's own reader vtable+88].
- Our ch3 root block's "9-bit empty changelist" = the valid EMPTY CHAIN [flag 0][SIP 0]
  — consistent with the driver; our gated root chain [ord 19][PS guid][ord 22][3×f64]
  [s0] is exactly this grammar (live-proven consumed in r48).

**THE MORPH BLOCK (955 blk[8], 26,950b) — the appearance push decoded:**
- chain = [flag 0][ord 4 (SharedAppearanceInfoId)][value = ~0 bits][s 0] (17 bits),
  then the changelist residual (26,933b).
- The 83 FaceMorphWeightMaps pairs are FULLY ENUMERATED (greedy reconstruction,
  V=73 uniform, no gaps): 'Nose_Bridge_Hooked', 'Temples_Sharp', 'Cheekbone_UpDown',
  'Jaw_Corners_InOut', 'Chin_Cleft', 'Lips_Corners_Pinch', 'Eyebrows_Cocked_Right',
  'Eyes_UpDown_OuterCorners', 'Nose_Tip_Bulge', 'Ears_Tip_Pointy', 'Racial'×3, ...,
  'Eyebrows_Shape2' (pair[82], the last, ending ~26,943).
- PAIR GRAMMAR PINNED: [i32 len (incl NUL)][ANSI chars 8b LSB][u8 0][i32 FNameNumber]
  [f32 weight][1 zero pad]. The u32 = the FName Number ('Racial' pairs carry Numbers
  2/3/4 = Racial_2/3/4 — the body-section variants). Weights decode CLEAN:
  FaceWidth=0.64, Racial=0.77/0.63/0.31, Eyebrows_Thickness=1.0, ±0.5/−0.7 etc.
- OPEN (next session): the map count position (u32@8172 = 41 but 83 pairs stream
  continuously — the count layout vs the two-batch question), the changelist entry
  framing on the residuals (the Max-sweep doesn't close yet — the UMapProperty/
  FCharacterCustomizationSaveData serializer from IDA closes it), SectionsValues
  placement, the FGuid-vs-DesignDataId 32/128-bit forms, the pawn-root prelude
  command-1 value, and the cmd-48+ visit tables (the Alignment/OwnerInfo expansions).

**Files:** `src/Aoc.GameServer.Tests/TmpMorphBlockDecode.cs` (the IDA-grammar decoder;
output `Debugging/output/morph_block_decode.txt`), `Debugging/output/schema_net_props.py`
+ `schema_net_props.txt` (the per-class Net-prop tables), `schema_infos_and_pcs.txt`.
**E-C impact:** the synthetic emitters can emit flag=0 chains (the 32-bit skip fields
and the high-command expansions are all avoidable); the walk values follow the pinned
serializer widths; the changelist entry framing is the last structural gate.

### 2026-10-16b — E-B: the changelist + the morph-map count CLOSED (varint counts; the S=168 raw model disproven)

**Changelist framing closed (IDA + sweep):** sub_14F5CB0 (SetData) COPIES the entry payload
out of the main reader via the slot-49 raw-bulk read — the main reader advances by
NumPayloadBits — so the changelist framing = [slot-50 bounded handle][slot-51 len
varint][len bits] until AtEnd. The 972 BaseCharacterInfo residual ([27..2868)) now CLOSES
EXACTLY at Max=513/514 with **4 entries** (handle 0 len 48, handle 512 len 32, handle 0
len 0, handle 448 len 2682 — the handles = channel-wide record indexes per mode B's
Max = rangeStart+1+count). The earlier "field-grammar CLEAN at Max 481..512 (24 entries)"
was a coincidental reparse of the CHAIN BITS from bit 0 (its handle-48 = the [flag][ord-12
SIP] bits; its len-30 = the [bHideNameplate][status-15] bits) — the chain interpretation is
the truth (real CharacterInfo bools). Sweep-bounds bugs fixed (the earlier IndexOutOfRange
aborted the Max sweeps silently).

**The TMap count law: the counts are slot-51 VARINTS, not raw u32.** The morph-map count =
varint@8170 = 83 (16 bits) — the u32@8172=41 was an overlap artifact. Probes also found
varint@7620=15, varint@7641=16 in the pre-map region — the struct's array counts
(DecalData/DecalBlendGroups) are varints too, which is why every raw-u32-count struct-start
scan failed. The pairs start @8204 (after an 18-bit gap of zeros).

**The pair decode is CLEAN end-to-end**: 12 morphs decoded with [i32 len][ANSI][u8 0]
[i32 FNameNumber][f32 weight][1 pad]: 'Nose_Bridge_Hooked' num=1 w=0, 'Temples_Sharp'
num=1 w=1, 'Temples_Width' num=0 w=-0.7, 'Cheekbone_UpDown' w=0.74, 'Cheeks_Fat'
w=0.0518, 'Jaw_Corners_UpDown' w=0.4417, 'Jaw_Corners_InOut' w=0.5717... — real slider
values. The pre-map region [~1682..~7600] = ~34-bit repeating patterns = the chain's
intervening visits (the AppearanceIDs element walks with COMPRESSED DesignData IDs —
NOT raw 128-bit FAppearanceIds, NOT raw-i64 scalars).

**Disproven this round:** S=168 with raw scalar widths (the floats decoded as garbage);
the "empty SharedAppearanceInfoId" reading (the ord-4 value = the 128-bit
FDesignDataObjectId — the chain continues into the expansion visits after it; the
status@+128 = 26 = the next visit).

**Remaining for E-C:** the struct's scalar-region grammar (the compressed i64/float
serializers — the ~34-bit patterns; next IDA target = the fork's SaveData/struct
serializer family, e.g. via the packed [1+4+5] GRC + varint-count pattern), the
GRC position (candidates @8150/8186 — Gender/Race/Class both decode validly), and
the changelist entry interiors ([1b flag][slot-51 handle if count!=1][params]).


### 2026-10-16c — E-B: the WRITER SIDE mapped (the changelog/full-tree forms confirmed from IDA)

**The server-side writers found via the slot-51 call-pattern hunt** (searching the
replication region for `call [reg+198h]` — every wire serializer must call the
reader/writer's varint slot):

- `sub_44ECCC0` = **the CHANGELOG WRITER**: per changed command `[ordinal varint]
  [varint NumValueBits][the value bits]`, with `[0][parent-ordinal]` headers between
  groups and a final `[0]` terminator — the exact writer counterpart of
  sub_3F2DC60's `[bounded handle][len][payload]` reads (the "handles" = the ordinals).
  Leaf values are produced by the property's SerializeItem (vtable+200) into a temp,
  then length-prefixed onto the wire.
- `sub_44EC2A0` = **the FULL-TREE WRITER** (the shadow-capture / open-state form):
  per command in order `[ordinal = idx+1][len varint][value bits]`; array parents
  serialize as sub-blobs with per-element ordinals + a `[count]` + `[0]` framing;
  bHidden cmds (cmd+29 & 4) are skipped.
- `sub_44D5530` = the ARRAY receive dispatcher (reads per-element ordinals, dispatches
  the full-tree handler; calls sub_44EC2A0/sub_44ED120/sub_44E6570/sub_44E55B0).

**The two leaf-value forms on the wire (now fully IDA-grounded):** the CHAIN
(driver/walker) reads values BARE via SerializeItem on the live reader (live-proven:
the ch3 guid anchor sits at a fixed bit position — a length prefix would shift it);
the CHANGELOG/entry payloads are LENGTH-PREFIXED standalone SerializeItem blobs.

**The morph block chain confirmed deeper:** [flag 0][ord 4][128-bit FDesignDataObjectId
(SharedAppearanceInfoId)][status = 26 @137 — VERIFIED] → the walk continues into the
AppearanceIDs array region; its serialized value (from ~bit 145) shows ~48-bit-period
structures with zero runs — the compressed array/ID form (the raw-u16-at-145 probe
read garbage, so it is not the walker's bare-u16 array form; it is the property-level
serialized array). The 4-entry changelog close (2026-10-16b) + the pair grammar stand.

**Remaining for E-C:** the primitive serializers (the vtable+200 implementations for
UInt64/UArray/UMap/UStruct properties — the compressed i64/float forms behind the
~34/48-bit patterns). The next dig anchors: the property-class vtables (the type-code
compare functions sub_44BEA40/BA0/A80/C70 sit in the same class vtables as their
SerializeItem slots), or xref the walker's `+200` call sites to enumerate the concrete
vtable fillers.


### 2026-10-16d — E-B: the named-mode reader decoded (sub_44E55B0) + docs resync

**Documentation resync (the user's ask):** the 100%-verified grammar now lives in
`docs/wire/ReplicationGrammar.md` **S2.7 (the walk-chain grammar)** and **S2.8 (the
property changelog)** — both explicitly marked verified-vs-open; `docs/GRAMMAR_PARITY_PLAN.md`
carries the E-B progress block. STATUS 2026-10-16a/b/c remain the chronological log.

**sub_44E55B0 (the named-mode nested reader) decoded** — the third read path, completing
the reader triangle: per record `[slot-51 varint = index+1 (0 = terminator, bounds-checked
against the descriptor count)]` then `[slot-51 NumPayloadBits]` then SetData (sub_14F3CC0 =
the reader-side copy twin), then the command located by hash match: leaf values via
sub_44E6B90 (SerializeItem from the SUB-READER = the length-prefixed standalone form);
array parents as `[count varint <= 0xFFFF][per-element ordinal varint][recursive
sub_44E55B0]`. The mode selector = the descriptor+240 bit (the same bit routing the driver
to sub_44E5420); ch19's component blocks run the PLAIN path (mode B changelist = the
bounded slot-50, consistent with the Max=513 close).

**sub_14F3CC0 = the reader-side SetData** (copy N bits into a sub-reader) — plumbing, not
a value decoder; the S2.5 note "the value is read by sub_14F3CC0" refers to the copy.

**The ord-4 128-bit value decomposed empirically:** the region [9..137) is a byte stream
`00 00 E6 1C D5 E4 29 54 | 0E BA 16 00 00 00 00 00 | 00 00 00 A4 34 41 FB ...` — the first
8 bytes BE-decode to 0x0000E61CD5E42954 (a 48-bit-range value with the 16-zero prefix —
the DesignData-ID alignment), at the OPPOSITE bit-endianness from the raw LSB-first i64s
(the visit-23 i64 0x000062CEC20F5679). The ord-4 property's serializer is therefore NOT the
plain raw-i64 form — settling it requires the vtable+200 primitive serializers (next dig).

### 2026-10-12e — E-B: the PRIMITIVE SERIALIZERS cracked (FFloatProperty = 64 wire bits; the dispatch chain end-to-end; the morph block = a SEQUENCE OF CHAINS)

**The property-serialization dispatch chain, decompiled end-to-end (name-verified).**
Walker → `FProperty::SerializeItem` (vtable+200) = the shared wrapper **sub_16DE940** →
per-class thunk (vtable+192, all `jmp [adapter_vtable + slot*8]` 4-instruction thunks) →
the archive **adapter** (ctor sub_14EBF40, vtable off_9E22E70, wraps the live reader at
+8) → per-type reader slots → `slot 48 (sub_14F48E0) = read N bytes` → `slot 49
(sub_14F5140) = read 8×N raw bits` — every primitive bottoms out in the raw-bit reader.
Reader widths: 1B (0x14F46A0), 2B (sub_14F46E0), 4B (sub_14F05C0), 8B (sub_14F4730) — each
with a fast byte-aligned path, a bitwise path, and a **byteswap/BE path** (sub_14E7250/
sub_14E72C0/sub_14E7320) gated on the archive byte-order flag = **reader+0x2A bit0**.

**The gen-code property-class enum** (from the per-class static getters, each carries the
class-name string): 2=FInt16Property(→2B), 3=FIntProperty(→4B), 4=FInt64Property,
5=FUInt16Property, 6=FUInt32Property, 7=FUInt64Property, **0xA=FFloatProperty → the 8-BYTE
reader ⇒ FLOATS ARE 64 WIRE BITS** (not 32!), 0x14=FStrProperty → the string form
(sub_1340770: `[i32 count: negative⇒UTF-16, positive⇒ANSI incl NUL][raw chars]` — matches
the TMap-key decode), 0x16=ArrayProperty (144B alloc, inner@+120, +200 = the array
serializer sub_16D55F0: [raw u32 count → resize → per-element ctor → per-element
vtable+176]), 0x17=MapProperty (2 inner params). STALE-IDB CAVEAT: the IDB's FInt64Property
thunk (0x1610130) jumps to the 4-byte reader slot — the IDB is an older build (its
FDesignDataObjectId = 56 bytes ≠ the live 24B {i64 Guid, i64 TypeId, FName Name}); the live
Int64 thunk needs a runtime check. The walker's step grammar also re-pinned from
sub_44E6570: leaf = [value][status slot-51][if ctx-flag: +32 raw discarded]; array parent =
[u16 raw count][sub_44E0900][status][if flag +32].

**Fixture proof — the morph block = a SEQUENCE OF CHAINS** (TmpMorphBlockDecode
SchemaWalks, int64=64b + float=64b): chain1 `[0..217)` = `[flag 0][ord 4][128b
FDesignDataObjectId][s26 @137][64b float][s0]` — the float=64b model is the ONLY one that
closes chain 1 (float=32b desyncs into a 40-bit garbage status); chain2 = EMPTY
`[flag 0][ord 0]` `[217..226)`; chain3 `[226..379)` = `[ord 16 Eyebrows i64][s30][ord 30
FacialHairRootColor i64][s0]`; chain4 `[379..)` = `[ord 18 HeadHairRootColor i64][…][s80]`
— **status 80 = an element-range visit (64..187)**: mid-walk handover into the map/array
element sub-ranges (the FaceMorphWeightMaps pairs). The 972-style changelist does NOT
close the morph block (no Max fits [217..26950)) — both structures are real; the selector
is open. The changed DesignData-ID i64 members arrive spread across chains.

**Open for the next round:** the element-chain grammar for visits 64..187; the float byte
interpretation inside its 64 bits (chain-1 bytes `41 FB C9 0E 67 F3 43 01` — first 4 as
BE-f32 = 31.75 (sane) but neither store form lands it in the f32 slot; the map-pair floats
are 32-bit — leaf vs map-value width difference unresolved); the live Int64 thunk slot;
the ord-4 endianness (first u64 clean only as BE, second only as LE — mixed, open);
finish the chain enumeration to bit 26,950. Docs: `wire/ReplicationGrammar.md` §2.7
(dispatch chain + chain-sequence law + the refreshed open list).

### 2026-10-17a — E-B: the chain-sequence law validated at scale + the element-region structure (2458/26950 walked)

**The chain-sequence law CONFIRMED at scale.** SchemaDfs (the new schema-aware DFS in
TmpMorphBlockDecode: type-determined widths — bool 1b, i32 32b, i64/f32 64b, enum
ceil(log2(CCount)), ord-4 128b; array parents [u16 count][status]; chain ends validated by
the NEXT chain header [flag][ord-SIP] reading a sane ord) walks 18 validated steps through
SIX consecutive chain headers to bit 2458: `[ord18 HeadHairRootColor i64][s80] →
ELEMENT visits → [v32 FacialHairContrast float][s0] → CHAIN ord0→ord120 → ELEMENT →
CHAIN ord96 → ELEMENT → CHAIN ord96 → ELEMENT → CHAIN ord112 → ELEMENT → CHAIN ord96 →
ELEMENT → [v31 FacialHairTipColor i64][s0] → CHAIN ord0→ord24` — then dies @2450.
Chain 4's earlier close @612 was REFUTED by the next-header check (ord 910510) — the
chain-sequence IS the validator; closes on zero bytes are luck.

**Element-region findings:** FAppearanceId (SDK) = 24B {RecordGuid i64, TypeId i64, Pad 8B}
— a 192-bit element leaf (the full struct) validated one chain ([460..652) → s21 → float →
s48-element → s0 → next ord 2). The deeper walk shows the element region = MANY smaller
[value][status] steps the DFS fuses into fat widths (256/224/96/48b) — the per-ELEMENT step
grammar (which array the 64..187 visits ride + the per-element command count) = the
remaining blocker (next IDA dig: the descriptor's command-list builder).

**The DesignData Guid namespace:** LE u64s 0x05429Exxxxxxxxxxxx across 4+ samples (the
ord-4 Guid 0x5429E4D51CE60000, the OwnerInfo ord-63 0x5429E6F8B7FF0E43, an element value
0x05429E6B4963C000) — a ~20-bit namespace + id, LE-confirmed. The region [~2386..] holds
a repeating ~10-byte pattern (0x003FDE4E64C00000 ×2 at period 10B) — likely decal/section
float fields. Docs: ReplicationGrammar.md §2.7 (this entry's laws folded into the open list).

### 2026-10-17b — E-B round 8: the ENTIRE chain grammar IDA-decoded (sub_44E4A40 = the chain driver); the flag bit = the +32b-discard gate; the ord table pinned by five name anchors; the flat-struct candidate refuted; the 83-pair map CONFIRMED

**The chain driver = sub_44E4A40** (called per chain from sub_3F2F820 @0x3F2FA96, right
under the log string "Server received RepLayout properties"). One chain:
`[1 flag bit]` → becomes the walker-ctx `a1+0` byte — **the "+32 raw bits discarded
after EVERY ord read" gate** (that is what the flag means; the round-7 fixture chains all
had flag=0 so no discards fired) — then `[slot-51 varint: the first ord]` (+32 if flag),
then the walker sub_44E6570 over a FRESH walk state `[0, count-1)` with counter=0. First
ord 0 = an empty chain (the walk skips everything → returns 1 → sub_44E4A40 returns 1 only
for this case). sub_44E4A40 routes to the named mode (sub_44E5420 → sub_44E55B0) when the
descriptor's +240 bit0 is set; the ch19 morph block runs the PLAIN path.

**The walker (sub_44E6570) semantics, final:**
- the counter (`a2+44`, a WORD) counts ITERATIONS, ++ per visited command including
  skipped ones; a skipped PARENT jumps `v4` to `cmd+8` (ONE counter slot for its whole
  subtree) — so the counter ≠ the command index once any parent has been skipped.
- the expected ord lives at ctx `a1+144`, SHARED across the whole walk including element
  recursions; every record's trailing ord read updates it.
- a leaf record = `[value via vtable+200 SerializeItem][ord varint]` (+32 when the flag
  bit is set). A parent record = `[u16 count raw][ord_A]` (+32 if flag); ord_A ≠ 0 → the
  per-element walks over `[parent+1, cmd+8-1)` — the element counter RESETS to 0 per
  element while the expected stays shared — and the pending ord MUST be 0 when all
  elements finish (else the walker returns 0 = abort); then the jump + `[ord_B]`.
- ord 0, or any ord the counter can no longer reach, ends the walk (skip-to-end); the ord
  is still consumed from the wire. The next `[flag][ord]` starts a fresh walk — this is
  why ords restart and can go "backward" between chains.

**The leaf handler sub_44E6B90:** `cmd+28` is NOT just a leaf flag — it is the data-kind
code (0 = parent; 2/3 = 16/32-bit ints, 4 = float, 5/9 = 32-bit, 6/0x15 = 8-bit, 7/0x14
= 64-bit, 8 = object ref, 0xA..0x12 = three-double vector/rotator types = 24 bytes on the
data side, 0xC/0xE/0xF/0x13 = custom comparators, 0x17 = 64-bit, 0x19 = object-record
special). cmd+22 (u16) indexes the 48-byte property records (+8 = FName, +28 = an
associated command index for types 7/10, +36 = mode flag, +40 = ArraySize, -1 =
dynamic). The leaf reads its value via vtable+200 then compares against the shadow and
marks dirty — no extra wire bits.

**The ord table for the ch19 appearance component — five name anchors all consistent:**
bReplicates=1, bIsActive=2, AppearanceIDs(parent)=3, SharedAppearanceInfoId=4 (128b =
{Guid,TypeId}), the CharacterCustomization struct-parent slot=5, then the 37
FCharacterCustomizationSaveData members at ords 6..42 in exact SDK order (PresetGuid=6,
…, Eyebrows=16 ✓, HeadHairRootColor=18 ✓, FacialHairLipLength=26 ✓,
FacialHairRootColor=30 ✓, FacialHairContrast=32 ✓, NailOpacity=35, DecalData=36,
DecalBlendGroups=37, Gender=38, Race=39, Class=40, FaceMorphWeightMaps=41,
SectionsValues=42, bForceHideHeldItems=43). The component has exactly 6 net properties
(schema dump), and PresetGuid at ord 6 (base M=6) makes every anchor land.

**WalkerSim (the exact simulator, TmpMorphBlockDecode.WalkerSim) results:**
- f64/64-bit-float variant: chains 1–3 parse EXACTLY (ord4 → ord26 → ord0; ord16 → ord30
  → ord0), chain-4 head (ord18 → ord80) — the ord-4 values are the 0x5429E4D5/E57 guid
  family; the scalar floats are TRUE 64-bit doubles (SkinColorPigmentation = 0.4694,
  NormalDetailStrength01 = 0.6427 — sane values, so FFloatProperty = 64 wire bits is
  value-confirmed, not just width-confirmed).
- The flat-struct S=168 candidate is REFUTED: its values are garbage (PresetGuid
  0x0000000287E6CE1D, DecalData count = -239606219) and it crashes mid-walk. The earlier
  "arithmetic-exact" note was wrong.
- The 83-pair FaceMorphWeightMaps map IS REAL: walking pairs from 8204 with
  `[32b len][chars+NUL][8b][32b num][32b f32][1b pad]` yields sane names and weights
  ('Nose_Bridge_Hooked' 0, 'Temples_Sharp' 1.0, 'Cheekbone_UpDown' 0.74,
  'Jaw_Corners_UpDown' 0.44, 'Chin_Wide' 0.16 …) — the DFS extent form "b" is the right
  per-pair shape at the value level.
- The mid-block [~460..8160) = the decal-array region: the 0x003FDE4E64C0 guid family
  appears in a tight run of six @2386..2714 with 64/72-bit gaps (back-to-back 64-bit
  values with occasional 8-bit ord varints between), a ~72-bit periodic repeat of the
  F7EA2BF8-family bytes over [2900..3532), small counts 13–16 scattered at [7604..7970]
  (u16@7700 = 15 = a plausible [u16 count] for DecalData with 15 decals), and GRC + map
  head candidates at [8150..8204). The v1 sim's "SectionsValues@1733 count=10" close is
  refuted (the guid run sits inside its extent — a lucky close). The exact mid-block
  record form — most likely the ord-36 parent record with [u16 count=15] + element walks,
  or the FArrayProperty serializer path (sub_16D55F0 = [raw u32 count][per-element
  vtable+176], a DIFFERENT serializer slot from the chain form's vtable+200 — which
  would explain the 32-bit floats in the old flat arithmetic) — is the single remaining
  open item, targeted for round 9 with the aligned-byte dumps of [2380..3600) and
  [7600..8210) plus the sub_16D55F0 element-serializer dig.
- The ords 80/84/85/96/112/117/120/124/126/127 in the mid-block all fit the flat-instance
  numbering 44+11k+m (decal instance k, member m) — e.g. 96 = d[4].Color where round 7
  saw the 0x05429E6B4963C000 guid — but the instance member widths cannot be 64-bit
  floats (garbage values), so the instance serializer ≠ the chain-form serializer.

Docs: ReplicationGrammar.md §2.7 (round-8 laws). Simulator: TmpMorphBlockDecode.WalkerSim
(4 variants: float 64/32 × map form a/b).

### 2026-10-17c — E-B round 9: the MID-BLOCK CRACKED — the decal elements = the NATIVE flat form (32-bit floats, 424b layout, decal[1] all-sane at S=1091); the array-leaf serializer sub_16D55F0 = [u32 count][elements via vtable+176]

**sub_16D55F0 (the FArrayProperty SerializeItem — the vtable+200 slot of an array-kind
command) decoded:** a version/name skip-gate, then `[raw u32 count]` (slot-48 4 bytes) →
resize → per-element constructors → then per element the INNER property's **vtable+176**
slot — a serializer slot distinct from the chain form's +200. The +176 path is the NATIVE
serializer: for the decal struct that means the flat per-member form with 32-bit floats,
not the chain form's 64-bit doubles.

**The mid-block decal run — CONFIRMED by the grid-fit sweep (probe f in
TmpMorphBlockDecode):** at S=1091 the element reads with every field sane —
Guid=0x5429E5CF58CC0008, Strength=1.0, ScaleU=0.1, ScaleV=0.1, SlotIndex=0,
MergeSectionMaterialBase=0x5429E49AF82400AD, OffsetU=0.405182, OffsetV=0.607257,
Angle=0, Color=0x5429E6B4963C000C, Discoloration=1.0 — and its three i64 fields land
exactly on the 9E42-family scan hits (1091, 1259, 1419: the Guid→Merge = 168 bits,
Merge→Color = 160 bits spacing of the flat layout). The element layout = 424 bits:
[Guid 64][Strength 32][ScaleU 32][ScaleV 32][Slot 8][Merge 64][OffU 32][OffV 32]
[Angle 32][Color 64][Discoloration 32].

**The per-member presence gating:** the 9E42-family guid starts across the block =
{9, 366, 431, 595, 661, 826, 891, 1091, 1259, 1419, 1516, 1684, 1844, 1975, 7758} — the
gaps vary (65, 164, 66, 165, 65, 200 … and 168, 160, 96/97 for the full elements) —
members whose value is present consume their width, absent members only their presence
bits. That also explains the FF7EA-periodic regions [~2940..4530) (runs of presence bits
for unchanged members) and the 003FDE4E-family back-to-back run [2386..2714) (six
consecutive 64-bit values with occasional 8-bit ord varints — the changed-member
records of another array region). The ~41-bit greedy-walk periodicity over
[510..4530) = chains of flag=1 headers with their 32-bit discards.

**Net effect on the model:** the ch19 morph block = [the chain head 0..~366 with the
scalar-member records] + [the decal/blend array region in the native gated form
~366..~8160] + [the GRC + the 83-pair FaceMorphWeightMaps map (8204..26943) + the tail].
The scalar-member chain records use the +200 form (64-bit doubles); the array elements
use the +176 native form (32-bit floats) — the round-8 "mixed widths" contradiction is
resolved. The single remaining grammar item = the exact per-element presence-bit
grammar (sub_44EF550 — the ord-less per-element walker — is the next dig), plus fitting
the joint frame end-to-end to 26,950.

### 2026-10-17d — E-C round 10: sub_44EF550 decoded (no presence bits anywhere) + THE SYNTHETIC MORPH-BLOCK EMITTER SHIPS (MorphBlockSynthesizer: Build/Parse, byte-exact head chain + FaceMorph pair vs the fixture, the AOC_SYNTH_MORPH wiring)

**sub_44EF550** (the ord-less per-element walker from sub_44EF330's array loop): iterates
the cmd range with NO presence bits and NO ords — leaves = an unconditional vtable+200
value read (with the quantized-table fast path), parents = sub_44EF330 ([u16 count] +
recursion), the same parent-jump (`v4 = cmd+8 - 1`). So neither walk form has per-member
presence bits: the mid-block's varying guid gaps = the interleaving of changed records,
not a bit-gated grammar. With round 9 this completes the receiver grammar the emitter
needs.

**MorphBlockSynthesizer (E-C, new):** the semantic `AppearanceCustomization` model (the
SharedAppearanceInfoId pair, the 30 scalar members as nullable fields, the decal/blend
lists, Gender/Race/Class, the two maps, the bool) with `Build` (the chain writer) and
`Parse` (the reader twin). The emitted form: `[flag 0][ord 4][id 128b][ord <first
scalar>]…[ord 0]` — the ord-4 record merged into the scalar chain, matching the
fixture's own chain-1 layout — then the tail chain (ords 36..43: the arrays as
data-kind-0x16 leaf values `[u32 count][native elements]`, the 1/4/5-bit enums, the
FaceMorphWeightMaps `[SIP count][pairs]` and the SectionsValues `[SIP count][pairs]`),
then the terminating empty chain. The scalar floats = 64-bit raw doubles (the +200
form); the array elements = the native 32-bit-float 424-bit decals / 160-bit blends
(the +176 form).

**MorphBlockSynthesizerTests (6, all green):** (1) the full round-trip over every member;
(2) the head-chain layout = the fixture's validated chain-1 bit-for-bit ([flag@0][ord4
@1][id @9][ord26 @137][float @145][ord0 @209], and the first 145 bits are BYTE-EXACT
when the values match); (3) the FaceMorph pair-0 form reproduces the fixture's own 249
bits at 8204 exactly ('Nose_Bridge_Hooked', num=1, weight=0, pad=0); (4) the partial
build omits unset members; (5) the fixture extraction (26950b); (6) the E-C WIRING:
`ReplaceMorphBlockPayload` splices the synthesized payload into the region-955 content —
the spliced stream walks to the same block set with the morph block's payload = our bits
and round-trips. Two C# traps root-caused along the way: Ue5BitReader is a ref struct
(by-value helper params never advanced the position — all helpers take `ref` now) and a
switch expression with bare nullable numeric arms unifies to float? (ulong→float is an
implicit conversion — the arms are explicit `object` now). The block-splice's
NumPayloadBits SIP length detection validates by decoding back to the known payload
bits (a bare backward bit0-scan overshoots into the preceding guid's bytes).

**The live wiring:** `AppearanceChainEmitter.BuildChain` now checks `AOC_SYNTH_MORPH=1`
and swaps the region's morph-block payload for `DefaultCustomization()` (the capture's
own SharedAppearanceInfoId design IDs + a sane member set + a 12-name FaceMorph sample
+ 1 decal/blend + the sections). Default OFF — the live-proven verbatim path stays the
default until the live run validates the synthetic block. The remaining E-C scope: the
83-name FaceMorph set harvested from the fixture into a resource, and the other eight
region blocks' emitters (the SNA + the actor-root/RandomChar/CombatInfo blocks) to
retire the verbatim region probe entirely. Suite: 441 passed / 0 failed / 5 skipped
(live-only), 2026-10-17.

### 2026-10-18a — E-C round 11 (the live gate): the AOC_SYNTH_MORPH run failed with the KNOWN FATAL; root cause IDA-pinned in-session — the morph block = ONE chain + the changelist; the fix shipped (the one-chain form)

**The live run (AOC_SYNTH_MORPH=1, 2026-10-18T18:21):** the chain wiring WORKED — the
log shows the fragA exports resolving, the component created FRESH
("InternalLoadObject loaded CharacterAppearanceComponent ... Character Appearance"),
the replicator attached — and then:

```
LogRep: ReceivedBunch: Invalid replicated field 0 in CharacterAppearanceComponent
LogNet: UActorChannel::ProcessBunch: Replicator.ReceivedBunch failed. Closing connection.
```

—the known fatal (the CPF_Net/validity gate). The client returned to character select.

**Root cause (IDA, this session):** sub_3F2F820 (the component's ReceivedBunch) = the
chain driver sub_44E4A40 for exactly **ONE chain**, then a CHANGELIST loop over
sub_3F2DC60 (ReadPropertyChangeHeader — the round-4-5 record form, now fully decoded):
per record `[slot-50 bounded handle, Max = rangeStart + 1 + the range count][slot-51
NumPayloadBits varint][SetData(payload)]`, resolved to FProperty* = base + 24*(handle -
rangeStart); the loop's clean terminator = the function's FIRST check — `if
(reader.position == reader.limit) return 0` — and the caller treats that as SUCCESS.
Our previous layout = [chain A][chain C][an empty terminator chain]: the driver consumed
only chain A, and the changelist loop then read chain C's header bits as a garbage
record → the fall-through logged "Invalid replicated field 0" → the connection closed.
The genuine block = [ONE chain (the fixture's chain-1..N head)][the changelist records
whose payloads = the mid-block decal run, the GRC, the maps] — the round-4-era "chain +
changelist" model was right all along, now with the exact record form.

**The fix (shipped):** MorphBlockSynthesizer.Build emits chain A ALONE — the ord-4 id
record + the ascending scalar records, ending exactly at its trailing ord-0 — so the
changelist loop's first call hits the at-limit check and ReceivedBunch SUCCEEDS. The
arrays/GRC/maps are not sent in this block (the component defaults apply) pending the
changelist-record emitter, whose grammar is now fully known. The FaceMorph pair-0
byte-exactness test retired with the chain (proven + recorded in round 10); the head
chain remains byte-exact against the fixture's chain-1. Suite: 440/0/5.

**Next:** the live re-run (the component should now activate on our scalars — the
SharedAppearanceInfoId + the design IDs are the capture's own, so the meshes should
build); then the changelist-record emitter for the decals/blends/GRC/maps (the tail
writers are in place), and the 83-name FaceMorph harvest as the changelist payload of
the FaceMorphWeightMaps field.

### 2026-10-18b — E-C round 11b: the 2nd live run (the one-chain form) failed with the SAME fatal; the driver-vs-loop paths resolved by disasm; the unvalidated-i32 desync hypothesis; the chain-1 rung default shipped

**The 2nd live run (AOC_SYNTH_MORPH=1 via the CLI arg — the merged ch19 = 3841 bits vs
the run-1 7415 = the one-chain form DID go out):** the component created, the replicator
attached, then the SAME "ReceivedBunch: Invalid replicated field 0" → the close.

**The path resolution (raw disasm of sub_44E4A40's tail):** the chain driver's success
condition = `r15w == the walker's pending ord` — i.e., the chain must terminate with the
reader having read the ord-0 terminator (NOT "firstOrd == 0" as the round-8 decompile
rendered it). The driver's failure log = a DIFFERENT string ("ReceiveProperties: Invalid
property terminator %d" at off_AA7BFE0) which never appeared in the client log ⇒ the
driver PASSED in both runs; the printed "Invalid replicated field 0" = the CHANGELIST
loop's fall-through (the format at 0xa8aa7b0), whose %i = the record's +8 — a slot
sub_3F2DC60 never writes (stale stack, always 0). The error's real meaning: a changelist
handle that didn't resolve — the loop found the reader MID-PAYLOAD, not at the limit.

**The changelist-from-bit-0 sweep:** no Max ∈ [2..1200] closes the genuine's 26950 bits
exactly from bit 0 ⇒ the payload ≠ pure changelist records; the [chain][changelist]
model stands, and the genuine's [217..26950) = the valid changelist records (the
mid-block decal run / the GRC / the maps = their payloads).

**The desync hypothesis (the prime suspect):** a mid-chain leaf-width error leaves the
walk's reader mid-payload; the changelist loop then reads the leftover record bits as a
garbage handle → the fatal. The genuine's chains only ever carried the VALIDATED leaves
(the 128b ord-4 id, the i64s at 64b, the ord-26 float at 64b). Our run-2 chain also
carried the i32 records (RandomSeed/SkinSet at 32b) — NEVER fixture-validated (no
genuine chain contains an i32 record) and suspect per the stale-IDB Int64/Int32
reader caveat. The float width IS validated (chain-1's ord-26 = byte-exact).

**The rung default shipped:** DefaultCustomization = the fixture-validated chain-1
shape ONLY — [ord4: the id 128b][ord26: the float 64b][ord0] (217 bits) — plus a
server-side marker log ("[Sequencer] AOC_SYNTH_MORPH: the synthetic morph block (Nb)
spliced…") so the next run proves the form on the wire. The ladder: this rung → if it
passes, add the i64 members (chain-3-validated) → then the i32-width probe → then the
changelist-record emitters. Tests: the synthesizer 5/5 + the emitter tests 6/6.

### 2026-10-18c - E-C round 11c (the rung-1 live run): the failure MOVED INTO the walker and handed us the exact divergence datum; the ord-4 record = a 64-BIT guid leaf (LIVE-PROVEN); the 43-slot ord table REFUTED by the SDK dump; the 81-bit minimal chain shipped + the v46 walk-trace instrument staged

**The run-3 result (the 217-bit rung-1, AOC_SYNTH_MORPH=1):** the failure signature CHANGED - no
"Invalid replicated field", no "Invalid property terminator"; instead the client's own rich
walker diagnostic, then the close:
`LogRep Error: ReceiveProperties_r: Failed to receive property, BunchIsError - Property=CharacterCustomization, Parent=4, Cmd=8, ReadHandle=7`
(the component created fresh + the replicator attached, then the walk failed; the ch19 wire =
the 985-bit exports-only open + a completed 2609-bit partial = the SPLICED region size, so the
synthetic block DID go out - the spawn dump simply lacks the ch19 fragments; RemapGuid =
an in-place bit splice, provably unable to shift the chain).

**The print decoded (IDA):** the three wide strings at 0xaa7bbe0/bce0/be20 are ALL inside
sub_44E6570 (the walker = ReceiveProperties_r): #1 "Array Property" (an element recursion
failed), #2 "Array Property Improperly Terminated" (the element walk ended with a pending ord
!= 0), #3 "BunchIsError" (the LABEL_34 reader-IsError check after a MATCHED cmd's processing -
the one the live hit). The args (disasm-pinned): Property = the cmd's record name
(parents[cmd+22]+8), Parent = cmd+22 = the record index, Cmd = the cmd index v4, ReadHandle =
ctx+144 = the pending ord. So the live walk MATCHED a record at cmd index 8 owned by record 4,
with the last-read ord = 7.

**The driver (sub_44E4A40) fully decoded:** [1 flag bit] -> ctx+0 (the +32-discard gate),
[slot-51 varint first ord] -> the initial EXPECTED ORD, then the walker over cmds
[0, layoutCmdCount-1) with counter=0; the driver succeeds iff the walker's LAST ord read = 0
(v47 = the ctx+144 slot the walker keeps updating). The round-8 "firstOrd==0 = empty chain"
reading and the round-11b "r15w == pending" paraphrase are both superseded by the exact form.

**The SDK ground truth (the Dumper-7 dump, Extracted/*.jsonl + the SDK hpp):** the component
has SIX CPF_Net properties = the walker's records: 0 bReplicates, 1 bIsActive, 2 AppearanceIDs
(TArray<AppearanceId>), 3 SharedAppearanceInfoId (FDesignDataObjectId = {Guid i64, TypeId i64,
Name FName}), 4 CharacterCustomization (FCharacterCustomizationSaveData, the 37 members),
5 bForceHideHeldItems. The live print's Parent=4 = CharacterCustomization = EXACTLY record 4.
The old 43-slot ord table (one ord per property, "ords 6..42 = the members") is REFUTED - the
wire ords are the walker's per-visit counter over the flattened cmd tree, not a flat property
table. The record/ord space re-derivation = the v46 trace's job.

**THE LIVE-PROVEN WIDTH LAW:** the ord-4 record = a 64-BIT LEAF (the guid only). The next ord
read landed at payload bit 73 = 9+64, and the varint there decodes to 7 - the ONLY bit offset
in our 217-bit payload whose varint = 7, and the printed ReadHandle=7 names that value. So the
receiver consumed exactly 64 bits for ord 4; the old "128-bit {Guid,TypeId}" reading is DEAD -
the TypeId u64 was never part of the ord-4 record, and the fixture's OWN chain-1 bits @73
decode to the same 7 (the genuine's chain-1 = [flag 0][ord 4][64b guid][ord 7][the ord-7
record's bits...] - the old "[ord26 @137][float @145][ord0 @209]" tail was a misparse of the
ord-7 record region). What cmd the ord-7 matched (cmd 8, record 4) and why its value read
overran our 217-bit payload (while the genuine's 26950-bit payload absorbed it) = the one
remaining open item -> the v46 trace.

**The fix shipped (the live-grounded minimum):** MorphBlockSynthesizer.Build emits
[flag 0][SIP 4][the u64 guid][SIP 0] = 81 BITS - the ord-4 record alone, terminated exactly at
the ord-0, so the changelist loop finds the reader AT the payload limit = its clean exit
(sub_3F2DC60's first check). The TypeId write removed; DefaultCustomization = the guid only;
the Parse twin mirrors; the tests re-anchored (the fixture assert SipAt(fx,73) = 7 = the new
key live-proven anchor; the head byte-exact range = [0..73)). Suite: 440 passed / 5 skipped /
0 failed (the full GameServer project).

**The v46 instrument staged (Debugging/x64_bp_setup_v46_ch19_walk_trace.dd64):** six log-only
BPs (the v39-proven format: breakCondition 0, silent false, fastResume false) inside the driver
and the walker: the chain start (the first ord, the flag, the cmd range, the reader pos/limit),
the PER-VISIT site (the cmd index, the record idx, the kind, the end/jump target, the counter,
the expected ord, the reader pos - the FULL visit-by-visit trace = the ground-truth cmd table),
the matched-leaf value-read start (pos + limit = every leaf's wire width by subtraction), the
parent-path count, and both ord stores. ONE LOGIN = the complete cmd table + the walk that
fails/succeeds. Save the x64dbg log soon after login (the BPs fire for every replicated class).

### 2026-10-19 - E-C round 12 (run-4 + the v46 trace): THE 81-BIT CHAIN ACCEPTED LIVE; THE V46 WALK TRACE = THE COMPLETE CMD-TABLE GROUND TRUTH; RUNG-2 (the ord-7 struct) SHIPPED

**Run-4 (the 81-bit chain, AOC_SYNTH_MORPH=1):** the client ENTERED THE WORLD AND STAYED - no
ReceiveProperties error, no "Invalid replicated field", no close; the component loaded, the
replicator attached, the full ch19 tail (chSeq 1005..1021+) delivered. THE FIRST FULLY-ACCEPTED
SYNTHETIC MORPH BLOCK. The visual unchanged (expected): the 81-bit chain carries only the
id.Guid record - the CharacterCustomization property never got a value, so
OnRep_CharacterCustomization never fired and the appearance pipeline never started.

**THE V46 TRACE (x64dbg_TraceExecLogger_v46_ch19_walk_trace.txt, 14 chain walks, 942 visits):**
the complete ground truth fell out in one login:
- THE MORPH COMPONENT'S CMD LIST = 11 CMDS: [0]bReplicates(0x103) [1]bIsActive(0x103)
  [2]AppearanceIDs(a 0x000 PARENT, end=5: the element template = cmds [3,5)) [5]id.Guid(0x102,
  64b) [6]id.TypeId(0x102) [7]id.Name(0x107 FName) [8]CharacterCustomization(0x202 = a
  STRUCT-BULK LEAF: the WHOLE FCharacterCustomizationSaveData as ONE value) [9]bForceHideHeldItems.
  THE ORDS (the visit counter): 1/2 bools, 3 the AppearanceIDs parent (one slot), 4/5/6 =
  id.Guid/TypeId/Name, **7 = THE WHOLE CC STRUCT**, 8 = bForceHide.
- RUN-3's BunchIsError print FULLY EXPLAINED: our 217-bit rung's "TypeId" first byte (0x0E)
  decoded as ord 7 -> the walk matched cmd 8 (the CC struct-bulk leaf) -> the native struct read
  from bit 81 demanded far more than the 136 bits left -> the reader IsError -> the print
  (Property=CharacterCustomization=rec 4, Cmd=8, ReadHandle=7). Every field accounted.
- THE WHOLE-PAYLOAD LAW: EVERY traced block's initial chain ends with its ord-0 read EXACTLY
  at the payload limit (all 14 walks) - the initial chain consumes the ENTIRE payload; the
  changelist records = the DELTA-bunch form. The round-11 [chain][changelist-in-the-initial]
  model is superseded.
- LIVE-MEASURED LEAF WIDTHS (the LEAF->ORD pos deltas): 0x102 i64 = 64b; 0x103 bool = 1b;
  0x104/0x105 = 32b; 0x106 = 8b; 0x008 object = 128b; 0x30A 3-double = 192b; 0x115 = 1b;
  the 0x006 = 3b (an enum); the 0x107 FName and the 0x202 struct = VARIABLE (walk 12: four
  152-bit struct elements in a PCNT-4 array; walk 7: a 960-bit struct consuming its whole
  977-bit payload; the CC = [81..26942) = 26861b).
- THE ELEMENT-WALK ORDS: inside a parent's element recursion the ords climb 2,3,4... per
  element (the shared expected ord), the counter resets per element (walk 10: 56 x 64b
  elements + a 58-element array of {i64, i64, FName} triples).

**RUNG-2 SHIPPED:** Build now emits [flag0][ord4][the 64-bit guid][ord7][the struct value]
[ord0] when GenuineStructBits is set; ExtractGenuineStructBits slices the genuine struct
window [81..payloadBits-8) out of the fixture (the zero-tail analysis proves the ord-0 sits at
26942 exactly - a nonzero changelist region of zeros would fatal, and the genuine did not);
DefaultCustomization = the genuine guid + the genuine struct bits = A BIT-EXACT
RECONSTRUCTION of the whole 26950-bit payload (asserted by the new Rung2 test). The wire
path = the r12-era verbatim form; the difference = it now rides the PROVEN synth frame.
NEXT: the live rung-2 run (watch the marker "(26950b)", the trace's ord-7 LEAF->ORD delta =
the CC struct's true consumed bits, the OnRep firing, and whether the mesh builds - the
scaffolding dig if not); then rung-3 = the struct interior synth (the native member forms:
the round-9 decal/blend/map findings = the struct's members). The scalar-model members
(ords 6..35 of the old table) are RETIRED from the wire - they live INSIDE the ord-7 struct.
Suite 442/5/0. Debugging/output/morph_fixture_payload.bin = the dumped fixture for offline
analysis.

### 2026-10-19b - E-C round 13 (run-5): RUNG-2 ACCEPTED LIVE - THE WIRE SIDE OF THE MORPH BLOCK IS SOLVED; the scaffolding dig opened (the clothing-recreation path mapped from the log string); the v47 assembly-path instrument staged

**Run-5 (rung-2: the bit-exact 26950-bit reconstruction, AOC_SYNTH_MORPH=1):** ACCEPTED - the ch19
content completed at **NumBits Total: 29350** (the FULL genuine region size restored: the 985b
exports-only open + 7616x3 + 813 = the exact genuine fragment form), ZERO ReceiveProperties /
Invalid-replicated-field / close errors, the replicator attached, the client in-world and stable.
**The wire side of the ch19 morph block is now SOLVED end-to-end**: rung-1 proved the chain frame
(81b accepted), rung-2 proved the full form (the ord-7 struct slot carrying the genuine
customization data). The visual remains unchanged = the expected scaffolding gate (the r17-r24
finding: the CC data lands but the client-side assembly - the AssetLoader/merge pipeline - never
starts from our session state).

**THE SCAFFOLDING DIG (opened this round, from the genuine's "Recreating Clothing Actors" log
line):**
- The wide string "USkeletalMeshComponent: Recreating Clothing Actors..." @0xaaa2d10 (the log
  wrapper @0xaaa2ce8) -> **sub_4578990 = THE CLOTHING-ACTOR RECREATION**: guards = [comp+0xB4 bit0]
  and [comp+0xAF2]&2 (component flags), a global feature gate (qword_D864CC0), the mesh's
  [+0x4F0] LOD/material count > 0, the [+0xB58] child object, a UClass chain check, and the LAZY
  FACTORY at [child+0x150] (sub_1605900 creates it; vtable+824 creates the actor into
  comp+0xD00). Creates/recreates the clothing actors (+0xD00/+0xD08/+0xD18).
- Its callers: **sub_3E9DFB0 = the MESH-SET path** (SetSkeletalMesh-family: stores the new mesh at
  +0x960, refreshes bone/render state, then EITHER notifies the owner's [+0x1D0] object via
  vtable+2176 OR calls the clothing recreation directly + clears [+0xB02]&8 + sub_456D970), plus
  7 more sites + a VTABLE SLOT @0xdcb7438 (the recreation is also virtual).
- **The assembly chain's bottom rungs are mapped: the merge pipeline sets the pawn's skeletal
  mesh -> the mesh-set path -> the owner-manager notification OR the clothing recreation.** The
  missing top = what STARTS the merge (the HandleAppearanceDelta/AssetLoader question, r17-r24).

**THE V47 INSTRUMENT (Debugging/x64_bp_setup_v47_assembly_path.dd64, 5 log-only BPs, the
v39-proven format):** the clothing recreation @0x4578990 (comp + the existing-actor slot), the
mesh-set @0x3E9DFB0 (comp + the old mesh), OnRep_AppearanceIDs @0x4FA5E20, OnRep_
CharacterCustomization @0x5980430 (the delegate broadcast), and the lazy factory @0x1605900.
ONE RUN answers: do the notifies fire on our rung-2 payload, does the mesh-set ever run for the
pawn's mesh, and how far down the assembly chain our session gets. The next static dig (if the
chain stops early): the HandleAppearanceDelta/merge entry via the OnRep_AppearanceIDs body and
the delegate subscribers.

NEXT: the v47 live run (default args + the dd64 loaded); then either the merge-entry dig (the
chain stops at the notify) or the merge-guards dig (the chain stops inside). The rung-3 struct
interior synth (replacing the genuine struct bits with our own native member forms) = the
parallel wire track, now unblocked by the ord-7 form.

### 2026-10-19c - E-C round 14 (run-6 + the v47 trace): THE NOTIFIES FIRE - the chain stops BETWEEN the notify and the merge; the CC delegate broadcast decoded; the v48 instrument staged

**Run-6 (rung-2 stable, the v47 assembly-path BPs loaded):** accepted as run-5 (in-world, zero
errors). THE V47 TRACE (x64dbg_TraceExecLogger_v47_assembly_path.txt):
- **ONREP-CC fired ONCE and ONREP-AIDs fired ONCE - BOTH ON THE SAME COMPONENT** (0x20A16B8B980):
  the rung-2 payload's RepNotify chain is ALIVE - the ord-7 struct data triggers the notifies.
- **SETMESH fired 12x** on OTHER components (all oldmesh=0 - the world's NPCs/props assembling
  normally) - the mesh-set machinery works in our session; NONE of the 12 = the pawn's
  components.
- **CLOTHES (sub_4578990) and FACTORY (sub_1605900) NEVER FIRED** (the user confirmed the
  0x1605900 BP: no hits).
=> THE ASSEMBLY CHAIN STOPS BETWEEN THE NOTIFY AND THE MERGE: the data lands, the notifies
fire, but nothing downstream (no mesh-set for the pawn, no clothing recreation, no factory).

**THE CC DELEGATE BROADCAST DECODED (sub_5FF2DD0, from the r21 map OnRep_CC -> 0x5980430 ->
JMP here):** the invocation-list header at a1+0x538 {array ptr@+0, Num@+8, Max@+16, lock@+20},
16 bytes per invocation {obj, fn-ish}; the broadcast loop calls each live subscriber
([obj-vtable+96]) and compacts stale entries. **THE SUBSCRIBER COUNT = [a1+0x540].** If our
component's CC delegate has 0 subscribers, the CC OnRep's work never happens - the binding
(the setup path that subscribes) = the scaffolding gap for the delegate route.
**THE OnRep_AppearanceIDs TRAMPOLINE DECODED (sub_4FA5E20):** [a2+0x20] bookkeeping, then
TAIL-CALL [[component-vtable]+0x570] = THE BODY (the appearance-delta handler). The live
vtable diverges from the stale IDB (the r23 lesson), so the body address must be captured
LIVE: the v48 BP logs [[rcx]+0x570] at the trampoline.

**THE V48 INSTRUMENT (Debugging/x64_bp_setup_v48_delegate_and_body.dd64, 2 log-only BPs):**
(1) the broadcast @0x5FF2DD0 logging the delegate + THE SUBSCRIBER COUNT [rcx+0x540];
(2) the AIDs trampoline @0x4FA5E20 logging the component + THE LIVE BODY ADDRESS [[rcx]+0x570].
ONE RUN answers both: the delegate's consumer count (0 = the never-bound smoking gun) and the
delta handler's live address (subtract the module base -> the RVA -> the guards/AssetLoader
bail becomes statically readable at the live address).

NEXT: the v48 run (keep AOC_SYNTH_MORPH 1, load v48, save the log after entering the world).
If the count = 0 -> the dig = the subscriber BINDING site (the component's setup path: who
calls AddDynamic on the CC delegate - the genuine's component had it bound by some
client-side/registration path ours never runs). If the count > 0 -> the dig = the body's
guards (the AssetLoader/merge bail) at the captured live address.

### 2026-10-19d - E-C round 15 (run-7 + the v48 trace): THE SMOKING GUN LANDED - the CC delegate has ZERO subscribers; the AIDs body = decoded (the live RVA = the IDB's, the code identical); the v49 state-dump instrument staged

**The v48 trace:** `V48 BCAST d=000001BE11FE6A30 n=0 arr=0` and `V48 AIDSBODY comp=000001BE11FE6A30
vt=00007FF65022B0A8 body=00007FF64AFF2D80`.
- **THE CC DELEGATE: n=0, arr=NULL - ZERO SUBSCRIBERS, the invocation list never even allocated.**
  The OnRep_CharacterCustomization broadcasts into the void: the data lands, the notify fires,
  no consumer exists. THE BINDING PATH (who subscribes the CC delegate in the genuine) = the
  scaffolding gap for the delegate route.
- **THE LIVE BODY RVA = 0x5FF2D80 (base 0x7FF645000000) - WHICH IS THE IDB's sub_5FF2D80 EXACTLY**
  (the live vtable RVA 0xB22B0A8 also matches the r23 live read) => this region's code bytes =
  identical between the live build and the stale IDB, so the IDB decompilation = the live logic.

**THE AIDs BODY DECODED (sub_5FF2D80 = the OnRep_AppearanceIDs body):** everything is gated on
`sub_56F0E70([comp+0xC8], 1)` = "[comp+0xC8] is a valid, non-pending-kill object" - if that gate
fails the whole body is a NO-OP. On success: a virtual call (vtable+0x690), then the HANDLER
**sub_5FD2F10**: the same [comp+0xC8] gate (sub_56F0EC0), then a pending-list compaction (the
24-byte-entry array at comp+0x218/0x220 - the AppearanceId-sized records), then a dispatch loop
over **SIX sub-object slots (comp+0x6D0/0x6D8/0x700/0x708/0x710/0x740)** - each non-null slot
gets [vtable+0x588](comp, wrapped-obj with the FName key 0x91B45DFDD30B696). The r17 scrape
showed exactly this object set NULL/0 in ours (MergedMesh/AssetLoader/Skeleton/LODSettings/
MergeableMeshes) - so the dispatch iterates nothing.

**⇒ THE COMPLETE PICTURE: the wire data lands + both notifies fire, but the component's
CONSUMER state is unbound: [comp+0xC8] (the gate object), the six dispatch slots, and the CC
delegate's subscribers are ALL empty in our session - populated in the genuine by a client-side
setup path ours never runs. THE NEXT QUESTION = WHAT [comp+0xC8] IS AND WHO BINDS ALL OF IT.**

**THE V49 INSTRUMENT (Debugging/x64_bp_setup_v49_body_state.dd64, 3 log-only BPs):** the body
entry dumps THE FULL COMPONENT STATE at the notify moment - gate=[comp+0xC8], the CC count, and
the six slots in one line (the code-offsets valid live per the RVA match); plus the v48 BPs kept
(the broadcast count + the trampoline). ONE RUN: the complete unbound-state measurement, and
the gate object's pointer becomes identifiable (the user's memory reader / the class walk).

NEXT: the v49 run -> if gate=0 (likely): the static hunt = the [comp+0xC8] SETTER + the six
slots' setters + the CC-delegate AddDynamic site (the setup path - probably the component's
OnRegister/BeginPlay or a pawn-setup step the genuine runs from a client-side trigger).

### 2026-10-19e - E-C round 16 (run-8 + the v49 trace): THE ASSEMBLY PATH RUNS COMPLETELY THROUGH THE OnRep - the refresh resolves the skin set, the design guids are queued, the dirty flag is set; the remaining missing link = the queue DRAIN (the async-loader consumer); the BeginPlay hypothesis staged

**The v49 state line:** gate=000001B3EE794030 (A VALID OBJECT - the body's gate PASSES), ccn=0
(the CC delegate = still 0 subscribers), **s0..s4 = 5429E5BA4D760xxx-family DESIGN GUIDS**
(0x...76001B/788031/740005/76001D/76001A), s5=0.
- **THE SIX "SLOTS" ARE NOT OBJECT POINTERS - THEY ARE THE CUSTOMIZATION'S i64 DESIGN-DTO
  GUIDS, LIVE IN THE COMPONENT.** The handler's dispatch loop (sub_5FD2F10) queues each non-zero
  guid: sub_5FD28E0 (the vtable+0x588 apply slot, from the IDB vtable [0xB22B0A8+0x588] =
  0x5FD28E0) = **THE PENDING-QUEUE APPEND** ({guid, key, tag} into the comp+0x218/0x220 array)
  + **[comp+0x200] = 1 (the dirty flag)**.
- **THE vtable+0x690 CALL = sub_5FD3290 = THE FULL APPEARANCE REFRESH:** the reentrancy gate
  [comp+0x534]; the skin-set resolution sub_61D99C0() -> sub_580D810(ctx, 0x55A077F5C133D504,
  [comp+0x560]) - weak-ptr juggling; on success: the queue compaction + FIVE fixed part
  dispatches (the fields off the resolved skin-set object at +456/+648/+584/+616/+488) + the
  mergeable-mesh loop ([resolved+216..224], the 56-byte-stride array); on failure: the warning
  log "AppearanceComponent: %s failed to get skin set for adding skin appearance IDs"
  (off_B7E83A0 @0xB7E83C0).
- **THE LIVE LOG HAS ZERO "failed to get skin set" HITS => THE RESOLUTION SUCCEEDED - the
  refresh ran, everything was queued, the dirty flag was set.** THE ASSEMBLY PATH IS NOT
  BLOCKED AT THE NOTIFY AT ALL - it runs COMPLETELY through the OnRep.
- **⇒ THE REMAINING MISSING LINK = THE QUEUE DRAIN: the [comp+0x200] dirty-flag consumer
  that reads the pending [comp+0x218] queue, submits the design-DTO loads to the async
  loader, and applies the completed assets (the merge -> the mesh-set -> the clothing).**
  THE HYPOTHESIS (the r17+r22 synthesis): the drain exists and ticks, but bails on the
  component's **AssetLoader = NULL** (the r17 scrape) - because the component's
  **BeginPlay never ran** (the subsystem cache is a BeginPlay-time init; the standing
  "BeginPlay BP 0 hits" law + the partial-window begin-play law).

**THE V50 INSTRUMENT (Debugging/x64_bp_setup_v50_beginplay_gate.dd64, 3 log-only BPs):** the
PC's BeginPlay @0x6A8D2C0 (the v44/v45 standing signal, 0 hits ever - NOW THE DECISIVE CHECK:
if it fires, BeginPlay is not the gap; if still 0, the begin-play gate = the root), plus the
v49 body-state + the BCAST kept for correlation. NEXT: the v50 run decides the branch: (a)
BeginPlay fires -> the drain's AssetLoader guard = the dig (find the setter, the
sub_5FD2-cluster tick); (b) BeginPlay still 0 -> the dig = WHY the pawn/PC never begin play
(the partial-window law revisited: the open + the closed partial window should have fired it -
the begin-play trigger's own conditions). Also pending: the CC-delegate subscriber binding
(ccn=0 - the parallel empty-consumer route) and the gate object's identity (0x1B3EE794030 -
the user's memory reader can name it).

### 2026-10-19f - E-C round 17 (run-9 + v50 + the IDA receive-chain dig): ALL 10 PARTIAL WINDOWS COMPLETE ON THE CLIENT (the wire verified healthy end to end); THE BEGIN-PLAY DISPATCH FOUND at the sub_3F2A2A0 tail; the gate = v110, the actor-CREATION call's return; the v51 instrument measures the whole chain live

- RUN 9 (v50): the PC BeginPlay BP (0x6A8D2C0) = STILL 0 HITS (user-confirmed, runtime
  0x7FF64BA8D2C0); the instrument worked (V50 BODY + V50 BCAST fired, values identical to
  run-8: the gate object exists, ccn=0, s0..s4 = the 5429E design guids). AOC.log: ZERO
  "failed to get skin set"; the partial form still lands on ch3/19/4/5/14/114; the one
  InternalLoadObject "archive error parsing NetGUID" line at frame 401 is the standard
  benign first-lookup-miss (GlobalGMCommands_2 registers right after it).
- THE CLIENT-SIDE VERIFICATION: the AOC.log LogNetPartialBunch lines show TEN COMPLETED
  WINDOWS - ch3 (761->762, merged 1140 bits = the exports-only A consumed at arrival + the
  B content), ch19 (FIVE windows: 761->765 = 29350 bits = THE E-C MORPH SPLICE WINDOW,
  exactly the fixture reconstruction size; then 766->768 = 13338, 769->773 = 29903,
  774->777 = 18694, 779->790 = 78235), ch4 (761->762, 1533b), ch5/ch14/ch114 (388b each).
  Every initial logs "Received New partial bunch. It only contained NetGUIDs" (the exports
  consumed at arrival, the window starts at 0 bits) and every window CLOSES via the
  partial-final. The "Bunch Create" client lines print only for each channel's FIRST bunch
  (the channel-creation path) - their absence for the 762s is LOG GATING, not a parse
  failure. Round 40's "necessary but not sufficient" state persists through all the
  r49-r53 + E-C work; the r40 "remaining gate = the root blob" hypothesis is SUPERSEDED by
  the concrete dispatch-site finding below.
- THE IDA DIG: sub_3F2A2A0 = UChannel::ReceivedBunch. THE BEGIN-PLAY DISPATCH is at the
  post-bunch tail, gated on exactly TWO conditions (byte-decoded):
      test rcx, rcx              @0x3F2B16A   ; rcx = the channel's actor (NULL -> skip)
      jz   skip
      cmp  byte [rbp+0x168], 0  @0x3F2B16F   ; v110 - THE GATE
      jz   skip
      mov  rax, [rcx]            @0x3F2B178   ; the actor's vtable
      call [rax+0x5B8]           @0x3F2B17B   ; THE BEGIN-PLAY DISPATCH (vtable slot 183)
  v110 = the BYTE RETURN of the ACTOR-CREATION VIRTUAL: call [rax+0x358] @0x3F2A475 on
  X = *(connection+0x88), with r9 = &[rbp+0x150] (the out-actor slot), rdx = the bunch,
  r8 = the channel; the return stores at `mov [rbp+0x168], al` @0x3F2A47B. v110 is zeroed
  at entry and set ONLY in the OPEN path (the channel had no actor + the bunch has
  bOpen=1) - the dispatch fires ONLY on the actor-CREATING bunch. This is the mechanism of
  the partial-window begin-play law: the MERGED partial open is the creating bunch, so
  begin-play rides its tail.
- THE OPEN-PATH FLOW (sub_3F2A2A0, before the content blocks): no-actor + bOpen -> the
  creation call -> the failure paths close the channel (channel flag 0x40) -> on success:
  sub_3F3E000 (the actor/channel registration), channel vtable+1000
  (NotifyActorChannelOpen), and [actor+0x178] = [channel+0xA0]. The content blocks then
  process via sub_3F2F820 and the flow ends at the tail above. A per-block global check
  (sub_42361B0() == 1) can jump straight to the tail, SKIPPING the content - not the case
  in ours (the OnReps fire, so the content walks).
- THE CANDIDATES for the persistent 0-hit BeginPlay, in measurement order: (a) the
  creation call returns 0 (v110=0) while the actor still gets created; (b) the flow never
  reaches the tail; (c) the +0x5B8 target is a wrapper (a PostNetInit-style function with
  an inner gate) rather than the BeginPlay dispatch itself; (d) the dispatch fires for
  other actors but not the PC.
- THE v51 INSTRUMENT SHIPPED (Debugging/x64_bp_setup_v51_beginplay_dispatch.dd64, the
  v39-proven log-only format, 6 BPs): the creation call @0x3F2A475 (X/bunch/chan); the
  v110 store @0x3F2A47B (the return + the created actor = [rbp+0x150]); the gate test
  @0x3F2B16A (EVERY post-bunch arrival: the actor + the v110 byte); THE DISPATCH
  @0x3F2B17B (the actor + THE LIVE TARGET read from memory as {p:[rax+5B8]} - resolves
  the +0x5B8 identity per actor class at runtime); the PC BeginPlay @0x6A8D2C0 (the
  standing probe); the morph body @0x5FF2D80 (the correlation anchor).
- STATIC VTABLE NOTE: the class-generated data cluster at 0xB715400-0xB716A80 holds the
  AAoCPlayerController UFunction name/meta tables (ServerUnMakeMeAFluffyBunny,
  ServerSetNPCPathDebug, ...) and a long code-pointer run with 0x6A8D2C0 at 0xB716A38;
  whether that run is the class VTABLE or the exec-thunk table is ambiguous (under the
  0xB715C28-base hypothesis slot 183 reads as the 0x131C2F0 no-op stub, impossible for an
  inherited base implementation) - SUPERSEDED by the live target read; a second static
  reference to 0x6A8D2C0 exists at 0xDE53914 (likely the real vtable).
- NEXT: the v51 live run (same launch, AOC_SYNTH_MORPH 1; load v51; enter the world; save
  the log). Read the V51 CREATE-RET/GATE/DISPATCH lines: DISPATCH=0 hits -> the flow dies
  between the creation and the tail; CREATE-RET v110=0 on the PC -> the creation-return
  gate (dig the +0x358 callee on X); DISPATCH fires for the PC but BEGINPLAY-PC still 0
  -> decode the logged target (the +0x5B8 function carries an inner gate); DISPATCH fires
  for others but not the PC -> the PC-specific creation path.

### 2026-10-20 - E-C round 18 (run-10 + v51 + the PostNetInit decode): THE DISPATCH FIRES (5x, the PC included); the +0x5B8 slot = AActor::PostNetInit (self-named by its log format); the wall = one of its three inner gates; v52 logs every gate value live

- RUN 10 (v51): the PC BeginPlay still 0 hits, but THE DISPATCH AT THE ReceivedBunch TAIL
  FIRED FIVE TIMES - one per v110=1 actor creation (the PC's own creation = the first,
  v110=1) - and every one targets the SAME function 0x7FF648B89080 = RVA 0x3B89080. The
  sixth creation returned v110=0 with the out-actor = an ALREADY-EXISTING actor (a second
  channel resolving it - correctly no dispatch). THE PC's dispatch RAN => the wall is
  INSIDE the target. Correlation: the morph component's [comp+0xC8] gate object
  (0x1B418EB8020) = the SECOND created actor (the appearance channel's actor).
- sub_3B89080 = AActor::PostNetInit, NAMED BY ITS OWN LOG FORMAT ("AActor::PostNetInit %s
  Remoterole: %d" at off_A782C80); the 0 PostNetInit lines in AOC.log = the log's own
  suppression gate ([actor+0x180] == 4 for all five - all our dispatched actors share that
  role byte). THE INNER GATE CHAIN (byte-decoded):
      mov rcx, rbx; call sub_3B82890   @0x3B89105  ; GetWorld(actor)
      test rax, rax; jz skip           @0x3B8910A  ; world == NULL -> silent skip
      mov rcx, rax; call sub_47344D0   @0x3B89112  ; Gate C = the world-readiness check
      test al, al; jz skip             @0x3B89117
      -> sub_3B76DD0 = AActor::DispatchBeginPlay (entry @0x3B76DD0):
         [actor+0xDC] bit4 = a2; [actor+0xDD] = ([+0xDD] & 0x9F) | 0x20 (beginning-play);
         call [actor vtable + 0x478]  @0x3B76E5B  = THE BeginPlay VIRTUAL (slot 143);
         then sub_41802A0(world, actor, 1, 1) if [+0xDD] & 0x10.
  Gate A ([actor+0xDD] & 0x60 == 0x40 = already-begun) is idempotence only - it passes for
  first-time begins. Gate C = sub_47344D0(world): world[+0x1AD] bit0 AND the object at
  [world+0x50] (the PersistentLevel) has [level+0xC8] != 0.
- THE WORLD-STATE CONTEXT: sub_4736800 = UWorld::BeginPlay (the "Bringing %s up for play"
  log fired at frame 398 in AOC.log - THE BRING-UP RAN, 150ms before the first merged open).
  Its body sets world[+0x1AC] |= 0x80 (the "begun" bit) and a TRANSIENT [+0x1AD] |= 0x10
  (cleared on exit) - but NEVER [+0x1AD] bit0, the exact bit Gate C demands. Gate C is a
  STRICTER completion state set elsewhere (17 callers of sub_47344D0, incl. sub_4191960 =
  the per-level function the bring-up itself calls). THE SETTER HUNT: the byte-form OR
  patterns are empty; the 8-byte helper sub_3B1BD20 (`or dword [rcx+0x1AC], 1`) sets bit0
  of the byte at +0x1AC - the WRONG BYTE (a shared offset-coincidence helper, referenced
  from the ULightComponent table at 0xa6c8478 - a red herring); the correct imm-0x100
  81-family patterns are ALSO empty => the [+0x1AD] bit0 flag is set via a composed
  read-modify-write, not pattern-searchable statically.
- THE v52 INSTRUMENT SHIPPED (Debugging/x64_bp_setup_v52_postnetinit_gates.dd64, 9
  log-only BPs, JSON-validated): the tail dispatch; PostNetInit entry (the actor + the
  +0xDD bits + the role byte); the GetWorld return (the line's ABSENCE = GetWorld NULL);
  THE GATE C CALL logging BOTH HALVES LIVE (world[+0x1AD] bit0 + the [+0x50] object's
  [+0xC8]); the verdict; DispatchBeginPlay entry; THE BeginPlay virtual call (the live
  target read {p:[rax+0x478]}); the PC BeginPlay body; the morph body anchor.
- NEXT: the v52 run - the per-actor chain lines name the killer directly: (a) PNI-WORLD
  absent -> GetWorld NULL (the actor's Outer/Level linkage - dig the creation fork's Outer
  assignment); (b) GATEC begun=0 -> find what sets [+0x1AD] bit0 (a hardware watchpoint on
  the world byte, or the sub_47344D0 caller cluster); (c) begun=1 but lvlC8=0 -> the
  [+0xC8] field's setter; (d) verdict=1 but the BEGINPLAY-CALL target != 0x6A8D2C0 for the
  PC -> the AoCPlayerControllerBP_C vtable slot-143 override question.

### 2026-10-20b - E-C round 19 (run-11 + v52 + the actors-initialized decode): THE ROOT CAUSE LIVE-PROVEN = world[+0x1AD] bit0 (bAreActorsInitialized) NEVER SET; the world-side mechanism fully decoded (SetActorsInitialized + the four catch-up drivers that also dispatch BeginPlay); v53 measures the drivers

- RUN 11 (v52): the chain resolved exactly - all five dispatched actors (the PC
  included) pass Gate A (flagsDD=3) and Gate B (GetWorld = one valid world), the
  level object valid and its [+0xC8] nonzero - and ALL FIVE die at begun=0:
  world[+0x1AD] bit0 = 0 for the ENTIRE session. The single root cause of the
  universal BeginPlay 0-hit law, live-proven per-actor. (PNI fired 10x vs the 5
  tail dispatches: the other 5 PostNetInit calls come from the second +0x5B8 site
  inside sub_3F33E80.)
- THE WORLD BYTE CLUSTER (named via UWorld::CleanupWorld's own log strings
  "UWorld::CleanupWorld called twice or called without InitWorld" / "...called on
  a world that has begun play"): +0x1AB bit6 = bIsWorldInitialized, +0x1AC bit7 =
  bBegunPlay (set by the bring-up sub_4736800), +0x1AD bit4 = the BeginPlay
  transient, bit5 = tearing-down (UWorld::BeginTearingDown sets it; its logs
  "BeginTearingDown called twice for %s!" / "BeginTearingDown for %s" name
  sub_47273A0), bit0 = THE Gate C flag = bAreActorsInitialized.
- THE SETTER FOUND: sub_4747430(world, bool) = SetActorsInitialized - the composed
  RMW at 0x474745E ([+0x1AD] = arg | (byte & 0xFE)) plus a SUBSCRIBER BROADCAST
  (the world+0x528 delegate list, 16B entries, [vtable+96] per subscriber).
  Invisible to the byte-pattern searches because the store is a composed
  REX/BP-family write. THE OFFSET-COINCIDENCE TRAP that cost two probes: the
  8-byte helpers sub_3B1BD20 / sub_38FB040 (`or dword [rcx+0x1AC],1` / `mov byte
  [rcx+0x1AD],1`) are PROPERTY-ACCESSOR THUNKS for UNRELATED classes (the
  ULightComponent-family name tables at 0xa6c8478 / 0xa560170:
  bApplyNoiseScale, bLimitScale, AnalogMouseWheelKey) - red herrings.
- THE FOUR CATCH-UP DRIVERS (the only SetActorsInitialized(true) code paths, each
  ALSO dispatching BeginPlay on the world's channel actors via sub_3B76DD0 with
  the channel-state checks at +608/+609/+610/+776):
  1. sub_47BB130 - a UWorld VIRTUAL (vtable slots 0xa746cf0 / 0xb97fe88): if
     !AreActorsInitialized: walk the channels, DispatchBeginPlay(actor, 1),
     then SetActorsInitialized(world, TRUE)
  2. sub_397E5B0 - same shape with a2=0, then sub_41C23C0(world, 2) (the phase-2
     transition; its own composed RMW on the byte at 0x41C3095/0x41C30AF)
  3. sub_4749EF0 - 0x15A6 bytes, the big world-cluster function (the likely
     streaming/tick-shaped driver)
  4. sub_472C130 - the teardown-gated variant (requires the tearing-down bit5 AND
     the flag AND the level state; ends SetActorsInitialized(world, 0))
  ALL FOUR are vtable/reflection-registered with no direct callers:
  sub_47BB130 in the UWorld-family vtables; sub_397E5B0 in a DIFFERENT class's
  vtable at 0xa589558 (its entry reads the world via *(*(this+24)+48) - a
  world-context-holder object). NONE of the four ever runs in our session (the
  flag stayed 0 all session, live-proven).
- THE v53 INSTRUMENT SHIPPED (Debugging/x64_bp_setup_v53_actorsinitialized_drivers.dd64,
  7 log-only BPs, JSON-validated): SetActorsInitialized entry (fires iff any
  driver completes) + the four driver entries + the Gate C anchor + the PC
  BeginPlay prize line.
- NEXT: the v53 run. If any CATCHUP fires -> the driver RUNS and an inner gate
  blocks it (decompile the driver's condition - sub_4749EF0 is the prime
  suspect: likely a level-visibility/streaming "all visible" state our SULV flow
  never completes). If NONE fire -> the trigger is entirely upstream (the
  virtual call sites - the vtable-base walk for the exact slots) and the dig
  becomes the callers of the drivers.

### 2026-10-20c - E-C round 20 (run-12 + v53 + the TickWorldTravel decode): THE LOBBY WORLD WAS actors-initialized (its teardown proves it); the Verra net world's completion driver is called from UEngine::TickWorldTravel under a worldContext flag our session never sets; v54 measures the trigger

- RUN 12 (v53): no visual change. THE TRACE: CATCHUP-4 (sub_472C130, a2=1) +
  SETAI(val=0) fired ONCE on world 0x1B9109652D0 at the travel teardown (frame 858,
  the HandleLobbyController flow) - THE LOBBY WORLD: its actors-initialized flag WAS
  set at some point (sub_472C130 REQUIRES bit0 to run at all!) and got CLEARED at
  teardown. All 5 GATEC reads on the VERRA world (0x1BB1CAA52D0) = begun=0. The two
  worlds are DIFFERENT objects: the lobby (NetMode=Standalone per its WP init log)
  completes actors-init in its own local load flow; the Verra net world (NetMode=Client)
  never does. CATCHUP-1/2/3 = 0 hits in the traced window (the BPs went live
  mid-lobby at frame 739, so the lobby's own SET predates the trace or used the
  phase writer).
- THE TRIGGER CHAIN FOUND (static): sub_47E4960 = UEngine::TickWorldTravel
  (self-named by "UEngine::TickWorldTravel has no world after ticking seamless travel
  handler" + "Travel failed for unknown reason" + the Character_Lobby special case +
  the pending-net-game countdown at +0x830). At its head, byte-decoded:
      loc_47E4A73: lea rcx, [rdi+8]
      0x47E4A77:  cmp byte ptr [rcx+80h], 0   ; = worldContext[+0x88] - THE GATE
      0x47E4A7E:  jz  skip
      0x47E4A80:  call sub_4749EF0             ; THE COMPLETION DRIVER
  (preceded by a "?closed"-URL early return at 0x47E4A6E that exempts the
  Character_Lobby world). The driver sub_4749EF0 = the catch-up that dispatches
  BeginPlay across the world's channel actors + SetActorsInitialized(world, TRUE).
  Its 0 hits in v53 means [worldContext+0x88] is never nonzero for the Verra context
  (or the context never reaches the gate).
- THE SECOND PATH (the AoC side): sub_64674F0 = a manager poller (timer-throttled:
  the +0x12C0/+0x12D0 interval + the +0x12B8 last-run) calling sub_3FE4760 ->
  sub_41C23C0(world, 2) - THE PHASE WRITER (its own composed byte-RMW at
  0x41C3095/0x41C30AF). The poller is gated on sub_47D3090(...) != 3 - A STATE
  MACHINE AT STATE 3 BLOCKS IT - plus a world-context lookup
  (sub_47D3730(this, [this+0xC30]) -> +0x2C0).
- THE v54 INSTRUMENT SHIPPED (Debugging/x64_bp_setup_v54_tickworldtravel_gates.dd64,
  6 log-only BPs, JSON-validated): THE DRIVER-CALL SITE @0x47E4A80 (fires iff the ctx
  gate passes); THE GATE TEST @0x47E4A73 (per-tick: each context + the [+0x88] byte +
  its world - the negative diagnosis); the AoC poller's state compare @0x6467536 with
  logCondition eax!=3 (logs only transitions; silence = stuck at state 3); plus the
  SETAI / GATEC / BEGINPLAY anchors.
- NEXT: the v54 run (enter the world, stay ~15 seconds, save). Read: the GATE lines
  for the Verra context showing flag=0 forever -> the dig = the SETTER of
  [worldContext+0x88] (the FWorldContext field - the travel/NMT/join flow); a
  DRIVER-CALL line -> the driver runs and its INNER gate blocks (decompile
  sub_4749EF0); AOC-POLL lines -> the AoC state machine advanced; GATEC begun=1 +
  BEGINPLAY-PC -> THE WALL IS DOWN.

### 2026-10-20d - E-C round 21 (run-13 + v54): [worldContext+0x88] = 0 for BOTH worlds ALL SESSION (3027 ticks); the AoC poller's state machine decoded (state 3 = the world has a net driver - the standalone path is BY DESIGN off for net worlds, and it is how the LOBBY completed); the ctx-flag setter is a composed/batch write (the byte-pattern space exhausted, three accessor coincidences banked); NEXT = the fixture replay as the genuine-side oracle

- RUN 13 (v54): DRIVER-CALL (0x47E4A80) = 0 hits; the PC BeginPlay = 0 (user-confirmed).
  THE GATE LINES (3027): ONE world context (0x2414BE70880), TWO world phases -
  207 ticks with the lobby world (0x241271F15B0), 2820 with the Verra world
  (0x244BA0C9A20, the GATEC world) - **flag=0 in EVERY line**: [ctx+0x88] never
  pulses in our session, for either world. (The v54 logCondition for the AOC-POLL
  BP did not gate - the loader ignores logCondition - so the poll logged per call:
  that turned out to be a gift.)
- THE AOC POLLER DECODED (sub_47D3090 -> sub_4737700): the "state" = a WORLD-level
  mode getter: **state 3 iff [world+0x58] != 0 (the world has a NET DRIVER)**; state
  0 = standalone; state 2 = listen. The poller's world-ready path (sub_64674F0 ->
  the phase writer + sub_3FD8860) requires state != 3 - i.e. it is the STANDALONE
  completion path, OFF BY DESIGN for net worlds. THE LOBBY'S actors-init CAME FROM
  THIS PATH (the 141 state=0 lines = the lobby window, the path active). The net
  world's completion must come from the OTHER path: the [ctx+0x88] pulse ->
  TickWorldTravel -> sub_4749EF0.
- THE SETTER HUNT, STATUS: the direct byte-pattern space for
  [worldContext+0x88] is EXHAUSTED - the C6/88/80/81 write families and the
  cmp-reader families return only unrelated-class hits; the single OR-form hit
  (sub_34A3D80 `or byte [rcx+0x88],1`) is an 8-byte property-accessor THUNK with
  data-only refs - the THIRD offset-coincidence this week (with sub_3B1BD20 and
  sub_38FB040) - all banked as known traps. The flag is therefore set by a
  composed read-modify-write, a batched multi-field init, or a struct copy in the
  travel/join completion code.
- NEXT: THE FIXTURE REPLAY as the genuine-side oracle - run the live client against
  the genuine-capture replay (the BitDiff-era mode) with the v54 instrument loaded:
  if the genuine traffic pulses [ctx+0x88] (a GATE line with flag!=0 + a DRIVER-CALL
  line), the replay position/timestamp identifies WHICH server message caused it ->
  the fix is wire-side and emulatable; if the replay ALSO never pulses it, the
  trigger is client-local state (the composed-write hunt moves into the
  LoadMap/travel-completion functions).

### 2026-10-20e - E-C round 22 (the fixture-replay run + the trace decode): THE WALL FALLS IN THE REPLAY - the PC's BeginPlay FIRES, SETAI(val=1), 320/323 Gate C passes; THE ROOT CAUSE OF THE WHOLE ARC FOUND: the genuine's open-moment world-service data (the capture's ch6 stream: the guid/ClientNodeData/narrative FastArray maps) NEVER ARRIVES IN OUR SESSION - our emitter's channel set has no ch6-equivalent; THE FIX = reproduce the genuine's ch6 open + stream (the bytes are in the fixture)

- THE FIXTURE-REPLAY RUN (the live client receiving the genuine capture replay, the
  v54 instrument loaded): **THE PC's BeginPlay FIRED** (V54 BEGINPLAY-PC, line 3180
  - the first hit in 12 runs), **SETAI val=1 for the Verra world** (line 3284), and
  320 of 323 Gate C reads show begun=1. [ctx+0x88] stayed 0 through the whole replay
  AND the driver call never fired -> THE TICKWORLDTRAVEL/ctx-pulse PATH IS RETIRED -
  the completion came through one of the two vtable catch-up drivers (CATCHUP-1/2;
  the v54 set lacks their entry BPs - the v53 set has them).
- THE CAUSALITY (decoded from the trace ordering): the genuine's join sequence =
  ch0/1/2 control (frame 910), then ch3 (the PC open, frame 991 - its PostNetInit
  FAILS Gate C, begun=0, exactly like ours), ch4 (886.8b), ch5 (695.1+618.8b), and
  **ch6 (434.1b initial + a 17+-bunch 952-bit stream, partial window completing at
  21:07:20.844)**. The ch6 content = a burst of FastArray property maps
  (int64FGuidMapElement, int64FClientNodeDataMapElement, uint8uint8MapElement,
  uint8uint32MapElement, GlobalNarrativeInstance). WITHIN ~60ms: the catch-up driver
  fires -> **the PC's BeginPlay (line 3180) -> [Verra_World_Master_C_0] "Client
  Event IntrepidInitialize" + "Calling RequestInitializeCharacter" + the HUD chain +
  the init RPCs sent** -> SETAI val=1 (the world completes) -> ch7 opens (8 NetGUIDs,
  the post-init actor) and completes. THE DRIVER DISPATCHES BEGINPLAY ON THE CHANNEL
  ACTORS BEFORE SETTING THE FLAG - Gate C was never the wall; the driver not running
  was.
- THE DELTA vs OUR LIVE SESSION (the smoking gun): our live AOC.log processes a
  COMPLETELY DISJOINT FastArray set (int64uint64MapElement, int64FNTPREntryMapElement,
  StatInt32InstRep, FGuidFCalloutQueueInfoMapElement, EEquipSlotFRepHeldItem-
  AppearanceMapElement - the stats/held-item streams) and **ZERO hits for
  ClientNodeData / GlobalNarrative / int64FGuidMap - the genuine's open-moment
  world-service data NEVER ARRIVES in ours.** Our emitter's channel set
  (3/4/5/14/19/114) has no ch6-equivalent: the genuine's join-moment world-service
  actor (the channel whose initial maps trigger the world completion) is simply
  never spawned in our sessions. (The genuine capture also has later channels
  14/19/114 - the WP/NPC streaming phase - our emitters reused those indices for
  the join-moment appearance data, which is why our ch19 content differs from the
  genuine's ch6.)
- THE FIX (wire-side, the bytes already on disk): locate the genuine's ch6 stream
  in the fixture (the 434.1-bit initial + the 17x952-bit bunches with the FastArray
  maps), add the emitter path (the ch6 actor open as the partial-pair form + the
  952-bit stream with the GUID remaps - the exact machinery the E-C morph splice
  already uses), so the ch6 completion drives the client's world-service flow ->
  the catch-up driver -> BeginPlay across the channel actors -> the world
  completion. Everything downstream (the LSA IntrepidInitialize, the character
  request, the component setup, the appearance queue drain, the pawn mesh)
  unblocks with it.
- NEXT: (a) optionally one more replay run with the v53 set to name WHICH vtable
  driver fired (CATCHUP-1 sub_47BB130 vs CATCHUP-2 sub_397E5B0) - useful but not
  blocking; (b) THE EMITTER WORK: the fixture's ch6 region extraction + the
  ch6-equivalent emitter + tests (the partial-pair + the 952-bit stream + the
  remaps) - then the live re-test: BEGINPLAY-PC + SETAI(1) + the visible pawn.

### 2026-10-20f - E-C round 23 (the emitter work): THE ch6 GAMESTATE WINDOW EXTRACTED + THE EMITTER SHIPPED (GameStateChainRegionProbe + GameStateChainEmitter, gated AOC_SEND_GAMESTATE_CHAIN default ON) - the root-cause fix rides in the live spawn route

- THE EXTRACTION (GameStateCh6WindowTests, GREEN): the ch6 join window carved from the
  fixture - 18 bunches, chSeq 954..971, 127,314 bits (15,915B, CRC 0xA941AE81), dumped
  to Debugging/output/gamestate_ch6_window.bin. THE ANCHORS: the initial (chSeq 954,
  bdb=3473, the client's "6.4+434.1" - THE CLIENT'S SIZE LOG IS IN BYTES, reconciled:
  952.0 bytes = 7616 bits exactly) lives in FIXTURE PACKET #28 at bunch-header bit 151
  (direct ParseBunchHeader after the walker's misframe at 187 -> ch=85 garbage; the
  same 151 anchor parses ch5's initial in #26); the 16 conts (955..970, 7616 bits each)
  and the final (971, 1985 bits, pFinal) frame correctly via BunchFramingWalker.
- THE WINDOW'S CONTENT DECODED: the export section fills the ENTIRE initial (the
  "It only contained NetGUIDs" pattern) = 3 entries: [Default__AoCGameStateBP_C + the
  /Game/GameBlueprints/AoCGameStateBP outer][the Verra_World_Master PersistentLevel
  chain][AoCGameModeBaseBP_C] - the archetype/level/gamemode export trio. The
  session-family guid scan: exactly ONE (4608|60|1860730596, the GameState's own) =>
  NO REMAPS NEEDED - the window rides verbatim (our session's guids are >=
  0x01000000, no collision; the referenced world-actor guids resolve to NULL on the
  client - the tolerated miss). NOTE: the SNA-guid read at the export walk's end is
  bit-offset sensitive (3473 vs the true position) - moot for the emitter (the bytes
  ride verbatim; only the split matters).
- THE EMITTER (GameStateChainRegionProbe.cs: the 15,915B window, base64, + the split
  table; GameStateChainEmitter.cs: Build -> 18 bunches on ch6, the initial in the
  live-proven open form - IsControl+BOpen+PartialInitial+ExplicitHasPme, the
  AppendFragment shape; the conts/final as plain reliable partials). THE TESTS
  (GameStateChainEmitterTests, GREEN): the probe matches the extraction dump
  byte-for-byte; the 18 headers parse back with the genuine flags (ch=6, the
  chSeq run, open/pInit on the initial, pFinal on the final, bdb 3473/7616x16/1985);
  the fragments re-concatenate to the probe content BIT-EXACT (the client's partial
  merge = plain bit concatenation - the round trip proves the split preserves every
  bit).
- THE WIRING (NativeConnectSequencer): the window rides AFTER the spawn route (the
  PC + pawn + PS opens - the genuine's ch3/ch4/ch5 open before ch6's stream, and the
  driver needs those channels populated to dispatch their BeginPlay), BEFORE the
  ch19 appearance tail + the ch14 streaming open. Gate AOC_SEND_GAMESTATE_CHAIN,
  DEFAULT ON (0 = the pre-round-23 behavior, instant rollback without a rebuild).
  One chSeq per bunch from session.NextReliableChSeq(6).
- THE SUITE: Aoc.GameServer.Tests 445 passed / 5 skipped / 0 failed (the 2 new
  GameState classes included); Protocol 154, Tether 19, Services 35, Store 7, DocTests
  9/9 (two PRE-EXISTING hygiene failures fixed en route: the dangling
  Extracted/... backticked token at STATUS.md:2396 + GRAMMAR_PARITY_PLAN.md missing
  from docs/INDEX.md); Server 3/4 (the known live-only ClearTextGrpc). The host
  builds.
- NEXT: THE LIVE RE-TEST - the normal live launch (AOC_SYNTH_MORPH 1 as before; the
  GameState window is default-ON), load the v53 instrument (the four catch-up driver
  entries + SETAI + GATEC + BEGINPLAY-PC) to SEE the chain fire: expect
  V53 CATCHUP-1 (sub_47BB130 on the ch6 actor), V53 BEGINPLAY-PC, V53 SETAI
  world=<the Verra world> val=1 - the exact lines the replay produced. The visual
  prize: the pawn's mesh + the HUD + the IntrepidInitialize chain. If the driver
  still does not fire: check the AOC.log for the ch6 bunch errors (the per-bunch
  export reads / the byte-alignment gate) - the v52 partial-window proof machinery
  applies (LogNetPartialBunch lines for ch6).
