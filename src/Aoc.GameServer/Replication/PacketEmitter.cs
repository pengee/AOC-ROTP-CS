using Aoc.GameServer.World;
using Aoc.GameServer.Protocol.Emit;
using System.Numerics;

namespace Aoc.GameServer.Replication
{
    /// <summary>
    /// Interface for emitting replication packets to individual clients.
    /// Covered by spawn, property delta, destroy, and movement categories.
    /// </summary>
    public interface IPacketEmitter
    {
        // Emit a spawn packet for a new actor to the specified client.
        void EmitSpawn(string clientKey, SimulationActor actor);
    
        // Emit a property delta packet with changed properties to the specified client.
        void EmitPropertyDelta(string clientKey, SimulationActor actor, ActorState state);
    
        // Emit a destroy packet for an actor to the specified client.
        void EmitDestroy(string clientKey, ulong netGuid);
    
        // Emit a movement packet with new location and velocity to the specified client.
        void EmitMovement(string clientKey, ulong netGuid, Vector3 newLocation, Vector3 velocity);
    }

    /// <summary>
    /// Test emitter that records call counts per client. Used by BroadcastManager tests
    /// to verify that spawn/delta/destroy/movement packets are emitted to the right clients.
    /// </summary>
    public sealed class RecordingEmitter : IPacketEmitter
    {
        /// <summary>
        /// Per-client call counts for each emission category.
        /// </summary>
        public class ClientCounts
        {
            // Number of spawn packets emitted for this client.
            public int Spawn;
            // Number of property delta packets emitted for this client.
            public int PropertyDelta;
            // Number of destroy packets emitted for this client.
            public int Destroy;
            // Number of movement packets emitted for this client.
            public int Movement;
        }

        // Mutex for thread-safe access to the count dictionary.
        private readonly object _mutex = new();
    
        // Per-client call counts keyed by client key.
        private readonly Dictionary<string, ClientCounts> _counts = new();

        /// <summary>
        /// Get or create the ClientCounts for a given client key (thread-safe).
        /// </summary>
        /// <param name="clientKey">The client key to look up.</param>
        /// <returns>The ClientCounts instance for this.</returns>
        public ClientCounts CountsFor(string clientKey)
        {
            lock (_mutex)
            {
                if (_counts.TryGetValue(clientKey, out var count))
                {
                    return count;
                }
            
                count = new ClientCounts();
                _counts[clientKey] = count;
            
                return count;
            }
        }

        /// <summary>
        /// Total spawn count across all clients
        /// </summary>
        public int TotalSpawns
        {
            get
            {
                lock (_mutex)
                {
                    return _counts.Values.Sum(c => c.Spawn);
                }
            }
        }

        /// <summary>
        /// Emit a spawn packet for a new actor to the specified client (increments count)
        /// </summary>
        /// <param name="clientKey"></param>
        /// <param name="actor"></param>
        public void EmitSpawn(string clientKey, SimulationActor actor)
        {
            lock (_mutex)
            {
                CountsFor(clientKey).Spawn++;
            }
        }
    
        /// <summary>
        /// Emit a property delta packet with changed properties to the specified client (increments count
        /// </summary>
        /// <param name="clientKey"></param>
        /// <param name="actor"></param>
        /// <param name="state"></param>
        public void EmitPropertyDelta(string clientKey, SimulationActor actor, ActorState state)
        {
            lock (_mutex)
            {
                CountsFor(clientKey).PropertyDelta++;
            }
        }
    
        /// <summary>
        /// mit a destroy packet for an actor to the specified client (increments count)
        /// </summary>
        /// <param name="clientKey"></param>
        /// <param name="netGuid"></param>
        public void EmitDestroy(string clientKey, ulong netGuid)
        {
            lock (_mutex)
            {
                CountsFor(clientKey).Destroy++;
            }
        }
    
        /// <summary>
        /// Emit a movement packet with new location and velocity to the specified client (increments count)
        /// </summary>
        /// <param name="clientKey"></param>
        /// <param name="netGuid"></param>
        /// <param name="newLocation"></param>
        /// <param name="velocity"></param>
        public void EmitMovement(string clientKey, ulong netGuid, Vector3 newLocation, Vector3 velocity)
        {
            lock (_mutex)
            {
                CountsFor(clientKey).Movement++;
            }
        }
    }
}
