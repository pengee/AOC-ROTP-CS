# Character-init chain, `ClientInitializeCharacter` trigger, and the RPC-name→code recipe

Dug 2026-12-17 in the live IDB (`GameFiles/Game/AOC/Binaries/Win64/AOCClient-Win64-Shipping.exe.i64`,
IDA-MCP; **this database is based at 0 — `base0` = the older notes' `base − 0x140000000`**), plus the 108
client logs in `ClientLogs/` and the genuine-realm UE4SS object dump
(`GameFiles/Game/AOC/Binaries/Win64/ue4ss/Game/UE4SS_ObjectDump.txt`, 2026-11-24).

Why this file exists: two long-held statements in the round log are **wrong for current builds** (§3), and
the request→reply axis that the emission route currently skips needed its first hard read (§2). Both feed
the offline-sweep track (`docs/plans/PLAN - Offline Post-Spawn Evidence Sweep.md`).

---

## 1. Recipe: from an RPC name to code in this binary

Three structures that are easy to confuse — the first read here got it wrong, so it's written down:

| What you find | Shape | Meaning |
|---|---|---|
| **FName-cache thunk** | 0x19 bytes: `mov r8d,1` / `lea rdx,"<Name>"` / `lea rcx,<cacheSlot>` / `jmp sub_14FE830` | Lazily resolves a name into a `qword_…` cache slot (a `UFunction*`/FName). **NOT the RPC body.** |
| **FName-cache init table** | dense array of those thunks, stride 0x20 (e.g. `0x9DA2408 → [0x11873D0, 0x11873F0, 0x1187410, 0x1187430, 0x1187450, …]`) | One entry per **class function, in class order**. This is what `Debugging/scan_function_links.py` indexed: `function_link_scan_full.json`'s arrays are these tables, so its `idx` values are **class-function ordinals**, and subtracting the UFunction-base count gives the wire handle. |
| **Name→cache-slot pair table** | 16-byte pairs `{cacheSlotAccessors…, nameStringPtr}`, regions around `0xB6D6…` and `0xB71C…` | Each RPC name is paired with the *accessor* for its cached `UFunction*`, not its exec body. Reading the pointer adjacent to a name slot gives the accessor thunk (e.g. `ClientInitializeCharacter` name `0xB6F5408` pairs with `sub_5D07310`, which is just `if (!qword_D916C88) sub_17640D0(&qword_D916C88, &off_D34BFA8)`). |

**Verified path to an implementation:** anchor on a **string the function logs / context-prints**, then take
the data xref into code. Confirmed this session:

| Implementation | Address | Anchor |
|---|---|---|
| `AAoCPlayerController::ClientReceiveStoragePayload_Implementation` | `0x6AA10A0` (0x2a0) | context string `0xB9084C0`; body logs `"TargetStorage does not exist on client yet!   Replication race condition!!!"` |
| `APlayerCharacter::ClientReceiveStoragePayload_Implementation` | `0x6C04120` (0x2a3) | context string `0xB921890` |
| `AAoCPlayerController::RequestInitializeCharacter` (helper that fires the init) | `0x6AE6A30` (0x8a) | `"AAoCPlayerController::RequestInitializeCharacter: Calling ClientInitializeCharacter for %s"` @`0xB8FEE60` |
| `AAoCPlayerController::BeginPlay` | `0x6A8D2C0` (0x1138) | as previously noted |

**ProcessEvent idiom** (used by everything below): resolve the cached function, then call vtable slot 744 —
`sub_1741E80(obj, &cacheSlot)` … `(*(*obj + 744))(obj, fn, params)`.

---

## 2. The init chain as compiled (base0), with the network trigger

```
sub_6AE6A30(this)                                    ← RequestInitializeCharacter helper
  if (sub_56F0E70(this, 0) && !*(this + 5368))       ← authority gate + once-latch on the PC
      UE_LOG("...RequestInitializeCharacter: Calling ClientInitializeCharacter for %s", GetName(this))
      sub_5D19B90(this)                              ← ProcessEvent(ClientInitializeCharacter)
      *(this + 5368) = 1
```

Complete xref sets (not samples) — this is what makes the trigger readable:

* `sub_5D19B90` (**process `ClientInitializeCharacter`**) has **exactly 2 code callers**:
  `sub_6A8D2C0` = `AAoCPlayerController::BeginPlay`, and `sub_6AE6A30`.
* `sub_6AE6A30` has **exactly 1 code caller**: the RPC dispatch thunk `sub_5D457A0` (0x1a).
* The cached `UFunction*` slot for `ClientInitializeCharacter` (`qword_D914B38`) has **exactly 2 xrefs**:
  its own cache initializer and `sub_5D19B90`. Nothing else in the binary invokes it.

So there are **three** ways the Client RPC `ClientInitializeCharacter` runs:

1. `AAoCPlayerController::BeginPlay` — local, unconditional, fires as soon as the PC starts (and the
   authority gate is *absent* on this path).
2. `RequestInitializeCharacter`, gated by `sub_56F0E70(this, 0)`.
3. **The server sending the Client RPC over the wire** — the only remaining source of a *late* call.

The gate pair, both one-liners over `f = sub_3B847B0` (`AAoCPlayerController`-family state):

```c
sub_56F0E70(a, b) : a && ( f(a) == 3 || (b && f(a) == 0) )              // ← init helper's gate
sub_56F0EC0(a, b) : a && ( f(a) == 1 || f(a) == 2 || (b && f(a) == 0) ) // ← r129b's mirror-setter gate
```

`f` reads `obj+0x1F0`, compares it to a cached singleton (`sub_1505900(&tmp, 0x11A)`), and resolves through
`sub_47D1BF0(cache, world, …)` → `sub_4236C80(x)`, else `sub_4737700(world)`, else 0. **Inferred, not
proven:** the 3-vs-{1,2} split matches `ENetMode` (3 = `NM_Client`, 1/2 = server family, 0 = none), which
would make `sub_56E6A30`'s gate a **client** check and r129b's a **server** check — consistent with how
r129b described `sub_56F0EC0`. Under that reading `RequestInitializeCharacter` is a client-local self-call of
a Server RPC *name*, and the network trigger for a late `ClientInitializeCharacter` is the server answering
`ServerRequestClientLoad` (seen C→S in the genuine session, 3.5 b, ch3 — `output/client_rpc.json`).

---

## 3. Superseded: "the init chain never runs in our sessions"

The round log (and `docs/archive/STATUS-round-log-r131.md`) records `IntrepidInitialize` /
`RequestInitializeCharacter` / `InitializeHUDModeForInGame` as "4× in replay, **0× in every generative
run**". Not true for current builds. Phrase counts over `ClientLogs/` (108 files): each of
`"Client Event IntrepidInitialize"`, `"Calling RequestInitializeCharacter"`,
`"Calling InitializeHUDModeForInGame"` appears in **43 logs**, including current-round runs
(`AOC-prev-r106.log`, `AOC-r107p-tag-fix.log`, `AOC_5429E4D3D50D0000.log`, `AOC_5429E4DE51B1008D.log`).

Line-for-line at that moment (ours `AOC_5429E4D3D50D0000.log` frame 360 vs genuine `AOC_replay.log` frame 543)
the sequences are **identical**: the BP event, then the C++ call, then `InitializeHUDModeForInGame`, then the
same two `Failed to find object 'Class …WBP_BotTeleportLocationWidget/WBP_NodePlotManagementWindow'` misses,
then the client sends **two ch3 RPCs of exactly 638 and 667 bits** — same sizes in both sessions. The replay's
next lines are world-actor streaming; that's the expected difference.

What *does* differ, immediately after:

| | genuine (frame 543) | ours (frame 360) |
|---|---|---|
| ch3 client sends after the init BP event | 2 bunches (638 b, 667 b) | 2 bunches (638 b, 667 b) **then a stream**: 695, 788, 881, 974, 1067 … (+93 b each, same `Sent RPC:` site) |
| ch3 server traffic | `Received: Channel[3]. Seq 0. PacketId: 14313` | — |

The `+93 bit` monotonic growth is a retried client call whose payload accumulates — the signature of a
request that never gets answered, re-sent with more state. Genuine goes quiet. **Not yet identified**; it is
a first-class item for the C→S half of the sweep (§5).

Also still zero in **every** log, genuine included: the string `ClientInitializeCharacter`. So the helper's
UE_LOG never fires in the genuine realm either — i.e. path 2 above is not what initializes a real client, and
in genuine the RPC either runs only via `BeginPlay` (path 1) or arrives from the server (path 3). The
object dump confirms the chain's source exists client-side: `…PersistentLevel.Verra_World_Master_C_0`
(the LevelScriptActor, line 290709, owning an `EnhancedInputComponent`).

---

## 4. Consequences for the emission route

1. **"The client never initializes the character" is out** as the explanation for wrong sex/race/class or
   missing inventory: the client-side chain runs, and the C→S requests it makes have byte-identical framing to
   genuine. What is missing is the **server's side of the conversation** and the **per-character content**.
2. **The unanswered-request list is now concrete** (from `output/client_rpc.json`, genuine session):
   `ServerRequestStorageData` (ch78, 21.4 b) → the client then expects
   `ClientReceiveStoragePayload`; `ServerRequestClientLoad` (ch3, 3.5 b) → the init push;
   `ServerUpdateAccountCombatSettings` (ch6, 79.8 b). The emulator's ingress
   (`src/Aoc.GameServer/Net/GameServer.cs`) parses acks/opens/closes only — no reliable RPC is decoded, so
   none of these can be answered.
3. **`ClientReceiveStoragePayload` has a hard dependency that changes the inventory plan**: the receiver logs
   `"TargetStorage does not exist on client yet! Replication race condition!!!"`, i.e. the payload names a
   **storage object that must already be replicated to the client**. Shipping item rows alone cannot work —
   the storage actor/component must exist in the client's view first. There are two receivers (PC and
   `APlayerCharacter`), so the payload may be addressed to either.

## 5. The genuine session log is a *bunch-level oracle* — and it answers the storage question

`ClientLogs/AOC_replay.log` (1.37 GB, JSON lines, 2026-10-09) is **the same session as
`AOC-ROTP/fixtures/replay_data.bin`** — fixture ch3 open = `ch_seq 954 @ fixture_seq 14287`, log =
`ReceiveNetGUIDBunch 3 NetGUIDs. PacketId 14289. ChSequence 954. ChIndex 3`. Because the client ran with
`LogNetPackageMap` / `LogNetTraffic` at VeryVerbose, the log already contains, per bunch and per actor:

| Log line | Gives |
|---|---|
| `Received: Channel[N]. Seq S. PacketId: P` | bunch identity (and `P` == the fixture's packet seq) |
| `Reliable Bunch, Channel N Sequence S: Size a+b` | the bunch's bit size |
| `Actor <Class> /Game/…:PersistentLevel.<Class>_<n>:` | **which actor that bunch belongs to** |
| `RegisterNetGUIDFromPath_Client: NetGUID: …, PathName: X, OuterGUID: …` | the export section, resolved |
| `ReceiveNetGUIDBunch end. BitPos: N` | **the export section's bit length — a free bit-exact oracle for the reader's `StripExportSection`** |
| `SerializeNewActor END: … Actor: <name>, FullNetGUIDPath: [<guid>]` | the channel's actor, named by the client |
| `InternalLoadObject loaded <Class> <path> from NetGUID <guid>` | guid → object, incl. the object's **class** |

Harvested by `Debugging/s1_log_channel_map.py` → `output/s1-log-channel-map.tsv` (9,772 rows),
`output/s1-log-guidbunch-bitpos.tsv` (2,796 windows), `output/s1-channel-inventory.md`
(**359 of 364 channels named**, 79 distinct actor classes).

### 5a. The local player's four channels, settled

| ch | actor (client-named) | actor guid | components registered on that channel |
|---|---|---|---|
| 3 | `AoCPlayerControllerBP_C_2147478994` | `10341530｜60｜1860730596` | `BP_AOCHUD_C`, `CollisionCylinder`, `FTUE Component`, `GlobalGMCommands`, `QuestConsumerComponent`, `XPTracker` |
| 6 | `AoCGameStateBP_C_2147477916` | `4608｜60｜1860730596` | `AoCGameModeBaseBP_C` |
| **19** | **`PlayerPawn_C_2147476974`** | `10341538｜60｜1860730596` | `AbilityComponent`, `AlignmentComponent`, `BackpackComponent`, `BaseCharacterInfo`, `Character Appearance`, `CombatInfo`, `EquipmentComponent`, `OwnerInfo`, `QuestStorageComponent`, `ResourceStorageComponent`, `RewardStorageComponent`, `StatsComponent` |
| 193 | `AoCPlayerStateBP_C_2147470328` | `10341528｜60｜1860730596` | `TransformComponent0` **only** |

**ch19 is the local pawn, proven not assumed:** on `Channel[3] Seq 992` (packet 14364) the client deserialized
an object reference that resolved to `PlayerPawn_C_2147476974` (`ObjectId: 10341538`) and in the next breath
sent `ServerAcknowledgePossession` (L5178) — the PC acked possession of exactly ch19's actor.
`AoCPlayerStateBP_C` owning only `TransformComponent0` independently confirms the live dump's finding that
`AAoCPlayerState` replicates no components of its own.

### 5b. Storage payloads are SERVER-PUSHED, and the real server loses the race too

L5162-5172, all at frame 543, channel 19:

```
Received: Channel[19]. Seq 970. PacketId: 14363        (partial completed, 18,694 bits)
   Actor PlayerPawn_C …:PersistentLevel.PlayerPawn_C_2147476974:
   InternalLoadObject loaded ItemStorageComponent …PlayerPawn_C_2147476974.QuestStorageComponent   (ObjectId 10341550)
Received: Channel[19]. Seq 971. PacketId: 14364        Size 5.8+643.8
   Actor PlayerPawn_C …:PersistentLevel.PlayerPawn_C_2147476974:
   InternalLoadObject loaded NULL … (ObjectId 10341556)  → "InternalLoadObject failed and we should ignore (2)"
   [LogAoC_Inventory][Warning] "TargetStorage does not exist on client yet!   Replication race condition!!!"
       Function: APlayerCharacter::ClientReceiveStoragePayload_Implementation
```

Consequences, all of them corrections to how §4 framed the work:

1. `ClientReceiveStoragePayload` rides **the pawn channel**, in the post-spawn window (chSeq 970/971), and it
   is **pushed before the client asks** — `ServerRequestStorageData` (ch78) comes later. So storage content is
   `SERVER-PUSH`, not `REQUEST→REPLY`.
2. The **genuine** server hits the same race: its payload referenced `ObjectId 10341556` before that storage
   object was registered, and the client dropped it with a warning. So the warning is survivable, but ordering
   exports first is what the wire law wants (§4 item 2's dependency stands, now with a real example).
3. `TargetStorage` is one of the pawn's `*StorageComponent` children, and the client's own class for
   `QuestStorageComponent` is **`ItemStorageComponent`** — i.e. the storage family is a shared component class,
   which is what our emission must export per storage (quest / resource / reward / backpack / equipment).
4. Spawn order, from the client's side: possession ack (ch3 Seq 1013) **then** `ServerRequestClientLoad`
   (3.5 bits, same packet) — L5178-5181.

## 6. Cheap decisive probes this unlocks (single boots, all pre-existing gates)

* **`ClientInitializeCharacter` push** — parameterless, handle **173** per
  `docs/archive/INFO - V3 Block Payload Reference.md` (`CIC | 173 | 1 | zero-length (no params)`); the shipped
  `AOC_CIC_HANDLE=n` / `AOC_CIC_SWEEP` gates exist. §2 predicts a *late* call is server-originated, and the
  2026-10-03 abandonment was attributed to a stale env var + a NetFaultState quota, not to a verdict. A wrong
  handle costs a `bIncompatible`, so: one clean boot at 173, screenshot, then stop.
* **Identify the +93 b retry loop** — the `AOC_DUMP_CS=1` ingress dump (`GameServer.cs:195`, never run against
  a live session) names the function handle and payload of every reliable C→S call, which is also the input
  the request→reply emulation needs.
