using System.Security.Cryptography;
using Aoc.Protocol.Wire;

namespace Aoc.Protocol.Handshake
{
    /// <summary>
    /// Build a handshake packet (Challenge or Ack). Returns the packet bytes
    /// including the UE5 termination bit. Mirrors ue5_hs::build.
    /// </summary>
    public static class HandshakeBuilder
    {
        /// <summary>
        /// Build a complete handshake packet from a client template, appending the standard header fields,
        /// HMAC cookie, optional Intrepid extension block, and random trailing padding.
        /// </summary>
        /// <param name="clientTemplate">The parsed client handshake packet to mirror header values from.</param>
        /// <param name="type">The packet type (Challenge or Ack).</param>
        /// <param name="sentCount">The send count for this packet type.</param>
        /// <param name="secretId">The secret ID (1 bit).</param>
        /// <param name="timestamp">The server timestamp as a double.</param>
        /// <param name="cookie">The 20-byte HMAC-SHA1 cookie.</param>
        /// <param name="ext">Optional Intrepid custom extension block with character ID, token, and spawn coords.</param>
        /// <param name="trailingPadding">Number of random bytes appended after the extension block (default 28).</param>
        /// <returns>The complete handshake packet bytes including UE5 termination bit.</returns>
        public static byte[] Build(HandshakePacket clientTemplate, HandshakePacketType type, byte sentCount, byte secretId, double timestamp, ReadOnlySpan<byte> cookie, IntrepidHandshakeData? ext = null, int trailingPadding = 28)
        {
            if (cookie.Length < HandshakePacket.CookieSize)
            {
                throw new ArgumentException("cookie must be 20 bytes", nameof(cookie));
            }

            Ue5BitWriter writer = new Ue5BitWriter(512);

            writer.WriteBits(clientTemplate.MagicHeader, 32);
            writer.WriteBits(clientTemplate.SessionId, 2);
            writer.WriteBits(clientTemplate.ClientId, 3);
            
            // HandshakeBit
            writer.WriteBits(1, 1);
            
            // RestartBit
            writer.WriteBits(0, 1);

            writer.WriteBits(clientTemplate.MinVersion, 8);
            writer.WriteBits(clientTemplate.CurVersion, 8);
            writer.WriteBits((byte) type, 8);
            writer.WriteBits(sentCount, 8);
            writer.WriteBits(clientTemplate.NetworkVersion, 32);
            writer.WriteBits(clientTemplate.NetworkFeatures, 16);

            writer.WriteBits(secretId, 1);

            ulong timeStamp = BitConverter.DoubleToUInt64Bits(timestamp);
            writer.WriteBits(timeStamp, 64);

            for (int i = 0; i < HandshakePacket.CookieSize; i++)
            {
                writer.WriteBits(cookie[i], 8);
            }

            if (ext is { Present: true })
            {
                for (int i = 0; i < IntrepidHandshakeData.Size; i++)
                {
                    writer.WriteBits(ext.Data[i], 8);
                }
            }

            Span<byte> padding = stackalloc byte[Math.Max(0, trailingPadding)];
            if (trailingPadding > 0)
            {
                RandomNumberGenerator.Fill(padding);
                foreach (byte b in padding)
                {
                    writer.WriteBits(b, 8);
                }
            }

            writer.AddTermination();
            return writer.ToArray();
        }
    }
}
