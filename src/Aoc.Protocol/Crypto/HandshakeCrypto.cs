// Port of ue5_hs::generate_cookie (game_server.h ~1678) — UE5 StatelessConnect
// HMAC-SHA1 cookie. Uses OpenSSL HMAC(EVP_sha1) in the C++ build; .NET provides
// the same primitive via System.Security.Cryptography.HMACSHA1.

using System.Security.Cryptography;
using System.Text;

namespace Aoc.Protocol.Crypto;

/// <summary>
/// UE5 StatelessConnect cookie generation/verification.
/// Cookie = HMAC-SHA1(secret, timestamp(8 LE) || clientAddress), 20 bytes.
/// </summary>
public sealed class HandshakeCrypto
{
    public const int CookieSize = 20; // SHA-1 output
    public const int SecretSize = 64; // HMAC key

    private readonly byte[] _secret;

    /// <summary>Generate a fresh random 64-byte secret (matches C++ std::mt19937 path).</summary>
    public HandshakeCrypto()
    {
        _secret = new byte[SecretSize];
        RandomNumberGenerator.Fill(_secret);
    }

    /// <summary>Use a caller-supplied secret (e.g. for deterministic tests).</summary>
    public HandshakeCrypto(ReadOnlySpan<byte> secret)
    {
        if (secret.Length != SecretSize)
        {
            throw new ArgumentException($"secret must be {SecretSize} bytes", nameof(secret));
        }
        _secret = secret.ToArray();
    }

    public ReadOnlySpan<byte> Secret => _secret;

    /// <summary>
    /// Compute the 20-byte cookie. Input = 8-byte little-endian double timestamp
    /// followed by up to 64 bytes of the client address string (UTF-8).
    /// </summary>
    public byte[] GenerateCookie(double timestamp, string clientAddress)
    {
        int addressBytes = Math.Min(Encoding.UTF8.GetByteCount(clientAddress), 64);
        byte[] input = new byte[8 + addressBytes];
        BitConverter.GetBytes(timestamp).CopyTo(input, 0);
        Encoding.UTF8.GetBytes(clientAddress, 0, clientAddress.Length, input, 8);

        using HMACSHA1 hmac = new HMACSHA1(_secret);
        return hmac.ComputeHash(input);
    }

    /// <summary>Verify a cookie by recomputing and comparing all 20 bytes.</summary>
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
