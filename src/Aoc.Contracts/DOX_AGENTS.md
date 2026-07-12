# DOX — Aoc.Contracts

## Purpose

gRPC protobuf contract definitions shared across all services. Compiled to C# via `protobuf-net` / `Grpc.Tools`. Source of truth for all ICS message types.

## Ownership

- `Protos/ics_auth.proto` — Auth gRPC service (login, Steam auth, token refresh)
- `Protos/ics_common.proto` — Shared ICS types (status codes, SystemData, MessageWrapper)
- `Protos/ics_launcher.proto` — Launcher gRPC service (NDA, connection infos, patching)
- `Protos/ics_patcher.proto` — V1 patcher definitions (FileChange, GamePatch, GameVersion)
- `Protos/ics_patcher_v2.proto` — V2 patcher definitions (adds timestamps to V1 messages)
- `Protos/ics_tether.proto` — Tether gRPC service (bidi ProcessTetherMessage)
- `Protos/ics_xclient.proto` — XClient gRPC service (worlds, characters, play session)

## Local Contracts

- **`<ImplicitUsings>disable</ImplicitUsings>`** in `.csproj`. Proto-generated code is self-sufficient; global usings cause collisions.
- **Protobuf message sub-fields are `null` until assigned.** Always `new` a nested `SystemData`/`MessageWrapper` before setting `.Tags[...]`. Nested initializers like `SystemData = { Tags = { ... } }` throw NRE if `SystemData` is null.
- **All `.proto` files use `option csharp_namespace`.** Generated C# matches the existing namespace scheme.
- **Do not add new proto dependencies** (e.g., `libprotobuf`). The existing `protobuf-net` / Grpc.Tools toolchain handles codegen.
- **Keep `.sln` and `.slnx` in sync** when adding new `.proto` files.

## Work Guidance

- Proto changes require regenerating C# (build handles this automatically via `Protobuf` items in `.csproj`).
- After modifying a `.proto`, run `dotnet build` on `Aoc.Contracts` to verify codegen succeeds, then update consuming services.

## Verification

```
dotnet build src/Aoc.Contracts
```

## Child DOX Index

None. Single `.csproj` with `Protos/` directory.
