## PC Spawn V3 Content Block Payload Status (2026-07-26)

> ## ⚠️ VERIFIED CORRECTION (2026-07-30, bit-walk of `captured_pc_spawn_reassembled.bin`, V3 @4011)
>
> Prior divergence rows for blocks 10/14/16 were based on **misaligned walkers**. Verified:
>
> - **Block 10 @4266 is `[0][1]` actor-root** + SIP(88) (2-byte `0xB1 0x00`) + 88-bit payload
>   @4284..4372 (106b total) — NOT `[1][1]` RepLayout with handles 9+16.
> - **Block 9 @4126 is `[0][0]` + 128-bit GUID** (Obj=169435597217 Srv=983040 Rnd=532217856)
>   + stably=0 + bNew=1 + byte `0xEE` (140b) — NOT `[1][0]` subGuid=4873.
> - **Blocks 8 is `[0][0]` SIP(33) stub** (13b) — NOT `[0][1]` 8-bit actor-root.
> - **"Block 14" 96-bit payload `DD 93 60 00 00 00 B0 82 68 91 20 00` exists in zero
>   capture fixtures** — fabricated by the old walker.
> - **No block-level SIP** in any verified block (0–10). `classType 119` = byte `0xEE` (SIP(119)) ✓.
> - The clean V3 parse ends at bit **4372**; blocks 11+ are capture-specific garbage.
>   "GlobalGMCommands block 16" and Post-V3-tail claims remain HYPOTHESIS (tail is beyond
>   the clean region).
>
> Remaining actionable divergence is limited to making the generator byte-exact for blocks 0–10
> (`WriteSubobjDynamicWithFullGuid` + removing the trailing block-SIP in `WriteSubobjDynamic`).

This doc previously tracked block-by-block payload mismatches. The main format bugs
have been fixed — remaining divergence is about *which* properties are emitted, not
wire encoding.

### Fixed bugs (no longer divergent)

| Issue | Status |
|-------|--------|
| Block 10 LEGACY format missing SIP prefix | **Fixed** — `DecodeRepLayoutStream` now reads `[SI(handle,37)][SIP(bits)][value]` matching IDA `sub_3F2DC60` |
| Block 10 MAX was wrong | **Fixed** — MAX = 37 (not 139) |
| Block 14 actor-root reading incorrect SIP | **Fixed** — `DecodeActorRootStream` used `ReadPackedUInt32` (MSB continuation, wrong). Now uses `ReadSip` (first-bit continuation, matching vtable[408]) |
| WriteSip vs WritePackedUInt32 encoding | **Fixed** — all SIP fields use `WriteSip` (first-bit continuation, vtable[408]) |
| Block 8 actor-root 8-bit payload | **Resolved** — flag=0 compact SerializeInt format: handle 4 (`bTearOff`=false), all 8 bits consumed |

### Remaining divergence

| Block/Region | Generator emits | Capture has | Why |
|--------------|----------------|-------------|-----|
| 10 | Handle 9 (empty ByteArray) | Handles 9 + 16 (CustomDelta) | Content count mismatch, not format error |
| 14 | Hardcoded raw bytes (96 bits) | 96-bit actor-root command stream | cmdIndex=118 maps to a subobject/component not defined in `PcSchema.Components` (empty) |
| Post-V3 tail | Handle 14 (PlayerState, 128-bit GUID) | Multi-handle stream starting with handle 192 (`ClientOpenCraftingStationUI` RPC) | **Root cause of `ContentBlockHeaderObjFail`.** The Post-V3 handle loop decodes handle 192 from our bits → `ReadFieldHeaderAndPayload` fails → bunch error → cascade. |
| Block 16 | (not emitted) | `[0][0]` GlobalGMCommands dynamic sub-object, subGuid=48, classObjId=12928, 524-bit payload | Dropped as "not required," but may affect `ClientOpenCraftingStationUI` resolution. |

### Error cascade (new 2026-07-29)

The `ContentBlockHeaderObjFail` the client logs is a **secondary cascade** from an earlier failure:

```
ReadFieldHeaderAndPayload fails (Post-V3 field loop)
  → bunch error flag set
  → ReadContentBlockHeader detects error flag at next V3 block iteration
  → ContentBlockHeaderObjFail
  → channel teardown
```

The root cause is the Post-V3 tail format mismatch — the client expects a multi-handle stream starting with handle 192, but the generator emits a single handle 14. The Post-V3 RepLayout format was confirmed via IDA: `sub_3F2DC60` (`ReadPropertyChangeHeader`) reads `[SerializeInt(handle, MAX)] [SIP(NumPayloadBits)] [value]`.

### Actor-root dual-format discovery

The `[0][1]` actor-root payload starts with a 1-bit flag selecting the encoding:

| Flag | Format | Used by |
|------|--------|---------|
| 0 | Compact `SerializeInt(37)` handles, type-determined values | Block 8 (8 bits) |
| 1 | Full SIP command tree `[ReadSip(cmdPlus1)][ReadSip(valBits)][value]` | Block 14 (96 bits) |

Block 14's cmdIndex=118 references the class command table at index 118, which
corresponds to a subobject/component (not a root property — PC has only 35).
The command table extends to at least 506 entries (based on `captured_subobject_506.bin`).

### Next steps

1. Populate `PcSchema.Components` with actual subobject definitions
2. Map cmdIndex values to component properties for full dynamic generation
3. Or continue replaying block 14 verbatim (works for spawn, but limits future expansion)
