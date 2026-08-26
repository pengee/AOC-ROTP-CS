using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Wire
{
    /// <summary>
    /// Parsed UE5 game-data packet (C→S or S→C after handshake). Contains outer header,
    /// FNetPacketNotify sequence/ack/history, AoC 48-bit custom field, PacketInfo flags,
    /// and bunch payload bit offset.
    /// </summary>
    public sealed class GamePacketParser
    {
        // (38 bits)
        #region OuterHeaderFields
        // True if this is a handshake packet (not game data).
        public bool IsHandshake;
        // The AoC magic header (0x500c7696).
        public uint MagicHeader;
        // The session ID (2 bits).
        public byte SessionId;
        // The client ID (3 bits).
        public byte ClientId;
        #endregion

        // (32 bits + history words)
        #region FNetPacketNotifyFields
        // The outgoing sequence number (14 bits).
        public ushort Seq;
        // The acknowledged incoming sequence number (14 bits).
        public ushort AckedSeq;
        // The history window words tracking previously sent packet sequences.
        public uint[] HistoryWords = Array.Empty<uint>();
        #endregion

        // AoC custom field (48 bits / 6 bytes) — present only on game-data packets.
        // The 6-byte AoC custom field captured from the client's StatelessConnect extension, or null if absent.
        public byte[]? CustomField;

        // (AoC variant, parsed after the custom field).
        #region PacketInfo
        // True if the PacketInfo field is present (has jitter).
        public bool HasPktInfo;
        // The jitter in milliseconds (present when HasPktInfo is true).
        public uint Jitter;
        // True if a server frame time byte follows the jitter value.
        public bool HasFrameTime;

        // Bit offset where bunch payload begins (after PacketInfo).
        public int BunchStartBit;

        // The total effective bit count of the packet (after stripping termination).
        public int EffectiveBits;
        #endregion

        // Original datagram bytes, kept so callers can build a positioned reader.
        private byte[] _data = Array.Empty<byte>();

        // The original datagram bytes as a span.
        public ReadOnlySpan<byte> Data => _data;

        /// <summary>
        /// Create a Ue5BitReader positioned at the start of the bunch payload (BunchStartBit).
        /// </summary>
        /// <returns>A bit reader positioned at the bunch payload, ready for ParseBunchHeader.</returns>
        public Ue5BitReader CreateBunchReader() => new(Data, EffectiveBits)
        {
            Position = BunchStartBit
        };
    
        /// <summary>
        /// Parse a game-data packet using the default C→S custom field width (48 bits).
        /// </summary>
        /// <param name="data">The raw packet bytes (including termination).</param>
        /// <param name="parser">The parsed packet, or null if parsing fails.</param>
        /// <returns>True if parsing succeeded; false if the data is too short.</returns>
        public static bool TryParse(ReadOnlySpan<byte> data, out GamePacketParser parser) => TryParse(data, out parser, GamePacketConstants.CustomFieldBits);

        /// <summary>
        /// Parse a game-data packet. <paramref name="customFieldBits"/> is the width of
        /// the AoC custom field on this direction: 48 (6 bytes) for both C→S and S→C.
        /// The real client parses a 6-byte S→C field, matching the C++ reference
        /// (game_server.h: ClientState::CUSTOM_FIELD_BYTES = 6 / write_sc_packet_prefix).
        /// A 7-byte S→C field mis-aligns every bunch by 8 bits.
        /// </summary>
        public static bool TryParse(ReadOnlySpan<byte> data, out GamePacketParser parser, int customFieldBits)
        {
            parser = new GamePacketParser
            {
                _data = data.ToArray()
            };
        
            if (data.Length < 5) { return false; }

            int effectiveBits = Ue5Primitives.StripTermination(data);
            Ue5BitReader reader = new Ue5BitReader(data, effectiveBits);

            parser.MagicHeader = (uint) reader.ReadBits(32);
            parser.SessionId = (byte) reader.ReadBits(2);
            parser.ClientId = (byte) reader.ReadBits(3);
            parser.IsHandshake = reader.ReadBits(1) != 0;

            if (parser.IsHandshake)
            {
                parser.EffectiveBits = effectiveBits;
                // handshake handled by the connect layer
                return true;
            }

            uint packed = (uint) reader.ReadBits(32);
            parser.Seq = (ushort) ((packed >> 18) & 0x3FFF);
            parser.AckedSeq = (ushort) ((packed >> 4) & 0x3FFF);
        
            int histCount = (int) ((packed & 0x0F) + 1);
            parser.HistoryWords = new uint[histCount];
        
            for (int i = 0; i < histCount; i++)
            {
                parser.HistoryWords[i] = (uint) reader.ReadBits(32);
            }

            // AoC custom field. 48 bits (6 bytes) on both directions; the captured
            // client ext is echoed verbatim (no zero-padding).
            int customFieldBytes = customFieldBits / 8;
        
            if (reader.Position + customFieldBits <= effectiveBits)
            {
                parser.CustomField = new byte[customFieldBytes];
                for (int i = 0; i < customFieldBytes; i++)
                {
                    parser.CustomField[i] = (byte)reader.ReadBits(8);
                }
            }

            // PacketInfo: hasPktInfo(1) + jitter(10) + hasFrameTime(1).
            // The 10-bit jitter is only present when hasPktInfo is set (game_server.h
            // parse_packet gates it); otherwise read straight through to hasFrameTime.
            parser.HasPktInfo = reader.ReadBits(1) != 0;
            parser.Jitter = parser.HasPktInfo ? (uint)reader.ReadBits(10) : 0u;
            parser.HasFrameTime = reader.ReadBits(1) != 0;

            parser.BunchStartBit = reader.Position;
            parser.EffectiveBits = effectiveBits;
            return true;
        }
    }
}
