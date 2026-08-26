// Phase E — EventBus + typed world events (port of world/events/world_events.h).
// Typed event bus connecting the Simulation Layer to the Replication Layer.

using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Protocol.Emit;
using System.Numerics;

namespace Aoc.GameServer.World
{
    /// <summary>
    /// A property-change entry.
    /// Handle + which component it is on.
    /// </summary>
    public sealed class ChangedProperty
    {
        // -1 for root
        public int ComponentIndex = -1;
        public uint Handle;
    }

    /// <summary>
    /// A new actor entered the world.
    /// </summary>
    public sealed class ActorSpawned
    {
        public ulong NetGuid;
        public ActorType Type;
        // empty = server-owned
        public string OwnerClientKey = string.Empty;
        public ulong TimestampMs;
    }

    /// <summary>
    /// An actor was removed.
    /// </summary>
    public sealed class ActorDestroyed
    {
        public ulong NetGuid;
        public ulong TimestampMs;
    }

    /// <summary>
    /// A property value changed on an existing actor.
    /// </summary>
    public sealed class PropertyChanged
    {
        public ulong NetGuid;
        // -1 if root
        public int ComponentIndex = -1;
        public uint Handle;
        public SchemaValue NewValue = new();
        public ulong TimestampMs;
    }

    /// <summary>
    /// Position/rotation/velocity updated (high-frequency).
    /// </summary>
    public sealed class ActorMoved
    {
        public ulong NetGuid;
        public Vector3 OldLocation;
        public Vector3 NewLocation;
        public Vector3 Velocity;
        public ulong TimestampMs;
    }

    /// <summary>
    /// Typed event bus. Synchronous dispatch.
    /// Callback runs on the emitting thread.
    /// </summary>
    public sealed class EventBus
    {
        private ulong _nextId = 1;

        private readonly object _mutex = new();
    
        private readonly List<(ulong Id, Action<ActorSpawned>)> _onSpawn = [];
        private readonly List<(ulong Id, Action<ActorDestroyed>)> _onDestroy = [];
        private readonly List<(ulong Id, Action<PropertyChanged>)> _onPropChanged = [];
        private readonly List<(ulong Id, Action<ActorMoved>)> _onMoved = [];

        // Subscribes a handler for actor spawn events
        public ulong Subscribe(Action<ActorSpawned> actorEvent)
        {
            lock (_mutex)
            {
                ulong id = _nextId++;
                _onSpawn.Add((id, actorEvent));
                return id;
            }
        }
    
        // Subscribes a handler for actor destroy events
        public ulong Subscribe(Action<ActorDestroyed> actorEvent)
        {
            lock (_mutex)
            {
                ulong id = _nextId++;
                _onDestroy.Add((id, actorEvent));
                return id;
            }
        }
    
        // Subscribes a handler for property change events
        public ulong Subscribe(Action<PropertyChanged> actorEvent)
        {
            lock (_mutex)
            {
                ulong id = _nextId++;
                _onPropChanged.Add((id, actorEvent));
                return id;
            }
        }
    
        // Subscribes a handler for actor movement events
        public ulong Subscribe(Action<ActorMoved> actorEvent)
        {
            lock (_mutex)
            {
                ulong id = _nextId++;
                _onMoved.Add((id, actorEvent));
                return id;
            }
        }

        // Dispatches an actor spawn event to all registered handlers synchronously on the calling thread
        public void Emit(ActorSpawned actorEvent)
        {
            List<Action<ActorSpawned>> handlers;
        
            lock (_mutex) { handlers = [.._onSpawn.ConvertAll(x => x.Item2)]; }

            foreach (Action<ActorSpawned> handler in handlers)
            {
                handler(actorEvent);
            }
        }
    
        // Dispatches an actor destroy event to all registered handlers synchronously on the calling thread
        public void Emit(ActorDestroyed actorEvent)
        {
            List<Action<ActorDestroyed>> handlers;
        
            lock (_mutex) { handlers = [.._onDestroy.ConvertAll(x => x.Item2)]; }

            foreach (Action<ActorDestroyed> handler in handlers)
            {
                handler(actorEvent);
            }
        }
    
        // Dispatches a property change event to all registered handlers synchronously on the calling thread
        public void Emit(PropertyChanged actorEvent)
        {
            List<Action<PropertyChanged>> handlers;
        
            lock (_mutex) { handlers = [.._onPropChanged.ConvertAll(x => x.Item2)]; }

            foreach (Action<PropertyChanged> handler in handlers)
            {
                handler(actorEvent);
            }
        }
    
        // Dispatches an actor movement event to all registered handlers synchronously on the calling thread
        public void Emit(ActorMoved actorEvent)
        {
            List<Action<ActorMoved>> handlers;
        
            lock (_mutex) { handlers = [.._onMoved.ConvertAll(x => x.Item2)]; }

            foreach (Action<ActorMoved> handler in handlers)
            {
                handler(actorEvent);
            }
        }

        // >Returns the total number of listeners across all event types
        public int ListenerCount()
        {
            lock (_mutex)
            {
                return _onSpawn.Count + _onDestroy.Count + _onPropChanged.Count + _onMoved.Count;
            }
        }
    }
}
