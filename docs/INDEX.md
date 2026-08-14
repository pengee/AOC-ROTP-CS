# AOC-ROTP-CS — Documentation Index

> **Single entry point for all documentation.** Replaces `_INDEX.md` (archived 2026-08-13).
> Every file under `docs/` is listed here — `Aoc.DocTests` fails if that stops being true.
>
> **Layout:**
> - `STATUS.md` — current state: what works, open items, env-var gates, test status. **Read first for "where are we".**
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
| Client-log ↔ fixture-decode correlation (NetGUID export case study) | `wire/Correlated_NetGUID_Export_Schema.md` | VERIFIED 2026-07-31 |
| `AAoCPlayerController` net-property schema (handle map source) | `schema/PhaseB_Schema_Extraction_AoCPlayerController.md` | CONFIRMED (SDK-header grounded) |
| UE4SS signatures, global offsets, IDA function map | `ida/IDA_Functions_And_Offsets.md` | Re-synced 2026-08-01 |
| x64dbg trace spec for sub-object registration | `ida/TRACE - ReadSubObject Registration.md` | Live-validated 2026-08-03 |

## Active plans

| Plan | State |
|------|-------|
| `plans/PLAN - Emit Character Appearance.md` | Active (6a era) — character appearance on pawn channel |
| Live-client proof-of-loop runbook | `docs/RUNBOOK-live-client.md` (consolidated from SMOKE M7, 2026-08-13) |

## Evidence (cited by canonical docs / AGENTS.md)

| File | Cited by |
|------|----------|
| `evidence/T2.5_content_block_region.md` | AGENTS.md, `wire/V3_Spawn_Wire_Format.md` |
| `evidence/replay_alignment_T2.md` | AGENTS.md (PacketId alignment) |
| `evidence/v3_block_dump.md` | AGENTS.md (V3 per-block dump findings) |
| `evidence/OnlineSession_Live.xml`, `evidence/PlayerController_Live.xml` | Live-capture exports (pre-replay-pipeline era) |
| `ida/sub_*.txt` | IDA decompile dumps (5 functions) |

## Reference

| File | Purpose |
|------|---------|
| `reference/client_log_categories.txt` | AOC.log NDJSON log category reference |

## Archive (read-only)

17 pre-merge analysis docs + 7 merged-out Consolidated files. Notable:
- `archive/INFO - V3 [1][0] Block Format.md` — **still authoritative** for the verified V3
  block topology; canonical docs point here for the IDA-confirmed `ReadContentBlockPayload` behavior.
- `archive/Active_Plans.md` — former consolidated plans; §3 V3 spec content is superseded by `wire/ReplicationGrammar.md`, open items live in `STATUS.md`.
- `archive/PLAN - Payload Verification.md`, `archive/PLAN - Client Message Ack Handling.md` — merged history.
- `archive/INFO - Offsets.md` — ASLR session-dependent VAs; only RVAs stable. Superseded by `ida/IDA_Functions_And_Offsets.md`.
- `archive/PhaseA_V3_Start_Offset_Confirmed.md` — the 4140-offset confirmation (findings now in `wire/ReplicationGrammar.md` §3).
- `archive/PhaseB_NetProperties_Extraction.md` — 6a-era extraction; canonical schema is `schema/PhaseB_Schema_Extraction_AoCPlayerController.md`.

Also archived 2026-08-13: `_INDEX.md` (this file's predecessor), `PLAN - Grammar Allignment.md`
(Phases A–E executed/superseded by `wire/ReplicationGrammar.md` + `STATUS.md`),
`SMOKE - M7 Proof-of-Loop Runbook.md` (merged into `docs/RUNBOOK-live-client.md`).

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
