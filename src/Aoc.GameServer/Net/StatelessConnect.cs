// Phase A — UE5 StatelessConnect handshake (Initial -> Challenge -> Response -> Ack).
// Port of game_server.h handle_initial / handle_response + generate_cookie.
// Pure (no sockets); the transport calls into this.

using System.Security.Cryptography;
using Aoc.Protocol.Handshake;
using Aoc.Protocol.Crypto;
using Aoc.GameServer.Wire;
using System.Numerics;

namespace Aoc.GameServer.Net;

public sealed class StatelessConnect
{
    // Default Lyneth spawn coordinates from the MITM capture
    public Vector3 TestSpawnLocation = new(-777664.5f, 616578.7f, 15952.0f);
    
    private readonly HandshakeCrypto _crypto;
    private readonly byte[] _secret = new byte[HandshakeCrypto.SecretSize];

    public StatelessConnect()
    {
        RandomNumberGenerator.Fill(_secret);
        _crypto = new HandshakeCrypto(_secret);
    }

    public StatelessConnect(ReadOnlySpan<byte> secret)
    {
        if (secret.Length != HandshakeCrypto.SecretSize)
            throw new ArgumentException($"secret must be {HandshakeCrypto.SecretSize} bytes", nameof(secret));
        secret.CopyTo(_secret.AsSpan());
        _crypto = new HandshakeCrypto(_secret);
    }
    
    private static double NowSeconds() => Environment.TickCount64 / 1000.0;
    
    /// <summary>Build the Challenge packet for a freshly seen Initial (game_server.h:3214).</summary>
    public byte[] BuildChallenge(ClientSession cs, string clientKey)
    {
        cs.ChallengeTimestamp = NowSeconds();
        cs.SecretId = 1;
        cs.ServerSentCount++;

        byte[] cookie = _crypto.GenerateCookie(cs.ChallengeTimestamp, clientKey);
        cookie.CopyTo(cs.ChallengeCookie, 0);

        if (cs.HasCustomExt)
        {
            cs.HandshakeData.Generate(cs.CharIdRaw, cs.TokenRaw, TestSpawnLocation);
        }

        int trailPad = cs.HandshakeData.Present ? 15 : 28;
        return HandshakeBuilder.Build(cs.AsTemplate(), HandshakePacketType.Challenge, cs.ServerSentCount, cs.SecretId, cs.ChallengeTimestamp, cs.ChallengeCookie, cs.HandshakeData, trailPad);
    }

    /// <summary>
    /// Verify a client Response and build the Ack (game_server.h:3236).
    /// Returns null if the cookie does not match the challenge (replay/forge).
    /// On success the session's sequences are initialized.
    /// </summary>
    public byte[]? BuildAckMessage(ClientSession cs, string clientKey)
    {
        // GameServer already compared pkt.Cookie == cs.ChallengeCookie before calling.

        byte[] ackCookie = (byte[])cs.ChallengeCookie.Clone();

        ushort rawServerSeq = (ushort)((ackCookie[0]) | (ackCookie[1] << 8));
        ushort rawClientSeq = (ushort)((ackCookie[2]) | (ackCookie[3] << 8));

        cs.ServerSentCount++;

        const double ackTs = -1.0; // signals handshake complete
        int trailPad = cs.HandshakeData.Present ? 9 : 28;
        byte[] ack = HandshakeBuilder.Build(cs.AsTemplate(), HandshakePacketType.Ack, cs.ServerSentCount, cs.SecretId, ackTs, ackCookie, cs.HandshakeData, trailPad);

        cs.InitSequences((ushort)(rawServerSeq & GamePacketConstants.SeqMask), (ushort)(rawClientSeq & GamePacketConstants.SeqMask));
        return ack;
    }
}
