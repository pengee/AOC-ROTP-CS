using System.Net;

namespace Aoc.Tether
{
    /// <summary>
    /// Single-client ARQ session state.
    /// A tether is single-session -> new Connect
    /// replaces any previous session.
    /// </summary>
    public sealed class TetherSession
    {
        // Session identifier set from the Connect header.
        public uint SessionId;

        // next outgoing sequence number (server -> client)
        public long SendSequence;

        // last sequence number received from the client
        public long ReceiveSequence;

        // ARQ sliding window size (defaults to 64, updated from Connect header and TellWindow).
        public uint WindowSize = 64;

        // echoed from Connect
        public byte Version = 2;

        // True after a Connect handshake completes.
        public bool Connected;

        // true after a proactive connection_info push
        public bool ConnectionInfoPushed;

        // Remote peer IPEndPoint set from the Connect datagram source.
        public IPEndPoint? Peer;

        // Ring buffer of sent data payloads indexed by seq % SENT_WINDOW (retransmit on AskWindow).
        private const int SentWindow = 16;

        // Backing store for the retransmit ring buffer — entries are null until a Data packet is sent at that seq.
        private readonly byte[]?[] _sent = new byte[SentWindow][];

        /// <summary>
        /// Stores a data payload in the retransmit ring buffer, indexed by sequence number modulo SentWindow.
        /// </summary>
        /// <param name="sequence">The sequence number of sent packets</param>
        /// <param name="payload">The encoded Data-packet payload bytes</param>
        public void StoreSent(long sequence, byte[] payload) => _sent[sequence & (SentWindow - 1)] = payload;

        /// <summary>
        /// Retrieves a previously stored data payload by sequence number from the retransmit ring buffer.
        /// Returns null if no payload was stored at that sequence number.
        /// </summary>
        /// <param name="sequence">The sequence number to look up</param>
        /// <returns>The stored payload bytes, or null if not found</returns>
        public byte[]? GetSent(long sequence) => _sent[sequence & (SentWindow - 1)];
    }
}
