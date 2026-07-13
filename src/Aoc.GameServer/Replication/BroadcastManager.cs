// Phase E — BroadcastManager (port of world/replication/broadcast_manager.{h,cpp}).
// Event-driven replication engine. Subscribes to EventBus, produces per-client
// packet streams through the IPacketEmitter abstraction.

using Aoc.GameServer.World;
using System.Numerics;

namespace Aoc.GameServer.Replication;

public sealed class BroadcastManager
{
    private readonly EventBus _bus;
    private readonly ActorRegistry _actors;
    private readonly VisibilityManager _visibility;
    private readonly IPacketEmitter _emitter;

    private readonly object _mutex = new();
    private readonly Dictionary<ulong, DirtyEntry> _dirtyActors = new();
    private readonly HashSet<ulong> _pendingDestroys = [];
    private ulong _totalEmits;

    private sealed class DirtyEntry
    {
        // packed (component+1, handle)
        public readonly HashSet<ulong> DirtyKeys = [];
        public bool Moved;
        public Vector3 LatestLocation;
        public Vector3 LatestVelocity;
    }

    public BroadcastManager(EventBus bus, ActorRegistry actors, VisibilityManager visibility, IPacketEmitter emitter)
    {
        _bus = bus;
        _actors = actors;
        _visibility = visibility;
        _emitter = emitter;
    }

    public void InstallSubscriptions()
    {
        _bus.Subscribe(OnSpawn);
        _bus.Subscribe(OnDestroy);
        _bus.Subscribe(actorEvent: OnPropertyChanged);
        _bus.Subscribe(OnMoved);
    }

    public void AddClient(string clientKey) => _visibility.AddClient(clientKey);
    public void RemoveClient(string clientKey) => _visibility.RemoveClient(clientKey);

    public ulong TotalEmits { get { lock (_mutex) { return _totalEmits; } } }
    public int QueuedDeltaCount { get { lock (_mutex) { return _dirtyActors.Count; } } }
    public int QueuedDestroyCount { get { lock (_mutex) { return _pendingDestroys.Count; } } }

    #region EventHandlers
    private void OnSpawn(ActorSpawned actor) => _visibility.AddActor(actor.NetGuid);

    private void OnDestroy(ActorDestroyed actor)
    {
        lock (_mutex)
        {
            _pendingDestroys.Add(actor.NetGuid);
            _dirtyActors.Remove(actor.NetGuid);
        }
    }

    private void OnPropertyChanged(PropertyChanged property)
    {
        lock (_mutex)
        {
            ulong key = PackKey(property.ComponentIndex, property.Handle);
            DirtyEntry entry = GetOrAdd(property.NetGuid);
            entry.DirtyKeys.Add(key);
        }
    }

    private void OnMoved(ActorMoved actor)
    {
        lock (_mutex)
        {
            DirtyEntry entry = GetOrAdd(actor.NetGuid);
            entry.Moved = true;
            entry.LatestLocation = actor.NewLocation;
            entry.LatestVelocity = actor.Velocity;
        }
    }
    #endregion

    // ── Tick — flush queues to per-client packets ──

    public void Tick()
    {
        Dictionary<ulong, DirtyEntry> dirtySnapshot;
        HashSet<ulong> destroySnapshot;
        lock (_mutex)
        {
            dirtySnapshot = new Dictionary<ulong, DirtyEntry>(_dirtyActors);
            _dirtyActors.Clear();
            destroySnapshot = [.._pendingDestroys];
            _pendingDestroys.Clear();
        }

        List<SimulationActor> actorSnapshot = _actors.Snapshot();
        Dictionary<ulong, SimulationActor> actorLookup = new Dictionary<ulong, SimulationActor>();
        
        foreach (SimulationActor actor in actorSnapshot)
        {
            actorLookup[actor.NetGuid] = actor;
        }

        // Recover the client set by walking actors' clients-seeing sets.
        HashSet<string> seenClients = [];
        
        foreach (string seenClient in actorLookup.Keys.SelectMany(guid => _visibility.ClientsSeeing(guid)))
        {
            seenClients.Add(seenClient);
        }

        foreach (string client in seenClients)
        {
            VisibilityManager.VisibilityDiff diff = _visibility.DrainDiffForClient(client);
            
            foreach (ulong guid in diff.NewlyVisible)
            {
                if (!actorLookup.TryGetValue(guid, out SimulationActor? actor)) continue;
                _emitter.EmitSpawn(client, actor);
                Bump();
            }
            
            foreach (ulong guid in diff.NewlyHidden)
            {
                _emitter.EmitDestroy(client, guid);
                Bump();
            }
        }

        foreach ((ulong guid, DirtyEntry entry) in dirtySnapshot)
        {
            if (!actorLookup.TryGetValue(guid, out SimulationActor? actor)) { continue; }
            
            List<ChangedProperty> changes = [];
            
            changes.AddRange(entry.DirtyKeys.Select(UnpackKey));

            foreach (string client in _visibility.ClientsSeeing(guid))
            {
                if (changes.Count > 0)
                {
                    _emitter.EmitPropertyDelta(client, actor, changes);
                    Bump();
                }

                if (!entry.Moved) { continue; }
                
                _emitter.EmitMovement(client, guid, entry.LatestLocation, entry.LatestVelocity);
                Bump();
            }
        }

        foreach (ulong guid in destroySnapshot)
        {
            foreach (string client in _visibility.ClientsSeeing(guid))
            {
                _emitter.EmitDestroy(client, guid);
                Bump();
            }
            _visibility.RemoveActor(guid);
        }
    }

    #region Helpers
    private void Bump() { lock (_mutex) { _totalEmits++; } }
    
    private DirtyEntry GetOrAdd(ulong netGuid)
    {
        if (!_dirtyActors.TryGetValue(netGuid, out DirtyEntry? e))
        {
            e = new DirtyEntry();
            _dirtyActors[netGuid] = e;
        }
        return e;
    }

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
    #endregion
}
