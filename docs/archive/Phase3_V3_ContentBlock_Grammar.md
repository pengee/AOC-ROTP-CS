# Phase 3 – V3 Content Block Grammar First Principles

## IDA Ground Truth

### sub_3F2C340 ReadContentBlockHeader
Decompiled via IDA MCP. Confirmed UE5 stock content block header parsing.

Bit order:
1. `bHasRepLayout` 1 bit
2. `bIsActor` 1 bit

If `!bIsActor`:
- Sub-object GUID: `SerializeObject` → full 128-bit `FIntrepidNetworkGUID` via vtable slot 832
- `bStablyNamed` 1 bit
- EngineNetVer >=30:
  - `bDeleted` 1 bit
  - If `bDeleted == 1`:
    - `CloseReason` 8-bit read
    - **Short-circuit**: no class GUID, no `bOuterIsActor`, no `NumPayloadBits`
  - Else:
    - Class GUID 128 bits via `SerializeObject`
    - `bOuterIsActor` 1 bit for EngineNetVer >=18
    - `NumPayloadBits = ReadSip()`

If `bIsActor`:
- Actor-root path
- `NumPayloadBits = ReadSip()`
- Payload dispatched to `ReceiveProperties_r` for actor-root or `ReadPropertyChangeHeader` for non-actor-root

### sub_3F2DA40 ReadContentBlockPayload
Consumes `NumPayloadBits` and dispatches:
- Actor-root: `ReceiveProperties_r` SIP command tree
- Non-actor-root: `ReadPropertyChangeHeader` → `SerializeInt(handle,max)` + `SIP(payloadBits)` + payload

## V3 Block Types

### [0][0] Dynamic sub-object destroy
`bHasRepLayout=0`, `bIsActor=0`
- Sub-object GUID 128 bits
- `bStablyNamed=0/1`
- `bDeleted=1`
- `CloseReason` 8 bits
- Total 140 bits, no class GUID, no payload SIP

### [0][1] Actor-root
`bHasRepLayout=0`, `bIsActor=1`
- `NumPayloadBits = ReadSip()`
- Payload = `ReceiveProperties_r` stream:
  - `SIP(cmd)` where `cmd = handle+1`
  - `SIP(valueBits)`
  - Value buffer
  - Terminator handle >= max

### [1][0] Dynamic sub-object with class
`bHasRepLayout=0/1`, `bIsActor=0`
- Sub-object GUID 128 bits
- `bStablyNamed=0/1`
- `bDeleted=0`
- Class GUID 128 bits
- `bOuterIsActor` 1 bit
- `NumPayloadBits = ReadSip()`

## Fixture Mapping

V3 region 4126..~4835, 6 blocks:
1. @4126 destroy 140b → [0][0] Dynamic sub-object destroy, CloseReason 0xEE
2. @4266 actor-root 106b → [0][1] Actor-root, SpawnLocation handle 17
3. @4372 StablyNamed 157b → [1][0] Dynamic sub-object with class, bStablyNamed=1
4. @4529 Dynamic 157b → [1][0] Dynamic sub-object with class
5. @4686 destroy 20b → [0][0] Dynamic sub-object destroy, CloseReason 0x1F
6. @4706 actor-root 129b → [0][1] Actor-root

## Synthetic Emission Rules

- Remove all capture-derived filler bytes
- Emit headers per IDA grammar
- Actor-root payloads built from schema handles:
  - `cmd = handle+1`
  - `valueBits` derived from property type
  - FVector SpawnLocation uses MAIN codec sub_1D30010
- Dynamic sub-objects use minted GUIDs via NetGuidAllocator, class GUID = static GmCommandsClassGuid
- Deleted blocks short-circuit after CloseReason

Success criteria:
- `V3ContentBlockVerifier_CapturedPcSpawn_Parses4126To4835` passes with synthetic payloads
- `ContentBlockReader` walks all 6 blocks without overflow
