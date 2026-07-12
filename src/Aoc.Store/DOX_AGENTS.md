# DOX — Aoc.Store

## Purpose

Persistent storage layer for the emulator. EF Core + SQLite backing a single-file database. Stores characters, worlds, and character selections. All store operations go through `IEmulatorStore` interface, with `CharacterStore` as the concrete EF Core implementation.

## Ownership

- `IEmulatorStore.cs` — Store interface (worlds, characters, selections, tokens)
- `CharacterStore.cs` — EF Core + SQLite implementation (singleton-safe, `busy_timeout`)
- `EmulatorDbContext.cs` — DbContext: `Characters`, `Worlds`, `Selections` DbSets + schema config
- `Character.cs` — Persistent character entity (ID, name, archetype, race, gender)
- `World.cs` — Persistent world entity (ID, display name, availability, fullness)
- `Selection.cs` — Persistent selection entity (character ID, token, client key)

## Local Contracts

- **`EnsureCreated()` only.** No EF Core migrations. Schema changes require deleting the DB file (default: temp file, or `data/emulator.db` under content root).
- **Singleton registration.** `CharacterStore` is registered as a singleton. Concurrent access is handled via `busy_timeout` per-connection.
- **Interface-driven.** All consumers depend on `IEmulatorStore`, not `CharacterStore` directly. Allows swap to a different backend.
- **Seed data** lives in `Aoc.Server/data/characters.json`, not in the store project. The store only provides CRUD — seeding is the host's responsibility.
- **`busy_timeout`** on the SQLite connection string prevents locking under concurrent access. Keep this if changing connection settings.

## Work Guidance

- Adding a new entity? Create the model class, add a `DbSet<T>` to `EmulatorDbContext`, add the interface method to `IEmulatorStore`, implement in `CharacterStore`, then delete the DB file to regenerate schema.

## Verification

```
dotnet test src/Aoc.Store.Tests
```

## Child DOX Index

None. Single project, no subdirectories.
