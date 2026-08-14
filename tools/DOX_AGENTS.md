# tools/ — Standalone Analysis Tools

## Purpose

Standalone C# console tools plus a few Python analysis scripts for schema extraction
and wire analysis, kept out of the server runtime. Current tools: `EmitGen`
(spawn-emitter codegen), `SchemaGenerator` (Python: net-property schema extraction),
`WireFormatAnalyzer` (replay/chat-packet walks).

## Ownership

- `tools/README.md` — registry: one row per tool (purpose, how to run, inputs/outputs).
- `tools/DOX_AGENTS.md` (this file) — rules for the tree.

## Local Contracts

- Every C# tool is a project in `AOC-ROTP-CS.sln`; every tool (C# or Python) is a row
  in `tools/README.md`.
- No hardcoded absolute paths: tools take command-line arguments with repo-relative
  defaults, so they run from any checkout without editing.
- Tools are analysis-only: they may read fixtures/evidence but are never referenced by
  `src/` runtime code.

## Work Guidance

- New tool: add the project, add it to the `.sln`, add a registry row, and give it
  repo-relative default paths — all in the same commit.
- One-shot scripts that don't deserve a tool project belong in `Debugging/` (see
  `Debugging/DOX_AGENTS.md`).

## Verification

- `dotnet build AOC-ROTP-CS.sln` includes every tool project.
- Running a tool with no arguments uses repo-relative defaults or prints usage — never a
  developer-machine absolute path.

## Child DOX Index

- None.
