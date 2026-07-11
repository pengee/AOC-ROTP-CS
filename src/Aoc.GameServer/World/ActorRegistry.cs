// Phase E — ActorRegistry (port of world/simulation/actor_registry.{h,cpp}).
// Thread-safe authoritative actor store. Emits events via the attached EventBus.

using System.Collections.Generic;
using System.Threading;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Protocol.Schema;

namespace Aoc.GameServer.World;

public sealed class ActorRegistry
{
    private readonly EventBus _bus;
    private readonly WorldClock _clock;
    private readonly object _mu = new();
    private readonly Dictionary<ulong, SimulationActor> _actors = new();

    public ActorRegistry(EventBus bus, WorldClock clock)
    {
        _bus = bus;
        _clock = clock;
    }

    /// <summary>Heuristic equality for SchemaValue to skip no-op mutations.</summary>
    private static bool ValuesEqual(SchemaValue a, SchemaValue b)
    {
        if (a.Type != b.Type) return false;
        switch (a.Type)
        {
            case PropType.Bool:
                return a.B == b.B;
            case PropType.UInt8:
            case PropType.UInt16:
            case PropType.UInt32:
            case PropType.UInt64:
            case PropType.FName:
                return a.U == b.U;
            case PropType.Int8:
            case PropType.Int16:
            case PropType.Int32:
            case PropType.Int64:
                return a.I == b.I;
            case PropType.Float:
            case PropType.Double:
                return a.F == b.F;
            case PropType.FString:
                return a.Str == b.Str;
            case PropType.NetGUID:
                return a.NetGuid == b.NetGuid;
            case PropType.FVector:
                return a.Vec.X == b.Vec.X && a.Vec.Y == b.Vec.Y && a.Vec.Z == b.Vec.Z;
            case PropType.FRotator:
                return a.Rot.Pitch == b.Rot.Pitch && a.Rot.Yaw == b.Rot.Yaw
                    && a.Rot.Roll == b.Rot.Roll;
            case PropType.FQuat:
            case PropType.ByteArray:
            case PropType.CustomDelta:
                return a.Bytes == b.Bytes;
        }
        return false;
    }

    public bool Spawn(SimulationActor actor)
    {
        ulong guid = actor.NetGuid;
        ActorSpawned evt;
        lock (_mu)
        {
            if (_actors.ContainsKey(guid)) return false;
            actor.SpawnedAtMs = _clock.NowMs();
            actor.LastModifiedMs = actor.SpawnedAtMs;
            evt = new ActorSpawned
            {
                NetGuid = guid,
                Type = actor.Type,
                OwnerClientKey = actor.OwnerClientKey,
                TimestampMs = actor.SpawnedAtMs,
            };
            _actors[guid] = actor;
        }
        _bus.Emit(evt);
        return true;
    }

    public void Destroy(ulong netGuid)
    {
        bool present;
        lock (_mu) { present = _actors.Remove(netGuid); }
        if (!present) return;
        _bus.Emit(new ActorDestroyed { NetGuid = netGuid, TimestampMs = _clock.NowMs() });
    }

    public SimulationActor? Get(ulong netGuid)
    {
        lock (_mu) { return _actors.TryGetValue(netGuid, out var a) ? a : null; }
    }

    public bool SetRootProperty(ulong netGuid, uint handle, SchemaValue newValue)
    {
        PropertyChanged evt;
        bool changed = false;
        lock (_mu)
        {
            if (!_actors.TryGetValue(netGuid, out var a)) return false;
            var old = a.GetRoot(handle);
            if (old != null && ValuesEqual(old, newValue)) return false; // no-op
            a.SetRoot(handle, newValue);
            a.LastModifiedMs = _clock.NowMs();
            evt = new PropertyChanged
            {
                NetGuid = netGuid,
                ComponentIndex = -1,
                Handle = handle,
                NewValue = newValue,
                TimestampMs = a.LastModifiedMs,
            };
            changed = true;
        }
        if (changed) _bus.Emit(evt);
        return changed;
    }

    public bool SetComponentProperty(ulong netGuid, int componentIndex, uint handle, SchemaValue newValue)
    {
        PropertyChanged evt;
        bool changed = false;
        lock (_mu)
        {
            if (!_actors.TryGetValue(netGuid, out var a)) return false;
            var old = a.GetComponent(componentIndex, handle);
            if (old != null && ValuesEqual(old, newValue)) return false;
            a.SetComponent(componentIndex, handle, newValue);
            a.LastModifiedMs = _clock.NowMs();
            evt = new PropertyChanged
            {
                NetGuid = netGuid,
                ComponentIndex = componentIndex,
                Handle = handle,
                NewValue = newValue,
                TimestampMs = a.LastModifiedMs,
            };
            changed = true;
        }
        if (changed) _bus.Emit(evt);
        return changed;
    }

    public bool SetLocation(ulong netGuid, FVector3 newLocation, FVector3 velocity)
    {
        ActorMoved evt;
        lock (_mu)
        {
            if (!_actors.TryGetValue(netGuid, out var a)) return false;
            evt = new ActorMoved
            {
                NetGuid = netGuid,
                OldLocation = a.Runtime.SpawnLocation,
                NewLocation = newLocation,
                Velocity = velocity,
                TimestampMs = _clock.NowMs(),
            };
            a.Runtime.SpawnLocation = newLocation;
            a.LastModifiedMs = evt.TimestampMs;
        }
        _bus.Emit(evt);
        return true;
    }

    public void ForEach(Action<SimulationActor> fn)
    {
        lock (_mu)
        {
            foreach (var a in _actors.Values) fn(a);
        }
    }

    public List<SimulationActor> Snapshot()
    {
        lock (_mu)
        {
            var snapshot = new List<SimulationActor>(_actors.Count);
            foreach (var a in _actors.Values) snapshot.Add(a.Clone());
            return snapshot;
        }
    }

    public int Size()
    {
        lock (_mu) { return _actors.Count; }
    }
}
