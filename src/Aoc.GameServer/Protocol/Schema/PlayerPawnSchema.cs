using Aoc.GameServer.Protocol.Schemas;

namespace Aoc.GameServer.Protocol.Schema
{
    /// <summary>
    /// Authoritative wire schema for the player pawn (APlayerPawn_C), built from the SDK-derived
    /// 31-handle base-first map in <see cref="APlayerPawnSchema"/>.
    ///
    /// This is the ground-truth handle layout the REAL client uses on the pawn post-V3 property
    /// stream (verified against the captured ch=78 spawn: 31 root properties, handles 0..30,
    /// 5-bit handle width => maxHandle=31, terminator when handle &gt;= 31). It supersedes the
    /// legacy 10-property 1-based <see cref="PawnSchema"/>, which does NOT match the wire.
    ///
    /// Handles 10 (Owner), 13 (Instigator), 15 (PlayerState), 16 (Controller) are UObject*
    /// replicated properties and are typed <see cref="PropType.ObjectRef"/> so they serialize
    /// through the 72-bit compressed-ref encoder (ObjectRefCodec) in the post-V3 stream. The
    /// remaining handles are typed by best-effort mapping (structs fall back to ByteArray, which
    /// is never emitted by the current spawn generator); only the ObjectRef handles are written
    /// by the spawn-time generator, so their exact non-ref types are not on the BitDiff critical
    /// path for MVP.
    /// </summary>
    public static class PlayerPawnSchema
    {
        /// <summary>The post-V3 handle bound (exclusive): valid handles 0..30, terminator == 31.</summary>
        public const int MaxHandle = 31;

        /// <summary>
        /// Build the player-pawn ActorSchema (31 root properties, 0-based handles, 10/13/15/16 = ObjectRef).
        /// </summary>
        public static ActorSchema Build()
        {
            ActorSchema schema = new()
            {
                Type = ActorType.Pawn,
                ClassName = APlayerPawnSchema.ClassName,
                DefaultBlueprintPath = "/Game/ThirdPersonCPP/Blueprints/PlayerPawn",
                ArchetypeNetGuid = 0,
                LevelNetGuid = 0,
            };

            foreach (ReplicationProperty rp in APlayerPawnSchema.Properties)
            {
                schema.RootProperties.Add(new PropertySchema
                {
                    Handle = (uint) rp.Handle,
                    Name = rp.Name,
                    Type = MapType(rp.Type),
                    IsRepNotify = rp.Flags.Contains("RepNotify"),
                });
            }

            return schema;
        }

        private static PropType MapType(string sdkType) => sdkType switch
        {
            "bool" => PropType.Bool,
            "uint8" => PropType.UInt8,
            "int32" => PropType.Int32,
            "float" => PropType.Float,
            "AActor*" or "APawn*" or "APlayerState*" or "AController*" => PropType.ObjectRef,
            // Enums and structs: not emitted by the spawn generator; typed conservatively.
            _ => PropType.ByteArray,
        };
    }
}
