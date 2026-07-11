// Phase D — schema registry (port of protocol/schema/schema_registry.{h,cpp}).

using System.Collections.Generic;

namespace Aoc.GameServer.Protocol.Schema;

public sealed class SchemaRegistry
{
    private static readonly SchemaRegistry _instance = new();
    public static SchemaRegistry Instance => _instance;

    private readonly Dictionary<ActorType, ActorSchema> _schemas = new();
    private readonly Dictionary<string, ActorType> _byBpPath = new();
    private bool _loaded;

    public void LoadAll()
    {
        if (_loaded) return;

        Register(PcSchema.Build());
        Register(PawnSchema.Build());
        Register(PlayerStateSchema.Build());

        _loaded = true;
    }

    private void Register(ActorSchema s)
    {
        _schemas[s.Type] = s;
        if (!string.IsNullOrEmpty(s.DefaultBlueprintPath))
            _byBpPath[s.DefaultBlueprintPath] = s.Type;
    }

    public ActorSchema? GetSchema(ActorType type)
        => _schemas.TryGetValue(type, out var s) ? s : null;

    public ActorSchema? GetSchemaByBpPath(string bpPath)
        => _byBpPath.TryGetValue(bpPath, out var t) ? GetSchema(t) : null;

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
