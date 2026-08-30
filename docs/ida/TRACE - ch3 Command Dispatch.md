# x64dbg Trace Spec — ch3 (PlayerController) Command Dispatch

> **Status:** LIVE-BROKEN (2026-08-26, run 2) — the replay-mode trace executed but **both live breakpoints read the wrong slot, so no new FNames were captured** (see §9 ERRATA). RPC dispatch PATH is solid and IDA-grounded (§8, `sub_3F33E80` = `UActorChannel::ReceivedRPC`). Corrected breakpoint set is in §3 — a **re-run is required** to capture all 7 property-replication FNames + `ClientRestart`'s bit position.
> **Evidence:** x64dbg log-only breakpoints on `AOCClient-Win64-Shipping.exe` (UE5.6, shipping, statically linked engine) during a replay-mode live-client run (`AOC_SPAWN_REPLAY=1`); command FNames resolved offline via the live `FNamePool` (see §5).
> **Applies to:** the replay-mode live-client run, after the replay stream is confirmed to deliver captured packets to the client.

## 1. Objective

Build a wire-format spec for the ch3 (PlayerController) bunch/command dispatch: which command each bunch carries, their remap ids, exact bit positions, and where Possession (`ClientRestart`) sits. The replay is the control — the client demonstrably accepted the captured stream, so tracing it shows the correct call path.

## 2. Addresses (RVA = image base 0x140000000; runtime = ASLR-rebased)

Module: GameFiles/Game/AOC/Binaries/Win64/AOCClient-Win64-Shipping.exe (size 240,472,064) — a module path, not a repo-relative doc path.
Session base this run: `0x7FF6B64E0000`.

| RVA | Symbol | Role |
|-----|--------|------|
| `0x34E4620` | `sub_34E4620` | ch3 command-dispatch function — **property-replication command processor** (see §6) |
| `0x34E47C0` | — | Array-init loop head (`mov [rdx+rax*4],0xFFFFFFFF`, `jnz 0x34E47C0`). **NOT the command reader** — see §9. Do **not** place a bp here expecting command data. (`0x34E47C2` is 2 bytes *into* the `mov rax,[rsi+0x08]` and is a mid-instruction hazard — see GOTCHA.) |
| `0x34E48C0` | — | **Command-reader loop head.** `ecx` = command index; `r10 = entry = [rbx] + ecx*24` (stride 0x18, see §2.1). The corrected CMD bp lives just inside this loop (`0x34E48CE`). |
| `0x34E48CE` | (CMD bp, corrected) | Just after `r10` is loaded. `ecx` = command index (0,1,2,…); `r10` = this command's entry pointer. FName index candidate at `[r10+0x00]` (and `+0x08` — capture both, resolve offline). |
| `0x34E48F7` | — | **Inside the hash-mix loop** (`mov eax, edx` after the `0x9E3779B9` mix). `eax` here is a **hash**, not the map id. The previous CMD bp landed here and logged garbage. Do not reuse. |
| `0x150CFA0` | `FName::ToString` | FName → string (loads `lea r8,[pool]` at entry) |
| `0x0D5EDEC0` | `FNamePool` (.data global) | FName system pool; `Blocks[]` at `pool+0x10`. RVA stable; pool VA session-dependent. NOTE: in run 2 this VA was unreadable after replay teardown — resolve during the next in-world capture, not post-disconnect. |

### 2.1 Command table layout

Each command entry: `entry = [rbx] + ecx * 0x18` (0x18 = **24** bytes/entry — corrected from the prior `0x30`; stride comes from `lea rdx,[rax+rax*2]` then `lea r10,[rax+rdx*8]` = base + ecx·3·8).

- `entry+0x00` = FName ComparisonIndex (4 bytes, little-endian) — **hash-mix seed input**, almost certainly the stable name key (resolve offline via FNamePool, §5). *Prior doc said `+0x08`; capture BOTH `+0x00` and `+0x08` in the corrected bp and resolve whichever is a valid FName index.*
- `entry+0x04` = FName Number (4 bytes) — the second hash-mix seed input.
- `entry+0x10` / `+0x14` = hash results written back by the loop.

The command **index** (`ecx`) is the ordinal position in the table; there is no separate numeric "map id" stored in a register at this bp — prior run's "map 0–6 + hit counts" were derived from a mis-slotted `eax` read and are **unreliable** (see §4 / §9).

### 2.2 Dispatch mode

Singleton mode (this run): the command-present bit is read, then the **handle is forced to 0** and the bit-position is fixed at 1 — i.e. **one command per ch3 bunch**. The dispatch therefore resolves a single `map` id (0–6) per bunch, not a handle-addressed table row.

## 3. Breakpoint set (CORRECTED for re-run)

> **CRITICAL (2026-08-26, run 2):** the previous bp set (`READER@0x34E47C0`, `CMD@0x34E48F7`, `RPC@[rsp+0x50]`) captured **nothing usable** — see §9 ERRATA. Use the set below.

| BP | RVA | Condition | Log |
|----|-----|-----------|-----|
| CMD | `0x34E48CE` | non-pausing (`0`) | `[CMD] idx={ecx} entry={r10} f00={[r10+0x00]} f08={[r10+0x08]}` |
| RPC | `0x3F33EFB` | non-paused (`0`) | `[RPC] fni={[rsp+0x48]}` (low dword = FName ComparisonIndex of `v70`) |

- **CMD bp** sits just inside the command-reader loop (`0x34E48C0`). `ecx` = command index (ordinal 0,1,2,…); `r10` = this command's table entry (base + ecx·24). `f00`/`f08` capture both FName-index candidate offsets so the correct one can be resolved offline via the FNamePool (§5) without a second live pass.
- **RPC bp** fires in `sub_3F33E80` just after `FindFunctionByName`. `[rsp+0x48]` holds `v70`, the 8-byte FName the bunch carried (written by `sub_1637EE0` at `0x3F33EE1`). The **low 4 bytes = FName ComparisonIndex**; resolve offline. `ClientRestart` (a `PlayerController` RPC) appears here as its FName index → `"ClientRestart"`.
- The old **READER bp is dropped** — `0x34E47C0` is an array-init loop, not the command reader (§9). The CMD bp now captures the entry directly, so no separate table-walk bp is needed.

> **Re-run note:** both BPs are RVAs; on a fresh client launch the ASLR base changes, so rebase each to `new_base + RVA` before the replay starts (the previous session's absolute addresses are stale). The READER bp is removed entirely.

> **GOTCHA (mid-instruction AV):** placing any int3 *inside* an instruction (e.g. `0x34E47C2`, which is 2 bytes into the `mov rax,[rsi+0x08]` at `0x34E47C0`) causes a spurious-instruction ACCESS_VIOLATION on resume (poisoned `rax`, write to `~0xFFFF…FFF8B`, reported at `…47C3`), which pauses the client. Because the replay server does **not** wait, the capture window is lost. Always verify the bp address is an instruction *boundary* in the live disassembly before relying on it.

## 4. Structural model (SOLID)

- The ch3 property-replication stream walks a **command table** of fixed-stride (0x18 = 24-byte) entries, indexed by `ecx` (0,1,2,…) in the loop at `0x34E48C0`. The entry's `FName` (at `+0x00`, ±`+0x08`) is the command identifier.
- This is the **property-replication** command stream on ch3 (see §6) — **not** the RPC stream.
- **Hit counts / "map 0–6" from the prior run are UNRELIABLE** — they were derived from a mis-slotted `eax` read (the hash value, not a map id). Treat the 4 resolved FNames in §6 as real (they were resolved through the FNamePool), but do **not** trust the 0–6 numbering or the 2038/279/275/92/2/1 counts until the corrected capture re-derives them from `ecx` + resolved FName.

## 5. FName resolution (VERIFIED, offline method)

RTTI is **disabled** in this shipping build (vtable `-1` slot is a code thunk, not a Complete-Object-Locator) → vtable symbols carry **no class names**; naming must come from FName strings.

1. **Pool base RVA = `0xD5EDEC0`** (`stru_D5EDEC0`). Confirmed authoritative by decompiling `sub_150CFA0` (`FName::ToString`), `sub_1505BE0` (entry→string), and `sub_14FB4C0` (`FName::Compare`) — all load `stru_D5EDEC0`. (Earlier sessions mis-transcribed this as `0x5FEDC0`; that RVA lies inside `.text`/code and cannot be the pool. The §2 row is correct; this paragraph corrects the `0x5FEDC0` note.)
2. `Blocks[]` array at `pool + 0x10` (8-byte pointers; `Blocks[i]` = base of block `i`), indexed by `block = index >> 16`.
3. `entry = Blocks[block] + 2 * (index & 0xFFFF)` (verified — dominant RPC `0xA26C` → `Blocks[0] + 0xA26C*2` → `ClientMoveResponsePacket`).
4. 2-byte header at `entry`: `len = header >> 6`; **wide flag = `(header & 1) != 0`** (bit 0 — NOT the high bit). Name bytes start at `entry + 2`, `len * (2 if wide else 1)` bytes (ANSI = utf-8, WIDE = utf-16-le). `index = (block << 16) | (offset_within_block >> 1)`.

Full bulk extraction is automated: run `ClientLogs/dump_fname_pool.py` in the x64dbg Python plugin on the attached client → produces `fname_dictionary.tsv` → `ClientLogs/parse_fname_dict.py` (validates + emits JSON). See `docs/ida/FName_Pool_Dump.md`.

> **GNames note:** UE5.6 uses `FNamePool` (above), not the legacy UE4 `GNames` global. The `0xD5EDEC0` location is the live pool; do **not** read it as the old GNames table.

## 6. Resolved command FNames (4 of 7)

| map | FName index | Resolved name | Interpretation |
|-----|------------|---------------|----------------|
| 0 | `0x93E2F1` | wide-char (Hangul) | replication property (UTF-16) |
| 2 | `0x969A40` | `StatRepInt32EveryOneProxy` | int32 replication proxy |
| 5 | `0x969A07` | `StatRepFloatArrayEveryOneProxy` | float-array replication proxy |
| 6 | `0x9699FF` | `CurrentEffect` | replicated property |

### 6.1 KEY REFRAMING

The four resolved names are **all replication-property FNames** (`StatRep*Proxy` are UE5's generated replication proxies; `CurrentEffect` is a replicated property on the PlayerController). Therefore **`sub_34E4620` is the property-replication command processor for ch3**, not the RPC dispatcher.

**Consequence:** `ClientRestart` (Possession) is an **RPC**, and RPCs are dispatched on a *separate* path (`ReceivedRPC` / per-class RPC table) — **not** through this function. **None of the 7 maps is `ClientRestart`.** To pin where Possession sits on ch3, the RPC dispatch path must be instrumented (pending IDA lookup, see §8). The property-replication grammar is owned by `wire/ReplicationGrammar.md`.

## 7. Lost data + re-run requirement

Maps **1, 3, 4** FName indices were **never captured** in run 2: the CMD bp landed inside the hash-mix loop (`0x34E48F7`) and logged `[rbp+8]` (a wrong stack slot), so the `fni` values in the run-2 log are not command entries (verified: dereferencing them gave non-FName values, and two of the three surviving heap candidates already read back as zeros after teardown). Only maps 0/2/5/6 survived from the **earlier** run (§6).

**A re-run with the corrected §3 bp set is required** to: (a) capture all command FNames via `idx`+`entry`+`f00`/`f08` (FName indices are stable across runs and resolve offline via the FNamePool, §5), and (b) instrument the RPC dispatch path to locate `ClientRestart` (§8). No server/emulator changes are involved; the server is already in replay mode. **Resolve the FName indices DURING the in-world capture** (the FNamePool VA was unreadable post-disconnect in run 2).

## 8. RPC dispatch path — FOUND (IDA, 2026-08-26)

`ClientRestart` (Possession) is an **RPC**, dispatched by a *separate* function from the property-replication path in §4:

- **`sub_3F33E80`** (RVA) = `UActorChannel::ReceivedRPC` — the RPC dispatcher.
- Called from `sub_3F2F820` (`ProcessContentBlock`, the RPC branch off the ch3 chain) and `sub_3F444D0`.
- Behavior (decompiled):
  1. Reads an **FName** from the bunch into `v70` via `sub_1637EE0(reader, &v70)`. The wire carries the RPC as an **FName**, not an index.
  2. Resolves it to a `UFunction*` via `sub_1741E70(Object, v70)` (`FindFunctionByName`). `Object = *(a1+80)` (the channel actor = PC on ch3).
  3. Invokes it through `sub_44E4D20` (`ProcessEvent`).
- There is **no numeric "remap id" for RPCs** — they are FName-addressed. So the emulator's `PcRpcProbe` value `ClientRestart=36` is the RPC's field index in AOC's model, which maps 1:1 to the FName `"ClientRestart"` the client actually reads. The client dispatch is FName-based.

### 8.1 Implication for the wire spec

The ch3 bunch carries **two distinct command categories**:

| Category | Function | Identifier in wire | Dispatcher |
|----------|----------|-------------------|------------|
| Property replication | `sub_34E4620` | `map` id 0–6 (handle forced 0), entry `+0x08` FName = property name | §4 |
| RPC (incl. `ClientRestart`) | `sub_3F33E80` | **FName** of the RPC function (read from bunch) | §8 |

`ClientRestart` therefore occupies an **RPC command** in the ch3 stream — a command-type marker + the FName `"ClientRestart"` + RPC parameters — processed by `sub_3F33E80`, **not** one of the 7 property-replication maps. This is where Possession sits on ch3.

### 8.2 Capture plan (re-run — corrected)

Place the **RPC bp at `0x3F33EFB`** (RVA) logging `{[rsp+0x48]}` (the FName `v70`; low dword = ComparisonIndex). During the replay, every RPC on every channel is logged as a FName index; resolve **during in-world capture** via the FNamePool (§5) to names (the pool went unreadable post-disconnect in run 2). `ClientRestart` appears as the FName index → `"ClientRestart"` (a `PlayerController` RPC → ch3). Correlate its bit position in the bunch against the §4 property-replication bunches to place Possession in the full ch3 wire layout.

### 8.3 String anchors (for cross-check)

`"ClientRestart"` string at `0xaa4beb0` / `0xaa4bf70` (.rdata); `"ClientRestart_Implementation %s"` at `0xaa568a0`. The FName is built from these at runtime (pool, §5). The xref to `0xaa4beb0` is in `sub_FA4CE0` (19-byte thunk — the static FName registration), confirming `ClientRestart` is a real UFunction name in the client.

### 8.4 Resolved RPC FNames — run 3 capture (2026-08-26, corrected bps)

The corrected RPC bp (`0x3F33EFB` logging `[rsp+0x48]`) captured **25 unique RPC FName indices** across the replay. Resolved via the live `FNamePool` (RVA `0xD5EDEC0`, §5). Hit counts = times that FName was dispatched on any channel.

| FName index | Resolved name | Hits | Block |
|-------------|---------------|------|-------|
| `0xA26C` | `ClientMoveResponsePacket` | 888 | 0 |
| `0x1DC4C` | `NotifyEnd` (preceded by tail `Begin`; `NotifyTick` follows) | 157 | 1 |
| `0x1D324` | `GetTargetedComponent` (`GetTargetedMesh` follows) | 49 | 1 |
| `0x1D331` | `AbilityTargetSelectRandom` (`AbilityTargetSelectCondition` follows) | 46 | 1 |
| `0x1D367` | `AccountFloatingTextSettings` | 13 | 1 |
| `0x1D375` | `CameraLag` (`StandingCameraSocket`, `CrouchingCameraSocket` follow) | 9 | 1 |
| `0x1D4D1` | `HateToSpreadOnGameThread` (`AIUseAbilityConditionRecordId` follows) | 2 | 1 |
| `0x1D24C` | `ActivateHotbarSlot` (`GeneralAbility`, `MountSlotActivate_` follow) | 2 | 1 |
| `0x1D1D2` | `PlayerInventoryWindow` (`QuestWindow`, `TogglePlayerHousingUI` follow) | 2 | 1 |
| `0x1DC18` | `ReplicatedConstructionISMData` (`AoCBuildingConstructionProgress` follows) | 1 | 1 |
| `0x1D757` | skeletal-mesh bone names (`Pointy`, `Ears_Lob`, `Dummy_Left`, `Nose_Tip_Height`…) | 1 | 1 |
| `0x1D4A9` | `NPCTaskCacheInfo` (`SpreadHatData`, `HateToSpreadOnGameThread` follow) | 1 | 1 |
| `0x1D1E4` | `ToggleHidePlayerNames` (`ToggleMouseMode`, `Close*` follow) | 1 | 1 |
| `0x1D197` | `GroupManager` (`SocialWindow`, `OptionsWindow` follow) | 1 | 1 |
| `0x1D015` | `CloseWindow` (`ToggleUI`, `EnableChatInput` follow) | 1 | 1 |
| `0xBFFA` | `ClientSetViewTarget` | 1 | 0 |
| `0xBFD0` | `ClientSetSpectatorWaiting` | 1 | 0 |
| `0xBF8E` | `ClientSetHUD` | 1 | 0 |
| `0xBED5` | `ClientGameEnded` (`ClientGotoState` follows) | 1 | 0 |
| `0xBEBC` | `CancelPendingMapChange` (`ClientCapBandwidth`, `ClientClearCameraLen*` follow) | 1 | 0 |
| `0xBE97` | `ClientAckUpdateLevelVisibility` (`ClientAddTexturingStreamingLoc*` follows) | 1 | 0 |
| `0xA745` | `LogController` (preceding tail = `ReceiveUnPossessPawn` — a possession-related RPC seen as the prior entry) | 1 | 0 |
| `0x20405` | `ReliableClientMoveResponsePacket2` (`ServerClientIsReadyToPhaseIn` follows) | 1 | 2 |
| `0xC0EB` | `OverlayItem` (`/Script/Overlay`, `LogOverlay` follow) | 1 | 0 |
| `0xC0D0` | `StructSerializerBuiltinTestStruct` | 1 | 0 |

**`ClientRestart` is NOT in this set — and that is EXPECTED, not evidence of missing possession.**
Possession in AOC's initial-spawn flow is **NOT the `ClientRestart` RPC**; it is ordinary **PC.Pawn
property replication** (see `wire/ReplicationGrammar.md` §6): the server replicates the PC's `Pawn`
property (wire handle **90**) to the pawn's `FIntrepidNetworkGUID` on ch3, the client's `OnNewPawn` fires,
and it answers with the C→S `ServerAcknowledgePossession` RPC. This is confirmed by `ClientLogs/AOC.log`
at frame 575: a ch3 Seq 992 reliable bunch carries the pawn NetGUID (`ObjectId 10341538 / ServerId 60 /
Randomizer 1860730596`); `SerializeObject` loads `PlayerPawn_C_2147476893`; the client then *sends*
`ServerAcknowledgePossession`. So `ClientRestart`'s absence from the RPC set is fully consistent with a
possessed client — the capture is a complete login, **not** a spectator session. `ClientRestart` remains
a real UFunction (RPC table `+0x03b40`, dispatched by `sub_3F33E80`) but is a respawn/restart path, not
the spawn-possession path. The earlier "client reaches spectating but is never actually possessed" reading
(prior revision of this section) is **RETIRED**. NOTE: index `0xA745`'s preceding entry tail is
`ReceiveUnPossessPawn` — confirming possession-related RPCs *do* flow through `sub_3F33E80`, so
`ClientRestart` would appear here too on a respawn/restart replay, just not on the spawn-possession path.

**CMD side (property-replication) not yet resolved:** the corrected CMD bp (`0x34E48CE`) logged `entry=` (real table entry ptr) but `f00=`/`f08=` came back as **heap pointers** (`16E670004F518`, `2685616FBA0`…), not FName indices — the command-table entry holds the FName via a pointer indirection (or at a deeper offset). The 7 ch3 property-replication command FNames remain unresolved; resolving them needs a follow-up that dereferences the entry's FName pointer/offset live.

## 9. ERRATA — run 2 capture was broken (2026-08-26)

The run-2 replay trace produced a 194 MB log (`ClientLogs/x64dbg_dispatch_trace_20260826.log`, 82 `[CMD]` / 134 `[READER]` / 1344 `[RPC]` tags) but captured **no usable FName data**, because all three bps read the wrong register/stack slot. Diagnosed live via disassembly:

| BP | Intended | Actually captured | Why |
|----|----------|------------------|-----|
| READER `@0x34E47C0` | command-reader state | `h=0 pos=??? base=8000000000 tbl=???` | `0x34E47C0` is an **array-init loop** (`mov [rdx+rax*4],0xFFFFFFFF`; `ecx` is not the counter, and `rbx`/`rsi`/`r12` are not the expected pointers). Not the command reader at all. |
| CMD `@0x34E48F7` | map id + FName index | `map={hash}`, `fni={[rbp+8]}` = heap-looking ptrs (`248F5032B18`…) | `0x34E48F7` = `mov eax,edx` **inside the `0x9E3779B9` hash-mix loop**; `eax` is a hash, not a map id. The real entry pointer is `r10` (set at `0x34E48CA`), not `[rbp+8]`. Dereferencing the logged `fni` values confirmed they are not command entries (non-FName contents; two torn down to zeros). |
| RPC `@0x3F33EFB` | FName `v70` index | `fni=0x7FF6C02B6834` (constant across all 1344 hits) | Logged `[rsp+0x50]` — **8 bytes too high**. `v70` (the RPC FName) is written by `sub_1637EE0` to `[rsp+0x48]` at `0x3F33EE1` and consumed at `0x3F33EEE`. `[rsp+0x50]` is an unrelated stack qword. |

**Consequence:** the log is unusable for FName recovery. The corrected §3 bp set (CMD`@0x34E48CE` capturing `ecx`/`r10`/`[r10+0x00]`/`[r10+0x08]`; RPC`@0x3F33EFB` capturing `[rsp+0x48]`) must be used on a fresh replay run. Resolve FName indices **during in-world capture** (the FNamePool VA was unreadable after the run-2 disconnect).

**What still stands:** the RPC dispatch PATH (§8) is IDA-grounded and unaffected — `sub_3F33E80` = `UActorChannel::ReceivedRPC`, FName-addressed, `ClientRestart` among them. Only the *live confirmation* of the per-RPC FName values is still pending the corrected re-run.
