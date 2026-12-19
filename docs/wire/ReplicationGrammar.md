# Replication Grammar – AOC-ROTP-CS

> **Status:** CONFIRMED (2026-08-12 Phase A; re-synced 2026-08-13; pawn topology §3.3 added 2026-08-15; post-SNA reader trace §2/§3 re-synced 2026-08-24 — see `evidence/2026-08-23_postSNA_trace.md`).
> **Evidence:** IDA decompiles (`sub_3F2C340`, `sub_3F2DA40`, `sub_3F2F820`,
> `sub_3F2DC60`, `sub_44E55B0`, `sub_4285F10`, `sub_1D30010` — dumps in `docs/ida/`);
> 2026-08-23 session: `sub_3F2A2A0` ProcessBunch, `sub_42740F0` InternalLoadObject,
> `sub_427E810` ReceiveNetGUIDBunch, `sub_44E4A40` ActorRootPreInit
> (`evidence/2026-08-23_postSNA_trace.md`);
> code `src/Aoc.GameServer/Replay/SpawnHeaderReader.cs` (offset constants),
> `src/Aoc.Protocol/Replication/ContentBlockReader.cs` + `ActorRootReader.cs` (reader ports);
> live x64dbg parse 2026-08-03 (15,685/15,685 batches).
> **Scope:** single source of truth for SerializeNewActor → V3 Content Blocks → Post-V3
> Root Property Substream. Schema-agnostic and fixture-free where possible.

## Superseded

- **"Storage window law: `valueBits = 837 + 89 x SlotCount`, an empty `FItemStorageNode` = 89 zero
  bits, container slot counts 140/166/200/48, 14 item records in the Equipment window"** (the r85
  "grid law", recorded in `docs/archive/STATUS-round-log-r131.md` and used by `StoragePayloadEmitter`
  until r133) - SUPERSEDED 2026-12-17 by **section 2.9**. The r85 TOTALS were right; the LENS was 1 bit
  short: the array count is a **u16 at value bit 676** and the two "pinned" u32 reads at body+64 /
  body+546 straddled `[1b presence][u16 count]`, which doubled every slot count and halved the node
  width. Honest widths: nodes 178 (empty) / 1273 (occupied), slots 70/83/100/24, 13 items, and the
  item interior is a fixed 1,095-bit native record.
- **Per-property `SIP(NumPayloadBits)` / "Both converge at SIP(NumPayloadBits)"**
  (§4.1/§4.2, and the block-level `ReadSip(vtable+408)` label in §2.2) — corrected
  2026-09-14 from the `sub_3F2DC60` + `sub_3F2DA40` disassemblies: BOTH NumPayloadBits
  reads go through vtable slot 51 (+408) = `sub_14F5750`, a chunked 7-bit reader with
  **no Max** argument and a 5-chunk (35-bit) cap. The wire bytes are identical to the GT's
  `ReadSip` (flag-0 chunk ends the value), so no reader change was needed — the correction
  is the slot identity, the cap, and the retirement of the plain-SIP framing language.
  Trace-verified: P=0→8b, P=1→8b, P=129→16b, P=3449→16b.
- **§2.4 "terminator `0x00`"** — there is no explicit terminator byte; the final chunk's
  flag bit (bit 0) is 0. Corrected 2026-09-14 (see §2.4).
- **Post-V3 "handle uses full-width `SerializeIntFull`"** (§5 framing bullet) — the
  client's handle read is the variable-width bounded `sub_14F5520` (breaks at
  `mask*2+value >= MAX`, MAX = `S+1+C` per call, §4.2). GT's fixed-width form with a
  schema-derived bound is a convenience that is width-correct only while the bounds and
  widths agree; the P2.3 oracle's bounded mirror is the client-faithful form.
  Corrected 2026-09-14.
- **"Channel-actor blocks carry no SIP payload length (0-bit sub-reader)"** (§2.2) —
  corrected 2026-08-25 from `sub_3F2DA40` + `sub_3F2C340` verbatim: the no-SIP 0-bit
  carve belongs to the **bDeleted-block flag byte**, not the channel actor; the
  `SIP(numPayloadBits)` prefix is read for every non-deleted block, channel actor
  included. Also corrected there: the dispatcher's reader is the CARVED SUB-READER and
  its PreInit gate is the header's FIRST bit (`hasInit` out-param), not isChannelActor.
- **"The `[x][1]` channel-actor block is the terminal V3 block / the PC open ends
  with an explicit zero-payload terminator"** (§3.1/§3.2, 2026-08-18..24) —
  corrected 2026-08-24 evening from the genuine decode: the real stream has NO
  terminal marker (ProcessBunch's loop exits on reader exhaustion) and the genuine
  PC open has the channel-actor's `[1][1]` root block FIRST with a 519-bit payload,
  followed by sub-object blocks. The "terminator" reading came from walking at the
  transform end instead of transform-end+40 (`PcV3BlockGenerator
  .PostTransformTailBits`). See `evidence/2026-08-23_postSNA_trace.md`.
- **"Content-block sub-object refs are SMALL SIP package-map export indices
  `(index<<1)|1`"** (2026-08-19 a.m./p.m./"final" entries, also mirrored in
  `ClientLogs/pc_genuine_blocks.md`) — overturned 2026-08-24 by IDA:
  `sub_42740F0` opens with an unconditional 128-bit `sub_141E960` read; the flags
  byte exists only when ObjectId==1 or during `ReceiveNetGUIDBunch`
  (`sub_427E810` scopes `*(pm+336)=1` strictly around its own loop); SNA resolves
  through the same vtable+832 from raw-128 bytes (live-proven). The genuine-capture
  "sub=63 → index 31" readings were reassembly-framing artifacts. See
  `evidence/2026-08-23_postSNA_trace.md` fact F2.
- **§3.2 transition rule "after last V3 block, next bits consumed by
  `ReceiveProperties_r`; no SIP(0) terminator required"** (2026-08-12) — overturned
  2026-08-24 by IDA: `ProcessBunch` (`sub_3F2A2A0`) consumes ALL post-SNA bits via
  the content-block loop itself; there is no separate ReceiveProperties pass over
  remaining bunch bits. The channel actor's properties are the `[x][1]` block's
  INLINE data, consumed by `ActorRootPreInit sub_44E4A40` as
  `[magicBit][SIP cmdCount][if magic: u32 0xABADBE0D][tree]`, and success requires
  `cmdCount == 0` (nonzero ⇒ the "ReceiveProperties: Invalid property terminator
  handle - Handle=<count>" log + bunch fail). See evidence file facts F1/F3.
- **§2.1 legacy header reading ("bit0=isChannelActor", "bNew"/"hasPayload"
  bits)** — corrected 2026-08-24 against the `sub_3F2C340` decompile: bit0 is an
  OUTPUT flag (`*a4`), bit1=1 returns the channel actor immediately;
  `bStablyNamed` follows the SubObj GUID; EngineNetVer>=30 gates
  `bDeleted`+CloseReason-byte vs a second vtable+832 ClassObj read;
  EngineNetVer>=18 gates `bOuterIsActor` (+outer via vtable+352 only when 0).
  Matches `ContentBlockReader.cs`.
- **§1.2 "Total residual: 127 bits SNA tail, stock UE5.6"** (2026-08-12) — wrong.
  The genuine capture has NO SNA-caller residual gap; the 127-bit value was an
  artifact of the phantom `captured_pc_spawn_reassembled.bin`. Code constant is
  `SpawnHeaderReader.SpawnTailResidualBits = 0` (2026-08-19 re-baseline);
  `WriteSpawnTailResidual` emits nothing on the synthetic run path.
- **"Pawn post-V3 root property stream + 72-bit compressed NEW-ref byte-exact vs the
  ch78 `PlayerState` ref"** (2026-08-15 a.m.) — misparse. The ch78 pawn ActorOpen has NO
  post-V3 property substream: the entire 807..4950 region is V3 content blocks (§3.3),
  and the "h10 Owner / h15 PlayerState" handle entries plus the "72-bit ref"
  `FD 38 4F A1 02 88 96 26 01` were overlapping-bit phantoms of the garbage-cascaded
  block walk that stopped at bit 2656. The real ch78 GUID-bearing region carries bare
  128-bit `FIntrepidNetworkGUID`s (`0x934B4..` = pawn+12 etc.), not 72-bit refs.
  `PostV3ObjectRefTests` remains valid as an `ObjectRefCodec`/`PostV3PropertyStream`
  round-trip only — its "byte-exact vs capture" interpretation is retired.
- **Synthetic pawn `WriteV3Blocks`** (deleted-0xEE block, +10..+15 component offsets,
  `0xABCDEF0123456789` class placeholder, 88-zero-bit actor-root, 4x post-V3 object
  refs) — retired 2026-08-15: none of that structure exists in the capture; replaced by
  the capture-derived `PawnSpawnTemplate` (§3.3, BitDiff −1 on ch78/94/111).
- **Block-SIP "no block-level SIP after `[0][0]` blocks"** (2026-07-30) — wrong. The
  2026-08-03 live parse shows every `[0x]` block reads `SIP(NumPayloadBits)` then carves
  the payload sub-reader; the only no-SIP path is the IDA `*a3==1` dynamic-creation
  exception (§2.2), a dead branch in practice.
- **V3 start @4011 / 11-block profile** (2026-07-30) — misparse of the 197-bit spawn-info
  tail; retired by T2.5 (2026-08-07) and Phase A (2026-08-12). See §3.1 for the
  dual-offset framing (4126 fixture vs 4140 client-exact).
- **"Block 16 (GlobalGMCommands) RE-ADDED"** — false for the capture; block 16 is a
  `[0][0]` stub in the truncated-tail interpretation (hypothesis only).


## 1. SerializeNewActor

### 1.1 Export Section
* Export count, `bHasRepLayoutExport`
* GUID list per export: Actor, Archetype, Level
* Archetype paths from static class defaults

### 1.2 SNA Tail
* `sub_4285F10` SNA → `ProcessBunch`
* Vector per property: `has(1) + quantize(1) + slot69(0 bits) + SMALL/MAIN`
* MAIN codec `sub_1D30010`: `SerializeInt(128)` prefix, scale `>>6 1bit`, `numbits &0x3F`, `sdec(x^(1<<n-1))-(1<<n-1)`, div-by-a1
* Rotation `has+value`, 3×128-bit GUIDs at 3545/3673/3801
* ~~Total residual: 127 bits SNA tail, stock UE5.6~~ — **corrected (2026-08-24): no
  residual exists on the genuine wire; `SpawnTailResidualBits = 0`** (see Superseded).
* **PC-channel post-transform tail (2026-08-24, genuine-capture proven):** the real
  PC open carries **40 all-zero bits between the transform end and the first content
  block** (`PcV3BlockGenerator.PostTransformTailBits = 40`; decodes as five
  packed-zero fields under AOC's 8-bit SIP). The live client consumes exactly 40 bits
  there (x64dbg post-velocity → block-loop traps). The full-replay sweep shows every
  OTHER channel's open has a ZERO-width tail — re-verified (Phase 5 item 6,
  2026-09-22) with a VALID PlayerState open (ch130, the real PS archetype
  0xC3E8EE6168429C0D: zero-run=0 at T=487, exact 2-block walk —
  ConstantSemanticsDiag/Tests); the sweep's ch125 3-bit and ch80 48-bit runs are
  misparse artifacts (garbage archetypes, spurious hasVel). The tail is PC-specific.
  **Reader unattributed (Phase 5 item 6, 2026-09-22): the long-standing prime suspect
  is OVERTURNED** — the UActorChannel vtable slot +1000 (base `0xA60DE80`; slot 112 =
  `sub_3F30430`, the bunch dispatcher) resolves to `sub_3F1C7D0`, a flag-setter that
  clears channel-flag bits 8-9 at +0x50, sets bit 3, and tail-calls slot 106 (a
  return-minus-one stub) — it reads ZERO bunch bits. All direct-window suspects are now
  ruled out: the SNA tail (`sub_4285F10` reads nothing after the velocity),
  SetChannelActor (`sub_3F3E000`), the +1000 call, and the actor-creation path
  (`sub_41957A0`'s callees are all transform/actor machinery). The reader must be
  reached via a deeper path — named residual. Retirement of the 40 bits is NOT safe
  (live-proven consumption). See `evidence/2026-08-23_postSNA_trace.md`.

### 1.3 NetGUID Minting
* `ObjectId / ServerId / Randomizer = SpawnEmitters.RndFor(obj)`
* First-principles, deterministic

## 2. V3 Content Block Grammar

### 2.1 Header
`ReadContentBlockHeader sub_3F2C340` (re-synced 2026-08-24 to the decompile; matches `ContentBlockReader.cs`):
* Bit 0: out param `*a4` (consumed by the payload reader)
* Bit 1: if 1 → return channel actor immediately, nothing further read
* Sub-object NetGUID via vtable+832 (`sub_42740F0`): **raw 128-bit FIntrepidNetworkGUID**;
  flags byte only when ObjectId==1 or export mode (`ReceiveNetGUIDBunch` scope only)
* `bStablyNamed` 1 bit; if 1 → early-return paths (no class/outer reads)
* If `bStablyNamed == 0`, EngineNetVer >= 30:
  * `bDeleted` 1 bit → if deleted: CloseReason raw byte, block done (no payload SIP)
  * else ClassObj = second vtable+832 read (raw 128-bit)
* EngineNetVer >= 18: `bOuterIsActor` 1 bit; only if 0 an Outer GUID follows (vtable+352)
* On success the client `StaticConstructObject_Internal`s the component and registers it

  **Registration semantics (r40, 2026-10-24 - VERIFIED offline, live test pending):** a fragA
  NoLoad PATH export resolves ONLY against an object the client can find by name under the outer
  (a NATIVE pawn member - how the five storage markers 0x9DCCA8..B0 resolve); a DYNAMICALLY
  created component (e.g. UResourceStorageComponent, guid 10341556 - the genuine's next
  allocation after the pawn's 8 subs, with NO registration anywhere in the fixture) needs the
  CLASS-CARRYING block form above + a fragA class-chain export (leaf NoLoad=false under the
  /Script module package - the GmCommands form). The 139-bit stably-named markers in region 955
  ([00][guid][stably=1][SIP 0]) bind guids only; they never construct. See
  ResourceStorageBind.cs + STATUS 2026-10-24h.

### 2.2 Payload
`ReadContentBlockPayload sub_3F2DA40` (re-synced 2026-08-25 against the decompile; 2026-09-14 reader identity):
* If the header's out-flag byte is set (the **bDeleted** path only) → 0-bit sub-reader, NO length read.
* Else `NumPayloadBits` via `vtable+408` (slot 51 = `sub_14F5750` — the SAME §2.4 chunked reader as
  the per-property NumPayloadBits; no Max argument) → carve that many bits into a SUB-READER.
* **This applies to EVERY non-deleted block — including the channel-actor block** (the earlier
  "channel actor ⇒ no SIP length" reading is in `## Superseded`). The dispatcher receives the
  CARVED SUB-READER (`ProcessBunch` passes `v106`), so leftover unread bits inside a block
  payload are legal and simply skipped when the parent cursor moves to the next block header.

### 2.3 Block Types
* `[0][0]` Dynamic sub-object stub
* `[0][1]` Actor-root
* `[1][0]` Stably-named sub-object
* `[1][1]` Actor RepLayout

### 2.4 Chunked Integer Encoding ("SIP")
* 8-bit chunks, LSB-first: `byte_i = (c_i << 1) | flag_i` — 7 value bits per chunk (bits 1..7),
  bit 0 = continuation flag (1 = more chunks follow, 0 = final chunk). There is **no explicit
  terminator byte** — the final chunk carries flag 0 (it happens to be `0x00` only when its
  7 value bits are all zero).
* Client reader `sub_14F5750` (vtable slot 51, +408) is called with **no Max** and caps at
  **5 chunks (≤ 2³⁵−1)**. Called from BOTH the block-level payload length read (`sub_3F2DA40`)
  and the per-property `NumPayloadBits` (`sub_3F2DC60` @0x3F2E1EB).
* GT's `Ue5BitReader.ReadSip` decodes the identical format (10-chunk cap); `WriteSipByte` matches
  fixture. The old "terminator 0x00" wording is a misdescription of the flag-0 final chunk — see
  Superseded.

### 2.5 Actor-Root / nested-payload reader (custom-mode `[0][1]`)
* `sub_44E55B0` — the recursive nested reader (custom-mode actor-root tree AND the
  StablyNamed sub-object prelude of §2.6). **Superseded 2026-09-18 (field-by-field):** the
  old `SIP(cmdPlus1)` / `SIP(valueBits)` / `SIP(elementCount)` characterization is wrong — the
  handle and bit-count are slot-51 NumPayloadBits (no Max), the value is read by
  `sub_14F3CC0`, and the descriptor Max (`*(descriptor+32)`) is a post-read check. Owner:
  `ida/TRACE - Nested Payload Reader Chain.md` §4.
* Schema-agnostic decode implemented in `ActorRootReader`

### 2.6 Nested content-block prelude (StablyNamed sub-objects, 2026-09-18)

A StablyNamed sub-object block payload is NOT always a plain per-property stream. When the
PreInit nested predicate is set, the payload OPENS with a nested content-block prelude that
`sub_44E55B0` consumes before the property stream begins. `sub_3F2F820` runs PreInit
(`sub_44E4A40`) on init; the predicate `(*(a2 + 72) + 240) & 1` (bit 0 of the byte at
`*(a2+72)+240`) selects the nested path (`sub_44E5420` → `sub_44E55B0`) over the plain path
(`sub_44E6570`). The nested walk terminates on a slot-51 handle read of 0 and returns to
`sub_3F2F820`, which prepares the property reader at the bunch's current position and reads
the first property via `sub_3F2DC60` (Mode B: slot-50 handle Max = `S+1+C`, slot-51 payloadBits).

**ch8 ord2 blk5 byte mapping (2883-bit StablyNamed sub-object payload):**

| Region | Bits | Content |
|--------|------|---------|
| nested prelude | 0 .. 1328 | `sub_44E55B0` nested-block walk (slot-51 handles), ends on handle == 0 |
| first property handle | 1329 .. 1333 | H = 4 via slot-50 SerializeInt, Max = S+1+C = 2+1+28 = 31 (5 bits) |
| payloadBits | 1334 .. 1349 | P = 1533 via slot-51 NumPayloadBits (16 bits) |
| value | 1350 .. 2882 | 1533-bit property payload |
| end | 2883 | == block total |

The GT mirror (`ReplayPerPropertyDiff`) does NOT decode the prelude; it anchors its end as
`preludeEnd = event0.PosH − SerializeIntWidth(event0.H, Max = S+1+C)` = 1334 − 5 = 1329
(deterministic, no brute-force — the slot-50 handle width from the verified grammar plus the
client-logged first-property handle/position). Plain blocks have no prelude (the anchor fails
open to 0). Owner of the field-by-field nested-reader grammar:
`ida/TRACE - Nested Payload Reader Chain.md`.

### 2.7 The component-state WALK-CHAIN grammar (IDA-pinned 2026-10-16; 100% verified)

Extends §2.5/§2.6 with the full driver/walker grammar, decompiled end-to-end
(sub_44E4A40, sub_44E6570, sub_44E6B90, sub_44EC2A0, sub_44ECCC0, sub_14F5520, sub_14F5CB0).

**The driver (sub_44E4A40), per block payload (gated by the block-open flag a4):**
1. `[1-bit flag]`.
2. `[slot-51 varint]` = the ord = the visit-count of the first command to process.
3. `if (flag)`: skip 32 raw bits (read-and-DISCARDED, never validated — the "0xABADF00D"
   region on flag=1 payloads). Emitters should use flag=0 chains.
4. The walker (sub_44E6570). **Success requires the final status = 0** (the driver checks
   the same stack slot the walker keeps updating).

**The walker (sub_44E6570):** commands = 32-byte entries in a linked list (+8 = next index+1,
+22 = object index, +28 = type/leaf flag, +32-byte stride). The ord/status values are
VISIT-COUNTS along that list (not raw indexes) — the counter pre-increments per visited node
and the walk skips forward until the counter equals the expected value. Per processed command:
* **Leaf** (cmd+28 != 0): the value = BARE bits read by the property's `SerializeItem`
  (FProperty vtable+200) on the live reader — NO length prefix. Then `[slot-51 status]`
  (= the next visit-count; if flag: +32 skipped bits).
* **Array/parent** (cmd+28 == 0): `[raw u16]` (element count) + the parent processing
  (sub_44E0900) + `[slot-51 status]`, then per-element recursive sub-walks. The "high
  commands" (64..187) observed in captures = visit-counts inside these element sub-ranges.
* Status 0 = the terminator: the walker skips the remaining list (no further wire reads) and
  returns success. An EMPTY CHAIN `[flag 0][varint 0]` is valid (our ch3 root's "9-bit
  empty changelist" was exactly this).

**Verified wire facts (fixture-proven, IDA-consistent):**
* Command index = flat replicated-property index **+ 1** for component channels / **+ 6**
  for actor channels (pawn: Instigator=18, PlayerState=21, Controller=22; PC: PlayerState=19,
  SpawnLocation(Vector)=22; CombatInfo ord5 = bIsDead 1-bit, payload 18/18 EXACT;
  ResourceStorage ord3 = ItemLocationType 5-bit, 22/22 EXACT).
* Serializer widths: bool=1b; i32/u32=32b raw; **f32 has TWO FORMS (CORRECTED 2026-11-20 by
  the M1 law): the CHAIN-form leaf reads 64b (the vtable+200 8-byte reader), while INSIDE a
  0x202 struct-bulk value the native serializer writes f32 as 32b raw LE — the morph scalar
  header + array elements tile member-for-member at 32 bits. The old "chain 1 closes exactly
  on the 64b float" clause belonged to the superseded [s26 @137] misparse; chain-1's closure
  is pinned by the 64-bit guid landing the next ord @73)**; i64=64b raw; FVector=3×f64 (192b);
  objref = raw 128-bit FIntrepidNetworkGUID; FGuid net-form = 32b (CharacterGuid case);
  FString = `[i32 count: negative⇒UTF-16 (2B/char) | positive⇒ANSI, count incl NUL][raw chars]`
  (sub_1340770, IDA-pinned — matches the TMap-key decode); enums = ceil(log2(CCount)) bits
  (EItemLocation CCount=19 → 5b, EXACT; ECharacterGender=1b, ECharacterRace=4b,
  ECharacterClass=29→5b, EFCharacterCustomizationBodySections=21→5b).
* **A block's INITIAL payload = ONE CHAIN consuming the WHOLE payload** (the v46 live trace,
  2026-10-19 — SUPERSEDES the multi-chain reading AND the [chain][changelist-in-the-initial]
  model): every one of the 14 traced initial walks ends with its ord-0 read EXACTLY at the
  payload limit; the changelist records (§2.8) = the DELTA-bunch form. The morph block =
  `[flag 0][ord 4][64b guid][ord 7][THE WHOLE CharacterCustomization STRUCT as one 0x202
  bulk-leaf value, [81..26942)][ord 0 @26942..26950]` — **the ord-4 record = a 64-BIT GUID
  LEAF (live-proven: the run-3 walker read the next ord at bit 73 = 9+64, the varint there
  = 7 = its own printed ReadHandle)**, and the ord-7 record = the CC property's cmd with
  kind 0x202 = a STRUCT-BULK leaf reading the entire FCharacterCustomizationSaveData as ONE
  native value. The old `[s26 @137][64b float][s0 @209]` tail and the multi-chain split
  (chain2/3/4) were misparses of the ord-7 struct-value region. The ord-0 at 26942 is proven
  by the zero-tail + the handle-0-fatal law (a nonzero changelist tail of zeros cannot be
  what the genuine parsed).

**THE V46-MEASURED CH19 COMPONENT (2026-10-19, the complete ground truth):** the cmd list =
11 cmds — [0]bReplicates(0x103) [1]bIsActive(0x103) [2]AppearanceIDs(a 0x000 PARENT, end=5:
the element template = cmds [3,5)) [5]id.Guid(0x102, 64b) [6]id.TypeId(0x102) [7]id.Name
(0x107 FName) [8]CharacterCustomization(0x202 STRUCT-BULK) [9]bForceHideHeldItems(0x103);
the ords (the visit counter): 1/2 bools, 3 the AppearanceIDs parent (one slot), 4/5/6 =
id.Guid/TypeId/Name, 7 = THE STRUCT, 8 = bForceHide. LIVE-MEASURED LEAF WIDTHS (the
LEAF→ORD pos deltas across all traced classes): 0x102 i64 = 64b, 0x103 bool = 1b,
0x104/0x105 = 32b, 0x106 = 8b, 0x008 object = 128b, 0x30A 3-double = 192b, 0x115 = 1b,
0x006 = 3b (an enum); the 0x107 FName and the 0x202 struct = VARIABLE (a 152b struct element
in a PCNT-4 array; a 960b struct consuming its whole 977b payload; the CC = 26861b). The
element-walk ords climb 2,3,4... per element (the shared expected ord; the counter resets
per element).

**The primitive serializer dispatch chain (IDA 2026-10-12, name-verified):**
walker → `FProperty::SerializeItem` (vtable+200) = the shared wrapper **sub_16DE940** →
the per-class thunk (vtable+192) → the archive **adapter** (ctor sub_14EBF40, vtable
`off_9E22E70`, wraps the live reader) → the per-type reader slots → `slot 48 = sub_14F48E0`
(read N bytes) → `slot 49 = sub_14F5140` (**read 8×N raw bits** — everything bottoms out here).
Reader widths: 1B (0x14F46A0), 2B (sub_14F46E0), 4B (sub_14F05C0), 8B (sub_14F4730); each has
a fast byte-aligned path, a bitwise path, and a **byteswap (big-endian) path** (sub_14E7250/
sub_14E72C0/sub_14E7320) gated on the archive's byte-order flag (**reader+0x2A bit0**).
Gen-code property class enum (from the class-name string getters): 2=FInt16Property(→2B),
3=FIntProperty(→4B), 4=FInt64Property, 5=FUInt16Property, 6=FUInt32Property,
7=FUInt64Property, **0xA=FFloatProperty (→ the 8-BYTE reader = 64 wire bits)**,
0x14=FStrProperty(→ the string form), 0x16=ArrayProperty (144B alloc, inner@+120,
`+200` = the array serializer sub_16D55F0: [raw u32 count → resize → per-element ctor →
per-element vtable+176]), 0x17=MapProperty (2 inner params). CAVEAT: in the STALE IDB the
FInt64Property thunk (0x1610130) jumps to the 4-byte reader slot — an old-build artifact
(the IDB's FDesignDataObjectId = 56B ≠ the live 24B; the live build is expected to point
Int64 at the 8-byte reader — verify at the next live session).
* The morph block (955 blk[8], 26,950b): chain 1 = `[flag 0][ord 4][64b guid][ord 7 @73]` + the
  ord-7 record's bits (the 2026-10-18c live correction — see the chain paragraph above; the
  old "[128-bit id][status 26 @137][64b float][status 0 @217]" reading is superseded); the
  FaceMorphWeightMaps TMap pairs (the 83-pair region ~[8204..26943), count @8171 = 83)
  are real (sane names/weights). Pair frame CORRECTED 2026-11-20 by the M1 law below:
  `[1b leading 0][i32 len incl NUL][ANSI chars NUL][i32 FNameNumber][f32 weight]` — the old
  "[1 zero pad] per pair" was the NEXT pair's leading 0 bit (weights decode as clean floats:
  -0.7, 0.74, 1.0...; the 'Racial' keys carry FName Numbers 2/3/4 = Racial_2/3/4 body-section
  variants). The old "ALL ARRAY COUNTS are slot-51 varints" claim is REFUTED for the struct
  interior: inside the 0x202 bulk value every array/map count is a RAW u32 (decal count @1058
  = 2, blend @1941 = 2, sections @2138 = 30, map @8171 = 83 all read clean); the varint form
  belongs to the chain/changelist HEADERS, never to the struct's native interior.

**THE MORPH ORD-7 STRUCT INTERIOR = LAW M1 (CLOSED 2026-11-20, round 104 — no IDA job was
needed).** Oracles: the fresh Dumper-7 `FCharacterCustomizationSaveData` declaration order +
the v31 in-memory dump of the FIXTURE character = its live values; solvers
`Debugging/g3_header_walk.py`/`g3_header_dp.py`/`g3_header_tail.py`; full record + per-bit
table `Debugging/output/G3-header-law-2026-11-19.txt`. Over the window [81..26942):

* **scalars** (32, declaration order; the live struct has the RacialHorns pair @0xB0/0xB8 the
  stale dump lacks, between FacialHairGradient and NailColor) =
  `[1b presence][raw value if present]` — u64 64b, f32 32b raw LE, i32 32b; **RandomSeed the
  one width exception = [1b][48 bits]** (@83..130; the "16 mystery zeros" before SkinColorHue
  were the seed's high bits).
* **presence = "the value OVERRIDES the client template default", NOT non-zeroness.** The
  fixture skips (pres 0) PresetGuid/ScleraShape/Eyebrows/HeadHair/FacialHairChin/EyelashLength/
  RacialHorns/NailColor/NailOpacity and rides PRESENT-ZERO (pres 1 + 32 zero bits)
  HeadHairContrast/FacialHairChinLength/FacialHairCheekLength/FacialHairContrast/RacialHornsLength.
* **arrays** = `[1b pres][u32 count][per element [1b element-presence][native element bits]]`;
  an element rides pres 0 iff ALL its fields are zero (fixture blend[0] = {0,0,0} @1973 — the
  rule's proof; the "@1516 one-bit-off" mystery was the decal el1 presence bit @1515). Element
  forms: decal 424b (E-B round 9 verbatim), blend 160b {guid64, color64, f32 intensity}.
* after the blends: **bIsHelmetVisible/bIsCapeVisible presence bits** (@2135/@2136; fixture
  memory TRUE/TRUE = template default = pres 0). THE PRESENT FORM IS UNOBSERVED AND MUST NOT
  BE EMITTED - the r104 LIVE A/B fabricated `[1][1b]` for a store character and the client's
  reader desynced mid-struct: `ReceiveProperties_r: Failed to receive property, BunchIsError
  - Property=CharacterCustomization, Cmd=8, ReadHandle=7` -> ReceivedBunch FAILED ->
  ConnectionLost. (Pres-0 is all the genuine wire has ever carried for these two; every
  creator payload says TRUE/TRUE = the default.) A writer that may ride them waits for a
  v81e struct-interior pin.
* **SectionsValues** = `[1b pres][u32 count][count x ([u8 section key][f64 X][f64 Y][f64 Z])]`
  — 200b/entry, NO per-entry flag; fixture 30 entries keys 0..29, last ends EXACTLY @8170.
* **FaceMorphWeightMaps** = `[1b pres][u32 count][count x ([1b leading 0][u32 len incl NUL]
  [chars NUL][i32 FName number][f32 weight])]`; fixture 83 wire entries (memory 84 — one
  default entry omitted), entries end EXACTLY @26942 = the struct window end; the window +
  the chain's 8-bit ord-0 = the payload. THE CREATOR-JSON KEY -> WIRE FName MAPPING (r104,
  fixture-pairing exact on 78/79 shared keys): trailing `"_N"` suffix rides the FName NUMBER
  **N+1** with the suffix stripped and the first letter CAPITALIZED — `temples_Sharp_0` ->
  (Temples_Sharp, 1), `racial_1` -> (Racial, 2), `eyebrows_Shape1_0` -> (Eyebrows_Shape1, 1);
  keys without a numeric suffix ride number 0 (`temples_Width` -> (Temples_Width, 0)).
* **Gender/Race/Class are RepSkip = NEVER on the wire** (memory-only); bForceHideHeldItems is
  the ord-8 cmd, never inside the initial struct value.
* PROOF OF THE LAW: `MorphStructLawTests` — the genuine window decodes and RE-ENCODES
  BIT-IDENTICAL (26,861 bits, zero slack) and a `GenerativeStruct` model built through
  `MorphBlockSynthesizer.Build` reproduces the whole genuine 26,950-bit payload bit-for-bit.

### 2.8 The property CHANGELOG — `[ordinal][len][bits]` (IDA-pinned 2026-10-16; 100% verified)

After the driver chain (one per block payload — §2.7), `sub_3F2F820` loops
`sub_3F2DC60` (ReadPropertyChangeHeader) until the reader is AtEnd — the bunch length is
the terminator, there is NO wire entry count:

* `[slot-50 handle]` = sub_14F5520: LSB-accumulating bits with an early stop when
  `mask + value >= Max` (NOT a plain varint; Max = the record/property count —
  mode B: `rangeStart + 1 + count`). **The handle IS a command ordinal** — proven from
  the writer side (sub_44ECCC0 writes exactly `[ord varint][len varint][value bits]`
  per changed property, with `[0][parent-ord]` group headers and a final `[0]`).
* `[slot-51 NumPayloadBits]` (§2.4 varint).
* The payload = **length-prefixed standalone value bits** produced by the property's
  SerializeItem into a temp (SetData sub_14F5CB0 COPIES the bits out of the main reader
  via the slot-49 raw-bulk read — the main reader advances by NumPayloadBits).
* Verified closure: the 972 BaseCharacterInfo residual closes EXACTLY at Max=513/514 with
  4 entries (handles 0, 512, 0, 448; the last = 2682 bits). The earlier "24-entry clean at
  Max 481..512" was an artifact: a reparse of the CHAIN bits from bit 0 (its handle-48 =
  the [flag][ord-SIP] bits). The two leaf forms are now both grounded: chain values are
  BARE (live-proven: the ch3 guid anchor sits at a fixed bit position), changelog values
  are LENGTH-PREFIXED.

**Round 8 (2026-10-12) — the chain grammar is now IDA-complete; the round-7 open list is superseded:**

- **The chain driver = sub_44E4A40** (per chain, from sub_3F2F820 @0x3F2FA96): `[1 flag
  bit]` → the walker-ctx `a1+0` = the "+32 raw bits discarded after EVERY ord read" gate
  (this is what the flag means — round 7's fixture chains all had flag=0), then
  `[slot-51 varint first ord]` (+32 if flag), then the walker over a FRESH state
  `[0, count-1)` with counter=0. First ord 0 = an empty chain. Named mode
  (sub_44E5420 → sub_44E55B0) when descriptor+240 bit0 is set.
- **Walker (sub_44E6570) final semantics:** the counter counts ITERATIONS (++ per
  visited command incl. skipped; a skipped parent's whole subtree = ONE slot via the
  `v4 = cmd+8` jump); the expected ord (ctx a1+144) is shared across the walk INCLUDING
  element recursions; leaf = `[value][ord]`; parent = `[u16 count][ord_A]`, elements over
  `[p+1, cmd+8-1)` with the counter RESET per element, the pending ord MUST be 0 when the
  elements end, then the jump + `[ord_B]`; ord 0 / an unreachable ord = skip-to-end (the
  ord is consumed; the next `[flag][ord]` starts a fresh walk — ords can restart between
  chains, which is why round 7 saw "non-monotonic" ords inside one apparent chain).
- **cmd+28 = the data-kind code** (0 = parent; 4 = float; 7/0x14 = 64-bit; 8 = object;
  0xA..0x12 = 3-double vector/rotator = 24B; 0x19 = object-record special; …). cmd+22
  indexes the 48B property records (+8 FName, +28 assoc-cmd for types 7/10, +40 =
  ArraySize, -1 = dynamic). The ord-less array handler sub_44EF330 = the same `[u16
  count]` + per-element walks form (the full-state driver sub_44E4D20's path).
- **The ord table (ch19 component) — THE 2026-10-18c LIVE+SDK CORRECTION (supersedes the
  round-8 "five name anchors" table):** the component has SIX CPF_Net properties = the
  walker's RECORDS (the Dumper-7 dump, declaration order): 0 bReplicates, 1 bIsActive,
  2 AppearanceIDs (TArray<AppearanceId>), 3 SharedAppearanceInfoId (FDesignDataObjectId =
  {Guid i64, TypeId i64, Name FName}), 4 CharacterCustomization (FCharacterCustomizationSaveData,
  the 37 members in exact SDK order), 5 bForceHideHeldItems. The live run-3 print
  ("Property=CharacterCustomization, Parent=4") = record 4 = CharacterCustomization — the
  record list is CLIENT-CONFIRMED. The wire ORDS are the walker's per-visit counter over the
  flattened cmd tree (a skipped parent's whole subtree = ONE slot via the cmd+8 jump; the
  element-walk recursion RESETS the counter), NOT a flat property table — the round-8
  one-ord-per-property table (4 = the 128b id, 5 = the struct slot, 6..42 = the members,
  43 = bForceHideHeldItems) is REFUTED. LIVE-PROVEN ords so far: **4 = the id's Guid member,
  a single 64-bit leaf**; the member/array ords await the v46 walk trace.
- **Value-level confirmations (WalkerSim):** scalar floats = TRUE 64-bit doubles
  (SkinColorPigmentation 0.4694, NormalDetailStrength01 0.6427 — sane); the ord-4/ord-18
  values = the 0x5429E4D5/E57 DesignData guid family; the 83-pair FaceMorphWeightMaps
  map @8204 is REAL — per pair `[32b len][chars+NUL][8b][32b num][32b f32][1b pad]` with
  sane names/weights ('Cheekbone_UpDown' 0.74, 'Jaw_Corners_UpDown' 0.44 …).
- **Refuted this round:** the flat-struct S=168 candidate (garbage values, crashes);
  the v1 sim's "SectionsValues@1733 count=10" close (the 0x003FDE4E64C0 guid run
  @2386..2714 with 64/72-bit spacing sits inside its extent — a lucky close); the
  "192-bit full-struct element leaf" from round 7 (an ord-80..127 instance region, not
  one leaf).

**Round 9 (2026-10-12) — the mid-block decal form RESOLVED (supersedes the round-8 open item):**

- **sub_16D55F0 = the FArrayProperty SerializeItem** (the vtable+200 slot of an
  array-kind command): a version/name skip-gate, then `[raw u32 count]` → resize →
  per-element ctors → per element the INNER property's **vtable+176** slot — the NATIVE
  serializer, distinct from the chain form's +200. For the decal struct the +176 path =
  the flat per-member form with **32-bit LE floats** (the chain-form scalars = 64-bit
  doubles) — the round-8 "mixed widths" contradiction is resolved.
- **The decal element layout = 424 bits, CONFIRMED by value-sane decode at S=1091:**
  [Guid 64][Strength 32][ScaleU 32][ScaleV 32][Slot 8][Merge 64][OffU 32][OffV 32]
  [Angle 32][Color 64][Discoloration 32] — decal[1] reads Guid=0x5429E5CF58CC0008,
  Str=1.0, SU/SV=0.1, OffU=0.405, OffV=0.607, Ang=0, Discol=1.0 + two more real
  0x5429E-family guids — every field sane; its i64 fields sit exactly on the 9E42-family
  scan hits with the 168/160-bit flat spacings.
- **Per-member presence gating:** the 9E42-family guid starts =
  {9, 366, 431, 595, 661, 826, 891, 1091, 1259, 1419, 1516, 1684, 1844, 1975, 7758} with
  varying gaps — present members consume their width, absent members only presence bits;
  this explains the FF7EA-periodic regions (presence-bit runs) and the 003FDE4E-family
  back-to-back 64-bit run [2386..2714).
- The ch19 morph block model: [the chain head ~0..366 with the scalar records (+200,
  64-bit doubles)] + [the decal/blend array region in the native gated form] + [the GRC
  + the 83-pair FaceMorphWeightMaps map (8204..26943) + the tail]. The round-8 "flat
  instance ords 44+11k+m" reading of the mid-block ords is superseded — those ords were
  misframes of the gated native data.

**Round 10 (2026-10-12) — sub_44EF550 decoded: NO presence bits in the ord-less form
either** (unconditional +200 leaf values, [u16 count] parents, the same jump) — so no
walk form has per-member presence gating; the mid-block's varying guid gaps = record
interleaving. **E-C SHIPPED: MorphBlockSynthesizer** (src/Aoc.GameServer/Protocol/Emit)
— the semantic AppearanceCustomization model → the chain-form payload (Build) + the
reader twin (Parse), with the head chain BYTE-EXACT against the fixture's chain-1 and
the FaceMorph pair-0 form byte-exact against the fixture's own 249 bits; the
AOC_SYNTH_MORPH=1 flag splices the synthesized payload into the region-955 content
(ReplaceMorphBlockPayload, the NumPayloadBits SIP length detected by decode-validation).
Six MorphBlockSynthesizerTests green; the full suite 441/0/5.

**Round 11 (2026-10-18, the live gate) — THE ONE-CHAIN LAW + THE CHANGELIST: the
genuine morph block = [ONE sub_44E4A40 chain][the changelist records].** The live
AOC_SYNTH_MORPH run failed with the known fatal ("ReceivedBunch: Invalid replicated
field 0 in CharacterAppearanceComponent" → the connection closed) because our emitter
wrote three chains: sub_3F2F820 runs the chain driver for exactly ONE chain, then the
CHANGELIST loop (sub_3F2DC60 = ReadPropertyChangeHeader, the round-4-5 form now fully
decoded): per record `[slot-50 bounded handle, Max = rangeStart + 1 + the range
count][slot-51 NumPayloadBits varint][SetData(payload)]`, FProperty* = base +
24*(handle - rangeStart); the clean terminator = the function's FIRST check (reader
position == the payload limit → return 0 → ReceivedBunch SUCCEEDS). The genuine
mid-block decal run / the GRC / the maps = the changelist records' PAYLOADS. The
emitter now ships the one-chain form (chain A ending at its trailing ord-0, the
at-limit terminator); the changelist-record emitter = the next step. The live log also
confirmed: the splice + the component creation + the replicator attach all WORKED.

**Round 11b (2026-10-18, the 2nd live run) — the driver/loop paths resolved by disasm:**
sub_44E4A40's success = `r15w == the pending ord` (the chain ends with the ord-0
TERMINATOR — not "firstOrd == 0" as the round-8 decompile rendered); its failure log =
"ReceiveProperties: Invalid property terminator %d" (off_AA7BFE0 — absent from the live
logs ⇒ the driver PASSED both runs). The printed "Invalid replicated field 0" = the
changelist loop's fall-through (the format at 0xa8aa7b0), whose %i = a record slot the
reader never writes (stale stack, always 0) — the real meaning = an unresolvable
changelist handle with the reader MID-PAYLOAD. No Max ∈ [2..1200] closes the genuine's
26950 bits from bit 0 (the pure-changelist model refuted). The prime desync suspect =
the i32 leaf records (RandomSeed/SkinSet at 32b): never fixture-validated (no genuine
chain carries one) + the stale-IDB Int32/Int64 reader caveat. The rung default =
the chain-1-validated shape only ([ord4 id 128b][ord26 float 64b][ord0]) + the
server-side marker log.

**Round 11c (2026-10-18, the 3rd live run — the rung-1 217-bit chain) — THE DIVERGENCE
DATUM + THE ORD-4 WIDTH LAW.** The failure MOVED INTO THE WALKER: the client printed its
own rich diagnostic `ReceiveProperties_r: Failed to receive property, BunchIsError -
Property=CharacterCustomization, Parent=4, Cmd=8, ReadHandle=7` (a stock-UE5-named
print the IDB HAS — three wide copies at 0xaa7bbe0/bce0/be20, ALL inside sub_44E6570 =
ReceiveProperties_r; the live hit the third: the LABEL_34 reader-IsError check after a
MATCHED cmd's processing). The print args (disasm-pinned): Property = the cmd's record
name (parents[cmd+22]+8), Parent = cmd+22 = the record index, Cmd = the cmd index,
ReadHandle = ctx+144 = the pending ord. **The driver fully decoded:** [flag bit] → the
+32-discard gate; [first ord varint] → the initial expected ord; the walk over
[0, cmdCount-1); success iff the walker's LAST ord read = 0 (the ctx+144 slot the
walker keeps updating). **THE ORD-4 WIDTH LAW (live-proven):** the next ord read landed
at payload bit 73 = 9+64 and the varint there = 7 = the printed ReadHandle (the unique
offset whose varint = 7) ⇒ **the ord-4 record = a single 64-bit guid leaf; the "128-bit
{Guid,TypeId}" reading is DEAD** (the fixture's own bits @73 decode to the same 7 — the
old chain-1 tail [s26 @137][float][s0 @209] was a misparse of the ord-7 record's bits).
The SDK dump (Extracted jsonl + the hpp) pins the record list: SIX CPF_Net properties —
bReplicates(0), bIsActive(1), AppearanceIDs(2), SharedAppearanceInfoId(3, FDesignDataObjectId
= {Guid i64, TypeId i64, Name FName}), CharacterCustomization(4, the 37 members),
bForceHideHeldItems(5) — rec 4 = CharacterCustomization = the live print ✓; the wire ords
= the per-visit counter over the flattened cmd tree (the round-8 43-slot table refuted).
The emitter now ships the live-grounded minimum: **[flag 0][ord 4][64b guid][ord 0] =
81 bits** (the changelist then finds the reader AT the payload limit = its clean exit).
The remaining open item = the ord-7 record's cmd identity (cmd 8, record 4) and why its
value read overran our 217-bit payload while the genuine's 26950 absorbed it — the v46
x64dbg walk-trace instrument (Debugging/x64_bp_setup_v46_ch19_walk_trace.dd64, six
log-only BPs: the chain start, per-visit, the leaf-read start, the parent count, both
ord stores) captures the full visit-by-visit walk + the ground-truth cmd table in one
login. The round-11b "i32 leaf width" desync hypothesis is SUPERSEDED — the desync began
at the ord-4 record itself (the 64-bit read), not at any scalar.

**Still open (do not treat as verified):** ~~the ord-7 record's identity + value form~~
CLOSED (the v46 trace pinned cmd 8/record 4/0x202 struct-bulk; the interior = LAW M1,
2026-11-20 — see the §2.7 entry); ~~the re-derivation of the member/array ords~~ MOOT (the
members ride NO ords — they are the struct bulk's native serialization); ~~the map-head gap
[8186..8204)~~ CLOSED by M1 (sections-pres through the map count u32 @8171..8202 + the entry-0
leading bit @8203); ~~the float VALUE interpretation inside its 64 wire bits~~ CLOSED (the
two-form law: 64b chain-form vs 32b raw inside the struct bulk). Also open: some
varints are 2-chunk with a trailing zero chunk (83, 15) while the validated ord varints
are 1-chunk — unexplained; the changelog entry interiors (sub_44E4620); the actor-channel
prelude command-1 value; the AlignmentContainer schema; WHICH blocks take the chain form
(morph) vs the changelist form (972); the live Int64 thunk slot (the stale IDB points it
at the 4-byte reader — the ord-4 read = 64b live-proven, so the live chain path reads
i64 as 8 bytes, but the stale-IDB caveat stands for other paths).


### 2.9 The `ClientReceiveStoragePayload` value law - `FItemStorageData` (property-narration pinned 2026-12-17; capture re-encode proven)

**Evidence.** The v81d x64dbg property-narration trace of the client's OWN RPC parameter deserializer
(`ClientLogs/x64dbg_TraceExecLogger_v81d_prop_narration_11.12.txt`, RPC `fn=119669` groups at lines
12339 / 13389 / 14324 / 15436) narrates every field width of the captured storage windows;
`Debugging/item_interior_model.py` proves the item-interior model below covers every set bit of all 13
captured records; `ItemStorageLawTests` re-encodes every captured window (both channels, all four
containers) through the production writer and requires BIT equality; and `StorageOccupiedNodesDiag`
walks all nine captured windows with the same law reader at surplus 0
(`src/Aoc.GameServer.Tests/StorageLawReader.cs` is that reader - the writer's mirror, and the owner of
these facts in test form). Field lists cross-checked against
`AOC-ROTP/docs/aoc-sdk/CppSDK/SDK/GameSystemsPlugin_structs.hpp` :11563 `FItemInstance`, :11623
`FItemStorageNode`, :17677 `FItemStorageData`.

```
value = [1b has-value][TargetStorage FGuid 4xu32][1b ContainerName has][i32 len]   // len 0 -> "" is READ, no chars
        [f32 MaximumWeight][i32 MaximumItems][1b bLootFountainOnDeath]
        [f32 ItemDropOnDestructionPercent][f32 MaximumItemsToDropPercent]
        [FVector MinimumImpulse 3x64][FVector MaximumImpulse 3x64][1b bRandomizeAngular]
        [u16 Storage array count]
        [Storage count x FItemStorageNode]
        [1b bClientRetrieveOnly][FVector2D Dimension 2x64][u16 OverrideMatrix count]

node  = [1b has-item]([1095b FItemInstance])[i32 Slot][FGuid TransactionIDLock 4xu32]
        [1b bCheckItemLootPermission][u16 ItemLootPermission count]                 // 178 empty / 1273 occupied
```

So **`valueBits = 837 + 178 x SlotCount + 1095 x nItems`**, with the fixed head 692 bits (the node array
starts at **value bit 692**, the count u16 at **676**) and the tail 145 bits. `MaximumItems` equals the
array count in every captured window and `Slot` equals the node index. Two width traps each cost a
pass: `FVector`/`FVector2D` ride as **doubles** (LWC) while `f32` scalars stay 32-bit, and the array
counts are **u16** even though the SDK fields are `TArray` (u32-shaped in memory).

Every captured window tiles with **zero surplus** (`Debugging/output/storage-value-index.tsv`):

| kind | container | TargetStorage | slots | items | valueBits (ch3 / ch19) | tail `Dimension` |
|---|---|---|---|---|---|---|
| 0 | `BackpackComponent` | 10341546 | 70 | 0 | 13,297 (999 / 959) | (0,0) |
| 1 | `EquipmentComponent` | 10341548 | 83 | **13** | 29,846 (1002 / 962) | (0,0) |
| 2 | `QuestStorageComponent` | 10341550 | 100 | 0 | 18,637 (1007 / 967) | (0,0) |
| 3 | `ResourceStorageComponent` | 10341556 | 24 | 0 | 5,109 (1012 / 971, 985) | **(6,4)** |

The 24-slot resource grid is the only window in the capture with a non-zero tail field: `Dimension =
(6,4)`, the grid size the client lays out. `StoragePayloadEmitter.DimXFor/DimYFor` carry it per kind.

**The item interior is NATIVE, not a property walk.** The narration sees one opaque 1,096-bit read per
occupied node (no LEAF/ELEM events inside it), so the record is pinned by model + re-encode - the same
standing as the §2.7 morph bulk (law M1):

```
+0    i64 RecordId        the DESIGN-DATA record id of the item definition (the 0x5429E4..0x5429E9
                          family - the same id space as the action bar's AbilityId and the Leveling
                          design maps). NOT a NetGUID: nothing to mint, nothing to export.
+64   u32 0x202           format tag, identical in all 13 rows (semantics OPEN; emitted verbatim)
+96   u32 0
+128  f32                 captured 0.0 / 11.0 / 12.0 / 38.0 (durability-or-charges, OPEN)
+160  u32 0
+192  FGuid               the per-instance guid
+320  FDateTime           creation stamp - identical in all 13 rows (the fixture's character creation)
+384  u64 0     +448 u64 0     +512 bit 0
+513  FGuid               the SAME instance guid again (the wire carries it twice)
+641  FDateTime           the SAME stamp again
+705..1094                all zero (the remaining FItemInstance leaves - Quality / EnchantmentLevel /
                          TemperingValue / SocketedGems / bIsStolen / Persisted* / SynchronizedTimestamp;
                          the per-field split of the zero tail is OPEN and irrelevant to emission)
```

**Emission.** `StoragePayloadEmitter.WriteValueRegion` writes this law; `ItemStorageTable` holds the
rows: the captured 13-row Equipment set (slots 1,2,5,6,15,16,17,23,26,29,33,35,38 - record ids and the
`+128` f32 transcribed from the capture, the same standing as `ActionbarSlotTable`) plus a 3-row
starting backpack (the fixture's own bag was empty, so those three are design rows placed to fill the
grid). Instance guids are NEVER captured: `ItemStorageTable.Mint` derives them from the minted
container object id + kind + slot, so a character always re-sends the same items and two characters
never collide. `TargetStorage` is the minted container id on both channels (kind 3 keeps the r40
`ResourceStorageBind` id). The r82 length trap still governs: the declared `valueBits` must be exactly
what the client's walk consumes, or `ReceivePropertiesForRPC` mismatches, that actor's field cache goes
`bIncompatible`, and every later storage RPC on it is skipped silently.

**The `ServerRequestStorageData` reply (r135, capture-timing proven 2026-12-18).** The client calls
`ServerRequestStorageData(UItemStorageComponent*)` once per session on its client-opened pawn channel
(21.4B, `PlayerCharacter` RPC - fixture ch78, `Debugging/output/client_rpc.json`; our runs already send
it bit-parity). The capture's nine storage pushes walk three waves (per-packet timestamps now ride
`storage-value-index.tsv`): ch19 kinds 0-3 at t=+3.9 s, ch3 kinds 0-3 at t=+6.6 s, then a NINTH push -
**only the pawn ResourceStorage window again** (ch19 chSeq 985 at t=+7.3 s, pkt 773), byte-exact equal
to the 971 push (r101 dup proof, `src/Aoc.GameServer.Tests/Oracle/PawnPostInitDeltaProbe.cs`). The genuine client log supplies the
why: the first-wave pushes race its not-yet-created storage components ("TargetStorage does not exist
on client yet! Replication race condition!!!" once per attempt) and the request is the recovery - the
server's entire answer is the verbatim re-push of the resource window. Production reply
(r135b, C→S head law CORRECTED 2026-12-18): `GameServer.HandleGameData` decodes the **bounded
`SerializeInt` function handle** at content bit 0 of EVERY reliable C→S bunch — the v45
function-index space (`Debugging/output/v45_field_space_map.txt`, `h=… FN <name>`), NOT an FName.
The r135 code tried `FName::Serialize` per the `UActorChannel::ReceivedRPC` law
(§`docs/ida/TRACE - ch3 Command Dispatch` 8), but that trace is the client's **inbound** (S→C)
dispatch; against the client's own outbound bunches the FName read yields garbage and the leg
never fired (2026-12-18 live run: zero `rpc=` lines, no `STORAGE-REPLY`). The handle law is
calibrated offline by joining the client's `Sent RPC`/`SendRawBunch` log lines to
`Debugging/output/live_rpc_hunt_20261218_165820.log` by channel + exact bunch bit count (counts
agree 1:1):

| bunch (server parse) | client-log RPC | head bits | raw 12-bit head | v45 correspondence |
|---|---|---|---|---|
| ch19 / 171 b | `ServerRequestStorageData` 21.4B | `CE 08` | **2254** | low 7 bits carry the v45 **h177** slot (annotation; the trigger is the banked head — identity proven by it being the session's FIRST reliable bunch on the client-opened pawn channel at bit-exact 21.4B, once per session) |
| ch19 / 437 b | `ServerTriggerAbility` 54.6B | `18 00` | **24** | banked name-pair (v45 h28 does not print directly); ability guid rides at content bit 96 = byte 12, ClientInstanceId at byte 20 — the r112/r113 offsets |
| ch19 / 25 b  | `ServerClientIsReadyToPhaseIn` 3.1B | `F4 68` | **2292** | banked name-pair |
| ch3 / 173 b  | `ServerAcknowledgePossession` 21.6B | `DE 08` | **2270** | banked name-pair |
| ch3 / 28 b   | `ServerRequestClientLoad` 3.5B | `24 D9` | **2340** | banked name-pair |

(Only h177 lands on a v45 slot; the other heads are the class-chain copies' own indices — v45's
73/77/791 entries come from a single actor's table.) The raw 12-bit heads are **session-stable**
(identical in the 2026-09-28, 2026-12-18 and 2026-12-19 hunts), so production keys the trigger on the
raw head with the banked name annotation, and the law is now **VERIFIED LIVE**: the 2026-12-19 boot
printed `<< C→S bunch ch=19 seq=660 open=False bits=171 hex=CE08… rpc=ServerRequestStorageData(h177)`
against the client's own `Sent RPC … ServerRequestStorageData [21.4 bytes] → Channel[19]`, with the
ability/phase-in/possession heads naming themselves on the same run. Three traps: the client numbers
its actor channels dynamically (the pawn's RPCs rode ch19 on 2026-12-18/19, ch78 in the fixture —
match by head, never by channel); the request **arrives MID SPAWN ROUTE** (live x2: after the ch19
open bunches, before `MarkWorldBootstrapComplete`), so a gate on `WorldBootstrapComplete` swallows
it; and the client's ch19 reliable seqs sit at 849+ while our reply continues OUR ch19 space (the
capture's reply rode chSeq 985 in a matched space — RESOLVED r135b2-live: reliable seq spaces are
per-channel-per-direction, the asymmetry is by construction and the client accepted ours).
Production trigger (r135b2
LATCH-AND-FLUSH): on the
banked `ServerRequestStorageData` head (`Ch3FNameDecoder.ReadCsRpcHandle`, raw 2254 → v45 h177)
`GameServer.HandleGameData` LATCHES it (`ClientSession.StorageRequestSeen`, printing
`<< STORAGE-REQ latched …`) and `GameServer.TrySendStorageReply(session, via)` sends the answer —
one plain reliable ch19 bunch with `StoragePayloadEmitter.BuildCh19ResourceWindow` content
(`PawnPostInitDeltaEmitter.BuildStorageReplyBunch`, `ReliableDelivery` + `NextReliableChSeq(19)` —
the r111h-proven mid-session mechanism), exactly once per session. `TrySendStorageReply` is called
from BOTH the decode path and `NativeConnectSequencer.MarkWorldBootstrapComplete`, so the request is
answered the moment the route finishes; route end is also the SEQUENCE-CLEAN seam, because the
pre-built ch19 appearance tail + post-init track own the session's ch19 reliable space (a mid-route
send would collide with them) — the reply merely CONTINUES the space (the live base is session-
variable: 94 on the 12-18 seed, 633 after the 605..632 tail/post-init on the 12-19 seed; the capture's
rode 985 right after its 971 push). The
bootstrap sparse-omit of pd985 (r101)
is UNCHANGED — the reply is reactive, at the request, not a fourth spliced duplicate. Pins:
`StorageReplyBunchTests` (law walk, plain-reliable header, the generated value region vs BOTH
captured bins, the banked 171-bit bunch head decoding to h177, and
`StorageReplyFlush_MidRouteRequestWaitsForBootstrapCompleteAndFiresOnce`).
**LIVE VERIFIED 2026-12-19b**: mid-route latch line fired, exactly one reply sent at the route-end
seam, client log clean around it (zero `Queuing bunch`/`Mismatch read`/`bIncompatible`, zero
`TargetStorage does not exist` — the re-push resolved — one request, no resend needed for the reply
bunch, and the counter continued unbroken behind it).

### 2.10 The wire-ordinal announcement law (v81b CNTB) and the ch6 GameState ordinal map (r136, 2026-12-19 - capture-SIP validated)

**The law** (settled from `Debugging/x64_bp_setup_v81b_walk_ordinals.dd64` +
`Debugging/p5_ch6_head_verify2.py` + the inline CNTB interleaving of the region-955 table; tools
`Debugging/v81b_ord_stream_ch6.py` / `Debugging/v81b_ord_map_ch6.py` → `Debugging/output/ch6_ord_map.tsv`):
inside a walk chain, a visit's wire ordinal is **announced** by the `CNTB` line that precedes the
`LEAF` - `c` = the ordinal of the NEXT visit, `c=0` terminates the current walk space - and each
walk space's FIRST ordinal is its `WALK` line's `exp` ("expected wire count", walkCtx+0x90).
Ordinals are per-space: the root layout (ch6 GameState root max=279) numbers the change list; each
nested/array segment re-runs its own layout range from its own exp (the CombatSettings FFMap
segments restart at 1, then continue 10, 19, ...). The `CNTB idx` column is the walker's r13 layout
seed, NOT the ordinal (the r99b "idx+1" phrasing coincided at the head; do not key on it).
The generated `Debugging/output/v81b_*walk_table*.md` CNT columns are lookahead artifacts (they show the next
CNT event *anywhere* after the leaf, across spaces) - regenerate attribution only from the raw
event order. **Validation**: replaying the announced stream against the CAPTURE
(`Debugging/output/p5_ch6_archive.bin`, chain bit 3887) the SIP at each traced value-start reads exactly the
announced ordinal - 124/127, the three exceptions (`155/156/179`) all being segment-open/container
boundaries where the announced slot is absorbed by a nested count read; head = `[flag 0][SIP 1]` OK.

**The ch6 top-level map** (ordinals; names per the v79/v81b traces + `GameStateRootBlockEmitter`
comments where the LEAF cmd-entry FName repeats - cmd 24 covers the f32/struct neighbors):

| ord | property | wire form | notes |
|---|---|---|---|
| 1 | AuthServerIDReplicated | u32 | emitter const ✓ |
| 8 | RemoteRole | 3b=1 | ✓ |
| 16 | Role | 3b=4 | ✓ (AOC ERole, not stock 3) |
| 19 | GameMode (ObjectPtr) | 4xu32 triple | CDO id, exported by the trio ✓ |
| 21 | bReplicatedHasBegunPlay | 1b=1 | ✓ |
| 23 | ReplicatedWorldTimeSecondsDouble | f64 | ✓ |
| 28 | GameTimeScalar | f32 | ✓ |
| 30 | GameTimeNightAccelerationScalar | f32 | ✓ (LEAF FName repeats cmd 24) |
| 33 | CombatSettings | struct 721b [368..1089) | then FFMap SEGMENT walks 38.. idx 38-46/104-113/119-128 (per-session world state - omitted, r78 law) |
| ... | siege/node/citizen containers | segments | announced ords 38..156 ride segment spaces |
| 179 | ServiceConnectionFlags | u16 tail | the capture's last visit before the terminal |
| 0 | TERMINAL | 8-bit SIP 0 @7316..7324 | closes the change list |

**The quest-cache finding (re-scopes the plan):** `ReplicatedGlobalQuestCache` is NOT part of the
ordinal stream. After the terminal SIP, the same block carries one container region (first envelope
read at chain 7324 = `SIP 4156`, 16-bit) whose interior walk the trace logs as 448 flat
`cmd=32` leaves with a REBASED position space (170..23,521, no CNT/WALK lines). The interior is
EXACTLY **32 records x 14 leaves**, all 32 flag-identical with signature
`[5,5,5,5,5,5,5,5,2,2,5,2,2,4]` (per record: 9x fl5 @ 40-bit stride, 4x fl2 mostly @ 72, 1x fl4;
record sizes 712..739 bits, modes 736/739 - near-fixed-width like the item interior). The r99b
sparse-omit of ord 33+ therefore never touches it, and generativizing it is a TYPED-INTERIOR dig
(SDK `FGlobalQuestDataArray` at 0x1D40 + the capture bytes - the `FItemInstance`/morph-m1
precedent), not 448 ordinal emissions. r137 = that structural decode.

**The plan's ten BCI anchors, resolved** (`PLAN - Offline Post-Spawn Evidence Sweep.md` S2 gate):
8 `CharacterName`, 9 `CreatureOwnerName`, 10 `Race`, 11 `Gender` are the ch3 spawn-route BCI carrier
(r107 live-pinned, `PawnV3BlockGenerator`); 61 `CurrentBreathingTime` is the region-955 announced c
(+ `Ch19WrapperEmitter` live); 19 `bIsPhasedOut`, 20 `bClientIsReadyToPhaseIn`, 22
`bHasBeenPossessed`, 25 `bShouldSendOrgsAtWarWithToast`, 58 `WorldAttunements` are the apply
archive's announced c-chain (v81b_walk_table.md `#2 BaseCharacterInfo` - the announced model also
reproduces the Guid 3-6 / Name 8 run in region 955). NOTE: 22/25 prove the wire ordinals follow the
cooked FRepLayout order, NOT the SDK declaration order - ordinal maps must come from the trace/law,
never derived from the property dump. `Level`/`DynamicLevelAmount` (13/14) stay unconfirmed
(uncaptured visits - the arbitration boot remains the check).

### 2.11 The quest-cache container - interior ELEMENT law + SHIFTED-SCALAR law (r137, 2026-12-19; capture-validated; emission CLOSED-OFF)

The 448 `ReplicatedGlobalQuestCache` interior leaves (§2.10) are one SILENT custom container read inside the same ch6
ActorRoot block, after the change-list terminal (`c=0 idx=278` at chain bit 7324; no HDR/WTYPE lines fire). November
capture geometry (`Debugging/output/p5_ch6_archive.bin`, chain bit 3887): 92.5Kb of untraced sparse bulk, then a
162-bit header at chain bit 99,867 (`AE 8A 04 00... 20 00 00 00 01 ...`, u32 at byte 12 = 32), then exactly 32
elements ending flush at the chain end. Tools: `Debugging/r137_master.py` (authoritative anatomy),
`Debugging/r137_shift.py` (scalar law), `Debugging/r137_j9w.py` (marker windows).

**ELEMENT LAW (validated 448/448 leaves)**: each element is its own tagged walk space with ordinals 1..14 + terminal
0; the 8-bit tag `[0x80 flag|ordinal]` sits exactly 8 bits before each value (interior-relative pos = trace `pA`,
absolute = 99,867 + pos). Per element: 8x u32 guid words at 40-bit stride (Parent then Instance; parent-chain pairs
confirmed, odd elements reference the preceding even element's InstanceGuid), RecordId 64b, GeneralQuestMarker
VARIABLE 47..74b, ActiveParticipantsCount u32 (all zero), ActivationStartTime 64b, QuestLocationId 64b,
MapMarkerSize 32b; then a 49-bit per-element trailer `[00|80][key u16][00][80 02]` with pair-shared monotonic keys
(1,1,2,2,3,3,0x6005..0x659D, last element zero). Element boundary constant: 81 bits from MapMarkerSize value-start.
The tag 0x80 flag bit varies per leaf except marker (always) and MapMarkerSize (never) - semantics open.

**SHIFTED-SCALAR LAW**: every interior scalar's wire bits are `true_bits >> 1` (re-read as wire << 1). Evidence:
RecordId << 1 = 32/32 EVEN ids in the `DefaultAoCRecordConstants.json` snowflake family (0x5429E8xx);
QuestLocationId << 1 likewise family, parent/child-shared; ActivationStartTime << 1 decodes as monotonic f64 seconds
9.1M..15.0M (parent/child pairs ~0.1s apart); MapMarkerSize << 1 = exactly 20000.0f (wire constant 0x234E2000). The
SDK field mapping (`FGlobalNarrativeInstance`, struct order per the v81d AddPropertyCmd narration) is therefore
PROVEN, not guessed. Top-level tagged-walker scalars are raw IEEE LE (§2.10 validation) - the shift is interior-only.

**CLOSED-OFF status (evidence-based, 2026-12-19)**: three interior details resisted every available route - (a) the
GeneralQuestMarker micro-grammar (~1000 offline variants rejected: IEEE raw/shifted, bit-packed grids, SI chains,
quantized-int trailing-zero-trim; the first byte is a width code, `byte0 = (w+184)/3`), (b) the nature of the 92.5Kb
pre-container bulk, and (c) the root-space route by which the container content is reached after the change list
closes. The V82 probe (`Debugging/x64_bp_setup_v82_leafcall.dd64`, run 2026-12-19) showed the CURRENT genuine server
does NOT send the quest cache at all - the ch6 join block is 774 bits and quest/narrative content now rides a
`ReplicatedRecordsToLoad` fast array (174 leaves, Dolt DesignData ids). The client build is unchanged Nov->Dec (all
v81b tracepoint RVAs fired identically), so these laws are frozen to the November capture, and faithful container
EMISSION is blocked on (b)+(c) anyway - there is no legitimate fill for the gap, and no current server to compare
against. Our emulator's container omission (r99b sparse ch6) matches the live server's current shape and the client
is healthy; generative quest-cache emission is therefore parked, not a feature gap. If ever resumed, the elements
are self-describing tagged walks (ordinal skipping is legal per the §2.10 head chain), so a minimal re-emit could
skip the marker tag entirely - but the route question must be answered first (one x64dbg probe boot WITH an
account holding quest-cache data, or a capture-era replay).

## 3. V3 → Post-V3 Transition

### 3.1 PC ActorOpen verified topology

**Genuine-capture ground truth (re-swept 2026-08-24 evening, `GenuinePostTransformProbe`
+ all-opens tail sweep; supersedes the 2026-08-18 "8 blocks + explicit terminator +
~1098 trailing bits" reading of pkt#22):** reassembling the ChSeq=954 chain
(contentBits=1314) and walking from the SNA gives — transform ends @bit **468**
(SNA-relative), then the **PC-specific 40-zero-bit tail** (§1.2), first block @**508**:
a `[1][1]` ActorRootRepLayout carrying SIP(519)+519-bit payload (the channel actor's
root RepLayout initial state, ends @1045), then ONE `[0][0]` DynamicSubObject
(instance = PC ObjectId+2, class = export10 GUID, raw-128 scan hit @1177), ending at
EXACTLY 1314 with zero slack. **The genuine stream has NO terminal marker and is NOT
root-last** — the earlier "explicit zero-payload terminator" was a walker-anchor
artifact (the +40 bias). The old "SNA ends ~1228 / root props ride a `[1][1]` block in
OPEN no-SIP grammar (`NetDormancy(13)=114`, `bAlwaysRelevant(12)=True`,
93-bit `SpawnLocation`)" decode predates this recalibration; those handle-map facts
remain the best available model for the root payload CONTENT, but the frame they were
derived in carried the +40 bias — treat as provisional until re-derived in the
508-anchored frame.

> **The 608 B / 4126 / 2-block `captured_pc_spawn_reassembled.bin` fixture is a
> PHANTOM** - a reassembly never present in the raw capture. An all-ch3-actor-open
> survey found only pkt#22 (444 B / content region) in `replay_data.bin`;
> the 608 B fixture was a hand-stitched reassembly. The PC spawn emitter was
> originally cloned from the pawn emitter (its `V3StartBit=4126` is the pawn's
> start) and replayed a 492-bit baked `PcPostV3` substream that used the *update*
> grammar - wrong for an actor-OPEN.

**Synthetic emitter (re-synced 2026-08-24 evening to the shipped `PcV3BlockGenerator`):**
fully first-principles — **no captured bytes are read or replayed**. It emits:

* a clean SNA (3 GUIDs + MAIN location + rot/scale/vel has-bits = 0; **no residual**),
* the **PC-specific 40-zero-bit post-transform tail** (`PostTransformTailBits`, §1.2),
* four `[0][0]` DynamicSubObject component blocks (ActionResponse/Leveling/
  IntrepidSocial/CombatProfile), each: raw 128-bit instance GUID + `bStablyNamed=0`
  + `bDeleted=0` + raw 128-bit class GUID + `bOuterIsActor=1` + `SIP(0)` empty
  payload — instance/class GUIDs minted from the PC ObjectId and pre-assigned via
  `AssignPlayerGuids`,
* EOF — **no terminator block**. The genuine never emits one and the client's block
  loop exits on reader exhaustion; the former `[0][1] + bit(0) + SIP(0)` terminator
  is retired (2026-08-24 evening).

KNOWN P3 divergence (accepted): the genuine puts the channel-actor's own `[1][1]`
root block FIRST with a real 519-bit RepLayout payload followed by archetype-typed
sub-objects; we emit our four SDK components with no root payload (client applies CDO
defaults). Restructuring to root-first requires deriving that payload first-principles
(P4 follow-up).

`SpawnLocation` (93-bit quantized FVector) and all NetGUID/struct root props
(PlayerState/Pawn/CaravanLaunchNode handles 14/15/20, ...) are **intentionally
omitted**: UE5's `ReceiveProperties_r` reads properties until the block payload is
exhausted, so a partial root stream is valid and the client leaves those fields at
their defaults. Full sub-object / RPC fidelity is deferred (the project deliberately
avoids splicing captured data into the running emitter). The oracle is
`PcV3BlockGeneratorTests.GeneratePc_*` (block-structure assertion + a no-SIP
round-trip that decodes `NetDormancy=114` and `bAlwaysRelevant=True`), not the
retired circular `BitDiff` gate.
* Dual-offset arithmetic (Phase A, 2026-08-12): client-exact V3 start = **4140** =
  4013 + 127 (after the 127-bit `SpawnTailResidualBits`); the fixture-walker anchor
  **4126** = 4140 − 14 carries the 113-bit `FixtureResidualBits` (a reassembly artifact
  of the reassembled capture). Code constant:
  `SpawnHeaderReader.ContentBlockStart = 4140`. *(Retained for the PAWN path only —
  the synthetic PC emitter no longer uses the residual or the 4126 anchor; see above.)*

**Retired 608 B / 4126 approach (2026-08-16 M5 Prereq A — ContentBlockFail):**
its real fix was recognizing the channel-actor `[0][1]` block as the final V3 block
(`V3PostV3Validator.Validate` `break`s on `ActorRoot*`); the *BitDiff gate*
(`PcSpawnFullBunchTests`, 608 B = 608 B) was circular — the fixture was byte-identical
to what the emitter was tuned to match, so `Passed=true` proved nothing about the
live client. That gate and the `AOC_SPAWN_V3_VERBATIM` / `AOC_SPAWN_REPLAY` paths are
removed (2026-08-18).

### 3.2 Transition rule (re-synced 2026-08-25, IDA `sub_3F2A2A0`/`sub_44E4A40`/`sub_3F2DC60`; full reader-map memo in session memory replayout-reader-map-2026-08-25)

* **2026-09-19 decompile of `sub_3F2A2A0` (owning doc `ida/TRACE - Delta Bunch
  Grammar.md`):** the hasInit gate is `bunch+232 bit0`, checked ONLY in the
  actor-missing branch (a1+136 == NULL): non-initial + no actor → log
  ObjectId/ServerId/Randomizer + RETURN (content never read); initial + no actor →
  the spawn path. Both paths converge on the pause sync (`bunch+232 bit2` vs the
  current pause) + the **content loop** — unconditional after the AtEnd check
  (bunch vtable slot 56): carve sub-reader from `bunch+176` (sub_161FEC0) →
  `sub_3F2DA40` reads ONE content block → `bunch+41 bit2` error flag → `v106[20]`
  (+160) gate → resolve-or-create (sub_3F226C0 / sub_3F1F550) → `sub_3F2F820`.
  **Delta bunches ARE content-block streams** (the raw-property-stream hypothesis
  is refuted: the fh-grammar property decode of the merged update groups fits
  15/521, 0/N per channel). The client's SNA prelude read fires for EVERY group
  whose content starts with one — including re-delivered content on re-established
  channels (ch117 seq955: SNA entry/postVel with Total=5188 = the merged content)
  — so the GT SNA gate attempts the prelude for EVERY merged group. **The trial
  VALIDATES (widened guard, 2026-09-20):** acceptance requires the archetype ∈
  the capture's surveyed set (`SpawnHeaderReader.KnownArchetypeObjectIds`, 63
  nonzero values from `Debugging/output/actor_archetype_survey.tsv`) OR the
  level ∈ the surveyed level set (`KnownLevelObjectIds`), plus all three GUIDs
  valid (ObjectId != 0); trials clear the reader's Overflowed flag when walking
  raw (the trial's fixed 384-bit GUID reads overflow on short content — a stale
  flag made the block walk record zero blocks). fh oracle back to 904/904 (100%).
* `ProcessBunch` (`sub_3F2A2A0`) loops: header → `SIP(len)` carve → dispatch
  (`sub_3F2F820`) on the **carved sub-reader** with the header's first bit as
  `hasInit`. `hasInit=1` runs PreInit; then — unconditionally — the property loop
  (`sub_3F2DC60`) over what remains of that sub-reader.
* **Boundary rule class-agnostic (2026-09-20, Phase 5 item 2):** the full
  `sub_3F2F820` decompile has NO class/archetype gate — the range-table lookup
  (`sub_1637400`) keys on the connection + channel (aborts for any class when it
  fails); the a4 branch (PreInit) and the resolved-entry bit0 tag (cmd-reader
  `sub_44E4620` vs RPC `sub_3F33E80`) are the only data-dependent switches; the
  property loop's only clean exit is `sub_3F2DC60` returning 0 (reader exhaustion —
  no explicit terminator). ReceiveProperties_r (`sub_44E55B0`) is reached via
  PreInit `sub_44E4A40` → `sub_44E5420`; `sub_3F2F820`'s only caller is ProcessBunch
  (xrefs 2026-09-20; the ActorRootReader header's "sub_44E55B0 → sub_3F2F820"
  direction was wrong). Per-class fh evidence: PC 98/98, Pawn 89/89, PlayerState 2/2,
  NPC-other 708/708, no-arch 7/7 — all agree + exhaustion-closed. Owner:
  `ida/TRACE - Delta Bunch Grammar.md` §8.
* Property loop is TWO-MODE via `*(connState+240)&1` (custom flag, empirically SET
  against real servers per the prior project's PM95 live probes):
  * Mode A (custom): `SI(handle, max(2,TableCount))` fixed-width; entry lookup
    `TableEntries+40*h` (+20 parentId nonzero required); **handle ≥ TableCount is an
    ERROR (FlagSetter), NOT a terminator** — Mode-A streams terminate only on READER
    EXHAUSTION of their carved region; unmappable parents yield record=null ⇒ the
    property value is consumed and silently dropped.
  * Mode B (legacy UE): chunked `First+Num` bounds; out-of-chunk handle ⇒ error;
    unmapped handles skipped.
* Channel-actor inline consumption (`hasInit=1`, custom mode) = PreInit
  (`sub_44E5420`): **discard 1 bit**, resolve the per-class command TABLE
  (`sub_426EF80`), walk `sub_44E55B0`: `{SIP cmdPlus1; 0 ⇒ clean END; idx bounds vs
  TableCount@+32; entry@TableEntries+40*idx, +20 parentId nonzero; SIP nBits; copy
  nBits bits}` then leaf/element logic (secondary table 32-byte stride, `sub_44E6B90`
  standard RepLayout applier over the copied buffer).
* The earlier "channel-actor properties are INLINE parent-reader bits" reading below is
  thus refined: they ride the carved SUB-READER, bounded by the block's SIP length.
* **Genuine-payload decode status (2026-08-25):** the ChSeq=954 PC root payload parses
  its head as the custom tree `[discard=0][cmd idx0, nBits=0][terminator]` (END @ bit
  25); the remaining ~494 bits fit NO uniform-width Mode-A/B property sweep (W=5..10,
  both ground truths incl. `PossessionBunch._capturedTailBytes` with raw128 GUID
  anchors at bits 126/576). Leading hypothesis: those bits are never bit-consumed by
  the client (legal under the length prefix). Emission of the root payload therefore
  stays BLOCKED pending the AoCPlayerControllerBP_C field-TABLE derivation
  (`sub_1769070` name + `sub_426EF80` registration chain → index→property + Count);
  do not guess handles again (live re-tests #9/#10 failed exactly there).
* ~~The emitter terminator `[0][1] + bit(0) + SIP(0)` is exactly PreInit's success
  form~~ — **retired (2026-08-24 evening)**: no terminator is emitted anymore (the
  genuine never emits one); PreInit's success form describes what the CLIENT reads
  on a real channel-actor block, not something we synthesize as a standalone block.

### 3.2b The A1 (channel-actor root) payload read chain - IDA-pinned (2026-10-03)

The channel-actor root block's payload is NOT a plain property stream. Reader chain (all
`AOCClient-Win64-Shipping.exe` RVAs): dispatch `sub_3F2F820` -> PreInit `sub_44E4A40` (on the
hasInit gate) -> the field loop (two unrolled `sub_3F2DC60` call sites: `0x3F2FB8C` first,
`0x3F30152` loop-back). Full record: `docs/STATUS.md` 2026-10-03 (late).

- **PreInit (stock, mode flag clear) = `[1 magic bit][slot-51 firstDataNodeIdx][raw 32-bit
  0xABADF00D if magic][sub_44E6570 cmd-tree walk]`**; the walk's per-data-node wire form =
  `[u16][sub_44E0900][slot-51 nextIdx]` (leaves route via `sub_44E6B90`); success = walker-OK
  AND the FINAL nextIdx == 0 (`ReceiveProperties: Invalid property terminator index`). The
  pre-walk slot-51 value = the FIRST data-node index (1-based), not a count that must be zero.
  The genuine pawn A1 prelude = `[0][SIP(1)]` (one data node) on all 31 reassembled channels.
- **Field loop (`sub_3F2DC60`, Mode B)**: per entry = `[bounded SI(handle, Max=headRange.start+1+count)]
  [slot-51 NumPayloadBits][payload]`; exits clean at Pos==End; a handle landing in no range =
  null property + skip (SOFT - `GetFromIndex failed`, verbose-only). `Error reading RepIndex`
  = the slot-50 read overran (archive error bit) - the run-13 failure on both the PC and pawn
  A1s. Field-read failure is soft (the dispatcher returns 1; the block walker continues).
- **Mode dispatch** = flag `*(*(conn+72)+240)&1`: Mode A = NetFieldExportGroup path (`a4` =
  `sub_3F24AD0` result; handle bounded by the group count; checksum -> FProperty hash), Mode B
  = the RepIndex path (`a3` = the per-class cache via `sub_1637400`). The genuine capture runs
  Mode B (the fh-verified delta decode).
- **Emitter consequence**: the minimal well-formed A1 payload = **`[0][SIP(0)]` (9 bits)** -
  an empty changelist (PreInit walks nothing, succeeds; the field loop exits clean at Pos==End).
  SUPERSEDES the pawn's `SIP(14)+H4 bTearOff` form (its `[0][SIP(1)]` head makes the client read
  a data node from the trailing bits) and the PC's verbatim 15-bit constant (an Option-2
  violation walked on the phantom ch3 reassembly). Emission gates on the v28 instrument run
  (`docs/RUNBOOK-trace-capture.md` - v28: the reader-scope discriminator + the per-class Max).

### 3.3 Pawn ActorOpen verified topology (2026-08-15, BitDiff-certified)

The pawn ActorOpen (reassembled, export-stripped frame — bit 0 = SNA actor GUID;
fixtures `Debugging/output/captured_pawn_spawn_reassembled_chNN.bin`) is **4950 bits of
SNA + V3 content blocks with NO post-V3 property substream**. Proven by
`PawnSpawnTopologyTests` (GUID-anchor pattern search + cross-channel constancy) and
byte-certified by `PawnSpawnBitDiffTests` (`BitDiff.Passed == true`, FirstDiffBit −1,
on ch78/94/111 — three different players reproduced from one parameterized template):

| Region | Bits | Content |
|---|---|---|
| SNA actor GUID | 0..128 | per-player `{obj, srv, rnd}` (srv/rnd session constants) |
| SNA archetype | 128..256 | `0x6D5B8B6E7A3DDD97 {0,0}` (class constant) |
| SNA level | 256..384 | `0xE42F6AFE6AC5E219 {0,0}` (class constant) |
| transform | 384..680 | loc MAIN 24-bit ÷10 + rot (ch78: yaw-only 16b) + scale 3×double(1.5) + vel has=0 |
| residual | 680..807 | ~~127-bit SNA-caller field (per-player, undecoded — same status as PC)~~ — **OVERTURNED (Phase 5 item 6, 2026-09-22): NOT a separate field** — under the current transform grammar (T=680, the full 296-bit loc+rot+scale transform) these bytes are the V3 region's first A1 block (header + payload prefix); the walk from T=680 consumes the region exactly as 7 V3 blocks (A1 + 5×S + D), the walk from 680+127 lands on garbage (ConstantSemanticsDiag/Tests) |
| S0 | 807..881 | `[1][0]` + per-player 64-bit content hash + 8-bit const tail |
| B1–B9 | 881..4950 | nine `[hdr 2][GUID 128][tail]` blocks; GUID ObjectIds = **pawn+{2,0,2,6,8,10,12,14,16}** (stride-2 block allocation); B5/B7/B9 tails = `[bStablyNamed=1][SIP(payloadBits)][payload]` with payloads 153/18/**1563** bits — B9 closes the stream at exactly 4950 |

* The real server allocates the pawn's sub-object GUIDs as a stride-2 block off the pawn
  ObjectId — the same shape as the emulator's `PlayerNetGuidBlock`. GUID→slot mapping by
  offset role: +0=pawn (self-ref, SNA + B2), +2=unknown role (B1+B3, mapped to
  PlayerState), +6..+16 = components in stride order.
* Session `ServerId=0x3D` and `Randomizer=0x394B2249` are constant across all sub-object
  GUIDs of a capture — that is what makes value-based GUID remap
  (`PawnGuidRemap`, 128-bit full-value match) position-safe.
* Class-constant regions (archetype/level, loc prefix, scale+vel, block tails/payloads)
  are bit-identical across ch78/94/111; per-player slots are: actor GUID, loc raw
  components, rot 20b, S0 hash64, B4 param 168b, B6 param 150b (B4/B6 params share a
  per-player 32-bit hash prefix — pending semantic decode). ~~residual 127b~~ — the
  residual is OVERTURNED as a structure element (Phase 5 item 6, 2026-09-22): not a
  per-player field, it is the V3's first A1 block (see the residual row above).
* Emitter: `PawnSpawnTemplate` (constants + writers) + `PawnV3BlockGenerator.Build`
  (`includeExports: false` → the export-stripped frame directly comparable to fixtures).
* **Full-bunch parity (2026-08-16):** the export section (2793 b, six component entries —
  see `wire/NetGUID_Exports_Wire_Format.md` pawn table) is now emitted from derived
  entries and the **full-bunch gate passes** (`PawnSpawnFullBunchTests`): 7743 b end-to-end,
  `Passed=true` on ch78/94/111.
* **Second spawn family — Variant646 (2026-08-16):** ch90/100/101/104/108/110 (content
  5167 b, session srv=0x3C rnd=0x6EE87EE4 — the PC ch3 session). Same 10-GUID topology;
  anchors at [0, 892, 1039, 1175, 1381, 2057, 2357, 2953, 3110, 3459]. Deltas vs
  Standard619: residual 136 b (vs 127), B3 tail carries an 18 b per-player region,
  B6 post 289 b (vs 82); B5/B6-pre/B9 payloads are family-level constants (B7/B8 and
  B1/B2/B4-pre/S0-tail constants are byte-identical ACROSS families). Gates green in both
  frames on ch90+ch100 (`PawnVariant646Tests`) — the template generalizes across sessions.
  Residual length is family-scoped, not the PC-derived constant 127.
  **VERDICT (Phase 5 item 6, 2026-09-22 — ConstantSemanticsDiag/Tests):** the family's
  region deltas (residual 136b, B3 +18b, B6 post 289b) are artifacts of the 2026-08-16
  walk, not real per-family regions. The true post-SNA structure is the same for BOTH
  families: the walk from the transform end (T=680) consumes the region exactly as 7 V3
  blocks (A1 root + 5 stably-named + 1 dynamic) — ch78: A1 672b + S 529/153/241/18/202b +
  D 1563b; ch90: A1 681b + S 529/153/449/18/202b + D 1563b (endPos = contentBits on
  both; walks from T+127/T+136 land on garbage). The real family differences are the A1
  payload (672 vs 681 bits) and block[3]'s payload (241 vs 449 bits). The in-code
  `PawnSpawnTemplate.Family.Variant646` record is dead code (zero callers) and is KEPT
  as the in-code record of this topology, with the verdict in its doc comment.

## 4. Post-V3 Root Property Substream

### 4.1 LEGACY format
`ReadPropertyChangeHeader sub_3F2DC60` (re-synced 2026-09-14 against the full disassembly;
BP slots machine-code verified — `48 8D 55 77` / `44 8B 45 77` / `48 8D 55 BF`):
* `SerializeInt(handle, MAX)` → `vtable+400` (slot 50 = `sub_14F5520`, **variable-width**:
  LSB-first bits, break when `mask*2 + value >= MAX`). Handle-value slot = `[rbp+0x77]`
  (out-param of the slot-50 call; `[r15]` is the caller's FProperty* out-slot — the v4 H=0
  defect was the BP reading that slot instead).
* `NumPayloadBits` → `vtable+408` (slot 51 = `sub_14F5750`, the §2.4 chunked reader, NO Max;
  value slot = `[rbp-0x41]`). The old `SIP(NumPayloadBits)` label implied a plain SIP — the
  wire format is in fact identical to the GT's `ReadSip` (both stop on the flag-0 chunk), so
  the practical change is the client's 5-chunk cap and the slot identity, not the bytes.
* Value bits carved into a sub-reader (`sub_14F5CB0` SetData @0x3F2E2DF).
* Loop terminates when `handle >= MAX` – no sentinel; the variable-width read itself breaks
  at `mask*2 + value >= MAX`, so a value that reaches MAX is the natural end state.

### 4.2 MAX context — two modes, dispatched on flag `*(*(a1+72)+240) & 1`
* **Mode A (named, `a4 != null`, flag set):** `MAX = max(2, [a4+0x20])`; after the handle
  read the property is resolved BY NAME through the hash table (`sub_150CFA0` name →
  `FString`, table at `[rbx+0x88..0xC8]`), `FProperty*` from the `[r14+0x18]` array at
  `24 * handle`.
* **Mode B (legacy range list, `a4 == null` — the path the live client takes, and the only
  one the x64dbg FH BPs at 0x3F2E0A6/0x3F2E2D4 instrument):** `MAX = S + 1 + C` computed
  **per call** from the range-list head `rbx`: start `S = [rbx]`, next node `[rbx+8]`,
  count `C = [rbx+0x28]`; out-of-range (`handle > S+C`) → "RepIndex too high" fail;
  `FProperty* = [rbx+0x20] + 24 * (handle − S)` stored to `[r15]`. Multi-node lists walk
  `[rbx+8]` (handles in `[S, S+C)` fall through to the next node).
* Both modes converge at the slot-51 NumPayloadBits. **Consequence:** `MAX` is not a
  static per-class constant on the wire — it is per-channel runtime state. GT production
  decode assumes `max(2, RootProperties.Count + 1)` (schema-derived, single range node) and
  the emitter `PostV3PropertyStream.Write` uses `RootProperties.Count`; both are width-correct
  only while the client's `S+1+C` equals those bounds (and for non-power-of-2 bounds the
  fixed-width vs bounded width can diverge on individual handles — the P2.3 oracle's bounded
  mirror is the client-faithful form; Phase-3 capture logs S/C to pin the exact MAX per event).

### 4.3 Integer Encoding – Post-V3
* Same §2.4 chunked reader for NumPayloadBits (slot 51); the handle uses the bit-wise
  variable-width bounded read (slot 50) — not the byte-chunked form

### 4.4 Client per-fragment re-parse + reassembly reset (2026-09-19, raw-trace + client-re-parse verified)
* **The client re-parses the accumulated partial buffer on EVERY fragment arrival**, not only
  at group completion: each re-parse restarts the reader at bit 0 (`=== ApplyContentBlock ===
  ... pos=0` markers in the x64dbg trace, 12,597 in the full-corpus log) and the FH BPs fire
  again identically for unchanged leading blocks (e.g. pos=286/total=487 hit 5x consecutively
  with the same prop pointer). Oracles comparing client FH events must model this — collapse
  consecutive identical events or segment runs at the markers; a tail-anchor chain reads each
  restart as a break otherwise.
* **A second partial-INITIAL resets the reassembly buffer** (client model: a new partial bunch
  replaces the buffered reassembly at channel+128). ch126 ord26 evidence: the client's final
  buffer = the second group's content ONLY (7838 bits = 7616+222, 7 applied blocks, RCP spans
  sum to exactly 7838) — the first group's 7616-bit content was re-parsed at the last
  fragment's arrival (identical to the plain per-bunch walk) and then discarded. The GT
  reassembly must reset the open group on a second PartialInit (`GtContentPath.WalkReplay`),
  else it double-counts the first group's content (15454 = 7838+7616) and its merged walk
  parses the wrong bytes.
* **(2026-10-19f, live-verified) Every emitted partial pair COMPLETES on the client**: the
  run-9 AOC.log LogNetPartialBunch lines show all 10 windows closing (ch3 761->762 merged
  1140 bits - the exports-only initial is consumed at arrival ("Received New partial bunch.
  It only contained NetGUIDs", the window starts at 0 bits) and the partial-final carries the
  content; ch19 x5 incl. the 29350-bit E-C splice window; ch4/ch5/ch14/ch114 388b each). The
  client's "Bunch Create" lines print only for a channel's FIRST bunch (channel-creation
  logging), so the absence of `bPartialFinal: 1` among them is log gating, not a parse
  failure. The begin-play gate is therefore AFTER the close: the dispatch at the
  UChannel::ReceivedBunch (sub_3F2A2A0) post-bunch tail, `call [actor vtable +0x5B8]`
  @0x3F2B17B, gated on v110 = the return byte of the actor-CREATION call (@0x3F2A475,
  `call [rax+0x358]` on X = *(conn+0x88); the created actor out-slot = [rbp+0x150], the
  return stored by `mov [rbp+0x168], al` @0x3F2A47B) — set only on the actor-creating open
  bunch, i.e. the MERGED partial open. (STATUS 2026-10-19f; the v51 instrument measures the
  whole chain live, including the +0x5B8 target read from memory.)

## 5. Handle Maps

* Derived from `Z_Construct_UClass_*` `PropPointers` order, `CPF_Net` filter — symbols stripped in
  the shipping build, so extracted first-principles from the Dumper-7 SDK headers instead
  (`D:\DEV\AOC\SDK\`, mirroring `schema/PhaseB_Schema_Extraction_AoCPlayerController.md`).
* Handle order is **base-first** (parent `GetLifetimeReplicatedProps` called before derived): for the
  pawn, `AActor` → `APawn` → `ACharacter` → `ABaseCharacter` → `APlayerCharacter`/`APlayerPawn_C`
  (the Blueprint leaf adds 0 net props). `APlayerPawnSchema.Properties` = 31 root net properties,
  base-first, 0-based index = handle.
* **Object-ref encodings — two distinct wire forms** (conflating them was a past error):
  - **128-bit `FIntrepidNetworkGUID`** (`IntrepidNetGuid.Write` / `FIntrepidNetworkGUID`): used at the
    SNA level (`sub_4285F10`, three 128-bit GUIDs), for `InternalLoadObject` / package-map references,
    and — per the 2026-08-15 pawn topology decode (§3.3) — for every sub-object GUID slot in the pawn
    ActorOpen's V3 blocks (bare 128-bit, NO SIP wrapper; srv/rnd session constants).
  - **72-bit compressed NEW-ref** (`ObjectRefCodec.WriteNew`, `PropType.ObjectRef`): retained as a
    codec with unit round-trip (`PostV3ObjectRefTests`), but **no captured occurrence is currently
    verified** — the former "byte-exact vs ch78 PlayerState ref" evidence was a misparse (see
    Superseded). Its live wire role, if any, is TBD.
  - Handle 9 (FRepAttachment) is a 64-bit struct, NOT a bare object ref.
* **Post-V3 per-property framing** (IDA `sub_3F2DC60`, verified vs ch=78; 2026-09-14 re-sync):
  `[SerializeIntBounded(handle, MAX)][NumPayloadBits §2.4 chunked][value]*`, loop terminates
  when `handle >= MAX`. The handle read is **variable-width** (`sub_14F5520`, breaks at
  `mask*2+value >= MAX`) — the old "full-width `SerializeIntFull`" label was a GT-side
  convenience form, not the client's wire form (GT decoder/emitter still use the fixed-width
  form with a schema-derived bound, width-correct while `MAX` is a power of two; see §4.2).
  `MAX` is per-channel runtime state (`S+1+C`, §4.2), not a static 31 — the pawn's empirical
  5-bit handle width is that channel's S/C. NumPayloadBits is the LSB-continuation chunked
  reader (NOT the MSB `WritePackedUInt32`).
* **Production decode alignment (2026-08-27):** the live replay value decoder
  (`Aoc.GameServer.Replay.PropertyValueDecoder.ReadTypedPropertyValue`) is desync-safe. FString reads
  `SerializeInt(1<<20)` length with `len<=0 → ""` and `len>1024 → (FString too long)` guards, then
  `ConsumeRemainder` forces the reader to `propStart+payloadBits`; the 72-bit `ObjectRef` (64-bit LSB-first
  ObjectId + flag byte) ends with the same `ConsumeRemainder`. A misread property length therefore cannot
  desync the rest of the actor-root block — the stream always lands on its declared payload boundary.
* **Layer 1 read-only full-replay decoder (2026-09-01):** the post-V3 property stream is now decoded
  end-to-end for every bunch on every routed channel via
  `Aoc.GameServer.Replay.ActorPropertyReader.Decode(channel, bunchIdx, pktSeq, payload, schema)`.
  IDA-confirmed wire form: `SerializeIntFull(handle, maxHandle)` + `WriteSip(payloadBits)` + carved
  sub-reader of `payloadBits` bits, terminated by `handle >= maxHandle` (the writer emits exactly
  this — see `PostV3PropertyStream.Write` line 66). Per-type readers in the carved sub-reader
  mirror `ActorBuilder.EmitProperty` exactly (Bool/Int*/UInt*/Float/Double/FString/FName/FVector/
  FRotator/FQuat/NetGUID/FGuid/ByteArray/CustomDelta/ObjectRef). The full-replay run
  (`FullReplayReader.Run` post-pass, gated by env) emits
  `Debugging/output/replay_full_decoded.json` with a `decoded_bunches` array per channel: every
  bunch carries `{bunch_idx, pkt_seq, handle, name, type, payload_bits, value_bits_consumed, value}`.
  **Verified (2026-09-01):** 373 channels / 195 routed / ch3 = AAoCPlayerController with 100 decoded
  properties across its bunches (e.g. `bReplicates`, `Instigator`, `ReplicatedMovement`,
  `SummonCooldownTimer`, `CurrentSurveyingSearchResults` — all real PC properties from the schema);
  NPC family (Goblin/Node/Skeleton/Guard/Armor) decodes 20–190 properties per channel. The reader
  is **strictly read-only** — no emitters touched. Unit oracle:
  `ActorPropertyReaderTests` (9/9 green; Int32/FString/FVector/FRotator/Bool round-trip + terminator
  + out-of-range stop); integration oracle: `FullReplayDecodeTests` (2/2 green).
  Routing gaps: ch4/ch5 (player pawn + PS) and ch129 aren't routed by `SchemaRegistry.GetByClassPath`
  because their export sections carry component paths, not the class CDO path — `ClassPathFromExports`
  can't keyword-match them. **Pre-existing routing limitation, not a Layer 1 regression** — flag for
  Phase 6d (M7 ActorUpdate work) or as a standalone follow-on (needs SNA archetype-class chain
  derivation via `sub_4285F10`'s class GUID → BP path).
* **Status (2026-08-15 p.m.):** PC derived (`AoCPlayerControllerSchema.cs`); Pawn handle map derived
  (`APlayerPawnSchema.cs`) — note the pawn ActorOpen carries **no post-V3 property stream** (§3.3), so
  the 31-handle root map is validated only against future *delta*-bunch captures, not the spawn;
  **PlayerState + NPC now derived (2026-08-27):** `PlayerStateSchema.Build()` carries a base-first
  handle map (AActor14 + AInfo0 + APlayerState10 = 24 → leaf starts 25; 210 leaf props from
  `Debugging/aocplayerstate_repindex_map.json`), and `NpcSchema.Build()` carries the `AoCCharacter`
  map (AActor14 + APawn3 + ACharacter11 + ABaseCharacter3 = 31 → leaf starts 32; 205 leaf props from
  `Debugging/aoccharacter_repindex_map.json`); `PcSchema.BuildPlayerState` now delegates to
  `PlayerStateSchema.Build()`. Leaf-prop TYPES are **IDA-derived (2026-09-19)** — the compile-time
  FPropertyParamsBase type code at +0x18 per struct, pinned from the PC's 9 SDK-known types and
  cross-validated on 415 AoC structs by name correlation (424/424 mapped; `Debugging/pc_types_ida.json`
  + `aoccharacter_types_ida.json` + `aocplayerstate_types_ida.json`); folded into
  `NpcSchema`/`PlayerStateSchema` (114+121 leaf props retyped). The struct FLAVOR (FVector vs FRotator
  vs FQuat) still needs the runtime +0x30 ref (not resolvable offline) — structs keep the
  ByteArray fallback.
* The pawn spawn's per-property semantics live inside the B1–B9 block tails (opaque capture-derived
  constants + per-player params in `PawnSpawnTemplate`) — byte-verified as a whole by the §3.3 BitDiff
  gate; semantic decode of the tail field streams remains open (M7 / RepLayout work).
* Component sub-object property sets (CharacterInformation/CombatInfo/Ability/Stats/Alignment/InteractInfo)
  are appended after the root in UE5's RepLayout; their handle ranges are NOT yet byte-verified.

## 6. Possession (PC.Pawn property replication — VERIFIED 2026-08-28)

> **CORRECTION (2026-08-28):** the prior possession model — a `ClientRestart` RPC carried as a field
> command (`SerializeInt(handle,MAX) + SIP(128) + FIntrepidNetworkGUID`, `ClientRestart=36` / handle 45)
> — is **WRONG for initial spawn possession**. Ground truth from `ClientLogs/AOC.log` (frame 575) plus a
> capture re-scan (`Debugging/output/pc_pawn_handle_confirm.txt`): possession is ordinary **PC.Pawn
> property replication** — a property-change bunch on ch3 that sets the PC's `Pawn` property to the
> pawn's `FIntrepidNetworkGUID`. The client's `OnNewPawn` fires and it answers with the C→S
> `ServerAcknowledgePossession` RPC (observed at frame 575, immediately after `SerializeObject` loads
> the pawn).

* **Wire handle = `90`** in the `AoCPlayerController` RepLayout (base-first: `AActor → AController →
  APlayerController → APlayerControllerBP → AoCPlayerControllerBP_C`). Confirmed on **ch3 Seq 992
  (`ActorReliable`)** — the exact frame-575 bunch the log flags (`Channel[3] Seq 992 … SerializeObject
  loaded PlayerPawn_C … from NetGUID {ObjectId: 10341538 | ServerId: 60 | Randomizer: 1860730596}`).
* **Value = 129 bits**: a 1-bit export-control flag (present because the pawn is flagged as an export on
  first send — per the verified object-ref wire format: bare 128-bit `FIntrepidNetworkGUID` for normal
  known refs, control bit only when the export flag is set) **+** the bare 128-bit `FIntrepidNetworkGUID`
  (`IntrepidNetGuid`): `ObjectId=10341538 / ServerId=60 / Randomizer=1860730596`. Captured as
  `payloadBits=129, guidIntraOffset=1` (the 128-bit value starts at bit 1; the control bit is bit 0).
* **Bunch shape**: a normal ch3 property-change bunch — **no RPC header, no `bRPC` flag**. The property
  stream is `[SerializeIntFull(handle=90, maxHandle)][WriteSip(payloadBits=129)][129-bit value]` using the
  §4 post-V3 property framing — i.e. identical to any other ch3 property update.
* **`ClientRestart` is a real UFunction** (in the `APlayerController` RPC table at `+0x03b40`, xref'd to
  `sub_3F33E80` `UActorChannel::ReceivedRPC`, see TRACE - ch3 Command Dispatch.md §8) but is **not on the
  initial-spawn possession path** in AOC — it is simply never sent for first possession (absent from the
  run-3 RPC FName capture, and the replay possesses without it). Treat it as a respawn/restart path.
* **Emitter action:** replicate `PC.Pawn` (handle 90) with the pawn's `FIntrepidNetworkGUID` in the
  129-bit form on ch3. No `ClientRestart` RPC, no `PossessionBunch` field-command, no `AOC_SEND_POSSESSION`
  gate is required for the spawn-possession oracle (client leaves Spectating + possesses).
* NameUpdate path is unchanged by this correction.

## 7. Known Open Items

* ~~Sub-object payload can carry a NESTED content-block prelude before the
  property stream (ch8-family, 2026-09-17)~~ — **RESOLVED (2026-09-18).** The nested-payload
  reader chain is traced (owner `ida/TRACE - Nested Payload Reader Chain.md`): PreInit
  `sub_44E4A40` gates on `(*(a2+72)+240)&1` → `sub_44E5420` → `sub_44E55B0`, which consumes the
  nested blocks (slot-51 handle + bit-count reads, value via `sub_14F3CC0`, handle == 0
  terminator). For ch8 ord2 blk5 the prelude is [0,1329) — the [0,140) nested deleted block is
  its first entry — and the property stream starts at 1329 (client PosH=1334; first property
  handle 4, payloadBits 1533). The GT mirror anchors the prelude end
  (`preludeEnd = PosH − SerializeIntWidth(H, S+1+C)` = 1329) instead of decoding it, so the
  ch8-family windows flip `mirror-pos-missing` to `agree` (oracle 873/904, `mirror-pos-missing` = 0).
  See §2.6.
* Exact V3 termination rule per actor type — **RESOLVED for ALL CLASSES (2026-09-20,
  Phase 5 item 2).** No terminal marker exists — the walk/emit ends at reader
  exhaustion (§3.1/§3.2). IDA (session 5ca11e6d, full `sub_3F2F820` decompile): the
  dispatch has NO class-conditional gate — the range-table lookup (sub_1637400) keys on
  the connection + channel and aborts for any class when it fails; the a4 branch (PreInit
  `sub_44E4A40` → `sub_44E5420` → ReceiveProperties_r `sub_44E55B0`) and the
  resolved-entry bit0 tag (cmd-reader `sub_44E4620` vs RPC `sub_3F33E80`) are the only
  data-dependent switches; the property loop (`sub_3F2DC60`) + the resolve loop run
  unconditionally for both a4 modes and their only clean exit is `sub_3F2DC60` returning 0
  (exhaustion). Per-class fh evidence (`client_trace_per_property_diff.txt` Phase 5 item 2
  section): PC 98/98, Pawn 89/89, PlayerState 2/2, NPC-other 708/708, no-arch 7/7 — all
  100% agree + exhaustion-closed. Owner `ida/TRACE - Delta Bunch Grammar.md` §8. Coverage
  note: PlayerState is thin (2 fh windows) — named, not hidden.
* First-principles derivation of CloseReason, LocationMaxBits, SpawnTailResidualBits
* NetGUID export interaction: full 128-bit vs SIP index — **RESOLVED (2026-08-24,
  IDA): content-block refs are always raw 128-bit** (`sub_42740F0` unconditional
  `sub_141E960` read); the SIP-index reading of genuine captures was a reassembly
  framing artifact (see Superseded + `evidence/2026-08-23_postSNA_trace.md`).
* ~~Post-SNA desync trigger on the live client~~ — **RESOLVED 2026-08-24 evening**:
  the genuine PC open carries a 40-bit all-zero post-transform tail that our emitter
  omitted (`PcV3BlockGenerator.PostTransformTailBits`, §1.2); the "dual-cursor"
  suspicion is moot (the +48-byte view offset IS the bunch header; the +40-bit gap
  was this tail). Remaining gate: live-client P3 no-fail re-test.
* Genuine PC root-first topology — OPEN (P4 follow-up): derive the channel-actor
  `[1][1]` root block's 519-bit RepLayout payload first-principles and restructure
  the emitter to the genuine root-first shape (accepted P3 divergence for now).
* Client-side attribution of the PC 40-bit tail — **reader UNATTRIBUTED (Phase 5 item 6,
  2026-09-22): the vtable+1000 prime suspect is OVERTURNED** (`sub_3F1C7D0` = a
  flag-setter, zero bunch reads; see §1.2 for the full ruled-out list). Decomposition
  beyond "40 zero bits" stays unconfirmed. Only needed if a live capture ever shows
  non-zero values there.
* Pawn V3 topology — **RESOLVED 2026-08-15** (§3.3; BitDiff −1 on ch78/94/111). PlayerState V3
  topology still unverified.
* Semantic decode of the pawn B1–B9 tail field streams (S0 hash64, B4/B6 per-player
  params) — byte-faithful as template constants, meanings pending (M7 / RepLayout work).
  Phase 5 item 6 (2026-09-22): the true post-SNA structure = the 7-block V3 stream (A1
  root + 5×S + D) from the transform end — no residual; the old "S0 + B1–B9 + residual"
  reading is an artifact of the 2026-08-16 walk (§3.3, ConstantSemanticsDiag/Tests).
  The emission rework to that structure = the M6 emitter phase (the A1 root payload =
  the per-class handle map, not offline-derivable — the Phase 5 item 3 blocker).

## 8. References

* `sub_3F2C340` ReadContentBlockHeader
* `sub_3F2DA40` ReadContentBlockPayload
* `sub_3F2A2A0` ProcessBunch (post-SNA block-loop owner)
* `sub_3F2F820` ProcessContentBlock dispatcher
* `sub_44E4A40` ActorRootPreInit (channel-actor inline consumer; "ReceiveProperties" log site)
* `sub_44E6570` ActorRootMainLoop
* `sub_42740F0` InternalLoadObject / SerializeObject callee (raw-128 first)
* `sub_141E960` IntrepidNetGuid read (byte fast-path cursor)
* `sub_427E810` ReceiveNetGUIDBunch (export-mode flag scope)
* `sub_44E55B0` ActorRootProcess
* `sub_3F2DC60` ReadPropertyChangeHeader
* `sub_4285F10` SNA
* `sub_1D30010` MAIN codec
* Full trace + address table: `evidence/2026-08-23_postSNA_trace.md`
* Nested-payload reader chain (field-by-field owner, §2.6): `ida/TRACE - Nested Payload Reader Chain.md`

## 9. The ch114 Terrain-Cell Open (LandscapeStreamingProxy - VERIFIED 2026-10-04)

The genuine capture's terrain streaming rides actor channel 114. The cell OPEN (pkt#680,
chSeq 954) is an EXPORTS-ONLY partial-initial - [51-bit bunch header][export section],
BDB 6985 = the export section exactly, ZERO leftover bits, no SNA, no content blocks
(the ch14 shape; decode: `Ch114OpenDecode` -> `Debugging/output/ch114_open_decode.txt`).
8 export entries, in order:

1. The Guard_Soldier CDO pair - the channel actor's ARCHETYPE (NoLoad=FALSE):
   `Default__Guard_Soldier_C` (ck=0x2CDC5B6) <- `/Game/DesignAssets/Population/NPC/
   PCRaces/Guards/Guard_Soldier` (ck=0) <- NULL.
2. The terrain chain - NoLoad=TRUE on EVERY link (the capture's own flags):
   `LandscapeHeightfieldCollisionComponent_10584` (ck=0xB876932F) <-
   `LandscapeStreamingProxy_F031I1MYMUUQ78ZGOAN3J2L1U_1_12_26_0` (ck=0xAC6F1251) <-
   `PersistentLevel` (0xEE1853A542BF5F99) <- `Verra_World_Master` <-
   the _Generated_ sub-level `0SCCYK8PS0M23WC7XLY6GA1AX` <- NULL.
3-8. Six AoC components of the channel actor 0xD16 (sid=60, rnd=1860730596; the no-path
    bNoLoad owner reference, flags 0x06): AlignmentComponent (0x3FBD829C), InteractInfo
    (0xE2E9AD91), BaseCharacterInfo (0xCC5F18A9), CombatInfo (0x38E78C41),
    AbilityComponent (0x9E63AE5C), StatsComponent (0xF04938D2).

The cell re-opens with byte-identical size as the player moves (13 opens / 12 closes in
the capture). The prop actors' full-form SNAs (388 bits = 3 GUIDs + 4 transform has-bits)
ride the partial chains (the PartialCont fragments), NOT the open. 6,926 ActorUpdates =
~33 KB total -> the heightfield data is cooked client-side; replication only triggers the
load. Emitter: `WorldStreamingEmitter.BuildCh114OpenBunch` plus `BuildCh114FinalBunch` (the final
= the ch14-proven partial-FINAL SNA completion: actor 0xD16 / the Guard_Soldier CDO
archetype / the chain's own PersistentLevel). Live gate: `Debugging/m6_streaming_gate.py`
(exit 0 = _Generated_ sub-level loads > 0).
