// Phase A — GameServer orchestrator: recv datagram -> dispatch handshake or
// game-data. Pure logic; sockets live in UdpGameTransport. Port of
// game_server.h handle_packet / handle_initial / handle_response.

using System;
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
    /// control-channel replies and keepalives, which the server must push
    /// proactively rather than return from <see cref="ProcessDatagram"/>.</summary>
    public Action<ClientSession, byte[]>? SendPacket;

    /// <summary>Fired when a client completes the NMT handshake (nmt_state==4).
    /// Mirrors C++ native_sequencer_->start() at game_server.h:3620.</summary>
    public Action<ClientSession>? NmtComplete;

    /// <summary>AoC repurposes NMT opcode 18 as the client's post-load "world
    /// ready" / join signal (C++ names it NMT_GameSpecific(18)). In the C# enum
    /// 18 is <see cref="NmtOpcode.NetGUIDAssign"/>, so alias it for clarity.</summary>
    private const NmtOpcode NmtWorldReady = (NmtOpcode)18;

    private static readonly Random _rng = new();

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
        Console.Error.WriteLine($"[game] connect {remote} (IntrepidExt={packet.IntrepidExtRaw.Length}B)");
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
        Console.Error.WriteLine($"[game] handshake complete {key} -> Ack");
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

        // NMT control-channel handshake. Mirrors game_server.h native NMT state
        // machine (~3500-3534): drive nmt_state 0->4, replying Challenge/Welcome
        // and keeping the connection alive until the client Join/Ready arrives.
        if (session.NmtState < 4)
        {
            var r = parsed.CreateBunchReader();
            NmtOpcode? op = _nmt.Identify(ref r);
            if (op != null) ProcessNmt(session, op.Value);
        }

        // Fix #36 / M1.4.d equivalent: the client's first non-control
        // (replication) game-data bunch AFTER the NMT join is the "LoadMap
        // complete" signal. The NativeConnectSequencer waits for MapLoaded
        // before emitting the player spawn so the PC ActorOpen isn't dropped
        // while the level is still loading. Mirrors C++ game_server.h:3658
        // (nmt_state>=4 && bunch_bits>0 && nmt_types.empty()).
        if (session.NmtState >= 4 && !session.MapLoaded && parsed.EffectiveBits > parsed.BunchStartBit)
        {
            // The first non-control (replication) bunch after the NMT join is the
            // LoadMap-complete signal (game_server.h:3658, nmt_types.empty()).
            // NMT control bunches always carry bControl=1; a replication bunch is
            // bControl=0 — read just that lead bit rather than the full header,
            // which would over-read ChName on non-control bunches.
            var r = parsed.CreateBunchReader();
            if (r.ReadBit() == 0)
            {
                session.MapLoaded = true;
                Console.Error.WriteLine($"[game] MapLoaded {session.ClientKey} (NmtState={session.NmtState})");
            }
        }

        return null;
    }

    /// <summary>
    /// Advance the NMT handshake for one client packet. Mirrors the C++ native
    /// NMT state machine (game_server.h:3510-3534): Hello->Challenge (state 1),
    /// Login->Welcome (state 2), NetSpeed->keepalive (state 3),
    /// Join/Ready->keepalive + fire NmtComplete (state 4). Any packet that does
    /// not advance the state still gets a keepalive so the client's connection
    /// stays alive.
    /// </summary>
    private void ProcessNmt(ClientSession cs, NmtOpcode op)
    {
        Console.Error.WriteLine($"[game] NMT {cs.ClientKey} op={op} state={cs.NmtState}");
        bool advanced = false;
        if (op == NmtOpcode.Hello && cs.NmtState == 0)
        {
            SendChallenge(cs);
            cs.NmtState = 1;
            advanced = true;
        }
        else if (op == NmtOpcode.Login && cs.NmtState == 1)
        {
            SendWelcome(cs);
            cs.NmtState = 2;
            advanced = true;
        }
        else if (op == NmtOpcode.Netspeed && cs.NmtState >= 2)
        {
            SendKeepalive(cs);
            cs.NmtState = 3;
            advanced = true;
        }
        else if ((op == NmtOpcode.Join || op == NmtWorldReady) && cs.NmtState >= 2)
        {
            SendKeepalive(cs);
            cs.NmtState = 4;
            advanced = true;
            NmtComplete?.Invoke(cs);
        }

        if (!advanced) SendKeepalive(cs);
    }

    private void SendChallenge(ClientSession cs)
    {
        var ctx = new NmtBunchContext { ChSequence = (ushort)(cs.ReliableSeq & 0x3FF), OpensChannel = false };
        string challenge = _rng.Next().ToString("X8");
        var bunch = NmtBuilder.BuildChallenge(ctx, challenge);
        cs.ReliableSeq = (ushort)((cs.ReliableSeq + 1) & 0xFFF);
        SendNmt(cs, bunch);
    }

    private void SendWelcome(ClientSession cs)
    {
        var ctx = new NmtBunchContext { ChSequence = (ushort)(cs.ReliableSeq & 0x3FF), OpensChannel = false };
        var bunch = NmtBuilder.BuildWelcome(
            ctx,
            "/Game/Levels/Verra_World_Master/Verra_World_Master",
            "/Game/GameBlueprints/AoCGameModeBaseBP.AoCGameModeBaseBP_C",
            "");
        cs.ReliableSeq = (ushort)((cs.ReliableSeq + 1) & 0xFFF);
        SendNmt(cs, bunch);
    }

    private void SendNmt(ClientSession cs, Ue5BitWriter bunch)
    {
        if (SendPacket == null) return;
        // Fresh builder per packet: GamePacketBuilder's Ue5BitWriter is stateful
        // and never resets, so reusing one instance concatenates packets.
        var packet = new GamePacketBuilder().BuildGamePacket(cs, bunch.ToArray());
        SendPacket.Invoke(cs, packet);
    }

    private void SendKeepalive(ClientSession cs)
    {
        if (SendPacket == null) return;
        var packet = new GamePacketBuilder().BuildKeepalive(cs);
        SendPacket.Invoke(cs, packet);
    }
}
