# Replication Grammar – AOC-ROTP-CS

> **Status:** CONFIRMED (2026-08-12 Phase A; re-synced 2026-08-13; pawn topology §3.3 added 2026-08-15).
> **Evidence:** IDA decompiles (`sub_3F2C340`, `sub_3F2DA40`, `sub_3F2F820`,
> `sub_3F2DC60`, `sub_44E55B0`, `sub_4285F10`, `sub_1D30010` — dumps in `docs/ida/`);
> code `src/Aoc.GameServer/Replay/SpawnHeaderReader.cs` (offset constants),
> `src/Aoc.Protocol/Replication/ContentBlockReader.cs` + `ActorRootReader.cs` (reader ports);
> live x64dbg parse 2026-08-03 (15,685/15,685 batches).
> **Scope:** single source of truth for SerializeNewActor → V3 Content Blocks → Post-V3
> Root Property Substream. Schema-agnostic and fixture-free where possible.

## Superseded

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
* Total residual: 127 bits SNA tail, stock UE5.6

### 1.3 NetGUID Minting
* `ObjectId / ServerId / Randomizer = SpawnEmitters.RndFor(obj)`
* First-principles, deterministic

## 2. V3 Content Block Grammar

### 2.1 Header
`ReadContentBlockHeader sub_3F2C340`
* Bit 0: `isChannelActor`
* Bit 1: `hasRep` – output param never written, always 0
* Sub-object NetGUID read via `vtable[832]`
* `bStablyNamed` 1 bit
* If `bStablyNamed == 0`:
  * `bNew` 1 bit, class GUID if needed
  * `hasPayload` 1 bit if `bNew==1`
* `*a3` out param set to 1 only on dynamic creation → 0-bit sub-reader

### 2.2 Payload
`ReadContentBlockPayload sub_3F2DA40`
* If `*a3 == 1` → create 0-bit sub-reader, NO SIP read
* Else `NumPayloadBits = ReadSip(vtable[408])` → sub-reader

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
* Block 0 @4126 `[0][0]` destroy 140b full NetGUID + stably0 + bDeleted1 + CloseReason 0xEE, no payload SIP
* Block 1 @4266 `[0][1]` actor-root SIP(88) `0xB1 0x00` + 88-bit payload, ends @4372
* No explicit terminator block in real server capture
* Post-V3 root property substream starts immediately at 4372
* Dual-offset arithmetic (Phase A, 2026-08-12): client-exact V3 start = **4140** =
  4013 + 127 (after the 127-bit `SpawnTailResidualBits`); the fixture-walker anchor
  **4126** = 4140 − 14 carries the 113-bit `FixtureResidualBits` (a reassembly artifact
  of the reassembled capture). Code constant:
  `SpawnHeaderReader.ContentBlockStart = 4140`.

**Resolved (2026-08-16, M5 Prereq A — ContentBlockFail):** the root cause of the
pre-fix walk failures was that the V3 content-block walker did not recognize the
channel-actor `[0][1]` block as the final V3 block, so it re-walked the
492-bit post-V3 RepLayout substream as a phantom V3 block (overflow). Per the
Option-A constraint, `V3PostV3Validator.Validate` now `break`s the content-block
loop the moment `ContentBlockReader.ReadBlock` returns an `ActorRootNoRepLayout`
/ `ActorRootRepLayout` block (the channel-actor root). `ContentBlockReader.ReadBlock`
termination was **not** altered (its existing `bIsActor && PayloadBits==0` rule is
untouched). Full-bunch `BitDiff.Compare(startBit:0, v3StartBit:4126, maxHandle:31)`
→ `Passed=true`, `FirstDiffBit=−1`, `TotalDiffBits=0`, 608 B = 608 B
(`PcSpawnFullBunchTests.FullBunch_RemappedVsEmit_Passes`, gate green). With the walk
bounded at the actor-root, the post-V3 substream is consumed exactly once (492
bits) and is no longer double-walked.

### 3.2 Transition rule
* Client `sub_3F2A2A0` loop processes V3 blocks via `ReadContentBlockPayload`
* After last V3 block, next bits are consumed by `ReceiveProperties_r` / `ReadPropertyChangeHeader`
* No SIP(0) terminator required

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
* **Status (2026-08-15 p.m.):** PC derived (`AoCPlayerControllerSchema.cs`); Pawn handle map derived
  (`APlayerPawnSchema.cs`) — note the pawn ActorOpen carries **no post-V3 property stream** (§3.3), so
  the 31-handle root map is validated only against future *delta*-bunch captures, not the spawn;
  **PlayerState still placeholder** (`PcSchema.BuildPlayerState` is hand-guessed).
* The pawn spawn's per-property semantics live inside the B1–B9 block tails (opaque capture-derived
  constants + per-player params in `PawnSpawnTemplate`) — byte-verified as a whole by the §3.3 BitDiff
  gate; semantic decode of the tail field streams remains open (M7 / RepLayout work).
* Component sub-object property sets (CharacterInformation/CombatInfo/Ability/Stats/Alignment/InteractInfo)
  are appended after the root in UE5's RepLayout; their handle ranges are NOT yet byte-verified.

## 6. Possession / NameUpdate

* RPC handles derived from `Z_Construct_UFunction_*`
* Encoding (RPC / NetGUID path): `SerializeInt(handle,MAX) + SIP(128) + FIntrepidNetworkGUID`. (The
  post-V3 `ObjectRef` root property uses the 72-bit compressed NEW-ref — see §5 — not this 128-bit form.)
* Bunch header flags from static analysis

## 7. Known Open Items

* Exact V3 termination rule per actor type — **PC RESOLVED (2026-08-16, M5 Prereq A)**
  via the `V3PostV3Validator` actor-root bound (§3.1); the walk stops at the
  channel-actor `[0][1]` block. Pawn already resolved (§3.3). Remaining:
  PlayerState / dynamic sub-object termination for full-replay parity.
* First-principles derivation of CloseReason, LocationMaxBits, SpawnTailResidualBits
* NetGUID export interaction: full 128-bit vs SIP index
* Pawn V3 topology — **RESOLVED 2026-08-15** (§3.3; BitDiff −1 on ch78/94/111). PlayerState V3
  topology still unverified.
* Semantic decode of the pawn B1–B9 tail field streams (S0 hash64, B4/B6 per-player params,
  residual 127b) — byte-faithful as template constants, meanings pending (M7 / RepLayout work).

## 8. References

* `sub_3F2C340` ReadContentBlockHeader
* `sub_3F2DA40` ReadContentBlockPayload
* `sub_44E55B0` ActorRootProcess
* `sub_3F2DC60` ReadPropertyChangeHeader
* `sub_4285F10` SNA
* `sub_1D30010` MAIN codec
