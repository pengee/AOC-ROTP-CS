// Phase E — EventBus + typed world events (port of world/events/world_events.h).
// Typed event bus connecting the Simulation Layer to the Replication Layer.

using System;
using System.Collections.Generic;
using System.Threading;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Protocol.Schema;

namespace Aoc.GameServer.World;

/// <summary>A property-change entry — a handle + which component it is on.</summary>
public sealed class ChangedProperty
{
    public int ComponentIndex = -1;  // -1 for root
    public uint Handle;
}

/// <summary>A new actor entered the world.</summary>
public sealed class ActorSpawned
{
    public ulong NetGuid;
    public ActorType Type;
    public string OwnerClientKey = "";  // empty = server-owned
    public ulong TimestampMs;
}

/// <summary>An actor was removed.</summary>
public sealed class ActorDestroyed
{
    public ulong NetGuid;
    public ulong TimestampMs;
}

/// <summary>A property value changed on an existing actor.</summary>
public sealed class PropertyChanged
{
    public ulong NetGuid;
    public int ComponentIndex = -1;  // -1 if root
    public uint Handle;
    public SchemaValue NewValue = new();
    public ulong TimestampMs;
}

/// <summary>Position/rotation/velocity updated (high-frequency).</summary>
public sealed class ActorMoved
{
    public ulong NetGuid;
    public FVector3 OldLocation;
    public FVector3 NewLocation;
    public FVector3 Velocity;
    public ulong TimestampMs;
}

/// <summary>Typed event bus. Synchronous dispatch; callback runs on the emitting thread.</summary>
public sealed class EventBus
{
    private readonly object _mu = new();
    private ulong _nextId = 1;

    private readonly List<(ulong Id, Action<ActorSpawned>)> _onSpawn = new();
    private readonly List<(ulong Id, Action<ActorDestroyed>)> _onDestroy = new();
    private readonly List<(ulong Id, Action<PropertyChanged>)> _onPropChanged = new();
    private readonly List<(ulong Id, Action<ActorMoved>)> _onMoved = new();

    public ulong Subscribe(Action<ActorSpawned> cb)
    {
        lock (_mu) { var id = _nextId++; _onSpawn.Add((id, cb)); return id; }
    }
    public ulong Subscribe(Action<ActorDestroyed> cb)
    {
        lock (_mu) { var id = _nextId++; _onDestroy.Add((id, cb)); return id; }
    }
    public ulong Subscribe(Action<PropertyChanged> cb)
    {
        lock (_mu) { var id = _nextId++; _onPropChanged.Add((id, cb)); return id; }
    }
    public ulong Subscribe(Action<ActorMoved> cb)
    {
        lock (_mu) { var id = _nextId++; _onMoved.Add((id, cb)); return id; }
    }

    public void Emit(ActorSpawned e)
    {
        List<Action<ActorSpawned>> handlers;
        lock (_mu) { handlers = new List<Action<ActorSpawned>>(_onSpawn.ConvertAll(x => x.Item2)); }
        foreach (var h in handlers) h(e);
    }
    public void Emit(ActorDestroyed e)
    {
        List<Action<ActorDestroyed>> handlers;
        lock (_mu) { handlers = new List<Action<ActorDestroyed>>(_onDestroy.ConvertAll(x => x.Item2)); }
        foreach (var h in handlers) h(e);
    }
    public void Emit(PropertyChanged e)
    {
        List<Action<PropertyChanged>> handlers;
        lock (_mu) { handlers = new List<Action<PropertyChanged>>(_onPropChanged.ConvertAll(x => x.Item2)); }
        foreach (var h in handlers) h(e);
    }
    public void Emit(ActorMoved e)
    {
        List<Action<ActorMoved>> handlers;
        lock (_mu) { handlers = new List<Action<ActorMoved>>(_onMoved.ConvertAll(x => x.Item2)); }
        foreach (var h in handlers) h(e);
    }

    public int ListenerCount()
    {
        lock (_mu) { return _onSpawn.Count + _onDestroy.Count + _onPropChanged.Count + _onMoved.Count; }
    }
}
