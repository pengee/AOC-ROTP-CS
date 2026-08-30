namespace Aoc.GameServer.Protocol.Schema
{
    public static class PcSchema
    {
        public static ActorSchema Build() => new()
        {
            Type = ActorType.PlayerController,
            ClassName = "AAoCPlayerController",
            DefaultBlueprintPath = "/Game/ThirdPersonCPP/Blueprints/AoCPlayerControllerBP",
            ArchetypeNetGuid = 120,
            LevelNetGuid = 10,
            RootProperties =
            [
                // ── AActor (13 NET, handles 1-13) ──
                Prop(1, "AuthServerIDReplicated", PropType.UInt32, false),
                Prop(2, "bReplicateMovement", PropType.Bool, false),
                Prop(3, "bHidden", PropType.Bool, false),
                Prop(4, "bTearOff", PropType.Bool, false),
                Prop(5, "bCanBeDamaged", PropType.Bool, false),
                Prop(6, "bReplicates", PropType.Bool, false),
                Prop(7, "ReplicatedMovement", PropType.ByteArray, true),
                Prop(8, "Instigator", PropType.NetGUID, true),
                Prop(9, "AttachmentReplication", PropType.ByteArray, true),
                Prop(10, "Owner", PropType.NetGUID, false),
                Prop(11, "bOnlyRelevantToOwner", PropType.Bool, false),
                Prop(12, "bAlwaysRelevant", PropType.Bool, false),
                Prop(13, "NetDormancy", PropType.UInt8, false),

                // ── AController (2 NET, handles 14-15) ──
                Prop(14, "PlayerState", PropType.NetGUID, true),
                Prop(15, "Pawn", PropType.NetGUID, false),

                // ── APlayerController (2 NET, handles 16-17) ──
                Prop(16, "TargetViewRotation", PropType.CustomDelta, false),
                Prop(17, "SpawnLocation", PropType.FVector, false),

                // ── AAoCPlayerController (19 NET, handles 18-36) ──
                Prop(18, "Name_0", PropType.FString, false),
                Prop(19, "bRegisteredForDamageMeter", PropType.Bool, true),
                Prop(20, "CaravanLaunchNode", PropType.NetGUID, true),
                Prop(21, "SocketDebugData", PropType.ByteArray, false),
                Prop(22, "CurrentSurveyingScanResults", PropType.ByteArray, true),
                Prop(23, "CurrentSurveyingSearchResults", PropType.ByteArray, true),
                Prop(24, "bEnableVehicleRecovery", PropType.Bool, true),
                Prop(25, "VehicleRecoveryTransform", PropType.ByteArray, true),
                Prop(26, "ControllersOriginalPawn", PropType.NetGUID, false),
                Prop(27, "ControlledExternalPawn", PropType.NetGUID, false),
                Prop(28, "CharacterLoadTracker", PropType.ByteArray, false),
                Prop(29, "SummonCooldownTimer", PropType.Float, false),
                Prop(30, "DefaultRespawnInfo", PropType.ByteArray, false),
                Prop(31, "CurrentCommissionBoard", PropType.ByteArray, true),
                Prop(32, "PuppetComponentReference", PropType.NetGUID, false),
                Prop(33, "CharacterInGameSettings", PropType.ByteArray, true),
                Prop(34, "MarkedTargets", PropType.ByteArray, true),
                Prop(35, "CalloutQueueReplication", PropType.ByteArray, false),
                Prop(36, "CurrentDialogueInstance", PropType.NetGUID, true)
            ],
            Components = []
        };

        public static ActorSchema BuildPlayerPawn() => new()
        {
            Type = ActorType.Pawn,
            ClassName = "APlayerPawn_C",
            DefaultBlueprintPath = "/Game/Blueprints/APlayerPawn_C",
            ArchetypeNetGuid = 200,
            LevelNetGuid = 20,
            RootProperties =
            [
                // ── APawn (20 NET, handles 37-56) ──
                Prop(37, "bUseControllerRotationPitch", PropType.Bool, false),
                Prop(38, "bUseControllerRotationYaw", PropType.Bool, false),
                Prop(39, "bUseControllerRotationRoll", PropType.Bool, false),
                Prop(40, "bCanAffectNavigationGeneration", PropType.Bool, false),
                Prop(41, "bIsLocalViewTarget", PropType.Bool, false),
                Prop(42, "BaseEyeHeight", PropType.Float, false),
                Prop(43, "AutoPossessPlayer", PropType.Enum, false),
                Prop(44, "AutoPossessAI", PropType.Enum, false),
                Prop(45, "RemoteViewPitch16", PropType.UInt16, false),
                Prop(46, "RemoteViewPitch", PropType.UInt8, false),
                Prop(47, "AIControllerClass", PropType.NetGUID, false),
                Prop(48, "PlayerState", PropType.NetGUID, true),
                Prop(49, "LastHitBy", PropType.NetGUID, false),
                Prop(50, "Controller", PropType.NetGUID, false),
                Prop(51, "PreviousController", PropType.NetGUID, false),
                Prop(52, "ReceiveControllerChangedDelegate", PropType.ByteArray, false),
                Prop(53, "ReceiveRestartedDelegate", PropType.ByteArray, false),
                Prop(54, "ControlInputVector", PropType.FVector, false),
                Prop(55, "LastControlInputVector", PropType.FVector, false),
                Prop(56, "OverrideInputComponentClass", PropType.NetGUID, false),

                // ── APlayerPawn_C (Blueprint properties, handles 57-...) ──
                // Note: Most are delegates/timelines, only net props matter.
                Prop(57, "IsSwimming", PropType.Bool, false),
                Prop(58, "InitialCameraArmLength", PropType.Double, false),
                Prop(59, "IsDodgeLag", PropType.Bool, false),
                Prop(60, "IsGapCloseLag", PropType.Bool, false),
                Prop(61, "CachedDefaultFOV", PropType.Double, false),
                Prop(62, "DodgeSound", PropType.NetGUID, false),
                Prop(63, "doFaceTarget", PropType.Bool, false),
                Prop(64, "FaceTargetTime", PropType.Double, false),
                Prop(65, "Face_Target", PropType.NetGUID, false),
                Prop(66, "LavaDamageName", PropType.FString, false),
                Prop(67, "doFaceLocation", PropType.Bool, false),
                Prop(68, "FaceTargetLocation", PropType.FVector, false),
                Prop(69, "doFaceDefensiveTarget", PropType.Bool, false),
                Prop(70, "FaceTargetTimer", PropType.ByteArray, false),
                Prop(71, "FaceTargetIsCaravan", PropType.Bool, false),
                Prop(72, "CachedSprintIntensity", PropType.Double, false),
                Prop(73, "OnSetLastDeathLocation", PropType.ByteArray, false)
            ],
            Components =
            [
                // CharacterInformationComponent
                new ComponentSchema 
                { 
                    Handle = 100, 
                    Name = "CharacterInformationComponent", 
                    ClassName = "UCharacterInfo", 
                    Properties = 
                    [
                        Prop(101, "CharacterGuid", PropType.FGuid, true),
                        Prop(102, "CharacterType", PropType.Enum, false),
                        Prop(103, "CharacterName", PropType.FString, false),
                        Prop(104, "CreatureOwnerName", PropType.FString, false),
                        Prop(105, "Race", PropType.Enum, false),
                        Prop(106, "Gender", PropType.Enum, false),
                        Prop(107, "ServerId", PropType.Int32, false),
                        Prop(108, "Level", PropType.Int32, false),
                        Prop(109, "DynamicLevelAmount", PropType.Int32, false),
                        Prop(110, "bHideNameplate", PropType.Bool, false),
                        Prop(111, "bHideNameplateWhenTargeted", PropType.Bool, false),
                        Prop(112, "bGmHidden", PropType.Bool, false),
                        Prop(113, "bGmNoClip", PropType.Bool, false),
                        Prop(114, "bIsPhasedOut", PropType.Bool, false),
                        Prop(115, "bClientIsReadyToPhaseIn", PropType.Bool, false),
                        Prop(116, "PhasedOutStartTime", PropType.Double, false),
                        Prop(117, "bRessurectOnTeleport", PropType.Bool, false),
                        Prop(118, "TeleportState", PropType.Enum, false),
                        Prop(119, "DeferredTeleportData", PropType.ByteArray, false)
                    ]
                }
            ]
        };

        public static ActorSchema BuildPlayerState() => PlayerStateSchema.Build();

        private static PropertySchema Prop(uint handle, string name, PropType type, bool repNotify) => new() { Handle = handle, Name = name, Type = type, IsRepNotify = repNotify };
    }
}
