// Port of ue5_hs namespace (game_server.h ~166-410): the UE5 StatelessConnect
// handshake packet model, parse + build, and the Intrepid custom extension.
// Bit-level fields use Aoc.Protocol.Wire primitives (LSB-first).

using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using Aoc.Protocol.Wire;

namespace Aoc.Protocol.Handshake;

public enum HandshakeVersion : byte
{
    Original = 0,
    Randomized = 1,
    NetCLVersion = 2,
    SessionClientId = 3,
    NetCLUpgradeMessage = 4,
    Latest = NetCLUpgradeMessage,
}

public enum HandshakePacketType : byte
{
    Initial = 0,
    Challenge = 1,
    Response = 2,
    Ack = 3,
    Restart = 4,
    RestartResponse = 5,
    VersionUpgrade = 6,
}

public sealed class HandshakePacket
{
    public const int CookieSize = 20;
    public const int SecretSize = 64;
    public const int MagicHeaderBits = 32;

    // Standard header
    public uint MagicHeader;
    public byte SessionId;
    public byte ClientId;
    public bool IsHandshake;
    public bool Restart;
    public byte MinVersion;
    public byte CurVersion;
    public byte PacketType;
    public byte SentCount;
    public uint NetworkVersion;
    public ushort NetworkFeatures;
    public byte SecretId;
    public double Timestamp;
    public readonly byte[] Cookie = new byte[CookieSize];

    // Intrepid custom extension
    public bool HasCustomExt;
    public string CharId = string.Empty;   // 32-char hex GUID
    public string Token = string.Empty;    // 32-char hex GUID
    public readonly byte[] CharIdRaw = new byte[16];
    public readonly byte[] TokenRaw = new byte[16];

    public static bool TryParse(ReadOnlySpan<byte> data, out HandshakePacket pkt)
    {
        pkt = new HandshakePacket();
        if (data.Length < 10) return false;

        int effBits = Ue5Primitives.StripTermination(data);
        var r = new Ue5BitReader(data, effBits);

        pkt.MagicHeader = (uint)r.ReadBits(32);
        pkt.SessionId = (byte)r.ReadBits(2);
        pkt.ClientId = (byte)r.ReadBits(3);
        pkt.IsHandshake = r.ReadBits(1) != 0;
        if (!pkt.IsHandshake) return true; // game data, not handshake

        pkt.Restart = r.ReadBits(1) != 0;
        pkt.MinVersion = (byte)r.ReadBits(8);
        pkt.CurVersion = (byte)r.ReadBits(8);
        pkt.PacketType = (byte)r.ReadBits(8);
        pkt.SentCount = (byte)r.ReadBits(8);
        pkt.NetworkVersion = (uint)r.ReadBits(32);
        pkt.NetworkFeatures = (ushort)r.ReadBits(16);

        pkt.SecretId = (byte)r.ReadBits(1);

        ulong tsRaw = r.ReadBits(64);
        pkt.Timestamp = BitConverter.UInt64BitsToDouble(tsRaw);

        for (int i = 0; i < CookieSize; i++)
            pkt.Cookie[i] = (byte)r.ReadBits(8);

        int remaining = r.EffectiveBits - r.Position;
        // marker(6) + 16 + 16 minimum
        if (remaining >= (6 + 16 + 16) * 8)
        {
            var custom = new List<byte>(128);
            while (r.Position + 8 <= r.EffectiveBits)
                custom.Add(r.ReadUInt8());

            ReadOnlySpan<byte> marker = stackalloc byte[] { 0x7f, 0x7f, 0x7f, 0x7f, 0xff, 0x7f };
            for (int i = 0; i + marker.Length < custom.Count; i++)
            {
                if (custom.GetRange(i, marker.Length).ToArray().AsSpan()
                        .SequenceEqual(marker))
                {
                    pkt.HasCustomExt = true;
                    int p = i + marker.Length + 16; // skip marker + 16 zeros
                    if (p + 16 <= custom.Count)
                    {
                        for (int k = 0; k < 16; k++) pkt.CharIdRaw[k] = custom[p + k];
                        pkt.CharId = Ue5Primitives.GuidToHex(pkt.CharIdRaw);
                        p += 16;
                    }
                    p += 16; // skip zeros
                    if (p + 16 <= custom.Count)
                    {
                        for (int k = 0; k < 16; k++) pkt.TokenRaw[k] = custom[p + k];
                        pkt.Token = Ue5Primitives.GuidToHex(pkt.TokenRaw);
                    }
                    break;
                }
            }
        }

        return true;
    }
}

/// <summary>
/// Intrepid custom extension block (94 bytes): 22 random + 16 CharID +
/// 16 random + 16 Token + 24 spawn coords (3 doubles LE).
/// </summary>
public sealed class IntrepidExtData
{
    public const int Size = 94; // 22 + 16 + 16 + 16 + 24
    public byte[] Data { get; } = new byte[Size];
    public bool Present { get; private set; }

    public void Generate(ReadOnlySpan<byte> charIdRaw, ReadOnlySpan<byte> tokenRaw,
                         double spawnX, double spawnY, double spawnZ)
    {
        Present = true;
        Span<byte> rnd = stackalloc byte[22 + 16];
        RandomNumberGenerator.Fill(rnd);

        int pos = 0;
        rnd.Slice(0, 22).CopyTo(Data.AsSpan(pos)); pos += 22;          // 22 random
        charIdRaw.Slice(0, 16).CopyTo(Data.AsSpan(pos)); pos += 16;    // CharID
        rnd.Slice(22, 16).CopyTo(Data.AsSpan(pos)); pos += 16;         // 16 random
        tokenRaw.Slice(0, 16).CopyTo(Data.AsSpan(pos)); pos += 16;     // Token
        BitConverter.GetBytes(spawnX).CopyTo(Data, pos); pos += 8;
        BitConverter.GetBytes(spawnY).CopyTo(Data, pos); pos += 8;
        BitConverter.GetBytes(spawnZ).CopyTo(Data, pos); pos += 8;
        // total = 94
    }
}

/// <summary>
/// Build a handshake packet (Challenge or Ack). Returns the packet bytes
/// including the UE5 termination bit. Mirrors ue5_hs::build.
/// </summary>
public static class HandshakeBuilder
{
    public static byte[] Build(
        HandshakePacket clientTemplate,
        HandshakePacketType type,
        byte sentCount,
        byte secretId,
        double timestamp,
        ReadOnlySpan<byte> cookie,
        IntrepidExtData? ext = null,
        int trailPad = 28)
    {
        if (cookie.Length < HandshakePacket.CookieSize)
            throw new ArgumentException("cookie must be 20 bytes", nameof(cookie));

        var w = new Ue5BitWriter(512);

        w.WriteBits(clientTemplate.MagicHeader, 32);
        w.WriteBits(clientTemplate.SessionId, 2);
        w.WriteBits(clientTemplate.ClientId, 3);
        w.WriteBits(1, 1); // HandshakeBit
        w.WriteBits(0, 1); // RestartBit

        w.WriteBits(clientTemplate.MinVersion, 8);
        w.WriteBits(clientTemplate.CurVersion, 8);
        w.WriteBits((byte)type, 8);
        w.WriteBits(sentCount, 8);
        w.WriteBits(clientTemplate.NetworkVersion, 32);
        w.WriteBits(clientTemplate.NetworkFeatures, 16);

        w.WriteBits(secretId, 1);

        ulong tsRaw = BitConverter.DoubleToUInt64Bits(timestamp);
        w.WriteBits(tsRaw, 64);

        for (int i = 0; i < HandshakePacket.CookieSize; i++)
            w.WriteBits(cookie[i], 8);

        if (ext is { Present: true })
        {
            for (int i = 0; i < IntrepidExtData.Size; i++)
                w.WriteBits(ext.Data[i], 8);
        }

        Span<byte> pad = stackalloc byte[Math.Max(0, trailPad)];
        if (trailPad > 0)
        {
            RandomNumberGenerator.Fill(pad);
            foreach (byte b in pad)
                w.WriteBits(b, 8);
        }

        w.AddTermination();
        return w.ToArray();
    }
}
