// Phase E — PacketEmitter (port of world/replication/packet_emitter.h).
// Abstract interface + RecordingEmitter (test mock) that counts per-client emits.

using System.Collections.Generic;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.World;

namespace Aoc.GameServer.Replication;

public interface IPacketEmitter
{
    void EmitSpawn(string clientKey, SimulationActor actor);
    void EmitPropertyDelta(string clientKey, SimulationActor actor, List<ChangedProperty> changes);
    void EmitDestroy(string clientKey, ulong netGuid);
    void EmitMovement(string clientKey, ulong netGuid, FVector3 newLocation, FVector3 velocity);
}

/// <summary>Test emitter that records call counts per client.</summary>
public sealed class RecordingEmitter : IPacketEmitter
{
    public class ClientCounts
    {
        public int Spawn;
        public int PropertyDelta;
        public int Destroy;
        public int Movement;
    }

    private readonly object _mu = new();
    private readonly Dictionary<string, ClientCounts> _counts = new();

    public ClientCounts CountsFor(string clientKey)
    {
        lock (_mu)
        {
            if (!_counts.TryGetValue(clientKey, out var c))
            {
                c = new ClientCounts();
                _counts[clientKey] = c;
            }
            return c;
        }
    }

    public int TotalSpawns
    {
        get { lock (_mu) { int t = 0; foreach (var c in _counts.Values) t += c.Spawn; return t; } }
    }

    public void EmitSpawn(string clientKey, SimulationActor actor)
    {
        lock (_mu) { CountsFor(clientKey).Spawn++; }
    }
    public void EmitPropertyDelta(string clientKey, SimulationActor actor, List<ChangedProperty> changes)
    {
        lock (_mu) { CountsFor(clientKey).PropertyDelta++; }
    }
    public void EmitDestroy(string clientKey, ulong netGuid)
    {
        lock (_mu) { CountsFor(clientKey).Destroy++; }
    }
    public void EmitMovement(string clientKey, ulong netGuid, FVector3 newLocation, FVector3 velocity)
    {
        lock (_mu) { CountsFor(clientKey).Movement++; }
    }
}
