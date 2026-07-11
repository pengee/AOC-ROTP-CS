// Phase E — BroadcastManager (port of world/replication/broadcast_manager.{h,cpp}).
// Event-driven replication engine. Subscribes to EventBus, produces per-client
// packet streams through the IPacketEmitter abstraction.

using System;
using System.Collections.Generic;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.World;

namespace Aoc.GameServer.Replication;

public sealed class BroadcastManager
{
    private readonly EventBus _bus;
    private readonly ActorRegistry _actors;
    private readonly VisibilityManager _visibility;
    private readonly IPacketEmitter _emitter;

    private readonly object _mu = new();
    private readonly Dictionary<ulong, DirtyEntry> _dirtyActors = new();
    private readonly HashSet<ulong> _pendingDestroys = new();
    private ulong _totalEmits;

    private sealed class DirtyEntry
    {
        public readonly HashSet<ulong> DirtyKeys = new();  // packed (component+1, handle)
        public bool Moved;
        public FVector3 LatestLocation;
        public FVector3 LatestVelocity;
    }

    public BroadcastManager(EventBus bus, ActorRegistry actors,
        VisibilityManager visibility, IPacketEmitter emitter)
    {
        _bus = bus;
        _actors = actors;
        _visibility = visibility;
        _emitter = emitter;
    }

    public void InstallSubscriptions()
    {
        _bus.Subscribe((ActorSpawned e) => OnSpawn(e));
        _bus.Subscribe((ActorDestroyed e) => OnDestroy(e));
        _bus.Subscribe((PropertyChanged e) => OnPropertyChanged(e));
        _bus.Subscribe((ActorMoved e) => OnMoved(e));
    }

    public void AddClient(string clientKey) => _visibility.AddClient(clientKey);
    public void RemoveClient(string clientKey) => _visibility.RemoveClient(clientKey);

    public ulong TotalEmits { get { lock (_mu) { return _totalEmits; } } }
    public int QueuedDeltaCount { get { lock (_mu) { return _dirtyActors.Count; } } }
    public int QueuedDestroyCount { get { lock (_mu) { return _pendingDestroys.Count; } } }

    // ── Event handlers (run on emitting thread; queue under mu_) ──

    private void OnSpawn(ActorSpawned e)
    {
        _visibility.AddActor(e.NetGuid);
    }

    private void OnDestroy(ActorDestroyed e)
    {
        lock (_mu)
        {
            _pendingDestroys.Add(e.NetGuid);
            _dirtyActors.Remove(e.NetGuid);
        }
    }

    private void OnPropertyChanged(PropertyChanged e)
    {
        lock (_mu)
        {
            ulong key = PackKey(e.ComponentIndex, e.Handle);
            var entry = GetOrAdd(e.NetGuid);
            entry.DirtyKeys.Add(key);
        }
    }

    private void OnMoved(ActorMoved e)
    {
        lock (_mu)
        {
            var entry = GetOrAdd(e.NetGuid);
            entry.Moved = true;
            entry.LatestLocation = e.NewLocation;
            entry.LatestVelocity = e.Velocity;
        }
    }

    // ── Tick — flush queues to per-client packets ──

    public void Tick()
    {
        Dictionary<ulong, DirtyEntry> dirtySnapshot;
        HashSet<ulong> destroySnapshot;
        lock (_mu)
        {
            dirtySnapshot = new Dictionary<ulong, DirtyEntry>(_dirtyActors);
            _dirtyActors.Clear();
            destroySnapshot = new HashSet<ulong>(_pendingDestroys);
            _pendingDestroys.Clear();
        }

        var actorSnapshot = _actors.Snapshot();
        var actorLookup = new Dictionary<ulong, SimulationActor>();
        foreach (var a in actorSnapshot) actorLookup[a.NetGuid] = a;

        // Recover the client set by walking actors' clients-seeing sets.
        var seenClients = new HashSet<string>();
        foreach (var guid in actorLookup.Keys)
            foreach (var c in _visibility.ClientsSeeing(guid)) seenClients.Add(c);

        foreach (var client in seenClients)
        {
            var diff = _visibility.DrainDiffForClient(client);
            foreach (var guid in diff.NewlyVisible)
            {
                if (!actorLookup.TryGetValue(guid, out var actor)) continue;
                _emitter.EmitSpawn(client, actor);
                Bump();
            }
            foreach (var guid in diff.NewlyHidden)
            {
                _emitter.EmitDestroy(client, guid);
                Bump();
            }
        }

        foreach (var (guid, entry) in dirtySnapshot)
        {
            if (!actorLookup.TryGetValue(guid, out var actor)) continue;
            var changes = new List<ChangedProperty>();
            foreach (var k in entry.DirtyKeys) changes.Add(UnpackKey(k));
            foreach (var client in _visibility.ClientsSeeing(guid))
            {
                if (changes.Count > 0)
                {
                    _emitter.EmitPropertyDelta(client, actor, changes);
                    Bump();
                }
                if (entry.Moved)
                {
                    _emitter.EmitMovement(client, guid, entry.LatestLocation, entry.LatestVelocity);
                    Bump();
                }
            }
        }

        foreach (var guid in destroySnapshot)
        {
            foreach (var client in _visibility.ClientsSeeing(guid))
            {
                _emitter.EmitDestroy(client, guid);
                Bump();
            }
            _visibility.RemoveActor(guid);
        }
    }

    // ── Helpers ──

    private DirtyEntry GetOrAdd(ulong netGuid)
    {
        if (!_dirtyActors.TryGetValue(netGuid, out var e))
        {
            e = new DirtyEntry();
            _dirtyActors[netGuid] = e;
        }
        return e;
    }

    private void Bump() { lock (_mu) { _totalEmits++; } }

    private static ulong PackKey(int componentIndex, uint handle)
    {
        int c = componentIndex + 1;
        return ((ulong)(uint)c << 32) | handle;
    }

    private static ChangedProperty UnpackKey(ulong k)
    {
        uint cPlus1 = (uint)(k >> 32);
        uint handle = (uint)k;
        return new ChangedProperty { ComponentIndex = (int)cPlus1 - 1, Handle = handle };
    }
}
