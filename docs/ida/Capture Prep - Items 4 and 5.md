# Capture Prep — Items 4 and 5

Prepared during Phase 5 item 6 (2026-09-22, IDA session 1680ff11 on
`AOCClient-Win64-Shipping.exe`, PE base `0x140000000`). These are the client-side function
anchors for the x64dbg capture sessions that close Phase 5 items 4 and 5. All addresses are
image RVAs (VA = `0x140000000` + RVA; rebase by adding `new_base − 0x140000000` at runtime).

## Item 4 — ServerMove full C→S layout (movement capture)

The capture: a live run with the client actually moving in-world, tracing the client's SEND
path. Only the 36-bit timestamp is ground-truthed today (the heuristic-derived layout in
`wire/CS_Gameplay_Wire_Format.md` still has the ServerMove section unverified end-to-end).

| Anchor | RVA | Role | Evidence |
|---|---|---|---|
| `sub_5E9B8C0` | 0x5E9B8C0 | the sole CALLER of CallServerMovePacked — the movement component's send entry (breakpoint here first) | func_profile callers (2026-09-22) |
| `sub_3DCD0E0` | 0x3DCD0E0 | **CallServerMovePacked** — the ServerMove send path (the "CallServerMovePacked: Failed to find a NetConnection/PackageMap..." string at 0xA832BF0 + the `ServerMovePacked` FName entry 0xA832BC8) | string + FName xrefs + decompile (2026-09-22/23) |
| `0x3DCD1F1` | 0x3DCD1F1 | **postV16** — `test al,al` right after the validity gate (`call [rax+0x10]` at 0x3DCD1EE); logs the writer state post-gate (the write-site disambiguator) | disasm (2026-09-23) |
| `0x3DCD23B` | 0x3DCD23B | **the payload memcpy call** — the packed ServerMove payload is FINAL here (rdx = the source buffer) | disasm (2026-09-23) |
| `sub_3D67750` | 0x3D67750 | the send call `(conn, scratch)` after the memcpy; other callers unverified — may fire for non-ServerMove sends | disasm (2026-09-23) |
| `sub_14F3040` | 0x14F3040 | CallServerMovePacked callee (candidate bunch/serializer helper) | func_profile callees |
| `sub_18975A0` | 0x18975A0 | CallServerMovePacked callee | func_profile callees |
| `sub_1D32D00` | 0x1D32D00 | CallServerMovePacked callee | func_profile callees |
| `sub_3E03300` | 0x3E03300 | CallServerMovePacked callee | func_profile callees |
| `sub_3D67750` | 0x3D67750 | CallServerMovePacked callee | func_profile callees |
| `sub_3E4FD00` | 0x3E4FD00 | CallServerMovePacked callee | func_profile callees |
| `sub_1D33680` | 0x1D33680 | CallServerMovePacked callee | func_profile callees |

Supporting strings (`.rdata`): `CharacterServerMovePackedBits` (0xA61C750, 0xA623B30 —
the packed-bits struct name), `ServerMovePacked` (0xA800E10/0xA801000), `ServerMove`
(0xA7FE818/0xA7FED20), `ServerMoveDual`/`ServerMoveDualNoBase`/`ServerMoveDualHybridRootMotion`
(+`_Validate` variants — the RPC registration set), `NumServerMoves`/`NumServerMoveCorrections`
(0xA81C5B8/0xA81C600), `net.NetServerMoveTimestampExpiredWarningThreshold` (0xA81E390).

### Decompile findings (2026-09-23, session 78cc4e96)

`sub_3DCD0E0` (CallServerMovePacked) — full decompile + disasm; `a1 = rcx → rbx` (the movement
component). The send path, in order:

1. `sub_14F3040(stack, comp+0x990)` — writer-adjacent init (identity unverified).
2. `vtable+0x650` on `*(comp+0x1E8)` = `AActor::GetNetConnection` → the connection; `conn+0x88`
   = the packagemap (the SAME offset as ProcessBunch's `*(*(ch+72)+136)`), cached at
   `comp+0xA48`.
3. `sub_1D32D00(out, comp+0x990, 0, scratch, "CallServerMovePacked")` — the RPC dispatch.
4. The validity gate: `vtable+0x10` on `*(comp+0x988)` with `(helper, comp, writer,
   packagemap)` → success byte, then `(comp+0x9B9 & 2)` — either failing → the "Failed to
   seriali..." error path (off_A832CA0; the "Failed to find a NetConnection/PackageMap..."
   path is off_A832BC8).
5. **The payload**: `memcpy(scratch, *(comp+0xA20), ((*(comp+0xA30))+7) >> 3)` at **0x3DCD23B**
   — then `sub_3D67750(conn, scratch)` (the send) + `sub_3E4FD00(comp)` (post-send).

**comp+0x990 is an EMBEDDED FBitWriter with the FBitReader-identical layout**: buf @ +0x90
(= 0xA20), TotalBits @ +0xA0 (= 0xA30), Pos @ +0xA8 (= 0xA38). The packed ServerMove payload =
pointer `*(comp+0xA20)`, bit count `*(comp+0xA30)`. WHO writes the moves into the writer is not
pinned (the vtable+0x10 call is the prime suspect — serialize-or-validate; the capture
disambiguates: fresh-at-entry = written before sub_5E9B8C0, changed-by-postV16 = written
inside CallServerMovePacked).

### Capture recipe (the generated breakpoint set)

**`Debugging/x64_bp_setup_v5.dd64`** — 5 log-only BPs, generated from
`Debugging/x64_breakpoints.csv` by `python Tools/x64dbg/gen_bp_setup.py` (the addresses are
module-relative — no rebasing; every entry carries the user-standard pair
`breakCondition "0"` + `silent false`; OldBytes re-verified against the on-disk exe
2026-09-23):

| BP | RVA | Logs |
|---|---|---|
| SM send entry | 0x5E9B8C0 | `Comp`, `Actor` (comp+0x1E8), the writer state `Buf`/`WBits` at entry |
| SM packed entry | 0x3DCD0E0 | `Comp`, the writer state at entry |
| SM postV16 | 0x3DCD1F1 | the writer state AFTER the validity gate |
| SM payload | 0x3DCD23B | `Buf` (rdx = the memcpy source), `Bits` (comp+0xA30), `Pm` (comp+0xA48) |
| SM send | 0x3D67750 | `Conn`, the outgoing scratch pointer |

Procedure (aligns with `docs/RUNBOOK-trace-capture.md`): attach x64dbg to the client; load the
v5 database via the breakpoint-database dialog; move the old trace aside / truncate the
TraceExecLogger target (it APPENDS); move in-world (walk/run/jump — each movement tick fires
the chain; the chain only runs while the client has an active pawn). **The live game is NOT a
target — the official servers are shut down (the reason the emulator exists); every capture
runs against the local emulator in replay mode.** THE CAPTURE: at each `=== SM payload ===`
hit, the writer state (Buf/Bits) is logged; the payload BYTES come from the emulator side (see
the results below). The layout's oracle = the decode of those bytes against
`wire/CS_Gameplay_Wire_Format.md`'s ServerMove section (only the 36-bit timestamp is
ground-truthed today).

## Capture results (2026-09-24 run, v5 set, emulator replay mode)

The trace: `ClientLogs/x64dbg_TraceExecLogger.txt` (235 MB). **The ServerMove chain fired
1664× — the client's pawn was ALIVE and ticking against the emulator** (the movement component
sends only for a possessed autonomous-proxy pawn; movement started 16:44:57.611Z, 10.6 s after
`XClient_PlayCharacter` at 16:44:47). A P5 milestone signal in its own right.

- **Chain order, strictly per tick** (1664 units, zero interleaving): send entry → packed
  entry → postV16 → payload → send.
- **The write site is RESOLVED**: unit 0 shows Buf=0/WBits=0 at both entries, then postV16
  sees Buf=<heap> WBits=0x171 (= 369 bits) — the `vtable+0x10` call on `*(comp+0x988)` (the
  validity gate) ALLOCATES the writer buffer and serializes the moves. It is
  serialize-or-fail, not a check. All 1663 steady-state units show entry WBits == the
  previous unit's payload Bits (the embedded writer retains the last frame's data at entry).
- **Payload sizes** (x64dbg `{d:}` prints DECIMAL — an earlier hex reading of these numbers was
  wrong): 29 distinct values, **171..701 bits, mode 355 (888 hits)** — varying real move
  content (multi-move batching).
- **Two buffer addresses** across the run (1490/174 hits) — the embedded writer's TArray
  reallocated once when a larger batch needed room. `Pm` (packagemap) and the Actor pointer
  stable all run; `Out` = the static scratch (runtime base 0x7FF6F95F0000 + 0xD2711D0).
- Label fix from the values: `comp+0x1E8` is the object whose vtable+0x650 yields the
  connection (GetNetConnection) — the same pointer is passed to `sub_3D67750` as arg0, so the
  send takes the actor, not the connection; the Actor/Conn log fields are the same object.

### Emulator-side capture (2026-09-24 later run, AOC_RPC_HUNT=1, no debugger)

`Debugging/output/live_rpc_hunt_20260924_102920.log`: 663 bunches — **629 on ch19**, 34 on ch3
(9 of them tiny 25..29-bit keepalive-ish). **ch19 = the ServerMove channel —
PROVEN by the size law**: every matched ch19 bunch size = a trace param size + exactly 59 bits
(171→230, 179→238, 323→382, 355→414, 406→465, 457→516, 685→744; the +59 law covers 1431 of the
1664 trace payloads — the misses are sizes this run didn't produce). The 59-bit constant =
the RPC dispatch frame INSIDE the bunch data; the rest = the packed ServerMove params verbatim.
The minimal 230-bit bunch (×156) = 171+59 = the single standing move — the same shape the
legacy `BunchScanner.DetectServerMove` 230-bit heuristic keyed on (and why that heuristic
existed). Structure seen in the bytes: a varying ~8-byte head (the RPC frame + the timestamp
start), then a shared constant run `82EB0CD6B50DD3AC53748501`, then per-bunch content — the
item-4 decode (the 59-bit frame grammar + the param layout) is now fully offline-derivable
from these bytes; no further capture is required for item 4.

**Still missing: the payload BYTES.** The trace logs pointers/sizes only. The emulator-side
path already exists: arm **`AOC_RPC_HUNT=1`** on the next run — the C→S receive path extracts
every bunch into `Debugging/output/live_rpc_hunt_<ts>.log` as
`ch=… seq=… open=… bits=… hex=…` (per-bunch payload hex, no cap). Correlate per tick (the
bunch bit count vs the trace's payload Bits), then decode. The unreliable-branch channel
filter was WIDENED 2026-09-24 (was unreliable-ch3-only): UE channel indices are symmetric, so
the packed ServerMove bunches ride the pawn's actor channel — the index the server assigned at
spawn (ch78/90/94/111 in the recorded capture), not ch3 — and the widened log answers the true
channel in the same run. `AOC_DUMP_CS` is capped at the first 30 packets — useless for the
movement phase.

## Item 5 — FastArray delta writer (array-mutation capture)

The capture: a live run while a FastArray-serialized array mutates, capturing the client's
RECEIVE path (the v4 set) — the inversion source for the C# `FastArrayDeltaWriter`. The
writer is currently absent (the M3 chat envelope writer is closed; the FastArray delta
underneath is not built).

| Anchor | RVA | Role | Evidence |
|---|---|---|---|
| `sub_5C54C90` | 0x5C54C90 | **a class CONSTRUCTOR** (8 delta-state inits + the FFastArray warning ×8) — construction-time, NOT the delta path | decompile (2026-09-23); was "the heaviest FName user" (2026-09-22) |
| `sub_5EDAED0` | 0x5EDAED0 | **a class CONSTRUCTOR** (5 delta-state inits + delegate registrations + the "Editor" FString) — construction-time | decompile (2026-09-23) |
| `sub_1D32650` | 0x1D32650 | **the shared delta-state INIT** — a 257-byte constructor (three {dword=128, dword=-1} sub-blocks + a variant + +256=2), called from every ctor below — NOT the delta send path | decompile (2026-09-23); was "the delta core / inversion target" — RETIRED |
| `sub_61070A0` | 0x61070A0 | **a class CONSTRUCTOR** (9 delta-state inits) — construction-time | decompile (2026-09-23) |
| `sub_6553900` | 0x6553900 | **a class CONSTRUCTOR** (8 delta-state inits) — construction-time | decompile (2026-09-23) |
| `sub_612B960` | 0x612B960 | the caller of sub_5C54C90 | func_profile callers |
| `sub_6181C20` / `sub_61820B0` | 0x6181C20 / 0x61820B0 | FastArray methods (2 refs / 1 ref) | FName xrefs |
| `sub_6BF2AB0` / `sub_6BF31C0` | 0x6BF2AB0 / 0x6BF31C0 | FastArray methods (2 refs / 1 ref) | FName xrefs |
| `sub_33D72D0` | 0x33D72D0 | FastArray method (1 ref) | FName xrefs |

Supporting strings: `FFastArraySerializer::SetDeltaSerializationEnabled - Called after array
has been serialized. Ignoring` (0x9F5DEE0 — the only FFastArraySerializer string; its FName
entry 0x9F5DEC0 has 66 referencing functions, listed via xrefs_to).

**CORRECTED 2026-09-23 (decompiles, session 78cc4e96) — every anchor above is
construction-time, not the delta path.** `sub_1D32650` is the shared delta/changelist-state
INIT (a 257-byte constructor: three {dword=128, dword=-1} sub-blocks + a variant block +
+256=2), called from every class ctor in the table — NOT the delta serialization.
`sub_5C54C90` / `sub_5EDAED0` / `sub_61070A0` / `sub_6553900` are class constructors (8 / 5 /
9 / 8 delta-state inits). A chat send produces **zero hits** on all of them. The original
"the shared delta core — the item-5 writer's inversion target" claim is RETIRED.

The item-5 wire capture therefore uses the **v4 RECEIVE set** (`Debugging/x64_bp_setup_v4.dd64`,
already generated): the RCP / Block payload / FieldHeader / ApplyContentBlock anchors fire on
every incoming bunch including array deltas. Drive an S→C array delta (the replay corpus's
actor updates carry them, or a live array mutation once the emulator sends arrays) and the v4
trace captures the client's decode — the inversion source for the C# FastArrayDeltaWriter
(the writer is absent; the M3 chat envelope writer is closed, and the chat envelope ≠ the
FastArray delta). The ctor anchors remain useful OFFLINE for the delta-state model (the
257-byte init pattern gives the state struct's field offsets); the delta-state SEMANTICS are
item-5 work. The writer's oracle = BitDiff against the captured delta bytes (the M3 pattern).

## Move-record decode (item 4 follow-up) — send-chain resolution 2026-09-24

Static session result (ID 32733087): the record serializer's INDIRECTION is fully pinned;
the container class itself is runtime-resolved only.

- `sub_5E9B8C0` → `sub_3DCD0E0` (CallServerMovePacked, a1 = the movement component):
  1. `container = *(comp+0x988)`; `container->vtable[1]()` = the per-send reset (0x3DCD104).
  2. The embedded FBitWriter = comp+0x990 (FBitReader-identical layout: buf comp+0xA20,
     TotalBits comp+0xA30, Pos comp+0xA38); `sub_14F3040` = the rewind.
  3. `sub_1D32D00(..., "CallServerMovePacked")` = the RPC prelude — the fork's command-tree
     mirror writes the 59-bit frame HERE (before the serializer).
  4. **The record serializer = `container->vtable[2](container, comp, &writer, *(comp+0xA48))`**
     at 0x3DCD1FC (the packagemap = the 4th arg). Returns bool — serialize-or-fail; the
     failure logs via off_A832CA0.
  5. Success → memcpy `(TotalBits+7)>>3` bytes from comp+0xA20 into the
     FCharacterServerMovePackedBits param (sub_3E03300-inited global unk_D2711D0) →
     `sub_3D67750` (the send) → `sub_3E4FD00` (a post-send flag OR-in at +10344).
- `sub_3DCD390` = `FSavedMove_Character::CanCombineWith` (fork subclass) — the saved-move
  field map for naming the record fields: flags byte +0x10 (bits 3/4/5), timestamp float
  +0x18, second float +0x1C, floats +0x20/+0x24, dwords +0x28/+0x2C, a 3x-double location
  +0x60..0x70, floor doubles +0x1C0/+0x1D0, movement-base weak ptr +0x1E8 (+0x1F0), base
  slots +0x200/+0x2E8, doubles +0x210..0x238, direction 3x-double +0x348..0x358, and cvar
  thresholds +0x440/+0x444. Virtual at vtable+80 (a bool).
- Container-class identification is BLOCKED statically: no reflected class in the SDK (the
  container = non-UObject C++), the comp+0x988 assignment is runtime-class-driven (the
  byte-pattern sweep of all 56 `mov [reg+0x988]` ModRM forms found only null-inits and
  teardowns), and the UFunction/FName chains dead-end at the send-side lookup.
- **Unblock = the `SM container` probe now in Debugging/x64_bp_setup_v6.dd64** (the same
  load as the item-5 FA walk set): sub_3DCD0E0 entry logs
  `Container={p:[rcx+0x988]} Vtbl={p:[[rcx+0x988]]} Slot2={p:[[[rcx+0x988]]+0x10]}` —
  Slot2 prints the serializer's address directly; one decompile of it next session = the
  record grammar (MR.2-4 of the move-record plan then proceed offline).

## Move-record decode — RESOLVED (2026-09-25, the v6 capture + sessions b3362004/1d29c613)

The v6 `SM container` probe delivered (28 hits): Container = comp+0x1390 (embedded, comp+5008),
Vtbl RVA 0xB110928, serializer Slot2 = **RVA 0x3DFC5B0**; run base 0x7FF676A60000 derived offline
(the vtbl-vs-slot2 delta + a one-match .rdata scan). The full grammar is now decompile-verified
field-by-field and lands **627/628 bit-exact** into the typed C# model
(`src/Aoc.GameServer/Wire/ServerMovePayload.cs`; the oracle = `ServerMoveCaptureDecodeTests` 8/8):

- **Container (sub_3DFC5B0, vtable slot 2 at 0x3DCD1EE):** `[rec0][I0 = SerializeInt(m0,16) = 4b]
  [f8 = container[8]&1][if container[8] != 0: [f9 = container[9]][rec1][I1 = SerializeInt(m1, 16|8)]]
  [f10 = container[10]&1][if container[10] != 0: [rec2][I2 = SerializeInt(m2,16)]][f11]` — the
  gate tests the WHOLE byte while one bit hits the wire (a1[8] = 2 ⇒ rec1 behind a 0 wire bit).
  The capture: 161 singles / 460 Sticky + 6 Direct two-move / 5 Direct three-move.
- **Record (sub_3DFC1C0, move-data vtable off_A82EA70 slot 2):** `[u32 ts = raw f32 bits][accel
  vec scale 10][loc vec scale 100][rot: 3x([1b nonzero][u16 if nonzero])][flags: 1b->u8 default 0]
  [base: 1b->package-map objref][bone: 1b->FName][byte2: 1b->u8 default 1]`. All three buffered
  moves share the vtable (the element ctor sub_3DB6280); the base/bone fields never occur in the
  capture (their earlier readings were truncated-grammar artifacts) — the objref/FName value
  formats stay untested.
- **Vector (sub_1D31C60, the <23||==26 fallback):** `[SerializeInt(h,128) = 7b][3 x w-bit
  two's-complement ints]`, w = h&63 (msb(|int|)+2, 1 when all zero), h = w | (precision<<6);
  h=64/h=0 = the untested raw edge paths (the 171-bit first-send anomaly = the one h=0 row).
  The write/read twins = sub_1D4A150 / sub_1D44A60->sub_1D30010.
- **Per-record accel flag:** SerializeInt(m,16) = 4b after EVERY record (3b for a Sticky pending);
  m = 1 iff that record's accel != 0 (two outliers = pre-quantization saved-move accel).
- **SInt law (sub_14F5520):** LSB-first; width = min k with 2^k + value >= max.
- rec1/rec2 re-send earlier buffered moves verbatim; rec1 = the previous SENT move (the hunt log
  drops packets, so the previous logged row usually lags).

Remaining residuals: the 41-bit HeaderA/HeaderB per-field attribution; the 171-bit anomaly's
frame (433/16/12, pinned in the anomaly test); the base/bone value formats (untested). See the
wire doc's record-grammar table for the full IDA-addressed summary.

## Element-grammar capture prep (2026-09-26, the v7 set — user-approved fallback)

The static routes for the FFastArray element grammar are EXHAUSTED: the element's NetSerialize =
the generic reflection path (the StatInt32InstRep CppStructOps vtable off_B5C9310 slots 5/6/10 =
0x131C380 = a `return 0` HasX stub ⇒ HasNetSerializer false; slots 0/7/8 = the vtable ctor +
3-arg thunks wrapping the stub — NOT a custom NetSerialize), and every keyed-Record stride model
(96–128 bits, u32/LSB-SIP/MSB-SIP keys) passes the Record-invariant + key-uniqueness constraints
6/6 — the constraints are too weak to discriminate. The fresh walker decompile (sub_44E6570,
2026-09-26) pins the element parse:

- The node loop's next-key match falls into the ARRAY-ELEMENT RECURSION: the element count =
  the command entry's +8 dword, the element stride = the entry's +10 u16, the element base =
  the state root + stride*idx (v20/v21), and the recursion = `sub_44E6570(a1, &v46)` per element.
- Each element's own walk = `[u16 key (2-BYTE direct read or vtable+384)][leaf sub_44E6B90 /
  state sub_44E0900][SIP → next-key at a1+144][if *(BYTE*)a1: a conditional 4-byte read with the
  0xAB8B4D1D default]`.
- The walker's `Key=` BP value = the WIRE-READ next-node key (a1+0x90 = a1+144); the v6 trace's
  walker lines = every node INCLUDING the element recursions.

**Debugging/x64_bp_setup_v7.dd64 (8 log-only BPs):** the walker's interior read sites
(`FA key read` 0x44E668F = the u16 fast-read site, `FA i32 read` 0x44E6773 + `FA i32 read B`
0x44E6920 = the conditional 4-byte read sites, logging the value from [rsp+0x150] + the reader
Pos from [rcx+0xA8]) + the v6 set (FA state 0x44E0900 with the record dump R0=[rdx]/R1=[rdx+8],
FA walker 0x44E6570, FA prelude 0x44E4A40, FA init 0x44C9F00, SM container 0x3DCD0E0).

**RUN RECIPE (the user's console):** truncate/move the old x64dbg_TraceExecLogger.txt FIRST (the
logger APPENDS); load Debugging/x64_bp_setup_v7.dd64 before the replay stream reaches the parser;
run with `SPAWN_REPLAY TRUE` + `AOC_RPC_HUNT TRUE` (space-separated CLI args after `--`) so the
server-side per-bunch ch/seq/hex log correlates the trace groups to the carved
StatInt32InstRep fixtures. What settles the element grammar: the `FA key read` sequence per
delta (the element keys in parse order), the `FA i32 read` values (the element Values), and the
FA state's record dumps (the element semantics + the state record stride).

### v7 run result + the corrected v9 set (2026-09-26)

The v7 run (121k lines): the walk machinery FIRED (walker ×9866, state ×1758, prelude ×4060,
init ×4093) but the three walker-interior BPs (`FA key read` 0x44E668F, `FA i32 read` 0x44E6773,
`FA i32 read B` 0x44E6920) = **ZERO fires** — they sit in the FAST-path branches (the
cursor-advance direct reads) which are NEVER taken in this workload; the walker's reads ALL go
through the common slow path = the **vtable+384 indirect call**. Raw-byte disassembly pinned the
exact structure (run base-independent, RVA = constant):

- u16 key:  `call [rax+180h]` @0x44E66AC (2 bytes), the flag-set twin `call sub_14E7250` @0x44E66B4,
  **the JOIN @0x44E66B9** (`mov rdx,[rbx]`) = post-read, the value in v56 = [rsp+0x148].
- 4-byte:   `call [rax+180h]` @0x44E678C (4 bytes), twin `call sub_14E72C0` @0x44E6794,
  **the JOIN @0x44E6799** (`mov eax,[rbp+7F]` = v58) = post-read, the value in v57 = [rsp+0x150].
- LABEL_34: `call [rax+180h]` @0x44E6939, twin @0x44E6941, **the JOIN @0x44E6946**, value
  [rsp+0x150]. The next-key update = `mov [r14+90h], ax` @0x44E679C (the walker's a1 = r14).

ALSO: the v7 set accidentally DROPPED the `FA leaf` BP (0x44E6B90 — absent from the v7 census);
restored in v9.

**Debugging/x64_bp_setup_v9.dd64 (10 log-only BPs):** `FA key read` @0x44E66B9 (post-read join,
Key=[rsp+0x148]), `FA i32 read` @0x44E6799 (Val=[rsp+0x150] + Key=[rsp+0x158]), `FA i32 read B`
@0x44E6946, `FA nextkey` @0x44E679C (the per-node next-key update), `FA leaf` @0x44E6B90, the
state @0x44E0900 (U16 + the record dump R0/R1), `FA walker` @0x44E6570 (Key/Cnt), `FA prelude`
@0x44E4A40, `FA init` @0x44C9F00, `SM container` @0x3DCD0E0. Same run recipe as v7 (truncate the
logger FIRST; SPAWN_REPLAY TRUE + AOC_RPC_HUNT TRUE after `--`). The v8 .dd64 (the flag-set
twin call sites @0x44E66B4/0x44E6794/0x44E6941) = superseded — the flag-set branch is likely
also cold (the flag = reader+42 bit 0); the JOINS cover both branches anyway.

## Item-5 architecture CRACKED (2026-09-26, sessions fa_leaf_1..5 — the leaf/state/walker decompiles)

The v9 trace + full decompiles settled the whole receive pipeline. The earlier claims in the
v7/v9 sections are corrected here (they were written before the leaf decompile):

- **sub_44E6B90 (the "FA leaf") has NO wire reads** — it is the per-property COMPARE/COPY:
  shadow vs received buffers by type code (`*(_BYTE*)(v19+28)`: 4=float, 5/9=i32,
  6/0x15=byte, 7/0x14=i64, 8=objref (vtable+512), 0xA-0x12=3×double, 0xC/0xE/0xF/0x13=custom
  sub_44BEA40-family, **0x19=FastArray** — hash-lookup in a14 then element iteration via
  `sub_44CF190` (also no wire reads; called from the 0xa38/0xb98 compare/copy family)). The
  conditional 4-byte custom value (0xAB8B4D1D) is read at the leaf's end via `sub_44C6A00`
  ONLY when a11 is set (the prelude's bit).
- **sub_44E0900 (the "FA state") = the keyed APPLY** — hash-lookup, count check
  (`a3[2] != a1`), copy a3→a2 (memcpy if flag 0x40000000 else vtable+240), marks changed;
  calls `sub_447F8F0` (the per-property value serializer) with the handle. No wire reads.
- **The 305/305 key-read↔state agreement in the v9 trace was CIRCULAR** — the walker passes
  the u16 it read as the apply's first arg, so the logged values must agree. The trace's
  0x4457 constant high 16 = stack pad, not semantic.
- **The prelude sub_44E4A40 is the wire-side entry**: reads **1 bit** from the bunch reader
  (a6: +144 buffer / +160 limit / +168 pos — the FBitReader layout) → the walk-context gate
  byte; the **initial next-key via vtable slot 408**; a conditional 4-byte read gated on that
  bit; then the walker. **TWO paths**: the object's +240 bit0 (the custom-data flag) routes to
  `sub_44E5420` → **sub_44E55B0 = the CHANGELIST READER**; otherwise the walker
  (sub_44E6570, also driven by sub_44D5530).
- **The walker sub_44E6570** walks the command tree (32-byte entries: +28 = property type
  code, +22 = command index u16, +10 = child-element stride u16, +8 = last-descendant u16),
  processing only nodes matching the bookmarked next-key (a1+144). Internal (type 0): u16
  handle → keyed apply → slot-408 next-key → child recursion. Leaf (type ≠ 0): the
  compare/copy + the slot-408 next-key read.
- **The changelist reader sub_44E55B0** (also called from sub_44D5530/sub_44E4D20/sub_44E5420
  and the recursion): main loop = **[SIP handle][SIP subLen] pairs, handle 0 = terminator**;
  creates a **sub-reader** (`sub_14F3CC0`, an FBitReader 184B — the SAME helper the bunch
  header parser sub_4230D50 and the reassembly core sub_3F32E00 use ⇒ the sub-reader spans
  subLen **bits**) over the property's data. Internal node: **[SIP count]** (checked vs the
  buffer) + **[SIP elementIndex 1-based, 0=end]** loop → recurse per element (child range
  [a5+1, entry+8−1], element buffer = base + stride×idx). Leaf node: the compare/copy with
  a11=0 (no conditional read).

**The read primitives (IDA-confirmed):**

- **`sub_14F5750` = the SIP read** — the EXACT inverse of our C# `Ue5BitWriter.WriteSip`:
  payload = `(byte>>1)&0x7F` accumulated LSB-first 7 bits per byte, **continuation = byte
  bit 0**, max 5 bytes (35 bits). Vtable slot 51 (= +408) = a wrapper around this SIP read —
  the "slot-51 reads" in the reader chain. Slot 48 (= +384) = the generic Serialize read.
- **`sub_14E7250` = the byte-swapped u16 read**: 2 bytes via slot 48 + `ROR2(x,8)` —
  **big-endian on the wire** (sub_14E72C0 = the 4-byte twin).
- The FInBunch vtable off_A8A13A8 is NOT the walker's reader vtable (slot 51 there =
  sub_14F60D0, a SetState-like function) — the walker's reader = FNetBitReader with its own
  vtable.

**Carved fixture structure (ch242, `Debugging/output/fastarray_delta/REASM_ch242_open954_bits7416.bin`):**

- Header = 4×u32 byte-aligned at bytes 503-518 = [ArrayRepKey 0x6F6EE87E][BaseRepKey
  0x4500CC30][NumChanged 9][NumDeletes 0]; elements from byte ~520 (2 zero bytes, then 0x80).
- **9 changed elements, each containing `31 00`** (bytes 536, 552, 568, 584, 600, 616, 632 —
  the first 7 at an exact 16-byte stride; the last 2 at 845, 887) — the count matches
  NumChanged exactly. Under the SIP form `31 00` = the value 24 (0x31 → cont=1 payload 0x18;
  0x00 → cont=0). Element data shows small increasing integers at offset [5] (01, 09, 03, 04,
  05, 06, 07 for the 16B units) — the element indices/keys.
- The StatInt32InstRep carve fixtures start (byte-aligned SIP) with [24, 6, …] (ch=4), [21,
  19, …] (ch=5), [97, 18, …] (ch=7); ch=5 embeds the pawn archetype GUID
  0x6D5B8B6E7A3DDD97.

**Remaining work**: pin the exact per-element grammar (a background agent is grinding the
165-fixture corpus against this structure — `fa_element_grammar.py` when it lands);
then FastArrayDeltaWriter + the BitDiff gate.

### The offline grind result + the v10 set (2026-09-26, later)

The offline grind could NOT pin the element grammar from the fixtures alone: the changelist
grammar ([SIP handle][SIP subLen][sub-reader]) from bit 4152 immediately hits the terminator
(0 = end), and exhaustive exact-fit scans (start positions bits 4100–4640, subLen in bits AND
in bytes) found **zero** exact fits — because the sub-reader's content is parsed by the
per-class command tree (the internal/leaf branches), which the fixtures do not carry. The
element grammar's exact pin is therefore **blocked on the command tree** — the unblock = the
v10 capture.

**Debugging/x64_bp_setup_v10.dd64 (11 log-only BPs)** — the changelist reader's actual read
sites (oldbytes read from the exe, FO = RVA − 0xA00, validated 2026-09-26):

| BP | RVA | Logs |
|---|---|---|
| `FA CL entry` | 0x44E55B0 | L (rcx = the layout), Rd (r9 = the reader), Start ([rsp+0x20] = a5, the entry-range start) |
| `FA CL handle` | 0x44E5780 | H ([rsp+0x80] = v52, post-handle-read — 0 = the changelist terminator) |
| `FA CL sublen` | 0x44E57DD | SL ([rsp+0xC0] = v60, post-sublen-read — the property's data length in BITS) |
| `FA CL subread` | 0x44E58C7 | Cnt ([rsp+0xB0] = v58, the internal node's count from the sub-reader) |
| `FA CL elemidx` | 0x44E59B6 | Idx ([rsp+0xB8] = v59, the element index 1-based, 0 = end) |
| `FA CL trail` | 0x44E5AF7 | T ([rsp+0xD8] = v64, the post-loop trailing SIP) |
| `FA subread ctor` | 0x14F3CC0 | Sub (rcx = the new FBitReader), Parent (rdx), SubLen (r8, bits) |
| `FA prelude initkey` | 0x44E4C71 | IK ([rsp+0x120] = v22, the prelude's initial next-key) |
| `FA state` | 0x44E0900 | U16 (rcx = the handle), A2 (rdx = the target), R0/R1 (the record dump) |
| `FA prelude` | 0x44E4A40 | L, Ctx, Rd ([rsp+0x28]) |
| `SM container` | 0x3DCD0E0 | Comp/Container/Vtbl/Slot2/WBits (unchanged from v9) |

RUN RECIPE (the user's console): truncate/move the old x64dbg_TraceExecLogger.txt FIRST (the
logger APPENDS); load Debugging/x64_bp_setup_v10.dd64 before the replay stream reaches the
parser; run with `SPAWN_REPLAY TRUE` + `AOC_RPC_HUNT TRUE` (space-separated CLI args after
`--`). What settles the element grammar: the `[handle][sublen]` pair sequence per changelist
(the properties in parse order), the sub-reader's `[count][elementIndex]` sequence (the
elements), and the correlation of the `FA CL handle`/`FA CL sublen` values to the carved
fixture bytes (the sub-reader's content = the parent's next subLen bits — verbatim copy, so
the fixture bytes at that offset ARE the sub-reader's content).

### v10 run result (2026-09-27, 145k lines) — the changelist path is COLD

All 6 `FA CL` BPs = **ZERO fires**; the prelude ×9308, the subread ctor ×9297 (the
bunch-header parser's per-bunch sub-readers), the state ×1874, SM container ×38. In this
workload the FA delta takes the **WALKER path** (the +240-bit0 gate = 0):

- The prelude's initial next-key (IK) = **0 for all 9307** — slot 408 in the prelude is a
  STATE SETTER (sub_14F60D0), not a wire read.
- The state's U16 (the apply's handle) = the property handles in parse order: 1..10, 19, 57,
  58 (14 unique; 4 ×793, 1 ×628, 3 ×259, 5 ×49, 8 ×42, 19 ×29, 6 ×26, 2 ×24, 10 ×15, 0 ×4,
  7 ×2, 9/58/57 ×1). The keys' range 1..0x3A matches the v9 trace's 13 unique keys.
- The fresh hunt log (live_rpc_hunt_20260927_133640.log, 61 bunches): ch=3 deltas = 9×
  identical 939-byte + 1× 899-byte (7192 bits); NO [big][big][small][small] FA-header
  candidates in the 939s; the 899's only FA-hdr candidate @byte 85 = [0x20890181][0xA2CC9D00]
  [0][60]; `31 00` ×1 at byte 280. The 939-byte deltas differ from byte 5 (224 bytes vary).

CONCLUSION: the element's wire decode in this workload = the walker's reads ([1-bit gate][SIP
initial nextkey][u16 handle per internal node][slot-51 nextkey][conditional 4-byte]); the
element VALUES = in the buffers, applied by the leaf/apply. The changelist reader
(sub_44E55B0) = the alternate path for objects WITH the +240-bit0 flag — not exercised here.
The remaining unknown = the exact per-element wire framing; the next targeted probe = the
walker's u16/nextkey read VALUES per bunch correlated to the fresh hunt log's 939-byte deltas.

### The v11 set (2026-09-27) — the walker's read joins + the correlation anchors

**Debugging/x64_bp_setup_v11.dd64 (12 log-only BPs)** — the v10's cold `FA CL` BPs dropped;
the walker's actual read joins (fired in v9) restored + the v10 survivors + one new:

| BP | RVA | Logs |
|---|---|---|
| `FA prelude gate` | 0x44E4C7E | Gate ([rsp+0x90] = the walk context's gate byte), IK2 ([rsp+0x120] = v47) — at the walker call site, BEFORE the call |
| `FA walker` | 0x44E6570 | Key ([rcx+0x90] = the bookmarked next-key), Cnt ([rdx+0x2C]) |
| `FA key read` | 0x44E66B9 | Key ([rsp+0x148] = v56, the u16 handle post-read — **the element key**) |
| `FA nextkey` | 0x44E679C | Key ([rsp+0x158] = v58, the per-node next-key update) |
| `FA i32 read` / `B` | 0x44E6799 / 0x44E6946 | Val ([rsp+0x150] = v57, the conditional 4-byte — cold but cheap) |
| `FA leaf` | 0x44E6B90 | A1 (rcx = the reader), CmdIdx ([rsp+0x48]) |
| `FA state` | 0x44E0900 | U16 (rcx = the handle), A2 (rdx = the target), R0/R1 |
| `FA prelude` | 0x44E4A40 | L, Ctx, Rd |
| `FA prelude initkey` | 0x44E4C71 | IK ([rsp+0x120] = v22) |
| `FA subread ctor` | 0x14F3CC0 | Sub, Parent, SubLen (r8, bits) |
| `SM container` | 0x3DCD0E0 | Comp/Container/Vtbl/Slot2/WBits — the ServerMove marker for the correlation |

RUN RECIPE (the user's console): truncate/move the old x64dbg_TraceExecLogger.txt FIRST (the
logger APPENDS); load Debugging/x64_bp_setup_v11.dd64 before the replay stream reaches the
parser; run with `SPAWN_REPLAY TRUE` + `AOC_RPC_HUNT TRUE` (space-separated CLI args after
`--`). The correlation source = the fresh hunt log's per-bunch ch/seq/hex (the same session's
bunches — the v10 run's ch=3 939-byte deltas were the FA-delta candidates). What settles the
element framing: the `FA key read` value sequence per element vs the 939-byte deltas' bytes
(the walker's reads = the property region's SIPs; the element's data = in the buffers, applied
by the leaf/apply), plus the `FA prelude gate`/`initkey` values (the gate's effect).

### v11 run result (2026-09-27, 202k lines) — the element keys are UNAMBIGUOUS

- `FA key read` ×282 / `FA nextkey` ×282 / `FA state` ×2156 / `FA leaf` ×6613 / `FA walker`
  ×2061 / `FA prelude` ×10190 / `FA prelude gate` ×882 / `FA subread ctor` ×9780 /
  `FA i32 read B` ×6894 / SM container ×39.
- **The key-read values (the 8-byte {d:} window) = the LOW 16 = 1..0x3A** — 13 unique (1..10,
  19, 57, 58) — EXACTLY matching the v10's state-handle set. The high bytes = stack garbage.
- **The nextkeys' low 16 = 1 or 6** (4 unique full values = the stack garbage varies) —
  matching the v9 trace.
- Walk-group correlation (10190 groups, 186 with key reads): **grp9321 = 5 key reads
  [2,2,1,3,3] + 575 leaf applications** — a FA-property-sized walk; the u16s == the keys
  (trivially, the same value passed).
- The prelude's IK = 0 for all 10189 (the initkey read = 0 pre-write); the IK2 (post-write at
  the walker call site) = 0-7/12/14/27/28.
- BUT: the key/nextkey patterns still don't appear in the 939-byte deltas' bytes as raw u16s
  or SIP bytes (exhaustive byte + 4-bit-shifted searches = no matches), and no
  [big][big][small][small] FA-header candidates exist in the deltas. The missing field = the
  **reader's bit position** at each read.

**Debugging/x64_bp_setup_v12.dd64 (12 log-only BPs)** — the v11 + the reader's position:
`FA key read` now logs `Key={d:[rsp+0x148]} Pos={d:[[rbx]+0xA8]} Buf={p:[[rbx]+0x90]}` (the
key-read join's rbx = a1+8 → the reader; +0xA8 = the bit pos, +0x90 = the buffer); the same
Pos/Buf on `FA nextkey` and the `FA i32 read` joins. Same run recipe (truncate the logger
FIRST; SPAWN_REPLAY TRUE + AOC_RPC_HUNT TRUE after `--`). The Pos = the bit offset within
that reader's buffer — directly locating each key in the delta bytes.

**v12 run result (2026-09-27, 313k lines) — the {d:} double-deref FAILED:** key read ×960 /
nextkey ×960 / i32 read ×960 / i32 read B ×21721 / leaf ×20762 / walker ×6020 / prelude
×11833 / gate ×2525 / subread ctor ×10983 — but the `Pos=`/`Buf=` fields printed NOTHING
(the line stops at `Key=...`): x64dbg silently skips `{d:}`-prefixed nested-deref expressions
(`{d:[[rbx]+0xA8]}`), while the SM container's `{p:}`-prefixed TRIPLE deref
(`{p:[[[rcx+0x988]]+0x10]}`) evaluates fine (Slot2 = 0x7FF7AAA2C5B0 → RVA 0x3DFC5B0, the
ServerMove container's serializer — re-derived the run base offline again: 0x7FF7A6C30000).
The confirmed reads elsewhere: subread ctor SubLens (112/984/112 — the per-bunch
sub-readers), the prelude gate's IK2 (1/1/4), Gate = pointers/garbage (the gate byte = the
window's low byte, 0 in all sampled).

**Debugging/x64_bp_setup_v13.dd64 (12 BPs)** — the v12 with `Pos={p:[[rbx]+0xA8]}` (the
{p:} prefix, proven to work with nesting). Same run recipe as v12.

**v13 run result (2026-09-27, 507k lines) — Pos PARTIALLY working:** key read ×960 /
nextkey ×960 / i32 read ×960 / **i32 read B ×21721 with `Pos=` PRINTED (46261 parsed rows)**
/ leaf ×20762 / walker ×6020 / prelude ×11833 / gate ×2525 / subread ctor ×10983. The
i32-read-B join's Pos = the reader's bit position: the first group [49, 60, 71 (+11 strides),
207, 407, 479, 519] then resets to 49 — Pos deltas across all rows: 0 (×10718!), 72, 40, 11,
17, 1, 136, 28, 10, 8. The Val (the 8-byte window) = mostly constant with a low byte in
01..0A. BUT the Pos → hunt-log-delta correlation test = **no match** (the delta bits at Pos
≠ Val for any base 0/16/152/168/176/192) — the reader's buffer ≠ the hunt log's bunch bytes.
The key-read/nextkey/i32-read joins' Pos still didn't print (a different register context at
those joins; only the i32-read-B's rbx resolves). The missing link = the reader's BUFFER
address. **v14 run result (2026-09-27, 284k lines) — Buf+Pos captured, correlation still 0:** both
i32-read joins now print `Pos=` (hex-padded) and `Buf=`; 36298 i32-read-B rows, 1747 distinct
reader buffers (the top one with 3311 reads). The exhaustive best-bunch correlation against
ALL 5566 hunt bunches (live_rpc_hunt_20260927_210531.log) = **0 matches for every top
buffer** — the walker's reader buffer is the client's internal copy and is never
byte-identical-locatable in the emulator's per-bunch log. The Val = 18 distinct (the
conditional 4-byte read's result): the low 32 = **1/3/4 (the key range)** + a 0x66B7Dxxx
family, high byte 0xDA constant; v13's family was 0xAE000000xx — the values repeat
per-session, so they are session-scoped constants, not wire bytes.

**Assessment after 5 capture rounds (v9–v14):** the receive architecture is fully mapped
(prelude/walker/leaf/apply/changelist; the SIP = our ReadSip; the u16 = BE; the changelist
path cold), the element keys = unambiguous (u16 1..0x3A, the nextkeys 1/6), but the exact
per-element wire framing resists wire-side correlation. **The remaining routes:** (a) capture
the reader's buffer CONTENT via a memory-dump BP (x64dbg can't log ranges in log text — needs
a script/dump breakpoint), or (b) implement the changelist/walker grammar in C# against the
carved fixtures and let the BitDiff gate arbitrate the remaining unknowns.

### The v15 set (2026-09-28) — the variable-frame capture

sub_44EC2A0 (the mode-1 per-field reader, IDA 2026-09-28) reads each field as a
[SIP bit-count][bit-count raw bits] variable-length frame (the slot-392 bulk read; the
count register is already filled when the bulk call executes). **Debugging/x64_bp_setup_v15.dd64
(6 log-only BPs, oldbytes validated):** `FA frame leaf` @0x44EC55A (Count=[rsp+0x54],
Pos=[r15+0xA8]), `FA frame nested` @0x44EC4DA (Count=[rsp+0x50], Pos=[r15+0xA8]) — the two
bulk-frame read sites — + the `FA state`/`FA prelude`/`FA subread ctor`/`SM container` anchors.
Run recipe as usual (truncate the logger FIRST; SPAWN_REPLAY TRUE + AOC_RPC_HUNT TRUE after
`--`). The trace's (Pos, Count) sequences per element = the frame mapping ground truth for
the C# frame layer (the seq956 closure).

### v15 run result + the v16 set (2026-09-28)

**v15: the sub_44EC2A0 frame sites are COLD** (both `FA frame leaf`/`FA frame nested` = zero
fires; zero `Pos=` anywhere; only the anchors fired: prelude ×12106, state ×1878, subread ctor
×12278). The mode-1 driver (sub_44D5530 → sub_44EC2A0) is not in the live decode path for this
workload — the walker is. **Debugging/x64_bp_setup_v16.dd64 (7 log-only BPs)** targets the
walker's own read joins with the reader-position built from the walker's actual register
(a1 = r14, the reader = [r14+8]): `FA key read` @0x44E66B9 logs
`Key=[rsp+0x148] PosR14={p:[[r14+8]+0xA8]} PosRBX={p:[[rbx]+0xA8]}` (both candidate expressions —
the v13 lesson: which register resolves differs per join), `FA nextkey` @0x44E679C + `FA i32
read B` @0x44E6946 (the proven Pos site) + the anchors. The trace's (Key, Pos) sequences
correlated to the hunt log = the seq956 frame/element mapping.
