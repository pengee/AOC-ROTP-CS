# RUNBOOK — batch r102: ch3 registry sparse-omit + generative actionbar law-form (P4b close-out)

> **Status:** **RUN PASSED 2026-11-19** (stamp r102, gate ON): Quick Wit PRESENT + CASTABLE off the
> generative push, trio completions 13341/15655/18697, zero `ReadContentBlockPayload FAILED` /
> ConnectionLost, error profile = baseline, siege/node request loops volume 100 = the expected benign
> omissions. Registry gate **FLIPPED DEFAULT ON at r102b** - verdict detail: STATUS round 102b.
> ONE gate: `AOC_CH3_REGISTRY_GENERATIVE=1` (default OFF = the captured continuation ships).
> The r101 A/B found plain1's `ClientReceiveActionbarSlotPayload` (RPC handle 213) load-bearing
> for the spell bar; v81d cracked its wire law and r102 ships the GENERATIVE replacement, so the
> gate now means: omit the other 20 registry blocks (sieges/nodes/wars/group/EAC/storage pushes),
> emit the 105,145b continuation as ONE generative 2,537-bit trailer bunch (zero captured bits).
> `AOC_PAWN_DELTAS_GENERATIVE` is DEFAULT ON since r101b - no flag needed.

## Run

1. `dotnet build AOC-ROTP-CS.sln`, restart the host, verify
   `[HOST] BUILD STAMP: r102 ...` before login (standing rebuild law).
2. Start the host with the ONE flag: `AOC_CH3_REGISTRY_GENERATIVE=1`. Everything else default
   (`AOC_STORAGE_GENERATIVE` ON, `AOC_PAWN_DELTAS_GENERATIVE` ON).
3. Login → enter world → exercise as usual (bar, Quick Wit, move, UI, ~60 s).

## Server-side confirms (host console)

- `[Sequencer] AOC_CH3_REGISTRY_GENERATIVE -> True`
- `[Sequencer] >> ch3 post-init storage windows (12 bunches, ..., registry=SPARSE-OMIT + ACTIONBAR LAW-FORM (r100/r102))`
  — 12 = the 11 generative storage-trio bunches + the one law-form trailer (the captured-replay
  corner would show 13: 12 replayed fragments + the trailer; both are internally contiguous,
  test-pinned across corners by `PcPostInitRegistryTwinTests`).
- NO `Queuing bunch with unreceived dependency` on ch3 (chSeq contiguity is test-pinned).

## PASS = world alive (r99 checklist) + SPELL BAR WORKS + no NEW error family

- **The discriminating check vs the r101 PARTIAL: QUICK WIT CASTABLE from the action bar.**
  The whole run exists to prove the generative push feeds it (the client's
  `ServerSetActionbarSlotUseData` uplink must echo, ability activations logged as before).
- The three storage windows must complete 13,341/15,655/18,697 exactly as in r85b (unchanged code).
- Baseline error profile (r101b run): the BitsLeft 513/521/545 partial-bunch family + 1 PVP +
  3 NodeAudio lines + `outdated bunch` retransmits = known, NOT blockers.

**Expected benign display deltas** (the omitted pushes; document, do not chase): region/owner
labels, siege/war toasts + map icons, group widget; possible `ServerRequestCurrentSiegeSummary`/
`NodeSummary` request loops (pre-r28 behavior, harmless noise). The EAC nudge (`RequestRegister-
WithEACServer`) rides omitted too - the r101 run showed zero EAC reaction to that.

**Hard fails to report verbatim (tail of AOC.log):** any `ReadContentBlockPayload FAILED` /
ConnectionLost on ch3 right after the post-init marker (would indict the law-form's framing -
the trailer must read as ONE RPC-call content block, handle 213); spell bar still dead (would
indict the slot CONTENT rather than the framing); any world-entry breakage.

## Dispositions

- **PASS** → FLIP DEFAULT ON (r102b): sequencer default + stamp + STATUS + ledger + PLAN
  (P4b CLOSED) + memory. EMITTED-captured ~134,513 → **~29,368** - only the ch19 appearance/morph
  region (29,350, G3 IDA job open) + the camera RPC (18b, law pinned `[has][17b FName]`,
  trivial fast-follow) remain on the live path.
- **FAIL (bar dead, no framing error)** → the slot table's e0 row content (not the wire form)
  fails to satisfy the client; roll back the trailer ONLY (`AOC_CH3_REGISTRY_GENERATIVE` stays
  meaningful as omit-everything-but = re-check), then IDA the client's slot consumer.
- **FAIL (framing/connection error)** → gate OFF; the trailer's bits are bit-exact vs the
  capture, so suspect bunch-level context (reliability/position in the window) - bisect by
  moving the trailer emit point.

Rollback ladder: `AOC_CH3_REGISTRY_GENERATIVE 0` (whole continuation replay) →
`AOC_SEND_PC_POSTINIT 0` (whole region) → pre-r23 (`AOC_SEND_GAMESTATE_CHAIN 0`).
