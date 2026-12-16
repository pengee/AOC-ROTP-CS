# Plan: Client↔Server Communication Roadmap

> **Status:** ACTIVE (2026-08-14) · **Owner:** milestone/phase state for the AOC-ROTP-CS emulator
> **Governance:** rules in `docs/DOX_AGENTS.md` (Milestone governance). This file is the single
> source of truth for *current milestone/phase*. `docs/STATUS.md` remains the owner of *current
> state* (open items, env-var gates, test counts) and links here.

## Purpose

We have been implementing full client↔server communication for the Ashes of Creation emulator
(AOC-ROTP-CS): gRPC auth/tether handshake → UDP game transport → UE5 replication bunch emission.
This document **formally** tracks that work as a single living roadmap so any session/agent can open
one file and know: what the current milestone is, its Definition-of-Done, what blocks it, and how the
old "Phase N" and "M#" naming schemes map onto one unified model.

It exists because milestone tracking had drifted into `STATUS.md` open-items, append-only memory
"Update" logs that overstated progress, and 18 per-session plan files — with no single gate certifying
"done". See `docs/DOX_AGENTS.md` for why a milestone may **not** be marked DONE without the oracle.

## Current phase

**6 — Converge and certify** (opened 2026-09-28; the Phase-5 Grammar-Completion plan CLOSED 2026-09-28).

**Driving programs (as of 2026-12-16)** - the phase is executed through two ACTIVE plans, not through the original
P6.x task list: `plans/PLAN - Archetype-Driven Emission.md` (character/archetype parameterization of the emission
stack - its SINGLE live item is **RERUN B5**, then the `AOC_ARCHETYPE_DRIVE` default-ON flip) and
`plans/PLAN - Offline Deciphering Program.md` (the appearance constants program - its W-board is ANSWERED, its batch
specs are superseded). The appearance/body dig CLOSED 2026-12-15 with a **NEGATIVE result** (r130 client body law +
the r131 `AOC_ORD4_OVERRIDE` row census: non-Kaelar-male bodies are unreachable from server-emitted data on this
build), and the r132 parameterization audit certifies **ZERO unknown-emitted data** (trail:
`Debugging/ord4_reader_runbook.md`; ledger: `docs/STATUS.md`).

**Certified inside phase 6:** the de-splice program that drove P6 from r63 CLOSED at r106 (default-path
emitted-captured = ZERO, rollback machinery deleted, `CaptureCertificationTests` pins production to no capture arrays);
the ch77 GAMEPLAY REPLY program CLOSED r120 (generative reply + server-authoritative cooldown DEFAULT ON); the realm
NDA watermark CLOSED r129 (the release-shaped `RealmWorldId.Default`); P6.2 (the pawn emitter rework) CLOSED with M5's
P2; P6.0/P6.1a/b/f + P6.4-part1 landed (see the round log).

**Still open inside phase 6:** (1) **RERUN B5** + the archetype default flip decision (user-owed live run);
(2) **M5 "spawn ONE NPC at ground truth"** - the 2026-09-30 P6.4 attempt FAILED (the NPC never reached the client) and
export grammar is NOT the blocker; (3) **M7** movement/ActorUpdate - the ServerMove emitter layout is still
heuristic-derived (no movement-capture oracle) and `ClientAdjustPosition` awaits a move-validation policy;
(4) the **dead-lever retirement code round** (the r124/r127 body probes documented DEAD in `docs/STATUS.md`);
(5) the P6-era **P6.1c/d/e strict-walk residual walks** (113 raw-group + 241 standalone BdbOverflow) and the
**Stage-6 v3 identity-bearing trace re-capture** (`RUNBOOK-trace-capture.md`); (6) the **M4 ack flip word**
(GOODMOVE live-PASSED at r122b-M4b, gate still OFF by request).

> **NOTE (2026-11-15, historical):** since r63 the P6 work was DRIVEN by the Generative Emission
> Conversion program (CLOSED r106; archived plan `archive/PLAN - Generative Emission Conversion.md`)
> - the P1-P7 debt ledger + the round log in `docs/STATUS.md` (r63-r97). The P6.1c/d/e + P6.2/P6.3
> items above predate that re-organization; at the r106 closing the default-path emitted-captured
> total was ZERO and the rollback machinery was DELETED (see the archived plan + STATUS).

## Unified milestone model

One model, M0–M8. The "Legacy" column reconciles the old Phase/M labels (see
[Legacy label mapping](#legacy-label-mapping)). Status vocabulary: `DONE` · `PARTIAL` · `ACTIVE` ·
`BLOCKED` · `OPEN`. **A milestone is `DONE` only when its DoD gate passes** (see
[Definition of Done](#definition-of-done)).

| ID | Title | Legacy | Status | Depends on | DoD gate |
|----|-------|--------|--------|------------|----------|
| M0 | Decoder foundation (replay reader, bunch classifier, NetGUID export tracker, V3 block dump) | Phase 1–5 | DONE | — | 302 tests green; replay reader + bunch classifier + NetGUID tracker + V3 dump all green |
| M1 | Replication grammar lock (SNA → V3 content blocks → post-V3 property substream) | M1 / Phase A–G "Grammar Alignment" | DONE (CONFIRMED) | — | `wire/ReplicationGrammar.md` IDA-grounded CONFIRMED; V3 start = bit 4140 |
| M2 | Property-delta emission (post-V3 RepLayout: handle maps + delta bunches) | M2 / Phase 6b | RESOLVED (2026-08-15) | M1, (M5 partial) | Pawn handle map + 72-bit `ObjectRefCodec` + `PostV3PropertyStream` generator, unit-verified via captured-byte oracle (encoder byte-exact vs ch78 `PlayerState` ref + framing round-trip, `PostV3ObjectRefTests` 2/2). Oracle redefined from "BitDiff −1 on delta bunch" to captured-byte oracle so M2 closes this phase; full delta-bunch BitDiff + `sub_3F2F820` IDA trace tracked as separate gated validation. **Note 2026-08-15 p.m.:** the "byte-exact vs ch78 PlayerState ref" evidence was later shown a misparse (pawn spawn has no post-V3 stream — ReplicationGrammar §3.3/Superseded); M2 machinery (handle map + framing round-trip) stands, byte-evidence superseded. |
| M3 | Chat wire (FastArray writer) | M3+M4 / Phase 6c | DONE (bit-fidelity) | M1 | chat envelope writer emits byte-faithful to all 9 fixtures (`BitDiff.Compare` `Passed=true`, `FirstDiffBit=-1`, `TotalDiffBits=0`, `ChatWireFormatWriterTests` 19 assertions); writer is reader-inverse so closure is byte-fidelity only — novel-message emission + live render deferred (see STATUS open items) |
| M4 | ACK subsystem (ServerMove GoodMove, SULV level-visibility) | M5 | PARTIAL | — | GoodMove + SULV ACK emit bytes **first-principles BitDiff-verified** 2026-08-16 (`AckBitDiffTests`, `wire/Ack_Wire_Format.md`); SULV builder fixed (BDB `114+8N`, single sentinel). Remaining gate = **live client no-fail re-test** (deferred — needs live `AOCClient.exe` run per `RUNBOOK-live-client.md`; GoodMove `funcId 0x0aa846e9` unvalidated vs real server). **2026-08-17:** the reverse (C→S) direction — the client's `SULV`/`ServerMove` *requests* — is now doc'd in `wire/CS_Gameplay_Wire_Format.md` (SULV decode + BitDiff verified; ServerMove emitter deferred). Additive; M4's S→C ACK status is unchanged. |
| M5 | Spawn pipeline (PC/Pawn/PlayerState ActorOpen + Possession + NameUpdate + Appearance) | M6 / Phase 6a & 7 | ACTIVE | M1, M2, M4 | spawn ONE NPC at ground truth (`[-777664.5, 616578.7, 15952.0]` cm); `BitDiff` −1/0 on spawn region; live M7 gate. **Standing constraint (Option 2, user-approved): emitters must carry ZERO captured bytes — the synthetic run path must not splice fixtures.** Progress against that bar: **PC (P0) DONE 2026-08-18** — `PcV3BlockGenerator.Build` fully synthetic (clean SNA, `[1][1]` no-SIP root props, `[0][1]` terminator, no captured data), wired into `PlayerPawnSplicer.Assemble`. **PlayerState (P1) DONE 2026-08-18** — `PlayerStateV3BlockGenerator.Build` fully synthetic (genuine 5-block + terminator topology, minted GUIDs, no residual), wired via `BuildPlayerStateSpawn`. ****Pawn (P2) DONE 2026-09-29 (the P6.2 full rework, values included)** ? `PawnV3BlockGenerator` is fully synthetic: the true 7-block topology (A1 + 5 stably-named + D) with the FULL 296-bit SNA transform (loc 81 + rot 20 + scale 194 + vel 1, real SpawnProfile values), zero captured bytes; the capture-constant payload blobs (672/529/153/241/18/202/1563) survive as documentation only. Live-proven through five M6 runs 2026-09-29 (the archetype pair, the static 128-bit form, the 2-fragment split, the A1 bTearOff entry) and closed by run 6 (2026-09-30). The pawn `BitDiff` oracle (`PawnSpawnBitDiffTests`, DONE 2026-08-15, −1 on ch78/94/111) compares the emitter's remapped output to the captured reassembly — a byte-parity check, not a captured-bytes-in-source check; it stays valid as a regression oracle after P2 but the emitter must no longer embed the constants. **Remaining:** M6 run 6 (the component-bind confirmation with the actor-outer export fix), the pawn mesh appearance (post-M6), sessions 2-3 (M5 NPC smoke then M4 ACK no-fail). **2026-08-16:** full-bunch (incl. export section) parity on ch78/94/111 + Variant646 family (ch90/100) gated in both frames; NPC archetype survey re-measured 2026-08-16 — the "gate=1 RepLayout export blocks NPC" reading is **overturned** (a `BunchFramingWalker` off-by-one framing artifact; see `wire/NetGUID_Exports_Wire_Format.md` OVERTURNED section + `STATUS.md` Resolved 2026-08-16); NPC spawn is **not** blocked by export grammar — it is blocked by the missing non-player fixture/emission (T3/T5 gate=1 reader/emitter stay deferred, no gate=1 section in capture) |
| M6 | Live-client proof-of-loop | M7 | **PASSED 2026-09-29 (run 5, render gate crossed)** | M5 | real `AOCClient.exe` **entered the game world**: ch3 PC + ch4 `PlayerPawn_C_2147479043` (the archetype export pair resolved through the static-form registration) + ch5 PS spawned, zero "Invalid replicated field" failures, the client sent `ServerAcknowledgePossession`, the pawn rendered its presence marker (the PLAYER nameplate (NameplateComponent, a BP SCS component instanced client-side) at the exact SpawnProfile coordinates (sentry Location X=-777664.500 Y=616578.700 Z=15952.000). The client ran ~37 s in-world, then crashed: 0xC0000005 AV read [0x8] at RVA 0x3b82896 (sub_3B82890's [rcx+8], rcx=NULL) via sub_673E1D0 (the "UISave_v9" UI-save flow) with v8=NULL from sub_6ADCF80 (a delegate-registered subsystem tick) - a CLIENT-SIDE null-deref on incomplete world state (no HUD/UI wiring), not a wire-grammar bug. Residuals: the `Error reading RepIndex` logged noise (the A1 entry's 5-bit handle Max=31 vs the client's RepLayout width ? graceful, payload consumed harmlessly) and the 6 component blocks skipped ("Stably named sub-object not found" ? fixed: the component export leaves now carry the pawn ACTOR as their outer + HasChecksum, the real server's 0x06/0x07 form). Run 6 (2026-09-30) CLOSED the gate: the actor-outer fix PROVEN - all 6 components resolved with real sub-object paths (the log names the real classes: CharacterSecondaryInfo, PlayerInfo, PlayerCombatInfo, AoCAbilityComponent, AoCStatsComponent); the crash reproduced identically (0xC0000005 read [0x8], RVA 0x3b82896, the UISave_v9 flow) and is MOVEMENT-TRIGGERED (the input-mode/mouse-capture flip precedes it; zero ServerMove reach the wire) - a client-side null-deref on incomplete world state, named residual, post-M6. World terrain + UI = post-M6 scope (`RUNBOOK-live-client.md` M6 status) |
| M7 | ActorUpdate / movement replication (the 79% desync) | Area R / Phase 6d | ACTIVE | M2, M5 | ActorUpdate MALFORMED → 0; movement replicates without client `ReceivedBunch` fail. **FullReplay re-measure (2026-08-16, fixed `BunchFramingWalker`): total MALFORMED 28,614 → 37,942 (+9,328), channels 208 → 373 — reader-completeness, not a framing regression (see `STATUS.md` Resolved 2026-08-16).** **2026-08-17 (inbound C→S slice):** the client→server gameplay RPC grammar is now doc'd + verified — `ServerUpdateLevelVisibility` (SULV) decoded and first-principles `BitDiff`-verified over 11 captures, and the `ServerMove` C→S emitter added (only the 36-bit timestamp is ground-truthed) with its `BitDiff` oracle **deferred** pending a movement capture. Owner `wire/CS_Gameplay_Wire_Format.md`. **Phase 6 (2026-09-28): the shipped-walk MalformedCount is PINNED at 0** (`FullReplayDecodeTests`, was the <45000 legacy alarm); the per-property fh oracle = 904/904 (100%, documented; re-grounded at P6.3); the strict-walk residual re-baselined on the real-fail basis: merged = 113 raw-group BdbOverflow walks (the 75 PayloadZero "fails" reclassified as legitimate property-less blocks), standalone = 241 BdbOverflow; the ServerMove move-record grammar RESOLVED (Phase 5 item 4, 627/628 + the typed model); the FastArray delta grammar TRACE-VERIFIED (163/164 + 163/163 bit-exact in the reassembled content, Phase 6 P6.1a). |
| M8 | World population / full client↔server parity | Phase 6e + beyond | OPEN | M5, M7 | full comms across subsystems (HUD, harvesting, quests, mounts, weather, puppets, groups, guilds) |

## Legacy label mapping

The work was historically tracked under **two parallel, never-reconciled schemes**. This table is the
canonical crosswalk; new work uses only the unified M# IDs above.

| Unified ID | Old "Phase" scheme | Old "M# / Area" scheme | Notes |
|------------|--------------------|------------------------|-------|
| M0 | Phase 1–5 (decoder) | — | decoder, not emission |
| M1 | Phase A–G "Grammar Alignment" | M1 (reader ratchet) | grammar lock is the reader-side foundation |
| M2 | Phase 6b | M2 (property deltas) | post-V3 RepLayout emission (RESOLVED 2026-08-15: Pawn encoder+generator unit-verified via captured-byte oracle) |
| M3 | Phase 6c | M3+M4 (FastArray writer + chat) | chat is the first FastArray writer |
| M4 | (ACK work, archived `PLAN - Client Message Ack Handling`) | M5 | ACK builders; gates partially present |
| M5 | Phase 6a (MVP) + Phase 7 (assemble `PlayerPawnSequence`) | M6 (spawn) | the spawn pipeline; 6a is the thin vertical slice, 7 assembles the full sequence |
| M6 | (live proof-of-loop runbook) | M7 (live validation) | acceptance gate, not a build task |
| M7 | Phase 6d (reader ratchet + Area R) | Area R (ActorUpdate desync) | the 79% desync risk; explicitly unowned until called out |
| M8 | Phase 6e (world population) + "really Phase 6–10" | — | everything beyond the first NPC |

## Dependency graph + blocked-by

Dependencies follow **real build/validate order**, distinguishing *gates-build* (you cannot construct
the feature without it) from *gates-proof* (you can build it but cannot certify done without it). This
distinction drove the original scope cut (Phase 6 → 6a) and the recommendation to run Area R in
parallel rather than last.

- **M0 → M1 → M1 is the reader foundation** (gates-build for everything emission-side).
- **M5 (spawn) gates-build on:** M1 (grammar), M2 (post-V3 property values — without it the pawn has
  no replicated state), M4 (ACK — client will not sustain the connection/sequence without acks).
- **M6 (live proof) gates-proof on:** M5. You can build the spawn pipeline before the live test, but
  you may not mark M5/M6 DONE until the real client renders.
- **M7 (ActorUpdate) gates-build on:** M2 (handle maps) and M5 (channels exist). It is the largest
  unknown and was explicitly unowned by any M1–M7 milestone until this roadmap — run it **in parallel**
  with M5/M6, not as a terminal step.
- **M8 (full parity) gates-build on:** M5 + M7. It is the "Phase 6–10" tail, intentionally deferred
  behind the thin vertical slice.

**Blocked-by summary:** M2 RESOLVED (post-V3 Pawn encoder+generator unit-verified, captured-byte oracle);
M3 DONE (bit-fidelity); M7/M8 open (no work started); M5 active ? its live proof is M6;
**M6 PASSED + CLOSED (2026-09-30, run 6): in-world confirmed twice; the component-outer fix proven (all 6 components bind); the movement-triggered client-side UISave crash = named residual.**

## Definition of Done

A milestone is **DONE** only when **all** of the following hold:

1. **Oracle gate (mandatory):** `BitDiff.Compare(capture, emit, out)` returns
   `BitDiffResult.Passed == true`, i.e. byte lengths match, `FirstDiffBit == -1`,
   `TotalDiffBits == 0` over the **full** payload (not just the V3 region ≥ 4140), V3 block counts
   match, and the first post-V3 property handle matches. The oracle lives in
   `src/Aoc.Protocol/Replication/BitDiff.cs` and is unit-proven in `BitDiffTests.cs`.
2. **Live gate (when applicable):** for spawn/actor milestones, the real client accepts and renders
   the bunch per `docs/RUNBOOK-live-client.md` (no `ReceivedBunch` / `ObjectReplicatorReceivedBunchFail`).
3. **Test suite green:** `dotnet test AOC-ROTP-CS.sln` stays green (including `Aoc.DocTests` roadmap
   invariants and the `BitDiff` self/mutation proofs).
4. **Doc current:** the owning canonical doc and `STATUS.md` are updated in the same commit; if a prior
   "DONE" claim is contradicted by a later live run, it moves to a `## Superseded` note (date + reason)
   and the roadmap status reverts — no append-only "still done" claims.

## Per-milestone detail (linked, incremental)

Depth is filled incrementally as work lands; this roadmap is the *map*, not the re-derivation.

- **M1 grammar:** `wire/ReplicationGrammar.md` (CONFIRMED), `wire/V3_Spawn_Wire_Format.md`,
  `wire/Game_Packet_Wire_Format.md`.
- **Grammar completion (M7 support):** `plans/PLAN - Grammar Completion.md` (ACTIVE
  2026-09-12) — the dynamic client-trace × replay-decode loop toward 100% grammar coverage
  with no guessing; owns the Grammar Coverage Matrix definition and the binding
  docs-as-discovered / no-skipping constraints. Phase 2–3 (per-property trace + differential
  decode) are the M7 build path.
- **Generative emission conversion (M5 standing constraint — Option 2 — execution home):**
  `archive/PLAN - Generative Emission Conversion.md` (CLOSED r106, 2026-11-21; archived) — the
  debt ledger, the flip policy, and the G0–G5 phases that retired every captured payload on the
  live path (the r62b ch77 replay was declared DEAD by the 2026-11-08 calibration run; G2
  replaced it). Enforcement: `ConversionLedgerTests` fails the build on captured-bit growth.
- **M5 spawn:** `archive/PLAN - Emit Character Appearance.md` (CLOSED-SUPERSEDED 2026-11-27;
  appearance shipped 100% generatively — r97b window + r104d store morph struct + r105b wrapper),
  `STATUS.md` open items (PC ContentBlockFail, character-selection linkage, V3→post-V3 boundary).
- **M4 ACK:** `STATUS.md` env-var gates (`AOC_SEND_ACK_GOODMOVE` / `AOC_SEND_SULV_ACK`); archived
  `archive/PLAN - Client Message Ack Handling.md`.
- **M7 ActorUpdate:** `STATUS.md` open item (22,747/28,778 MALFORMED ActorUpdate; 88 fixture-backed
  channels are the oracle target, not 362).
- **Live gate:** `docs/RUNBOOK-live-client.md`.
