using System.Text;

namespace Aoc.GameServer.Protocol.Schema
{
    /// <summary>
    /// Actor class family the schema describes. Used by ActorRegistry and spawn emitters to categorize actors.
    /// </summary>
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

    /// <summary>
    /// Wire serialization type for a replicated property. Maps to the corresponding field in SchemaValue.
    /// </summary>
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
        FGuid,
        Enum,
        /// <summary>
        /// A compressed package-map object reference (UObject* replicated property) in the post-V3
        /// property stream. A NEW (un-mapped) ref is 72 bits: ObjectId(64, LSB-first) + flag byte
        /// 0x01(8). Empirically verified byte-exact against the captured ch=78 PlayerState ref
        /// (rawLE 0xFD 0x38 0x4F 0xA1 0x02 0x88 0x96 0x26 0x01 -> ObjectId=0x26968802A14F38FD,
        /// flag=0x01). Distinct from PropType.NetGUID (the 128-bit FIntrepidNetworkGUID used by
        /// SNA / InternalLoadObject). Encoded by ObjectRefCodec.
        /// </summary>
        ObjectRef,
    }

    /// <summary>
    /// Optional per-property encoding tuning (quantization scale, bit width, max chars).
    /// Used by the replication system to control how property values are serialized on the wire.
    /// </summary>
    public sealed class PropEncodingHints
    {
        // Quantization scale for FVector properties (default 100.0f = centimeter precision).
        public float FVectorScale = 100.0f;
        // Number of bits allocated for FVector position fields (default 20).
        public int FVectorBits = 20;
        // Maximum character count for FString properties (default 512).
        public int FStringMaxChars = 512;
        // Max value for SerializeInt encoding (0 = unlimited).
        public uint SerializeIntMax = 0;
    }

    /// <summary>
    /// One replicated property on an actor or component. Defines handle, name, type, encoding hints,
    /// and replication flags (rep notify, server-only).
    /// </summary>
    public sealed class PropertySchema
    {
        // Unique handle for this property within the actor class (non-zero, reserved 0 for terminator).
        public uint Handle;
        // Human-readable property name (e.g., "Location", "Velocity").
        public string Name = string.Empty;
        // The wire serialization type.
        public PropType Type = PropType.UInt32;
        // Optional encoding hints for this property.
        public PropEncodingHints Hints = new();
        // True if changes to this property trigger a rep notify callback.
        public bool IsRepNotify;
        // True if this property is only replicated from server to client (not client to server).
        public bool IsServerOnly;
    }

    /// <summary>
    /// A sub-object component (e.g. CharacterInformationComponent)
    /// Contains class metadata and its own property list.
    /// </summary>
    public sealed class ComponentSchema
    {
        // The handle for this component in the replication grammar.
        public uint Handle;
        // The display name of this component (e.g., "CharacterInformationComponent").
        public string Name = string.Empty;
        // The component's class name (e.g., "UCharacterInfo").
        public string ClassName = string.Empty;
        // The default blueprint path for this component (e.g., "/Game/Characters/PC/Pawn_PC.Pawn_PC:C_CharacterInformationComponent").
        public string DefaultBlueprintPath = string.Empty;
        // The class blueprint path (e.g., "/Script/Engine.CharacterInformationComponent").
        public string ClassPath = string.Empty;
        // The NetGUID of the component's class.
        public ulong ClassNetGuid;
        // The list of replicated properties defined on this component.
        public List<PropertySchema> Properties = [];
    }

    /// <summary>
    /// Full replication schema for one actor class. Defines root-level properties, components,
    /// archetype/level NetGUIDs, and a FindByName lookup helper.
    /// </summary>
    public sealed class ActorSchema
    {
        // The actor type this schema describes.
        public ActorType Type = ActorType.StaticWorld;
        // The class name (e.g., "PlayerCharacter").
        public string ClassName = string.Empty;
        // The default blueprint path for instances of this class.
        public string DefaultBlueprintPath = string.Empty;
        // The NetGUID of the archetype (class default object) for this actor.
        public ulong ArchetypeNetGuid;
        // The NetGUID of the level this actor belongs to.
        public ulong LevelNetGuid;
        // The list of root-level replicated properties on this actor class.
        public List<PropertySchema> RootProperties = [];
        // The list of sub-object components on this actor class.
        public List<ComponentSchema> Components = [];

        /// <summary>
        /// Result of a FindByName lookup: component index, property index, and the PropertySchema reference.
        /// </summary>
        public sealed class PropLocation
        {
            // The component index (-1 for root-level properties).
            public int ComponentIndex = -1;
            // The property index within the component (or root properties).
            public int PropertyIndex = -1;
            // The matched PropertySchema, or null if not found.
            public PropertySchema? Prop;
        }

        /// <summary>
        /// Find a property by name across root-level properties and all components.
        /// </summary>
        /// <param name="name">The property name to look up.</param>
        /// <returns>A PropLocation with component index, property index, and the matched PropertySchema (or null if not found).</returns>
        public PropLocation FindByName(string name)
        {
            PropLocation location = new PropLocation();
            for (int propertyIndex = 0; propertyIndex < RootProperties.Count; propertyIndex++)
            {
                if (RootProperties[propertyIndex].Name != name) { continue; }
            
                location.ComponentIndex = -1;
                location.PropertyIndex = propertyIndex;
                location.Prop = RootProperties[propertyIndex];
            
                return location;
            }
            for (int componentIndex = 0; componentIndex < Components.Count; componentIndex++)
            {
                for (int p = 0; p < Components[componentIndex].Properties.Count; p++)
                {
                    if (Components[componentIndex].Properties[p].Name != name) { continue; }
                
                    location.ComponentIndex = componentIndex;
                    location.PropertyIndex = p;
                    location.Prop = Components[componentIndex].Properties[p];
                
                    return location;
                }
            }
            return location;
        }

        /// <summary>
        /// Find a property by handle across root-level properties and all components.
        /// </summary>
        /// <param name="handle">The property handle to look up.</param>
        /// <returns>The matched PropertySchema, or null if not found.</returns>
        public PropertySchema? FindByHandle(uint handle)
        {
            foreach (PropertySchema prop in RootProperties.Where(prop => prop.Handle == handle))
            {
                return prop;
            }

            return Components.SelectMany(comp => comp.Properties).FirstOrDefault(prop => prop.Handle == handle);
        }

        /// <summary>
        /// Validate the schema: check for handle=0 on properties, duplicate handles, and empty class name.
        /// Returns an error string (empty if valid).
        /// </summary>
        /// <returns>An error string describing validation failures, or empty if the schema is valid.</returns>
        public string Validate()
        {
            StringBuilder builder = new StringBuilder();
        
            HashSet<uint> rootHandles = [];
        
            foreach (PropertySchema property in RootProperties)
            {
                if (property.Handle == 0)
                {
                    builder.AppendLine($"root property '{property.Name}' has handle=0 (reserved for terminator)");
                }

                if (!rootHandles.Add(property.Handle))
                {
                    builder.AppendLine($"root property '{property.Name}' handle {property.Handle} collides");
                }
            }
        
            foreach (ComponentSchema component in Components)
            {
                HashSet<uint> compHandles = [];
            
                foreach (PropertySchema property in component.Properties)
                {
                    if (property.Handle == 0)
                    {
                        builder.AppendLine($"component '{component.ClassName}' property '{property.Name}' has handle=0");
                    }

                    if (!compHandles.Add(property.Handle))
                    {
                        builder.AppendLine($"component '{component.ClassName}' property '{property.Name}' handle {property.Handle} collides");
                    }
                }
            }

            if (string.IsNullOrEmpty(ClassName))
            {
                builder.AppendLine("class_name is empty");
            }
        
            return builder.ToString();
        }
    }
}
