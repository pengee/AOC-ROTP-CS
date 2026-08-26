namespace Aoc.GameServer.Protocol.Schema
{
    /// <summary>
    /// Singleton registry of ActorSchema instances keyed by ActorType and blueprint path.
    /// Loads PlayerController, Pawn, and PlayerState schemas on first LoadAll() call.
    /// </summary>
    public sealed class SchemaRegistry
    {
        // The singleton instance, lazily initialized on first access.
        private static readonly SchemaRegistry _instance = new();
        // The singleton accessor.
        public static SchemaRegistry Instance => _instance;

        // ActorSchema instances keyed by ActorType enum value.
        private readonly Dictionary<ActorType, ActorSchema> _schemas = new();
        // Blueprint path to ActorType mapping for schema lookup by path.
        private readonly Dictionary<string, ActorType> _byBpPath = new();
        // True once LoadAll() has been called.
        private bool _loaded;

        /// <summary>
        /// Load all actor schemas (PlayerController, Pawn, PlayerState) into the registry.
        /// Idempotent — calling multiple times has no effect.
        /// </summary>
        public void LoadAll()
        {
            if (_loaded) return;

            Register(PcSchema.Build());
            Register(PawnSchema.Build());
            Register(PlayerStateSchema.Build());
            Register(NpcSchema.Build());

            _loaded = true;
        }

        /// <summary>
        /// Register an ActorSchema in the type and blueprint-path lookup dictionaries.
        /// </summary>
        /// <param name="s">The ActorSchema to register.</param>
        private void Register(ActorSchema s)
        {
            _schemas[s.Type] = s;
            if (!string.IsNullOrEmpty(s.DefaultBlueprintPath))
                _byBpPath[s.DefaultBlueprintPath] = s.Type;
        }

        /// <summary>
        /// Look up an ActorSchema by ActorType enum value.
        /// </summary>
        /// <param name="type">The ActorType to look up.</param>
        /// <returns>The ActorSchema, or null if not registered.</returns>
        public ActorSchema? GetSchema(ActorType type)
            => _schemas.TryGetValue(type, out var s) ? s : null;

        /// <summary>
        /// Look up an ActorSchema by blueprint path (e.g., "/Game/ThirdPersonCPP/Blueprints/AoCPlayerControllerBP").
        /// </summary>
        /// <param name="bpPath">The blueprint path to look up.</param>
        /// <returns>The ActorSchema, or null if the path is not registered.</returns>
        public ActorSchema? GetSchemaByBpPath(string bpPath)
            => _byBpPath.TryGetValue(bpPath, out var t) ? GetSchema(t) : null;

        /// <summary>
        /// Validate all registered schemas and return a combined error string.
        /// Returns empty if all schemas are valid.
        /// </summary>
        /// <returns>A combined error string describing validation failures across all schemas.</returns>
        public string ValidateAll()
        {
            var err = new System.Text.StringBuilder();
            foreach (var (_, s) in _schemas)
            {
                var e = s.Validate();
                if (!string.IsNullOrEmpty(e)) err.AppendLine($"[{s.ClassName}]\n{e}");
            }
            return err.ToString();
        }
    }
}
