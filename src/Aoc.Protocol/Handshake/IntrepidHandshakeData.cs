using System.Security.Cryptography;
using System.Numerics;

namespace Aoc.Protocol.Handshake
{
    /// <summary>
    /// Intrepid custom extension block (94 bytes): 22 random + 16 CharID +
    /// 16 random + 16 Token + 24 spawn coords (3 doubles LE).
    /// </summary>
    public sealed class IntrepidHandshakeData
    {
        // 22 + 16 + 16 + 16 + 24
        public const int Size = 94;
        
        // The 94-byte custom extension data buffer
        public byte[] Data { get; } = new byte[Size];
        
        // True when Generate() has been called and Data is populated
        public bool Present { get; private set; }

        /// <summary>
        /// Generate the 94-byte Intrepid extension block with random filler, character ID, token, and spawn coordinates.
        /// Layout: [22 random][16 CharID][16 random][16 Token][8 X][8 Y][8 Z]
        /// </summary>
        /// <param name="charIdRaw">The 16-byte character ID.</param>
        /// <param name="tokenRaw">The 16-byte authentication token.</param>
        /// <param name="spawn">The spawn position (X, Y, Z as doubles in little-endian).</param>
        public void Generate(ReadOnlySpan<byte> charIdRaw, ReadOnlySpan<byte> tokenRaw, Vector3 spawn)
        {
            Present = true;
            Span<byte> rnd = stackalloc byte[22 + 16];
            RandomNumberGenerator.Fill(rnd);

            int pos = 0;
            // 22 random
            rnd[..22].CopyTo(Data.AsSpan(pos));
            pos += 22;
            
            // CharID
            charIdRaw[..16].CopyTo(Data.AsSpan(pos));
            pos += 16;
            
            // 16 random
            rnd.Slice(22, 16).CopyTo(Data.AsSpan(pos));
            pos += 16;
            
            // Token
            tokenRaw[..16].CopyTo(Data.AsSpan(pos));
            pos += 16;

            //does this value have to be double?
            BitConverter.GetBytes(Convert.ToDouble(spawn.X)).CopyTo(Data, pos);
            pos += 8;
            BitConverter.GetBytes(Convert.ToDouble(spawn.Y)).CopyTo(Data, pos);
            pos += 8;
            BitConverter.GetBytes(Convert.ToDouble(spawn.Z)).CopyTo(Data, pos);
            pos += 8; // ?
        }
    }
}