using System.Collections.Generic;

namespace Aoc.GameServer.Replication
{
    /// <summary>
    /// Per-client actor-channel allocator. The UE5 channel namespace is per-client, so each connected
    /// client gets its own pool of channel indices. Reserves 0 (none), 2 (DataStream) and 3-5
    /// (PlayerController / player Pawn / PlayerState — owned by the NativeConnectSequencer spawn
    /// burst, which bypasses this allocator); treats &gt;=100 as reserved. The live 2026-09-30 run
    /// proved a collision is FATAL: an NPC actor-open handed ch4 (already hosting the player pawn)
    /// made the client log "Received channel open command for channel that was already opened
    /// locally" and flag the packet "Received corrupted packet data".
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

        // 0=none, 2=DataStream, 3/4/5 = the sequencer-owned player channels (PC/Pawn/PS).
        private const uint FirstChannel = 6;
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
