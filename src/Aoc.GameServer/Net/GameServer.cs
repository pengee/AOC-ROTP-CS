// Phase A — GameServer orchestrator: recv datagram -> dispatch handshake or
// game-data. Pure logic; sockets live in UdpGameTransport. Port of
// game_server.h handle_packet / handle_initial / handle_response.

using System.Collections.Concurrent;
using Aoc.Protocol.Handshake;
using Aoc.Protocol.Wire;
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
    private readonly NmtDispatcher _nmt = new();

    public GameServerConfig Config { get; }

    /// <summary>Fired when a client finishes the StatelessConnect handshake.</summary>
    public Action<ClientSession>? HandshakeComplete;

    /// <summary>Fired for every post-handshake data packet (Phase B+ consumes this).</summary>
    public Action<ClientSession, GamePacketParser>? GameData;

    /// <summary>Outbound send callback (set by the host/transport). Used for NMT
    /// control-channel replies and keep-alive, which the server must push
    /// proactively rather than return from <see cref="ProcessDatagram"/>.</summary>
    public Action<ClientSession, byte[]>? SendPacket;

    /// <summary>Fired when a client completes the NMT handshake (nmt_state==4).
    /// Mirrors C++ native_sequencer_->start() at game_server.h:3620.</summary>
    public Action<ClientSession>? NmtComplete;

    /// <summary>AoC repurposes NMT opcode 18 as the client's post-load "world
    /// ready" / join signal (C++ names it NMT_GameSpecific(18)). In the C# enum
    /// 18 is <see cref="NmtOpcode.NetGUIDAssign"/>, so alias it for clarity.</summary>
    private const NmtOpcode NmtWorldReady = (NmtOpcode)18;

    private static readonly Random RandomNumberGenerator = new();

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

    /// <summary>
    /// The client's AoC custom field is derived from the leading 6 bytes of the
    /// Intrepid extension sent during the handshake
    /// </summary>
    /// <param name="packet"></param>
    /// <param name="key"></param>
    /// <param name="remote"></param>
    /// <returns></returns>
    private byte[] HandleInitial(HandshakePacket packet, string key, IPEndPoint remote)
    {
        ClientSession session = new ClientSession { ClientKey = key, Phase = ClientPhase.AwaitingInitial, RemoteEndpoint = remote };
        session.Init(packet);
        
        Console.Error.WriteLine($"[GameServer] << connect {remote} (IntrepidExt={packet.IntrepidExtRaw.Length}B)");
        
        
        if (packet.IntrepidExtRaw.Length >= 6)
        {
            Array.Copy(packet.IntrepidExtRaw, 0, session.CustomField, 0, 6);
            session.CustomFieldCaptured = true;
        }
        _sessions[key] = session;
        return _connect.BuildChallenge(session, key);
    }

    /// <summary>
    /// 
    /// </summary>
    /// <param name="packet"></param>
    /// <param name="key"></param>
    /// <param name="remote"></param>
    /// <returns></returns>
    private byte[]? HandleResponse(HandshakePacket packet, string key, IPEndPoint remote)
    {
        if (!_sessions.TryGetValue(key, out ClientSession? session))
        {
            return null;
        }

        session.RemoteEndpoint = remote;

        // Cookie must match the issued challenge
        for (int i = 0; i < HandshakePacket.CookieSize; i++)
        {
            if (packet.Cookie[i] != session.ChallengeCookie[i])
            {
                return null;
            }
        }

        // does not enforce a Response timestamp mismatch vs the challenge
        // timestamp. Echo that non-fatal check.
        if (Math.Abs(packet.Timestamp - session.ChallengeTimestamp) > 1e-6)
        {
            Console.Error.WriteLine($"[GameServer] << >> handshake Response timestamp mismatch: {packet.Timestamp} vs challenge {session.ChallengeTimestamp}");
        }

        byte[]? message = _connect.BuildAckMessage(session, key);
        if (message == null)
        {
            return null;
        }

        session.Phase = ClientPhase.HandshakeComplete;
        Console.Error.WriteLine($"[GameServer] >> handshake complete {key} Send Ack");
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

        // NMT control-channel handshake. Drive nmt_state 0->4, replying Challenge/Welcome
        // and keeping the connection alive until the client Join/Ready arrives.
        if (session.NmtState < 4)
        {
            var r = parsed.CreateBunchReader();
            NmtOpcode? op = _nmt.Identify(ref r);
            if (op != null) ProcessNmt(session, op.Value);
        }

        // The client's first non-control (replication) game-data bunch
        // AFTER the NMT join is the "LoadMap complete" signal.
        // The NativeConnectSequencer waits for MapLoaded
        // before emitting the player spawn so the PC ActorOpen isn't dropped
        // while the level is still loading. Mirrors C++ game_server.h:3658
        // (nmt_state>=4 && bunch_bits>0 && nmt_types.empty()).
        if (session is not { NmtState: >= 4, MapLoaded: false } || parsed.EffectiveBits <= parsed.BunchStartBit) return null;
        
        // The first non-control (replication) bunch after the NMT join is the
        // LoadMap-complete signal (game_server.h:3658, nmt_types.empty()).
        // NMT control bunches always carry bControl=1; a replication bunch is
        // bControl=0 — read just that lead bit rather than the full header,
        // which would over-read ChName on non-control bunches.
        Ue5BitReader reader = parsed.CreateBunchReader();
        if (reader.ReadBit() != 0) { return null; }
            
        session.MapLoaded = true;
        Console.Error.WriteLine($"[GameServer] << MapLoaded {session.ClientKey} (NmtState={session.NmtState})");

        return null;
    }

    /// <summary>
    /// Advance the NMT handshake for one client packet. Hello->Challenge (state 1),
    /// Login->Welcome (state 2), NetSpeed -> keep-alive (state 3),
    /// Join/Ready -> keep-alive + fire NmtComplete (state 4). Any packet that does
    /// not advance the state still gets a keep-alive so the client's connection
    /// stays alive.
    /// </summary>
    private void ProcessNmt(ClientSession clientSession, NmtOpcode op)
    {
        Console.Error.WriteLine($"[GameServer] << NMT {clientSession.ClientKey} op={op} state={clientSession.NmtState}");
        bool advanced = false;
        if (op == NmtOpcode.Hello && clientSession.NmtState == 0)
        {
            SendChallenge(clientSession);
            clientSession.NmtState = 1;
            advanced = true;
        }
        else if (op == NmtOpcode.Login && clientSession.NmtState == 1)
        {
            SendWelcome(clientSession);
            clientSession.NmtState = 2;
            advanced = true;
        }
        else if (op == NmtOpcode.Netspeed && clientSession.NmtState >= 2)
        {
            SendKeepAlive(clientSession);
            clientSession.NmtState = 3;
            advanced = true;
        }
        else if ((op == NmtOpcode.Join || op == NmtWorldReady) && clientSession.NmtState >= 2)
        {
            SendKeepAlive(clientSession);
            clientSession.NmtState = 4;
            advanced = true;
            NmtComplete?.Invoke(clientSession);
        }

        if (!advanced) SendKeepAlive(clientSession);
    }

    private void SendChallenge(ClientSession clientSession)
    {
        NmtBunchContext context = new NmtBunchContext
        {
            ChSequence = (ushort) (clientSession.ReliableSeq & 0x3FF),
            OpensChannel = false
        };
        string challenge = RandomNumberGenerator.Next().ToString("X8");
        Ue5BitWriter bunch = NmtBuilder.BuildChallenge(context, challenge);
        clientSession.ReliableSeq = (ushort)((clientSession.ReliableSeq + 1) & 0xFFF);
        SendNmt(clientSession, bunch);
    }

    private void SendWelcome(ClientSession clientSession)
    {
        NmtBunchContext context = new NmtBunchContext
        {
            ChSequence = (ushort) (clientSession.ReliableSeq & 0x3FF),
            OpensChannel = false
        };
        
        Ue5BitWriter bunch = NmtBuilder.BuildWelcome(
            context,
            "/Game/Levels/Verra_World_Master/Verra_World_Master",
            "/Game/GameBlueprints/AoCGameModeBaseBP.AoCGameModeBaseBP_C",
            "");
        clientSession.ReliableSeq = (ushort) ((clientSession.ReliableSeq + 1) & 0xFFF);
        SendNmt(clientSession, bunch);
    }

    private void SendNmt(ClientSession clientSession, Ue5BitWriter writer)
    {
        if (SendPacket == null) { return; }
        
        // Fresh builder per packet: GamePacketBuilder's Ue5BitWriter is stateful
        // and never resets, so reusing one instance concatenates packets.
        byte[] packet = new GamePacketBuilder().BuildGamePacket(clientSession, writer.ToArray());
        SendPacket.Invoke(clientSession, packet);
    }

    private void SendKeepAlive(ClientSession clientSession)
    {
        if (SendPacket == null) { return; }
        byte[] packet = new GamePacketBuilder().BuildKeepalive(clientSession);
        SendPacket.Invoke(clientSession, packet);
    }
}
