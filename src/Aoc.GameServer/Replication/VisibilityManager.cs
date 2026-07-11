// Phase E — VisibilityManager (port of world/replication/visibility_manager.{h,cpp}).
// Flat all-see-all MVP policy.

using System.Collections.Generic;

namespace Aoc.GameServer.Replication;

public sealed class VisibilityManager
{
    private readonly object _mu = new();
    private readonly HashSet<string> _knownClients = new();
    private readonly HashSet<ulong> _knownActors = new();

    // Per-client: actors already seen (spawn only fires once per actor-client pair)
    private readonly Dictionary<string, HashSet<ulong>> _seenByClient = new();

    // Pending diffs accumulated by add/remove calls; cleared by drain.
    private readonly Dictionary<string, VisibilityDiff> _pendingDiffs = new();

    public bool AddClient(string clientKey)
    {
        lock (_mu)
        {
            if (!_knownClients.Add(clientKey)) return false;
            var diff = GetOrAddDiff(clientKey);
            foreach (var guid in _knownActors) diff.NewlyVisible.Add(guid);
            return true;
        }
    }

    public void RemoveClient(string clientKey)
    {
        lock (_mu)
        {
            _knownClients.Remove(clientKey);
            _seenByClient.Remove(clientKey);
            _pendingDiffs.Remove(clientKey);
        }
    }

    public void AddActor(ulong netGuid)
    {
        lock (_mu)
        {
            if (!_knownActors.Add(netGuid)) return;
            foreach (var client in _knownClients)
                GetOrAddDiff(client).NewlyVisible.Add(netGuid);
        }
    }

    public void RemoveActor(ulong netGuid)
    {
        lock (_mu)
        {
            if (!_knownActors.Remove(netGuid)) return;
            foreach (var (client, seen) in _seenByClient)
            {
                if (seen.Remove(netGuid))
                {
                    GetOrAddDiff(client).NewlyHidden.Add(netGuid);
                }
                else
                {
                    var diff = GetOrAddDiff(client);
                    diff.NewlyVisible.Remove(netGuid);
                }
            }
        }
    }

    public List<ulong> ActorsVisibleTo(string clientKey)
    {
        lock (_mu)
        {
            if (!_knownClients.Contains(clientKey)) return new List<ulong>();
            return new List<ulong>(_knownActors);
        }
    }

    public List<string> ClientsSeeing(ulong netGuid)
    {
        lock (_mu)
        {
            if (!_knownActors.Contains(netGuid)) return new List<string>();
            return new List<string>(_knownClients);
        }
    }

    public bool IsVisible(string clientKey, ulong netGuid)
    {
        lock (_mu) { return _knownClients.Contains(clientKey) && _knownActors.Contains(netGuid); }
    }

    public VisibilityDiff DrainDiffForClient(string clientKey)
    {
        lock (_mu)
        {
            if (!_pendingDiffs.TryGetValue(clientKey, out var diff))
                return new VisibilityDiff();
            var outDiff = diff;
            _pendingDiffs[clientKey] = new VisibilityDiff();
            if (_seenByClient.TryGetValue(clientKey, out var seen))
            {
                foreach (var g in outDiff.NewlyVisible) seen.Add(g);
            }
            else
            {
                var s = new HashSet<ulong>();
                foreach (var g in outDiff.NewlyVisible) s.Add(g);
                _seenByClient[clientKey] = s;
            }
            return outDiff;
        }
    }

    private VisibilityDiff GetOrAddDiff(string clientKey)
    {
        if (!_pendingDiffs.TryGetValue(clientKey, out var d))
        {
            d = new VisibilityDiff();
            _pendingDiffs[clientKey] = d;
        }
        return d;
    }

    public sealed class VisibilityDiff
    {
        public List<ulong> NewlyVisible = new();
        public List<ulong> NewlyHidden = new();
    }
}
