// Port of ue5_hs namespace (game_server.h ~166-410): the UE5 StatelessConnect
// handshake packet model, parse + build, and the Intrepid custom extension.
// Bit-level fields use Aoc.Protocol.Wire primitives (LSB-first).

using Aoc.Protocol.Wire;

namespace Aoc.Protocol.Handshake;

public enum HandshakeVersion : byte
{
    Original = 0,
    Randomized = 1,
    NetClVersion = 2,
    SessionClientId = 3,
    NetClUpgradeMessage = 4,
    Latest = NetClUpgradeMessage,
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

    // Full raw extension bytes (as read off the wire). The AoC 48-bit custom
    // field the game server echoes back is IntrepidExtData[0:6] — i.e. the
    // leading 6 bytes of this array (which begin with the Intrepid marker).
    public byte[] IntrepidExtRaw { get; private set; } = Array.Empty<byte>();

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
                if (!custom.GetRange(i, marker.Length).ToArray().AsSpan().SequenceEqual(marker)) { continue; }
                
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
            pkt.IntrepidExtRaw = custom.ToArray();
        }

        return true;
    }
}