# RUNBOOK — batch r100+r101: ch3 registry + pawn deltas sparse-omit live A/B (P4b i5 + P3)

> **Status:** PENDING THE RUN (prepared 2026-11-18, server tree r101).
> Gates (both default OFF, rolled back independently):
> - `AOC_CH3_REGISTRY_GENERATIVE=1` - omit the 17 registry plains + 2 wrapped windows =
>   105,145 captured bits (74% of the remaining debt). The v81c decode
>   (`Debugging/output/v81c_ch3_registry_tables.md`) named all 21 content blocks: siege
>   summaries x38, node summaries x5, group + actionbar-slot + storage pushes, the EAC
>   registration nudge = 100% per-session display RPC pushes. Pre-r28 sessions entered the
>   world with NONE of this, and r99b already proved world entry does not ride the containers.
> - `AOC_PAWN_DELTAS_GENERATIVE=1` - omit the ch19 post-init deltas 984/985/986 (6,725 bits).
>   984 = `ReliableClientMoveResponsePacked` (pre-r29 sessions ran without it); 985 = a
>   **byte-exact duplicate** of the ch19-tail 971 storage push (zero byte diff, test-pinned -
>   that content is already generative since r85, so nothing is lost); 986 = the two war
>   display RPCs (the P4b law).

## Run

1. `dotnet build AOC-ROTP-CS.sln`, restart the host, verify
   `[HOST] BUILD STAMP: r101 ...` before login (standing rebuild law).
2. Start the host with **two flags**: `AOC_CH3_REGISTRY_GENERATIVE=1` +
   `AOC_PAWN_DELTAS_GENERATIVE=1`. All other gates stay default (`AOC_STORAGE_GENERATIVE` ON etc.).
3. Login → enter world → exercise as usual (bar, Quick Wit, move, UI, ~60 s).

## Server-side confirms (host console)

- `[Sequencer] AOC_STORAGE_GENERATIVE -> True; AOC_CH3_REGISTRY_GENERATIVE -> True`
- `[Sequencer] >> ch3 post-init storage windows (N bunches, ... registry=SPARSE-OMIT (r100))`
  where N = the storage-trio count (no +23 registry bunches).
- `[Sequencer] >> ch19 pawn post-init deltas SPARSE-OMIT (r101) - 0 bunches`.
- NO `Queuing bunch with unreceived dependency` on ch3 (the headers allocate from the live
  counter - omission is contiguous by construction; twin test `GateOn_ChSeqs_Are_Contiguous_From_BaseSeq`).

## PASS = world alive (r99 checklist) + no NEW error family

Baseline error profile (r99b run): the BitsLeft 513/521/545 partial-bunch family + the
1 PVP-effect + 3 NodeAudio deltas + `outdated bunch` retransmits = known, NOT blockers.

**Expected benign display deltas** (the omitted pushes; document, do not chase):
- region/owner labels on the map/HUD (node summaries), siege/war toasts + warcamp/event
  map icons (siege summaries + wars), group widget (ClientUpdateGroup),
  pre-filled actionbar slot CONTENT from the genuine's slot payload (the bar itself is fed
  by the Equipment window + ch77 - those still ship).
- the client may re-fire `ServerRequestCurrentSiegeSummary`/`NodeSummary` request loops at
  us (pre-r28 behavior) - request noise on the uplink, harmless; note the volume.

**Watch-items:** (1) omitting plain16 also drops the `RequestRegisterWithEACServer` nudge -
if the EAC layer reacts (kick/stall/errors naming EAC), record it; the fix is a standalone
law-form for that zero-param RPC, NOT a blob re-ship. (2) With r101 also ON, 984
`ReliableClientMoveResponsePacked` is absent - movement is client-predicted and pre-r29 ran
without the ack, but note how movement FEELS (rubber-banding/stutter would argue for a
default-response law-form - also trivial).

**Hard fails to report verbatim (tail of AOC.log):** any ch3 Mismatch/bIncompatible on the
STORAGE windows (the trio must complete 13,341/15,655/18,697 as in r85b), any
`ReadContentBlockPayload FAILED`/ConnectionLost, any world-entry breakage (r98 symptom).

## Dispositions

- **PASS** → flip BOTH defaults ON (r100b + r101b): sequencer defaults + stamp + STATUS
  rounds 100..101b + ledger (EMITTED-captured ~141,238 → **~29,368** - only the ch19
  appearance/morph region 29,350 + the camera 18b remain; both probes' bits stay listed until
  field deletion at G5 - Ch3Config precedent) + PLAN P4b/P3 CLOSED + memory.
- **PARTIAL** (world alive, one family judged load-bearing, or an EAC/movement item fires) →
  keep both gates ON + add the named law-form as an increment (the decode table gives the
  exact geometry: plain16's 28-bit zero-param block; each summary = one [0][1]-form RPC call
  block per the v81c grids; the 984 default response = a fixed-shape 67-bit block). A gate
  can also be rolled back individually - that is the whole point of the two-flag split.
- **FAIL** → gates OFF (rollback is the flags themselves), record the log tail, bisect by
  turning one gate at a time.

Rollback ladder: `AOC_CH3_REGISTRY_GENERATIVE 0` / `AOC_PAWN_DELTAS_GENERATIVE 0` (per-region
replay) → `AOC_SEND_PC_POSTINIT 0` / `AOC_SEND_PAWN_POSTINIT 0` (whole regions) → pre-r23
(`AOC_SEND_GAMESTATE_CHAIN 0`).
