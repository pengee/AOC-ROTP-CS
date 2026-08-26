using System;
using System.Security.Cryptography;
using System.Text;
using Aoc.Protocol.Crypto;
using Xunit;

namespace Aoc.Protocol.Tests
{
    public class HandshakeCryptoTests
    {
        [Fact]
        public void GenerateCookie_Is20Bytes()
        {
            var crypto = new HandshakeCrypto(new byte[HandshakeCrypto.SecretSize]);
            var cookie = crypto.GenerateCookie(1.0, "127.0.0.1:7777");
            Assert.Equal(HandshakeCrypto.CookieSize, cookie.Length);
        }

        [Fact]
        public void GenerateCookie_IsDeterministic_ForSameInputs()
        {
            var secret = new byte[HandshakeCrypto.SecretSize];
            RandomNumberGenerator.Fill(secret);
            var a = new HandshakeCrypto(secret);
            var b = new HandshakeCrypto(secret);

            var c1 = a.GenerateCookie(123.456, "10.0.0.5:9000");
            var c2 = b.GenerateCookie(123.456, "10.0.0.5:9000");
            Assert.Equal(c1, c2);
        }

        [Fact]
        public void GenerateCookie_IsSensitiveToTimestampAndAddress()
        {
            var crypto = new HandshakeCrypto(new byte[HandshakeCrypto.SecretSize]);
            var c1 = crypto.GenerateCookie(1.0, "a");
            var c2 = crypto.GenerateCookie(2.0, "a");
            var c3 = crypto.GenerateCookie(1.0, "b");
            Assert.NotEqual(c1, c2);
            Assert.NotEqual(c1, c3);
        }

        [Fact]
        public void VerifyCookie_RoundTrips()
        {
            var crypto = new HandshakeCrypto(new byte[HandshakeCrypto.SecretSize]);
            var cookie = crypto.GenerateCookie(99.5, "host:1234");
            Assert.True(crypto.VerifyCookie(99.5, "host:1234", cookie));
            Assert.False(crypto.VerifyCookie(99.5, "host:9999", cookie));
            Assert.False(crypto.VerifyCookie(11.5, "host:1234", cookie));
        }

        [Fact]
        public void GenerateCookie_MatchesIndependentHmacSha1()
        {
            // Validates the exact input byte layout: timestamp(8 LE) || addr(UTF8, <=64).
            var secret = new byte[HandshakeCrypto.SecretSize];
            for (int i = 0; i < secret.Length; i++) secret[i] = (byte)(i * 7 + 3);
            var crypto = new HandshakeCrypto(secret);

            double ts = 4242.25;
            const string addr = "192.168.1.20:27015";

            var actual = crypto.GenerateCookie(ts, addr);

            int addrBytes = Math.Min(Encoding.UTF8.GetByteCount(addr), 64);
            var expectedInput = new byte[8 + addrBytes];
            BitConverter.GetBytes(ts).CopyTo(expectedInput, 0);
            Encoding.UTF8.GetBytes(addr, 0, addr.Length, expectedInput, 8);
            using var hmac = new HMACSHA1(secret);
            var expected = hmac.ComputeHash(expectedInput);

            Assert.Equal(expected, actual);
        }
    }
}
