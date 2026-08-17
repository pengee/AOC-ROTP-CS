namespace Aoc.GameServer.Protocol.Schemas
{
    /// <summary>
    /// SDK-derived replication property handle map for the player pawn (<c>APlayerPawn_C</c>).
    ///
    /// Derived first-principles from the Dumper-7 SDK headers (external ground-truth path
    /// <c>D:\DEV\AOC\SDK\</c>), exactly mirroring <c>AoCPlayerControllerSchema</c> /
    /// <c>docs/schema/PhaseB_Schema_Extraction_AoCPlayerController.md</c>. The pawn's net
    /// properties are inherited along the class hierarchy and concatenated BASE-FIRST
    /// (the order UE5's RepLayout appends them: parent <c>GetLifetimeReplicatedProps</c>
    /// is called before the derived class's). Handles are the 0-based index in that order.
    ///
    /// Hierarchy (SDK source files):
    ///   AActor            Engine_classes.hpp
    ///   APawn    : AActor Engine_classes.hpp
    ///   ACharacter: APawn Engine_classes.hpp
    ///   ABaseCharacter : ACharacter GameSystemsPlugin_classes.hpp
    ///   APlayerCharacter : ABaseCharacter GameSystemsPlugin_classes.hpp
    ///   APlayerPawn_C : APlayerCharacter PlayerPawn_classes.hpp   (Blueprint, adds 0 net props)
    ///
    /// NOTE on exact handle numbering: the SDK gives the SET of net properties, their types,
    /// and their in-class offset order. UE5's actual RepLayout handle assignment follows the
    /// <c>DOREPLIFETIME</c> call order in each class's .cpp (≈ offset order, but not guaranteed
    /// identical). The authoritative handle order is the one the real client uses, recoverable
    /// only from a captured pawn post-V3 property stream. Until the pawn V3→post-V3 topology is
    /// verified and a reassembled pawn fixture (with emulator GUIDs) exists, the BitDiff oracle
    /// for M2 cannot be closed — so this map is the first-principles SOURCE OF TRUTH that the
    /// capture must validate, NOT a claim of byte-exact parity.
    /// </summary>
    public static class APlayerPawnSchema
    {
        public const string ClassName = "APlayerPawn_C";
        public const string BaseClass = "APlayerCharacter";
        public const string Note = "Blueprint class extends APlayerCharacter→ABaseCharacter→ACharacter→APawn→AActor. Net properties are inherited from the base hierarchy; APlayerPawn_C itself declares 0 net props. Appearance is a STABLY-NAMED sub-object \"Character Appearance\" replicated on the PAWN channel. Handle order is base-first (AActor→APawn→ACharacter→ABaseCharacter).";

        // 31 root net properties, base-first, 0-based handle = list index.
        public static readonly IReadOnlyList<ReplicationProperty> Properties = new List<ReplicationProperty>
        {
            // ── AActor (14) ──
            new(0,  "bIsPromotingReplicated",            "bool",                       0x0080, 0x0001, "Net,ZeroConstructor,IsPlainOldData,NoDestructor,HasGetValueTypeHash,NativeAccessSpecifierPrivate"),
            new(1,  "bIsLightweightProxyReplicated",     "bool",                       0x0081, 0x0001, "Net,ZeroConstructor,IsPlainOldData,NoDestructor,HasGetValueTypeHash,NativeAccessSpecifierPrivate"),
            new(2,  "bReplicateMovement",                "uint8",                      0x00D0, 0x0001, "BitIndex:0x04,PropSize:0x0001(Edit,Net,DisableEditOnInstance,RepNotify,NoDestructor,HasGetValueTypeHash,NativeAccessSpecifierPrivate)"),
            new(3,  "bHidden",                           "uint8",                      0x00E0, 0x0001, "BitIndex:0x00,PropSize:0x0001(Edit,BlueprintVisible,BlueprintReadOnly,Net,Interp,NoDestructor,HasGetValueTypeHash,NativeAccessSpecifierPrivate)"),
            new(4,  "bTearOff",                          "uint8",                      0x00E0, 0x0001, "BitIndex:0x01,PropSize:0x0001(Net,NoDestructor,HasGetValueTypeHash,NativeAccessSpecifierPrivate)"),
            new(5,  "bCanBeDamaged",                     "uint8",                      0x00E1, 0x0001, "BitIndex:0x03,PropSize:0x0001(Edit,BlueprintVisible,Net,SaveGame,NoDestructor,HasGetValueTypeHash,NativeAccessSpecifierPrivate)"),
            new(6,  "bReplicates",                       "uint8",                      0x00E2, 0x0001, "BitIndex:0x04,PropSize:0x0001(Edit,BlueprintVisible,BlueprintReadOnly,Net,DisableEditOnInstance,RepNotify,NoDestructor,Protected,HasGetValueTypeHash,NativeAccessSpecifierProtected)"),
            new(7,  "ReplicatedMovement",                "FRepMovement",               0x00E8, 0x0070, "Edit,Net,DisableEditOnInstance,RepNotify,NoDestructor,AdvancedDisplay,NativeAccessSpecifierPrivate"),
            new(8,  "RemoteRole",                        "ENetRole",                   0x0164, 0x0001, "Edit,Net,ZeroConstructor,DisableEditOnTemplate,Transient,EditConst,IsPlainOldData,NoDestructor,HasGetValueTypeHash,NativeAccessSpecifierPrivate"),
            new(9,  "AttachmentReplication",             "FRepAttachment",             0x0170, 0x0060, "Net,Transient,RepNotify,NoDestructor,ContainsInstancedReference,Protected,NativeAccessSpecifierProtected"),
            new(10, "Owner",                             "AActor*",                    0x01D0, 0x0008, "Net,ZeroConstructor,RepNotify,NoDestructor,UObjectWrapper,HasGetValueTypeHash,NativeAccessSpecifierPublic"),
            new(11, "Role",                              "ENetRole",                   0x01E0, 0x0001, "Edit,Net,ZeroConstructor,DisableEditOnTemplate,EditConst,IsPlainOldData,NoDestructor,HasGetValueTypeHash,NativeAccessSpecifierPrivate"),
            new(12, "NetDormancy",                       "ENetDormancy",               0x01E1, 0x0001, "Edit,BlueprintVisible,BlueprintReadOnly,Net,ZeroConstructor,DisableEditOnInstance,IsPlainOldData,RepNotify,NoDestructor,HasGetValueTypeHash,NativeAccessSpecifierPublic"),
            new(13, "Instigator",                        "APawn*",                     0x0218, 0x0008, "BlueprintVisible,Net,ZeroConstructor,RepNotify,NoDestructor,ExposeOnSpawn,UObjectWrapper,HasGetValueTypeHash,NativeAccessSpecifierPrivate"),

            // ── APawn (3) ──
            new(14, "RemoteViewPitch",                  "uint8",                      0x035A, 0x0001, "Net,ZeroConstructor,IsPlainOldData,NoDestructor,HasGetValueTypeHash,NativeAccessSpecifierPublic"),
            new(15, "PlayerState",                      "APlayerState*",              0x0368, 0x0008, "BlueprintVisible,BlueprintReadOnly,Net,ZeroConstructor,RepNotify,NoDestructor,UObjectWrapper,HasGetValueTypeHash,NativeAccessSpecifierPrivate"),
            new(16, "Controller",                       "AController*",               0x0380, 0x0008, "Net,ZeroConstructor,RepNotify,NoDestructor,UObjectWrapper,HasGetValueTypeHash,NativeAccessSpecifierPublic"),

            // ── ACharacter (11) ──
            new(17, "ReplicatedBasedMovement",          "FBasedMovementInfo",         0x0438, 0x0050, "Net,RepNotify,NoDestructor,ContainsInstancedReference,Protected,NativeAccessSpecifierProtected"),
            new(18, "AnimRootMotionTranslationScale",    "float",                     0x0488, 0x0004, "Net,ZeroConstructor,IsPlainOldData,NoDestructor,Protected,HasGetValueTypeHash,NativeAccessSpecifierProtected"),
            new(19, "ReplicatedServerLastTransformUpdateTimeStamp", "float",            0x04D0, 0x0004, "Net,ZeroConstructor,IsPlainOldData,NoDestructor,Protected,HasGetValueTypeHash,NativeAccessSpecifierProtected"),
            new(20, "ReplayLastTransformUpdateTimeStamp","float",                      0x04E8, 0x0004, "Net,ZeroConstructor,IsPlainOldData,RepNotify,NoDestructor,Protected,HasGetValueTypeHash,NativeAccessSpecifierProtected"),
            new(21, "ReplicatedMovementMode",            "uint8",                      0x04EC, 0x0001, "Net,ZeroConstructor,IsPlainOldData,RepNotify,NoDestructor,Protected,HasGetValueTypeHash,NativeAccessSpecifierProtected"),
            new(22, "ReplicatedGravityDirection",       "FVector_NetQuantizeNormal",  0x04F0, 0x0018, "Net,NoDestructor,Protected,HasGetValueTypeHash,NativeAccessSpecifierProtected"),
            new(23, "bIsCrouched",                       "uint8",                      0x052C, 0x0001, "BitIndex:0x00,PropSize:0x0001(BlueprintVisible,BlueprintReadOnly,Net,RepNotify,NoDestructor,HasGetValueTypeHash,NativeAccessSpecifierPublic)"),
            new(24, "bProxyIsJumpForceApplied",         "uint8",                      0x052C, 0x0001, "BitIndex:0x01,PropSize:0x0001(Net,Transient,NoDestructor,HasGetValueTypeHash,NativeAccessSpecifierPublic)"),
            new(25, "JumpMaxHoldTime",                   "float",                      0x053C, 0x0004, "Edit,BlueprintVisible,Net,ZeroConstructor,IsPlainOldData,NoDestructor,HasGetValueTypeHash,NativeAccessSpecifierPublic"),
            new(26, "JumpMaxCount",                      "int32",                      0x0540, 0x0004, "Edit,BlueprintVisible,Net,ZeroConstructor,IsPlainOldData,NoDestructor,HasGetValueTypeHash,NativeAccessSpecifierPublic"),
            new(27, "RepRootMotion",                     "FRepRootMotionMontage",      0x0660, 0x00D8, "Net,RepNotify,ContainsInstancedReference,NativeAccessSpecifierPublic"),

            // ── ABaseCharacter (3) ──
            new(28, "CurrentMovementInput",             "FPlayerMovementInput",       0x0F20, 0x0010, "Net,Transient,NoDestructor,NativeAccessSpecifierPublic"),
            new(29, "bIsSwimmingAtTop",                  "bool",                       0x0F30, 0x0001, "Net,ZeroConstructor,Transient,IsPlainOldData,NoDestructor,HasGetValueTypeHash,NativeAccessSpecifierPublic"),
            new(30, "bWantsToWalk",                      "uint8",                      0x0F31, 0x0001, "BitIndex:0x00,PropSize:0x0001(BlueprintVisible,BlueprintReadOnly,Net,NoDestructor,HasGetValueTypeHash,NativeAccessSpecifierPublic)"),

            // ── APlayerCharacter / APlayerPawn_C ──
            // 0 net properties declared in these classes (verified: no (Net) members in
            // GameSystemsPlugin_classes.hpp APlayerCharacter block or PlayerPawn_classes.hpp).
        };
    }
}
