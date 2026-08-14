# DOX framework

- DOX is highly performant AGENTS.md hierarchy installed here
- Agent must follow DOX instructions across any edits

## Core Contract

- DOX_AGENTS.md files are binding work contracts for their subtrees
- Work products, source materials, instructions, records, assets, and durable docs must stay understandable from the nearest applicable DOX_AGENTS.md plus every parent DOX_AGENTS.md above it

## Read Before Editing

1. Read the root DOX_AGENTS.md
2. Identify every file or folder you expect to touch
3. Walk from the repository root to each target path
4. Read every DOX_AGENTS.md found along each route
5. If a parent DOX_AGENTS.md lists a child DOX_AGENTS.md whose scope contains the path, read that child and continue from there
6. Use the nearest DOX_AGENTS.md as the local contract and parent docs for repo-wide rules
7. If docs conflict, the closer doc controls local work details, but no child doc may weaken DOX

Do not rely on memory. Re-read the applicable DOX chain in the current session before editing.

## Update After Editing

Every meaningful change requires a DOX pass before the task is done.

Update the closest owning DOX_AGENTS.md when a change affects:

- purpose, scope, ownership, or responsibilities
- durable structure, contracts, workflows, or operating rules
- required inputs, outputs, permissions, constraints, side effects, or artifacts
- user preferences about behavior, communication, process, organization, or quality
- DOX_AGENTS.md creation, deletion, move, rename, or index contents

Update parent docs when parent-level structure, ownership, workflow, or child index changes. Update child docs when parent changes alter local rules. Remove stale or contradictory text immediately. Small edits that do not change behavior or contracts may leave docs unchanged, but the DOX pass still must happen.

## Hierarchy

- Root DOX_AGENTS.md is the DOX rail: project-wide instructions, global preferences, durable workflow rules, and the top-level Child DOX Index
- Child DOX_AGENTS.md files own domain-specific instructions and their own Child DOX Index
- Each parent explains what its direct children cover and what stays owned by the parent
- The closer a doc is to the work, the more specific and practical it must be

## Child Doc Shape

- Create a child DOX_AGENTS.md when a folder becomes a durable boundary with its own purpose, rules, responsibilities, workflow, materials, or quality standards
- Work Guidance must reflect the current standards of the project or user instructions; if there are no specific standards or instructions yet, leave it empty
- Verification must reflect an existing check; if no verification framework exists yet, leave it empty and update it when one exists

Default section order:
- Purpose
- Ownership
- Local Contracts
- Work Guidance
- Verification
- Child DOX Index

## Style

- Keep docs concise, current, and operational
- Document stable contracts, not diary entries
- Put broad rules in parent docs and concrete details in child docs
- Prefer direct bullets with explicit names
- Do not duplicate rules across many files unless each scope needs a local version
- Delete stale notes instead of explaining history
- Trim obvious statements, repeated rules, misplaced detail, and warnings for risks that no longer exist

## Closeout

1. Re-check changed paths against the DOX chain
2. Update nearest owning docs and any affected parents or children
3. Refresh every affected Child DOX Index
4. Remove stale or contradictory text
5. Run existing verification when relevant
6. Report any docs intentionally left unchanged and why

## User Preferences

When the user requests a durable behavior change, record it here or in the relevant child DOX_AGENTS.md

## Child DOX Index

- `docs/` — Canonical documentation tree: wire formats, schema, IDA references, plans, evidence, read-only archive. Entry point: `docs/INDEX.md`; current-state owner: `docs/STATUS.md`. See docs/DOX_AGENTS.md.
- `tools/` — Standalone analysis/emitter tools (EmitGen, SchemaGenerator, WireFormatAnalyzer). Registry: `tools/README.md`. See tools/DOX_AGENTS.md.
- `Debugging/` — Scratch analysis scripts, long-lived debug tools, and captured output (dumps go to `Debugging/output/`, never %TEMP%). Registry: `Debugging/README.md`. See Debugging/DOX_AGENTS.md.
- `src/` — Source tree. All emulator logic. See src/DOX_AGENTS.md for project breakdown.
  - `src/Aoc.GameServer/` — UE5 game server emulation (StatelessConnect, NMT, actor replication, world simulation). The most complex subsystem; has its own DOX for wire-format fidelity rules.
  - `src/Aoc.Protocol/` — Wire protocol codecs (bit reader/writer, handshake, packet parsing). Fundamental layer, no child DOX needed.
  - `src/Aoc.Services/` — gRPC service emulators (Auth, Launcher, Tether, XClient). Pure logic + gRPC dispatch split.
  - `src/Aoc.Tether/` — UDP tether ARQ transport (40-byte header, retransmit ring).
  - `src/Aoc.Store/` — EF Core + SQLite persistent storage (characters, worlds, selections).
  - `src/Aoc.Server/` — Composition root: Kestrel host, cert loading, service registration.
  - `src/Aoc.Launcher/` + `src/Aoc.Launcher.Gui/` — Console + WinForms client launchers.
  - `src/Aoc.Contracts/` — gRPC protobuf definitions (7 .proto files).
  - `src/*.Tests/` — xUnit test projects mirror each source project above.