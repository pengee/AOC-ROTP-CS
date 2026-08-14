# IDA Ground Truth – Post-V3 Transition

## Functions
* `sub_3F2C340` ReadContentBlockHeader
* `sub_3F2DA40` ReadContentBlockPayload
* `sub_3F2F820` ApplyContentBlock
* `sub_44E4A40` ActorRootPreInit
* `sub_44E55B0` ActorRootProcess
* `sub_3F2DC60` ReadPropertyChangeHeader

## PC ActorOpen Transition
* V3 blocks parsed via `ReadContentBlockPayload`
* Last V3 block is actor-root `[0][1]` SIP(88) ending at bit 4372
* Next bits consumed by `ReceiveProperties_r` via `ApplyContentBlock`
* No explicit terminator block in capture

## Evidence
* `sub_3F2C340` initializes `*a3` to 0, never updated
* `sub_3F2DA40` creates 0-bit sub-reader if `*a3==1`, else reads `SIP(payloadBits)`
* `ApplyContentBlock` dispatches to `ActorRootPreInit` for `isChannelActor==1`
* Post-V3 loop uses `ReadPropertyChangeHeader` with `SerializeInt(handle,MAX) + SIP(NumPayloadBits)`

## Open Items
* Confirm Pawn and PlayerState transition points
* Verify `connection+0xF0 & 1` flag for LEGACY vs V3 path
* Map `SpawnTailResidualBits` derivation
