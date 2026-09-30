# RUNBOOK — Live-Client Proof-of-Loop

> **Status:** ACTIVE (2026-08-14) · **Evidence:** `Debugging/m7_smoke_gate.py`,
> `RealPacketEmitterTests.EmitSpawn_SpawnBunch_DecodesBack_AtFixtureGroundTruth`
> **Consolidated from:** `archive/SMOKE - M7 Proof-of-Loop Runbook.md` (procedure + gate
> checks), README "Implementation notes" → "TLS / cert requirement", `docs/STATUS.md`
> env-var gates (2026-08-13 archive of the SMOKE doc).
>
> **Purpose:** drive the real `AOCClient.exe` against the emulator host and confirm the
> client **spawns and renders the proof-of-loop NPC at the fixed fixture-ground-truth
> location** — the 6a acceptance, end-to-end.
> **Scope note:** this is a *smoke* (client renders the NPC), NOT the 1:1 oracle diff.
> Anything the gate below does not check is out of scope here.

## Acceptance criteria

| # | Criterion | Evidence in `AOC.log` |
|---|-----------|------------------------|
| 1 | Client spawns the proof-of-loop NPC; no silent actor-open drop | `SerializeNewActor END` line with `ObjectId` in the NPC block (`0x03000000`, `NetGuidAllocator.KNpcBase`) on a non-PC channel |
| 2 | No `ContentBlockFail` | zero occurrences of `ContentBlockFail` |
| 3 | Client passes frame 950 | max log frame > 950 |
| 4 | Spawn bunch byte-faithful to fixture | unit (no client needed): `RealPacketEmitterTests.EmitSpawn_SpawnBunch_DecodesBack_AtFixtureGroundTruth` |
| 5 | ACK path exercised | `AOC_SEND_ACK_GOODMOVE=1` + `AOC_SEND_SULV_ACK=1` enabled (M4); retransmit-storm absence is a secondary observation |

## Prerequisites

1. **TLS cert.** The client verifies the server cert (`bVerifyPeer=true`) and connects its
   gRPC ICS channel to the tether `auth_endpoint` (5001). The server cert must
   (a) chain to a CA the client trusts, (b) carry `SAN: IP:127.0.0.1` (the client connects
   by IP), and (c) be loaded with a persisted private key so Schannel can use it
   (`IcsCertificateLoader.PersistForSchannel` re-exports to PFX + `PersistKeySet`). The
   **AOC-Emu Root CA must be installed** in the client machine's `Root` store
   (CurrentUser and/or LocalMachine). The CA-signed bundle is
   `src/Aoc.Server/certs/server.pem` (gitignored; regenerate via `regenerate.ps1` if
   missing; path configurable via `IcsCertPemPath`/`IcsCertPath`/`IcsCertKeyPath`).
2. **Game client present** at
   `D:\DEV\AOC\GameFiles\Game\AOC\Binaries\Win64\AOCClient-Win64-Shipping.exe` (the
   launcher's `GameExecutables` "original"; adjust `LauncherConfig.cs` if relocated).
3. **Builds current:** `dotnet build AOC-ROTP-CS.sln` — at minimum `Aoc.Server`,
   `Aoc.Launcher`, `Aoc.GameServer`.
4. **Verbose client logging** on: `LauncherConfig.EnableVerboseLogging = true` (default) —
   the launcher writes `[Core.Log]` `LogNetTraffic`/`LogNetPackageMap` etc. at VeryVerbose
   into the client's `%LocalAppData%\AOC\Saved\Config\WindowsClient\Engine.ini` before
   launching.

## Procedure

### 1. Set the environment gates

```bat
set AOC_SPAWN_NPC=1         :: seed: spawn ONE NPC at the fixture ground-truth location
set AOC_SEND_ACK_GOODMOVE=1 :: M4: reply to the client's ServerMove acks
set AOC_SEND_SULV_ACK=1     :: M4: ack level-visibility (SULV) changes (DEFAULT-ON since 2026-09-28 — explicit set redundant but harmless)
set AOC_DUMP_CS=1           :: diagnostic: dump the first 30 post-handshake C→S packets
```

Full gate table (all `AOC_*` vars, defaults, effects): `docs/STATUS.md` → "Env-var gates".

> **AOC_DUMP_CS=1** writes `Debugging/output/cs_capture_<ts>.log`: for each of the first
> 30 C→S game-data packets (hello/login/netspeed/join), the raw hex + the lenient packet
> header (seq/ack/hist/pktinfo/jitter/srvframe/bunchStartBit) + the strict `BunchScanner`
> result (per-bunch ch/reliable/BDB/opcode). When the client never enters the world (no
> Welcome after the login), this file is the artifact that pins a C→S header misparse —
> feed it to `Debugging/output/walk_cs_packets.py` for the bit-level walk.

### 2. Start the emulator host

```bat
dotnet run --project src/Aoc.Server
```

Wait for the host to report its ports (HTTP 5000 launcher REST, gRPC 5001 tether auth,
UDP 19021 tether). The host seeds the NPC into the world registry at startup
(`GameServerHost.SeedProofOfLoopNpc`, gated by `AOC_SPAWN_NPC=1`); the NPC is emitted to
each connecting client by the 20 Hz tick once the world is ready.

### 3. (Optional) Attach x64dbg for the block-header check

`archive/Active_Plans.md` §6.1: attach x64dbg to the client and verify the actor-open
block header decodes as proper SIP values, not garbled hex. This is a debugging aid; the
automated gate (step 6) is the actual pass/fail.

### 4. Launch the client

```bat
dotnet run --project src/Aoc.Launcher -- launch --auto test222:test
```

(`test222:test` = emulator credentials; `--auto` logs in then launches. Equivalent:
`dotnet run --project src/Aoc.Launcher -- login test222 test` then
`dotnet run --project src/Aoc.Launcher -- launch original`.)

### 5. Let the client run past frame 950

Watch the client log for the level-load stall window; the player spawn processing happens
after frame 950 (`archive/Active_Plans.md` §6.2). The NPC spawn follows the player spawn
(sequencer `OnClientWorldReady` → `BroadcastManager` → `RealPacketEmitter.EmitSpawn`).

Client log location (JSON-lines, `LogNetTraffic`/`LogNetPackageMap`):
`%LocalAppData%\AOC\Saved\Logs\AOC.log`.

### 6. Run the automated gate

```bat
python Debugging\m7_smoke_gate.py "%LocalAppData%\AOC\Saved\Logs\AOC.log"
```

Exit code `0` = PASS, `1` = FAIL (any check), `2` = log missing/unreadable.

## Gate checks (what must hold)

| Check | Marker / condition |
|-------|--------------------|
| NPC spawn marker | `SerializeNewActor END` with `ObjectId ∈ [0x03000000, 0x03000000+256)` (NPC block, first seed slot = `0x03000000`) on `Channel != 3` |
| NPC channel opened | a `bOpen Bunch, Channel N` line for the NPC's channel (allocator pool `[4,99]`) |
| Frame 950 passed | max `"frame"` value > 950 |
| Zero `ContentBlockFail` | no message contains `ContentBlockFail` |
| Zero `SubObj: Null` | no message contains `SubObj: Null` |

The NPC's ObjectId is deterministic: `NetGuidAllocator.AllocateNpcGuid()` returns
`KNpcBase + slot*256`, first slot = `0x03000000`. The location itself is not printed by
the client, so the *exact* render point is proven by the unit decode-back test
(`RealPacketEmitterTests.EmitSpawn_SpawnBunch_DecodesBack_AtFixtureGroundTruth` →
`[-777664.5, 616578.7, 15952.0]` cm, the proof-of-loop constants in `SpawnEmitters`); the
gate proves the client accepted and instantiated the actor (spawn marker + no
content-block failure).

## Troubleshooting

| Symptom | Likely cause / action |
|---------|-----------------------|
| Gate: no NPC spawn marker | Actor-open bunch silently dropped. Check the client log for a `bClose`/channel error around the spawn seq; confirm `AOC_SPAWN_NPC=1` was set before the host started (the seed runs at host startup) |
| `ContentBlockFail` after the NPC | Export section / content-block grammar desync (V3 `[1][0]` block work). Reproduce with the fixture-first debug: the `AOC_SPAWN_V3_*` gates or `Debugging/correlate.py` |
| Client never passes frame 950 | Level-load stall / ACK-window drop (see `docs/STATUS.md` open items). Verify `AOC_SEND_ACK_GOODMOVE=1`; check the M5 ACK counters on the host |
| `NMT_Close` / channel close right after open | chSeq mismatch or client rejected the channel name. Compare `LastOutgoingReliableChSeq` vs the client's expected `CheckSequence` |
| TLS handshake failure at launch | Cert not trusted by the client machine — re-run `regenerate.ps1` + reinstall the AOC-Emu Root CA into `Root`; confirm `SAN: IP:127.0.0.1` |

## What this runbook does NOT prove

- 1:1 oracle diff against the 88 fixture-backed channels (M1 + Area R).
- Property-delta replication (M2) — the NPC spawns with an empty content section.
- Rotated spawns — this run spawns with yaw=0 to sidestep the known
  `WriteCompressedShort` rotation divergence (open for M2).
- Broad world population.
- **Player-character spawn (PC/Pawn/PlayerState) live render** — this runbook gates the
  proof-of-loop *NPC* (M5, `AOC_SPAWN_NPC` / `AOC_SPAWN_NPC=1`). The player pawn spawn is a
  **separate** live gate (M6): PC + PlayerState emitters are fully synthetic (no captured
  bytes, 2026-08-18); the Pawn emitter now emits the TRUE 7-block topology with the full
  296-bit transform (P6.2, 2026-09-29 — SNA ends at 680, blocks at the capture's exact
  positions, payload interiors zero-filled at the capture bit-lengths; content stream =
  4950 bits, bit-length-identical to the capture). Player-pawn no-fail + render status
  lives in `docs/STATUS.md` / `plans/PLAN - Roadmap.md` (M5/M6).

### M6 fallback ladder (if the pawn open bunch-fails)

The pawn A1/component payload interiors are the client's per-class command-table data
(uncracked Mode-A grammar — no FH events on those blocks; PawnBlockTrailingDiag). If the
M6 session shows `ObjectReplicatorReceivedBunchFail` or `Invalid replicated field` on the
pawn channel, try in order (each is a one-line change in `PawnV3BlockGenerator`):
1. As shipped: zero interiors at the capture bit-lengths (the expected shape — exhaustion-
   clean under every candidate reader).
2. If `Invalid replicated field 0` fires on the A1: shrink the A1 payload to SIP(0)
   (a property-less channel-actor block — the P6.1b-legitimate shape) and keep the
   component blocks; the 7-block positions shift but stay self-consistent.
3. If the component blocks fail: shrink them to SIP(0) the same way (the PC emitter's
   live-accepted 2026-08-28 shape).
