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
  OTHER channel's open has a ZERO-width tail — this field is PC-specific; client-side
  consumer unattributed (SNA tail + SetChannelActor ruled out; prime suspect the PC
  channel class's vtable+1000 override at ProcessBunch `0x3F2A666`).
  See `evidence/2026-08-23_postSNA_trace.md`.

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

### 2.2 Payload
`ReadContentBlockPayload sub_3F2DA40` (re-synced 2026-08-25 against the decompile):
* If the header's out-flag byte is set (the **bDeleted** path only) → 0-bit sub-reader, NO SIP.
* Else `NumPayloadBits = ReadSip(vtable+408)` → carve that many bits into a SUB-READER.
* **This applies to EVERY non-deleted block — including the channel-actor block** (the earlier
  "channel actor ⇒ no SIP length" reading is in `## Superseded`). The dispatcher receives the
  CARVED SUB-READER (`ProcessBunch` passes `v106`), so leftover unread bits inside a block
  payload are legal and simply skipped when the parent cursor moves to the next block header.

### 2.3 Block Types
* `[0][0]` Dynamic sub-object stub
* `[0][1]` Actor-root
* `[1][0]` Stably-named sub-object
* `[1][1]` Actor RepLayout

### 2.4 SIP Encoding – V3
* Byte-granular, continuation-bit-first: `((value &0x7F)<<1)|1`, terminator `0x00`
* `WriteSipByte` implementation matches fixture

### 2.5 Actor-Root Payload `[0][1]`
* `sub_44E55B0` command tree
* Wire: `SIP(cmdPlus1)` terminator 0 → `cmd = cmdPlus1-1`
* `SIP(valueBits)` read from wire
* Copy `valueBits` into 41-byte buffer
* From buffer: `SIP(elementCount)` then recursive sub-commands
* Schema-agnostic decode implemented in `ActorRootReader`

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

* `ProcessBunch` (`sub_3F2A2A0`) loops: header → `SIP(len)` carve → dispatch
  (`sub_3F2F820`) on the **carved sub-reader** with the header's first bit as
  `hasInit`. `hasInit=1` runs PreInit; then — unconditionally — the property loop
  (`sub_3F2DC60`) over what remains of that sub-reader.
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
| residual | 680..807 | 127-bit SNA-caller field (per-player, undecoded — same status as PC) |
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
  components, rot 20b, residual 127b, S0 hash64, B4 param 168b, B6 param 150b (B4/B6
  params share a per-player 32-bit hash prefix — pending semantic decode).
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

## 4. Post-V3 Root Property Substream

### 4.1 LEGACY format
`ReadPropertyChangeHeader sub_3F2DC60`
* `SerializeInt(handle, MAX)` → `vtable[400]`
* `SIP(NumPayloadBits)` → `vtable[408]`
* Value bits copied to sub-reader
* Loop terminates when `handle >= MAX` – no sentinel SIP(0)

### 4.2 MAX context
* AOC-custom: `max(2, num_properties)` via hash table
* Standard UE5: `startHandle + numHandles` chunk walk
* Both converge at `SIP(NumPayloadBits)`

### 4.3 SIP Encoding – Post-V3
* Bit-packed SIP continuation-bit-first, same `ReadSip` semantics as V3 but bit-aligned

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
* **Post-V3 per-property framing** (IDA `sub_3F2DC60` ReadPropertyChangeHeader, verified vs ch=78):
  `[SerializeIntFull(handle, maxHandle)][WriteSip(payloadBits)][value]*` + terminator
  `SerializeIntFull(maxHandle, maxHandle)`. Handle uses full-width `SerializeIntFull` (so the terminator
  `== maxHandle` is representable); the per-property SIP is the LSB-continuation `WriteSip` (NOT the MSB
  `WritePackedUInt32`). `maxHandle` is the pawn's handle bound (31).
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
  `PlayerStateSchema.Build()`. Leaf-prop TYPES are name-derived (the SDK dump here lacks the
  `AoCCharacter`/`AoCPlayerState` class headers), so leaf VALUE decode is partial; full semantic
  leaf decode needs IDA `.rdata` `PropPointers` type recovery (see STATUS open item).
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

* Exact V3 termination rule per actor type — **PC RESOLVED (2026-08-16, M5 Prereq A;
  corrected 2026-08-24 evening: no terminal marker exists — the walk/emit ends at
  region exhaustion, §3.1/§3.2)**. Pawn already resolved (§3.3). Remaining:
  PlayerState / dynamic sub-object termination for full-replay parity.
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
* Client-side attribution of the PC 40-bit tail — decomposition unconfirmed (fits
  5×packed-zero fields); prime suspect the PC channel class's vtable+1000 override
  (ProcessBunch `0x3F2A666`). Only needed if a live capture ever shows non-zero
  values there.
* Pawn V3 topology — **RESOLVED 2026-08-15** (§3.3; BitDiff −1 on ch78/94/111). PlayerState V3
  topology still unverified.
* Semantic decode of the pawn B1–B9 tail field streams (S0 hash64, B4/B6 per-player params,
  residual 127b) — byte-faithful as template constants, meanings pending (M7 / RepLayout work).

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
