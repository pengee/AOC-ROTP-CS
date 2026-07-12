using System.Collections.Generic;
using Aoc.Services.Tether;
using System.Net.Sockets;
using Aoc.Tether.Wire;
using System.Net;
using System;
using Xunit;

namespace Aoc.Tether.Tests;

// Records every datagram the protocol produces, so handlers can be asserted without a socket.
internal sealed class FakeSender : ITetherSender
{
    public readonly List<(IPEndPoint Peer, byte[] Bytes)> Sent = [];
    
    public void Send(IPEndPoint peer, ReadOnlyMemory<byte> datagram) => Sent.Add((peer, datagram.ToArray()));
}

internal static class TetherTestHelpers
{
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

    public static byte[] Datagram(byte[] header, byte[] payload)
    {
        byte[] buffer = new byte[header.Length + payload.Length];
        Array.Copy(header, 0, buffer, 0, header.Length);
        Array.Copy(payload, 0, buffer, header.Length, payload.Length);
        return buffer;
    }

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
    /// big-endian int32 (matches C++ r32/w32 on the Connect payload length fields)
    /// </summary>
    /// <param name="bytes"></param>
    /// <param name="vary"></param>
    private static void EncodeInt32(List<byte> bytes, int vary)
    {
        bytes.Add((byte)(vary >> 24));
        bytes.Add((byte) (vary >> 16));
        bytes.Add((byte)(vary >> 8));
        bytes.Add((byte) vary);
    }

    public static TetherHeader DecodeHeader(byte[] headerBytes) => TetherHeader.Decode(headerBytes);
    public static TetherMessage ParseMessage(byte[] messageBytes) => TetherMessage.Decode(new ReadOnlySpan<byte>(messageBytes, TetherHeader.HeaderSize, messageBytes.Length - TetherHeader.HeaderSize));
}

public sealed class TetherHeaderTests
{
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

    [Fact]
    public void MagicCarriesVersionAndMsgIdAndValidates()
    {
        uint magic = TetherHeader.BuildMagic(2, TetherMsgId.Connect);
        TetherHeader header = new TetherHeader { MagicNumber = magic };
        Assert.Equal((byte) 2, header.Version);
        Assert.Equal(TetherMsgId.Connect, header.MsgId);
        Assert.True(header.IsValid);

        TetherHeader badHeader = new TetherHeader { MagicNumber = 0x0000_0005 };
        Assert.False(badHeader.IsValid);
    }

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

public sealed class VaryTests
{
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
        Assert.Equal(buffer.Count, actual);
    }
}

public sealed class TetherMessageTests
{
    [Fact]
    public void EncodeDecodeRoundTripPreservesTagsStringAndBytes()
    {
        TetherMessage message = new TetherMessage
        {
            DataString = "hello",
            DataBytes = new byte[] { 0x01, 0x02, 0xDE, 0xAD },
            Tags =
            {
                ["message_type_name"] = "request_open_session",
                ["auth_token"] = "emulator-ics-token-deadbeef"
            }
        };

        byte[] bytes = message.Encode();
        TetherMessage decode = TetherMessage.Decode(bytes);

        Assert.Equal("request_open_session", decode.Tags["message_type_name"]);
        Assert.Equal("emulator-ics-token-deadbeef", decode.Tags["auth_token"]);
        Assert.Equal("hello", decode.DataString);
        Assert.Equal(new byte[] { 0x01, 0x02, 0xDE, 0xAD }, decode.DataBytes);
    }
}

public sealed class TetherProtocolTests
{
    private const uint Session = 0x1234;
    private static readonly IPEndPoint Peer = new(IPAddress.Loopback, 5000);

    private static TetherProtocol NewProtocol(FakeSender sender, string icsHost = "10.0.0.9", int icsPort = 7777) => new(new TetherAuthTags(), sender, icsHost, icsPort);

    private static void Connect(FakeSender sender, TetherProtocol proto)
    {
        byte[] header = TetherTestHelpers.BuildHeader(TetherMsgId.Connect, Session, 2, 0, 0);
        byte[] payload = TetherTestHelpers.ConnectPayload("127.0.0.1:5000", "launcher-id-101");
        proto.HandlePacket(TetherTestHelpers.Datagram(header, payload), Peer);
    }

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
        Assert.Equal("launcher-id-101", trailer);
    }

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
                ["message_type_name"] = "request_open_session",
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
        Assert.Equal("request_open_session", m0.Tags["message_type_name"]); // echo keeps client's type
        Assert.Equal("abc", m0.Tags["correlation"]);                        // echoed correlation tag
        Assert.Equal("emulator-ics-token-deadbeef", m0.Tags["auth_token"]);

        Assert.Equal("reply_open_session", m1.Tags["message_type_name"]);
        Assert.Equal("ok", m1.Tags["result"]);
        Assert.Equal("emulator-ics-token-deadbeef", m1.Tags["auth_token"]);
    }

    [Fact]
    public void AskWindowBeforeConnectionInfoPushesConnectionInfo()
    {
        FakeSender sender = new FakeSender();
        TetherProtocol proto = NewProtocol(sender, icsHost: "10.0.0.9", icsPort: 7777);
        Connect(sender, proto);
        
        // open a session so we have sent packets, but never request connection_info
        TetherMessage req = new TetherMessage
        {
            Tags =
            {
                ["message_type_name"] = "request_open_session"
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
        Assert.Equal("reply_game_client_connection_info", message.Tags["message_type_name"]);
        Assert.Equal("10.0.0.9", message.Tags["ics_host"]);
        Assert.Equal("7777", message.Tags["ics_port"]);
        Assert.Equal("10.0.0.9:7777", message.Tags["ics_endpoint"]);
    }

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
                ["message_type_name"] = "request_open_session"
            }
        };
        
        proto.HandlePacket(TetherTestHelpers.Datagram(TetherTestHelpers.BuildHeader(TetherMsgId.Data, Session, 2, 7, 0, (ushort)req.Encode().Length), req.Encode()), Peer);
        sender.Sent.Clear();

        // Client asks for seq=1 (already sent during open_session)
        byte[] ask = TetherTestHelpers.BuildHeader(TetherMsgId.AskWindow, Session, 2, 0, 1);
        proto.HandlePacket(ask, Peer);

        byte[] p = sender.Sent[^1].Bytes;
        Assert.Equal(1L, TetherTestHelpers.DecodeHeader(p).SequenceNumber);
        Assert.Equal("reply_open_session", TetherTestHelpers.ParseMessage(p).Tags["message_type_name"]);
    }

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
            ["message_type_name"] = "request_game_client_connection_info",
            ["correlation"] = "test123"
        }
    };
    
    proto.HandlePacket(TetherTestHelpers.Datagram(TetherTestHelpers.BuildHeader(TetherMsgId.Data, Session, 2, 8, 0, (ushort)req.Encode().Length), req.Encode()), Peer);

    TetherMessage message = TetherTestHelpers.ParseMessage(sender.Sent[^1].Bytes);
    Assert.Equal("reply_game_client_connection_info", message.Tags["message_type_name"]);
    Assert.Equal("test123", message.Tags["correlation"]);
    Assert.Equal("10.0.0.9:7777", message.Tags["ics_endpoint"]);
    Assert.Equal("7777", message.Tags["connection_port"]);
    }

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
                ["message_type_name"] = "request_close_session"
            }
        };
        
        proto.HandlePacket(TetherTestHelpers.Datagram(TetherTestHelpers.BuildHeader(TetherMsgId.Data, Session, 2, 9, 0, (ushort)req.Encode().Length), req.Encode()), Peer);

        Assert.False(proto.IsConnected);
        TetherMessage message = TetherTestHelpers.ParseMessage(sender.Sent[^1].Bytes);
        Assert.Equal("reply_close_session", message.Tags["message_type_name"]);
    }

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
                ["message_type_name"] = "request_echo",
                ["hello"] = "world"
            }
        };
        
        proto.HandlePacket(TetherTestHelpers.Datagram(TetherTestHelpers.BuildHeader(TetherMsgId.Data, Session, 2, 10, 0, (ushort)req.Encode().Length), req.Encode()), Peer);

        TetherMessage message = TetherTestHelpers.ParseMessage(sender.Sent[^1].Bytes);
        Assert.Equal("reply_echo", message.Tags["message_type_name"]);
        Assert.Equal("world", message.Tags["hello"]);
        Assert.Equal("ping", message.DataString);
    }
}

public sealed class UdpTetherServerIntegrationTests
{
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
            byte[] payload = TetherTestHelpers.ConnectPayload("127.0.0.1:1234", "launcher-id-101");
            byte[] datagram = TetherTestHelpers.Datagram(header, payload);
            client.Send(datagram, datagram.Length, endPoint);

            IPEndPoint receiverEndPoint = new IPEndPoint(IPAddress.Loopback, 0);
            byte[] bytes = client.Receive(ref receiverEndPoint);

            Assert.Equal(40 + 4 + 15, bytes.Length);
            Assert.Equal(TetherMsgId.Connect, TetherHeader.Decode(bytes).MsgId);
            Assert.Equal("launcher-id-101", System.Text.Encoding.ASCII.GetString(bytes, 44, 15));
        }
        finally
        {
            server.Stop();
        }
    }
}
