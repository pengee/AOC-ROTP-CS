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
