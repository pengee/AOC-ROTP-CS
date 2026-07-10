using System.Net;
using Aoc.Services.Tether;
using Aoc.Tether.Wire;

namespace Aoc.Tether;

/// <summary>
/// Pure (socket-free) implementation of the UDP tether ARQ protocol + application
/// handlers. Mirrors <c>TetherServiceImpl</c> (<c>services/tether/tether_service.h</c>).
/// Datagrams are produced through an injected <see cref="ITetherSender"/> so the logic
/// is unit-testable without binding a socket.
/// </summary>
public sealed class TetherProtocol
{
    private readonly TetherSession _session = new();
    private readonly TetherAuthTags _authTags;
    private readonly ITetherSender _sender;
    private readonly string _icsHost;
    private readonly int _icsPort;

    public TetherProtocol(TetherAuthTags authTags, ITetherSender sender,
                          string icsHost = "127.0.0.1", int icsPort = 443)
    {
        _authTags = authTags ?? new TetherAuthTags();
        _sender = sender;
        _icsHost = icsHost;
        _icsPort = icsPort;
    }

    public bool IsConnected => _session.Connected;

    // ── entry point ──────────────────────────────────────────────────────────
    public void HandlePacket(ReadOnlySpan<byte> datagram, IPEndPoint peer)
    {
        if (datagram.Length < TetherHeader.HeaderSize) return;
        var hdr = TetherHeader.Decode(datagram);
        if (!hdr.IsValid) return;

        var payload = datagram.Slice(TetherHeader.HeaderSize);
        switch (hdr.MsgId)
        {
            case TetherMsgId.Connect:
                OnConnect(hdr, payload, peer);
                break;
            case TetherMsgId.Data:
                if (_session.Connected && _session.SessionId == hdr.SessionId)
                    OnData(hdr, payload);
                break;
            case TetherMsgId.Ack:
                break; // no retransmit tracking needed in the emulator
            case TetherMsgId.AskWindow:
                if (_session.Connected && _session.SessionId == hdr.SessionId)
                    OnAskWindow(hdr);
                break;
            case TetherMsgId.TellWindow:
                if (_session.Connected && _session.SessionId == hdr.SessionId)
                    _session.WindowSize = hdr.WindowSize;
                break;
        }
    }

    // ── ARQ handlers ──────────────────────────────────────────────────────────
    private void OnConnect(TetherHeader hdr, ReadOnlySpan<byte> payload, IPEndPoint peer)
    {
        // Connect payload: [int32BE addrLen + addr] [int32BE pidLen + pid] (pid only if ver>=2)
        int off = 0;
        if (off + 4 <= payload.Length)
        {
            int alen = (int)ReadUInt32(payload, off); off += 4;
            if (off + alen <= payload.Length) off += alen; // remote_addr (unused)
        }
        if (hdr.Version >= 2 && off + 4 <= payload.Length)
        {
            int pil = (int)ReadUInt32(payload, off); off += 4;
            if (off + pil <= payload.Length) off += pil;   // processor_id (unused)
        }

        _session.SessionId = hdr.SessionId;
        _session.RecvSeq = hdr.SequenceNumber;
        _session.SendSeq = 0;
        _session.WindowSize = hdr.WindowSize > 0 ? hdr.WindowSize : 64;
        _session.Version = hdr.Version;
        _session.ConnectionInfoPushed = false;
        _session.Peer = peer;
        _session.Connected = true;

        Send(PktConnectResponse());
    }

    private void OnData(TetherHeader hdr, ReadOnlySpan<byte> payload)
    {
        _session.RecvSeq = hdr.SequenceNumber;
        Send(PktAck());

        if (payload.Length == 0) return;

        var msg = TetherMessage.Decode(payload);
        if (!msg.Tags.TryGetValue("message_type_name", out var type)) return;

        switch (type)
        {
            case "request_open_session": HandleOpenSession(msg); break;
            case "request_close_session": HandleCloseSession(msg); break;
            case "request_echo": HandleEcho(msg); break;
            case "request_game_client_connection_info": SendConnectionInfo(); break;
        }
    }

    // ── application message handlers ───────────────────────────────────────────
    private void HandleOpenSession(TetherMessage req)
    {
        // seq=0: echo of the request (message_type_name stays "request_open_session") + auth tags.
        var echo = new TetherMessage { DataString = req.DataString, DataBytes = req.DataBytes };
        foreach (var (k, v) in req.Tags) echo.Tags[k] = v;
        _authTags.ApplyTo(echo.Tags);
        Send(PktData(echo.Encode()));

        // seq=1: the proper reply_open_session the client is waiting for.
        var reply = new TetherMessage();
        reply.Tags["message_type_name"] = "reply_open_session";
        reply.Tags["type"] = "reply_open_session";
        reply.Tags["result"] = "ok";
        _authTags.ApplyTo(reply.Tags);
        Send(PktData(reply.Encode()));
    }

    private void HandleCloseSession(TetherMessage req)
    {
        var reply = new TetherMessage();
        reply.Tags["message_type_name"] = "reply_close_session";
        reply.Tags["type"] = "reply_close_session";
        Send(PktData(reply.Encode()));
        _session.Connected = false;
    }

    private void HandleEcho(TetherMessage req)
    {
        var reply = new TetherMessage { DataString = req.DataString, DataBytes = req.DataBytes };
        foreach (var (k, v) in req.Tags) reply.Tags[k] = v;
        reply.Tags["message_type_name"] = "reply_echo";
        reply.Tags["type"] = "reply_echo";
        Send(PktData(reply.Encode()));
    }

    private void OnAskWindow(TetherHeader hdr)
    {
        long wanted = hdr.NextExpectedRecvSeq;
        if (wanted < _session.SendSeq)
        {
            var payload = _session.GetSent(wanted);
            if (payload != null)
            {
                Send(PktDataRetransmit(wanted, payload));
                return;
            }
            Send(PktTellWindow());
        }
        else
        {
            if (!_session.ConnectionInfoPushed)
            {
                _session.ConnectionInfoPushed = true;
                SendConnectionInfo();
            }
            else
            {
                Send(PktTellWindow());
            }
        }
    }

    // ── connection_info reply (advertises the ICS gRPC endpoint) ────────────────
    private void SendConnectionInfo()
    {
        var port_s = _icsPort.ToString();
        var endpoint = $"{_icsHost}:{port_s}";
        var msg = new TetherMessage();
        msg.Tags["message_type_name"] = "reply_game_client_connection_info";
        msg.Tags["type"] = "reply_game_client_connection_info";
        msg.Tags["result"] = "ok";
        msg.Tags["ics_host"] = _icsHost;
        msg.Tags["ics_port"] = port_s;
        msg.Tags["ics_endpoint"] = endpoint;
        msg.Tags["ics_address"] = endpoint;
        msg.Tags["connection_address"] = endpoint;
        msg.Tags["connection_host"] = _icsHost;
        msg.Tags["connection_port"] = port_s;
        Send(PktData(msg.Encode()));
    }

    // ── packet builders ────────────────────────────────────────────────────────
    private byte[] PktConnectResponse()
    {
        var h = new TetherHeader
        {
            MagicNumber = TetherHeader.BuildMagic(_session.Version, TetherMsgId.Connect),
            SessionId = _session.SessionId,
            WindowSize = 64,
            SequenceNumber = 0,
            NextExpectedRecvSeq = _session.RecvSeq,
            TimestampMsec = NowMsec(),
        };
        var pkt = new byte[TetherHeader.HeaderSize + (_session.Version >= 2 ? 4 + 15 : 0)];
        h.Encode(pkt);
        if (_session.Version >= 2)
        {
            const string pid = "launcher-id-101";
            WriteUInt32(pkt, TetherHeader.HeaderSize, 15);
            var pidBytes = System.Text.Encoding.ASCII.GetBytes(pid);
            pidBytes.CopyTo(pkt, TetherHeader.HeaderSize + 4);
        }
        return pkt;
    }

    private byte[] PktAck()
    {
        var h = new TetherHeader
        {
            MagicNumber = TetherHeader.BuildMagic(_session.Version, TetherMsgId.Ack),
            SessionId = _session.SessionId,
            WindowSize = 64,
            SequenceNumber = _session.RecvSeq,
            NextExpectedRecvSeq = _session.RecvSeq + 1,
            TimestampMsec = NowMsec(),
        };
        var pkt = new byte[TetherHeader.HeaderSize];
        h.Encode(pkt);
        return pkt;
    }

    private byte[] PktTellWindow()
    {
        var h = new TetherHeader
        {
            MagicNumber = TetherHeader.BuildMagic(_session.Version, TetherMsgId.TellWindow),
            SessionId = _session.SessionId,
            WindowSize = 64,
            NextExpectedRecvSeq = _session.RecvSeq + 1,
            TimestampMsec = NowMsec(),
        };
        var pkt = new byte[TetherHeader.HeaderSize];
        h.Encode(pkt);
        return pkt;
    }

    private byte[] PktData(byte[] payload)
    {
        var h = new TetherHeader
        {
            MagicNumber = TetherHeader.BuildMagic(_session.Version, TetherMsgId.Data),
            SessionId = _session.SessionId,
            WindowSize = 64,
            DataLength = (ushort)payload.Length,
            SequenceNumber = _session.SendSeq++,
            NextExpectedRecvSeq = _session.RecvSeq + 1,
            TimestampMsec = NowMsec(),
        };
        _session.StoreSent(h.SequenceNumber, payload);
        var pkt = new byte[TetherHeader.HeaderSize + payload.Length];
        h.Encode(pkt);
        payload.CopyTo(pkt, TetherHeader.HeaderSize);
        return pkt;
    }

    private byte[] PktDataRetransmit(long seq, byte[] payload)
    {
        var h = new TetherHeader
        {
            MagicNumber = TetherHeader.BuildMagic(_session.Version, TetherMsgId.Data),
            SessionId = _session.SessionId,
            WindowSize = 64,
            DataLength = (ushort)payload.Length,
            SequenceNumber = seq,
            NextExpectedRecvSeq = _session.RecvSeq + 1,
            TimestampMsec = NowMsec(),
        };
        var pkt = new byte[TetherHeader.HeaderSize + payload.Length];
        h.Encode(pkt);
        payload.CopyTo(pkt, TetherHeader.HeaderSize);
        return pkt;
    }

    private void Send(byte[] pkt) => _sender.Send(_session.Peer!, pkt);

    private static long NowMsec() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    private static uint ReadUInt32(ReadOnlySpan<byte> s, int o) =>
        (uint)s[o] << 24 | (uint)s[o + 1] << 16 | (uint)s[o + 2] << 8 | s[o + 3];

    private static void WriteUInt32(Span<byte> d, int o, uint v)
    {
        d[o] = (byte)(v >> 24); d[o + 1] = (byte)(v >> 16);
        d[o + 2] = (byte)(v >> 8); d[o + 3] = (byte)v;
    }
}
