// Phase A — tests for the UE5 StatelessConnect handshake and game-packet framing.

using GameServerNs = Aoc.GameServer.Net.GameServer;
using System.Security.Cryptography;
using Aoc.Protocol.Handshake;
using Aoc.GameServer.Wire;
using Aoc.GameServer.Net;
using System.Numerics;
using System.Net;
using Xunit;

namespace Aoc.GameServer.Tests
{
    public class GameServerHandshakeTests
    {
        private static HandshakePacket MakeTemplate(bool withExt)
        {
            HandshakePacket packet = new HandshakePacket
            {
                MagicHeader = GamePacketConstants.MagicHeader,
                SessionId = 1,
                ClientId = 2,
                MinVersion = 3,
                CurVersion = 4,
                NetworkVersion = GamePacketConstants.NetworkVersion,
                NetworkFeatures = 0,
            };
        
            if (withExt)
            {
                packet.HasCustomExt = true;
                for (int i = 0; i < 16; i++)
                {
                    packet.CharIdRaw[i] = (byte)(i + 1); packet.TokenRaw[i] = (byte)(0x10 + i);
                }
            }
        
            return packet;
        }

        [Fact]
        public void InitialProducesChallenge()
        {
            GameServerNs server = new GameServerNs();
            IPEndPoint remote = new IPEndPoint(IPAddress.Loopback, 12345);

            byte[] cookie = new byte[20];
            RandomNumberGenerator.Fill(cookie);
            IntrepidHandshakeData data = new IntrepidHandshakeData();
            data.Generate(MakeTemplate(true).CharIdRaw, MakeTemplate(true).TokenRaw, new Vector3(1, 2, 3));
        
            // The real client's Initial carries the Intrepid marker prefix; the parser
            // keys on it to set HasCustomExt. Our Generate() layout omits the marker.
            byte[] marker = [0x7f, 0x7f, 0x7f, 0x7f, 0xff, 0x7f];

            for (int i = 0; i < 6; i++)
            {
                data.Data[i] = marker[i];
            }

            byte[] initial = HandshakeBuilder.Build(MakeTemplate(true), HandshakePacketType.Initial, 1, 1, 1234.5, cookie, data, 28);

            byte[]? challenge = server.ProcessDatagram(initial, remote);
            Assert.NotNull(challenge);
            Assert.True(HandshakePacket.TryParse(challenge!, out HandshakePacket packet));
            Assert.Equal((byte) HandshakePacketType.Challenge, packet.PacketType);
        }

        [Fact]
        public void InitialChallengeResponseCompletesHandshake()
        {
            GameServerNs server = new GameServerNs();
            IPEndPoint remote = new IPEndPoint(IPAddress.Loopback, 12346);

            byte[] cookie = new byte[20];
            RandomNumberGenerator.Fill(cookie);
            IntrepidHandshakeData data = new IntrepidHandshakeData();
            data.Generate(MakeTemplate(true).CharIdRaw, MakeTemplate(true).TokenRaw, new Vector3());
        
            // The real client's Initial carries the Intrepid marker prefix; the parser
            // keys on it to set HasCustomExt. Our Generate() layout omits the marker.
            byte[] marker = [0x7f, 0x7f, 0x7f, 0x7f, 0xff, 0x7f];
            for (int i = 0; i < 6; i++)
            {
                data.Data[i] = marker[i];
            }

            byte[] initial = HandshakeBuilder.Build(MakeTemplate(true), HandshakePacketType.Initial, 1, 1, 1234.5, cookie, data, 28);

            byte[]? challenge = server.ProcessDatagram(initial, remote);
            Assert.NotNull(challenge);
            Assert.True(HandshakePacket.TryParse(challenge!, out HandshakePacket packet));

            // Client echoes the challenge cookie in its Response.
            HandshakePacket responsePacket = MakeTemplate(true);
            byte[] respCookie = new byte[20];
            Array.Copy(packet.Cookie, respCookie, 20);
            byte[] response = HandshakeBuilder.Build(responsePacket, HandshakePacketType.Response, 2, 1, packet.Timestamp, respCookie, null, 28);

            byte[]? ack = server.ProcessDatagram(response, remote);
            Assert.NotNull(ack);
            Assert.True(HandshakePacket.TryParse(ack!, out var ackPkt));
            Assert.Equal((byte) HandshakePacketType.Ack, ackPkt.PacketType);

            ClientSession session = server.Sessions.First(s => s.ClientKey == remote.ToString());
            Assert.Equal(ClientPhase.HandshakeComplete, session.Phase);
            Assert.True(session.HasCustomExt);
            Assert.Equal("127.0.0.1:12346", session.ClientKey);
        }

        [Fact]
        public void WrongCookieResponseIsIgnored()
        {
            GameServerNs server = new GameServerNs();
            IPEndPoint remote = new IPEndPoint(IPAddress.Loopback, 12347);

            byte[] cookie = new byte[20];
            RandomNumberGenerator.Fill(cookie);
            byte[] initial = HandshakeBuilder.Build(MakeTemplate(true), HandshakePacketType.Initial, 1, 1, 1.0, cookie, null, 28);
            server.ProcessDatagram(initial, remote);

            HandshakePacket responsePacket = MakeTemplate(true);
            byte[] bad = new byte[20];
            RandomNumberGenerator.Fill(bad);
            byte[] response = HandshakeBuilder.Build(responsePacket, HandshakePacketType.Response, 2, 1, 1.0, bad, null, 28);

            byte[]? ack = server.ProcessDatagram(response, remote);
            Assert.Null(ack);
        }

        [Fact]
        public void GameDataAfterHandshakeFiresCallback()
        {
            GameServerNs server = new GameServerNs();
            IPEndPoint remote = new IPEndPoint(IPAddress.Loopback, 12348);

            byte[] cookie = new byte[20];
            RandomNumberGenerator.Fill(cookie);
            byte[] initial = HandshakeBuilder.Build(MakeTemplate(true), HandshakePacketType.Initial, 1, 1, 1.0, cookie, null, 28);
            byte[]? challenge = server.ProcessDatagram(initial, remote);
            Assert.True(HandshakePacket.TryParse(challenge!, out HandshakePacket packet));
            byte[] respCookie = new byte[20];
            Array.Copy(packet.Cookie, respCookie, 20);
            byte[] response = HandshakeBuilder.Build(MakeTemplate(true), HandshakePacketType.Response, 2, 1, packet.Timestamp, respCookie, null, 28);
            server.ProcessDatagram(response, remote);

            ClientSession session = server.Sessions.First(s => s.ClientKey == remote.ToString());

            bool fired = false;
            server.GameData = (s, p) => { fired = true; Assert.Equal(session.SessionId, p.SessionId); };
            session.CustomFieldCaptured = true;
            session.CustomField = [9, 9, 9, 9, 9, 9];

            GamePacketBuilder builder = new GamePacketBuilder();
            builder.WriteServerPrefix(session, handshake: false, [0x12345678]);
            builder.WritePacketInfo(true, 1023, false);
            builder.Writer.WriteBits(0x5A, 8);
            byte[] bytes = builder.Finish();

            server.ProcessDatagram(bytes, remote);
        
            Assert.True(fired);
            Assert.Equal(1u, session.PacketReceiveCount);
        }
    }

    public class GamePacketFramingTests
    {
        [Fact]
        public void Server_Packet_RoundTrips()
        {
            ClientSession session = new ClientSession
            {
                MagicHeader = GamePacketConstants.MagicHeader,
                SessionId = 3,
                ClientId = 4,
                OutSeq = 100,
                InAckSeq = 50,
                CustomFieldCaptured = true
            };

            for (int i = 0; i < 6; i++)
            {
                session.CustomField[i] = (byte) (i + 1);
            }

            GamePacketBuilder builder = new GamePacketBuilder();
            builder.WriteServerPrefix(session, handshake: false, [0xAAAAAA]);
            builder.WritePacketInfo(true, 1023, false);
            builder.Writer.WriteBits(0xAB, 8);
        
            byte[] bytes = builder.Finish();

            Assert.True(GamePacketParser.TryParse(bytes, out GamePacketParser packetParser, GamePacketConstants.ScCustomFieldBits));
            Assert.False(packetParser.IsHandshake);
            Assert.Equal(3, packetParser.SessionId);
            Assert.Equal(4, packetParser.ClientId);
            Assert.Equal(100, packetParser.Seq);
            Assert.Equal(50, packetParser.AckedSeq);
            Assert.Equal(0xAAAAAAu, packetParser.HistoryWords[0]);
            Assert.Equal(1023u, packetParser.Jitter);
            Assert.True(packetParser.HasPktInfo);
            // S>C custom field is 6 bytes (48 bits), echoing the captured 6-byte value
            // byte-for-byte (no zero-padding — the real client parses 6 bytes).
            Assert.Equal(new byte[] { 1, 2, 3, 4, 5, 6 }, packetParser.CustomField);
        }
    }
}
