using System.Security.Cryptography;
using System.Text;

namespace Aoc.Protocol.Crypto
{
    /// <summary>
    /// UE5 StatelessConnect cookie generation/verification.
    /// Cookie = HMAC-SHA1(secret, timestamp(8 LE) || clientAddress), 20 bytes.
    /// </summary>
    public sealed class HandshakeCrypto
    {
        // SHA-1 output
        public const int CookieSize = 20;
        // HMAC key
        public const int SecretSize = 64;

        // HMAC-SHA1 key for cookie generation
        private readonly byte[] _secret;

        /// <summary>
        /// Generate a fresh random 64-byte secret (matches C++ std::mt19937 path).
        /// </summary>
        public HandshakeCrypto()
        {
            _secret = new byte[SecretSize];
            RandomNumberGenerator.Fill(_secret);
        }

        /// <summary>
        /// Use a caller-supplied secret (e.g. for deterministic tests).
        /// </summary>
        /// <param name="secret"></param>
        /// <exception cref="ArgumentException"></exception>
        public HandshakeCrypto(ReadOnlySpan<byte> secret)
        {
            if (secret.Length != SecretSize)
            {
                throw new ArgumentException($"secret must be {SecretSize} bytes", nameof(secret));
            }
            _secret = secret.ToArray();
        }

        /// <summary>The 64-byte HMAC-SHA1 secret used for cookie generation.</summary>
        public ReadOnlySpan<byte> Secret => _secret;

        /// <summary>
        /// Compute the 20-byte HMAC-SHA1 cookie for UE5 StatelessConnect.
        /// Input = 8-byte little-endian double timestamp followed by up to 64 bytes of the client address string (UTF-8).
        /// </summary>
        /// <param name="timestamp">The server timestamp as a double, serialized as 8 LE bytes.</param>
        /// <param name="clientAddress">The client's IP address string, truncated to 64 bytes.</param>
        /// <returns>The 20-byte HMAC-SHA1 cookie.</returns>
        public byte[] GenerateCookie(double timestamp, string clientAddress)
        {
            int addressBytes = Math.Min(Encoding.UTF8.GetByteCount(clientAddress), 64);
            byte[] input = new byte[8 + addressBytes];
            BitConverter.GetBytes(timestamp).CopyTo(input, 0);
            Encoding.UTF8.GetBytes(clientAddress, 0, clientAddress.Length, input, 8);

            using HMACSHA1 hmac = new HMACSHA1(_secret);
            return hmac.ComputeHash(input);
        }

        /// <summary>
        /// Verify a cookie by recomputing it and performing a constant-time comparison against the expected value.
        /// </summary>
        /// <param name="timestamp">The server timestamp as a double, serialized as 8 LE bytes.</param>
        /// <param name="clientAddress">The client's IP address string, truncated to 64 bytes.</param>
        /// <param name="expected">The 20-byte expected cookie.</param>
        /// <returns>True if the cookie matches; false if the length is wrong or values differ.</returns>
        public bool VerifyCookie(double timestamp, string clientAddress, ReadOnlySpan<byte> expected)
        {
            if (expected.Length != CookieSize)
            {
                return false;
            }
        
            byte[] actual = GenerateCookie(timestamp, clientAddress);
        
            // Constant-time compare.
            int diff = 0;
        
            for (int i = 0; i < CookieSize; i++)
            {
                diff |= actual[i] ^ expected[i];
            }
        
            return diff == 0;
        }
    }
}
