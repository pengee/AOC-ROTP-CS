# DOX — src/

## Purpose

Source code for the AOC-ROTP-CS C# emulator. All emulator logic lives here: protocol codecs, gRPC services, UDP transports, game server simulation, persistent storage, and host wiring.

## Ownership

- `Aoc.Protocol/` — UE5 wire protocol (bit reader/writer, handshake crypto, packet parsing, replication grammar: `Wire/BunchType`, `Replication/ActorRootReader`, `ContentBlockReader`, `NetGuidExportTracker`)
- `Aoc.Protocol.Tests/` — Protocol unit tests
- `Aoc.GameServer/` — Game server emulation (handshake, NMT, replication, world simulation)
- `Aoc.GameServer.Tests/` — Game server unit + integration tests
- `Aoc.Services/` — gRPC service emulators (Auth, Launcher, Tether, XClient)
- `Aoc.Services.Tests/` — Services unit tests
- `Aoc.Tether/` — UDP tether ARQ transport
- `Aoc.Tether.Tests/` — Tether protocol unit tests
- `Aoc.Store/` — EF Core + SQLite persistent store
- `Aoc.Store.Tests/` — Store unit tests
- `Aoc.Server/` — Composition root (Kestrel host, certs, startup wiring)
- `Aoc.Server.Tests/` — Server integration tests
- `Aoc.Contracts/` — gRPC protobuf definitions
- `Aoc.Launcher/` — Console client launcher
- `Aoc.Launcher.Gui/` — WinForms client launcher GUI

## Local Contracts

All conventions from the root `AGENTS.md` apply verbatim. Key highlights relevant to any edit in src/:

- **net9.0 only.** Do not target net10.
- **`ref struct` for bit/byte readers.** Functions that advance a reader take `ref` parameter.
- **Emulator/ServiceImpl split.** Each service has a pure `*Emulator.cs` (testable, no gRPC types) and a `*ServiceImpl.cs` (thin gRPC dispatch).
- **Hand-rolled protobuf** where no `.proto` exists (tether payloads, character blobs). Varint + wire-type-2 only.
- **Proto nested fields are `null` until assigned.** Always `new` before setting sub-fields.
- **Wire-format fidelity.** Do not simplify game packet framing or handshake protocol.

## Work Guidance

Refer to the root `AGENTS.md` for detailed porting conventions, runtime architecture, and per-system wire-format rules. This file adds no additional guidance beyond the root contract.

## Verification

```
dotnet build src/Aoc.Protocol.Tests src/Aoc.GameServer.Tests
dotnet test  src/Aoc.Protocol.Tests src/Aoc.GameServer.Tests
```

The two buildable test projects must pass: Aoc.Protocol.Tests 114 + Aoc.GameServer.Tests 136 = 250.
The other four (Aoc.Services.Tests 35, Aoc.Tether.Tests 19, Aoc.Server.Tests 4, Aoc.Store.Tests 7
= 65 counted cases) are not run on this box — full-sln build/test is blocked by the Aoc.Server
DLL lock; run them when the lock clears.

## Child DOX Index

- `Aoc.GameServer/` — Game server emulation. See `Aoc.GameServer/DOX_AGENTS.md` for wire-format fidelity contracts.
- `Aoc.Protocol/` — Wire protocol codecs. See `Aoc.Protocol/DOX_AGENTS.md` for ref struct, LSB-first, termination rules.
- `Aoc.Services/` — gRPC service emulators. See `Aoc.Services/DOX_AGENTS.md` for Emulator/ServiceImpl split, fake JWT, auth endpoint rules.
- `Aoc.Tether/` — UDP tether ARQ transport. See `Aoc.Tether/DOX_AGENTS.md` for ARQ protocol, big-endian header, hand-rolled protobuf rules.
- `Aoc.Store/` — Persistent storage. See `Aoc.Store/DOX_AGENTS.md` for EF Core + SQLite conventions.
- `Aoc.Server/` — Composition root. See `Aoc.Server/DOX_AGENTS.md` for Kestrel dual-port config, cert loading rules.
- `Aoc.Contracts/` — gRPC protobuf contracts. See `Aoc.Contracts/DOX_AGENTS.md` for proto codegen rules.
- `Aoc.Launcher/` (+ `Aoc.Launcher.Gui`) — Client launchers. See `Aoc.Launcher/DOX_AGENTS.md` for shared launcher conventions.
- `Aoc.GameServer.Tests/`, `Aoc.Protocol.Tests/`, `Aoc.Services.Tests/`, `Aoc.Tether.Tests/`, `Aoc.Store.Tests/`, `Aoc.Server.Tests/` — Test projects. No DOX needed; mirror their source project's contracts.
