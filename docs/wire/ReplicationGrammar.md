# Replication Grammar – AOC-ROTP-CS

> **Status:** CONFIRMED (2026-08-12 Phase A; re-synced 2026-08-13).
> **Evidence:** IDA decompiles (`sub_3F2C340`, `sub_3F2DA40`, `sub_3F2F820`,
> `sub_3F2DC60`, `sub_44E55B0`, `sub_4285F10`, `sub_1D30010` — dumps in `docs/ida/`);
> code `src/Aoc.GameServer/Replay/SpawnHeaderReader.cs` (offset constants),
> `src/Aoc.Protocol/Replication/ContentBlockReader.cs` + `ActorRootReader.cs` (reader ports);
> live x64dbg parse 2026-08-03 (15,685/15,685 batches).
> **Scope:** single source of truth for SerializeNewActor → V3 Content Blocks → Post-V3
> Root Property Substream. Schema-agnostic and fixture-free where possible.

## Superseded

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

### 3.2 Transition rule
* Client `sub_3F2A2A0` loop processes V3 blocks via `ReadContentBlockPayload`
* After last V3 block, next bits are consumed by `ReceiveProperties_r` / `ReadPropertyChangeHeader`
* No SIP(0) terminator required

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

* Derived from `Z_Construct_UClass_*` `PropPointers` order, `CPF_Net` filter
* Required for PC/Pawn/PlayerState
* No hand-written handles

## 6. Possession / NameUpdate

* RPC handles derived from `Z_Construct_UFunction_*`
* Encoding: `SerializeInt(handle,MAX) + SIP(128) + FIntrepidNetworkGUID`
* Bunch header flags from static analysis

## 7. Known Open Items

* Exact V3 termination rule per actor type
* First-principles derivation of CloseReason, LocationMaxBits, SpawnTailResidualBits
* NetGUID export interaction: full 128-bit vs SIP index
* Pawn/PlayerState V3 topology verification

## 8. References

* `sub_3F2C340` ReadContentBlockHeader
* `sub_3F2DA40` ReadContentBlockPayload
* `sub_44E55B0` ActorRootProcess
* `sub_3F2DC60` ReadPropertyChangeHeader
* `sub_4285F10` SNA
* `sub_1D30010` MAIN codec
