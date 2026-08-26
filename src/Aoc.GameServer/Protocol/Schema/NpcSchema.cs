using Aoc.GameServer.Protocol.Emit;

namespace Aoc.GameServer.Protocol.Schema
{
    /// <summary>
    /// Minimal schema for the 6a proof-of-loop NPC. For 6a the NPC reuses the known-good PlayerPawn
    /// archetype/class path so the real client reliably renders it; 6e swaps in real creature classes
    /// from the SDK dump (<c>D:\DEV\AOC\SDK\</c>). Archetype/level GUIDs mirror the Pawn export.
    /// </summary>
    public sealed class NpcSchema
    {
        public static ActorSchema Build() => new ActorSchema
        {
            Type = ActorType.NPC,
            ClassName = "NpcProofOfLoop",
            DefaultBlueprintPath = AssetStrings.AssetPaths.PlayerPawn,
            ArchetypeNetGuid = SpawnEmitters.PawnArchetypeObj,
            LevelNetGuid = SpawnEmitters.PcLevelObj,
        };
    }
}
