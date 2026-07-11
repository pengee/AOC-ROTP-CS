// Phase D — Character Pawn schema (port of protocol/schema/pawn_schema.cpp).

namespace Aoc.GameServer.Protocol.Schema;

public static class PawnSchema
{
    public static ActorSchema Build()
    {
        var s = new ActorSchema
        {
            Type = ActorType.Pawn,
            ClassName = "AAoCCharacter",
            DefaultBlueprintPath = "/Game/ThirdPersonCPP/Blueprints/PlayerPawn",
            ArchetypeNetGuid = 0,
            LevelNetGuid = 10,
        };

        s.RootProperties = new List<PropertySchema>
        {
            Prop(1, "ActorLocation", PropType.FVector, true),
            Prop(2, "ActorRotation", PropType.FRotator, true),
            Prop(3, "Velocity", PropType.FVector, true),
            Prop(4, "AttachmentReplication", PropType.ByteArray, true),
            Prop(5, "Controller", PropType.NetGUID, true),
            Prop(6, "PlayerState", PropType.NetGUID, true),
            Prop(7, "AttachedPawn", PropType.NetGUID, true),
            Prop(8, "MountedPawn", PropType.NetGUID, true),
            Prop(9, "ActorStatus", PropType.UInt32, true),
            Prop(10, "bIsDead", PropType.Bool, true),
        };

        s.Components = new List<ComponentSchema>
        {
            AlignmentComponent(),
            InteractInfoComponent(),
            CharacterInformationComponent(),
            CombatInfoComponent(),
            AbilityComponent(),
            StatsComponent(),
        };

        return s;
    }

    private static ComponentSchema AlignmentComponent() => new()
    {
        ClassName = "AlignmentComponent",
        Properties = new List<PropertySchema>
        {
            Prop(1, "Alignment", PropType.UInt32, true),
            Prop(2, "CorruptionLevel", PropType.UInt32, true),
            Prop(3, "CurrentCorruption", PropType.UInt32, true),
            Prop(4, "FactionId", PropType.UInt32, true),
        },
    };

    private static ComponentSchema InteractInfoComponent() => new()
    {
        ClassName = "InteractInfo",
        Properties = new List<PropertySchema>
        {
            Prop(1, "bCanInteract", PropType.Bool, false),
            Prop(2, "InteractType", PropType.UInt8, false),
            Prop(3, "InteractRange", PropType.Float, false),
        },
    };

    private static ComponentSchema CharacterInformationComponent() => new()
    {
        ClassName = "CharacterInformationComponent",
        Properties = new List<PropertySchema>
        {
            Prop(1, "CharacterName", PropType.FString, true),
            Prop(2, "PrimaryArchetype", PropType.UInt32, true),
            Prop(3, "CharacterRace", PropType.UInt32, true),
            Prop(4, "CharacterGender", PropType.UInt32, true),
            Prop(5, "CharacterAlignment", PropType.UInt32, true),
            Prop(6, "CharacterLevel", PropType.UInt32, true),
            Prop(7, "AdventureLevel", PropType.UInt32, true),
            Prop(8, "CharacterTitle", PropType.FString, true),
            Prop(9, "CharacterGuildName", PropType.FString, true),
            Prop(10, "CharacterCitizenNodeId", PropType.NetGUID, true),
            Prop(11, "CharacterCustomization", PropType.ByteArray, true),
            Prop(12, "AppearanceIDs", PropType.ByteArray, true),
        },
    };

    private static ComponentSchema CombatInfoComponent() => new()
    {
        ClassName = "CombatInfo",
        Properties = new List<PropertySchema>
        {
            Prop(1, "CombatState", PropType.UInt8, true),
            Prop(2, "InCombat", PropType.Bool, true),
            Prop(3, "CurrentTarget", PropType.NetGUID, true),
            Prop(4, "CombatSkills", PropType.CustomDelta, true),
            Prop(5, "ActiveTargets", PropType.CustomDelta, true),
        },
    };

    private static ComponentSchema AbilityComponent() => new()
    {
        ClassName = "AbilityComponent",
        Properties = new List<PropertySchema>
        {
            Prop(1, "ActiveAbilities", PropType.CustomDelta, true),
            Prop(2, "Cooldowns", PropType.CustomDelta, true),
            Prop(3, "HotbarSlots", PropType.CustomDelta, true),
            Prop(4, "ChannelingData", PropType.CustomDelta, true),
        },
    };

    private static ComponentSchema StatsComponent() => new()
    {
        ClassName = "StatsComponent",
        Properties = new List<PropertySchema>
        {
            Prop(1, "HealthData", PropType.CustomDelta, true),
            Prop(2, "ManaData", PropType.CustomDelta, true),
            Prop(3, "StaminaData", PropType.CustomDelta, true),
            Prop(4, "CurrentHealth", PropType.Float, true),
            Prop(5, "MaxHealth", PropType.Float, true),
            Prop(6, "CurrentMana", PropType.Float, true),
            Prop(7, "MaxMana", PropType.Float, true),
            Prop(8, "CurrentStamina", PropType.Float, true),
            Prop(9, "MaxStamina", PropType.Float, true),
        },
    };

    private static PropertySchema Prop(uint handle, string name, PropType type, bool repNotify)
        => new() { Handle = handle, Name = name, Type = type, IsRepNotify = repNotify };
}
