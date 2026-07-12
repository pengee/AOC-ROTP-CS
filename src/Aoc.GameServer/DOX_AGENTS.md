# DOX — Aoc.GameServer

## Purpose

UE5 game server emulation. Handles StatelessConnect handshake (HMAC-SHA1 cookie), NMT control-channel bunches (Welcome/Challenge/NetGuidAssign), actor replication (spawn/delta/destroy), world clock, and broadcasting to connected clients.

## Ownership

- `Net/` — ClientSession, GameServer orchestrator, NativeConnectSequencer, NetGuidAllocator, NmtDispatcher/Opcodes, StatelessConnect cookie exchange, UdpGameTransport
- `Wire/` — S→C game packet framer (GamePacketBuilder/Parser), FIntrepidNetworkGUID, NMT bunch builders, PackageMap exporter
- `Protocol/` — Schema-driven actor builder (Emit/ + Schema/), PlayerPawnSplicer, NameUpdateBunch, SpawnEmitters
- `Replication/` — BroadcastManager (20 Hz tick), VisibilityManager (flat all-see-all), PacketEmitter interface
- `World/` — WorldClock, EventBus, ActorRegistry, SimulationActor

## Local Contracts (Critical Wire-Format Rules)

These were reverse-engineered from real AOCClient.exe behavior. **Do not simplify.**

1. **AoC sentinel bit before UE5 termination.** `GamePacketBuilder.Finish()` writes `WriteBits(1,1)` then `AddTermination()`. Missing the sentinel → client silently drops every game-data packet.

2. **S→C custom field is exactly 48 bits (6 bytes).** `GamePacketConstants.ScCustomFieldBits = 48`. Captured from client's `IntrepidExtRaw[0:6]`. Must be gated on `cs.CustomFieldCaptured`. A 7-byte field mis-aligns every S→C bunch → client logs "Bunch header overflowed" → no spawn.

3. **Jitter = 1023** (max) on synthesized S→C packets (`WritePacketInfo(true,1023,false)`). Jitter 0 deviates from client expectation.

4. **`GamePacketParser` reads jitter only `if (HasPktInfo)`.** Reading unconditionally mis-aligns hasPktInfo=0 packets by 10 bits.

5. **`BuildGamePacket` advances `cs.OutSeq` internally.** Callers must NOT also increment it.

6. **NMT control bunches MUST have `bControl = 1`.** Sending NMT Challenge/Welcome with `bControl = 0` → client treats them as replication bunches → never opens server→client control channel → **stalls at Hello**.

7. **Handshake timestamp mismatch is logged, not enforced.** Log warning only.

## Work Guidance

- Tests use captured `.bin` fixtures in `Aoc.GameServer.Tests/Resources/` for RepLayout tails that aren't reverse-engineered yet.
- `GameServerHostTests` drives a real UDP handshake and asserts 4 spawn game-packets received.
- PC RepLayout property stream is still spliced verbatim from captured fixtures (`// TODO` for live-client iteration).

## Verification

```
dotnet test src/Aoc.GameServer.Tests
```

Includes: ActorBuilderTests, GameServerHostTests, GameServerTests, NetGuidTests, NmtBuilderTests, SpawnNameResolutionTests, WorldSimTests.

## Child DOX Index

No child DOX files. Each subdirectory (Net/, Wire/, Protocol/, Replication/, World/) is straightforward given the contracts above.
