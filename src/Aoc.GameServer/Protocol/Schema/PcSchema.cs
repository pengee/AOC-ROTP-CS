namespace Aoc.GameServer.Protocol.Schema;

/// <summary>
/// PlayerController schema: defines the replicated property layout for AAoCPlayerController
/// including PlayerState, Pawn, role flags, view target, control rotation, and character metadata.
/// </summary>
public static class PcSchema
{
    /// <summary>
    /// Build the PlayerController (AAoCPlayerController) ActorSchema with all root-level properties.
    /// </summary>
    /// <returns>The complete ActorSchema for PlayerController.</returns>
    public static ActorSchema Build() => new()
    {
        Type = ActorType.PlayerController,
        ClassName = "AAoCPlayerController",
        DefaultBlueprintPath = "/Game/ThirdPersonCPP/Blueprints/AoCPlayerControllerBP",
        ArchetypeNetGuid = 120,
        LevelNetGuid = 10,
        RootProperties =
        [
            Prop(1, "PlayerState", PropType.NetGUID, true),
            Prop(2, "Pawn", PropType.NetGUID, true),
            Prop(3, "bIsGM", PropType.Bool, true),
            Prop(4, "bIsDev", PropType.Bool, true),
            Prop(5, "RemoteRole", PropType.UInt8, true),
            Prop(6, "bNetOwner", PropType.Bool, false),
            Prop(7, "ViewTarget", PropType.NetGUID, true),
            Prop(8, "PlayerCameraManager", PropType.NetGUID, true),
            Prop(9, "ControlRotation", PropType.FRotator, false),
            Prop(10, "bIsSpectator", PropType.Bool, true),
            Prop(11, "SpectatorState", PropType.NetGUID, true),
            Prop(12, "PlayerIndex", PropType.Int32, true),
            Prop(13, "CharacterArchetype", PropType.UInt32, true),
            Prop(14, "CharacterGuildName", PropType.FString, true),
            Prop(15, "CharacterCitizenNodeId", PropType.NetGUID, true),
            Prop(16, "CombatSettings", PropType.NetGUID, true)
        ],
        Components = []
    };

    /// <summary>
    /// Create a PropertySchema with the given handle, name, type, and rep notify flag.
    /// </summary>
    /// <param name="handle">The unique property handle (non-zero).</param>
    /// <param name="name">The human-readable property name.</param>
    /// <param name="type">The wire serialization type.</param>
    /// <param name="repNotify">True if changes to this property trigger a rep notify callback.</param>
    /// <returns>A new PropertySchema instance.</returns>
    private static PropertySchema Prop(uint handle, string name, PropType type, bool repNotify) => new() { Handle = handle, Name = name, Type = type, IsRepNotify = repNotify };
}
