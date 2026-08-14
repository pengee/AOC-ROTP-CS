# Phase 1 – Static Schema Extraction

## Status
Phase 0 inventory complete. Phase 1 static schema extraction started using SDK dump as ground truth because `Z_Construct_UClass_*` symbols are stripped from AOCClient-Win64-Shipping.exe.

## AoCPlayerController Net properties
Extracted from `D:/DEV/AOC/SDK/GameSystemsPlugin_classes.hpp` class `AAoCPlayerController : public APlayerController`.

Net-marked properties:

* `FTransform CaravanRecoveryTransform; // 0x0AE0(0x0060)(Net, IsPlainOldData, RepNotify, ...)`
* `bool bRegisteredForDamageMeter; // 0x0DA8(0x0001)(Net, RepNotify, ...)`
* `uint8 bEnableCaravanRecovery : 1; // 0x1588 BitIndex 0x00 PropSize 0x0001 (Net, RepNotify, ...)`
* `int64 CaravanLaunchNode; // 0x1590(0x0008)(Net, ...)`
* `int64 CaravanRecoveryExpiration; // 0x1598(0x0008)(Net, ...)`
* `TArray<FEventDebugInfo> EventDebugInfo; // 0x1E00(0x0010)(Net, RepNotify, ...)`
* `FFMapFGuidFGameEventMapDisplayDataEntry GameEventMapDisplayData; // 0x1E20(0x01F0)(Net, RepNotify, ...)`
* `FSurveyResult CurrentSurveyingResults; // 0x28D8(0x0048)(Net, RepNotify, ...)`
* `APawn* ControllersOriginalPawn; // 0x29D8(0x0008)(Net, ...)`
* `TWeakObjectPtr<ABaseCharacter> ControlledExternalPawn; // 0x29E0(0x0008)(Net, ...)`
* `FCharacterLoadTracker CharacterLoadTracker; // 0x29E8(0x0010)(Net, ...)`
* `float SummonCooldownTimer; // 0x2A00(0x0004)(Net, ...)`
* `FPlayerGameEventInfo GameEventInfo; // 0x2A08(0x0050)(Net, Transient, RepNotify, ...)`
* `FGameEventSpawnMapDisplayFastArray GameEventSpawnIndicators; // 0x2A58(0x0118)(Net, Transient, RepNotify, ...)`
* `FString Name_0; // 0x2B70(0x0010)(Net, Transient, RepNotify, ...)`
* `FRespawnInfo DefaultRespawnInfo; // 0x2B80(0x0020)(Net, ...)`
* `FCommissionInstance CommissionInstancePendingAccept; // 0x2BA0(0x0220)(Net, Transient, RepNotify, ...)`
* `FCommissionBoardList CurrentCommissionBoard; // 0x2DC0(0x0038)(Net, RepNotify, ...)`
* `TArray<FCommissionInstance> ActiveCommissions; // 0x2E08(0x0010)(Net, RepNotify, ...)`
* `FFMapint64int CompletedCommissions; // 0x2E28(0x01F0)(Net, ...)`
* `TArray<FQuestGiverMapIndicator> QuestMapIndicators; // 0x3018(0x0010)(Net, RepNotify, ...)`
* `TArray<FAoCStoryArcQuestInstance> ActiveStoryArcQuests; // 0x3028(0x0010)(Net, Transient, RepNotify, ...)`
* `TArray<FAoCStoryArcQuestInstance> CompletedStoryArcQuests; // 0x3048(0x0010)(Net, Transient, ...)`
* `bool bIsThePuppetMaster; // 0x3058(0x0001)(Net, ...)`
* `FInGameSettings CharacterInGameSettings; // 0x3068(0x00B8)(Net, Transient, RepNotify, ...)`
* `TArray<FMarkerData> MarkedTargets; // 0x3130(0x0010)(Net, RepNotify, ...)`

Full dump: `D:/DEV/AOC/AoCPlayerController_NetProps.txt`

## APlayerPawn_C / APlayerCharacter Net properties
`APlayerPawn_C` is BlueprintGeneratedClass extending `APlayerCharacter`. `APlayerCharacter` is defined in `GameSystemsPlugin_classes.hpp` at line 3397 extending `ABaseCharacter`. SDK dump shows no explicit `(Net` flags in the immediate `APlayerCharacter` block snippet; Net-replicated properties are inherited from `ABaseCharacter` / engine base classes. Full extraction requires parsing the `ABaseCharacter` class definition.

## AoCPlayerState Net properties
`AAoCPlayerState : public APlayerState` defined in `GameSystemsPlugin_classes.hpp` at line 16638.

Net-marked properties extracted:
* `EItemLocation ItemLocationType; // 0x0290(0x0001)(Net, ZeroConstructor, Transient, IsPlainOldData, NoDestructor, HasGetValueTypeHash, NativeAccessSpecifierPrivate)`
* `TArray<FStorageMaxStackSizeModifier> StorageMaxStackSizeModifiers; // 0x0298(0x0010)(Net, ZeroConstructor, NativeAccessSpecifierPublic)`
* `TArray<FAppearanceId> AppearanceIDs; // 0x06D8(0x0010)(Net, ZeroConstructor, RepNotify, NativeAccessSpecifierPrivate)`
* `FAppearanceInfoId SharedAppearanceInfoId; // 0x06E8(0x0018)(Net, RepNotify, NoDestructor, HasGetValueTypeHash, NativeAccessSpecifierPrivate)`
* `uint8 bForceHideHeldItems : 1; // 0x09C0(0x0001)(BitIndex:0x00, PropSize:0x0001 (Net, Transient, RepNotify, NoDestructor, HasGetValueTypeHash, NativeAccessSpecifierPrivate))`
* `FStatInt32Rep StatRepInt32Owner; // 0x06A8(0x0160)(Net, Transient, NativeAccessSpecifierPrivate)`
* `FStatInt32Rep StatRepInt32ProxyOnly; // 0x0808(0x0160)(Net, Transient, NativeAccessSpecifierPrivate)`
* `FStatInt32Rep StatRepInt32OwnerProxy; // 0x0968(0x0160)(Net, Transient, NativeAccessSpecifierPrivate)`
* `FStatInt32Rep StatRepInt32EveryoneProxy; // 0x0AC8(0x0160)(Net, Transient, NativeAccessSpecifierPrivate)`
* `FStatFloatArrayRep StatRepFloatArrayOwner; // 0x0C28(0x0160)(Net, Transient, NativeAccessSpecifierPrivate)`
* `FStatFloatArrayRep StatRepFloatArrayProxyOnly; // 0x0D88(0x0160)(Net, Transient, NativeAccessSpecifierPrivate)`
* `FStatFloatArrayRep StatRepFloatArrayOwnerProxy; // 0x0EE8(0x0160)(Net, Transient, NativeAccessSpecifierPrivate)`
* `FStatFloatArrayRep StatRepFloatArrayEveryoneProxy; // 0x1048(0x0160)(Net, Transient, NativeAccessSpecifierPrivate)`
* `FEffectInstArray CurrentEffects; // 0x11C8(0x0160)(Net, Transient, RepNotify, ContainsInstancedReference, NativeAccessSpecifierPrivate)`
* `FCrowdControlState CrowdControlState; // 0x13E0(0x00F0)(Net, Transient, RepNotify, NoDestructor, ContainsInstancedReference, NativeAccessSpecifierPrivate)`

## Next
* Build handle-ordered JSON/C# schema for all three classes and verify with SchemaSpawnTests
