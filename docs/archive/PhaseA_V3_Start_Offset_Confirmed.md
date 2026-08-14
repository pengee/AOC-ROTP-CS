# Phase A – V3 Start Offset & Transition Confirmation

**Date:** 2026-08-12
**Status:** Confirmed via code + IDA

## Summary

Phase A goal: lock the exact V3 content-block start offset inside `captured_pc_spawn_reassembled.bin` and verify the client V3 → post-V3 transition.

Findings confirm the client-exact content-block start is **bit 4140** in the reassembled fixture, with 127-bit SpawnTailResidual between transform end and V3 start.

## Evidence

### 1. ContentBlockStart constant

`src/Aoc.GameServer/Replay/SpawnHeaderReader.cs`

```csharp
public const int ContentBlockStart = 4140;
public const int SpawnTailResidualBits = 127;
```

Comments in the file:

* 3545 actor GUID, 3673 archetype GUID, 3801 level GUID → 3929
* 3929..4013 transform (84 bits): loc MAIN + rot/scale/vel has-bits
* 4013..4140 residual (127 bits): read by SNA caller, undecoded
* 4140.. content blocks

The 127-bit residual is client consumption proven by frame-568 log: SNA starts at BitPos 3545 and block-0 sub-object read happens at window@4142, so client lands at 4140 = 4013 + 127.

### 2. PcV3BlockGenerator verbatim mode

`src/Aoc.GameServer/Protocol/Emit/PcV3BlockGenerator.cs` line 93-99

> Verbatim diagnostic mode: append the captured V3 content-block region (bits 4140..4864 of captured_pc_spawn_reassembled.bin — the client-exact content start, matching the client's window@4142 read of 10341528|60|1860730596) instead of the synthetic block stream.

`AppendCaptureV3Region` uses:

```csharp
const int v3StartBit = SpawnHeaderReader.ContentBlockStart; // 4140
```

### 3. IDA ground truth

**ReadContentBlockHeader – sub_3F2C340**

Decompiled via IDA MCP confirms:
* Reads `bIsChannelActor` bit 0, `hasRep` bit 1
* Calls vtable[832] for sub-object NetGUID path when `bIsChannelActor==0 && hasRep==0`
* Sets `*a4` for bIsChannelActor
* Handles `bStablyNamed`, `bNew`, `bDeleted`, CloseReason 8-bit, class GUID, `bOuterIsActor`, `NumPayloadBits = ReadSip()`

**ReadContentBlockPayload – sub_3F2DA40**

Decompiled via IDA MCP confirms orphan comment:
> ReadContentBlockPayload: bIsChannelActor=1 → 0-bit sub-reader; bIsChannelActor=0 → read SIP(NumPayloadBits) + sub-reader

Implementation:
* Calls `sub_3F2C340`
* If `v22` (bIsChannelActor flag) is set → `sub_14F5CB0` creates 0-bit sub-reader
* Else → `ReadSip` via vtable[408] to get NumPayloadBits, then `sub_14F5CB0`

**ApplyContentBlock – sub_3F2F820**

Decompiled via IDA MCP confirms:
* Entry point for content-block application
* Calls `sub_44E4A40` for actor-root pre-init
* Loops with `sub_3F2DC60` `ReadPropertyChangeHeader` for post-V3 property substream
* Contains the transition path from V3 block loop to `ReceiveProperties_r`
* The `sub_3F2DC60` loop is reached after the last V3 block is consumed, with no explicit terminator required

## V3 topology for PC ActorOpen

Authoritative decoder now shows:

* Bit 4140 → V3 start
* Block 0 @4140 `[0][0]` destroy 140b: full 128-bit GUID, stably=0, bDeleted=1, CloseReason 0xEE, NO payload
* Block 1 @? `[0][1]` actor-root SIP(88) 106b: actor-root payload
* Immediate hand-off to post-V3 `ReceiveProperties_r` at bit ~4372
* No explicit `[isActor=1] && payload0` terminator in real capture

The earlier 4126-anchored walker frame is a reassembly artifact. The 4126 offset corresponds to FixtureResidualBits = 113, distinct from the client's 127-bit SpawnTailResidual.

## Open items remaining for Phase A

* Formal IDA trace of `sub_3F2F820` → `sub_44E4A40` → `sub_44E55B0` ActorRootProcess → `ReceiveProperties_r` with exact bit offset mapping for Pawn and PlayerState
* Confirm `connection+0xF0 & 1` LEGACY vs V3 path flag for each actor type

## Next steps

* Phase B – Schema extraction automation for `AoCPlayerControllerBP_C`, `PlayerPawn_C`, `AoCPlayerStateBP`
* Phase C – BitDiff integration with schema-agnostic `ActorRootReader` decode of actor-root payload + post-V3 property substream
* Phase D – First-principles `PcV3BlockGenerator` emitting 2-block topology with no fixture literals

## Artifacts

* `SpawnHeaderReader.ContentBlockStart = 4140`
* `SpawnHeaderReader.SpawnTailResidualBits = 127`
* IDA decompilation: sub_3F2C340, sub_3F2DA40, sub_3F2F820
* Fixture: `src/Aoc.GameServer.Tests/Resources/captured_pc_spawn_reassembled.bin` (608 bytes)
