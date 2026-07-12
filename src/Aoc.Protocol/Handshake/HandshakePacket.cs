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
    // 32-char hex GUID
    public string CharId = string.Empty;
    // 32-char hex GUID
    public string Token = string.Empty;
    public readonly byte[] CharIdRaw = new byte[16];
    public readonly byte[] TokenRaw = new byte[16];

    /// <summary>
    /// Full raw extension bytes (as read off the wire). The AoC 48-bit custom
    /// field the game server echoes back is IntrepidExtData[0:6] — i.e. the
    /// leading 6 bytes of this array (which begin with the Intrepid marker).
    /// </summary>
    public byte[] IntrepidExtRaw { get; private set; } = Array.Empty<byte>();

    public static bool TryParse(ReadOnlySpan<byte> data, out HandshakePacket packet)
    {
        packet = new HandshakePacket();
        if (data.Length < 10) { return false; }

        int effBits = Ue5Primitives.StripTermination(data);
        var reader = new Ue5BitReader(data, effBits);

        packet.MagicHeader = (uint)reader.ReadBits(32);
        packet.SessionId = (byte)reader.ReadBits(2);
        packet.ClientId = (byte)reader.ReadBits(3);
        packet.IsHandshake = reader.ReadBits(1) != 0;
        
        // game data, not handshake
        if (!packet.IsHandshake) { return true; }

        packet.Restart = reader.ReadBits(1) != 0;
        packet.MinVersion = (byte) reader.ReadBits(8);
        packet.CurVersion = (byte) reader.ReadBits(8);
        packet.PacketType = (byte) reader.ReadBits(8);
        packet.SentCount = (byte) reader.ReadBits(8);
        packet.NetworkVersion = (uint) reader.ReadBits(32);
        packet.NetworkFeatures = (ushort) reader.ReadBits(16);

        packet.SecretId = (byte) reader.ReadBits(1);

        ulong packetTimeStamp = reader.ReadBits(64);
        packet.Timestamp = BitConverter.UInt64BitsToDouble(packetTimeStamp);

        for (int i = 0; i < CookieSize; i++)
        {
            packet.Cookie[i] = (byte)reader.ReadBits(8);
        }

        int remaining = reader.EffectiveBits - reader.Position;
        
        // marker(6) + 16 + 16 minimum
        if (remaining >= (6 + 16 + 16) * 8)
        {
            List<byte> custom = new List<byte>(128);
            while (reader.Position + 8 <= reader.EffectiveBits)
            {
                custom.Add(reader.ReadUInt8());
            }

            ReadOnlySpan<byte> marker = stackalloc byte[] { 0x7f, 0x7f, 0x7f, 0x7f, 0xff, 0x7f };
            for (int i = 0; i + marker.Length < custom.Count; i++)
            {
                if (!custom.GetRange(i, marker.Length).ToArray().AsSpan().SequenceEqual(marker)) { continue; }
                
                packet.HasCustomExt = true;
                
                // skip marker + 16 zeros
                int position = i + marker.Length + 16;
                if (position + 16 <= custom.Count)
                {
                    for (int k = 0; k < 16; k++) packet.CharIdRaw[k] = custom[position + k];
                    packet.CharId = Ue5Primitives.GuidToHex(packet.CharIdRaw);
                    position += 16;
                }
                
                // skip zeros
                position += 16;
                
                if (position + 16 <= custom.Count)
                {
                    for (int k = 0; k < 16; k++) packet.TokenRaw[k] = custom[position + k];
                    packet.Token = Ue5Primitives.GuidToHex(packet.TokenRaw);
                }
                break;
            }
            packet.IntrepidExtRaw = custom.ToArray();
        }

        return true;
    }
}