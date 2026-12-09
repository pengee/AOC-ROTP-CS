# DOX — Aoc.Store

## Purpose

Persistent storage layer for the emulator. EF Core + SQLite backing a single-file database. Stores characters, worlds, the archetype/race lookups, and the generic ability design catalog (round 121). All store operations go through `IEmulatorStore` interface, with `CharacterStore` as the concrete EF Core implementation.

## Ownership

- `IEmulatorStore.cs` — Store interface (worlds, characters, lookups, abilities, played)
- `CharacterStore.cs` — EF Core + SQLite implementation (singleton-safe, `busy_timeout`) + the hand-rolled `MigrateSchema` (feature-detect via `sqlite_master`/`PRAGMA table_info`, inline DDL; idempotent; round-number comments)
- `EmulatorDbContext.cs` — DbContext: `Characters`, `Worlds`, `Archetypes`, `Races`, `Abilities` DbSets + schema config (unique `Character.CharacterId`; `Ability` natural TEXT PK + unique nullable `DesignGuid`)
- `Character.cs` — Persistent character entity (ID, name, archetype, race, gender, last-played)
- `World.cs` — Persistent world entity (ID, display name, availability, fullness)
- `Archetype.cs` / `Race.cs` — Round-37 lookup rows (wire id PK + display name; upserted at character creation)
- `Ability.cs` — Round-121 ability DESIGN row (CacheDB record name PK, nullable wire design guid, display/description, cooldown expr + resolved base, `DetailJson` verbatim remainder)

## Local Contracts

- **`EnsureCreated()` only.** No EF Core migrations. Fresh DBs come from the model; EXISTING DBs are brought forward by `CharacterStore.MigrateSchema` (the ONLY sanctioned schema-change mechanism — add a `CREATE TABLE`/`ALTER` block mirroring what `EnsureCreated` would generate). Deleting the DB file remains a valid dev shortcut.
- **Singleton registration.** `CharacterStore` is registered as a singleton. Concurrent access is handled via `busy_timeout` per-connection.
- **Interface-driven.** All consumers depend on `IEmulatorStore`, not `CharacterStore` directly. Allows swap to a different backend.
- **Seed data** lives in the checked-in `src/Aoc.Server/SeedData/` (`abilities.json` — the r121 extraction artifact), not in the store project. (`data/` under Aoc.Server is the git-ignored RUNTIME dir — `emulator.db`, the XClient `characters.json` — never put checked-in artifacts there.) The store only provides CRUD — seeding is the host's responsibility (the ability catalog imports ON DEMAND via the server's one-shot `import-abilities` command, r121b; idempotent — re-run it after regenerating the artifact).
- **Declared-unenforced references.** `Characters.ArchetypeId/RaceId` and `Ability.DesignGuid`-style links carry no FK/navigation — relationships live in comments + upsert discipline.
- **The store never reads game artifacts.** No dbc/JSON parsing here; the ability artifact hand-off (JSON -> entity mapping) lives in `Aoc.GameServer.World.AbilityCatalogImport`.
- **`busy_timeout`** on the SQLite connection string prevents locking under concurrent access. Keep this if changing connection settings.

## Work Guidance

- Adding a new entity? Create the model class, add a `DbSet<T>` to `EmulatorDbContext` (+ `OnModelCreating` keys/indexes when non-conventional), add the interface method to `IEmulatorStore`, implement in `CharacterStore`, AND add the `MigrateSchema` block so legacy DB files get the table. Then run `dotnet test src/Aoc.Store.Tests`.

## Verification

```
dotnet test src/Aoc.Store.Tests
```

## Child DOX Index

None. Single project, no subdirectories.
