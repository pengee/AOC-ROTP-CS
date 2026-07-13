namespace Aoc.GameServer.Protocol.Schema;

/// <summary>
/// Character Pawn schema: defines the replicated property layout for AAoCCharacter
/// including ActorLocation/ActorRotation/Velocity, attachment replication, controller/player state,
/// and 6 components (Alignment, InteractInfo, CharacterInformation, CombatInfo, Ability, Stats).
/// </summary>
public static class PawnSchema
{
    /// <summary>
    /// Build the Character Pawn (AAoCCharacter) ActorSchema with root properties and 6 sub-object components.
    /// </summary>
    /// <returns>The complete ActorSchema for Pawn.</returns>
    public static ActorSchema Build() => new()
    {
        Type = ActorType.Pawn,
        ClassName = "AAoCCharacter",
        DefaultBlueprintPath = "/Game/ThirdPersonCPP/Blueprints/PlayerPawn",
        ArchetypeNetGuid = 0,
        LevelNetGuid = 10,
        RootProperties =
        [
            Prop(1, "ActorLocation", PropType.FVector, true),
            Prop(2, "ActorRotation", PropType.FRotator, true),
            Prop(3, "Velocity", PropType.FVector, true),
            Prop(4, "AttachmentReplication", PropType.ByteArray, true),
            Prop(5, "Controller", PropType.NetGUID, true),
            Prop(6, "PlayerState", PropType.NetGUID, true),
            Prop(7, "AttachedPawn", PropType.NetGUID, true),
            Prop(8, "MountedPawn", PropType.NetGUID, true),
            Prop(9, "ActorStatus", PropType.UInt32, true),
            Prop(10, "bIsDead", PropType.Bool, true)
        ],
        Components =
        [
            AlignmentComponent(),
            InteractInfoComponent(),
            CharacterInformationComponent(),
            CombatInfoComponent(),
            AbilityComponent(),
            StatsComponent()
        ]
    };

    /// <summary>
    /// Build the AlignmentComponent schema with alignment, corruption level, faction ID properties.
    /// </summary>
    /// <returns>A ComponentSchema for AlignmentComponent.</returns>
    private static ComponentSchema AlignmentComponent() => new()
    {
        ClassName = "AlignmentComponent",
        Properties =
        [
            Prop(1, "Alignment", PropType.UInt32, true),
            Prop(2, "CorruptionLevel", PropType.UInt32, true),
            Prop(3, "CurrentCorruption", PropType.UInt32, true),
            Prop(4, "FactionId", PropType.UInt32, true)
        ],
    };

    /// <summary>
    /// Build the InteractInfoComponent schema with interaction capability, type, and range properties.
    /// </summary>
    /// <returns>A ComponentSchema for InteractInfo.</returns>
    private static ComponentSchema InteractInfoComponent() => new()
    {
        ClassName = "InteractInfo",
        Properties =
        [
            Prop(1, "bCanInteract", PropType.Bool, false),
            Prop(2, "InteractType", PropType.UInt8, false),
            Prop(3, "InteractRange", PropType.Float, false)
        ],
    };

    /// <summary>
    /// Build the CharacterInformationComponent schema with
    /// name, archetype, race, gender, alignment, level, title, guild, citizen node, customization, and appearance properties.
    /// </summary>
    /// <returns>A ComponentSchema for CharacterInformationComponent.</returns>
    private static ComponentSchema CharacterInformationComponent() => new()
    {
        ClassName = "CharacterInformationComponent",
        Properties =
        [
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
            Prop(12, "AppearanceIDs", PropType.ByteArray, true)
        ],
    };

    /// <summary>
    /// Build the CombatInfoComponent schema with combat state,
    /// in-combat flag, current target, combat skills, and active targets properties.
    /// </summary>
    /// <returns>A ComponentSchema for CombatInfo.</returns>
    private static ComponentSchema CombatInfoComponent() => new()
    {
        ClassName = "CombatInfo",
        Properties =
        [
            Prop(1, "CombatState", PropType.UInt8, true),
            Prop(2, "InCombat", PropType.Bool, true),
            Prop(3, "CurrentTarget", PropType.NetGUID, true),
            Prop(4, "CombatSkills", PropType.CustomDelta, true),
            Prop(5, "ActiveTargets", PropType.CustomDelta, true)
        ],
    };

    /// <summary>
    /// Build the AbilityComponent schema with active abilities, cool-downs, action bar slots, and channeling data properties.
    /// </summary>
    /// <returns>A ComponentSchema for AbilityComponent.</returns>
    private static ComponentSchema AbilityComponent() => new()
    {
        ClassName = "AbilityComponent",
        Properties =
        [
            Prop(1, "ActiveAbilities", PropType.CustomDelta, true),
            Prop(2, "Cooldowns", PropType.CustomDelta, true),
            Prop(3, "HotbarSlots", PropType.CustomDelta, true),
            Prop(4, "ChannelingData", PropType.CustomDelta, true)
        ],
    };

    /// <summary>
    /// Build the StatsComponent schema with health, mana, stamina data and current/max values for each.
    /// </summary>
    /// <returns>A ComponentSchema for StatsComponent.</returns>
    private static ComponentSchema StatsComponent() => new()
    {
        ClassName = "StatsComponent",
        Properties =
        [
            Prop(1, "HealthData", PropType.CustomDelta, true),
            Prop(2, "ManaData", PropType.CustomDelta, true),
            Prop(3, "StaminaData", PropType.CustomDelta, true),
            Prop(4, "CurrentHealth", PropType.Float, true),
            Prop(5, "MaxHealth", PropType.Float, true),
            Prop(6, "CurrentMana", PropType.Float, true),
            Prop(7, "MaxMana", PropType.Float, true),
            Prop(8, "CurrentStamina", PropType.Float, true),
            Prop(9, "MaxStamina", PropType.Float, true)
        ],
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
