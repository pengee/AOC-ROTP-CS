using System.Collections.Generic;

namespace Aoc.GameServer.Replication
{
    /// <summary>
    /// Per-client actor-channel allocator. The UE5 channel namespace is per-client, so each connected
    /// client gets its own pool of channel indices. Reserves 0 (none), 2 (DataStream) and 3
    /// (PlayerController); treats &gt;=100 as reserved. Tracks a per-channel reliable sequence counter
    /// (0..1023 wraparound) so the emitter can populate
    /// <see cref="ClientSession.LastOutgoingReliableChSeq"/>.
    /// </summary>
    public sealed class ChannelAllocator
    {
        private readonly object _mutex = new();

        // clientKey -> (actorNetGuid -> channel)
        private readonly Dictionary<string, Dictionary<ulong, uint>> _channels = new();

        // clientKey -> next free channel to hand out
        private readonly Dictionary<string, uint> _next = new();

        // clientKey -> (channel -> last chSeq emitted)
        private readonly Dictionary<string, Dictionary<uint, uint>> _chSeq = new();

        private const uint FirstChannel = 4;
        private const uint MaxChannel = 99;

        /// <summary>Allocate (or return the existing) channel for an actor on a client.</summary>
        public uint Allocate(string clientKey, ulong actorNetGuid)
        {
            lock (_mutex)
            {
                if (!_channels.TryGetValue(clientKey, out var map))
                {
                    map = new Dictionary<ulong, uint>();
                    _channels[clientKey] = map;
                    _next[clientKey] = FirstChannel;
                }

                if (map.TryGetValue(actorNetGuid, out uint existing)) { return existing; }

                uint ch = _next[clientKey];
                if (ch > MaxChannel) { ch = FirstChannel; } // wrap (6a: few actors per client)
                _next[clientKey] = ch + 1;
                map[actorNetGuid] = ch;
                return ch;
            }
        }

        /// <summary>Return the channel previously allocated for an actor, or 0 if none.</summary>
        public uint GetChannel(string clientKey, ulong actorNetGuid)
        {
            lock (_mutex)
            {
                return _channels.TryGetValue(clientKey, out var map) && map.TryGetValue(actorNetGuid, out uint c) ? c : 0;
            }
        }

        /// <summary>Advance and return the next reliable channel sequence for (client, channel).</summary>
        public uint NextChSequence(string clientKey, uint channel)
        {
            lock (_mutex)
            {
                if (!_chSeq.TryGetValue(clientKey, out var m))
                {
                    m = new Dictionary<uint, uint>();
                    _chSeq[clientKey] = m;
                }

                uint seq = m.TryGetValue(channel, out uint s) ? s : 0;
                m[channel] = (seq + 1) & 0x3FF;
                return seq;
            }
        }
    }
}
