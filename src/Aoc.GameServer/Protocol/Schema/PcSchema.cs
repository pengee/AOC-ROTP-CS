// Phase D — PlayerController schema (port of protocol/schema/pc_schema.cpp).

namespace Aoc.GameServer.Protocol.Schema;

public static class PcSchema
{
    public static ActorSchema Build()
    {
        var s = new ActorSchema
        {
            Type = ActorType.PlayerController,
            ClassName = "AAoCPlayerController",
            DefaultBlueprintPath = "/Game/ThirdPersonCPP/Blueprints/AoCPlayerControllerBP",
            ArchetypeNetGuid = 120,
            LevelNetGuid = 10,
        };

        s.RootProperties = new List<PropertySchema>
        {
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
            Prop(16, "CombatSettings", PropType.NetGUID, true),
        };

        s.Components = new List<ComponentSchema>();
        return s;
    }

    private static PropertySchema Prop(uint handle, string name, PropType type, bool repNotify)
        => new() { Handle = handle, Name = name, Type = type, IsRepNotify = repNotify };
}
