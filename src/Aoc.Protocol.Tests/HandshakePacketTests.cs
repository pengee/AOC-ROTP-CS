using System;
using Aoc.Protocol.Handshake;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.Protocol.Tests;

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
        var c = new byte[HandshakePacket.CookieSize];
        for (int i = 0; i < c.Length; i++) c[i] = (byte)(i + 1);
        return c;
    }

    [Fact]
    public void BuildChallenge_ParsesBack_HeaderAndCookie()
    {
        var tmpl = MakeTemplate();
        var cookie = MakeCookie();
        var pkt = HandshakeBuilder.Build(tmpl, HandshakePacketType.Challenge, 1, 1, 1.5, cookie, null, 28);

        Assert.True(HandshakePacket.TryParse(pkt, out var parsed));
        Assert.True(parsed.IsHandshake);
        Assert.Equal(HandshakePacketType.Challenge, (HandshakePacketType)parsed.PacketType);
        Assert.Equal(0x12345678u, parsed.MagicHeader);
        Assert.Equal((byte)2, parsed.SessionId);
        Assert.Equal((byte)5, parsed.ClientId);
        Assert.Equal((byte)1, parsed.SecretId);
        Assert.Equal(1.5, parsed.Timestamp);
        Assert.Equal(0x00AABBCu, parsed.NetworkVersion);
        Assert.Equal((ushort)0xABCD, parsed.NetworkFeatures);
        Assert.False(parsed.HasCustomExt);
        Assert.Equal(cookie, parsed.Cookie);
    }

    [Fact]
    public void BuildChallenge_WithExt_PreservesCookie_NoMarkerOnWire()
    {
        // The server's Challenge extension block (generated) replaces the client's
        // marker+zeros with random data, so a parsed server packet must NOT show
        // HasCustomExt even though ext bytes are present.
        var tmpl = MakeTemplate();
        var cookie = MakeCookie();
        var cid = new byte[16];
        var tid = new byte[16];
        for (int i = 0; i < 16; i++) { cid[i] = (byte)(i + 0x10); tid[i] = (byte)(i + 0x20); }
        var ext = new IntrepidExtData();
        ext.Generate(cid, tid, -777664.5, 616578.7, 15952.0);

        var pkt = HandshakeBuilder.Build(tmpl, HandshakePacketType.Challenge, 2, 1, 2.0, cookie, ext, 15);

        Assert.True(HandshakePacket.TryParse(pkt, out var parsed));
        Assert.Equal(HandshakePacketType.Challenge, (HandshakePacketType)parsed.PacketType);
        Assert.False(parsed.HasCustomExt);
        Assert.Equal(cookie, parsed.Cookie);
    }

    [Fact]
    public void Parse_ClientInitial_WithCustomExt()
    {
        // Hand-craft a client-style Initial: standard header + cookie + marker +
        // 16 zeros + CharID(16) + 16 zeros + Token(16) + trailing pad.
        var tmpl = MakeTemplate();
        var cookie = MakeCookie();
        var cid = new byte[16];
        var tid = new byte[16];
        for (int i = 0; i < 16; i++) { cid[i] = (byte)(0xA0 + i); tid[i] = (byte)(0xB0 + i); }

        var w = new Ue5BitWriter(512);
        w.WriteBits(tmpl.MagicHeader, 32);
        w.WriteBits(tmpl.SessionId, 2);
        w.WriteBits(tmpl.ClientId, 3);
        w.WriteBits(1, 1); // handshake bit
        w.WriteBits(0, 1); // restart bit
        w.WriteBits(tmpl.MinVersion, 8);
        w.WriteBits(tmpl.CurVersion, 8);
        w.WriteBits((byte)HandshakePacketType.Initial, 8);
        w.WriteBits(0, 8); // sent count
        w.WriteBits(tmpl.NetworkVersion, 32);
        w.WriteBits(tmpl.NetworkFeatures, 16);
        w.WriteBits(1, 1); // secret id
        w.WriteBits(BitConverter.DoubleToUInt64Bits(3.25), 64);
        for (int i = 0; i < HandshakePacket.CookieSize; i++) w.WriteBits(cookie[i], 8);

        // custom ext (client format)
        ReadOnlySpan<byte> marker = stackalloc byte[] { 0x7f, 0x7f, 0x7f, 0x7f, 0xff, 0x7f };
        foreach (byte b in marker) w.WriteBits(b, 8);
        for (int i = 0; i < 16; i++) w.WriteBits(0, 8);     // zeros
        foreach (byte b in cid) w.WriteBits(b, 8);           // CharID
        for (int i = 0; i < 16; i++) w.WriteBits(0, 8);     // zeros
        foreach (byte b in tid) w.WriteBits(b, 8);           // Token
        for (int i = 0; i < 11; i++) w.WriteBits(0x55, 8);  // trailing pad

        w.AddTermination();
        var bytes = w.ToArray();

        Assert.True(HandshakePacket.TryParse(bytes, out var parsed));
        Assert.True(parsed.IsHandshake);
        Assert.Equal(HandshakePacketType.Initial, (HandshakePacketType)parsed.PacketType);
        Assert.True(parsed.HasCustomExt);
        Assert.Equal(Ue5Primitives.GuidToHex(cid), parsed.CharId);
        Assert.Equal(Ue5Primitives.GuidToHex(tid), parsed.Token);
        Assert.Equal(cid, parsed.CharIdRaw);
        Assert.Equal(tid, parsed.TokenRaw);
    }

    [Fact]
    public void Parse_NonHandshakePacket_ReturnsIsHandshakeFalse()
    {
        // A game-data packet: handshake bit = 0.
        var w = new Ue5BitWriter(64);
        w.WriteBits(0xDEADBEEF, 32);
        w.WriteBits(1, 2);   // session
        w.WriteBits(4, 3);   // client
        w.WriteBits(0, 1);   // handshake bit = 0
        for (int i = 0; i < 42; i++) w.WriteBits(0, 8); // pad so raw length >= 10 bytes
        w.AddTermination();
        var bytes = w.ToArray();

        Assert.True(HandshakePacket.TryParse(bytes, out var parsed));
        Assert.False(parsed.IsHandshake);
    }
}
