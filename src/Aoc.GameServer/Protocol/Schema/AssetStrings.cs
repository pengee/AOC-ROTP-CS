
namespace Aoc.GameServer.Protocol.Schema
{
    public static class AssetStrings
    {
        public static class Blueprints
        {
            public const string PlayerPawn       = "Default__PlayerPawn_C";
            public const string PlayerState      = "Default__AoCPlayerStateBP_C";
            public const string PlayerController = "Default__AoCPlayerControllerBP_C";
        }

        public static class Assets
        {
            public const string GmCommands      = "GlobalGMCommands";
            public const string PersistentLevel = "PersistentLevel";
            public const string GameWorld       = "Verra_World_Master";
            public const string HudClass        = "BP_AOCHUD_C";   // generated class of /Game/UI/Widgets/BP_AOCHUD
        }

        public static class AssetIds
        {
            public const ulong GmCommandLeaf = 485698175673737329UL;
            public const ulong GmCommandOuter = 158953490572197689UL;
        }
        
        public static class AssetPaths
        {
            public const string GameWorld = "/Game/Levels/Verra_World_Master/Verra_World_Master";
            
            public const string GameSystemsPlugins = "/Script/GameSystemsPlugin";
            
            public const string PlayerPawn       = "/Game/ThirdPersonCPP/Blueprints/PlayerPawn";
            public const string PlayerState      = "/Game/ThirdPersonCPP/Blueprints/AoCPlayerStateBP";
            public const string PlayerController = "/Game/ThirdPersonCPP/Blueprints/AoCPlayerControllerBP";
            public const string HudWidget        = "/Game/UI/Widgets/BP_AOCHUD";
        }

        public static string GetGmCommandObject() => $"{AssetPaths.GameSystemsPlugins}.{Assets.GmCommands}";
    }
}
