namespace Aoc.Protocol.Replication
{
    /// <summary>
    /// Stateful NetGUID export history per channel (Phase 2b), replacing the bare
    /// &gt;65535 heuristic in <see cref="ContentBlockReader.ReadBlock"/>'s sub-GUID path.
    ///
    /// The client's reader decides whether a sub-object reference is an index into the
    /// connection's export history or a fresh 128-bit GUID by consulting that history —
    /// not by the raw SIP size. This tracker mirrors that state:
    ///   - <see cref="RegisterGuid"/> records each full GUID seen in an export section
    ///     (or read as a new-object full GUID) and assigns it the next per-channel index;
    ///   - <see cref="TryGetByIndex"/> resolves a small SIP reference back to the full
    ///     GUID the client would have registered for that channel;
    ///   - <see cref="IsKnown"/> answers "has this object been exported on this channel?".
    ///
    /// Index assignment is per-channel and monotonic in stream order, matching
    /// UIntrepidNetServerPackageMap's export list. Registration is idempotent by
    /// <see cref="ContentBlockReader.NetworkGuid.ObjectId"/>: a GUID re-exported later
    /// keeps its original index (the client merges re-exports rather than duplicating).
    /// ObjectId==0 (NULL) entries are never registered — call sites skip them on the
    /// wire before invoking this.
    /// </summary>
    public sealed class NetGuidExportTracker
    {
        // Per-channel ordered export list: index -> GUID.
        private readonly Dictionary<int, List<ContentBlockReader.NetworkGuid>> _byChannel = new();
        // Per-channel objectId -> index for idempotent registration and IsKnown lookups.
        private readonly Dictionary<int, Dictionary<ulong, uint>> _indexByObjectId = new();

        /// <summary>
        /// Record an exported GUID for <paramref name="channel"/>, returning its per-channel
        /// export index. Idempotent: re-exporting the same <see cref="ContentBlockReader.NetworkGuid.ObjectId"/>
        /// returns the original index and does not grow the list.
        /// </summary>
        public uint RegisterGuid(int channel, ContentBlockReader.NetworkGuid guid)
        {
            // NULL entries are skipped by call sites; be defensive anyway so a stray
            // zero GUID can never pollute the index space.
            if (guid.ObjectId == 0) return 0;

            if (!_byChannel.TryGetValue(channel, out var list))
            {
                list = new List<ContentBlockReader.NetworkGuid>();
                _byChannel[channel] = list;
                _indexByObjectId[channel] = new Dictionary<ulong, uint>();
            }
            if (_indexByObjectId[channel].TryGetValue(guid.ObjectId, out uint existing))
                return existing;

            uint index = (uint)list.Count;
            list.Add(guid);
            _indexByObjectId[channel][guid.ObjectId] = index;
            return index;
        }

        /// <summary>
        /// Resolve a per-channel export <paramref name="index"/> (as carried by a small SIP
        /// sub-object reference) to the full GUID registered for it. False when the channel
        /// has no entry at that index.
        /// </summary>
        public bool TryGetByIndex(int channel, uint index, out ContentBlockReader.NetworkGuid guid)
        {
            if (_byChannel.TryGetValue(channel, out var list) && index < (uint)list.Count)
            {
                guid = list[(int)index];
                return true;
            }
            guid = default;
            return false;
        }

        /// <summary>True when <paramref name="objectId"/> has been exported on <paramref name="channel"/>.</summary>
        public bool IsKnown(int channel, ulong objectId) =>
            _indexByObjectId.TryGetValue(channel, out var map) && map.ContainsKey(objectId);

        /// <summary>Number of distinct exported GUIDs registered for <paramref name="channel"/>.</summary>
        public int Count(int channel) =>
            _byChannel.TryGetValue(channel, out var list) ? list.Count : 0;
    }
}
