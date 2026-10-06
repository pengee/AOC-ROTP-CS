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
set AOC_SEND_SULV_ACK=1     :: EXPERIMENTAL (DEFAULT-OFF 2026-09-30): the C++-RE-derived ack bunch is NOT parseable by the live client on the PC's ch3 actor channel - the first live delivery made it log "ReadContentBlockPayload FAILED ... Closing connection" and disconnect to character select. The July capture then showed the real server barely uses ch3-reliable during streaming at all - the ch14 world-streaming channel is the gate, not this ack
set AOC_DUMP_CS=1           :: diagnostic: dump the first 30 post-handshake C→S packets
```

> **AOC_SEND_WORLD_STREAMING** (DEFAULT-ON 2026-10-01, S2): after the spawn burst the
> server opens the world-streaming channel ch14 with the capture's pkt#62 open bunch
> (actor-open, partial-initial, pme=1, EName[102]) carrying the 7-entry export section -
> Goblin CDO pair, map chain, `_Generated_` sub-level actor chain, 4 AoC components of
> actor 0x92610 - BitDiff byte-exact vs the capture (`WorldStreamingEmitterTests`). This
> is THE streaming gate: without it the client never registers the `_Generated_` sub-level
> packages and no terrain streams. Run 1 (2026-10-01) proved the open works end-to-end
> (exports consumed bit-exactly, sub-level packages MAPPED, SULV storm ended); the bunch now
> also carries the partial-FINAL continuation (SNA of the channel actor 0x92610 / Goblin CDO
> archetype) so the parked chain completes. Set `AOC_SEND_WORLD_STREAMING=0` to A/B.

> **AOC_SEND_TERRAIN** (DEFAULT-ON 2026-10-04, the terrain-cell emitter): after the ch14
> pair the server opens the terrain channel ch114 with the capture's pkt#680 open bunch
> (actor-open, partial-initial, pme=1, EName[102]) carrying the 8-entry export section -
> the Guard_Soldier CDO pair, the LandscapeStreamingProxy terrain chain (_Generated_/
> 0SCCYK8PS0M23WC7XLY6GA1AX -> LSP_..._1_12_26_0 -> LandscapeHeightfieldCollisionComponent
> _10584, NoLoad=TRUE on every link), and 6 AoC components of the channel actor 0xD16 -
> BitDiff bit-exact vs the capture (TerrainStreamingEmitterTests.
> Ch114OpenBunch_BitDiff_VsCapture), followed by the partial-FINAL continuation (SNA of
> actor 0xD16 / the Guard_Soldier CDO archetype / the chain's own PersistentLevel). Decode:
> Ch114OpenDecode -> Debugging/output/ch114_open_decode.txt. Set `AOC_SEND_TERRAIN=0` to A/B.

> **AOC_SEND_PAWN_APPEARANCE** (DEFAULT-ON 2026-10-05, P2 the visible pawn): extends the ch4
> pawn open with the 7th export leaf (stably-named "Character Appearance", pawn+18, the
> run-6 actor-outer + HasChecksum leaf shape) and the 8th/FINAL content block
> [bHasRepLayout=1][bIsActor=0][full128 SubGUID][bStablyNamed=1][SIP(0)] - payload EMPTY,
> byte-shape identical to the 5 proven stably blocks (v2b, 2026-10-06b).
> ENVELOPE HISTORY: v1 (raw morph array) and v2 (the genuine-shape [1][SIP 65][4B][u16 32]
> [32 zeros][SIP 0][4B] section) both died in the client's dispatcher
> (sub_3F2A2A0 -> sub_3F2F820): the terminator-checked initial property section
> (sub_44E4A40, the "Invalid property terminator handle" reader: [1 bit v30][SIP handle0]
> [4B if v30] then [u16 pb][value][SIP next][4B if v30] until a 0 handle) is gated on the
> block's bHasRepLayout-derived bool, and any nonzero payload under hasRep=1 must satisfy
> the class's parent-command walk (live: Handle=20 with v1 - the v1 byte0 0x52 bit0 fed the
> v30 read; Handle=65 with v2 - the walk never matched command 65). The GENUINE appearance
> blocks ride hasRep=0 (regions 959/962 walk hasRep=0), so the client skips the initial
> section and reads the payload as a sub_3F2DC60 change stream - the 83 morph weights live
> THERE (v3, with "RandomChar" at rpc+879 of the 7313-bit tail). Zeros are safe under BOTH
> interpretations: v30=0 -> SIP 0 -> empty walk -> success, and the change loop ends on the
> zero handle. Tests: PawnAppearanceEmitterTests (4/4) + AppearanceTerminatorWalk (the
> genuine-payload decode and the v1 Handle=20 reproduction). Set
> `AOC_SEND_PAWN_APPEARANCE 0` to A/B against the run-16 shape (the OFF path is byte-identical).
> LIVE ORACLE (v2b): NO "Invalid property terminator handle", no disconnect, the client binds
> CharacterAppearanceComponent (the "Character Appearance" sub-object + "creating new
> replicator" lines) and the pawn body renders with the DEFAULT appearance (morph weights
> are not yet sent - v3 = the hasRep=0 change-stream decode); zero new warnings / zero
> RepIndex errors. The REN_M/KAE_M mesh-set lines may not fire until v3 feeds the morphs.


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

### 7. Run the streaming (S1) gate

```bat
python Debugging\m6_streaming_gate.py "%LocalAppData%\AOC\Saved\Logs\AOC.log"
```

Exit code `0` = PASS, `1` = FAIL. Checks the 2026-09-30 spawn-ledger failure signatures are
gone (S1 reliable-transport fix: per-channel chSeq tracker + resend-until-acked + fresh OutSeq
per packet - see `docs/STATUS.md` S1 entry):

| Check | Target |
|-------|--------|
| `Queuing bunch with unreceived dependency` | 0 (a lost bunch used to park the whole ch3 stream behind seq 335 forever) |
| `Received outdated bunch` (ch >= 3) | 0 (the NPC emit used to send chSeq 0 on ch4 and get discarded) |
| `NetFaultState` PersistentFault | 0 |
| `Bunch header overflowed` | INFO ONLY - benign sentinel-tail parse, client continues (dispositioned 2026-09-30, not fixed by design) |
| `_Generated_` sub-level load lines | INFO - the streaming-unblocked prize; terrain rendering is confirmed visually |

The offline audit that diagnosed the stall lives in `Debugging/audit_spawn_ledger.py`
(decodes `Debugging/output/aoc_spawn_dump.txt` + correlates the client log into a per-bunch
sequence ledger: `Debugging/output/s1_spawn_ledger.txt`).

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
  296-bit transform (P6.2, 2026-09-29 — SNA ends at 680, the A1 = one real H4 bTearOff=false
  entry, all sub-object interiors SIP(0), content stream = 1538 bits; the capture-constant
  payload lengths survive as documentation only). Player-pawn no-fail + render status
  lives in `docs/STATUS.md` / `plans/PLAN - Roadmap.md` (M5/M6).

### M6 session 1 status (2026-09-30, run 6) — CLOSED (render gate passed)

Run 5 evidence (superseded by run 6 above, kept for the chain): the client **entered the game world** — ch3 PC + ch4 PlayerPawn_C_2147479043
(the archetype export pair resolved through the static-form registration) + ch5 PS spawned;
zero "Invalid replicated field" failures (the run-4 A1 bTearOff-entry fix); the client sent
`ServerAcknowledgePossession`; the pawn rendered its presence marker (the PLAYER nameplate —
`NameplateComponent`, a BP SCS component instanced client-side) at the exact SpawnProfile
coordinates (sentry Location X=-777664.500 Y=616578.700 Z=15952.000). The client ran ~37 s
in-world, then crashed (0xC0000005 AV read [0x8], RVA 0x3b82896 → sub_673E1D0 "UISave_v9"
with a NULL object from sub_6ADCF80's v8=NULL path) — a client-side null-deref on incomplete
world state (no HUD/UI wiring), not a wire-grammar bug. Two named residuals: the
`Error reading RepIndex` logged noise (the A1 entry's 5-bit handle Max=31 vs the client's
RepLayout width — graceful, the payload is consumed harmlessly) and the pawn's 6 component
blocks skipped — FIXED and PROVEN in run 6: the component export leaves carry the pawn
ACTOR as their outer + HasChecksum (the real server's 0x06/0x07 form) and ALL 6 resolved
with real sub-object paths (`PlayerPawn_C_2147479043.<name>`; the client log names the real
classes: CharacterSecondaryInfo, PlayerInfo, PlayerCombatInfo, AoCAbilityComponent,
AoCStatsComponent). Run 6 also confirmed the crash is stable and movement-triggered:
the viewport mouse-capture toggle (the input-mode flip) precedes the crash and ZERO
ServerMove bunches reach the wire. World terrain + UI + this client-side crash = post-M6
scope. M6 CLOSED 2026-09-30.

### M6 fallback ladder (if the pawn open bunch-fails)

The pawn A1/component payload interiors are the client's per-class command-table data
(uncracked Mode-A grammar — no FH events on those blocks; PawnBlockTrailingDiag). If the
M6 session shows `ObjectReplicatorReceivedBunchFail` or `Invalid replicated field` on the
pawn channel, try in order (each is a one-line change in `PawnV3BlockGenerator`):
1. As shipped since run 4: the A1 = one real H4 bTearOff=false entry
   (SIP(14) + WriteSerializeInt(4,31) + SIP(1) + 1 bit); component/D interiors = SIP(0)
   (property-less sub-object blocks — the PC-live-proven 2026-08-28 shape).
2. If `Invalid replicated field 0` fires on the A1: shrink the A1 payload to SIP(0)
   (a property-less channel-actor block — the P6.1b-legitimate shape) and keep the
   component blocks; the 7-block positions shift but stay self-consistent.
3. If the component blocks fail: shrink them to SIP(0) the same way (the PC emitter's
   live-accepted 2026-08-28 shape).
4. If the component blocks stay "Stably named sub-object not found" after the run-5
   actor-outer fix: flip the component export leaves' NoLoad to false (the eager-load
   path, proven for the PC class chains + the pawn asset pair — BuildPawnExportEntries).
