// Phase E — SimulationActor (port of world/simulation/simulation_actor.h).
// An authoritative world actor wrapping an ActorRuntime with sim-only metadata.

using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Protocol.Schema;

namespace Aoc.GameServer.World;

/// <summary>An authoritative world actor (Simulation Layer).</summary>
public sealed class SimulationActor
{
    // Identity
    public ulong NetGuid;
    public ActorType Type = ActorType.StaticWorld;

    // Ownership — which client "owns" this actor (empty = server-owned)
    public string OwnerClientKey = "";

    // The serializable state (property values, spawn transform, NetGUIDs)
    public ActorRuntime Runtime = new();

    // Lifecycle timestamps (from WorldClock)
    public ulong SpawnedAtMs;
    public ulong LastModifiedMs;

    // Simulation-only bookkeeping (NOT replicated)
    public ulong LastDamageSourceNetGuid;
    public uint TickCounter;

    // ── Helpers (forwarders to runtime) ──
    public void SetRoot(uint handle, SchemaValue v) => Runtime.SetRoot(handle, v);
    public void SetComponent(int componentIndex, uint handle, SchemaValue v)
        => Runtime.SetComponent(componentIndex, handle, v);
    public SchemaValue? GetRoot(uint handle)
        => Runtime.RootValues.TryGetValue(handle, out var v) ? v : null;
    public SchemaValue? GetComponent(int componentIndex, uint handle)
        => Runtime.ComponentValues.TryGetValue((ulong)componentIndex << 32 | handle, out var v) ? v : null;

    /// <summary>Snapshot constructor for registry copies.</summary>
    public SimulationActor Clone()
    {
        var clone = (SimulationActor)MemberwiseClone();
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
