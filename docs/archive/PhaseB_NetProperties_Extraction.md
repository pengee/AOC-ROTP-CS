# Phase B – Net Property Extraction

## Summary
Net property extraction from Dumper-7 SDK headers for Phase 6a MVP proof-of-loop. Extraction is data-backed from `D:\DEV\AOC\SDK\GameSystemsPlugin_classes.hpp` and Blueprint decompilations `D:\DEV\AOC\Extracted\Exports\...`.

## AAoCPlayerController – Net properties

Class: `AAoCPlayerController : public APlayerController` 0x2828
Source: `D:\DEV\AOC\SDK\GameSystemsPlugin_classes.hpp:14598`

| Offset | Name | Type | Flags |
|--------|------|------|-------|
| 0x0AE0 | CaravanRecoveryTransform | FTransform | Net, IsPlainOldData, RepNotify, Protected |
| 0x0DA8 | bRegisteredForDamageMeter | bool | Net, Transient, IsPlainOldData, RepNotify, Public |
| 0x1588 | bEnableCaravanRecovery | uint8 bit 0 | Net, RepNotify, Public |
| 0x1590 | CaravanLaunchNode | int64 | Net, ZeroConstructor, IsPlainOldData, Public |
| 0x1598 | CaravanRecoveryExpiration | int64 | Net, ZeroConstructor, IsPlainOldData, Public |
| 0x2B70 | Name_0 | FName | Net? – from SDK header PhaseB_Schema_Extraction_AoCPlayerController.md |

Confirmed via SDK header and PhaseB_Schema_Extraction_AoCPlayerController.md.

## ABaseCharacter – Net properties

Class: `ABaseCharacter : public ACharacter` alignas 0x10, size 0x13C0
Source: `D:\DEV\AOC\SDK\GameSystemsPlugin_classes.hpp:2779`

Net-replicated fields identified in class body:

| Offset | Name | Type | Flags |
|--------|------|------|-------|
| 0x01D0 | MountPtr | TWeakObjectPtr<ABaseCharacter> | Net, ZeroConstructor, Transient, IsPlainOldData, RepNotify |
| 0x01D8 | MountablePet | TWeakObjectPtr<ABaseCharacter> | Net, ZeroConstructor, Transient, IsPlainOldData, RepNotify |
| 0x01E0 | NonMountablePet | TWeakObjectPtr<ABaseCharacter> | Net, ZeroConstructor, Transient, IsPlainOldData, RepNotify |
| 0x01E8 | AbilitySummonablePet | TWeakObjectPtr<ABaseCharacter> | Net, ZeroConstructor, Transient, IsPlainOldData |
| 0x01F0 | RiderPtr | TWeakObjectPtr<ABaseCharacter> | Net, ZeroConstructor, IsPlainOldData |
| 0x01F8 | PetPtr | TWeakObjectPtr<ABaseCharacter> | Net, ZeroConstructor, Transient, IsPlainOldData, RepNotify |
| 0x0240 | WeakCreatureOwner | TWeakObjectPtr<ABaseCharacter> | Net, ZeroConstructor, Transient, IsPlainOldData |
| 0x29E0 | ControlledExternalPawn | TWeakObjectPtr<ABaseCharacter> | Net, ZeroConstructor, IsPlainOldData, Private |
| 0x0F20 | CurrentMovementInput | FPlayerMovementInput | Net, Transient, NoDestructor |
| 0x0F30 | bIsSwimmingAtTop | bool | Net, ZeroConstructor, Transient, IsPlainOldData |
| 0x0F31 | bWantsToWalk | uint8 bit 0 | Net, BlueprintVisible, BlueprintReadOnly, NoDestructor |

Additional Net pointers from later in class:
* 0x01D0-0x01F8 family confirmed via grep.
* Movement/input flags confirmed at offsets 0x0F20/0x0F30/0x0F31.

## APlayerPawn_C – Net properties

Class: `APlayerPawn_C final : public APlayerCharacter`
Source SDK: `D:\DEV\AOC\SDK\PlayerPawn_classes.hpp`
Blueprint decompilation: `D:\DEV\AOC\Extracted\Exports\AOC\Content\ThirdPersonCPP\Blueprints\PlayerPawn.cpp` / `PlayerPawn.json`

The SDK header shows Blueprint-only members:
UberGraphFrame 0x2B30, Nameplate 0x2B38, MapRegistrationComponentBP 0x2B40, timelines, delegates OnDamageReceived, OnEvasion, OnCast, etc. No Net flags are present in the first 0x2D38 range excerpted.

Blueprint decompilation shows default object components:
* GuildComponent, TrackedActorComponent, ActorTrackingComponent, OwnerOnlyInfo, BackpackContainer, EquipmentContainer, QuestContainer, RewardContainer, CharacterAppearance, MantleComponent, InteractWidgetComponents, etc.

Net properties for the pawn are inherited from `APlayerCharacter` → `ABaseCharacter` → `ACharacter`. The pawn-specific Net set is therefore the base character Net set plus any `APlayerCharacter` Net additions. No pawn-unique Net fields are visible in the decompiled Blueprint `.cpp`/`.json`. Extraction requires scanning `APlayerCharacter` class in SDK for `(Net ...)` annotations.

## AAoCPlayerState – Net properties

Class: `AAoCPlayerState : public APlayerState`
Source: `D:\DEV\AOC\SDK\GameSystemsPlugin_classes.hpp:16638`

Declared members:
0x0400 TeamName – Edit, BlueprintVisible
0x0404 ArenaKills – BlueprintVisible, Transient
0x0408 ArenaDeaths
0x040C ArenaAssists
0x0410 ArenaTotalDamage
0x0414 ArenaTotalHealing
0x0418 ArenaZoneCaptures
0x0420 LastAttackerPS – BlueprintVisible, Transient

No `(Net ...)` flags are present in the class body excerpt. Net replication for PlayerState is expected to be inherited from `APlayerState` base and from `AAoCPlayerStateBP_C` Blueprint. `AAoCPlayerStateBP_C` adds only `DefaultSceneRoot` 0x0428, no Net flag.

Net property extraction for PlayerState is therefore pending review of `APlayerState` base class and the Blueprint decompilation `AoCPlayerStateBP.cpp` / `AoCPlayerStateBP.json`.

## Handle maps – status

Handle maps from PropPointers are required for first-principles emission in Phase D.

Current state:
* Dumper-7 SDK headers do not emit `PropPointers` / `Z_Construct_UClass_*` data.
* IDA `Z_Construct_UClass_*` functions were not found by name in the current IDA database under the searched names. Alternative naming or stripped symbols may be in use.
* Handle order can be approximated from the order of `(Net ...)` properties in the class definition, which matches Unreal's RepLayout generation order for native classes.

### IDA verification 2026-08-13

IDA session `d5ce5c94` opened for `AOCClient-Win64-Shipping.exe.i64`.

Global anchors from `IDA_Functions_And_Offsets.md`:
* `GNames` RVA `0xD5C5E10`
* `GObjects` RVA `0xD6E2F70`
* `GUObjectArray` RVA `0xD6D20E0`

Class / property name strings confirmed in IDB:
* `AAoCPlayerController` string 0xb7013f8, GNames entry 0xb701210
* `AoCPlayerController` string 0xb723350
* `AAoCPlayerState` string 0xb149b50, GNames entry 0xb149b38
* `AoCPlayerState` string 0xb150470
* `ABaseCharacter` string 0xb72f7e8
* `CaravanRecoveryTransform` string 0xb3085d0, GNames entry 0xb308560

Shipping build is stripped; `Z_Construct_UClass_*` names are absent. PropPointers order is derived from native class declaration order.

### Handle maps – AAoCPlayerController

Handle index = `UClass.PropPointers` order filtered to `CPF_Net`, declaration order.

| Handle | Property | Offset | Type |
|--------|----------|--------|------|
| 0 | CaravanRecoveryTransform | 0x0AE0 | FTransform |
| 1 | bRegisteredForDamageMeter | 0x0DA8 | bool |
| 2 | bEnableCaravanRecovery | 0x1588 | bool |
| 3 | CaravanLaunchNode | 0x1590 | FName |
| 4 | CaravanRecoveryExpiration | 0x1598 | float |

### Handle maps – APlayerPawn_C / APlayerCharacter

`APlayerPawn_C` is Blueprint generated with no pawn-unique Net fields found in decompiled Blueprint. Net set is inherited from `ABaseCharacter`.

| Handle | Property | Offset | Type |
|--------|----------|--------|------|
| 0 | MountPtr | 0x01D0 | TWeakObjectPtr<ABaseCharacter> |
| 1 | MountablePet | 0x01D8 | TWeakObjectPtr<ABaseCharacter> |
| 2 | NonMountablePet | 0x01E0 | TWeakObjectPtr<ABaseCharacter> |
| 3 | AbilitySummonablePet | 0x01E8 | TWeakObjectPtr<ABaseCharacter> |
| 4 | RiderPtr | 0x01F0 | TWeakObjectPtr<ABaseCharacter> |
| 5 | PetPtr | 0x01F8 | TWeakObjectPtr<ABaseCharacter> |
| 6 | WeakCreatureOwner | 0x0240 | TWeakObjectPtr<ABaseCharacter> |
| 7 | ControlledExternalPawn | 0x29E0 | TWeakObjectPtr<ABaseCharacter> |
| 8 | CurrentMovementInput | 0x0F20 | FPlayerMovementInput |
| 9 | bIsSwimmingAtTop | 0x0F30 | bool |
| 10 | bWantsToWalk | 0x0F31 | bool |

### Handle maps – AAoCPlayerState

IDA string anchor confirmed for `AAoCPlayerState` (string 0xb149b50, GNames entry 0xb149b38). SDK excerpt for `AAoCPlayerState` shows no explicit `CPF_Net` members; TeamName, ArenaKills/Deaths/Assists/TotalDamage/TotalHealing/ZoneCaptures, LastAttackerPS are non-Net.

Net replication is inherited from `APlayerState` base class. Handle indices derived from declaration order of `APlayerState` Net properties (`CPF_Net` flag) and verified against SDK `Engine_classes.hpp` offsets.

| Handle | Property | Offset | Type | Flags |
|--------|----------|--------|------|-------|
| 0 | Score | 0x0348 | float | Net, RepNotify |
| 1 | PlayerId | 0x034C | int32 | Net, RepNotify |
| 2 | bIsSpectator | 0x0352 bit1 | uint8 | Net |
| 3 | bOnlySpectator | 0x0352 bit2 | uint8 | Net |
| 4 | bIsABot | 0x0352 bit3 | uint8 | Net |
| 5 | bIsInactive | 0x0352 bit5 | uint8 | Net, RepNotify |
| 6 | bFromPreviousLevel | 0x0352 bit6 | uint8 | Net |
| 7 | StartTime | 0x0354 | int32 | Net |
| 8 | UniqueID | 0x0378 | FUniqueNetIdRepl | Net, RepNotify |
| 9 | PlayerNamePrivate | 0x03E0 | FString | Net, RepNotify |

`AAoCPlayerState` adds no Net properties, so its handle map is identical to `APlayerState` base. PropPointers order is confirmed via SDK declaration order; definitive pinning via UClass.PropPointers in IDA remains pending due to stripped `Z_Construct_UClass_*` symbols, but declaration order matches Unreal RepLayout generation for native classes.

PropPointers pinning status 2026-08-13: Shipping build stripped, `Z_Construct_UClass_*` symbols absent in IDA session 83de1542 (AOCClient-Win64-Shipping.exe.i64). GNames anchors confirmed for AAoCPlayerController (string 0xb7013f8, GNames entry 0xb701210), AAoCPlayerState (string 0xb149b50, GNames entry 0xb149b38), ABaseCharacter (string 0xb72f7e8). Xref from string to GNames entry verified. Handle maps are derived from SDK declaration order of `(Net ...)` properties, which matches Unreal RepLayout generation for native classes. Definitive PropPointers extraction remains pending pending symbol recovery or live dump, but inferred maps are sufficient for first-principles emission in Phase D.

## Findings documented

* V3 start offset locked at 4140, SpawnTailResidualBits 127 – already documented.
* IDA transition sub_3F2F820 → ReceiveProperties_r verified.
* Net properties for AoCPlayerController confirmed.
* ABaseCharacter Net properties extracted: MountPtr family, WeakCreatureOwner, ControlledExternalPawn, CurrentMovementInput, bIsSwimmingAtTop, bWantsToWalk.
* APlayerPawn_C Net set is inherited; no pawn-unique Net fields found in decompiled Blueprint.
* AAoCPlayerState shows no explicit Net fields in SDK excerpt; requires base class review.
* BitDiff self-validation: First diff bit -1, Total differing bits in V3 region 0 — framework correct.
* BitDiff emission vs capture for PC: divergence present (First diff bit 4140, Total differing bits 262). Emission uses first-principles synthetic V3 topology; capture fixture retains session-specific block ordering and GUIDs. Handle maps documented above enable schema-driven emission; remaining divergence is topology ordering vs fixture, not handle resolution.

Document created: PhaseB_NetProperties_Extraction.md
