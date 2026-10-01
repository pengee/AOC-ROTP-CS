using Aoc.GameServer.World;
using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Protocol.Emit;
using System.Numerics;

namespace Aoc.GameServer.Replication
{
    public sealed class BroadcastManager
    {
        private readonly EventBus _bus;
        private readonly ActorRegistry _actors;
        private readonly VisibilityManager _visibility;
        private readonly IPacketEmitter _emitter;
        private readonly SchemaRegistry _schemaRegistry;

        private readonly object _mutex = new();
        private readonly Dictionary<ulong, ActorState> _actorStates = new();
        private readonly Dictionary<ulong, MoveState> _moveStates = new();
        private readonly HashSet<ulong> _pendingDestroys = new();
        private ulong _totalEmits;

        private sealed class MoveState
        {
            public bool Moved;
            public Vector3 LatestLocation;
            public Vector3 LatestVelocity;
        }

        public BroadcastManager(EventBus bus, ActorRegistry actors, VisibilityManager visibility, IPacketEmitter emitter, SchemaRegistry schemaRegistry)
        {
            _bus = bus;
            _actors = actors;
            _visibility = visibility;
            _emitter = emitter;
            _schemaRegistry = schemaRegistry;
        }

        public void InstallSubscriptions()
        {
            _bus.Subscribe(OnSpawn);
            _bus.Subscribe(OnDestroy);
            _bus.Subscribe(OnPropertyChanged);
            _bus.Subscribe(OnMoved);
        }

        public void AddClient(string clientKey) => _visibility.AddClient(clientKey);
        public void RemoveClient(string clientKey) => _visibility.RemoveClient(clientKey);

        public ulong TotalEmits { get { lock (_mutex) { return _totalEmits; } } }
        public int QueuedDeltaCount { get { lock (_mutex) { return _actorStates.Count; } } }
        public int QueuedDestroyCount { get { lock (_mutex) { return _pendingDestroys.Count; } } }

        #region EventHandlers
        private void OnSpawn(ActorSpawned actor)
        {
            lock (_mutex)
            {
                _visibility.AddActor(actor.NetGuid);
                ActorState state = new();
                state.Schema = _schemaRegistry.GetSchema(actor.Type) ?? new ActorSchema();
                state.Channel = GetChannelForType(actor.Type);
                _actorStates[actor.NetGuid] = state;
            }
        }

        private void OnDestroy(ActorDestroyed actor)
        {
            lock (_mutex)
            {
                _pendingDestroys.Add(actor.NetGuid);
                _actorStates.Remove(actor.NetGuid);
                _moveStates.Remove(actor.NetGuid);
            }
        }

        private void OnPropertyChanged(PropertyChanged property)
        {
            lock (_mutex)
            {
                if (!_actorStates.TryGetValue(property.NetGuid, out ActorState? state)) { return; }
                state.Apply(property.Handle, property.NewValue);
            }
        }

        private void OnMoved(ActorMoved actor)
        {
            lock (_mutex)
            {
                MoveState move = _moveStates.GetValueOrDefault(actor.NetGuid) ?? new();
                move.Moved = true;
                move.LatestLocation = actor.NewLocation;
                move.LatestVelocity = actor.Velocity;
                _moveStates[actor.NetGuid] = move;
            }
        }
        #endregion

        // ── Tick — flush queues to per-client packets ──

        public void Tick()
        {
            Dictionary<ulong, ActorState> stateSnapshot;
            Dictionary<ulong, MoveState> moveSnapshot;
            HashSet<ulong> destroySnapshot;
            lock (_mutex)
            {
                stateSnapshot = new Dictionary<ulong, ActorState>(_actorStates);
                _actorStates.Clear();
                moveSnapshot = new Dictionary<ulong, MoveState>(_moveStates);
                _moveStates.Clear();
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

                // Diagnostics (2026-09-30, session-2 NPC smoke): the drain is fully silent on
                // the success path, which made the missing-NPC failure undiagnosable. Log any
                // non-empty diff — the player actors do not ride this path (the sequencer owns
                // them), so in practice only the NPC seed and destroy diffs show up here.
                if (diff.NewlyVisible.Count > 0 || diff.NewlyHidden.Count > 0)
                {
                    Console.Error.WriteLine(
                        $"[Broadcast] drain {client}: newlyVisible=[{string.Join(",", diff.NewlyVisible)}] newlyHidden={diff.NewlyHidden.Count}");
                }

                foreach (ulong guid in diff.NewlyVisible)
                {
                    if (!actorLookup.TryGetValue(guid, out SimulationActor? actor))
                    {
                        Console.Error.WriteLine($"[Broadcast] !! newlyVisible guid={guid} has NO registry actor — skipped");
                        continue;
                    }
                    _emitter.EmitSpawn(client, actor);
                    Bump();
                }
            
                foreach (ulong guid in diff.NewlyHidden)
                {
                    _emitter.EmitDestroy(client, guid);
                    Bump();
                }
            }

            foreach ((ulong guid, ActorState state) in stateSnapshot)
            {
                if (!actorLookup.TryGetValue(guid, out SimulationActor? actor)) { continue; }
            
                bool isUnreliable = state.Channel == 0;
            
                if (isUnreliable)
                {
                    state.ClearDirty();
                }
                else
                {
                    foreach (string client in _visibility.ClientsSeeing(guid))
                    {
                        _emitter.EmitPropertyDelta(client, actor, state);
                        Bump();
                    }
                }

                if (_moveStates.TryGetValue(guid, out MoveState? move) && move.Moved)
                {
                    foreach (string client in _visibility.ClientsSeeing(guid))
                    {
                        _emitter.EmitMovement(client, guid, move.LatestLocation, move.LatestVelocity);
                        Bump();
                    }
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
    
        private static uint GetChannelForType(ActorType type) => type switch
        {
            ActorType.PlayerController => 3,
            ActorType.Pawn => 4,
            ActorType.PlayerState => 5,
            ActorType.NPC => 6,
            ActorType.Interactable => 7,
            ActorType.StaticWorld => 8,
            ActorType.GameState => 9,
            _ => 0
        };
        #endregion
    }
}
