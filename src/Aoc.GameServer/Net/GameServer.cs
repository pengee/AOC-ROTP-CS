// Phase A — GameServer orchestrator: recv datagram -> dispatch handshake or
// game-data. Pure logic; sockets live in UdpGameTransport. Port of
// game_server.h handle_packet / handle_initial / handle_response.

using System.Collections.Concurrent;
using Aoc.Protocol.Handshake;
using Aoc.GameServer.Wire;
using System.Net;

namespace Aoc.GameServer.Net;

public sealed class GameServerConfig
{
    public string BindIp { get; set; } = "0.0.0.0";
    public int Port { get; set; } = 7229; //7777
}

public sealed class GameServer
{
    private readonly StatelessConnect _connect;
    private readonly ConcurrentDictionary<string, ClientSession> _sessions = new();

    public GameServerConfig Config { get; }

    /// <summary>Fired when a client finishes the StatelessConnect handshake.</summary>
    public Action<ClientSession>? HandshakeComplete;

    /// <summary>Fired for every post-handshake data packet (Phase B+ consumes this).</summary>
    public Action<ClientSession, GamePacketParser>? GameData;

    public GameServer(GameServerConfig? config = null, StatelessConnect? connect = null)
    {
        Config = config ?? new GameServerConfig();
        _connect = connect ?? new StatelessConnect();
    }

    public ICollection<ClientSession> Sessions => _sessions.Values;

    /// <summary>
    /// Process one received datagram. Returns the response bytes to send back
    /// (handshake Challenge/Ack), or null for game-data / unhandled packets.
    /// </summary>
    public byte[]? ProcessDatagram(ReadOnlyMemory<byte> data, IPEndPoint remote)
    {
        string key = remote.ToString();

        if (!HandshakePacket.TryParse(data.Span, out var pkt))
        {
            return null;
        }

        if (!pkt.IsHandshake)
        {
            return HandleGameData(key, data.Span, remote);
        }

        switch (pkt.PacketType)
        {
            case (byte) HandshakePacketType.Initial:
                return HandleInitial(pkt, key, remote);
            case (byte) HandshakePacketType.Response:
                return HandleResponse(pkt, key, remote);
            default:
                return null;
        }
    }

    private byte[] HandleInitial(HandshakePacket packet, string key, IPEndPoint remote)
    {
        ClientSession session = new ClientSession { ClientKey = key, Phase = ClientPhase.AwaitingInitial, RemoteEndpoint = remote };
        session.Init(packet);
        // The client's AoC custom field is derived from the leading 6 bytes of the
        // Intrepid extension sent during the handshake (game_server.h:3476-3491).
        if (packet.IntrepidExtRaw.Length >= 6)
        {
            Array.Copy(packet.IntrepidExtRaw, 0, session.CustomField, 0, 6);
            session.CustomFieldCaptured = true;
        }
        _sessions[key] = session;
        return _connect.BuildChallenge(session, key);
    }

    private byte[]? HandleResponse(HandshakePacket packet, string key, IPEndPoint remote)
    {
        if (!_sessions.TryGetValue(key, out ClientSession? session))
        {
            return null;
        }

        session.RemoteEndpoint = remote;

        // Cookie must match the issued challenge (game_server.h:3249).
        for (int i = 0; i < HandshakePacket.CookieSize; i++)
        {
            if (packet.Cookie[i] != session.ChallengeCookie[i])
            {
                return null;
            }
        }

        // C++ logs (does not enforce) a Response timestamp mismatch vs the challenge
        // timestamp (game_server.h:3236). Echo that non-fatal check.
        if (Math.Abs(packet.Timestamp - session.ChallengeTimestamp) > 1e-6)
        {
            Console.Error.WriteLine($"[game] handshake Response timestamp mismatch: {packet.Timestamp} vs challenge {session.ChallengeTimestamp}");
        }

        byte[]? message = _connect.BuildAckMessage(session, key);
        if (message == null)
        {
            return null;
        }

        session.Phase = ClientPhase.HandshakeComplete;
        HandshakeComplete?.Invoke(session);
        return message;
    }

    private byte[]? HandleGameData(string key, ReadOnlySpan<byte> data, IPEndPoint remote)
    {
        if (!_sessions.TryGetValue(key, out ClientSession? session))
        {
            return null;
        }

        if (session.Phase < ClientPhase.HandshakeComplete)
        {
            return null;
        }

        if (!GamePacketParser.TryParse(data, out GamePacketParser parsed))
        {
            return null;
        }

        session.PacketReceiveCount++;
        
        if (parsed.CustomField != null && !session.CustomFieldCaptured)
        {
            parsed.CustomField.CopyTo(session.CustomField, 0);
            session.CustomFieldCaptured = true;
        }
        
        session.InAckSeq = parsed.Seq; // client's latest seq becomes our ack target
        GameData?.Invoke(session, parsed);
        return null;
    }
}
