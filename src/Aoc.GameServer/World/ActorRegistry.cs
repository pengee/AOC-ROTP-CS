using System.Numerics;
using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Protocol.Emit;

namespace Aoc.GameServer.World
{
    /// <summary>
    /// Thread-safe authoritative actor registry. Tracks all spawned actors by NetGUID,
    /// supports spawn/destroy/property updates/location changes, and emits events via EventBus.
    /// </summary>
    public sealed class ActorRegistry
    {
        // The event bus used to emit spawn/destroy/property change/movement events.
        private readonly EventBus _bus;
    
        // The world clock for timestamps on actor events.
    
        private readonly WorldClock _clock;
    
        // Mutex for thread-safe access to the actor dictionary.
        private readonly object _mutex = new();
    
        // The authoritative dictionary of all actors keyed by NetGUID.
        private readonly Dictionary<ulong, SimulationActor> _actors = new();

        /// <summary>
        /// Create an ActorRegistry with the given event bus and world clock.
        /// </summary>
        /// <param name="bus">The event bus for emitting actor lifecycle events.</param>
        /// <param name="clock">The world clock for timestamps.</param>
        public ActorRegistry(EventBus bus, WorldClock clock)
        {
            _bus = bus;
            _clock = clock;
        }

        /// <summary>Heuristic equality for SchemaValue to skip no-op mutations.</summary>
        private static bool ValuesEqual(SchemaValue schemaValueA, SchemaValue schemaValueB)
        {
            if (schemaValueA.Type != schemaValueB.Type) { return false; }
        
            switch (schemaValueA.Type)
            {
                case PropType.Bool:
                    return schemaValueA.Bool == schemaValueB.Bool;
                case PropType.UInt8:
                case PropType.UInt16:
                case PropType.UInt32:
                case PropType.UInt64:
                case PropType.FName:
                    return schemaValueA.ULong == schemaValueB.ULong;
                case PropType.Int8:
                case PropType.Int16:
                case PropType.Int32:
                case PropType.Int64:
                    return schemaValueA.Int == schemaValueB.Int;
                case PropType.Float:
                case PropType.Double:
                    return schemaValueA.Float == schemaValueB.Float;
                case PropType.FString:
                    return schemaValueA.StringValue == schemaValueB.StringValue;
                case PropType.NetGUID:
                    return schemaValueA.NetGuid == schemaValueB.NetGuid;
                case PropType.FVector:
                    return schemaValueA.Vector.X == schemaValueB.Vector.X && schemaValueA.Vector.Y == schemaValueB.Vector.Y && schemaValueA.Vector.Z == schemaValueB.Vector.Z;
                case PropType.FRotator:
                    return schemaValueA.Rotation.Pitch == schemaValueB.Rotation.Pitch && schemaValueA.Rotation.Yaw == schemaValueB.Rotation.Yaw
                        && schemaValueA.Rotation.Roll == schemaValueB.Rotation.Roll;
                case PropType.FQuat:
                case PropType.ByteArray:
                case PropType.CustomDelta:
                    return schemaValueA.Bytes == schemaValueB.Bytes;
                case PropType.Enum:
                    return schemaValueA.EnumValue == schemaValueB.EnumValue;
                case PropType.FGuid:
                    return schemaValueA.GuidValue.AsSpan().SequenceEqual(schemaValueB.GuidValue);
                case PropType.ObjectRef:
                    return schemaValueA.ObjectRefId == schemaValueB.ObjectRefId;
            }
            return false;
        }

        /// <summary>
        /// Spawn a new actor in the registry. Returns false if an actor with the same NetGUID already exists.
        /// Emits an ActorSpawned event via the event bus.
        /// </summary>
        /// <param name="actor">The SimulationActor to spawn.</param>
        /// <returns>True if the actor was newly spawned; false if a duplicate NetGUID.</returns>
        public bool Spawn(SimulationActor actor)
        {
            ulong guid = actor.NetGuid;
            ActorSpawned evt;
            lock (_mutex)
            {
                if (_actors.ContainsKey(guid)) { return false; }
            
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

        /// <summary>
        /// Destroy an actor by NetGUID. Emits an ActorDestroyed event via the event bus.
        /// </summary>
        /// <param name="netGuid">The NetGUID of the actor to destroy.</param>
        public void Destroy(ulong netGuid)
        {
            bool present;
            lock (_mutex) { present = _actors.Remove(netGuid); }
            if (!present) { return; }
        
            _bus.Emit(new ActorDestroyed
            {
                NetGuid = netGuid,
                TimestampMs = _clock.NowMs()
            });
        }

        /// <summary>
        /// Look up an actor by NetGUID. Returns null if not found.
        /// </summary>
        /// <param name="netGuid">The NetGUID to look up.</param>
        /// <returns>The SimulationActor, or null if not found.</returns>
        public SimulationActor? Get(ulong netGuid)
        {
            lock (_mutex)
            {
                return _actors.TryGetValue(netGuid, out SimulationActor? a) ? a : null;
            }
        }

        /// <summary>
        /// Set a root-level property on an actor. Skips no-op updates (same value).
        /// Emits a PropertyChanged event if the value changed.
        /// </summary>
        /// <param name="netGuid">The NetGUID of the actor.</param>
        /// <param name="handle">The property handle.</param>
        /// <param name="newValue">The new SchemaValue to set.</param>
        /// <returns>True if the property was changed; false if the actor doesn't exist or the value is unchanged.</returns>
        public bool SetRootProperty(ulong netGuid, uint handle, SchemaValue newValue)
        {
            PropertyChanged changedProperty;
            bool changed = false;
            lock (_mutex)
            {
                if (!_actors.TryGetValue(netGuid, out SimulationActor? a)) { return false; }
                SchemaValue? old = a.GetRoot(handle);
            
                if (old != null && ValuesEqual(old, newValue)) { return false; }
            
                a.SetRoot(handle, newValue);
                a.LastModifiedMs = _clock.NowMs();
            
                changedProperty = new PropertyChanged
                {
                    NetGuid = netGuid,
                    ComponentIndex = -1,
                    Handle = handle,
                    NewValue = newValue,
                    TimestampMs = a.LastModifiedMs,
                };
            
                changed = true;
            }

            if (changed)
            {
                _bus.Emit(changedProperty);
            }
            return changed;
        }

        /// <summary>
        /// Set a component-level property on an actor. Skips no-op updates (same value).
        /// Emits a PropertyChanged event if the value changed.
        /// </summary>
        /// <param name="netGuid">The NetGUID of the actor.</param>
        /// <param name="componentIndex">The component index.</param>
        /// <param name="handle">The property handle.</param>
        /// <param name="newValue">The new SchemaValue to set.</param>
        /// <returns>True if the property was changed; false if the actor doesn't exist or the value is unchanged.</returns>
        public bool SetComponentProperty(ulong netGuid, int componentIndex, uint handle, SchemaValue newValue)
        {
            PropertyChanged changedProperty;
            bool changed = false;
            lock (_mutex)
            {
                if (!_actors.TryGetValue(netGuid, out SimulationActor? a)) { return false; }
            
                SchemaValue? old = a.GetComponent(componentIndex, handle);
            
                if (old != null && ValuesEqual(old, newValue)) { return false; }
            
                a.SetComponent(componentIndex, handle, newValue);
                a.LastModifiedMs = _clock.NowMs();
            
                changedProperty = new PropertyChanged
                {
                    NetGuid = netGuid,
                    ComponentIndex = componentIndex,
                    Handle = handle,
                    NewValue = newValue,
                    TimestampMs = a.LastModifiedMs,
                };
            
                changed = true;
            }

            if (changed)
            {
                _bus.Emit(changedProperty);
            }
            return changed;
        }

        /// <summary>
        /// Update an actor's location and velocity. Emits an ActorMoved event via the event bus.
        /// </summary>
        /// <param name="netGuid">The NetGUID of the actor.</param>
        /// <param name="newLocation">The new spawn location.</param>
        /// <param name="velocity">The current velocity.</param>
        /// <returns>True if the actor was found and updated; false if not found.</returns>
        public bool SetLocation(ulong netGuid, Vector3 newLocation, Vector3 velocity)
        {
            ActorMoved movedActor;
            lock (_mutex)
            {
                if (!_actors.TryGetValue(netGuid, out SimulationActor? a)) { return false; }
            
                movedActor = new ActorMoved
                {
                    NetGuid = netGuid,
                    OldLocation = a.Runtime.SpawnLocation,
                    NewLocation = newLocation,
                    Velocity = velocity,
                    TimestampMs = _clock.NowMs(),
                };
            
                a.Runtime.SpawnLocation = newLocation;
                a.LastModifiedMs = movedActor.TimestampMs;
            }
            _bus.Emit(movedActor);
            return true;
        }

        /// <summary>
        /// Iterate over all actors in the registry (under lock).
        /// </summary>
        /// <param name="fn">The action to invoke for each actor.</param>
        public void ForEach(Action<SimulationActor> fn)
        {
            lock (_mutex)
            {
                foreach (SimulationActor a in _actors.Values)
                {
                    fn(a);
                }
            }
        }

        /// <summary>
        /// Take a snapshot of all actors (cloned copies, under lock).
        /// </summary>
        /// <returns>A list of cloned SimulationActor instances.</returns>
        public List<SimulationActor> Snapshot()
        {
            lock (_mutex)
            {
                List<SimulationActor> snapshot = new List<SimulationActor>(_actors.Count);
            
                foreach (SimulationActor a in _actors.Values)
                {
                    snapshot.Add(a.Clone());
                }
            
                return snapshot;
            }
        }

        /// <summary>
        /// Returns the number of actors currently registered
        /// </summary>
        /// <returns></returns>
        public int Size()
        {
            lock (_mutex)
            {
                return _actors.Count;
            }
        }
    }
}
