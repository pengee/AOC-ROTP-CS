using Aoc.Services.Auth;
using System.Text.Json;
using System;
using IcsAuth;
using Xunit;

namespace Aoc.Services.Tests.Auth
{
    /// <summary>
    /// Tests for AuthEmulator: JWT generation (HS256, lifetime), auth begin reply, Steam reply, and RandomHex.
    /// </summary>
    public sealed class AuthEmulatorTests
    {
        /// <summary>
        /// Helper that decodes a base64url-encoded string to UTF-8 text by converting URL-safe characters
        /// back to standard base64 and padding to a multiple of 4.
        /// </summary>
        /// <param name="decodeString">The base64url-encoded input string.</param>
        /// <returns>The decoded UTF-8 string.</returns>
        private static string B64UrlDecode(string decodeString)
        {
            string cleanedString = decodeString.Replace('-', '+').Replace('_', '/');
            while (cleanedString.Length % 4 != 0) cleanedString += "=";
            return System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(cleanedString));
        }

        /// <summary>
        /// Verifies that GenerateJwt produces a valid three-part HS256 JWT with alg=HS256 and typ=JWT in the header.
        /// </summary>
        [Fact]
        public void GenerateJwt_IsThreePart_Hs256()
        {
            AuthEmulator emulator = new AuthEmulator();
            string jwt = emulator.GenerateJwt("auth");
            string[] parts = jwt.Split('.');
            Assert.Equal(3, parts.Length);

            using JsonDocument header = JsonDocument.Parse(B64UrlDecode(parts[0]));
            Assert.Equal("HS256", header.RootElement.GetProperty("alg").GetString());
            Assert.Equal("JWT", header.RootElement.GetProperty("typ").GetString());
        }

        /// <summary>
        /// Verifies that the JWT payload's exp - iat equals JwtLifetimeSeconds (the configured token lifetime).
        /// </summary>
        [Fact]
        public void GenerateJwt_ExpMinusIat_EqualsLifetime()
        {
            AuthEmulator emulator = new AuthEmulator();
            string jwt = emulator.GenerateJwt("auth");
            string[] parts = jwt.Split('.');
            string decoded = B64UrlDecode(parts[1]);
            using JsonDocument payload = JsonDocument.Parse(decoded);
            long exp = payload.RootElement.GetProperty("exp").GetInt64();
            long iat = payload.RootElement.GetProperty("iat").GetInt64();
            Assert.Equal(AuthEmulator.JwtLifetimeSeconds, exp - iat);
        }

        /// <summary>
        /// Verifies that BuildAuthBeginReply returns success with a non-empty auth token and an "emu" tag.
        /// </summary>
        [Fact]
        public void BuildAuthBeginReply_Success_WithEmuTag()
        {
            AuthEmulator emulator = new AuthEmulator();
            UnaryAuthBeginReply reply = emulator.BuildAuthBeginReply();
            Assert.Equal(AuthResultCode.Success, reply.ResultCode);
            Assert.False(string.IsNullOrEmpty(reply.AuthToken));
            Assert.True(reply.SystemData.Tags.ContainsKey("emu"));
            Assert.Equal("true", reply.SystemData.Tags["emu"]);
        }

        /// <summary>
        /// Verifies that BuildSteamReply returns success with non-empty auth and oauth auth tokens.
        /// </summary>
        [Fact]
        public void BuildSteamReply_Success_WithTokens()
        {
            AuthEmulator emulator = new AuthEmulator();
            UnaryAuthBeginSteamReply reply = emulator.BuildSteamReply();
            Assert.Equal(AuthResultCode.Success, reply.ResultCode);
            Assert.False(string.IsNullOrEmpty(reply.AuthToken));
            Assert.False(string.IsNullOrEmpty(reply.OauthAuthToken));
        }

        /// <summary>
        /// Verifies that RandomHex produces a string of the exact requested length containing only hex characters.
        /// </summary>
        [Fact]
        public void RandomHex_LengthAndChars()
        {
            AuthEmulator emulator = new AuthEmulator();
            string randomHex = emulator.RandomHex(32);
            Assert.Equal(32, randomHex.Length);
            Assert.All(randomHex, c => Assert.Contains(c, "0123456789abcdef"));
        }
    }
}
