// Phase D — actor replication schemas (port of protocol/schema/actor_schema.{h,cpp}).
// Pure data description of replicated properties; no gameplay logic.

namespace Aoc.GameServer.Protocol.Schema;

/// <summary>Actor class family the schema describes.</summary>
public enum ActorType
{
    PlayerController,
    Pawn,
    PlayerState,
    NPC,
    Interactable,
    StaticWorld,
    GameState,
    Count,
}

/// <summary>Wire serialization type for a replicated property.</summary>
public enum PropType
{
    Bool,
    UInt8,
    UInt16,
    UInt32,
    UInt64,
    Int8,
    Int16,
    Int32,
    Int64,
    Float,
    Double,
    FString,
    FName,
    FVector,
    FRotator,
    FQuat,
    NetGUID,
    ByteArray,
    CustomDelta,
}

/// <summary>Optional per-property encoding tuning (quantization scale, etc.).</summary>
public sealed class PropEncodingHints
{
    public float FVectorScale = 100.0f;
    public int FVectorBits = 20;
    public int FStringMaxChars = 512;
    public uint SerializeIntMax = 0;
}

/// <summary>One replicated property on an actor or component.</summary>
public sealed class PropertySchema
{
    public uint Handle;
    public string Name = "";
    public PropType Type = PropType.UInt32;
    public PropEncodingHints Hints = new();
    public bool IsRepNotify;
    public bool IsServerOnly;
}

/// <summary>A subobject component (e.g. CharacterInformationComponent).</summary>
public sealed class ComponentSchema
{
    public string ClassName = "";
    public string DefaultBlueprintPath = "";
    public string ClassPath = "";
    public ulong ClassNetGuid;
    public List<PropertySchema> Properties = new();
}

/// <summary>Full replication schema for one actor class.</summary>
public sealed class ActorSchema
{
    public ActorType Type = ActorType.StaticWorld;
    public string ClassName = "";
    public string DefaultBlueprintPath = "";
    public ulong ArchetypeNetGuid;
    public ulong LevelNetGuid;
    public List<PropertySchema> RootProperties = new();
    public List<ComponentSchema> Components = new();

    public sealed class PropLocation
    {
        public int ComponentIndex = -1;
        public int PropertyIndex = -1;
        public PropertySchema? Prop;
    }

    public PropLocation FindByName(string name)
    {
        var loc = new PropLocation();
        for (int i = 0; i < RootProperties.Count; i++)
        {
            if (RootProperties[i].Name == name)
            {
                loc.ComponentIndex = -1;
                loc.PropertyIndex = i;
                loc.Prop = RootProperties[i];
                return loc;
            }
        }
        for (int c = 0; c < Components.Count; c++)
        {
            for (int p = 0; p < Components[c].Properties.Count; p++)
            {
                if (Components[c].Properties[p].Name == name)
                {
                    loc.ComponentIndex = c;
                    loc.PropertyIndex = p;
                    loc.Prop = Components[c].Properties[p];
                    return loc;
                }
            }
        }
        return loc;
    }

    public string Validate()
    {
        var err = new System.Text.StringBuilder();
        var rootHandles = new HashSet<uint>();
        foreach (var p in RootProperties)
        {
            if (p.Handle == 0) err.AppendLine($"root property '{p.Name}' has handle=0 (reserved for terminator)");
            if (!rootHandles.Add(p.Handle)) err.AppendLine($"root property '{p.Name}' handle {p.Handle} collides");
        }
        foreach (var comp in Components)
        {
            var compHandles = new HashSet<uint>();
            foreach (var p in comp.Properties)
            {
                if (p.Handle == 0) err.AppendLine($"component '{comp.ClassName}' property '{p.Name}' has handle=0");
                if (!compHandles.Add(p.Handle)) err.AppendLine($"component '{comp.ClassName}' property '{p.Name}' handle {p.Handle} collides");
            }
        }
        if (string.IsNullOrEmpty(ClassName)) err.AppendLine("class_name is empty");
        return err.ToString();
    }
}
