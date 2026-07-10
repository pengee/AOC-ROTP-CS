using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using Aoc.Services.Tether;
using Aoc.Tether;
using Aoc.Tether.Wire;
using Xunit;

namespace Aoc.Tether.Tests;

// Records every datagram the protocol produces, so handlers can be asserted without a socket.
internal sealed class FakeSender : ITetherSender
{
    public readonly List<(IPEndPoint Peer, byte[] Bytes)> Sent = new();
    public void Send(IPEndPoint peer, ReadOnlyMemory<byte> datagram)
        => Sent.Add((peer, datagram.ToArray()));
}

internal static class TetherTestHelpers
{
    public static byte[] BuildHeader(TetherMsgId id, uint sessionId, byte version,
        long seq, long nextRecv, ushort dataLen = 0, uint window = 64)
    {
        var h = new TetherHeader
        {
            MagicNumber = TetherHeader.BuildMagic(version, id),
            SessionId = sessionId,
            WindowSize = window,
            DataLength = dataLen,
            SequenceNumber = seq,
            NextExpectedRecvSeq = nextRecv,
            TimestampMsec = 0,
        };
        var b = new byte[TetherHeader.HeaderSize];
        h.Encode(b);
        return b;
    }

    public static byte[] Datagram(byte[] header, byte[] payload)
    {
        var outBuf = new byte[header.Length + payload.Length];
        Array.Copy(header, 0, outBuf, 0, header.Length);
        Array.Copy(payload, 0, outBuf, header.Length, payload.Length);
        return outBuf;
    }

    public static byte[] ConnectPayload(string addr, string pid)
    {
        var b = new List<byte>();
        VarintEncodeInt32(b, addr.Length);
        b.AddRange(System.Text.Encoding.ASCII.GetBytes(addr));
        VarintEncodeInt32(b, pid.Length);
        b.AddRange(System.Text.Encoding.ASCII.GetBytes(pid));
        return b.ToArray();
    }

    private static void VarintEncodeInt32(List<byte> b, int v)
    {
        // big-endian int32 (matches C++ r32/w32 on the Connect payload length fields)
        b.Add((byte)(v >> 24)); b.Add((byte)(v >> 16));
        b.Add((byte)(v >> 8)); b.Add((byte)v);
    }

    public static TetherHeader DecodeHeader(byte[] d) => TetherHeader.Decode(d);
    public static TetherMessage ParseMessage(byte[] d) =>
        TetherMessage.Decode(new ReadOnlySpan<byte>(d, TetherHeader.HeaderSize, d.Length - TetherHeader.HeaderSize));
}

public sealed class TetherHeaderTests
{
    [Fact]
    public void EncodeDecodeRoundTrip_PreservesAllFields()
    {
        var h = new TetherHeader
        {
            MagicNumber = TetherHeader.BuildMagic(2, TetherMsgId.Data),
            SessionId = 0xDEADBEEF,
            WindowSize = 64,
            FragmentNumber = 3,
            DataLength = 1234,
            SequenceNumber = 99,
            NextExpectedRecvSeq = 100,
            TimestampMsec = 1717000000123,
        };
        var buf = new byte[TetherHeader.HeaderSize];
        h.Encode(buf);
        var got = TetherHeader.Decode(buf);

        Assert.Equal(h.MagicNumber, got.MagicNumber);
        Assert.Equal(h.SessionId, got.SessionId);
        Assert.Equal(h.WindowSize, got.WindowSize);
        Assert.Equal(h.FragmentNumber, got.FragmentNumber);
        Assert.Equal(h.DataLength, got.DataLength);
        Assert.Equal(h.SequenceNumber, got.SequenceNumber);
        Assert.Equal(h.NextExpectedRecvSeq, got.NextExpectedRecvSeq);
        Assert.Equal(h.TimestampMsec, got.TimestampMsec);
    }

    [Fact]
    public void Magic_CarriesVersionAndMsgId_AndValidates()
    {
        uint magic = TetherHeader.BuildMagic(2, TetherMsgId.Connect);
        var h = new TetherHeader { MagicNumber = magic };
        Assert.Equal((byte)2, h.Version);
        Assert.Equal(TetherMsgId.Connect, h.MsgId);
        Assert.True(h.IsValid);

        var bad = new TetherHeader { MagicNumber = 0x0000_0005 };
        Assert.False(bad.IsValid);
    }

    [Fact]
    public void HeaderIsBigEndian()
    {
        var h = new TetherHeader { MagicNumber = TetherHeader.BuildMagic(2, TetherMsgId.Data) };
        var buf = new byte[TetherHeader.HeaderSize];
        h.Encode(buf);
        // magic is the first 4 bytes, big-endian: 0xA55A0201
        // (APP_NUMBER=42330=0xA55A, ver=2, id=1 — high 16 bits carry APP_NUMBER)
        Assert.Equal(0xA5, buf[0]);
        Assert.Equal(0x5A, buf[1]);
        Assert.Equal(0x02, buf[2]);
        Assert.Equal(0x01, buf[3]);
    }
}

public sealed class VarintTests
{
    [Theory]
    [InlineData(0UL)]
    [InlineData(1UL)]
    [InlineData(127UL)]
    [InlineData(128UL)]
    [InlineData(300UL)]
    [InlineData(16384UL)]
    [InlineData(0xFFFFFFFFFFFFFFFFUL)]
    public void VarintRoundTrip(ulong value)
    {
        var outBuf = new List<byte>();
        Varint.Encode(outBuf, value);
        int off = 0;
        var got = Varint.Decode(outBuf.ToArray(), ref off);
        Assert.Equal(value, got);
        Assert.Equal(outBuf.Count, off);
    }
}

public sealed class TetherMessageTests
{
    [Fact]
    public void EncodeDecodeRoundTrip_PreservesTagsStringAndBytes()
    {
        var msg = new TetherMessage
        {
            DataString = "hello",
            DataBytes = new byte[] { 0x01, 0x02, 0xDE, 0xAD },
        };
        msg.Tags["message_type_name"] = "request_open_session";
        msg.Tags["auth_token"] = "emulator-ics-token-deadbeef";

        var bytes = msg.Encode();
        var got = TetherMessage.Decode(bytes);

        Assert.Equal("request_open_session", got.Tags["message_type_name"]);
        Assert.Equal("emulator-ics-token-deadbeef", got.Tags["auth_token"]);
        Assert.Equal("hello", got.DataString);
        Assert.Equal(new byte[] { 0x01, 0x02, 0xDE, 0xAD }, got.DataBytes);
    }
}

public sealed class TetherProtocolTests
{
    private const uint Session = 0x1234;
    private static readonly IPEndPoint Peer = new(IPAddress.Loopback, 5000);

    private static TetherProtocol NewProtocol(FakeSender sender, string icsHost = "10.0.0.9", int icsPort = 7777) =>
        new(new TetherAuthTags(), sender, icsHost, icsPort);

    private static void Connect(FakeSender sender, TetherProtocol proto)
    {
        var header = TetherTestHelpers.BuildHeader(TetherMsgId.Connect, Session, 2, 0, 0);
        var payload = TetherTestHelpers.ConnectPayload("127.0.0.1:5000", "launcher-id-101");
        proto.HandlePacket(TetherTestHelpers.Datagram(header, payload), Peer);
    }

    [Fact]
    public void Connect_ProducesConnectResponse_WithLauncherIdTrailer()
    {
        var sender = new FakeSender();
        var proto = NewProtocol(sender);
        Connect(sender, proto);

        Assert.True(proto.IsConnected);
        var resp = sender.Sent[^1].Bytes;
        var h = TetherTestHelpers.DecodeHeader(resp);
        Assert.Equal(TetherMsgId.Connect, h.MsgId);
        Assert.Equal(Session, h.SessionId);
        // header (40) + int32BE(15) + "launcher-id-101" (15)
        Assert.Equal(40 + 4 + 15, resp.Length);
        var trailer = System.Text.Encoding.ASCII.GetString(resp, 44, 15);
        Assert.Equal("launcher-id-101", trailer);
    }

    [Fact]
    public void OpenSession_SendsTwoPackets_EchoThenReply()
    {
        var sender = new FakeSender();
        var proto = NewProtocol(sender);
        Connect(sender, proto);
        sender.Sent.Clear();

        var req = new TetherMessage();
        req.Tags["message_type_name"] = "request_open_session";
        req.Tags["correlation"] = "abc";
        var header = TetherTestHelpers.BuildHeader(TetherMsgId.Data, Session, 2, 7, 0, (ushort)req.Encode().Length);
        proto.HandlePacket(TetherTestHelpers.Datagram(header, req.Encode()), Peer);

        // Ack + two Data packets: seq=0 (echo) then seq=1 (reply_open_session)
        Assert.Equal(3, sender.Sent.Count);
        Assert.Equal(TetherMsgId.Ack, TetherTestHelpers.DecodeHeader(sender.Sent[0].Bytes).MsgId);
        var p0 = sender.Sent[1].Bytes;
        var p1 = sender.Sent[2].Bytes;
        Assert.Equal(TetherMsgId.Data, TetherTestHelpers.DecodeHeader(p0).MsgId);
        Assert.Equal(0L, TetherTestHelpers.DecodeHeader(p0).SequenceNumber);
        Assert.Equal(1L, TetherTestHelpers.DecodeHeader(p1).SequenceNumber);

        var m0 = TetherTestHelpers.ParseMessage(p0);
        var m1 = TetherTestHelpers.ParseMessage(p1);
        Assert.Equal("request_open_session", m0.Tags["message_type_name"]); // echo keeps client's type
        Assert.Equal("abc", m0.Tags["correlation"]);                        // echoed correlation tag
        Assert.Equal("emulator-ics-token-deadbeef", m0.Tags["auth_token"]);

        Assert.Equal("reply_open_session", m1.Tags["message_type_name"]);
        Assert.Equal("ok", m1.Tags["result"]);
        Assert.Equal("emulator-ics-token-deadbeef", m1.Tags["auth_token"]);
    }

    [Fact]
    public void AskWindow_BeforeConnectionInfo_PushesConnectionInfo()
    {
        var sender = new FakeSender();
        var proto = NewProtocol(sender, icsHost: "10.0.0.9", icsPort: 7777);
        Connect(sender, proto);
        // open a session so we have sent packets, but never request connection_info
        var req = new TetherMessage();
        req.Tags["message_type_name"] = "request_open_session";
        proto.HandlePacket(TetherTestHelpers.Datagram(
            TetherTestHelpers.BuildHeader(TetherMsgId.Data, Session, 2, 7, 0, (ushort)req.Encode().Length),
            req.Encode()), Peer);
        sender.Sent.Clear();

        // Client asks for a seq beyond what we've sent -> proactive connection_info push
        var ask = TetherTestHelpers.BuildHeader(TetherMsgId.AskWindow, Session, 2, 0, 99);
        proto.HandlePacket(ask, Peer);

        var p = sender.Sent[^1].Bytes;
        Assert.Equal(TetherMsgId.Data, TetherTestHelpers.DecodeHeader(p).MsgId);
        var m = TetherTestHelpers.ParseMessage(p);
        Assert.Equal("reply_game_client_connection_info", m.Tags["message_type_name"]);
        Assert.Equal("10.0.0.9", m.Tags["ics_host"]);
        Assert.Equal("7777", m.Tags["ics_port"]);
        Assert.Equal("10.0.0.9:7777", m.Tags["ics_endpoint"]);
    }

    [Fact]
    public void AskWindow_ForAlreadySentSeq_Retransmits()
    {
        var sender = new FakeSender();
        var proto = NewProtocol(sender);
        Connect(sender, proto);
        var req = new TetherMessage();
        req.Tags["message_type_name"] = "request_open_session";
        proto.HandlePacket(TetherTestHelpers.Datagram(
            TetherTestHelpers.BuildHeader(TetherMsgId.Data, Session, 2, 7, 0, (ushort)req.Encode().Length),
            req.Encode()), Peer);
        sender.Sent.Clear();

        // Client asks for seq=1 (already sent during open_session)
        var ask = TetherTestHelpers.BuildHeader(TetherMsgId.AskWindow, Session, 2, 0, 1);
        proto.HandlePacket(ask, Peer);

        var p = sender.Sent[^1].Bytes;
        Assert.Equal(1L, TetherTestHelpers.DecodeHeader(p).SequenceNumber);
        Assert.Equal("reply_open_session", TetherTestHelpers.ParseMessage(p).Tags["message_type_name"]);
    }

    [Fact]
    public void ConnectionInfo_Request_ReturnsIcsEndpoint()
    {
        var sender = new FakeSender();
        var proto = NewProtocol(sender, icsHost: "10.0.0.9", icsPort: 7777);
        Connect(sender, proto);
        sender.Sent.Clear();

        var req = new TetherMessage();
        req.Tags["message_type_name"] = "request_game_client_connection_info";
        proto.HandlePacket(TetherTestHelpers.Datagram(
            TetherTestHelpers.BuildHeader(TetherMsgId.Data, Session, 2, 8, 0, (ushort)req.Encode().Length),
            req.Encode()), Peer);

        var m = TetherTestHelpers.ParseMessage(sender.Sent[^1].Bytes);
        Assert.Equal("reply_game_client_connection_info", m.Tags["message_type_name"]);
        Assert.Equal("10.0.0.9:7777", m.Tags["ics_endpoint"]);
        Assert.Equal("7777", m.Tags["connection_port"]);
    }

    [Fact]
    public void CloseSession_Replies_AndDisconnects()
    {
        var sender = new FakeSender();
        var proto = NewProtocol(sender);
        Connect(sender, proto);
        sender.Sent.Clear();

        var req = new TetherMessage();
        req.Tags["message_type_name"] = "request_close_session";
        proto.HandlePacket(TetherTestHelpers.Datagram(
            TetherTestHelpers.BuildHeader(TetherMsgId.Data, Session, 2, 9, 0, (ushort)req.Encode().Length),
            req.Encode()), Peer);

        Assert.False(proto.IsConnected);
        var m = TetherTestHelpers.ParseMessage(sender.Sent[^1].Bytes);
        Assert.Equal("reply_close_session", m.Tags["message_type_name"]);
    }

    [Fact]
    public void Echo_RepliesWithMirroredTags()
    {
        var sender = new FakeSender();
        var proto = NewProtocol(sender);
        Connect(sender, proto);
        sender.Sent.Clear();

        var req = new TetherMessage { DataString = "ping" };
        req.Tags["message_type_name"] = "request_echo";
        req.Tags["hello"] = "world";
        proto.HandlePacket(TetherTestHelpers.Datagram(
            TetherTestHelpers.BuildHeader(TetherMsgId.Data, Session, 2, 10, 0, (ushort)req.Encode().Length),
            req.Encode()), Peer);

        var m = TetherTestHelpers.ParseMessage(sender.Sent[^1].Bytes);
        Assert.Equal("reply_echo", m.Tags["message_type_name"]);
        Assert.Equal("world", m.Tags["hello"]);
        Assert.Equal("ping", m.DataString);
    }
}

public sealed class UdpTetherServerIntegrationTests
{
    [Fact]
    public void Bind_And_ConnectRoundTrip_OverRealSocket()
    {
        using var server = new UdpTetherServer(new TetherAuthTags(), 0, "127.0.0.1", 5000);
        server.Start();
        int port = server.Port;
        Assert.True(port > 0);

        try
        {
            using var client = new UdpClient(0, AddressFamily.InterNetwork);
            client.Client.ReceiveTimeout = 2000;
            var serverEp = new IPEndPoint(IPAddress.Loopback, port);

            var header = TetherTestHelpers.BuildHeader(TetherMsgId.Connect, 0x99, 2, 0, 0);
            var payload = TetherTestHelpers.ConnectPayload("127.0.0.1:1234", "launcher-id-101");
            var dg = TetherTestHelpers.Datagram(header, payload);
            client.Send(dg, dg.Length, serverEp);

            var recvEp = new IPEndPoint(IPAddress.Loopback, 0);
            byte[] recv = client.Receive(ref recvEp);

            Assert.Equal(40 + 4 + 15, recv.Length);
            Assert.Equal(TetherMsgId.Connect, TetherHeader.Decode(recv).MsgId);
            Assert.Equal("launcher-id-101", System.Text.Encoding.ASCII.GetString(recv, 44, 15));
        }
        finally
        {
            server.Stop();
        }
    }
}
