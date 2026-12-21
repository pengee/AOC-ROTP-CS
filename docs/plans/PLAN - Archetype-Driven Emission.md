# PLAN - Archetype-Driven Emission (r122)

> **Status:** ACTIVE (2026-12-16) — r132 PARAMETERIZATION AUDIT closed the appearance/body dig (negative result → sec 9 trail); the emission stack is character-parameterized and **RERUN B5 (sec 9) is the single live item owed** — on PASS, the `AOC_ARCHETYPE_DRIVE` default-ON flip decision.
Owner of: the ArchetypeProfile, the keyed-header wire-guid law, the ability-block geometry
law (incl. the raw-u16 known-count law), the non-Bard profile program, and the r122
cooldown null-out hygiene.

## 1. Why

Every per-character gameplay emission was Bard-hardcoded from the capture era: the action
bar (`World/ActionbarSlotTable.cs`), the leveling seed (`World/LevelingDesignMaps.cs`), the
AbilityComponent KnownAbilities/group walk (`Protocol/Emit/ComponentChainEmitter.cs`, the
14,038-bit const). A non-Bard character could not join a world. The r121 Generic Ability
Catalog made the design data queryable; r122 turns it into the emission SOURCE.

## 2. C1 — THE KEYED-HEADER LAW (the round's decisive find, 2026-12-08)

**The r121 `designGuid` column was the WRONG identifier domain.** Its law ("first
0x5429-family u64 after the description") grabbed bare u64 cross-references inside
expressions/description tails: an audit found only 1/57 of the wire-proven Bard
`AbilityKnownDesignIds` in its 202 resolved rows (Quick Wit by luck).

The true law: every ABILITY record body in the CacheDB.dbc section region (raw offsets
~12,627..1,969,926) ENDS with a keyed header:

```
[u64 TAG 0x198CB7F1DD552CB7][u64 = 99][u8 0x43][pad][u64 wire guid @ hdr+26]
```

- Exactly **2,113** such records (the TAG occurs 34,562x; the 99/0x43 shape isolates them).
  The TAG is the SAME constant the wire ch19 `AbilityGroupTag` carries = the design-provider
  map key (the live r121 walk saw the provider ABILITY inner map at num=2130; the 17-record
  gap vs our 2,113 is unattributed).
- **57/57 wire-proven KnownAbilities ids recover**, each with a sensible display name
  (Unstuck = the walk root, the four Survey Pylons, Fishing/Sport Fishing/Pull
  Left/Right/Slow Reel/Ease Line, Rest, Emote Big Wave/Bow...); Quick Wit's guid is
  numerically identical to the r49 live value.
- Bare guid u64s in the index regions (~7.33M stride-80, ~21.44M, ~100-101M) carry NO
  header — the `[TAG][99][0x43]` prefix IS the discriminator.
- **Pairing is POSITIONAL, never by name** (260 display names collide across NPC/variant
  records, 'Bite' x42): a display FText entry belongs to the NEXT keyed header after it,
  accepted within 2,048 B (measured p50 281 / p95 601).

Shipped in the exporter v2 (`Debugging/dbc_export_abilities.py`, schemaVersion 2): every
run re-certifies QW-exact + 57/57 against the C# profile list + guid-uniqueness. Artifact
re-imported: **212 keyed-resolved rows** — Mage 42 / Tank 38 / Ranger 32 / Cleric 31 /
Rogue 20 / Summoner 19 / Fighter 19 / Bard 11.

## 3. B — World/ArchetypeProfile.cs (byte-identical extraction)

Immutable record: ClassKey, BarSlots, Progression, KnownAbilitiesIds, GroupAbilityIds,
GroupRootDesignId, DeltaScalarGroupA/B. `Bard` = the moved wire-proven constants
(provenance docs traveled with the data); `Current` is the host-set static (repo
host-static idiom; assigned on EVERY host build so a prior host's choice never leaks).
Consumers read `Current`: ActionbarSlotTable.WriteValue, ActionbarRpcEmitter (bar bits
derived), ComponentChainEmitter.WriteAbilityBlock, PlayerConfigEmitter (window-B seed),
AppearanceChainEmitter (window total). Arbiter: the r121 bit-exact suite UNMODIFIED
(one mechanical `.Length`->`.Count` in AbilityBaseCharSwapTests) + 10 new
`ArchetypeProfileTests`; stamp r122.

## 4. C2 — the geometry law-form

`ComponentChainEmitter.KnownAbilitiesPayloadBits(N, M)` (and `KnownAbilityBlockBits`)
compute the counted-walk size from the list lengths — header 131 + SIP(payload), payload
= prelude 25 (chain flag + SIP(visit) + **raw u16 knownCount N** — see THE KNOWN-COUNT LAW
below; r97–r122 mislabelled it a "NON-MINIMAL SIP(28) quirk", WRONG-but-byte-equal at 57)
+ N x (SIP(k)+64) + mid 104 (S0 terminator + SIP(6) + raw u16 group count M+1 + SIP(1)
anchor + root) + per group 3 SIPs + tag64 + flag9 + u64 (ascending counts cross 128 at
group 42) + the no-id tail group + two S0 terminators. **Bard (57,57) = 13,891 + 147 =
14,038 EXACT** (equals the capture const, pinned). `WriteAbilityBlock` now writes the
COMPUTED NumPayloadBits. The ch19 component-window total check is profile-aware (only the
ability block is archetype-shaped); the 7,616-bit re-fragmentation + final-flag role
preservation handle the shifted size offline. Offline arbiter:
`Mage_sized_ability_block_is_consumed_exactly_by_the_law` (field-by-field walk to the
exact end).

**THE KNOWN-COUNT LAW (r122b, 2026-12-09 — run 2's finding).** The 16 bits at payload
9..24 (right after the visit ordinal) are a **raw little-endian u16 element count** — NOT
a constant, NOT a packed SIP. Evidence (v81b trace): the client enters the KnownAbilities
walk at payload bit 9, the first element ordinal's SIP read ends at bit 33 — an unscored
NON-SIP 16-bit read consumed 9..24 — and the client then read EXACTLY 57 [ordinal][guid]
pairs; `0x39 0x00` = u16 **57** = N. r97 transcribed the bytes as "SIP(28)" and r122 kept
them as a profile constant: with a 98-entry Mage stream the client counted 57 pairs,
misaligned the remainder and died with `ReceiveProperties_r: Array Property Improperly
Terminated - Property=KnownAbilities (CmdIndex=2, ReadHandle=58)` -> RepLayout FAILED ->
ConnectionLost at world entry (run 2, 2026-12-09, client log ClientLogs/AOC.log line 3165).
The fix: `w.WriteBits(KnownAbilitiesIds.Count, 16)` — Bard bytes unchanged (0x39 0x00),
geometry unchanged (16 bits either way), so all bit-exact predecessors stay the arbiter;
only the VALUE was profile-blind. The mid-section group count is the SAME shape (raw u16
M+1, already parameterized), and the OwnerInfo "SIP(1)" over its 2-element array is the
same misreading (latent: that block is not archetype-shaped). LAW: **the second field of
each counted-walk array is a raw u16 count, not a SIP** — every future per-shape array
must be checked against this trap (the mage rerun arbitrates).

## 5. C3 — catalog-derived profiles (AOC_ARCHETYPE_DRIVE, DEFAULT OFF)

`ArchetypeProfile.FromCatalog(catalog, classKey)` — null for empty/unknown keys (host
keeps Bard + loud line); Bard always returns the pinned profile. Non-Bard = the GENERIC
ACTION CORE (the wire 57 minus Quick Wit = 56 class-independent action entries) plus the
class's keyed-resolved design guids (sorted, deduped). The client resolves these ids from
its OWN design provider (they are provider keys, not NetGUIDs) — NO wire registration
needed, which is why this can work live.

**RUN 2 RESULT (2026-12-09): FAILED — but NOT by any of the 5 assumptions.** The client
died on the KNOWN-COUNT constant (sec 4 law above) before the walk could test them; the
assumptions stay OPEN pending the r122b rerun. (Run 1 the same day: plain boot PASSED —
`drive=OFF class=Bard blockBits=14038`, baseline behavior; the ack-gates segment was
inconclusive because ServerMove detection only recognized the 230-bit standing-move form
and a walking player sends longer moves — r122b widened it to the packed grammar.)

**RUN B2 RESULT (2026-12-10, r122c): the WIRE law (assumptions 1-2) is ACCEPTED — the
client consumed the mage-shaped KnownAbilities walk + groups end-to-end and STAYED in the
world.** The observed "class = Bard everywhere, no spells" is the IDENTITY gap (sec 9: the
client's class = the CREATION PAYLOAD's embedded `"class"` JSON text, per the B3
falsification of the field-5 theory — r122e patches it response-side; NOT an objection to
1/2). Assumptions 3 (guessed bar) and the spell castability remain UNTESTED-UNTO-identity;
rerun B4 arbitrates.

**ASSUMPTIONS LEDGER (r122b rerun arbitrates; each is an explicit guess or placeholder):**
1. Generic 56-action core shared by all classes (Unstuck root, survey pylons, fishing set,
   Rest, emotes, Hunting Bow/Trap, Assist Stance, the four foreign-domain ids; "3. Hit 3"
   kept generic).
2. Group structure law = Known[1..] + `GroupInsertId 0x5429E5C62C110001` after the Hit-3
   entry, root Unstuck, tail group without id (the bard capture's shape).
3. NON-BARD BAR IS GUESSED: e0 = first class ability (design form use=2, SkillRankId 0) +
   the four generic quick-slots. Correct = "client accepts the block", NOT authentic layout.
4. PROGRESSION stays the Bard placeholder for EVERY profile: the window-B FFMap delta
   header (25/0/12/0/1) is live-proven ONLY riding the bard chain — a zero/short chain is
   an unproven wire shape (desync = fatal). Per-archetype leveling needs the delta-header
   semantics dig (deferred item below).
5. STATS stay the fixture calibration values (no per-class source; out of scope).

## 6. C4 — knobs + selection (CLI-only law)

`CommandLineArgs.AOC_ARCHETYPE_DRIVE` (bool, default OFF = the B law) and
`AOC_FORCE_CLASSKEY` (test override — character creation for non-Bard isn't wired
end-to-end, so the knob carries the live test on the existing character). Gate ON without
the knob: classKey = `ClassKeyForArchetype(xclient.LastCharacterArchetypeId)` (the r42
id-domain law: wire archetype id = 17747 + the XClient enum, Bard=0..Tank=7).

## 7. Hygiene A — the r121 cooldown attribution null-out (shipped, DEFAULT behavior)

The r121 D2 dig proved the primary-expression -> Cooldown attribution WRONG (Quick Wit
parses 1.0 from SelectFloat; the tooltip/native 8 s = the CHARACTER GlobalCoolDown,
ABaseCharacter+0xBE8). The exporter now emits `cooldownSecondsBase = NULL` for every row
(`cooldownKinds` kept as diagnostic SHAPE only); the test pins flipped to NULL;
`GameplayCooldownReplyEmitter` resolves knob/default for ALL abilities; the gate
AOC_CH77_COOLDOWN_FROM_CATALOG stays OFF and inert. The wire knob
AOC_CH77_COOLDOWN_SECONDS (default 8.0 = the GCD) stays authoritative. Per-ability seconds
return ONLY if the D3 provider-schema dig re-establishes the field law.
Note: `Abilities.TryGetCooldownDesignGuid` keeps NO catalog seam BY DOMAIN — its inputs
are the runtime F10F73BC-family ability guids (session-variable low dwords, r113), which
the design catalog does not key; catalog naming lives in `GetDesignAbilityName`.

## 8. D — M4 movement-ack instrumentation (piggyback)

One-shot `[ACK]` console markers (per session) on first emission of each path:
`[ACK] GOODMOVE first ClientAckGoodMove SENT` (gate AOC_SEND_ACK_GOODMOVE) and
`[ACK] SULV first ClientAckUpdateLevelVisibility SENT` (gate AOC_SEND_SULV_ACK, both drain
sites). Marker + zero client fail lines afterwards = the funcId/ack is ACCEPTED — the open
M4 question (STATUS) closes from an ordinary gated log. Gates stay DEFAULT OFF; the flip
is this round's live-run decision, not a code default.

**M4 LIVE VERDICT (r122b run A, 2026-12-09, both gates ON): the detection fix WORKED**
(the scanner fired on the client's first ch19 ServerMovePacked RPC ~8 ms before death) —
**and the client REJECTED our ack.** `ClientAckGoodMoveBuilder` emits a raw unreliable
ch19 bunch (funcId 0x0aa846e9 + 36-bit ts, the 2026-09 C++-RE spec its own doc flagged
UNVALIDATED); the client parses EVERY payload on the open pawn channel as a content-block
stream (the r50 law) -> our 68 bits became a content-block header with garbage NetGUID
5703416746055700922 -> `ReadContentBlockHeader FAILED ... ContentBlockHeaderObjFail` ->
ConnectionLost (ClientLogs/AOC.log 20:18:24.902Z).

**M4b — THE GENUINE ACK LAW (r122b, 2026-12-09, same day; user: "do not skip M4 — the
server needs a way to correct a cheating player").** The fixture DOES carry the real
move-ack traffic — 4,189 unreliable ch19 bunches of exactly 68 payload bits, world entry
(17.2 s) to capture end (918 s), median gap **228 ms** = the
`NetworkMinTimeBetweenClientAckGoodMoves` throttle. They were missed for a year because
scans looked at small bunches on CONTROL-shaped channels, not at a fixed 68-bit data shape
inside reliable ch19 carrier packets. Field law (decoded offline + IDA; `WritePayload`
doc):

```
[0]     bHasRepLayout=0   [1] bIsActor=1     -> block addresses the CHANNEL ACTOR (pawn);
                                               NO NetGUID is read (our 0xE9-start bunch
                                               had bit0=1 -> sub-object path -> death)
[SIP 58]  NumPayloadBits  [35 8b]  bounded SerializeInt handle (first range-node Max=256;
                                   the UNIQUE width that consumes the stream on every
                                   sample) -> flat netcache index 35 of PlayerPawn_C =
                                   ClientAckGoodMove(float) (first ACharacter-block RPC;
                                   resolution path sub_3F2DC60 -> sub_3F33E80 ->
                                   FindFunctionByName -> ParamsSize alloc -> exec)
[SIP 42]  param bits      [645 10b] CONSTANT param framing (all 4,189 acks)
[f32 32b] acked ClientTimeStamp — the CLIENT's move clock (seconds since (re)possession;
                                   the fixture's mid-session drops = respawns), i.e. the
                                   same f32 the BunchScanner reads at ServerMovePacked
                                   [59,91). Echo it back.
```

The old spec's "funcId 0x0aa846e9" was this same 68 bits MISFRAMED (no such constant
exists anywhere in the client exe — byte-scanned; `0x15508DD2`, the first u32 of a naive
re-interpretation, likewise: it is the 2+8+SIP preamble read as data, not a magic). The
builder now emits the genuine law; the emission policy copies the fixture: **one ack per
228 ms window, latest move ts only, only after `WorldBootstrapComplete`**, gate
AOC_SEND_ACK_GOODMOVE stays DEFAULT OFF pending the live run. ClientAdjustPosition (the
CORRECTION path for cheating/teleporting players, SDK
`ACharacter::ClientAdjustPosition(float, FVector, FVector, ...)`) is the same envelope
with a wider param block — the natural follow-on once the good-ack path proves live
(post-r122 item, sec 10). SulvAcks keep their October grammar (already
[0][1][SIP][bounded-handle][SIP][params], per-channel Max differs); live verification of
both remains gated.

Bit-exact pins: `ClientAckGoodMoveTests.Reencodes_Genuine_Fixture_Sample_BitIdentically`
(two real samples re-encoded byte-for-byte from their move ts). The GoodMove BitDiff-vs-
C++-RE test was RETIRED — a fixture pin supersedes a self-consistency diff (the "no S>C
ACK capture exists" premise in its doc was wrong).

## 9. Live procedure (USER runs, per standing rule)

- **Run 1 — DONE 2026-12-09 (r122)**: plain boot PASSED (stamp r122,
  `drive=OFF class=Bard bar=5 progression=16 known=57 groups=57 blockBits=14038`, no
  problems). The ack-gates segment was INCONCLUSIVE: both gates printed TRUE but no `[ACK]`
  marker — the ServerMove scanner recognized only the 230-bit standing-move minimum, so a
  walking player's longer moves never queued an ack. r122b detects by grammar instead
  (mode/present bits + DataBits self-consistency); the next normal move should fire it.
- **Run 2 — FAILED 2026-12-09 (r122), FIXED (r122b)**: `drive=ON class=Mage ...
  known=98 groups=98 blockBits=24583` printed correctly; the client fell back to char
  select — `Array Property Improperly Terminated - Property=KnownAbilities` = the
  KNOWN-COUNT law (sec 4). Rerun the same command below.
- **Rerun A — DONE 2026-12-09 (r122b, both ack gates ON): detection CONFIRMED, ack
  LIVE-REJECTED** — see sec 8 verdict. SUPERSEDED the same day by M4b: the genuine form is
  decoded (sec 8 law) and the builder rewritten; the gates stay OFF until rerun C.
- **Run B (= rerun B, r122b, Mage) — FAILED 2026-12-09, ROOT-CAUSED + FIXED (r122c)**: the
  known-count fix worked (no `Array Property Improperly Terminated`), the emission completed
  (100% GENERATED, 205,443 bits), but the client fell back to char select mid-session:
  `UChannel::ReceivedRawBunch: Bunch.IsError() ... Received corrupted packet data` (seq
  15676/15679/15683) -> `ReadContentBlockPayload FAILED ... RepObj: AoCStatsComponent ...
  Channel: 19` -> ConnectionLost. THE FRAGMENT-ROLE LAW (r122c): the mage's ability block
  grows the ch19 972-983 component window to 82,444 - 14,038 + 24,583 = **92,989 bits = 13
  fragments** (4,209 + 11x7,616 + 5,004), but `EmitComponentWindow` picked per-bunch FLAGS
  POSITIONALLY from the 12-row captured topology (`win[s == last ? 11 : min(s, 11)]`) — so
  fragment **11 of 13** rode the `PartialFinal` role: the client closed the partial chain at
  87,985b (parse died mid-Stats), and the true final bunch arrived on a closed chain = a
  corrupted packet. Bard (12 fragments = 12 rows) always mapped 1:1, which is why the bug
  slept through every prior round. THE LAW (now `PickFragmentRole`): head = PartialInitial +
  pme, MIDDLE = plain partial, last = PartialFinal — bound to the STREAM ENDS, never to table
  positions; the storage-window site (same clamp pattern, latent since the grid law can grow
  a window past its captured span) got the same treatment. Pins: `MageComponentWindowRoleLawTests`
  (real SeedData catalog -> the host's own numbers: known=98 groups=98 blockBits=24,583; the
  13-frag flag/size law; Bard 12/12 unchanged). The chSeq side is safe by construction: the
  tail's range is count-derived and the pawn post-init continues from `ch19Tail[^1] + 1`.
  HYGIENE (same round, found by the suite): the ClientSetTime pair is now built from ONE clock
  sample (`SharedWorldClock.GameSecondsFromSync`) - the old double-sample form could straddle a
  `DateTime.UtcNow` tick and push a pair violating game = 9xsync + offset by ~9x the tick
  (latent since r119, a TEST-timing surface only - the drift is ~ms; the r119 ONE-CLOCK law
  stands unchanged).
- **Run B2 (= rerun B2, r122c) — PARTIAL PASS 2026-12-10: WIRE CLOSED, IDENTITY OPEN.** The
  fragment-role fix WORKED live: client entered the world and STAYED (no ConnectionLost, no
  ReadContentBlockPayload FAILED; only the 6 early bootstrap corrupted-pair residuals). The
  mage emission was consumed (AbilityComponent + BaseCharacterInfo + replicators live, the
  SkillTreePurchases reads fired, the client sent ServerSetActionbarSlotUseData
  presses, General_Dodge = a generic-core ability - executed). BUT: every class display said
  **Bard** and the spellbar had no usable spells. HYPOTHESIS r122d = the record's field-5
  archetype id drives client identity.
- **Run B3 (r122d) — FIELD-5 HYPOTHESIS FALSIFIED 2026-12-10:** the override shipped and the
  client STILL showed Bard + no spells (wire again stable: no fatals, presses fired). THE
  IDENTITY LAW (corrected, r122e): the client's class carrier is the **CREATION PAYLOAD** -
  the CustomizationDataKey JSON the client itself authored at creation, stored as
  CreateInfoRaw = `{1:{2:{1:"CustomizationDataKey", 2: JSON}}}` and copied verbatim into the
  GetCharacters response (nested-100 field 1). The JSON embeds `"class":"Bard"` (verified
  byte-for-byte in boonthug's genuine 5,542-byte blob; the CustomizationJson column is the
  same text). Field 5 is a LOOKUP id the client renders around - not its identity input.
  FIX r122e: `ResponseArchetypeOverride` now ALSO patches the response copy's embedded
  `class` text (`PatchResponseCreationClass`: locate `"class":"..."`, splice the canonical
  enum name, rebuild the three LEN wrappers bottom-up - lengths correct for any name;
  parse-fail = verbatim fallback). Store records stay verbatim. Pins:
  `ResponseArchetypeOverride_PatchesCreationPayloadClass` (+ the B3-kept field-5 pin).
- **Run B4 (r122e) — CREATION-PAYLOAD RESPONSE THEORY FALSIFIED 2026-12-10.** The patched
  payload shipped; the client STILL showed Bard + no spells. THE IDENTITY LAW (three-way
  closed): **class/race/gender/customization identity is CLIENT-LOCAL** - written by the
  client's OWN character-creation flow. Every server-side candidate is now eliminated:
  (1) the game wire NEVER carries it - the r104 M1 morph law (decoded from the genuine client
  dump) states `Gender/Race/Class are RepSkip: NEVER on the wire` (see MorphBlockSynthesizer);
  (2) the ICS record archetype field - B3 rejected; (3) the ICS creation-payload class text -
  B4 rejected. The user's observations confirm the mechanism: a character genuinely CREATED
  as Mage via the client UI in an earlier session rendered correctly, while our tool-created/
  imported characters render WITHOUT their saved customization - no client-side creation state
  exists for them (the store blob only drives our morph-WEIGHT emission). CONSEQUENCE: the
  authentic non-Bard test = CREATE the character in the CLIENT's own creation UI against the
  emulator, then play it. r122f adds PROFILE-AT-SPAWN so the wire follows the actually-played
  row automatically.
- **Rerun B5 (r122f, stamp MUST read `r122f`, ack gates default OFF) - client-side creation**:
  boot `AOC_ARCHETYPE_DRIVE 1` (NO FORCE_CLASSKEY - the profile follows the played character);
  in the CLIENT create a new character, pick **Mage** + race/customization; play it. Expect
  `[Sequencer] >> PROFILE-AT-SPAWN: '<name>' (archetype 17750) -> class=Mage ...
  blockBits=24583`, class display = Mage, appearance = the chosen customization, the guessed
  bar's mage slot casts. PASS -> assumptions 1-3 as "client-accepts" -> propose gate default
  ON. If PROFILE-AT-SPAWN says Mage but the display is STILL Bard (or spells inert): run the
  banked x64dbg instrument on the class-string/identity reads (user-attached; software BPs;
  module base re-read per ASLR) to find any remaining server-fed site.
- **Run B5 (r122f) — PARTIAL PASS 2026-12-10 + the APPEARANCE ROOT CAUSE.** The user created a
  Mage in the client UI and played her: displayed name + PROFILE-AT-SPAWN followed the row
  correctly, but the BODY was the first-captured character (same for every character on the
  account). Cause (server-side, our code): `AppearanceStoreMapper` writes ord-4
  `SharedAppearanceInfoId = 0x5429E4D51CE60000` (the r52-era captured constant) for EVERY
  character - the ord-4 record is the base-body selector, so everyone rendered that body.
  THE ORD-4 LAW (r122g dig, all bit/file/SDK-verified): (a) design ids are 48-bit LE in the
  client CacheDB.dbc; the wire form = id << 16; (b) the genuine capture's ONLY Chain-A morph
  guid = `0x5429E4D3D50D0000` (flag0+sip(4) head, sip(7) struct tail, x8) - a SECOND genuine
  per-pawn id distinct from the constant => ord-4 IS per-character; (c) no static name->id map
  ships (16-name key chain, no Vek row, no SharedAppearanceInfo uassets, no offset refs);
  (d) the runtime readout point = `ACharacterCreatorActor.SharedAppearanceInfo` @0x460 /
  `UBaseModularAppearanceComponent.SharedAppearanceInfoId` @0x6E8 (`FDesignDataObjectId
  {Guid, TypeId, Name}`) - the UE4SS `Ord4ReaderMod` prints both (`Debugging/ord4_reader_runbook.md`).
  SHIPPED r122g: `AOC_ORD4_OVERRIDE` + the ord-4 policy (OVERRIDE > `RaceGenderOrd4` > constant)
  with the per-spawn `[Sequencer] ORD4:` marker - the zero-rebuild differential.
- **Rerun B6 (r122g) - the ord-4 READOUT (no code change needed to start):** plain boot with
  `AOC_ARCHETYPE_DRIVE 1`; launch the client (UE4SS must report `[ORD4] Ord4ReaderMod loaded` in
  its log, `UE4SS.log` next to UE4SS.dll in the game's Win64 folder); (1) on select/creation: browse each character and CREATE a fresh
  Vek female - collect the `[ORD4] CREATOR ... Guid=.. Name=..` lines; (2) play FemalVekMage -
  the `[ORD4] APPEARANCE owner=.. Guid=0x5429E4D51CE60000` line = our wire value landing in the
  component field (the lever confirmed live). Fill `AppearanceStoreMapper.RaceGenderOrd4` with
  the observed Guids; rebuild; rerun B7 = same character, expect the Vek female body + her
  customization. Quick sanity A/B meanwhile: boot with `AOC_ORD4_OVERRIDE 0x5429E4D3D50D0000`
  (the capture's genuine pawn id) - the body should change from the painted one.
- **Run B6 (r122g) — ORD-4 READOUT DONE 2026-12-10.** UE4SS Ord4ReaderMod ran clean. Creator actor
  (`CharacterCreatorPawn_BP_C`) SharedAppearanceInfo = **`0x5429E86273BB0001`** / TypeId
  `0x030FB117541C5ABD` / Name=None — **unchanged across browsing 4 characters AND creating a fresh
  female Vek mage** (the mod dedupes by value, so a change would have printed): the creation flow
  uses ONE GENERIC player record, not per-race ids (the dbc "no Vek row" mystery resolved — see the
  typo'd `PlayerCharacter_SharedAappearanceInfo` chain). In-world every appearance-component field
  held **exactly our wire constant** `D51CE60000` — the lever is live-proven (field = what we send).
  The new creation landed as store rowid 7 `TESTVEKMAGE` (17750, authentic client payload, 84 morphs).
- **Rerun B7 (r122g, zero-rebuild) — the generic-id differential:** boot
  `--AOC_ARCHETYPE_DRIVE 1 --AOC_ORD4_OVERRIDE 0x5429E86273BB0001`; play **TESTVEKMAGE** (expect: her
  own Vek-female body if the generic record + our generative CC struct carry the look), then
  **boonthug** (regression watch: if he changes vs today, ship a per-row table instead of a global
  flip: legacy rows -> D51CE60000, new rows -> the generic id). PASS on TESTVEKMAGE -> flip the
  mapper default + close the ord-4 dig; if NOTHING changes at all, ord-4 alone does not select the
  body and the next suspect is the (never-emitted) AppearanceIDs array = client template — that needs
  its own probe (dump the in-world component's AppearanceIDs via the same Lua mod).
- **Run B7 (r122g) — DONE 2026-12-09, PARTIAL: ord-4 = the base BODY selector, NOT race.** With
  `--AOC_ORD4_OVERRIDE 0x5429E86273BB0001` both pawns visibly CHANGED (the lever reaches the renderer):
  TESTVEKMAGE rendered as "a standard male model, no customization, very purple skin"; boonthug was the
  same standard male but **kept his facial-hair customization** — the generic record = the RACE-LESS
  MALE BASE and the generative CC-struct channel WORKS (morphs apply over the base). The extended mod's
  `APPEARANCEIDS` dump came back **count=0 on every component** (creator + pawns): the AppearanceIDs
  array is RULED OUT. Conclusion: ord-4 alone never carries race — every identity consumer in-world was
  still reading DEFAULTS for race/gender; the carrier hunt continued into r122h.
- **r122h THE BCI IDENTITY LAW (2026-12-09): THE RACE CARRIER IS FOUND — the BaseCharacterInfo
  record.** `BaseCharacterInfo` is a `UPlayerInfo : UCharacterInfo` instance (client log:
  "InternalLoadObject loaded PlayerInfo ...PlayerPawn_C_....BaseCharacterInfo") and UCharacterInfo
  declares `Race @0x128` + `Gender @0x129` as plain **Net+RepNotify** properties — the ONLY replicated
  race/gender site on the player wire (the morph struct's stay RepSkip-absent: the M1 tiling is
  zero-slack, and the genuine never wrote them). Ordinals from the v81b BaseCharacterInfo leaf table
  (CharacterGuid x4 = SIP 3..6, CharacterName = SIP 8 — the r107p live anchor) + SDK declaration order
  (…Name, Race, Gender…): **Race = SIP 9, Gender = SIP 10**. Width law: IntrepidNet bit-packs enums to
  ceil(log2(MAX+1)) — ERole rides 3b in the bit-exact G3c root tiling (29,603b closes with zero slack)
  — so ECharacterRace (MAX 10) = **4 bits**, ECharacterGender (MAX 3) = **2 bits**. SHIPPED: the r107p
  ch3 chain EXTENDS with `[SIP 9][race 4b][SIP 10][gender 2b]` (gate `AOC_BCI_IDENTITY` default OFF;
  values from the store row's CustomizationJson via `RaceByName`/`GenderByName`; unresolved rows ride
  the name-only chain; byte-identical gate-OFF). PawnV3BciNameChainTests +7: exact decode at the width
  ceilings (10/3), sparse single-entry forms, gate-OFF byte-identity, full-stream exact consumption.
- **Rerun B8 (r122h, USER runs) — the identity differential:** boot
  `--AOC_ARCHETYPE_DRIVE 1 --AOC_BCI_IDENTITY 1 --AOC_ORD4_OVERRIDE 0x5429E86273BB0001` (the override
  stays: the generic base record is what the genuine creator itself uses — B6; identity adds race/gender).
  Verify `[HOST] BUILD STAMP: r122h` + `[Sequencer] >> BCI IDENTITY ON: 'TESTVEKMAGE' writes Race=2 ...
  Gender=1`. Play **TESTVEKMAGE** → expect her **Vek-female body** (B7: generic male). Play
  **boonthug** (Kaelar/Male = enum defaults) → expect unchanged-vs-B7. PASS -> flip `AOC_BCI_IDENTITY`
  default ON on the user's word. If the client BUNCH-ERRORS/desyncs (ReadContentBlockPayload FAILED /
  BunchIsError), the ordinal/width guess is wrong — mine the client log's AddPropertyCmd lines for the
  BaseCharacterInfo registrations BEFORE re-guessing (r102 lever); the fix stays inside the chain.
- **Run B8 (r122h) — DONE 2026-12-09, FAILED (client -> select). ROOT-CAUSED: LIVE SCHEMA ORDINAL
  GAP, not the wire grammar.** Server rode clean (stamp r122h, `BCI IDENTITY ON: 'TESTVEKMAGE' writes
  Race=2 (SIP 9, 4b) + Gender=1 (SIP 10, 2b)`, morph `race=2 gender=1 class=8 morphs=84`, ch19
  generative 29,280b, 13 spawn bunches, ch6 window sent). The one decisive client line:
  `ReceiveProperties_r: Failed to receive property, BunchIsError - Property=CreatureOwnerName, Parent=5,
  Cmd=8, ReadHandle=9`. READ: the r107p name@SIP8 parsed FINE (chain envelope right) but live handle
  **9 = `CreatureOwnerName`** — a pet-era replicated property with **ZERO hits in the whole SDK**
  (grep all .hpp; the r104 RacialHorns trap AGAIN — the on-disk Dumper-7 PREDATES the running client
  build). So Race/Gender are NOT at SDK-order 9/10; they sit at higher handles, bounded above by the
  v81b LIVE anchor CurrentBreathingTime=61 — the insertions are exactly in the Name..60 region the SDK
  got wrong. The sparse-skip law itself is fine (genuine block 1 skips 7 and 9..60 today); the target
  handle was wrong. Suspect #2 (only if corrected ords still fail): the enum WIDTH (4b/2b from
  ceil(log2(MAX+1)) — cross-check the SCHEMA dump's Type column). NOT splicing/replay, NOT framing.
- **r122i SHIPPED (offline, gate-OFF; BCI tests 15/15, stamp r122i):** (a) `AOC_BCI_RACE_ORD` /
  `AOC_BCI_GENDER_ORD` zero-rebuild A/B knobs (the r107 PS-name pattern): `WriteBciNameBlock` gained
  `raceOrdinal` and `genderOrdinal` params (default 9/10), `SpawnProfile.BciRaceOrdinal` and
  `SpawnProfile.BciGenderOrdinal`, sequencer-wired + marker prints them;
  `Identity_Ordinal_Knobs_Retype_The_Two_Sips_Only` proves a
  retype changes ONLY the two SIP fields (chain length + values bit-identical). (b) UE4SS
  `Ord4ReaderMod` v4: dumps the LIVE class schema at client **LOAD** (NO world entry needed) via
  UStruct ForEachProperty (documented in the UE4SS install's own lua-api docs, next to UE4SS.dll):
  `[ORD4] SCHEMA <PlayerInfo|CharacterInfo> <idx> <TypeClass> <Name> off=.. flags=..`
  (CPF_Net = 0x4000, decoded offline).
- **Run B9 (r122i) — DONE 2026-12-10, SUPERSEDED BY OFFLINE DERIVATION.** The re-run Lua SCHEMA dump
  printed NO SCHEMA lines at all (not even the miss-log) — the `ExecuteInGameThread` callback appears
  to swallow errors in this fork; DO NOT chase it, the case closed without it: the Nov-24
  `UE4SS_ObjectDump.txt` (122 MB, ue4ss/Game/ — the OFFLINE OFFSET ORACLE) already carries the live
  property tables (`grep GameSystemsPlugin.CharacterInfo:` / `.PlayerInfo:` → `[o: <hex>]` per
  property). THE DERIVATION (three-way, zero new runs): v81b live anchor **CharacterName = 8**; B8's
  client-named misfire **handle 9 = CreatureOwnerName**; the ObjectDump live table
  Name 0x130 → CreatureOwnerName 0x140 → **Race 0x150 → Gender 0x151** with ZERO GAP (both FStrings
  are single scalar visits ⇒ consecutive handles). `[em:]` resolves to the live
  ECharacterRace/ECharacterGender enums ⇒ widths 4b/2b stand. (The live classes grew heavily vs the
  SDK throughout — DynamicLevelAmount/TeleportState/DeferredTeleportData in CharacterInfo;
  orgs-at-war/MountCosmeticGuids/HeldItems/SportFishing/Duel in PlayerInfo — the SDK-IS-STALE law,
  2nd confirmed occurrence; method law banked: live anchor + client-named misfire + ObjectDump,
  NEVER SDK order.) r122j SHIPPED: defaults 10/11 everywhere (knobs stay as A/B levers), tests
  re-pinned 15/15.
- **Rerun B10 (r122j, USER — the ONLY live item):** REBUILD (defaults changed; stamp must read
  `r122j`), boot `--AOC_ARCHETYPE_DRIVE 1 --AOC_BCI_IDENTITY 1 --AOC_ORD4_OVERRIDE 0x5429E86273BB0001`,
  play **TESTVEKMAGE** → expect her **Vek-female** body (B7: generic male); play **boonthug**
  (Kaelar/Male = the enum defaults) → unchanged vs B7. PASS → flips on the user's word
  (`AOC_BCI_IDENTITY` default ON + the ord-4 policy decision). If it STILL bunch-errors at handle 10:
  suspect #2 = the enum wire width (4b/2b); the fallback experiment is a race-only sparse run
  (`--AOC_BCI_IDENTITY 1` + a row whose json yields gender unresolved) — and re-mine the client's
  `ReceiveProperties_r` line, which always names the landing site.
- **Run B10 — DONE 2026-12-10, SPLIT RESULT (wire clean, appearance partial).** TESTVEKMAGE with
  Race=10/Gender=11: client log **zero** BunchIsError/FAILED lines (handle 11 consumed exactly 2 bits
  ⇒ the r122j ordinals are RIGHT); the **race now displays VEK** (the BCI identity chain IS the race
  carrier) but the BODY stayed a generic male with purple skin, class display still bard. OFFLINE
  DIAGNOSIS (r122k): all six MeshSet/clothing lines in the B10 ClientLogs sit at frame 137 = the
  select-screen PREVIEW (builds the body locally from the customization data); the in-world pawn
  resolves NO MeshSet — the body comes from the ord-4 RECORD, which everyone still rides as boonthug's
  `D51CE60000` (the override from B7 was left in). Class display = the r122e/f client-local law stands
  (separate banked suspect: the ch19 wrapper `PrimaryClassId` constant).
- **r122k OFFLINE — THE ORD-4 RECORD UNIVERSE IS 5 (static dbc decode; Lua path MOOT).** The dbc
  section table field order CORRECTED to `[u64 typeHash][u64 strOff][u32 byteSize][u32 count][u32 crc]`
  (sections contiguous; mtime 2026-07-06 = shipped). **Section 16 = SharedAppearanceInfo** (typeHash
  = the B6 runtime TypeId `0x030FB117541C5ABD`, file 11688562, 4955 B, 23 records x 216 B, every
  record ends with the C1 keyed header `[u64 hash][u64 0x23C75FB2DCB21FEE][u32 99]`). The records are
  NAMELESS — the 130.68 M `Humanoid_*` chain belongs to the NPC `NPCAppearanceRecordBase` side (r52
  framing artifact confirmed: payload = the next string). **Five records carry their own wire id at
  tail-32: `0x5429E90A16B9004E`, `0x5429E4D3D50D0000` (Hatemost/fixture), `0x5429E4D51CE60000`
  (boonthug), `0x5429E4DE51B1008D`, `0x5429E5141B20156F`** — the other 18 are stubs (u32 pool ref at
  tail-32). All reference the same three section-11 ids + `0x5429E3C7D27D0000`; rec2 vs rec1 differ
  ONLY in the u32 sub-entry table. The creator "generic" `0x5429E86273BB0001` is a referenced SUB-record
  (E8 family = client-side pool), explaining B7's race-less base. ⇒ ord-4 is a per-BODY-PRESET handle
  among 5 shipped records — neither minted per character nor a (race,gender) lookup; the r122g
  "per-character" reading REFINED (Hatemost + boonthug = 2 different pawns = 2 different presets).
  Full record + section grammar in `Debugging/ord4_reader_runbook.md` (B11 section).
- **Run B11 (r122k, USER — the live item): THE ORD-4 SWEEP.** TESTVEKMAGE, r122j flags kept
  (`--AOC_ARCHETYPE_DRIVE 1 --AOC_BCI_IDENTITY 1`), one override per run: `0x5429E4D3D50D0000`,
  `0x5429E4DE51B1008D`, `0x5429E5141B20156F`, `0x5429E90A16B9004E`. Record body race/sex + skin +
  wire errors per run. If NONE renders a Vek-female body ⇒ ord-4 alone doesn't carry body race/gender
  and the consumer dig (who maps `SharedAppearanceInfoId` → MeshSet; IDA from the component's
  OnRep) is the next round.
- **Run B11 — DONE 2026-12-10 (r122l): ALL FOUR RENDERED, NONE RACE-SPECIFIC.** (a) `D3D50D0000`:
  standard male, NORMAL color, weapons attached wrong, legs compressed/wobbly; (b) `DE51B1008D`:
  head/torso/hands MISSING, weapons on the ground, floating ghost-anim; (c) `E5141B20156F`:
  standard male, normal color, weapons wrong, legs extended, very slow walk; (d) `E90A16B9004E`:
  standard male, normal color, NO armor, weapons correct, animation good. READ: every id parsed and
  rendered (all five section-16 ids are LIVE-VALID — zero desyncs); the records are body PRESETS
  carrying skeleton proportions/sockets (the leg-scale + attach differences) — **NONE is Vek or
  female ⇒ ord-4 NEVER carries race/gender**; the purple tint was specific to the GENERIC sub-record
  `E86273BB0001` (bad material refs) — policy default for no-record characters ⇒ `E90A16B9004E`
  (the clean base). The B7 "base-body selector" law STANDS, now widened: preset = proportions +
  sockets + materials, never race. THE CARRIER SEARCH (r122l, offline, ObjectDump):
  `CharacterAppearanceComponent` (the pawn's live component class — BaseModularAppearanceComponent's
  grandchild) holds **`RaceGenderAppearanceId` @ 0x560** (a design-object-id slot NEVER touched by
  our wire — prime suspect for the race/gender body lever; the preview works because the creator
  fills it locally), `CharacterCustomization @0x690` (our CC channel ✓), `Skeleton @0x160` +
  `MergedMesh @0x258` (what body WON), and `CharacterCreatorSubsystem.BaseCharacterDataTable @0x50`
  (a candidate race→appearance row map). `CCAppearanceComponent.ApplyCharacterCustomizationBP`
  (native `0x147E7D8D0`-era fn ptr `f: 7FF6FD47D8D0`) is a callable repaint entry.
- **Run B12 (r122l, USER): Ord4ReaderMod v5 OBSERVATION (read-only, 2 short runs).** The mod now
  prints `[ORD4] RACEGENDER owner=.. Guid=.. TypeId=..` (the 0x560 slot), `[ORD4] BODY owner=..
  Skeleton=.. MergedMesh=..` (the resolved mesh identity — SK_Vek vs SK_Kaelar = race truth),
  `[ORD4] PCINFO <obj> Race= Gender= Name=` (live PlayerInfo values), `[ORD4] DTTABLE <table>
  rows=.. names=..` (BaseCharacterDataTable rows — a name→record map if it enumerates).
  Run 1: **boonthug** (the only correct body) ~30 s in-world → his RACEGENDER id = the genuine
  Kaelar-M record (the id domain opens). Run 2: **TESTVEKMAGE** with
  `--AOC_ORD4_OVERRIDE 0x5429E90A16B9004E` ~30 s → is RACEGENDER zero (carrier never filled ⇒ fix =
  fill it / trigger ApplyCharacterCustomizationBP after the Race RepNotify) or filled-but-stale?
  Paste all [ORD4] lines. No server rebuild needed; stamp still r122j.
- **Rerun C — DONE 2026-12-09 (r122b-M4b): LIVE PASS.** Plain boot + `AOC_SEND_ACK_GOODMOVE
  1`: one `[ACK] GOODMOVE` marker (ts=0.473 s), ~30 s walk, client stayed in-world, no issues.
  The genuine ack law (sec 8) is CONFIRMED on the wire. Flip (`AOC_SEND_ACK_GOODMOVE` default
  ON — the authority path the user asked to keep) rides the user's commit word.


### r123-r132 trail (2026-12-11 -> 2026-12-15) - the body dig CLOSED, the audit CLEAN

The evidence trail lives in `Debugging/ord4_reader_runbook.md` (section names below); the dated round prose lives in
`archive/STATUS-round-log-r131.md`. Owned elsewhere by design - this plan keeps only the verdicts:

- **r123 (W5):** the WORLD identity carrier `AOC_BCI_IDENTITY_WORLD` shipped gate-OFF (the same race/gender entries
  ride the pawn's ch19 region-955 BCI block, where the appearance component's construction-time seed reads).
- **r124/r125 + r126:** the body-preset slot lever (`AOC_PRESET_OVERRIDE`) LANDED but stayed inert (W7g: the repaint
  reads only `@0x4E0` + the mirror bytes; `@0x690` is the repaint OUTPUT); the r125 ord-6 `RaceGenderAppearanceId`
  premise was REFUTED by its own error line and rolled back (that knob was deleted).
- **r127 (W10):** two probes shipped gate-OFF (`AOC_W10_RACE_RPC`, `AOC_W10_SAI2_DELTA`) and were never run - both
  are documented DEAD below.
- **r128:** the chronic BitsLeft error root-caused + fixed offline; the S1D single-keypress body-key trace verdict.
- **r129 / r129b:** THE IDENTITY WIRE LAW CONFIRMED - the replicated BCI carries race/gender and the client READS it
  (trace: the SYNC read race=2 / gender=1 from the bound BCI). The body leg stayed open: the stats header read
  'Vek Bard' from the ord-4 ROW, not from the BCI write.
- **r130:** THE CLIENT BODY LAW - the world-pawn body = `AsyncInit(ord-4 record, mirror cell)` behind a FIXED switch;
  the mirror bytes @0x782/0x783 are server-family-only with NO client writer. Selector + chain fully cracked.
- **r131 (the two-boot `AOC_ORD4_OVERRIDE` census): CLOSED - NEGATIVE.** Every shipped section-15 row carries a
  KaeM-or-broken cell 0 (row 0 = KaeM, row 2 = degenerate), so **non-Kaelar-male bodies are unreachable from
  server-emitted data on this build**. `RaceGenderOrd4` stays EMPTY (do not fill it); the race LABEL comes from the
  row (row1 = 'Vek') while the 3D body stays the KaeM template.
- **r132 (the parameterization audit): ZERO unknown-emitted data.** Group A = already store/knob-driven (the BCI
  identity, the morph struct, the gameplay profile via `ArchetypeProfile.Current`, the XClient identity overrides,
  the 8 s character GlobalCoolDown). Group B = intentional frozen arbiters (the Bard baseline profile, the ord-4
  row-1 constant) - never parameterize those away. Group C = the only open question is NOT a constant: the header
  CLASS label is client-LOCAL (r122f) with no server site to parameterize - hence RERUN B5.

**DEAD LEVERS (documented in `STATUS.md`, deletion code round owed):** `AOC_PRESET_OVERRIDE` (an inert output slot)
and `AOC_W10_RACE_RPC` / `AOC_W10_SAI2_DELTA` (the `Server*` RPC receive direction is unresolved and the mirror has
no client writer). Kept wired for a future build: the `AOC_ORD4_OVERRIDE` knob + the intentionally EMPTY
`RaceGenderOrd4` table.

### RERUN B5 - THE FROZEN BATCH (USER, one session; the single live item)

Prereq: rebuild + host restart (the stamp must read the CURRENT build); every other gate at its default.

1. **SEGMENT A - the client-side creation differential (the decider).** CREATE a **Mage in the client's own creation
   flow** (NOT a store-row edit - the r122f law: the client's creation flow is the only writer of class identity),
   then play her with `AOC_ARCHETYPE_DRIVE 1` and **NO** `AOC_FORCE_CLASSKEY`.
   Truth lines: the host profile line reads class=Mage at PROFILE-AT-SPAWN (re-resolved from the selected store row's
   ArchetypeId), the emission completes with the Mage ability block under the r122c fragment-role law, and the client
   shows the Mage display with an UNFILTERED ability filter.
   PASS = profile-at-spawn Mage + Mage display + presses fire + error profile = baseline.
2. **SEGMENT B - the arbiter boot.** Same character, no knobs at all: everything byte-identical to the pinned
   Bard-baseline profile (proves the gate really is OFF by default and a Mage row is inert without it).
3. **Failure semantics:** `Array Property Improperly Terminated - Property=KnownAbilities` = the known-count law
   regressed (sec 4); `Bunch.IsError()` / `ReadContentBlockPayload FAILED` on ch19 = the fragment-role law regressed
   (sec 4, r122c); a Bard profile line = the archetype re-resolution never ran (check the store row's ArchetypeId and
   the classKey mapping - not the wire).
4. **EXIT:** on PASS the plan asks the user for the **`AOC_ARCHETYPE_DRIVE` default-ON flip word** (the gate has been
   shipped gate-OFF since r122 for exactly this arbitration). BODY IS OUT OF SCOPE - r131 closed it: a Mage on the
   KaeM body is the EXPECTED result on this build, not a failure.

**RERUN B5 RESULT (ran 2026-12-20, stamp r138b - SPLIT: gameplay PASS, display FAIL -> r139 shipped).** The user
created **RenKaiMage** (Renkai/Female/Mage) in the client's own creation flow and booted
`AOC_ARCHETYPE_DRIVE + AOC_DUMP_CS + AOC_RPC_HUNT` (no FORCE knob - exactly SEGMENT A). Gameplay half: **PASS** -
PROFILE-AT-SPAWN class=Mage bar=5 known=98 groups=98 blockBits=24583 (the Mage profile exercised in-world for the
FIRST time), healthy boot (one STORAGE-REPLY, probes acked, no wire errors; the r138b window pacer held). Display
half: the window read **'Male Kaelar Bard'** - FAIL against the frozen criterion, but the criterion itself rested
on the r122f C1 'client-local class identity' law, which this very run FALSIFIES (a client-created Mage with local
state would render Mage). Post-mortem (full law: `Debugging/ord4_reader_runbook.md` 'r139 CLASS-DISPLAY LAW'):
(1) RACE/GENDER labels ride the REPLICATED BCI - the boot simply omitted `AOC_BCI_IDENTITY` (defaults Kaelar/Male
rendered); the r131-C2 'label = ord-4 row' reading was CONFOUNDED and is dead (row1-const + identity OFF -> 'Kaelar',
not 'Vek'). (2) THE CLASS LABEL rides our own CombatInfo `PrimaryClassId` constant (visit 23) - the wire carries it
after all; r139 parameterized it: `ArchetypeProfile.PrimaryClassDesignId` = the SEC44 class-table row key per class
(dbc section idx 43, typeHash 0x2B2122875FCEE9FA, 16 rows; Bard 0x000062CEC20F5679 = the captured anchor,
MAGE = 0x000062CEC52C567F), emitted by `Ch19WrapperEmitter` block 2 with default = the constant = byte-identical;
pinned by `PrimaryClassDisplayTests` (17). **AMENDED RERUN-B5 CARD (stamp r139):** args
`AOC_ARCHETYPE_DRIVE TRUE AOC_BCI_IDENTITY TRUE AOC_DUMP_CS TRUE AOC_RPC_HUNT TRUE` -> expect 'PROFILE-AT-SPAWN
class=Mage' + 'CLASS-ROW 0x000062CEC52C567F (Mage)' + 'BCI IDENTITY ON: ... Race=3 ... Gender=1 ...' -> the window
should read **Female Renkai Mage** (body stays KaeM - unchanged, r131). PASS then reopens the default-ON flip ask
(item 4) WITH the identity-gate flip discussed alongside it. SEGMENT B (the no-knob arbiter) stays open but is
low-value: the r139 offline tests pin gate-off byte-identity.

**RERUN-B5 AMENDED - DONE 2026-12-20, LIVE PASS.** The user replayed RenKaiMage on stamp r139 with the amended
args and the player window now lists race and class CORRECTLY - the D3.2 class-row law and the BCI identity-label
law are LIVE-VERIFIED; the log audit is clean (one Welcomed, zero wire-error tokens, ~100 s in-world, teardown at
exit only; `ClientLogs/AOC.log` 05:29:57Z).

**EXIT EXECUTED (r140, 2026-12-20, user word "let's do one and commit"): `AOC_ARCHETYPE_DRIVE` AND
`AOC_BCI_IDENTITY` now DEFAULT ON.** Three call-site literals + comments/docs; `=0` on either gate restores the
exact old stream shape. Bard rows stay byte-identical (the profile short-circuits to the pinned baseline, the
class row to the captured constant, and the identity 0/0 entries are live-proven clean - r138b isolation boot).
The WORLD carrier stays OFF (body chase closed at r131). THIS PLAN'S LIVE ITEM IS DONE - the archetype-driven
identity+gameplay program (r122 C-track + r139 class row) is the shipped default path. **r141 (2026-12-20):
per-class STARTER GEAR shipped on the same profile seam** (`ArchetypeProfile.StarterGear`, kits discovered in the
client's OWN starter-kit table CacheDB.dbc sec 289 - 6/8 classes verbatim-from-data with the fixture as the
external law-anchor, Fighter/Mage curated; evidence + live card: `Debugging/gear_per_class_r141.md`). Backlog
re-scored by the r141 census (`Debugging/per_class_ground_truth_census_r141.md`, commit `2fd691a`) - see sec 10.

## 10. Deferred / open (post-r122 candidates - re-scored by the r141 census, 2026-12-20; CLOSED items r143, 2026-12-21)

- **PER-CLASS STATS - CLOSED NEGATIVE (r143):** the located StartingStats tables (anchors 289/290/291)
  carry NO per-class numerics - CLASS x8 / RACE x9 rows are design ids + localized-string refs with
  ALL-ZERO payloads; the fixture six occur nowhere in the 144 MB dbc; the values are SERVER-SIDE data
  (`Debugging/stats_per_class_r143.md`). The swap point SHIPPED ready: `World/StartingStats.cs`
  (`StartingStatsKit`) + `ArchetypeProfile.StartingStats` + `StatsStreamEmitter` six-f32 substitution (fixture = byte-identical).
  Only an authentic value source is missing (future capture; race-bonus pairing documented open).
- Per-class bar layout - **SHIPPED CURATED (r143):** `ActionbarSlotTable.ComposeClassBar` - bank 0 = up
  to 9 real GRANTED abilities (SEC24 template order for Ranger/Mage; ascending catalog grants for the
  six placeholder classes; SEC43 refs excluded BY TYPE), + quick-slots verbatim. CONTENT authentic,
  ORDER curated (no layout truth exists; captured bar = 5 rows, "57" was KnownAbilities). Bard
  byte-identical. Evidence + live card: `Debugging/bar_per_class_r143.md`.
- Per-archetype GCD - **CLOSED by the census:** the 8 s GCD is a client CDO constant (`ABaseCharacter+0xBE8`),
  zero global-cooldown data file-wide; per-ability cooldowns already ride compiled expressions.
- **BARS (wire-verified, DISPLAY OPEN - user 2026-12-21):** the r143 curated Mage bar rode cleanly (receipt fingerprint = the known-good Bard baseline: AddPropertyCmd waves + 4x client ServerSetActionbarSlotUseData echoes, zero error tokens across 57,391 lines) - BUT the hotbar UI has shown ZERO abilities in EVERY emulator boot (user-confirmed r143 + "not on past runs"). Wire-law SHIPPED and correct; VISIBLE population is an open display-side item pending the genuine-server comparison datum (did the real Nov-2026 server session's hotbar actually show icons?) - candidate mechanisms banked: client HUD reads a locally-filtered bar (r122 client-local ability filter), FTUE-gated visibility, or post-receipt client reset (the 4 Set RPCs). The r122 guess it replaced: e0 = classIds[0] + 4 quick-slots.
- Per-archetype leveling seed - **CLOSED BY ANALYSIS (r145, 2026-12-22):** window-B FFMap anatomy byte-verified
  (129-bit [alloc][u64 0][changed][1b 0] header; zero-element delta shape proven live at h2) but the count
  semantics are undecipherable from the single capture, and the authentic XP LADDER keyframes are
  EXTERNALIZED in the dbc (anchor[295] x132 pool refs) - not client-side data. Curve harvest committed to
  `World/LevelingCurves.cs` (LevelUpCurve families FOUND, 122/122 rows accounted); non-Bard progression
  stays the live-healthy Bard placeholder (assumption 4). Remaining lever: EvalCurve trace run card
  (`Debugging/progression_seed_r145.md` sec 5) -> real ladder becomes a one-table drop-in.
- D3 provider-schema dig (expression -> field law; re-pins per-ability cooldowns).
- The keyed table's 17-record gap vs the live provider num=2130.
- **ClientAdjustPosition emission (the POSITION-CORRECTION authority path)** — same ch19
  envelope as the good-move ack (sec 8 M4b) with the wider param block
  (ts, NewLoc, NewVel, NewBase, bone, flags, movementMode). Needed for the eventual
  anti-cheat server (the user's stated reason M4 must stay open); blocked only on a
  move-validation policy, not on wire knowledge.

## 11. Verification ledger (offline, this round)

- **2026-12-16 (checkpoint):** `Aoc.GameServer.Tests` 795 passed / 5 skipped / 0 failed (800) + Store 11/11 +
  Services 47/47 + Protocol 154/154 + Tether 19/19 + `Aoc.DocTests` **11/11** (the gate-ledger guard added).

- GameServer suite 762 passed / 5 skipped / 0 failed = r121b's 752/5 + the 10 new
  ArchetypeProfileTests (all bit-exact predecessors UNMODIFIED - the wire arbiter).
  Store 9, Protocol 154, Services 45, DocTests 9/9, Tether 19.
- Exporter: two `--stable` runs byte-identical; pins incl. 57/57 wire cross-check.
- Dev DB re-imported: 212 keyed guids, QW numeric-exact (typeof()/numeric checks only).
- Mage synthetic block + FromCatalog-mage block both walk to the exact end offline.

## 12. r144 BAR FIX-A (2026-12-21): enum-correct use-type on curated bank-0 rows

Dig `Debugging/hotbar_empty_r144.md` (mechanism table + genuine/emulator log diff): the only bank-0 row
form ever observed to RENDER = use=2 (Skill) + REAL SkillRankId (Quick Wit, user cards r77/r102b/r119);
every zero-icon observation rode the r122 "design form" = use=2 + rank 0 with ABILITY-table ids -
unresolvable, because `EActionbarUseType` (SDK `GameSystemsPlugin_structs.hpp:715-726`) is 1=Ability /
2=Skill, NOT the "design-ability form" the r122 comment claimed. FIX-A: `ComposeClassBar` emits use=1
(the captured quick-slots' own plain-Ability form) - one constant + test re-pins (`PerClassBarTests`,
`ArchetypeProfileTests.FromCatalog_mage`); Bard captured rows untouched = in-boot positive control.
TWO-BOOT VERDICT CARD: BOOT-1 plain + RenKaiMage -> hotbar slots 1-9 show ability icons; BOOT-2
`AOC_ARCHETYPE_DRIVE=0` + Bard -> Quick Wit still visible. BOOT-1 empty while BOOT-2 visible = FIX-A
falsified cleanly -> trace run card (hotbar doc sec 7), no further guessing. Follow-up banked: the 4
`ServerSetActionbarSlotUseData` uplinks (genuine sends ZERO - our own artifact; targets unknown; the
no-debugger host-side decoder spec at hotbar doc sec 7.3 settles it).
