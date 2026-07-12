# DOX — Aoc.Services

## Purpose

gRPC service emulators for the ICS (Intrepid Connection Service) backend. Each service has a two-layer architecture: a pure `*Emulator.cs` (testable business logic, no gRPC types) and a thin `*ServiceImpl.cs` (gRPC dispatch over `IAsyncStreamReader`). Services: Auth, Launcher, Tether, XClient.

## Ownership

### Auth/

- `AuthEmulator.cs` — Mints fake HS256 JWTs, builds auth begin/steam/refresh replies
- `AuthServiceImpl.cs` — Dispatches unary + bidi auth stream messages

### Launcher/

- `LauncherEmulator.cs` — NDA, connection infos, patching V1/V2, echo
- `LauncherServiceImpl.cs` — Dispatches unary + bidi launcher stream

### Tether/

- `TetherSession.cs` — Builds open-session/close/echo tag dictionaries (`TetherAuthTags`)
- `TetherServiceImpl.cs` — Dispatches bidi tether stream

### XClient/

- `XClientEmulator.cs` — Worlds, characters CRUD, play lifecycle, shop handoff (947 lines)
- `XClientServiceImpl.cs` — Dispatches bidi XClient stream
- `RawProtoCodec.cs` — Hand-rolled protobuf codec for character blobs (no libprotobuf dependency)
- `StoredCharacter.cs` — In-memory character model
- `WorldConfig.cs` — World configuration model (ID, display name, fullness, queue)

## Local Contracts

- **Emulator/ServiceImpl split.** `*Emulator.cs` contains all business logic, takes/returns generated proto types, and is fully testable. `*ServiceImpl.cs` is a thin gRPC dispatch layer. **Do not merge them.**
- **Hand-rolled protobuf** (XClient `RawProtoCodec`) — varint + wire-type-2 only. Keep a tolerant decoder that skips fixed64/fixed32/unknown fields. Do not add a `libprotobuf` dependency.
- **Proto sub-fields are `null` until assigned.** Every `Reply.SystemData` access requires `new SystemData { ... }` first.
- **JWT tokens are fake HS256.** `AuthEmulator` uses `RandomHex` + `HmacSha256` — no real crypto keys. Mirror the C++ `random_hex`/`generate_cookie`.
- **`TetherAuthTags.AuthEndpoint` MUST point at the gRPC/HTTPS port (5001)**, not the REST-only 5000. The client uses this as its gRPC ICS target.
- **PlayReply.GameConnectionString** uses the configured game port (default `7229`, config reconciles from `GamePort`).

## Work Guidance

- New gRPC service? Copy the Auth/XClient pattern: add `*Emulator.cs` + `*ServiceImpl.cs` in a new subdirectory, register in `Aoc.Server/Program.cs`, add tests in `Aoc.Services.Tests`.

## Verification

```
dotnet test src/Aoc.Services.Tests
```

Includes: `AuthEmulatorTests`, `LauncherEmulatorTests`, `TetherSessionTests`, `XClientEmulatorTests`, `XClientStoreTests`.

## Child DOX Index

None. Four subdirectories (Auth/, Launcher/, Tether/, XClient/) all follow the same Emulator/ServiceImpl pattern.
