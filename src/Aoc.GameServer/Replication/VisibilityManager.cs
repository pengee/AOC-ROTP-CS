namespace Aoc.GameServer.Replication
{
    /// <summary>
    /// Flat all-see-all visibility policy. Every registered client sees every registered actor.
    /// Tracks pending visibility diffs (newly visible/hidden) per client, drained by BroadcastManager.
    /// </summary>
    public sealed class VisibilityManager
    {
        /// <summary>
        /// Pending visibility diff for a client: actors that became newly visible or hidden since the last drain.
        /// </summary>
        public sealed class VisibilityDiff
        {
            // Actors that the client has not yet received a spawn packet for.
            public List<ulong> NewlyVisible = [];
        
            // Actors that the client should no longer receive (destroy/moved-out-of-visibility).
            public List<ulong> NewlyHidden = [];
        }
    
        // Mutex for thread-safe access to all collections.
        private readonly object _mutex = new();
    
        // Set of all registered client keys.
        private readonly HashSet<string> _knownClients = [];
    
        // Set of all registered actor NetGUIDs.
        private readonly HashSet<ulong> _knownActors = [];

        // Per-client: actors already seen (spawn only fires once per actor-client pair).
        private readonly Dictionary<string, HashSet<ulong>> _seenByClient = new();

        // Pending diffs accumulated by add/remove calls; cleared by DrainDiffForClient.
        private readonly Dictionary<string, VisibilityDiff> _pendingDiffs = new();

        /// <summary>
        /// Register a new client. If the client is already known, returns false.
        /// All currently known actors are added to this client's pending newly-visible list.
        /// </summary>
        /// <param name="clientKey">The unique client key.</param>
        /// <returns>True if the client was newly added; false if already registered.</returns>
        public bool AddClient(string clientKey)
        {
            lock (_mutex)
            {
                if (!_knownClients.Add(clientKey)) { return false; }
            
                VisibilityDiff diff = GetOrAddDiff(clientKey);

                foreach (ulong guid in _knownActors)
                {
                    diff.NewlyVisible.Add(guid);
                }
            
                return true;
            }
        }

        /// <summary>
        /// Unregister a client and all associated state (seen actors, pending diffs).
        /// </summary>
        /// <param name="clientKey">The client key to remove.</param>
        public void RemoveClient(string clientKey)
        {
            lock (_mutex)
            {
                _knownClients.Remove(clientKey);
                _seenByClient.Remove(clientKey);
                _pendingDiffs.Remove(clientKey);
            }
        }

        /// <summary>
        /// Register a new actor. If the actor is already known, returns silently.
        /// All currently registered clients get this actor added to their pending newly-visible list.
        /// </summary>
        /// <param name="netGuid">The NetGUID of the actor to add.</param>
        public void AddActor(ulong netGuid)
        {
            lock (_mutex)
            {
                if (!_knownActors.Add(netGuid)) { return; }

                foreach (string client in _knownClients)
                {
                    GetOrAddDiff(client).NewlyVisible.Add(netGuid);
                }
            }
        }

        /// <summary>
        /// Remove an actor from visibility. For each client that has seen this actor,
        /// adds it to the pending newly-hidden list. For clients that haven't seen it yet,
        /// removes it from their pending newly-visible list.
        /// </summary>
        /// <param name="netGuid">The NetGUID of the actor to remove.</param>
        public void RemoveActor(ulong netGuid)
        {
            lock (_mutex)
            {
                if (!_knownActors.Remove(netGuid)) { return; }
            
                foreach ((string client, HashSet<ulong> seen) in _seenByClient)
                {
                    if (seen.Remove(netGuid))
                    {
                        GetOrAddDiff(client).NewlyHidden.Add(netGuid);
                    }
                    else
                    {
                        VisibilityDiff diff = GetOrAddDiff(client);
                        diff.NewlyVisible.Remove(netGuid);
                    }
                }
            }
        }

        /// <summary>
        /// Get all actors visible to a specific client (flat all-see-all: returns all known actors if client is registered).
        /// </summary>
        /// <param name="clientKey">The client key.</param>
        /// <returns>A list of all actor NetGUIDs, or empty if the client is not registered.</returns>
        public List<ulong> ActorsVisibleTo(string clientKey)
        {
            lock (_mutex)
            {
                if (!_knownClients.Contains(clientKey)) { return []; }
            
                return [.._knownActors];
            }
        }

        /// <summary>
        /// Get all clients that can see a specific actor (flat all-see-all: returns all registered clients if actor is known).
        /// </summary>
        /// <param name="netGuid">The actor NetGUID.</param>
        /// <returns>A list of all client keys, or empty if the actor is not registered.</returns>
        public List<string> ClientsSeeing(ulong netGuid)
        {
            lock (_mutex)
            {
                if (!_knownActors.Contains(netGuid)) { return []; }
            
                return [.._knownClients];
            }
        }

        /// <summary>
        /// Check whether a specific client can see a specific actor (both must be registered).
        /// </summary>
        /// <param name="clientKey">The client key.</param>
        /// <param name="netGuid">The actor NetGUID.</param>
        /// <returns>True if both the client and actor are registered.</returns>
        public bool IsVisible(string clientKey, ulong netGuid)
        {
            lock (_mutex)
            {
                return _knownClients.Contains(clientKey) && _knownActors.Contains(netGuid);
            }
        }

        /// <summary>
        /// Drain (clear and return) the pending visibility diff for a specific client.
        /// Updates the seen-by-client tracking set with newly visible actors from the drained diff.
        /// </summary>
        /// <param name="clientKey">The client key to drain.</param>
        /// <returns>The VisibilityDiff with newly visible/hidden actors, or empty if no pending diff.</returns>
        public VisibilityDiff DrainDiffForClient(string clientKey)
        {
            lock (_mutex)
            {
                if (!_pendingDiffs.TryGetValue(clientKey, out VisibilityDiff? diff))
                {
                    return new VisibilityDiff();
                }
            
            
                VisibilityDiff outDiff = diff;
            
                _pendingDiffs[clientKey] = new VisibilityDiff();
            
                if (_seenByClient.TryGetValue(clientKey, out HashSet<ulong>? seen))
                {
                    foreach (ulong visible in outDiff.NewlyVisible) seen.Add(visible);
                }
                else
                {
                    HashSet<ulong> s = [];
                    foreach (ulong visible in outDiff.NewlyVisible)
                    {
                        s.Add(visible);
                    }
                
                    _seenByClient[clientKey] = s;
                }
                return outDiff;
            }
        }

        /// <summary>
        /// Get or create a pending visibility diff for a client (private helper, always called under lock).
        /// </summary>
        /// <param name="clientKey">The client key.</param>
        /// <returns>The existing or newly created VisibilityDiff.</returns>
        private VisibilityDiff GetOrAddDiff(string clientKey)
        {
            if (_pendingDiffs.TryGetValue(clientKey, out VisibilityDiff? visibilityDiff)) { return visibilityDiff; }
        
            visibilityDiff = new VisibilityDiff();
            _pendingDiffs[clientKey] = visibilityDiff;
        
            return visibilityDiff;
        }
    }
}
