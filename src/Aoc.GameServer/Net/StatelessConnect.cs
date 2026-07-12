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
    // Spawn location delivered to the client in the StatelessConnect handshake
    // (IntrepidHandshakeData writes it as 3 raw doubles). The client uses THIS as
    // the player's world position — the replicated pawn/PC actor transforms are
    // ignored for positioning (verified: editing them changed nothing). Encoded in
    // the same cm x 10 space as the pawn bunch's SerializePackedVector<10,24>
    // (i.e. world_cm * 10), NOT plain cm. Placeholder "Riverlands" values; tune Z
    // via client testing so the player rests on the ground.
    // TODO: extract real Lyneth/Joeva coords from the MITM capture.
    public static readonly Vector3 TestSpawnLocation = new(-7777622f, 6166111f, 2000000f);
    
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
        {
            throw new ArgumentException($"secret must be {HandshakeCrypto.SecretSize} bytes", nameof(secret));
        }
        secret.CopyTo(_secret.AsSpan());
        _crypto = new HandshakeCrypto(_secret);
    }
    
    private static double NowSeconds() => Environment.TickCount64 / 1000.0;
    
    /// <summary>Build the Challenge packet for a freshly seen Initial (game_server.h:3214).</summary>
    public byte[] BuildChallenge(ClientSession clientSession, string clientKey)
    {
        clientSession.ChallengeTimestamp = NowSeconds();
        clientSession.SecretId = 1;
        clientSession.ServerSentCount++;

        byte[] cookie = _crypto.GenerateCookie(clientSession.ChallengeTimestamp, clientKey);
        cookie.CopyTo(clientSession.ChallengeCookie, 0);

        if (clientSession.HasCustomExt)
        {
            clientSession.HandshakeData.Generate(clientSession.CharIdRaw, clientSession.TokenRaw, TestSpawnLocation);
        }

        int trailPad = clientSession.HandshakeData.Present ? 15 : 28;
        return HandshakeBuilder.Build(clientSession.AsTemplate(), HandshakePacketType.Challenge, clientSession.ServerSentCount, clientSession.SecretId, clientSession.ChallengeTimestamp, clientSession.ChallengeCookie, clientSession.HandshakeData, trailPad);
    }

    /// <summary>
    /// Verify a client Response and build the Ack (game_server.h:3236).
    /// Returns null if the cookie does not match the challenge (replay/forge).
    /// On success the session's sequences are initialized.
    /// </summary>
    public byte[]? BuildAckMessage(ClientSession clientSession, string clientKey)
    {
        // GameServer already compared pkt.Cookie == cs.ChallengeCookie before calling.

        byte[] ackCookie = (byte[]) clientSession.ChallengeCookie.Clone();

        ushort rawServerSeq = (ushort) ((ackCookie[0]) | (ackCookie[1] << 8));
        ushort rawClientSeq = (ushort) ((ackCookie[2]) | (ackCookie[3] << 8));

        clientSession.ServerSentCount++;

        const double ackTs = -1.0; // signals handshake complete
        int trailPad = clientSession.HandshakeData.Present ? 9 : 28;
        byte[] ack = HandshakeBuilder.Build(clientSession.AsTemplate(), HandshakePacketType.Ack, clientSession.ServerSentCount, clientSession.SecretId, ackTs, ackCookie, clientSession.HandshakeData, trailPad);

        clientSession.InitSequences((ushort)(rawServerSeq & GamePacketConstants.SeqMask), (ushort)(rawClientSeq & GamePacketConstants.SeqMask));
        return ack;
    }
}
