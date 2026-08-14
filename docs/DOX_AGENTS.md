# docs/ — Documentation Tree

## Purpose

Canonical documentation for the emulator: wire formats, schema extractions, IDA
references, active plans, dated evidence, and read-only archive. `docs/INDEX.md` is the
single entry point; `docs/STATUS.md` is the single owner of "current state" (what works /
what's open / env-var gates / test counts).

## Ownership

- `docs/DOX_AGENTS.md` (this file) — rules for the tree.
- `docs/INDEX.md` — lists every file under `docs/`; enforced by `Aoc.DocTests`.
- `docs/STATUS.md` — current state; updated in the same commit as the owning canonical doc.
- `docs/wire/`, `docs/schema/`, `docs/ida/` — canonical docs, one owner per topic (INDEX table).
- `docs/plans/` — active plans only.
- `docs/evidence/` — dated tool output / live captures cited by canonical docs.
- `docs/archive/` — read-only history.

## Local Contracts

- Every file under `docs/` is listed in `docs/INDEX.md`. Unlisted or dangling paths fail
  `Aoc.DocTests`.
- Every canonical doc starts with a status header:
  `> **Status:** CONFIRMED|RESOLVED (date) · **Evidence:** …`
- Supersession: an overturned claim moves to a `## Superseded` section **in the same
  file**, with a one-line reason + date. No stacked correction banners across files.
- One owner per fact. If two docs state the same fact, one owns it and the other links.
- Wire facts must match the code. Tie-break: code constants → latest dated evidence →
  IDA decompile → older walker output.
- `docs/archive/` is byte-identical: no edits, no new findings. Update the canonical doc
  instead.
- `docs/evidence/` files get citation-path fixes only (no content re-derivation).
- Test-suite counts live only in `docs/STATUS.md` (individual test names/passing notes in
  wire docs are fine; suite totals are not).
- Never recreate a phantom plan: if a doc references a plan file that no longer exists,
  fix the reference; do not re-create the plan file.

## Work Guidance

- When a wire fact changes: update the owning canonical doc and `docs/STATUS.md` in the
  same commit.
- New evidence → `docs/evidence/<name>_<tag>.md` with a dated header; cite it from the
  owning canonical doc.
- New plan → `docs/plans/PLAN - <Name>.md`; on completion, move it to `docs/archive/` and
  update `docs/INDEX.md` in the same commit.
- `docs/RUNBOOK-live-client.md` is the live-client procedure (prereqs, cert, env gates,
  launch, gate checks, troubleshooting) — keep it current when any of those change.

## Verification

- `dotnet test src/Aoc.DocTests` — INDEX coverage, backticked-path resolution, status
  header and supersession regression guards.

## Child DOX Index

- None.
