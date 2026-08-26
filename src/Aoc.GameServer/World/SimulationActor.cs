using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Protocol.Emit;

namespace Aoc.GameServer.World
{
    /// <summary>
    /// An authoritative world actor (Simulation Layer). Wraps ActorRuntime with identity, ownership,
    /// lifecycle timestamps, and simulation-only bookkeeping. Forwarders SetRoot/SetComponent/GetRoot/GetComponent
    /// delegate to the inner ActorRuntime.
    /// </summary>
    public sealed class SimulationActor
    {
        #region Identity
        // The unique NetGUID assigned to this actor by the NetGuidAllocator.
        public ulong NetGuid;
    
        // The actor type (PlayerCharacter, PlayerPawn, PlayerState, StaticWorld, etc.).
        public ActorType Type = ActorType.StaticWorld;

        // Ownership — which client "owns" this actor (empty = server-owned)
        // The client key that owns this actor. Empty string means server-owned.
        public string OwnerClientKey = "";
    
        // The UE5 channel number this actor is replicated on (PC=3, Pawn=4, PlayerState=5, etc.).
        public uint Channel;

        // The serializable state (property values, spawn transform, NetGUIDs)
        // The runtime state containing all serializable property values and transforms.
        public ActorRuntime Runtime = new();

        // Lifecycle timestamps (from WorldClock)
        // The wall-clock timestamp (ms) when this actor was spawned.
        public ulong SpawnedAtMs;
    
        // The wall-clock timestamp (ms) of the last property modification.
        public ulong LastModifiedMs;

        // Simulation-only bookkeeping (NOT replicated)
        // The NetGUID of the last actor that dealt damage to this actor.
        public ulong LastDamageSourceNetGuid;
    
        // A tick counter incremented each replication tick for simulation ordering.
        public uint TickCounter;
        #endregion
    
        #region Helpers
        // Set a root-level property value by handle, forwarding to ActorRuntime.
        public void SetRoot(uint handle, SchemaValue schema) => Runtime.SetRoot(handle, schema);
    
        // Set a component-level property value by component index and handle, forwarding to ActorRuntime.
        public void SetComponent(int componentIndex, uint handle, SchemaValue v) => Runtime.SetComponent(componentIndex, handle, v);
    
        // Get a root-level property value by handle, forwarding to ActorRuntime.
        public SchemaValue? GetRoot(uint handle) => Runtime.RootValues.TryGetValue(handle, out SchemaValue? v) ? v : null;
    
        // Get a component-level property value by component index and handle, forwarding to ActorRuntime.
        public SchemaValue? GetComponent(int componentIndex, uint handle) => Runtime.ComponentValues.TryGetValue((ulong)componentIndex << 32 | handle, out SchemaValue? v) ? v : null;
        #endregion

        /// <summary>
        /// Create a shallow clone of this actor with deep copies of the Runtime dictionaries.
        /// Used by ActorRegistry.Snapshot() to produce thread-safe copies.
        /// </summary>
        /// <returns>A new SimulationActor instance with cloned runtime state.</returns>
        public SimulationActor Clone()
        {
            SimulationActor clone = (SimulationActor)MemberwiseClone();
            clone.Runtime = new ActorRuntime
            {
                ActorNetGuid = Runtime.ActorNetGuid,
                ActorServerId = Runtime.ActorServerId,
                ActorRandomizer = Runtime.ActorRandomizer,
                ArchetypeNetGuid = Runtime.ArchetypeNetGuid,
                ArchetypeServerId = Runtime.ArchetypeServerId,
                ArchetypeRandomizer = Runtime.ArchetypeRandomizer,
                LevelNetGuid = Runtime.LevelNetGuid,
                LevelServerId = Runtime.LevelServerId,
                LevelRandomizer = Runtime.LevelRandomizer,
                SpawnLocation = Runtime.SpawnLocation,
                SpawnRotation = Runtime.SpawnRotation,
                SerializeLocation = Runtime.SerializeLocation,
                SerializeRotation = Runtime.SerializeRotation,
                SerializeScale = Runtime.SerializeScale,
                SerializeVelocity = Runtime.SerializeVelocity,
                QuantizeLocation = Runtime.QuantizeLocation,
                LocationScaledX = Runtime.LocationScaledX,
                LocationScaledY = Runtime.LocationScaledY,
                LocationScaledZ = Runtime.LocationScaledZ,
                LocationMaxBits = Runtime.LocationMaxBits,
                RootValues = new Dictionary<uint, SchemaValue>(Runtime.RootValues),
                ComponentValues = new Dictionary<ulong, SchemaValue>(Runtime.ComponentValues),
            };
            return clone;
        }
    }
}
