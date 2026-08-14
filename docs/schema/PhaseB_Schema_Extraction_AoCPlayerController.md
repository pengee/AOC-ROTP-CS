# Phase B – Schema Extraction: AoCPlayerController Net Properties

> **Status:** CONFIRMED (SDK-header grounded, 2026-08-12).
> **Evidence:** Dumper-7 SDK header `D:\DEV\AOC\SDK\GameSystemsPlugin_classes.hpp`
> (external ground-truth path — not in this repo; header comments are the source of the
> Net property table below).
> **Scope:** `AAoCPlayerController` net-property schema — the handle-map source for the
> PC spawn emitter. Pawn/PlayerState handle maps are not yet extracted (see
> `STATUS.md` open items).

**Source:** `D:\DEV\AOC\SDK\GameSystemsPlugin_classes.hpp`  
**Class:** `GameSystemsPlugin.AoCPlayerController`  
**Class definition:** `// Class GameSystemsPlugin.AoCPlayerController // 0x2828 (0x3150 - 0x0928)`

## Net-replicated properties extracted from header comments

Properties are those with `(Net` in the Dumper-7 comment. Offset and size are from the comment `// 0xXXXX(0xYYYY)(...)`.

### Net properties

| Offset | Name | Type | Flags |
|--------|------|------|-------|
| 0x0AE0 | CaravanRecoveryTransform | struct FTransform | Net, IsPlainOldData, RepNotify |
| 0x0DA8 | bRegisteredForDamageMeter | bool | Net, ZeroConstructor, Transient, IsPlainOldData, RepNotify |
| 0x1588 | bEnableCaravanRecovery | uint8 :1 | Net, RepNotify |
| 0x1590 | CaravanLaunchNode | int64 | Net, ZeroConstructor, IsPlainOldData |
| 0x1598 | CaravanRecoveryExpiration | int64 | Net, ZeroConstructor, IsPlainOldData |
| 0x1E00 | EventDebugInfo | TArray<struct FEventDebugInfo> | Net, ZeroConstructor, Transient, RepNotify |
| 0x1E20 | GameEventMapDisplayData | struct FFMapFGuidFGameEventMapDisplayDataEntry | Net, RepNotify |
| 0x28D8 | CurrentSurveyingResults | struct FSurveyResult | Net, RepNotify |
| 0x29D8 | ControllersOriginalPawn | class APawn* | Net, ZeroConstructor |
| 0x29E0 | ControlledExternalPawn | TWeakObjectPtr<class ABaseCharacter> | Net, ZeroConstructor, IsPlainOldData |
| 0x29E8 | CharacterLoadTracker | struct FCharacterLoadTracker | Net |
| 0x2A00 | SummonCooldownTimer | float | Net, ZeroConstructor, IsPlainOldData |
| 0x2A08 | GameEventInfo | struct FPlayerGameEventInfo | Net, Transient, RepNotify |
| 0x2A58 | GameEventSpawnIndicators | struct FGameEventSpawnMapDisplayFastArray | Net, Transient, RepNotify |
| 0x2B70 | Name_0 | class FString | Net, ZeroConstructor, Transient, RepNotify |
| 0x2B80 | DefaultRespawnInfo | struct FRespawnInfo | Net |
| 0x2BA0 | CommissionInstancePendingAccept | struct FCommissionInstance | Net, Transient, RepNotify |
| 0x2DC0 | CurrentCommissionBoard | struct FCommissionBoardList | Net, RepNotify |
| 0x2E08 | ActiveCommissions | TArray<struct FCommissionInstance> | Net, ZeroConstructor, RepNotify |
| 0x2E28 | CompletedCommissions | struct FFMapint64int | Net |
| 0x3018 | QuestMapIndicators | TArray<struct FQuestGiverMapIndicator> | Net, ZeroConstructor, RepNotify |
| 0x3028 | ActiveStoryArcQuests | TArray<struct FAoCStoryArcQuestInstance> | Net, ZeroConstructor, Transient, RepNotify |
| 0x3048 | CompletedStoryArcQuests | TArray<struct FAoCStoryArcQuestInstance> | Net, ZeroConstructor, Transient |
| 0x3058 | bIsThePuppetMaster | bool | Net, ZeroConstructor, IsPlainOldData |
| 0x3068 | CharacterInGameSettings | struct FInGameSettings | Net, Transient, RepNotify |
| 0x3130 | MarkedTargets | TArray<struct FMarkerData> | Net, ZeroConstructor, RepNotify |

## Notes

* Dumper-7 emits property metadata in comments, not `PropPointers` arrays.
* Handle order for replication is `PropPointers` order in the generated `Z_Construct_UClass_...` function, which is not present in the Dumper-7 header. The offsets above give the memory layout; handle mapping requires `Z_Construct_UClass_AoCPlayerController` from the original SDK.
* `bEnableCaravanRecovery` is a bitfield `:1` at 0x1588.
* `Name_0` at 0x2B70 is the player name replicated property used in NameUpdate.

## Next extraction targets

* `ABaseCharacter` Net properties – `CurrentMovementInput 0x0F20`, `bIsSwimmingAtTop 0x0F30`, `bWantsToWalk 0x0F31`
* `APlayerPawn_C` – inherits from `APlayerCharacter` → `ABaseCharacter`. Net properties need extraction from `GameSystemsPlugin_classes.hpp` `APlayerCharacter` and `ABaseCharacter`.
* `AoCPlayerState` – locate class in `GameSystemsPlugin_classes.hpp`.

## Data backing

* Header file `D:\DEV\AOC\SDK\GameSystemsPlugin_classes.hpp` lines 14596-... verified via grep `(Net`.
* Offsets match Dumper-7 comments.
