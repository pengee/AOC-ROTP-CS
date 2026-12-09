# DOX — Aoc.GameServer

## Purpose

UE5 game server emulation. Handles StatelessConnect handshake (HMAC-SHA1 cookie), NMT control-channel bunches (Welcome/Challenge/NetGuidAssign), actor replication (spawn/delta/destroy), world clock, and broadcasting to connected clients.

## Ownership

- `Net/` — ClientSession, GameServer orchestrator, NativeConnectSequencer, NetGuidAllocator, NmtDispatcher/Opcodes, StatelessConnect cookie exchange, UdpGameTransport
- `Wire/` — S→C game packet framer (GamePacketBuilder/Parser), FIntrepidNetworkGUID, NMT bunch builders, PackageMap exporter
- `Protocol/` — Schema-driven actor builder (Emit/ + Schema/), PlayerPawnSplicer, NameUpdateBunch, SpawnEmitters
- `Replication/` — BroadcastManager (20 Hz tick), VisibilityManager (flat all-see-all), PacketEmitter interface
- `World/` — WorldClock, EventBus, ActorRegistry, SimulationActor; SHARED STATE: `SharedWorldClock.cs` (the ONE-CLOCK LAW - h260 + ch6 ord23 + CooldownInst ride it), `Abilities.cs` (trigger grammar: prediction math, statics fallback) + `AbilityCatalog.cs`/`AbilityCatalogImport.cs` (round 121 Generic Ability Catalog: the immutable design-state snapshot from the store + the artifact import; per-spell FACTS are catalog queries, per-spell GRAMMAR stays with the emitters - the grammar-vs-state boundary), `LevelingDesignMaps.cs`, `GameplayActorRegistry.cs`

## Local Contracts (Critical Wire-Format Rules)

These were reverse-engineered from real AOCClient.exe behavior. **Do not simplify.**

1. **AoC sentinel bit before UE5 termination.** `GamePacketBuilder.Finish()` writes `WriteBits(1,1)` then `AddTermination()`. Missing the sentinel → client silently drops every game-data packet.

2. **S→C custom field is exactly 48 bits (6 bytes).** `GamePacketConstants.ScCustomFieldBits = 48`. Captured from client's `IntrepidExtRaw[0:6]`. Must be gated on `cs.CustomFieldCaptured`. A 7-byte field mis-aligns every S→C bunch → client logs "Bunch header overflowed" → no spawn.

3. **Jitter = 1023** (max) on synthesized S→C packets (`WritePacketInfo(true,1023,false)`). Jitter 0 deviates from client expectation.

4. **`GamePacketParser` reads jitter only `if (HasPktInfo)`.** Reading unconditionally mis-aligns hasPktInfo=0 packets by 10 bits.

5. **`BuildGamePacket` advances `cs.OutSeq` internally.** Callers must NOT also increment it.

6. **NMT control bunches MUST have `bControl = 1`.** Sending NMT Challenge/Welcome with `bControl = 0` → client treats them as replication bunches → never opens server→client control channel → **stalls at Hello**.

7. **Handshake timestamp mismatch is logged, not enforced.** Log warning only.

8. **Spawn bunches (Session-G) carry `bControl = 1` — this is CORRECT, not a bug.**
   Actor-open bunches for PC / Pawn / PlayerState / Possession / NameUpdate open a channel, and UE5
   always sets `bControl = 1` on the opening bunch (C++ `actor_builder.cpp`: "channel-open bunches carry
   bControl=1"; confirmed `pc_emitter.cpp:247`, `player_pawn_emitter.cpp:690`, `player_state_emitter.cpp:221`).
   Do NOT "fix" these to `bControl = 0`.
9. **HISTORICAL (P1-era): `NativeConnectSequencer` once read `captured_pc_tail_bytes.bin` at runtime.**
   The PC tail is GENERATIVE today (`PcV3BlockGenerator` walk chains); no production code reads
   `captured_*.bin` fixtures - the .bin survives test-only (`SpawnTailSubstitutionInspectTests`).
   The RULE still stands: the spawn path must never swallow an exception - the original bug hid a
   `DirectoryNotFoundException` inside a `Task.Run` and the client silently hung at `Channels:3`.
   Log every spawn-path failure loudly.
10. **Channel-3 reliable ordering is load-bearing.** `PlayerPawnSplicer.AllBunches` emits Possession
    (seq 955) BEFORE NameUpdate (seq 956) ⇒ monotonic `954 → 955 → 956`. Out-of-order Possession makes the
    client drop the channel.
11. **5-second delay after `MapLoaded`.** `NativeConnectSequencer` waits ~5s after the client reports map
    load before sending spawn bunches (avoids racing level-streaming; timing was not the original root cause).
12. **`IsControl` stays `true` on spawn bunches** — see point 8. The only `bControl = 0` bunches in the spawn
    sequence are the NMT control-channel bunches (point 6).
13. **FNetBunch DataStartBit must be set AFTER reading BunchDataBits.** The BunchDataBits SIP read itself advances the reader position. Setting DataStartBit before the SIP read captures a stale offset -> content window starts too early, mis-aligning all block walks. PacketParser.cs line 182: bunch.DataStartBit = reader.Position (after BunchDataBits read at line 174).


## Work Guidance

- Tests use captured `.bin` fixtures in `Aoc.GameServer.Tests/Resources/` for comparison.
- `GameServerHostTests` drives a real UDP handshake and asserts 5 spawn game-packets received.
- **LEGACY format (`[1][1]`) is generated, not spliced.** `WriteRepLayoutBlock` emits
  `[SerializeInt(handle, 37)] [SIP(payloadBits)] [value]` matching IDA `sub_143F2DC60`
  (reader port: `ActorRootReader.DecodeProperties`).
  No captured fixtures are used for RepLayout content.
- **Actor-root format (`[0][1]`) — implemented (Phase 2).** The SIP command-tree decoder is
  `ActorRootReader.Decode` (`Aoc.Protocol/Replication`, IDA `sub_1444E55B0` /
  ReceiveProperties_r). Grammar owner: `docs/wire/ReplicationGrammar.md` §2.5.
- **Emitter capture-status (2026-08-18, standing Option-2 no-captured-bytes rule):**
  - `PcV3BlockGenerator` — **fully synthetic** (no captured bytes; clean SNA, `[1][1]` no-SIP
    root props, `[0][1]` terminator).
  - `PlayerStateV3BlockGenerator` — **fully synthetic** (genuine 5-block + terminator topology,
    minted GUIDs, no residual).
  - `PawnV3BlockGenerator` — **still embeds `PawnSpawnTemplate` captured-constant blobs**
    (`B1Tail`/`B4Pre`/`B5Payload`/`B7Payload`/`B8Tail`/`B9Payload`, transform `Residual`,
    `Hash64`). P2 (approved 2026-08-18, IDA-grounded) replaces these with schema-generated
    first-principles content — see `STATUS.md` open item "P2".
- `SerializeNewActor` succeeds, channel 3 opens. Current spawn/replication state + env-var
  gates: `docs/STATUS.md`; spawn wire format: `docs/wire/V3_Spawn_Wire_Format.md`.

## Verification

```
dotnet test src/Aoc.GameServer.Tests
```

Includes: ActorBuilderTests, GameServerHostTests, GameServerTests, NetGuidTests, NmtBuilderTests, SpawnNameResolutionTests, WorldSimTests.

## Child DOX Index

No child DOX files. Each subdirectory (Net/, Wire/, Protocol/, Replication/, World/) is straightforward given the contracts above.
