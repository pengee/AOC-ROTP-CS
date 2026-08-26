using Aoc.Protocol.Handshake;
using Aoc.Protocol.Wire;
using System.Numerics;

namespace Aoc.Protocol.Tests
{
    public class HandshakePacketTests
    {
        private static HandshakePacket MakeTemplate() => new()
        {
            MagicHeader = 0x12345678,
            SessionId = 2,
            ClientId = 5,
            MinVersion = 3,
            CurVersion = 4,
            NetworkVersion = 0x00AABBC, // arbitrary
            NetworkFeatures = 0xABCD,
        };

        private static byte[] MakeCookie()
        {
            byte[] cookie = new byte[HandshakePacket.CookieSize];
            for (int i = 0; i < cookie.Length; i++)
            {
                cookie[i] = (byte) (i + 1);
            }
            return cookie;
        }

        [Fact]
        public void BuildChallengeParsesBackHeaderAndCookie()
        {
            HandshakePacket packet = MakeTemplate();
            byte[] cookie = MakeCookie();
            byte[] bytes = HandshakeBuilder.Build(packet, HandshakePacketType.Challenge, 1, 1, 1.5, cookie, null, 28);

            Assert.True(HandshakePacket.TryParse(bytes, out HandshakePacket parsed));
            Assert.True(parsed.IsHandshake);
            Assert.Equal(HandshakePacketType.Challenge, (HandshakePacketType)parsed.PacketType);
            Assert.Equal(0x12345678u, parsed.MagicHeader);
            Assert.Equal((byte) 2, parsed.SessionId);
            Assert.Equal((byte) 5, parsed.ClientId);
            Assert.Equal((byte) 1, parsed.SecretId);
            Assert.Equal(1.5, parsed.Timestamp);
            Assert.Equal(0x00AABBCu, parsed.NetworkVersion);
            Assert.Equal((ushort) 0xABCD, parsed.NetworkFeatures);
            Assert.False(parsed.HasCustomExt);
            Assert.Equal(cookie, parsed.Cookie);
        }

        [Fact]
        public void BuildChallengeWithExtPreservesCookieNoMarkerOnWire()
        {
            // The server's Challenge extension block (generated) replaces the client's
            // marker+zeros with random data, so a parsed server packet must NOT show
            // HasCustomExt even though ext bytes are present.
            HandshakePacket packet = MakeTemplate();
            byte[] cookie = MakeCookie();
            byte[] character = new byte[16];
            byte[] token = new byte[16];
        
            for (int i = 0; i < 16; i++)
            {
                character[i] = (byte)(i + 0x10); token[i] = (byte)(i + 0x20);
            }
        
            IntrepidHandshakeData data = new IntrepidHandshakeData();
            data.Generate(character, token, new Vector3(-777664.5f, 616578.7f, 15952.0f));

            byte[] bytes = HandshakeBuilder.Build(packet, HandshakePacketType.Challenge, 2, 1, 2.0, cookie, data, 15);

            Assert.True(HandshakePacket.TryParse(bytes, out HandshakePacket parsed));
            Assert.Equal(HandshakePacketType.Challenge, (HandshakePacketType)parsed.PacketType);
            Assert.False(parsed.HasCustomExt);
            Assert.Equal(cookie, parsed.Cookie);
        }

        [Fact]
        public void ParseClientInitialWithCustomExt()
        {
            // Hand-craft a client-style Initial: standard header + cookie + marker +
            // 16 zeros + CharID(16) + 16 zeros + Token(16) + trailing pad.
            HandshakePacket packet = MakeTemplate();
            byte[] cookie = MakeCookie();
            byte[] character = new byte[16];
            byte[] token = new byte[16];
            for (int i = 0; i < 16; i++)
            {
                character[i] = (byte)(0xA0 + i); token[i] = (byte)(0xB0 + i);
            }

            Ue5BitWriter writer = new Ue5BitWriter(512);
        
            writer.WriteBits(packet.MagicHeader, 32);
            writer.WriteBits(packet.SessionId, 2);
            writer.WriteBits(packet.ClientId, 3);
            writer.WriteBits(1, 1); // handshake bit
            writer.WriteBits(0, 1); // restart bit
            writer.WriteBits(packet.MinVersion, 8);
            writer.WriteBits(packet.CurVersion, 8);
            writer.WriteBits((byte) HandshakePacketType.Initial, 8);
            writer.WriteBits(0, 8); // sent count
            writer.WriteBits(packet.NetworkVersion, 32);
            writer.WriteBits(packet.NetworkFeatures, 16);
            writer.WriteBits(1, 1); // secret id
            writer.WriteBits(BitConverter.DoubleToUInt64Bits(3.25), 64);
        
            for (int i = 0; i < HandshakePacket.CookieSize; i++)
            {
                writer.WriteBits(cookie[i], 8);
            }

            // custom ext (client format)
            ReadOnlySpan<byte> marker = stackalloc byte[] { 0x7f, 0x7f, 0x7f, 0x7f, 0xff, 0x7f };
            foreach (byte b in marker)
            {
                writer.WriteBits(b, 8);
            }

            // zeros
            for (int i = 0; i < 16; i++)
            {
                writer.WriteBits(0, 8);
            }

            // CharID
            foreach (byte b in character)
            {
                writer.WriteBits(b, 8);
            }

            // zeros
            for (int i = 0; i < 16; i++)
            {
                writer.WriteBits(0, 8);
            }

            // Token
            foreach (byte b in token)
            {
                writer.WriteBits(b, 8);
            }

            // trailing pad
            for (int i = 0; i < 11; i++)
            {
                writer.WriteBits(0x55, 8);
            }

            writer.AddTermination();
            byte[] bytes = writer.ToArray();

            Assert.True(HandshakePacket.TryParse(bytes, out HandshakePacket parsed));
            Assert.True(parsed.IsHandshake);
            Assert.Equal(HandshakePacketType.Initial, (HandshakePacketType) parsed.PacketType);
            Assert.True(parsed.HasCustomExt);
            Assert.Equal(Ue5Primitives.GuidToHex(character), parsed.CharId);
            Assert.Equal(Ue5Primitives.GuidToHex(token), parsed.Token);
            Assert.Equal(character, parsed.CharIdRaw);
            Assert.Equal(token, parsed.TokenRaw);
        }

        [Fact]
        public void ParseNonHandshakePacketReturnsIsHandshakeFalse()
        {
            // A game-data packet: handshake bit = 0.
            Ue5BitWriter writer = new Ue5BitWriter(64);
            writer.WriteBits(0xDEADBEEF, 32);
            writer.WriteBits(1, 2);   // session
            writer.WriteBits(4, 3);   // client
            writer.WriteBits(0, 1);   // handshake bit = 0
        
            // pad so raw length >= 10 bytes
            for (int i = 0; i < 42; i++)
            {
                writer.WriteBits(0, 8);
            }
            writer.AddTermination();
            byte[] bytes = writer.ToArray();

            Assert.True(HandshakePacket.TryParse(bytes, out var parsed));
            Assert.False(parsed.IsHandshake);
        }
    }
}
