namespace Aoc.GameServer.Protocol.Schema
{
    /// <summary>
    /// PlayerState schema: defines the replicated property layout for AAoCPlayerState
    /// including Score/Ping/PlayerName/PlayerId/UniqueId, character archetype/guild/node,
    /// siege participant display data, cooldown expiration, death info, alignments, and currency.
    /// </summary>
    public static class PlayerStateSchema
    {
        /// <summary>
        /// Build the PlayerState (AAoCPlayerState) ActorSchema with all root-level properties.
        /// </summary>
        /// <returns>The complete ActorSchema for PlayerState.</returns>
        public static ActorSchema Build() =>  new()
        {
            Type = ActorType.PlayerState,
            ClassName = "AAoCPlayerState",
            DefaultBlueprintPath = "/Game/ThirdPersonCPP/Blueprints/AoCPlayerStateBP",
            ArchetypeNetGuid = 0,
            LevelNetGuid = 10,
            RootProperties =
            [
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
                Prop(20, "CharacterInGameSettings", PropType.ByteArray, true)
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
}
