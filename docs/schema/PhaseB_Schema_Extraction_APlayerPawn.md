# Phase B – Schema Extraction: APlayerPawn (player pawn) Net Properties

> **Status:** CONFIRMED (SDK-header grounded, 2026-08-14) · **P2 rework IN PROGRESS (2026-08-18):** this SDK-derived root handle map (H0–H30) is the seed for the first-principles pawn emitter; the per-component handle maps + 72-bit `ObjectRefCodec` will be derived from the binary (IDA) and folded into `PawnSchema` to replace the `PawnSpawnTemplate` captured-constant blobs (see `STATUS.md` open item "P2").
> **Evidence:** Dumper-7 SDK headers under `D:\DEV\AOC\SDK\`:
> `Engine_classes.hpp` (AActor @470, APawn @1140, ACharacter @30937),
> `GameSystemsPlugin_classes.hpp` (ABaseCharacter @2779, APlayerCharacter @3397),
> `PlayerPawn_classes.hpp` (APlayerPawn_C @24).
> **Scope:** `APlayerPawn_C` net-property schema — the handle-map source for the
> player-pawn spawn emitter (the pawn channel in `PlayerPawnSplicer` → `SpawnEmitters.BuildPawnSpawn`).
> Mirrors `PhaseB_Schema_Extraction_AoCPlayerController.md`.

## Class hierarchy

```
AActor              (Engine_classes.hpp)
  └ APawn          (Engine_classes.hpp)
      └ ACharacter  (Engine_classes.hpp)
          └ ABaseCharacter        (GameSystemsPlugin_classes.hpp)
              └ APlayerCharacter  (GameSystemsPlugin_classes.hpp)
                  └ APlayerPawn_C (PlayerPawn_classes.hpp, Blueprint, 0 net props)
```

`APlayerPawn_C` is a Blueprint class; it declares **no** `(Net)` members of its own. All
replicated properties are inherited from the base hierarchy. `ACharacter` adds the movement
replication set; `ABaseCharacter` adds the AoC-specific movement-input props.

## Net-replicated properties (base-first handle order = list index)

Properties are those with `(Net` in the Dumper-7 comment. Offsets/sizes from the comment
`// 0xXXXX(0xYYYY)(...)`. Handle = 0-based position in the base-first concatenation
(AActor → APawn → ACharacter → ABaseCharacter). This matches the order UE5's RepLayout
appends them (parent `GetLifetimeReplicatedProps` called first).

| H | Offset | Size | Name | Type | Class | Flags |
|---|--------|------|------|------|-------|-------|
| 0 | 0x0080 | 1 | bIsPromotingReplicated | bool | AActor | Net,ZeroConstructor,IsPlainOldData,NoDestructor |
| 1 | 0x0081 | 1 | bIsLightweightProxyReplicated | bool | AActor | Net,ZeroConstructor,IsPlainOldData,NoDestructor |
| 2 | 0x00D0 | 1 | bReplicateMovement | uint8 (bit) | AActor | Edit,Net,DisableEditOnInstance,RepNotify |
| 3 | 0x00E0 | 1 | bHidden | uint8 (bit) | AActor | Edit,BlueprintVisible,BlueprintReadOnly,Net,Interp |
| 4 | 0x00E0 | 1 | bTearOff | uint8 (bit) | AActor | Net,NoDestructor |
| 5 | 0x00E1 | 1 | bCanBeDamaged | uint8 (bit) | AActor | Edit,BlueprintVisible,Net,SaveGame |
| 6 | 0x00E2 | 1 | bReplicates | uint8 (bit) | AActor | Edit,BlueprintVisible,BlueprintReadOnly,Net,DisableEditOnInstance,RepNotify |
| 7 | 0x00E8 | 0x70 | ReplicatedMovement | FRepMovement | AActor | Edit,Net,DisableEditOnInstance,RepNotify |
| 8 | 0x0164 | 1 | RemoteRole | ENetRole | AActor | Edit,Net,ZeroConstructor,DisableEditOnTemplate,Transient,EditConst |
| 9 | 0x0170 | 0x60 | AttachmentReplication | FRepAttachment | AActor | Net,Transient,RepNotify,ContainsInstancedReference |
| 10 | 0x01D0 | 8 | Owner | AActor* | AActor | Net,ZeroConstructor,RepNotify |
| 11 | 0x01E0 | 1 | Role | ENetRole | AActor | Edit,Net,ZeroConstructor,DisableEditOnTemplate,EditConst |
| 12 | 0x01E1 | 1 | NetDormancy | ENetDormancy | AActor | Edit,BlueprintVisible,BlueprintReadOnly,Net,ZeroConstructor,DisableEditOnInstance,RepNotify |
| 13 | 0x0218 | 8 | Instigator | APawn* | AActor | BlueprintVisible,Net,ZeroConstructor,RepNotify,ExposeOnSpawn |
| 14 | 0x035A | 1 | RemoteViewPitch | uint8 | APawn | Net,ZeroConstructor,IsPlainOldData |
| 15 | 0x0368 | 8 | PlayerState | APlayerState* | APawn | BlueprintVisible,BlueprintReadOnly,Net,ZeroConstructor,RepNotify |
| 16 | 0x0380 | 8 | Controller | AController* | APawn | Net,ZeroConstructor,RepNotify |
| 17 | 0x0438 | 0x50 | ReplicatedBasedMovement | FBasedMovementInfo | ACharacter | Net,RepNotify,ContainsInstancedReference |
| 18 | 0x0488 | 4 | AnimRootMotionTranslationScale | float | ACharacter | Net,ZeroConstructor,IsPlainOldData |
| 19 | 0x04D0 | 4 | ReplicatedServerLastTransformUpdateTimeStamp | float | ACharacter | Net,ZeroConstructor,IsPlainOldData |
| 20 | 0x04E8 | 4 | ReplayLastTransformUpdateTimeStamp | float | ACharacter | Net,ZeroConstructor,IsPlainOldData,RepNotify |
| 21 | 0x04EC | 1 | ReplicatedMovementMode | uint8 | ACharacter | Net,ZeroConstructor,IsPlainOldData,RepNotify |
| 22 | 0x04F0 | 0x18 | ReplicatedGravityDirection | FVector_NetQuantizeNormal | ACharacter | Net,NoDestructor |
| 23 | 0x052C | 1 | bIsCrouched | uint8 (bit) | ACharacter | BlueprintVisible,BlueprintReadOnly,Net,RepNotify |
| 24 | 0x052C | 1 | bProxyIsJumpForceApplied | uint8 (bit) | ACharacter | BlueprintVisible,Net,Transient |
| 25 | 0x053C | 4 | JumpMaxHoldTime | float | ACharacter | Edit,BlueprintVisible,Net,ZeroConstructor,IsPlainOldData |
| 26 | 0x0540 | 4 | JumpMaxCount | int32 | ACharacter | Edit,BlueprintVisible,Net,ZeroConstructor,IsPlainOldData |
| 27 | 0x0660 | 0xD8 | RepRootMotion | FRepRootMotionMontage | ACharacter | Net,RepNotify,ContainsInstancedReference |
| 28 | 0x0F20 | 0x10 | CurrentMovementInput | FPlayerMovementInput | ABaseCharacter | Net,Transient |
| 29 | 0x0F30 | 1 | bIsSwimmingAtTop | bool | ABaseCharacter | Net,ZeroConstructor,Transient,IsPlainOldData |
| 30 | 0x0F31 | 1 | bWantsToWalk | uint8 (bit) | ABaseCharacter | BlueprintVisible,BlueprintReadOnly,Net |

`APlayerCharacter` and `APlayerPawn_C`: **0** `(Net)` properties (verified by grepping the class blocks).

## Notes

* Dumper-7 emits property metadata in comments, not `PropPointers` arrays. The offsets give the
  memory layout; handle mapping uses the base-first `GetLifetimeReplicatedProps` order.
* Bitfield properties (bReplicateMovement, bHidden, bTearOff, bCanBeDamaged, bReplicates,
  bIsCrouched, bProxyIsJumpForceApplied, bWantsToWalk) share their container offset with sibling
  bitfields (e.g. 0x00E0 holds bHidden/bTearOff; 0x052C holds bIsCrouched/bProxyIsJumpForceApplied).
* This is the **root actor** property set. Replicated sub-object components (CharacterInformation,
  CombatInfo, Ability, Stats, Alignment, InteractInfo) carry their own property sets appended after
  the root in UE5's RepLayout; their handle ranges are a separate extraction (see `PawnSchema.cs`
  for the current component guess) and are NOT yet byte-verified.
* **Exact handle numbering is validated by the capture, not by the SDK.** UE5's true RepLayout
  handle order follows the `.cpp` `DOREPLIFETIME` call order, which is ≈ offset order but not
  guaranteed identical. The M2 BitDiff oracle (a captured pawn post-V3 property stream) is the
  authority — and is currently BLOCKED on pawn V3→post-V3 topology verification + a reassembled
  pawn fixture (see `STATUS.md`).
* **P2 (2026-08-18):** the current `PawnV3BlockGenerator` emits byte-faithful pawn bunches via
  `PawnSpawnTemplate` **captured-constant blobs** (`B1Tail`/`B4Pre`/`B5Payload`/`B7Payload`/
  `B8Tail`/`B9Payload`, transform `Residual`, `Hash64`). This violates the standing Option-2
  no-captured-bytes rule for the synthetic run path. P2 will (a) derive the 6 component
  sub-object identities + their `RepLayout` handle maps from the binary (`APlayerPawn`/
  `ABaseCharacter` `ReplicateSubobjects` / `GetLifetimeReplicatedProps`, via IDA MCP), (b) fold
  the 72-bit `ObjectRefCodec` + 5-bit post-V3 handle width into `PawnSchema`, and (c) regenerate
  every Pawn block from the schema with **minted** GUIDs. This SDK-derived root map (H0–H30) is
  the base layer of that `PawnSchema`; the component layers are the P2 IDA work.

## Data backing

* Header files `D:\DEV\AOC\SDK\Engine_classes.hpp`, `GameSystemsPlugin_classes.hpp`,
  `PlayerPawn_classes.hpp` (lines cited above), verified via grep `(Net`.
* Machine-readable form: `src/Aoc.GameServer/Protocol/Schemas/APlayerPawnSchema.cs`
  (`Aoc.GameServer.Protocol.Schemas.APlayerPawnSchema.Properties`, 31 entries).
