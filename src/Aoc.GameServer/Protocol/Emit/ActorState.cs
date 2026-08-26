using Aoc.GameServer.Protocol.Schema;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit
{
    /// <summary>
    /// Stateful property tracker for one actor. Maintains current values and a dirty
    /// handle set (UE5-style: set on write, cleared on serialize).
    /// </summary>
    public sealed class ActorState
    {
        // The replication schema for this actor's class.
        public ActorSchema Schema = new();
    
        // The UE5 channel number this actor is replicated on.
        public uint Channel;

        // Current property values keyed by handle.
        public Dictionary<uint, SchemaValue> Current = new();

        // Handles whose values have changed since the last delta serialization.
        // Cleared by SerializeDirty.
        public readonly HashSet<uint> DirtyRootHandles = new();

        /// <summary>
        /// Set a single property value and mark it dirty.
        /// </summary>
        /// <param name="handle">The property handle.</param>
        /// <param name="value">The new value.</param>
        public void Apply(uint handle, SchemaValue value)
        {
            Current[handle] = value;
            DirtyRootHandles.Add(handle);
        }

        /// <summary>
        /// Set multiple property values and mark them all dirty.
        /// </summary>
        /// <param name="newValues">The new property values keyed by handle.</param>
        public void Apply(Dictionary<uint, SchemaValue> newValues)
        {
            foreach ((uint handle, SchemaValue value) in newValues)
            {
                Current[handle] = value;
                DirtyRootHandles.Add(handle);
            }
        }

        /// <summary>
        /// Serialize only the dirty properties. Returns a dictionary mapping each dirty
        /// handle to its pre-serialized payload bytes. The DirtyRootHandles set is cleared
        /// after serialization.
        /// </summary>
        /// <returns>A dictionary of dirty handle → payload bytes, or empty if no dirty handles.</returns>
        public Dictionary<uint, byte[]> SerializeDirty()
        {
            if (DirtyRootHandles.Count == 0)
            {
                return [];
            }

            Dictionary<uint, byte[]> payloads = new();
            List<uint> sortedHandles = [..DirtyRootHandles];
            sortedHandles.Sort();

            foreach (uint handle in sortedHandles)
            {
                if (!Current.TryGetValue(handle, out SchemaValue? value)) { continue; }

                PropertySchema? prop = Schema.FindByHandle(handle);
                if (prop == null) { continue; }

                Ue5BitWriter writer = new Ue5BitWriter(256);
                ActorBuilder.EmitProperty(prop, value, writer);

                if (writer.BitPosition > 0)
                {
                    payloads[handle] = writer.ToArray();
                }
            }

            DirtyRootHandles.Clear();
            return payloads;
        }

        /// <summary>
        /// Check if a specific handle is currently marked dirty.
        /// </summary>
        public bool IsDirty(uint handle) => DirtyRootHandles.Contains(handle);

        /// <summary>
        /// Clear the dirty set without serializing (used when discarding a batch).
        /// </summary>
        public void ClearDirty() => DirtyRootHandles.Clear();
    }
}
