using System.Collections.Generic;
using Aoc.Services.Tether;
using System.Net.Sockets;
using Aoc.Tether.Wire;
using System.Net;
using System;
using Aoc.Services;
using Xunit;

namespace Aoc.Tether.Tests
{
    /// <summary>
    /// Mock implementation of ITetherSender that captures every datagram sent,
    /// enabling protocol assertions without requiring a real socket connection.
    /// </summary>
    internal sealed class FakeSender : ITetherSender
    {
        /// <summary>
        /// All datagrams sent through this FakeSender, recorded as (destination peer, raw bytes) tuples.
        /// </summary>
        public readonly List<(IPEndPoint Peer, byte[] Bytes)> Sent = [];

        /// <summary>
        /// Records a datagram by appending the peer destination and raw byte payload to Sent.
        /// </summary>
        /// <param name="peer">The intended destination IPEndPoint</param>
        /// <param name="datagram">The raw datagram bytes to record</param>
        public void Send(IPEndPoint peer, ReadOnlyMemory<byte> datagram) => Sent.Add((peer, datagram.ToArray()));
    }

    /// <summary>
    /// Static utility methods for constructing and decoding tether protocol test data.
    /// Mirrors the wire format used by TetherHeader, TetherMessage, and Connect payloads.
    /// </summary>
    internal static class TetherTestHelpers
    {
        /// <summary>
        /// Builds a fully encoded TetherHeader byte array with the specified fields.
        /// Timestamp is always set to 0 for test consistency.
        /// </summary>
        /// <param name="id">The message type identifier (Connect, Data, Ack, AskWindow, etc.)</param>
        /// <param name="sessionId">The session ID this header belongs to</param>
        /// <param name="version">Protocol version number</param>
        /// <param name="sequence">The sequence number for this message</param>
        /// <param name="next">The next expected receive sequence number</param>
        /// <param name="length">Optional data length (defaults to 0)</param>
        /// <param name="window">Optional window size (defaults to 64)</param>
        /// <returns>A 40-byte encoded TetherHeader</returns>
        public static byte[] BuildHeader(TetherMsgId id, uint sessionId, byte version, long sequence, long next, ushort length = 0, uint window = 64)
        {
            TetherHeader header = new TetherHeader
            {
                MagicNumber = TetherHeader.BuildMagic(version, id),
                SessionId = sessionId,
                WindowSize = window,
                DataLength = length,
                SequenceNumber = sequence,
                NextExpectedReceiveSequence = next,
                Timestamp = 0,
            };

            byte[] bytes = new byte[TetherHeader.HeaderSize];
            header.Encode(bytes);
            return bytes;
        }

        /// <summary>
        /// Concatenates a header and payload into a single datagram byte array.
        /// </summary>
        /// <param name="header">Encoded 40-byte TetherHeader</param>
        /// <param name="payload">The message payload bytes</param>
        /// <returns>A combined datagram with header followed by payload</returns>
        public static byte[] Datagram(byte[] header, byte[] payload)
        {
            byte[] buffer = new byte[header.Length + payload.Length];
            Array.Copy(header, 0, buffer, 0, header.Length);
            Array.Copy(payload, 0, buffer, header.Length, payload.Length);
            return buffer;
        }

        /// <summary>
        /// Builds the Connect message payload: two big-endian int32 length fields
        /// followed by their respective ASCII-encoded strings (address and process ID).
        /// Matches the C++ Connect payload format.
        /// </summary>
        /// <param name="address">The client network address (e.g., "127.0.0.1:5000")</param>
        /// <param name="pid">The launcher process identifier</param>
        /// <returns>The encoded Connect payload bytes</returns>
        public static byte[] ConnectPayload(string address, string pid)
        {
            List<byte> bytes = [];
            EncodeInt32(bytes, address.Length);
            bytes.AddRange(System.Text.Encoding.ASCII.GetBytes(address));
            EncodeInt32(bytes, pid.Length);
            bytes.AddRange(System.Text.Encoding.ASCII.GetBytes(pid));
            return bytes.ToArray();
        }

        /// <summary>
        /// Encodes an int32 as big-endian bytes (matches C++ r32/w32 on the Connect payload length fields).
        /// </summary>
        /// <param name="bytes">The list to append the 4 bytes to</param>
        /// <param name="vary">The integer value to encode</param>
        private static void EncodeInt32(List<byte> bytes, int vary)
        {
            bytes.Add((byte)(vary >> 24));
            bytes.Add((byte) (vary >> 16));
            bytes.Add((byte)(vary >> 8));
            bytes.Add((byte) vary);
        }

        /// <summary>
        /// Decodes a 40-byte header array back into a TetherHeader struct.
        /// </summary>
        /// <param name="headerBytes">Raw 40-byte encoded header</param>
        /// <returns>The decoded TetherHeader</returns>
        public static TetherHeader DecodeHeader(byte[] headerBytes) => TetherHeader.Decode(headerBytes);

        /// <summary>
        /// Decodes a full message byte array by stripping the 40-byte header and passing
        /// the remaining bytes to TetherMessage.Decode as a span.
        /// </summary>
        /// <param name="messageBytes">A complete datagram (header + payload)</param>
        /// <returns>The decoded TetherMessage from the payload portion</returns>
        public static TetherMessage ParseMessage(byte[] messageBytes) => TetherMessage.Decode(new ReadOnlySpan<byte>(messageBytes, TetherHeader.HeaderSize, messageBytes.Length - TetherHeader.HeaderSize));
    }

    /// <summary>
    /// Tests for TetherHeader encoding, decoding, magic number construction, and validation.
    /// </summary>
    public sealed class TetherHeaderTests
    {
        /// <summary>
        /// Verifies that a TetherHeader with all fields set can be encoded to bytes and
        /// decoded back with every field preserved identically.
        /// </summary>
        [Fact]
        public void EncodeDecodeRoundTripPreservesAllFields()
        {
            TetherHeader header = new TetherHeader
            {
                MagicNumber = TetherHeader.BuildMagic(2, TetherMsgId.Data),
                SessionId = 0xDEADBEEF,
                WindowSize = 64,
                FragmentNumber = 3,
                DataLength = 1234,
                SequenceNumber = 99,
                NextExpectedReceiveSequence = 100,
                Timestamp = 1717000000123,
            };

            byte[] bytes = new byte[TetherHeader.HeaderSize];
            header.Encode(bytes);

            TetherHeader decode = TetherHeader.Decode(bytes);

            Assert.Equal(header.MagicNumber, decode.MagicNumber);
            Assert.Equal(header.SessionId, decode.SessionId);
            Assert.Equal(header.WindowSize, decode.WindowSize);
            Assert.Equal(header.FragmentNumber, decode.FragmentNumber);
            Assert.Equal(header.DataLength, decode.DataLength);
            Assert.Equal(header.SequenceNumber, decode.SequenceNumber);
            Assert.Equal(header.NextExpectedReceiveSequence, decode.NextExpectedReceiveSequence);
            Assert.Equal(header.Timestamp, decode.Timestamp);
        }

        /// <summary>
        /// Verifies that BuildMagic packs version and MsgId into the magic number,
        /// that the parsed Version/MsgId properties extract correctly, and that
        /// an invalid magic number (wrong APP_NUMBER) causes IsValid to return false.
        /// </summary>
        [Fact]
        public void MagicCarriesVersionAndMsgIdAndValidates()
        {
            uint magic = TetherHeader.BuildMagic(2, TetherMsgId.Connect);
            TetherHeader header = new TetherHeader { MagicNumber = magic };
            Assert.Equal((byte) 2, header.Version);
            Assert.Equal(TetherMsgId.Connect, header.MsgId);
            Assert.True(header.IsValid);

            // 0x0000_0005 has APP_NUMBER=0 instead of the expected 0xA55A, so it fails validation.
            TetherHeader badHeader = new TetherHeader { MagicNumber = 0x0000_0005 };
            Assert.False(badHeader.IsValid);
        }

        /// <summary>
        /// Verifies the wire format is big-endian by asserting exact byte values.
        /// Magic 0xA55A0201 should encode as [0xA5, 0x5A, 0x02, 0x01] (APP_NUMBER high 16 bits, then version, then msg ID).
        /// </summary>
        [Fact]
        public void HeaderIsBigEndian()
        {
            TetherHeader header = new TetherHeader { MagicNumber = TetherHeader.BuildMagic(2, TetherMsgId.Data) };
            byte[] bytes = new byte[TetherHeader.HeaderSize];
            header.Encode(bytes);

            // magic is the first 4 bytes, big-endian: 0xA55A0201
            // (APP_NUMBER=42330=0xA55A, ver=2, id=1 — high 16 bits carry APP_NUMBER)
            Assert.Equal(0xA5, bytes[0]);
            Assert.Equal(0x5A, bytes[1]);
            Assert.Equal(0x02, bytes[2]);
            Assert.Equal(0x01, bytes[3]);
        }
    }

    /// <summary>
    /// Tests for varint (Vary) encoding/decoding across edge-case values.
    /// Covers 0, 1, 127 (single-byte threshold), 128 (two-byte threshold),
    /// 300, 16384, and the maximum ulong value.
    /// </summary>
    public sealed class VaryTests
    {
        /// <summary>
        /// Verifies that Varint.Encode followed by Varint.Decode round-trips correctly
        /// for each InlineData value, and that the decode cursor advances exactly to
        /// the buffer length (consuming all encoded bytes).
        /// </summary>
        /// <param name="value">The ulong value to encode and decode</param>
        [Theory]
        [InlineData(0UL)]
        [InlineData(1UL)]
        [InlineData(127UL)]
        [InlineData(128UL)]
        [InlineData(300UL)]
        [InlineData(16384UL)]
        [InlineData(0xFFFFFFFFFFFFFFFFUL)]
        public void VaryRoundTrip(ulong value)
        {
            List<byte> buffer = [];
            Varint.Encode(buffer, value);
            int actual = 0;
            ulong decode = Varint.Decode(buffer.ToArray(), ref actual);
            Assert.Equal(value, decode);
            // actual should equal the number of bytes written — confirms no trailing bytes left unread.
            Assert.Equal(buffer.Count, actual);
        }
    }

    /// <summary>
    /// Tests for TetherMessage serialization — verifies that tags, DataString, and DataBytes
    /// survive an encode/decode round-trip unchanged.
    /// </summary>
    public sealed class TetherMessageTests
    {
        /// <summary>
        /// Verifies that a TetherMessage with tags, a string payload, and byte payload
        /// encodes and decodes with all three fields preserved identically.
        /// </summary>
        [Fact]
        public void EncodeDecodeRoundTripPreservesTagsStringAndBytes()
        {
            TetherMessage message = new TetherMessage
            {
                DataString = "hello",
                DataBytes = [0x01, 0x02, 0xDE, 0xAD],
                Tags =
                {
                    [ProtocolStrings.TetherTagKeys.MessageTypeName] = ProtocolStrings.TetherMessageTypes.TetherRequestOpenSession,
                    [ProtocolStrings.TetherTagKeys.AuthToken] = ProtocolStrings.StubAuthToken
                }
            };

            byte[] bytes = message.Encode();
            TetherMessage decode = TetherMessage.Decode(bytes);

            Assert.Equal(ProtocolStrings.TetherMessageTypes.TetherRequestOpenSession, decode.Tags[ProtocolStrings.TetherTagKeys.MessageTypeName]);
            Assert.Equal(ProtocolStrings.StubAuthToken, decode.Tags[ProtocolStrings.TetherTagKeys.AuthToken]);
            Assert.Equal("hello", decode.DataString);
            Assert.Equal(new byte[] { 0x01, 0x02, 0xDE, 0xAD }, decode.DataBytes);
        }
    }

    /// <summary>
    /// Tests for TetherProtocol — the core ARQ protocol that manages session lifecycle
    /// (connect, open/close session, retransmit, connection info push, echo) using a
    /// FakeSender to capture datagrams without real network I/O.
    /// </summary>
    public sealed class TetherProtocolTests
    {
        /// <summary>Session ID used across all tests in this class.</summary>
        private const uint Session = 0x1234;

        /// <summary>Peer endpoint (loopback:5000) used as the simulated remote.</summary>
        private static readonly IPEndPoint Peer = new(IPAddress.Loopback, 5000);

        /// <summary>
        /// Creates a TetherProtocol instance wired to the given FakeSender with default
        /// ICS endpoint (10.0.0.9:7777).
        /// </summary>
        private static TetherProtocol NewProtocol(FakeSender sender, string icsHost = "10.0.0.9", int icsPort = 7777) => new(new TetherAuthTags(), sender, icsHost, icsPort);

        /// <summary>
        /// Simulates a Connect handshake: sends a Connect datagram to the protocol and
        /// captures the Connect response in the FakeSender.
        /// </summary>
        private static void Connect(FakeSender sender, TetherProtocol proto)
        {
            byte[] header = TetherTestHelpers.BuildHeader(TetherMsgId.Connect, Session, 2, 0, 0);
            byte[] payload = TetherTestHelpers.ConnectPayload("127.0.0.1:5000", ProtocolStrings.LauncherIdTrailer);
            proto.HandlePacket(TetherTestHelpers.Datagram(header, payload), Peer);
        }

        /// <summary>
        /// Verifies that handling a Connect datagram causes the protocol to respond with
        /// a Connect message containing the launcher ID as an ASCII trailer appended after
        /// the header + length field. Also confirms IsConnected transitions to true.
        /// </summary>
        [Fact]
        public void ConnectProducesConnectResponseWithLauncherIdTrailer()
        {
            FakeSender sender = new FakeSender();
            TetherProtocol proto = NewProtocol(sender);
            Connect(sender, proto);

            Assert.True(proto.IsConnected);
            byte[] response = sender.Sent[^1].Bytes;
            TetherHeader header = TetherTestHelpers.DecodeHeader(response);
            Assert.Equal(TetherMsgId.Connect, header.MsgId);
            Assert.Equal(Session, header.SessionId);

            // header (40) + int32BE(15) + "launcher-id-101" (15)
            Assert.Equal(40 + 4 + 15, response.Length);
            string trailer = System.Text.Encoding.ASCII.GetString(response, 44, 15);
            Assert.Equal(ProtocolStrings.LauncherIdTrailer, trailer);
        }

        /// <summary>
        /// Verifies the open-session handshake: when the protocol receives a Data packet
        /// with message_type_name=request_open_session, it responds with 3 packets in order:
        /// 1) Ack for the received message
        /// 2) Data seq=0 echoing the client's request (with auth_token injected)
        /// 3) Data seq=1 with reply_open_session (result=ok, auth_token injected)
        /// </summary>
        [Fact]
        public void OpenSessionSendsTwoPacketsEchoThenReply()
        {
            FakeSender sender = new FakeSender();
            TetherProtocol proto = NewProtocol(sender);
            Connect(sender, proto);
            sender.Sent.Clear();

            TetherMessage req = new TetherMessage
            {
                Tags =
                {
                    [ProtocolStrings.TetherTagKeys.MessageTypeName] = ProtocolStrings.TetherMessageTypes.TetherRequestOpenSession,
                    ["correlation"] = "abc"
                }
            };

            byte[] header = TetherTestHelpers.BuildHeader(TetherMsgId.Data, Session, 2, 7, 0, (ushort)req.Encode().Length);
            proto.HandlePacket(TetherTestHelpers.Datagram(header, req.Encode()), Peer);

            // Ack + two Data packets: seq=0 (echo) then seq=1 (reply_open_session)
            Assert.Equal(3, sender.Sent.Count);
            Assert.Equal(TetherMsgId.Ack, TetherTestHelpers.DecodeHeader(sender.Sent[0].Bytes).MsgId);
            byte[] p0 = sender.Sent[1].Bytes;
            byte[] p1 = sender.Sent[2].Bytes;
            Assert.Equal(TetherMsgId.Data, TetherTestHelpers.DecodeHeader(p0).MsgId);
            Assert.Equal(0L, TetherTestHelpers.DecodeHeader(p0).SequenceNumber);
            Assert.Equal(1L, TetherTestHelpers.DecodeHeader(p1).SequenceNumber);

            TetherMessage m0 = TetherTestHelpers.ParseMessage(p0);
            TetherMessage m1 = TetherTestHelpers.ParseMessage(p1);
        
            // echo keeps client's type
            Assert.Equal(ProtocolStrings.TetherMessageTypes.TetherRequestOpenSession, m0.Tags[ProtocolStrings.TetherTagKeys.MessageTypeName]);
            // echoed correlation tag
            Assert.Equal("abc", m0.Tags["correlation"]);
            Assert.Equal(ProtocolStrings.StubAuthToken, m0.Tags[ProtocolStrings.TetherTagKeys.AuthToken]);

            Assert.Equal(ProtocolStrings.TetherMessageTypes.TetherReplyOpenSession, m1.Tags[ProtocolStrings.TetherTagKeys.MessageTypeName]);
            Assert.Equal("ok", m1.Tags[ProtocolStrings.TetherTagKeys.Result]);
            Assert.Equal(ProtocolStrings.StubAuthToken, m1.Tags[ProtocolStrings.TetherTagKeys.AuthToken]);
        }

        /// <summary>
        /// Verifies the proactive connection_info push behavior: when the client asks for a
        /// sequence number beyond what the server has sent (AskWindow with nextExpected=99),
        /// the protocol responds with a reply_game_client_connection_info Data packet
        /// containing the ICS host, port, and endpoint.
        /// </summary>
        [Fact]
        public void AskWindowBeforeConnectionInfoPushesConnectionInfo()
        {
            FakeSender sender = new FakeSender();
            TetherProtocol proto = NewProtocol(sender, icsHost: "10.0.0.9", icsPort: 7777);
            Connect(sender, proto);

            // open a session so that we have sent packets, but never request connection_info
            TetherMessage req = new TetherMessage
            {
                Tags =
                {
                    [ProtocolStrings.TetherTagKeys.MessageTypeName] = ProtocolStrings.TetherMessageTypes.TetherRequestOpenSession
                }
            };

            proto.HandlePacket(TetherTestHelpers.Datagram(TetherTestHelpers.BuildHeader(TetherMsgId.Data, Session, 2, 7, 0, (ushort)req.Encode().Length), req.Encode()), Peer);
            sender.Sent.Clear();

            // Client asks for a seq beyond what we've sent -> proactive connection_info push
            byte[] ask = TetherTestHelpers.BuildHeader(TetherMsgId.AskWindow, Session, 2, 0, 99);
            proto.HandlePacket(ask, Peer);

            byte[] bytes = sender.Sent[^1].Bytes;
            Assert.Equal(TetherMsgId.Data, TetherTestHelpers.DecodeHeader(bytes).MsgId);
            TetherMessage message = TetherTestHelpers.ParseMessage(bytes);
            Assert.Equal(ProtocolStrings.TetherMessageTypes.TetherReplyConnectionInfo, message.Tags[ProtocolStrings.TetherTagKeys.MessageTypeName]);
            Assert.Equal("10.0.0.9", message.Tags[ProtocolStrings.TetherTagKeys.IcsHost]);
            Assert.Equal("7777", message.Tags[ProtocolStrings.TetherTagKeys.IcsPort]);
            Assert.Equal("10.0.0.9:7777", message.Tags[ProtocolStrings.TetherTagKeys.IcsEndpoint]);
        }

        /// <summary>
        /// Verifies retransmit behavior: when the client asks for a sequence number that
        /// has already been sent (AskWindow with nextExpected=1, which was sent during
        /// open_session), the protocol retransmits that specific packet.
        /// </summary>
        [Fact]
        public void AskWindowForAlreadySentSeqRetransmits()
        {
            FakeSender sender = new FakeSender();
            TetherProtocol proto = NewProtocol(sender);
            Connect(sender, proto);
            TetherMessage req = new TetherMessage
            {
                Tags =
                {
                    [ProtocolStrings.TetherTagKeys.MessageTypeName] = ProtocolStrings.TetherMessageTypes.TetherRequestOpenSession
                }
            };

            proto.HandlePacket(TetherTestHelpers.Datagram(TetherTestHelpers.BuildHeader(TetherMsgId.Data, Session, 2, 7, 0, (ushort)req.Encode().Length), req.Encode()), Peer);
            sender.Sent.Clear();

            // Client asks for seq=1 (already sent during open_session)
            byte[] ask = TetherTestHelpers.BuildHeader(TetherMsgId.AskWindow, Session, 2, 0, 1);
            proto.HandlePacket(ask, Peer);

            byte[] p = sender.Sent[^1].Bytes;
            Assert.Equal(1L, TetherTestHelpers.DecodeHeader(p).SequenceNumber);
            Assert.Equal(ProtocolStrings.TetherMessageTypes.TetherReplyOpenSession, TetherTestHelpers.ParseMessage(p).Tags[ProtocolStrings.TetherTagKeys.MessageTypeName]);
        }

        /// <summary>
        /// Verifies that a direct request_game_client_connection_info Data packet elicits
        /// a reply with the correct message type, correlation tag, ICS endpoint, and connection port.
        /// </summary>
        [Fact]
        public void ConnectionInfoRequestReturnsIcsEndpoint()
        {
            FakeSender sender = new FakeSender();
            TetherProtocol proto = NewProtocol(sender, icsHost: "10.0.0.9", icsPort: 7777);
            Connect(sender, proto);
            sender.Sent.Clear();

            TetherMessage req = new TetherMessage
            {
                Tags =
                {
                    [ProtocolStrings.TetherTagKeys.MessageTypeName] = ProtocolStrings.TetherMessageTypes.TetherRequestConnectionInfo,
                    ["correlation"] = "test123"
                }
            };

            proto.HandlePacket(TetherTestHelpers.Datagram(TetherTestHelpers.BuildHeader(TetherMsgId.Data, Session, 2, 8, 0, (ushort)req.Encode().Length), req.Encode()), Peer);

            TetherMessage message = TetherTestHelpers.ParseMessage(sender.Sent[^1].Bytes);
            Assert.Equal(ProtocolStrings.TetherMessageTypes.TetherReplyConnectionInfo, message.Tags[ProtocolStrings.TetherTagKeys.MessageTypeName]);
            Assert.Equal("test123", message.Tags["correlation"]);
            Assert.Equal("10.0.0.9:7777", message.Tags[ProtocolStrings.TetherTagKeys.IcsEndpoint]);
            Assert.Equal("7777", message.Tags[ProtocolStrings.TetherTagKeys.ConnectionPort]);
        }

        /// <summary>
        /// Verifies that request_close_session causes the protocol to respond with a
        /// reply_close_session and transition IsConnected to false.
        /// </summary>
        [Fact]
        public void CloseSessionRepliesAndDisconnects()
        {
            FakeSender sender = new FakeSender();
            TetherProtocol proto = NewProtocol(sender);
            Connect(sender, proto);
            sender.Sent.Clear();

            TetherMessage req = new TetherMessage
            {
                Tags =
                {
                    [ProtocolStrings.TetherTagKeys.MessageTypeName] = ProtocolStrings.TetherMessageTypes.TetherRequestCloseSession
                }
            };

            proto.HandlePacket(TetherTestHelpers.Datagram(TetherTestHelpers.BuildHeader(TetherMsgId.Data, Session, 2, 9, 0, (ushort)req.Encode().Length), req.Encode()), Peer);

            Assert.False(proto.IsConnected);
            TetherMessage message = TetherTestHelpers.ParseMessage(sender.Sent[^1].Bytes);
            Assert.Equal(ProtocolStrings.TetherMessageTypes.TetherReplyCloseSession, message.Tags[ProtocolStrings.TetherTagKeys.MessageTypeName]);
        }

        /// <summary>
        /// Verifies echo behavior: request_echo is replied with reply_echo, the DataString
        /// is preserved, and all custom tags from the request are mirrored in the response.
        /// </summary>
        [Fact]
        public void EchoRepliesWithMirroredTags()
        {
            FakeSender sender = new FakeSender();
            TetherProtocol proto = NewProtocol(sender);
            Connect(sender, proto);
            sender.Sent.Clear();

            TetherMessage req = new TetherMessage
            {
                DataString = "ping",
                Tags =
                {
                    [ProtocolStrings.TetherTagKeys.MessageTypeName] = ProtocolStrings.TetherMessageTypes.TetherRequestEcho,
                    ["hello"] = "world"
                }
            };

            proto.HandlePacket(TetherTestHelpers.Datagram(TetherTestHelpers.BuildHeader(TetherMsgId.Data, Session, 2, 10, 0, (ushort)req.Encode().Length), req.Encode()), Peer);

            TetherMessage message = TetherTestHelpers.ParseMessage(sender.Sent[^1].Bytes);
            Assert.Equal(ProtocolStrings.TetherMessageTypes.TetherReplyEcho, message.Tags[ProtocolStrings.TetherTagKeys.MessageTypeName]);
            Assert.Equal("world", message.Tags["hello"]);
            Assert.Equal("ping", message.DataString);
        }
    }

    /// <summary>
    /// Integration test that uses a real UDP socket to verify the UdpTetherServer can
    /// bind, receive a Connect datagram, and respond with the correct format.
    /// </summary>
    public sealed class UdpTetherServerIntegrationTests
    {
        /// <summary>
        /// Full round-trip over a real UDP socket: starts UdpTetherServer on a random port
        /// (port 0), sends a Connect datagram from a UdpClient, receives the response, and
        /// asserts the response has the correct length, message type, and launcher ID trailer.
        /// </summary>
        [Fact]
        public void BindAndConnectRoundTripOverRealSocket()
        {
            using UdpTetherServer server = new UdpTetherServer(new TetherAuthTags(), 0, "127.0.0.1", 5000);
            server.Start();
            int port = server.Port;
            Assert.True(port > 0);

            try
            {
                using UdpClient client = new UdpClient(0, AddressFamily.InterNetwork);
                client.Client.ReceiveTimeout = 2000;
                IPEndPoint endPoint = new IPEndPoint(IPAddress.Loopback, port);

                byte[] header = TetherTestHelpers.BuildHeader(TetherMsgId.Connect, 0x99, 2, 0, 0);
                byte[] payload = TetherTestHelpers.ConnectPayload("127.0.0.1:1234", ProtocolStrings.LauncherIdTrailer);
                byte[] datagram = TetherTestHelpers.Datagram(header, payload);
                client.Send(datagram, datagram.Length, endPoint);

                IPEndPoint receiverEndPoint = new IPEndPoint(IPAddress.Loopback, 0);
                byte[] bytes = client.Receive(ref receiverEndPoint);

                Assert.Equal(40 + 4 + 15, bytes.Length);
                Assert.Equal(TetherMsgId.Connect, TetherHeader.Decode(bytes).MsgId);
                Assert.Equal(ProtocolStrings.LauncherIdTrailer, System.Text.Encoding.ASCII.GetString(bytes, 44, 15));
            }
            finally
            {
                server.Stop();
            }
        }
    }
}
