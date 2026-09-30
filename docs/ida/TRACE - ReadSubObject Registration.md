# x64dbg Trace Spec — ReadSubObject / ReadContentBlockHeader (S>C Sub-Object Registration)

> **Status:** LIVE-VALIDATED (2026-08-03) — replay-mode trace executed and verified.
> Results in §7; the corrected/verified breakpoint set replaces §3.2.
> **Evidence:** x64dbg log-only breakpoints on `AOCClient-Win64-Shipping.exe`
> (UE5.6, shipping, statically linked engine) during a replay-mode live-client run;
> breakpoint table in `Debugging/x64_breakpoints.csv`; 15,685/15,685 content-block
> batches closed exactly to the bit (see `wire/ReplicationGrammar.md` §2.2).
> **Applies to:** the replay-mode live-client run (`AOC_SPAWN_REPLAY=1`), AFTER the
> replay stream is confirmed to deliver the captured packets to the client.

## 1. Objective

The synthetic spawn path currently fails on the real client with:

```
UActorChannel::ReadContentBlockHeader: Instantiating sub-object. Class: GlobalGMCommands ...
UActorChannel::ReadContentBlockHeader: Bunch.IsError() == true after SerializeObject. SubObj: Null
UActorChannel::ReadContentBlockPayload: ReadContentBlockHeader FAILED. Bunch.IsError() == TRUE.
```

The binary-side question this trace answers:

> When the client reads a dynamic sub-object reference (`vtable[832]` = SerializeObject/ReadNetGUID)
> inside `ReadSingleContentBlock` (`sub_3F2C340`), what exactly does it do with the incoming
> NetGUID? What makes `SubObj` come back NULL, and what does a VALID sub-object registration
> require from the server's bytes?

The replay mode is the control: it replays the real captured stream, which the client demonstrably
accepted (the capture was taken from a working session). Tracing the replay run tells us the
"correct" call path; tracing the synthetic run at the same breakpoints tells us the delta.

## 2. Addresses (IDA RVA = image base + RVA; runtime = ASLR-rebased)

All addresses below are RVAs (image base 0x140000000). At runtime, rebase by
`runtime_addr = runtime_base + (rva - 0x140000000)`, where `runtime_base` is the
`AOCClient-Win64-Shipping.exe` module base in the x64dbg session (from the Modules view).

| RVA | Symbol (client-side) | Role |
|-----|----------------------|------|
| `0x3F2A2A0` | `UActorChannel::ProcessBunch` | Bunch parser loop entry — top of read-side call chain |
| `0x3F2DA40` | `ReadContentBlockPayload` | Reads one V3 block; creates sub-reader via `sub_14F5CB0` |
| `0x3F2C340` | `ReadSingleContentBlock` (largest, 0x16F1) | Reads `bHasContent`, `bIsChannelActor`, then dispatches sub-object refs |
| `0x3F2DC60` | `ReadPropertyChangeHeader` | `[SI(handle,MAX)] [SIP(payloadBits)] [value]` |
| `0x3F2F820` | `ProcessContentBlock` (dispatcher) | Routes to ActorRootPreInit (`sub_44E4A40`) or PropertyChange loop |
| `0x44E4A40` | `ActorRootPreInit` | Actor-root entry point; delegates to `sub_44E5420` or `sub_44E6570` |
| `0x44E55B0` | `ActorRootProcess` | Recursive nested reader (the sub-object prelude). **Superseded 2026-09-18** — reads are slot-51 NumPayloadBits (no Max), value via `sub_14F3CC0`, `*(descriptor+32)` is a post-read Max check; owner `TRACE - Nested Payload Reader Chain.md` §4. |
| `0x44E6570` | `ActorRootMainLoop` | Recursive batch processing; 32-byte command entry stride |
| `0x14F5CB0` | sub-reader factory | Creates `FNetBitReader` for a payload region |
| vtable[832] | SerializeObject / ReadNetGUID | THE function of interest — reads a sub-object NetGUID (or stably-named path) |
| vtable[400] | SerializeInt(handle, MAX) | Bounded-bits handle read |
| vtable[408] | ReadIntPacked (SIP) | LSB SIP byte reader |
| **vtable[384]** | **Raw byte reader** | **Reads 1, 2, or 4 raw bytes — NOT SIP. Used for uint16 handle reads and uint32 magic number reads (0xABADBE0D). See `INFO - Player Spawning.md` §2.** |
| `0xD6D20E0` | `GUObjectArray` (.data) | UObject array manager — needed to resolve NetGUID→UObject |

Known-good globals (working UE4SS signatures, session-dependent runtime addresses):
`GObjects 0xD6E2F70`, `GNames 0xD5C5E10`, `GWorld 0xD868E98`, `GNatives 0xD550A70`.

### 2.1 Complete Call Chain (from `INFO - Player Spawning.md`)

```
UActorChannel::ProcessBunch (sub_3F2A2A0) [0x3F2A2A0]
  loop:
    sub_3F2DA40 (ReadContentBlockPayload) → reads one V3 block
    ├── sub_3F2C340 (ReadSingleContentBlock)
    │     ├── bit[0]: bHasContent = *a4
    │     ├── bit[1]: bIsChannelActor — if true, returns early (inline data)
    │     ├── vtable[1200]: is_server/is_standalone check
    │     ├── vtable[832]: read sub-object identifier (path/index)
    │     ├── if bIsChannelActor: return export pointer directly
    │     └── if !bIsChannelActor: read sub-object reference
    │
    ├── if !bHasContent: vtable[408]-SIP(payloadBits) + sub_14F5CB0(sub-reader)
    └── if bIsChannelActor: 0-bit sub-reader (no payload size field)
    └── (CORRECTED 2026-08-03 — see §2.2) both `[00]` and `[01]` read SIP(NumPayloadBits) +
        sub_14F5CB0 sub-reader; only `[1x]` (bHasRepLayout=1) skips with a 0-bit sub-reader.
    │
    └── sub_3F2F820 (ProcessContentBlock) [0x3F2F820] — THE DISPATCHER
          │
          ├── [a4=true: bIsChannelActor=1]
          │     → sub_44E4A40 (ActorRootPreInit)
          │         ├── bit: magic_number_flag
          │         ├── vtable[408]-SIP(command_count)
          │         ├── [if flag] vtable[384]-uint32(0xABADBE0D) magic
          │         └── sub_44E6570 (ActorRootMainLoop) — recursive
          │               ├── vtable[384]-uint16(handle)
          │               ├── sub_44E0900 resolve handle → object
          │               ├── vtable[408]-SIP(element_count)
          │               ├── [if flag] vtable[384]-uint32 magic
          │               ├── if element_count: recursive per-element
          │               └── vtable[408]-SIP(next_batch_size)
          │
          └── [a4=false: bIsChannelActor=0]
                → loop: sub_3F2DC60 (ReadPropertyChangeHeader)
                    ├── vtable[400]-SerializeInt(handle, MAX)
                    ├── vtable[408]-SIP(payloadBits)
                    └── sub_14F5CB0 create sub-reader → process value
```

### 2.2 Key Format Corrections for the C# Emulator

1. **Block 0 (ActorRoot) format:**
   - **FALSIFIED (2026-08-03 runtime trace):** bIsChannelActor=1 does **not** mean "no payload
     size field / 0-bit sub-reader". Every `[0x]` block (both `[00]` and `[01]`) reads
     `SIP(NumPayloadBits)` at `0x3F2DC35` then carves a payload sub-reader via `sub_14F5CB0` —
     `ApplyContentBlock.total == NumPayloadBits` was observed on every block across 15,685 batches.
   - Correct format: `[bit0 = bHasRepLayout][bit1 = bIsChannelActor]`; for `[0x]` blocks
     `[SIP(NumPayloadBits)][payload bits]`; for `[1x]` blocks (bHasRepLayout=1) `sub_14F5CB0(a3,a2,0)`
     — skip, no payload field. The header bit names are `bHasRepLayout`/`bIsChannelActor`, not
     `bHasContent`/`bIsChannelActor` (decompile of `sub_3F2C340`).

2. **Actor-root command tree:**
   - Each command: `[uint16 handle][SIP element_count][if flag: uint32 0xABADBE0D][SIP next_batch_size]`
   - Recursive structure, not flat property list

3. **Blocks 1-15 ([1][1] properties):**
   - bIsChannelActor=0: `[SIP(payloadBits)][property_data]` where property_data = loop of `[SerializeInt(handle, MAX)][SIP(sub_payloadBits)][sub_payload]`

4. **vtable[384]** reads raw bytes (1, 2, or 4 bytes at a time) — NOT SIP. Used for handle reads (uint16) and magic number reads (uint32).

5. **vtable[400]** (`SerializeInt`) uses bounded bits = `ceil(log2(MAX))` — NOT SIP. Used for property handles.

6. **vtable[408]** (`ReadIntPacked`) uses LSB SIP — used for payload sizes, command counts, element counts.

### 2.2.1 Runtime correction (2026-08-03, live-client trace)

- The block header is `[bHasRepLayout][bIsChannelActor]`. `bHasRepLayout=1`    (`[1x]`) → skip /
  error (no SIP read). `bHasRepLayout=0` (`[0x]`, both `[00]` and `[01]`) → `SIP(NumPayloadBits)`
  then a `sub_14F5CB0` payload sub-reader. **This supersedes §2.2 item 1** ("no payload size
  field for actor-root").
- `[01]` headers are exactly `2 + (8|16)` bits; `[00]` headers are `2 + variable sub-object
  fields + (8|16)` bits. `NumPayloadBits = 0` appears for empty `[01]` updates.
- All six log breakpoints (the verified set) and the FBitReader layout are recorded in
  `Debugging/x64_breakpoints.csv`.

### 2.3 Error Cascade — `ContentBlockHeaderObjFail` is NOT the root cause

**Finding (2026-07-29):** The `ContentBlockHeaderObjFail` error is a **secondary cascade** from an earlier failure in the Post-V3 handle loop (Function B at `BEDC60`):

```
Post-V3 loop calls ReadPropertyChangeHeader (sub_3F2DC60)
  └─ Reads handle via vtable[0x190] SerializeInt
  └─ Reads SIP(NumPayloadBits) via vtable[0x198]
  └─ Reads value via sub_14F5CB0
  └─ ReadFieldHeaderAndPayload FAILS → bunch error flag set at a2[41] & 2

Next V3 block iteration calls ReadContentBlockHeader (sub_3F2C340)
  └─ Detects error flag (test byte ptr [rsi+29h], 2)
  └─ ContentBlockHeaderObjFail (secondary, diagnosable symptom)
  └─ Channel teardown
```

**Root cause — structural, not content:** The Post-V3 RepLayout data must sit as RAW trailing bits AFTER the V3 block stream, accessible to the handle loop at `sub_3F2F820`. Our generator wraps it inside a `[0][1]` V3 block (block 16), so it's consumed by the actor-root parser instead.

**Secondary issue:** The handle encoding `MAX` must match the chunk state (`max = *chunk + 1 + chunk[10]` ≈ 193 for the first chunk). Our generator hardcodes `WriteSerializeInt(handle, 37)` which produces different bit patterns for the same handle value.

**Error code 0x90 (144):** On `ContentBlockHeader` failure, the final error exit path at `sub_14E84D0` (near `0x3F2D502`) emits error code 0x90 (144). This is a useful diagnostic marker during the trace.

**Note on finding vtable[832] in x64dbg:** the vtable is resolved at runtime via
`mov rax,[rcx]; call qword ptr [rax+832*8]` (0x832*8 = 0x1A00). In IDA, the target is an indirect
call — find it by looking at the call site in `sub_3F2C340` (the `!bIsChannelActor → read sub-object
reference` path) and read the call target from the vtable of the object in `rcx` at that point.

## 3. Procedure

### 3.1 Environment

1. Build + run `Aoc.Server` with `AOC_SPAWN_REPLAY=1` (full 29,010-packet stream).
2. Launch the real `AOCClient.exe`; let it reach the game world (replay delivers the captured
   spawn). Confirm via `ClientLogs/AOC.log`: `SetChannelActor (ChIndex: 3): Actor: AoCPlayerControllerBP_C`
   and NO `SubObj: Null` / `ContentBlockFail`.
3. Attach x64dbg to `AOCClient-Win64-Shipping.exe`.

### 3.2 Breakpoints (all in the client EXE)

> VERIFIED SET (2026-08-03) — these six log-only (`breakif(0)`) breakpoints produced coherent
> output across a 15,685-batch trace; exact RVAs + log expressions in `Debugging/x64_breakpoints.csv`.
> Rebase each RVA by `runtime_base + rva` at attach time.

| RVA | Log (reader fields) | Purpose |
|-----|---------------------|---------|
| `0x3F2DA40` | `reader={d:rdx} pos total buf` | `ReadContentBlockPayload` entry — every V3 block |
| `0x3F2DC35` | `numBits={d:r8d} reader={d:rdx}` | SIP `NumPayloadBits` carve site |
| `0x3F2DC9D` | `pos total obj={p:r13}` (r12=a5) | `ReadFieldHeaderAndPayload` reader |
| `0x3F2F820` | `reader={d:rdx} pos total err` | `ProcessContentBlock` apply |
| `0x0991C93` | `Ch Seq Pos` | bunch header |
| `0x44E6570` | `idx cnt` (32-bit) | `ActorRootMainLoop` recursive walk |

Argument note: the `FBitReader` is **not always `rcx`** — `rdx` (a2) for `ReadContentBlockPayload`
and `ProcessContentBlock`; the **5th stack arg (a5→r12)** for `ReadFieldHeaderAndPayload`;
32-bit idx/cnt fields for `ActorRootMainLoop`.

> STILL-OPEN (not yet traced): the **vtable[832]/SerializeObject call site inside `sub_3F2C340`**
> — the original objective. Add a breakpoint at that indirect call and log
> `rcx` (package map), the NetGUID read, and the resolved `UObject*` return (see §3.3).

Then add a conditional/logging breakpoint on the **vtable[832] call site** (SerializeObject).
Find the address first (see 2). At minimum, break on the indirect call in `sub_3F2C340` and log:
`rcx` (the `UPackageMapClient`/channel), the bytes at `r8`/the bit-reader position, and the return value.

### 3.3 At each hit, capture

For `sub_3F2C340` (ReadSingleContentBlock) — THE critical frame:

| Register/field | What to record |
|----------------|----------------|
| `a1` (RCX) | the channel / `UActorChannel` |
| `a2` (RDX) | the `FNetBitReader` (bunch) |
| `[a2]` error flag | `a2[41] & 2` — set → error exit at `loc_3F2C3F8` |
| First two bits read | `bHasContent` (bit 0), `bIsChannelActor` (bit 1) |
| The vtable[832] call target + return | NetGUID value read; whether the returned UObject is NULL |
| `a4` output | `bHasRepLayoutExport` flag |

For the vtable[832]/SerializeObject call site specifically:

1. Log `rcx` = the object whose vtable slot 832 is being called (expect `UPackageMapClient`).
2. Log the second/third args — the bit-reader and any NetGUID out-param.
3. **Single-step INTO the call**, then log:
   - the class name of the package map (`GetClass()` of `rcx`)
   - the NetGUID being read (the 64-bit value after `SerializeIntPacked64`)
   - the return value (the resolved `UObject*`)
4. If the return is NULL, record the exact branch/exit — this is the "SubObj: Null" decision.

### 3.4 Two-run comparison (the deliverable of this trace)

Run the SAME breakpoint set twice:

1. **Replay run (`AOC_SPAWN_REPLAY=1`)** — the control. Capture the sequence of
   `(bHasContent, bIsChannelActor, vtable[832] target, NetGUID read, resolved UObject)`
   for every content block on channel 3.
2. **Synthetic run (`AOC_SPAWN_REPLAY` unset)** — the failure. Capture the same tuple.

The delta at the vtable[832] call (NetGUID value, return NULL vs non-NULL, which code path the
package map takes) is the binary-verified answer to: "what registration does the synthetic
generator lack?"

## 4. What to look for (hypotheses to confirm/refute)

- [HYPOTHESIS] The real capture's dynamic sub-object NetGUIDs (e.g. the GlobalGMCommands
  sub-object, classObjId 485698175673737329) were **assigned by the real server** via
  `NMT_NetGuidAssign` / `PackageMapExporter` and are present in the replay stream *before* the
  actor-open bunch that references them. The synthetic generator's NetGUIDs (allocated via
  `NetGuidAllocator` stride-2 player blocks) are NOT pre-registered in the client's package map —
  so `SerializeObject` reads a NetGUID it has never seen and returns NULL.
- [HYPOTHESIS] The client's `SerializeObject` path for an unknown NetGUID logs
  "Unresolved ... GUID" (mirroring the documented `SerializeNewActor. Unresolved Archetype GUID`)
  and then fails — the same class of bug as the PME=1 regression, but on the sub-object path.
- [CONFIRMED from docs] `ReadSingleContentBlock` reads `bIsBlock` bit 0; if 0 → sub-object ref,
  bit 1 `bHasSubObj` → channel actor, else vtable[832] dynamic NetGUID. So a "SubObj: Null"
  means the vtable[832] path returned NULL for a dynamic sub-object NetGUID.

## 5. Success criteria

- [ ] Full read-side call chain confirmed on the replay run: `sub_3F2DA40 → sub_3F2C340 →
      vtable[832]` yields a non-NULL resolved UObject for the GlobalGMCommands block.
- [ ] The vtable[832] return-value / NetGUID tuple logged for both runs.
- [ ] A concrete binary-verified difference identified (either the NetGUID value, the
      package-map lookup path, or the pre-registration requirement).
- [ ] If the difference is pre-registration: the exact `NMT_NetGuidAssign` (or export) that the
      synthetic path must emit is identified, with the byte layout confirmed from the replay stream.

## 6. Notes / risks

- **UE4SS TLS-callback interference**: the working UE4SS signatures require the proxy-DLL
  injection. If x64dbg breakpoints are destabilized by UE4SS's VEH TLS callbacks
  (documented in `IDA_Functions_And_Offsets.md`), run this trace WITHOUT UE4SS attached and
  use static address rebasing (`runtime_base` from the x64dbg Modules view) instead.
- **ASLR**: all addresses are RVAs. Rebase at attach time; do not use hard-coded runtime VAs
  from older sessions.
- **Bit-reader position**: the vtable[832] call reads from the `FNetBitReader`. Log `rdx`/the
  bit position (`[reader].PosBits`) before AND after the call — a zero-bit advance is itself a
  symptom of a bad prefix.

## 7. Results (2026-08-03 — replay-mode trace, live client)

The corrected log breakpoint set (§3.2, in `Debugging/x64_breakpoints.csv`) was run over a live
replay-mode capture. Outcome:

- **15,685 / 15,685 content-block batches closed exactly to the bit.** For every batch,
  `Σ (block header + SIP NumPayloadBits + payload)` == the batch reader's `TotalBits`. Individual
  examples: a 7094-bit batch closed at exactly 7094; a 3550-bit batch at exactly 3550.
- **Model confirmed at runtime:** every `[0x]` block reads `SIP(NumPayloadBits)` then carves a
  payload sub-reader (`ApplyContentBlock.total == NumPayloadBits`); `ReadFieldHeaderAndPayload`
  consumes `pos` 0→total. `[01]` header = `2 + (8|16)`; `[00]` header = `2 + variable + (8|16)`.
- **No parse errors:** the FBitReader error byte (`+0x29`, bit 0x02) was never set across the
  whole capture — the replay stream is consumed cleanly.
- **`sub_44E6570` identified:** `ActorRootMainLoop` is a **recursive** RepLayout tree walk whose
  `a2` is an `idx/cnt` struct with **32-bit** fields at `+0x18`/`+0x1C` (idx starts at 0; cnt =
  per-node element count, e.g. 4/38/70/293). It is not an FBitReader.
- **Still open (original objective):** the vtable[832]/SerializeObject return value for the
  synthetic GlobalGMCommands sub-object was NOT traced. The parse-path mechanics are now verified,
  but the "SubObj: Null" root cause (NetGUID pre-registration vs format) still needs the
  §3.3 single-step of the vtable[832] call on the synthetic run.

### Tension flagged for follow-up — RESOLVED (2026-08-13)

The runtime proves every `[0x]` block has a trailing SIP `NumPayloadBits`. This conflicts with
`V3_Spawn_Wire_Format.md` §VERIFIED CORRECTION ("No block-level SIP exists in ANY verified block
(0–10)", from the 2026-07-30 fixture walk). That fixture's `[0][0]` "13-bit stub" blocks should be
re-walked with the runtime grammar to determine whether they carry `SIP(0)` payloads — relevant
to `ContentBlockFail` since the generator was built to emit no trailing block SIP.

**Resolution:** the tension is closed in favor of the runtime. The "no block-level SIP" claim was
the 2026-07-30 fixture walk (a misparse of the caller-level SIP — the 13-bit "stubs" came from
the spawn-info-tail misalignment; see `wire/V3_Spawn_Wire_Format.md` §Superseded). The 2026-08-03
live x64dbg parse (15,685/15,685 content-block batches) confirms the runtime grammar: every
normal `[0x]` block reads `SIP(NumPayloadBits)` at the caller, with the only no-SIP paths being
the IDA `*a3==1` dynamic-creation branch (dead in practice) and the `bObjectDeleted` destroy
path. Owner of record: `wire/ReplicationGrammar.md` §2.2.
