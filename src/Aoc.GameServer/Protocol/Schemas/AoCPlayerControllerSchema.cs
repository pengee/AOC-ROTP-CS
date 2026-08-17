namespace Aoc.GameServer.Protocol.Schemas
{
    public static class AoCPlayerControllerSchema
    {
        public static readonly IReadOnlyList<ReplicationProperty> Properties = new List<ReplicationProperty>
        {
            new(0, "CaravanRecoveryTransform", "FTransform", 0x0AE0, 0x0060, "Net,IsPlainOldData,RepNotify,NoDestructor,Protected,HasGetValueTypeHash,NativeAccessSpecifierProtected"),
            new(1, "bRegisteredForDamageMeter", "bool", 0x0DA8, 0x0001, "Net,ZeroConstructor,Transient,IsPlainOldData,RepNotify,NoDestructor,HasGetValueTypeHash,NativeAccessSpecifierPublic"),
            new(2, "bEnableCaravanRecovery", "uint8 bitfield", 0x1588, 0x0001, "Net,RepNotify,NoDestructor,HasGetValueTypeHash,NativeAccessSpecifierPublic"),
            new(3, "CaravanLaunchNode", "int64", 0x1590, 0x0008, "Net,ZeroConstructor,IsPlainOldData,NoDestructor,HasGetValueTypeHash,NativeAccessSpecifierPublic"),
            new(4, "CaravanRecoveryExpiration", "int64", 0x1598, 0x0008, "Net,ZeroConstructor,IsPlainOldData,NoDestructor,HasGetValueTypeHash,NativeAccessSpecifierPublic"),
            new(5, "EventDebugInfo", "TArray<FEventDebugInfo>", 0x1E00, 0x0010, "Net,ZeroConstructor,Transient,RepNotify,NativeAccessSpecifierPublic"),
            new(6, "GameEventMapDisplayData", "FFMapFGuidFGameEventMapDisplayDataEntry", 0x1E20, 0x01F0, "Net,RepNotify,NativeAccessSpecifierPublic"),
            new(7, "CurrentSurveyingResults", "FSurveyResult", 0x28D8, 0x0048, "Net,RepNotify,NativeAccessSpecifierPrivate"),
            new(8, "ControllersOriginalPawn", "APawn*", 0x29D8, 0x0008, "Net,ZeroConstructor,NoDestructor,UObjectWrapper,HasGetValueTypeHash,NativeAccessSpecifierPrivate"),
            new(9, "ControlledExternalPawn", "TWeakObjectPtr<ABaseCharacter>", 0x29E0, 0x0008, "Net,ZeroConstructor,IsPlainOldData,NoDestructor,UObjectWrapper,HasGetValueTypeHash,NativeAccessSpecifierPrivate"),
            new(10, "CharacterLoadTracker", "FCharacterLoadTracker", 0x29E8, 0x0010, "Net,NativeAccessSpecifierPrivate"),
            new(11, "SummonCooldownTimer", "float", 0x2A00, 0x0004, "Net,ZeroConstructor,IsPlainOldData,NoDestructor,HasGetValueTypeHash,NativeAccessSpecifierPrivate"),
            new(12, "GameEventInfo", "FPlayerGameEventInfo", 0x2A08, 0x0050, "Net,Transient,RepNotify,NativeAccessSpecifierPrivate"),
            new(13, "GameEventSpawnIndicators", "FGameEventSpawnMapDisplayFastArray", 0x2A58, 0x0118, "Net,Transient,RepNotify,NativeAccessSpecifierPrivate"),
            new(14, "Name_0", "FString", 0x2B70, 0x0010, "Net,ZeroConstructor,Transient,RepNotify,HasGetValueTypeHash,NativeAccessSpecifierPrivate"),
            new(15, "DefaultRespawnInfo", "FRespawnInfo", 0x2B80, 0x0020, "Net,NoDestructor,NativeAccessSpecifierPrivate"),
            new(16, "CommissionInstancePendingAccept", "FCommissionInstance", 0x2BA0, 0x0220, "Net,Transient,RepNotify,NativeAccessSpecifierPrivate"),
            new(17, "CurrentCommissionBoard", "FCommissionBoardList", 0x2DC0, 0x0038, "Net,RepNotify,NativeAccessSpecifierPrivate"),
            new(18, "ActiveCommissions", "TArray<FCommissionInstance>", 0x2E08, 0x0010, "Net,ZeroConstructor,RepNotify,NativeAccessSpecifierPrivate"),
            new(19, "CompletedCommissions", "FFMapint64int", 0x2E28, 0x01F0, "Net,NativeAccessSpecifierPrivate"),
            new(20, "QuestMapIndicators", "TArray<FQuestGiverMapIndicator>", 0x3018, 0x0010, "Net,ZeroConstructor,RepNotify,NativeAccessSpecifierPrivate"),
            new(21, "ActiveStoryArcQuests", "TArray<FAoCStoryArcQuestInstance>", 0x3028, 0x0010, "Net,ZeroConstructor,Transient,RepNotify,NativeAccessSpecifierPrivate"),
            new(22, "CompletedStoryArcQuests", "TArray<FAoCStoryArcQuestInstance>", 0x3048, 0x0010, "Net,ZeroConstructor,Transient,NativeAccessSpecifierPrivate"),
            new(23, "bIsThePuppetMaster", "bool", 0x3058, 0x0001, "Net,ZeroConstructor,IsPlainOldData,NoDestructor,HasGetValueTypeHash,NativeAccessSpecifierPrivate"),
            new(24, "CharacterInGameSettings", "FInGameSettings", 0x3068, 0x00B8, "Net,Transient,RepNotify,NativeAccessSpecifierPrivate"),
            new(25, "MarkedTargets", "TArray<FMarkerData>", 0x3130, 0x0010, "Net,ZeroConstructor,RepNotify,NativeAccessSpecifierPrivate")
        };
    }
}
