// Phase D — PlayerState schema (port of protocol/schema/player_state_schema.cpp).

namespace Aoc.GameServer.Protocol.Schema;

public static class PlayerStateSchema
{
    public static ActorSchema Build()
    {
        var s = new ActorSchema
        {
            Type = ActorType.PlayerState,
            ClassName = "AAoCPlayerState",
            DefaultBlueprintPath = "/Game/ThirdPersonCPP/Blueprints/AoCPlayerStateBP",
            ArchetypeNetGuid = 0,
            LevelNetGuid = 10,
        };

        s.RootProperties = new List<PropertySchema>
        {
            Prop(1, "Score", PropType.Float, true),
            Prop(2, "Ping", PropType.UInt8, true),
            Prop(3, "PlayerName", PropType.FString, true),
            Prop(4, "PlayerId", PropType.Int32, true),
            Prop(5, "UniqueId", PropType.ByteArray, true),
            Prop(6, "bIsABot", PropType.Bool, true),
            Prop(7, "bIsInactive", PropType.Bool, true),
            Prop(8, "bOnlySpectator", PropType.Bool, true),
            Prop(9, "StartTime", PropType.Int32, true),
            Prop(10, "CharacterArchetype", PropType.UInt32, true),
            Prop(11, "CharacterGuildName", PropType.FString, true),
            Prop(12, "CharacterCitizenNodeId", PropType.NetGUID, true),
            Prop(13, "CharacterGuid", PropType.ByteArray, true),
            Prop(14, "SiegeParticipantDisplayData", PropType.ByteArray, true),
            Prop(15, "RealTimeCooldownExpiration", PropType.CustomDelta, true),
            Prop(16, "DeathInfo", PropType.ByteArray, true),
            Prop(17, "NextAllowedRespawnTime", PropType.Float, true),
            Prop(18, "Alignments", PropType.CustomDelta, true),
            Prop(19, "CurrencyAmount", PropType.CustomDelta, true),
            Prop(20, "CharacterInGameSettings", PropType.ByteArray, true),
        };

        s.Components = new List<ComponentSchema>();
        return s;
    }

    private static PropertySchema Prop(uint handle, string name, PropType type, bool repNotify)
        => new() { Handle = handle, Name = name, Type = type, IsRepNotify = repNotify };
}
