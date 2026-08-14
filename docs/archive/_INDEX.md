# AOC-ROTP-CS — Wire-Format Documentation Index

> **Updated 2026-08-01.** This index is the entry point for all protocol/wire-format
> documentation. It maps the canonical **Consolidated** docs to their raw source docs,
> and marks every superseded claim. Read the Consolidated docs first; use the raw
> sources only for full decompilation context.

## Active plan (reader-first)

- **`docs/PLAN - Server_Client Grammar Parity.md`** — the approved 6-phase roadmap:
  Phase 0 docs (done) → **Phase 1 receive-path port (COMPLETE, 1a–1e)** → **Phase 2 full
  replay loop (COMPLETE, 2a–2f, 2026-08-05)** → Phase 4 chat localization (done, see
  `Chat_Wire_Format.md`) → Phase 3 oracle validation → Phase 5 emission parity (inverse).
  The reader is the deliverable; the emitter is its inverse.

## Resolution notes

- **Phase 2 (2a–2f) COMPLETE** (2026-08-05). Bunch-type classifier (`Wire/BunchType.cs`), NetGUID
  export tracker, full replay reader + structured JSON (`ReplayJsonEmitter`), and removal of the
  heuristic `V3PayloadDecoder` (2e). Canonical decoders are now `ActorRootReader.Decode`
  (actor-root SIP command tree) and `ActorRootReader.DecodeProperties` (LEGACY RepLayout).
  Known full-replay divergences (34,295 MALFORMED blocks, channel count 676 vs 362, `actor_path`
  pending export-FString capture) are Phase 3 oracle work.

- **Exports wire format RESOLVED** (2026-08-04). `ReceiveNetGUIDBunch` (`sub_427E810`)
  reads `gate(1) + count(int32)` then entries (GUID 128 + flags byte + hasPath→outer+
  FString+checksum; null-GUID ends an entry). All 15 oracle chains validate
  `consumed == bdb == BitPos`. Overturns the `<<1` shift theory, the 411-bit field mask,
  and the uint16 export-count claim. See `NetGUID_Exports_Wire_Format.md`.

- **B1 — "506" is PackageMap export, not a subobject** (2026-08-02). Closes Track-1 B1.
  Fast-array self-framing hypothesis falsified. Track-2 (FRepLayout table) proceeds.
  Consolidated into:
  `V3_Spawn_Wire_Format.md` §9A (corrected 506 reference),
  `Game_Packet_Wire_Format.md` §13.9 (falsification evidence),
  `V3_Spawn_Wire_Format.md` §4 (fast-array port status).

## Source of truth: `docs/Consolidated/`

These 7 docs are the **canonical, merged references**. All cross-link and carry a
`VERIFIED CORRECTION (2026-07-30)` banner where earlier misaligned-walker findings were
corrected by the bit-walk of `captured_pc_spawn_reassembled.bin` (V3 @4011, clean parse
ends at bit 4372).

| Doc | Covers | Raw sources merged |
|-----|--------|--------------------|
| `Active_Plans.md` | Payload verification plan, V3 content-block spec, Client ACK handling plan | `PLAN - Payload Verification.md`, `PLAN - Client Message Ack Handling.md` |
| `Correlated_NetGUID_Export_Schema.md` | NetGUID export schema, verified PC-open anchor case (ch3), 359/362 channels | `tools/replay_decoded.txt` + `ClientLogs/AOC.log` via `Debugging/correlate.py` |
| `Game_Packet_Wire_Format.md` | Outer header, packet framing, bunch layout | `INFO - GAME-PACKET-STRUCTURE.md`, `INFO - Packet Structure Oracle.md` |
| `NetGUID_Exports_Wire_Format.md` | NetGUID export-table wire format (RESOLVED 2026-08-04: plain grammar, null-GUID rule, int32 count; overturns the `<<1` shift / 411-bit mask / uint16-count claims) | IDA `sub_427E810`/`sub_42740F0`/`sub_141E960`/`sub_1340770` + `Debugging/output/probe_exports12.py` (15/15 oracle chains) |
| `IDA_Functions_And_Offsets.md` | UE4SS signature status, global offsets, function map | `INFO - Offsets.md` (re-synced 2026-08-01), `AOC-ROTP/docs/ida-dumps/*` |
| `V3_Spawn_Wire_Format.md` | Verified V3 block topology (0–10), actor-root + SIP format | `INFO - Spawn v3.md`, `INFO - V3 Block Payload Reference.md`, `INFO - Player Spawning.md`, `INFO - Possession Wire Format.md`, `INFO - Payload Content Divergence.md`, `phase1_block_format_spec.md` |
| `TRACE - ReadSubObject Registration.md` | x64dbg trace spec for sub-object registration | — |
| `Chat_Wire_Format.md` | Phase 4 chat envelope (channel-3, `[0][1]` actor-root, SIP fields, FString@rel61), validated by `ChatWireFormatReader` against 9 live fixtures | 9 `chat_p{idx}.bin` fixtures + `src/Aoc.Protocol/Replication/ChatWireFormatReader.cs` |
| `client_log_categories.txt` | AOC.log NDJSON log category reference | — |

## Raw source docs (archived in `docs/archive/`)

These are the pre-merge analysis docs, moved to `docs/archive/` (2026-08-01). They are
**superseded as references** by the Consolidated docs but are retained verbatim (no info
lost) and carry their own `VERIFIED CORRECTION` banners. Do not edit these to add new
findings — update the Consolidated doc instead.

- `INFO - GAME-PACKET-STRUCTURE.md` → merged into `Game_Packet_Wire_Format.md`
- `INFO - Packet Structure Oracle.md` → merged into `Game_Packet_Wire_Format.md`
- `INFO - Spawn v3.md`, `INFO - V3 Block Payload Reference.md`, `INFO - Player Spawning.md`,
  `INFO - Possession Wire Format.md`, `INFO - Payload Content Divergence.md`,
  `phase1_block_format_spec.md` → merged into `V3_Spawn_Wire_Format.md` / `Active_Plans.md`
- `PLAN - Payload Verification.md` → merged into `Active_Plans.md` (§1)
- `PLAN - Client Message Ack Handling.md` → merged into `Active_Plans.md` (§2)
- `INFO - Offsets.md` → **re-synced 2026-08-01** into `IDA_Functions_And_Offsets.md` §1;
  note the runtime VAs in it are ASLR session-dependent, only RVAs are stable
- `INFO - pc_v3_blocks.json`, `INFO - pc_v3_fields.json` → machine-readable block metadata
  (referenced by `Correlated_NetGUID_Export_Schema.md` §3.7/3.8; note §3.7 is now marked
  SUPERSEDED by §3.5)

## Canonical topology reference (archived, but still authoritative)

- `docs/archive/INFO - V3 [1][0] Block Format.md` — the **authoritative** IDA-confirmed V3 block
  topology and `ReadContentBlockPayload` behavior. Consolidated docs point here for
  the verified topology. It lives in `archive/` with the other source docs but remains
  canonical.

## Archived plans

- `docs/archive/pc-spawn-resolution-plan.md`
- `docs/archive/Plan - Fix PC Spawn ContentBlock.md`

Historical plans superseded by the V3 correction. Kept for context only.

## Recurring correction summary (applies to all docs)

1. **V3 block topology is 0–10, not 16.** Blocks 0–8 = `[0][0]` stubs (13b each; block 4 =
   SIP(1) stably=1, 11b; block 8 = SIP(33)); block 9 @4126 = `[0][0]` + 128-bit GUID +
   stably=0 + bNew=1 + byte `0xEE` (140b); block 10 @4266 = `[0][1]` actor-root + SIP(88)
   + 88-bit payload (106b). Clean parse ends at **bit 4372**.
2. **No block-level SIP after `[0][0]` blocks** (stably=1 block 4 and bNew=1 block 9).
3. **SIP is LSB-first** (bit 0 = more bytes follow). `WritePackedUInt32` (MSB-first) was the
   root cause of `ContentBlockFail`.
4. **`[0][1]` = actor-root** in the verified capture, NOT stably-named sub-object (the
   general-case rule, which misled the old walker).
5. **`PcV3BlockGenerator.cs` compiles** (RESOLVED 2026-08-01): `WriteSubobjDynamicWithFullGuid`
   is defined @line 173 (called @line 123) and `WriteSubobjDynamic` emits no trailing block
   SIP. Earlier "does not even compile" claims are stale.
