using Aoc.Protocol.Wire;

namespace Aoc.Protocol.Handshake
{
    /// <summary>
    /// UE5 StatelessConnect handshake protocol versions in ascending order.
    /// Latest is NetClUpgradeMessage (4).
    /// </summary>
    public enum HandshakeVersion : byte
    {
        Original = 0,
        Randomized = 1,
        NetClVersion = 2,
        SessionClientId = 3,
        NetClUpgradeMessage = 4,
        Latest = NetClUpgradeMessage,
    }

    /// <summary>
    /// UE5 StatelessConnect handshake packet types.
    /// </summary>
    public enum HandshakePacketType : byte
    {
        Initial = 0,
        Challenge = 1,
        Response = 2,
        Ack = 3,
        Restart = 4,
        RestartResponse = 5,
        VersionUpgrade = 6,
    }

    /// <summary>
    /// Parsed UE5 StatelessConnect handshake packet. Reads magic header, session/client info,
    /// version fields, HMAC cookie, and optional Intrepid custom extension block.
    /// </summary>
    public sealed class HandshakePacket
    {
        // SHA-1 HMAC output
        public const int CookieSize = 20;
        // HMAC key length
        public const int SecretSize = 64;
        // first 32 bits of handshake wire format
        public const int MagicHeaderBits = 32;

        // Standard header fields (parsed LSB-first from the wire)
    
        // 32-bit magic header identifying this as a UE5 handshake
        public uint MagicHeader;
        // Session ID (2 bits)
        public byte SessionId;
        // Client ID (3 bits)
        public byte ClientId;
        // True if this is a handshake packet (not game data)
        public bool IsHandshake;
        // True if this is a restart packet
        public bool Restart;
        // Minimum supported handshake version
        public byte MinVersion;
        // Current handshake version
        public byte CurVersion;
        // The handshake packet type (Initial/Challenge/Response/Ack/etc)
        public byte PacketType;
        // Send count for this packet type
        public byte SentCount;
        // Network version (32 bits)
        public uint NetworkVersion;
        // Network feature flags (16 bits)
        public ushort NetworkFeatures;
        // Secret ID (1 bit)
        public byte SecretId;
        // Timestamp as a double (64 bits from wire)
        public double Timestamp;
        // The 20-byte HMAC-SHA1 cookie
        public readonly byte[] Cookie = new byte[CookieSize];

        // Intrepid custom extension fields
    
        // True when the Intrepid marker was found and CharId/Token were parsed
        public bool HasCustomExt;
        // 32-character lowercase hex GUID derived from CharIdRaw
        public string CharId = string.Empty;
        // 32-character lowercase hex GUID derived from TokenRaw
        public string Token = string.Empty;
        // The raw 16-byte character ID extracted from the extension block
        public readonly byte[] CharIdRaw = new byte[16];
        // The raw 16-byte authentication token extracted from the extension block
        public readonly byte[] TokenRaw = new byte[16];

        /// <summary>
        /// Full raw extension bytes (as read off the wire). The AoC 48-bit custom
        /// field the game server echoes back is IntrepidExtData[0:6] — i.e. the
        /// leading 6 bytes of this array (which begin with the Intrepid marker).
        /// </summary>
        public byte[] IntrepidExtRaw { get; private set; } = Array.Empty<byte>();

        /// <summary>
        /// Parse a UE5 StatelessConnect handshake packet from raw bytes.
        /// Strips the UE5 termination bit, reads the 32-bit magic header, and extracts
        /// all standard header fields followed by the optional Intrepid custom extension block.
        /// </summary>
        /// <param name="data">The raw handshake packet bytes (including termination).</param>
        /// <param name="packet">The parsed handshake packet, or null if parsing fails.</param>
        /// <returns>True if parsing succeeded; false if the data is too short.</returns>
        public static bool TryParse(ReadOnlySpan<byte> data, out HandshakePacket packet)
        {
            packet = new HandshakePacket();
            if (data.Length < 10) { return false; }

            int effBits = Ue5Primitives.StripTermination(data);
            Ue5BitReader reader = new Ue5BitReader(data, effBits);

            packet.MagicHeader = (uint) reader.ReadBits(32);
            packet.SessionId = (byte) reader.ReadBits(2);
            packet.ClientId = (byte) reader.ReadBits(3);
            packet.IsHandshake = reader.ReadBits(1) != 0;
        
            // game data, not handshake
            if (!packet.IsHandshake) { return true; }

            packet.Restart = reader.ReadBits(1) != 0;
            packet.MinVersion = (byte) reader.ReadBits(8);
            packet.CurVersion = (byte) reader.ReadBits(8);
            packet.PacketType = (byte) reader.ReadBits(8);
            packet.SentCount = (byte) reader.ReadBits(8);
            packet.NetworkVersion = (uint) reader.ReadBits(32);
            packet.NetworkFeatures = (ushort) reader.ReadBits(16);

            packet.SecretId = (byte) reader.ReadBits(1);

            ulong packetTimeStamp = reader.ReadBits(64);
            packet.Timestamp = BitConverter.UInt64BitsToDouble(packetTimeStamp);

            for (int i = 0; i < CookieSize; i++)
            {
                packet.Cookie[i] = (byte)reader.ReadBits(8);
            }

            int remaining = reader.EffectiveBits - reader.Position;
        
            // marker(6) + 16 + 16 minimum
            if (remaining >= (6 + 16 + 16) * 8)
            {
                List<byte> custom = new List<byte>(128);
            
                while (reader.Position + 8 <= reader.EffectiveBits)
                {
                    custom.Add(reader.ReadUInt8());
                }

                ReadOnlySpan<byte> marker = stackalloc byte[] { 0x7f, 0x7f, 0x7f, 0x7f, 0xff, 0x7f };
            
                for (int i = 0; i + marker.Length < custom.Count; i++)
                {
                    if (!custom.GetRange(i, marker.Length).ToArray().AsSpan().SequenceEqual(marker)) { continue; }
                
                    packet.HasCustomExt = true;
                
                    // skip marker + 16 zeros
                    int position = i + marker.Length + 16;
                
                    if (position + 16 <= custom.Count)
                    {
                        for (int k = 0; k < 16; k++) packet.CharIdRaw[k] = custom[position + k];
                        packet.CharId = Ue5Primitives.GuidToHex(packet.CharIdRaw);
                        position += 16;
                    }
                
                    // skip zeros
                    position += 16;
                
                    if (position + 16 <= custom.Count)
                    {
                        for (int k = 0; k < 16; k++) packet.TokenRaw[k] = custom[position + k];
                        packet.Token = Ue5Primitives.GuidToHex(packet.TokenRaw);
                    }
                    break;
                }
                packet.IntrepidExtRaw = custom.ToArray();
            }

            return true;
        }
    }
}