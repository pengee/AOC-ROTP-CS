# Debugging/ — Scratch Analysis and Captured Output

## Purpose

Working area for analysis scripts (mostly Python one-shots), long-lived analysis tools
(`m7_smoke_gate.py`, `correlate.py`, `log_analyzer.py`, …), and captured output. All
gen/test dumps go to `Debugging/output/` — never `%TEMP%`.

## Ownership

- `Debugging/README.md` — registry: active tools + archived one-shots.
- `Debugging/DOX_AGENTS.md` (this file) — rules for the tree.
- `Debugging/output/` — generated dumps/captures (regenerable).
- `Debugging/archive/` — retired one-shots (byte-identical after the move).

## Local Contracts

- Dumps, traces, and test outputs land in `Debugging/output/`. Never `%TEMP%`.
- Long-lived tools (referenced by docs/runbooks, re-run across sessions) stay at the
  top level and are listed in the registry.
- One-shot scripts (single investigation, no ongoing use) move to `Debugging/archive/`
  when the investigation closes; the archive is not edited afterward.
- `Debugging/output/` content is regenerable; any files tracked there are evidence
  snapshots cited by docs.

## Work Guidance

- During an investigation: write scripts at the `Debugging/` top level, dump to
  `Debugging/output/`.
- At closeout: if the script is a one-shot, move it to `Debugging/archive/` and add a
  registry row; if it is now a long-lived tool, add a registry row at the top level.

## Verification

- Registry matches directory contents (active vs archived).
- No new dumps outside `Debugging/output/`.

## Child DOX Index

- None.
