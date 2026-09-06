# AOC-ROTP-CS — Documentation Index

> **Single entry point for all documentation.** Replaces `_INDEX.md` (archived 2026-08-13).
> Every file under `docs/` is listed here — `Aoc.DocTests` fails if that stops being true.
>
> **Layout:**
> - `STATUS.md` — current state: what works, open items, env-var gates, test status. **Read first for "where are we".**
> - `DOX_AGENTS.md` — rules of the tree (naming, ownership, local contract, status-header format).
> - `wire/` — canonical wire-format references (one owner per topic)
> - `schema/` — net-property schema extractions
> - `ida/` — IDA function/offset reference + decompile dumps
> - `plans/` — active plans
> - `evidence/` — tool output and live captures that canonical docs cite
> - `reference/` — lookup tables
> - `archive/` — **read-only history.** Superseded as references. Do not add new findings here — update the canonical doc.

## Canonical docs (one owner per topic)

| Topic | Owner | Status |
|-------|-------|--------|
| SerializeNewActor → V3 content blocks → post-V3 property substream (the replication grammar) | `wire/ReplicationGrammar.md` | CONFIRMED (IDA-grounded) |
| V3 spawn deep reference (PC capture bit-map, block formats, emitter history) | `wire/V3_Spawn_Wire_Format.md` | CONFIRMED — the deep V3 reference |
| Outer packet framing, bunch headers, termination, NMT, struct layouts | `wire/Game_Packet_Wire_Format.md` | CONFIRMED |
| NetGUID export-table wire format (bHasPackageMapExports) | `wire/NetGUID_Exports_Wire_Format.md` | RESOLVED 2026-08-04 (15/15 oracle chains) |
| Chat message wire format (channel 3, read-side spec) | `wire/Chat_Wire_Format.md` | VERIFIED vs 9 live fixtures |
| ServerMove GoodMove ACK + SULV ACK wire format (M4) | `wire/Ack_Wire_Format.md` | RESOLVED 2026-08-16 (first-principles BitDiff oracle) |
| C→S gameplay requests — ServerUpdateLevelVisibility + ServerMove (inbound RPC grammar) | `wire/CS_Gameplay_Wire_Format.md` | SULV CONFIRMED 2026-08-17 (BitDiff over 11 captures); ServerMove PARTIAL (deferred) |
| Client-log ↔ fixture-decode correlation (NetGUID export case study) | `wire/Correlated_NetGUID_Export_Schema.md` | VERIFIED 2026-07-31 |
| `AAoCPlayerController` net-property schema (handle map source) | `schema/PhaseB_Schema_Extraction_AoCPlayerController.md` | CONFIRMED (SDK-header grounded) |
| `APlayerPawn` (player pawn) net-property schema (handle map source) | `schema/PhaseB_Schema_Extraction_APlayerPawn.md` | CONFIRMED (SDK-header grounded) |
| UE4SS signatures, global offsets, IDA function map | `ida/IDA_Functions_And_Offsets.md` | Re-synced 2026-08-01 |
| x64dbg trace spec for sub-object registration | `ida/TRACE - ReadSubObject Registration.md` | Live-validated 2026-08-03 |
| x64dbg trace spec for ch3 (PlayerController) command dispatch | `ida/TRACE - ch3 Command Dispatch.md` | LIVE-PARTIAL (2026-08-26) — property-replication path; RPC/ClientRestart path pending |
| FNamePool dictionary dump (UE5.6, IDA-grounded) | `ida/FName_Pool_Dump.md` | COMPLETE (2026-08-27) — **851,279 unique FNames** in `ClientLogs/fname_dictionary.tsv`/`.json`; captured via per-block memory dumps + offline parser (x64dbg Python plugin NOT available in this install) |

## Active plans

| Plan | State |
|------|-------|
| `plans/PLAN - Roadmap.md` | **Milestone source-of-truth** — unified M0–M8 model, legacy-label mapping, dependency graph, DoD gate (milestone-governance rules in `DOX_AGENTS.md`) |
| `plans/PLAN - Emit Character Appearance.md` | Active (6a era) — character appearance on pawn channel |
| Live-client proof-of-loop runbook | `docs/RUNBOOK-live-client.md` (consolidated 2026-08-14: SMOKE M7 + README TLS note + `STATUS.md` gates) |
| Client-trace re-capture runbook (Stage 6 v3) | `docs/RUNBOOK-trace-capture.md` (2026-09-06: 14-BP identity set from `Debugging/x64_breakpoints.csv`, `Tools/x64dbg/gen_bp_setup.py` → `scriptcmd`, per-bunch join oracles + verify steps) |

## Evidence (cited by canonical docs / AGENTS.md)

| File | Cited by |
|------|----------|
| `evidence/T2.5_content_block_region.md` | AGENTS.md, `wire/V3_Spawn_Wire_Format.md` |
| `evidence/2026-08-23_postSNA_trace.md` | `wire/ReplicationGrammar.md` §3 (post-SNA grammar re-sync, P5b) |
| `evidence/replay_alignment_T2.md` | AGENTS.md (PacketId alignment) |
| `evidence/v3_block_dump.md` | AGENTS.md (V3 per-block dump findings) |
| `evidence/OnlineSession_Live.xml`, `evidence/PlayerController_Live.xml` | Live-capture exports (pre-replay-pipeline era) |
| `evidence/FIXTURES.md` | Manifest of the tracked `.bin` capture fixtures (56 files across 3 `Resources/` dirs) |
| `ida/sub_*.txt` | IDA decompile dumps (5 functions) |

## Reference

| File | Purpose |
|------|---------|
| `reference/client_log_categories.txt` | AOC.log NDJSON log category reference |
| `reference/fname_dictionary.json` | FNamePool dictionary — 851,279 unique FNames (flat `{index: name}`), bidirectional resolve table consumed by `Aoc.Protocol.Wire.FNameResolver` |

## Archive (read-only) — 29 files, byte-identical

Every file under `archive/`, with its disposition:

- `archive/INFO - V3 [1][0] Block Format.md` — historical IDA notes; **live grammar is
  owned by `wire/ReplicationGrammar.md`** (archive is read-only history and does not own
  current facts). Its vtable-slot numbering predates the 2026-08-24 byte-offset correction.
- `archive/Active_Plans.md` — former consolidated plans; §3 V3 spec content is superseded
  by `wire/ReplicationGrammar.md`; §6 x64dbg procedures still cited by
  `RUNBOOK-live-client.md`; open items live in `STATUS.md`.
- `archive/SMOKE - M7 Proof-of-Loop Runbook.md` — consolidated into
  `RUNBOOK-live-client.md` (2026-08-13).
- `archive/PLAN - Grammar Allignment.md` — Phases A–E; executed/superseded by
  `wire/ReplicationGrammar.md` + `STATUS.md`.
- `archive/PLAN - Payload Verification.md` — merged history (verification approach now in
  `wire/ReplicationGrammar.md`).
- `archive/PLAN - Client Message Ack Handling.md` — M5 ACK plan; merged history
  (implemented; gates in `STATUS.md`).
- `archive/Plan - Fix PC Spawn ContentBlock.md` — PC ContentBlock fix plan; merged history.
- `archive/pc-spawn-resolution-plan.md` — PC spawn resolution plan; merged history
  (state in `STATUS.md`).
- `archive/Phase1_Schema_Extraction.md`, `archive/Phase1_Schema_Extraction.json` — Phase 1
  schema extraction (notes + data); superseded by `schema/`.
- `archive/phase1_block_format_spec.md` — Phase 1 block-format spec; superseded by
  `wire/ReplicationGrammar.md` §2.
- `archive/Phase3_V3_ContentBlock_Grammar.md` — Phase 3 content-block grammar notes;
  findings in `wire/ReplicationGrammar.md` §2.
- `archive/PhaseA_V3_Start_Offset_Confirmed.md` — the 4140-offset confirmation (findings
  now in `wire/ReplicationGrammar.md` §3).
- `archive/PhaseB_NetProperties_Extraction.md` — 6a-era extraction; canonical schema is
  `schema/PhaseB_Schema_Extraction_AoCPlayerController.md`.
- `archive/IDA_PostV3_Transition.md` — IDA notes on the V3 → post-V3 transition boundary;
  pre-consolidation (findings in `wire/ReplicationGrammar.md` §3).
- `archive/v3_grammar_from_binary.md` — pre-consolidation IDA working notes on V3 content-block
  grammar (function table, block-type pseudocode, C# generator divergence); all findings
  absorbed into `wire/ReplicationGrammar.md` §2 and `wire/V3_Spawn_Wire_Format.md`.
- `archive/INFO - Offsets.md` — ASLR session-dependent VAs; only RVAs stable. Superseded
  by `ida/IDA_Functions_And_Offsets.md`.
- `archive/INFO - GAME-PACKET-STRUCTURE.md` — pre-consolidation outer packet structure
  notes (superseded by `wire/Game_Packet_Wire_Format.md`).
- `archive/INFO - Packet Structure Oracle.md` — pre-consolidation oracle/fixture notes
  (superseded by `wire/Game_Packet_Wire_Format.md`).
- `archive/INFO - Payload Content Divergence.md` — payload-divergence case notes
  (pre-consolidation; findings in `wire/ReplicationGrammar.md`).
- `archive/INFO - Player Spawning.md` — pre-V3 spawn analysis (superseded by
  `wire/V3_Spawn_Wire_Format.md` + `wire/ReplicationGrammar.md`).
- `archive/INFO - Spawn v3.md` — early V3 spawn analysis (superseded by
  `wire/V3_Spawn_Wire_Format.md`).
- `archive/INFO - Possession Wire Format.md` — pre-consolidation Possession/NameUpdate
  notes (grammar in `wire/ReplicationGrammar.md` §6).
- `archive/INFO - V3 Block Payload Reference.md` — V3 payload reference table
  (superseded by `wire/ReplicationGrammar.md` §2).
- `archive/INFO - Resources.md` — resource/inventory notes (outside spawn scope).
- `archive/INFO - pc_v3_blocks.json`, `archive/INFO - pc_v3_fields.json` — PC V3 capture
  data dumps accompanying the `INFO -` analyses.
- `archive/audit-2026-08.md` — pre-reorg doc-conflict audit (2026-08-13); findings resolved
  in the canonical docs (its C1–C3 regression guards are now enforced by `Aoc.DocTests`).
- `archive/_INDEX.md` — this file's predecessor (archived 2026-08-13).

## Conventions (binding — enforced by `Aoc.DocTests`)

1. **Every canonical doc** starts with a status header:
   `> **Status:** CONFIRMED|RESOLVED (date) · **Evidence:** …`
2. **Supersession rule:** when a claim is overturned, the old claim moves to a
   `## Superseded` section **in the same file** with a one-line reason and date.
   No stacked correction banners across files.
3. **One owner per fact.** If two docs state the same fact, one is the owner and the
   other links to it. `STATUS.md` is the owner of "current state" (what works / what's open).
4. **Facts about the wire must match code.** The tie-break order is:
   code constants → latest dated evidence → IDA decompile → older walker output.
5. **Dangling references are a build failure** — DocTests resolves every backticked
   repo-relative path in docs.
