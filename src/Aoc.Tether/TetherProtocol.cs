using Aoc.Services.Tether;
using Aoc.Tether.Wire;
using System.Net;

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

    public TetherProtocol(TetherAuthTags authTags, ITetherSender sender, string icsHost = "127.0.0.1", int icsPort = 443)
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
        if (datagram.Length < TetherHeader.HeaderSize) { return; }
        
        TetherHeader header = TetherHeader.Decode(datagram);
        if (!header.IsValid) { return; }

        Console.Error.WriteLine("[Tether] << {0} {1} session={2} seq={3} next={4} window={5} ver={6}",
            peer, MessageName(header.MsgId), header.SessionId, header.SequenceNumber,
            header.NextExpectedReceiveSequence, header.WindowSize, header.Version);

        ReadOnlySpan<byte> payload = datagram[TetherHeader.HeaderSize..];
        switch (header.MsgId)
        {
            case TetherMsgId.Connect:
                OnConnect(header, payload, peer);
                break;
            case TetherMsgId.Data:
                if (_session.Connected && _session.SessionId == header.SessionId)
                {
                    OnData(header, payload);
                }
                break;
            // no retransmit tracking needed in the emulator
            case TetherMsgId.Ack:
                break;
            case TetherMsgId.AskWindow:
                if (_session.Connected && _session.SessionId == header.SessionId)
                {
                    OnAskWindow(header);
                }
                break;
            case TetherMsgId.TellWindow:
                if (_session.Connected && _session.SessionId == header.SessionId)
                {
                    _session.WindowSize = header.WindowSize;
                }
                break;
        }
    }

    // ── ARQ handlers ──────────────────────────────────────────────────────────
    
    private void OnConnect(TetherHeader header, ReadOnlySpan<byte> payload, IPEndPoint peer)
    {
        int off = 0;
        if (off + 4 <= payload.Length)
        {
            int alen = (int)ReadUInt32(payload, off); off += 4;
            if (off + alen <= payload.Length)
            {
                // remote_addr (unused)
                off += alen;
            } 
        }
        
        if (header.Version >= 2 && off + 4 <= payload.Length)
        {
            int pil = (int)ReadUInt32(payload, off); off += 4;
            if (off + pil <= payload.Length)
            {
                // processor_id (unused)
                off += pil;
            }
        }

        _session.SessionId = header.SessionId;
        _session.ReceiveSequence = header.SequenceNumber;
        _session.SendSequence = 0;
        _session.WindowSize = header.WindowSize > 0 ? header.WindowSize : 64;
        _session.Version = header.Version;
        _session.ConnectionInfoPushed = false;
        _session.Peer = peer;
        _session.Connected = true;

        Send(PacketConnectResponse());
        Console.Error.WriteLine("[Tether] << >> Session {0} established (ver={1} window={2})", _session.SessionId, _session.Version, _session.WindowSize);
    }

    private void OnData(TetherHeader header, ReadOnlySpan<byte> payload)
    {
        _session.ReceiveSequence = header.SequenceNumber;
        Send(PacketAck());

        if (payload.Length == 0) { return; }

        TetherMessage message = TetherMessage.Decode(payload);
        Console.Error.WriteLine("[Tether] << Message tags={0} data_string={1}B data_bytes={2}B", message.Tags.Count, message.DataString.Length, message.DataBytes.Length);
        
        foreach ((string k, string v) in message.Tags)
        {
            Console.Error.WriteLine("[Tether]   [{0}] = '{1}'", k, v);
        }

        if (!message.Tags.TryGetValue("message_type_name", out string? type)) { return; }

        Console.Error.WriteLine("[Tether] >> Dispatch '{0}'", type);

        switch (type)
        {
            case "request_open_session":
                HandleOpenSession(message);
                break;
            case "request_close_session":
                HandleCloseSession(message);
                break;
            case "request_echo":
                HandleEcho(message);
                break;
            case "request_game_client_connection_info":
                SendConnectionInfo(message);
                break;
        }
    }

    // ── application message handlers ───────────────────────────────────────────
    
    private void HandleOpenSession(TetherMessage message)
    {
        Console.Error.WriteLine("[Tether] >> open_session: sending seq=0 (echo) + seq=1 (reply_open_session)");

        // seq=0: echo of the request (message_type_name stays "request_open_session") + auth tags.
        TetherMessage echo = new TetherMessage { DataString = message.DataString, DataBytes = message.DataBytes };
        foreach ((string k, string v) in message.Tags)
        {
            echo.Tags[k] = v;
        }
        _authTags.ApplyTo(echo.Tags);
        Send(PacketData(echo.Encode()));

        // seq=1: the proper reply_open_session the client is waiting for.
        TetherMessage reply = new TetherMessage
        {
            Tags =
            {
                ["message_type_name"] = "reply_open_session",
                ["type"] = "reply_open_session",
                ["result"] = "ok"
            }
        };
        _authTags.ApplyTo(reply.Tags);
        Send(PacketData(reply.Encode()));
    }

    private void HandleCloseSession(TetherMessage message)
    {
        TetherMessage reply = new TetherMessage
        {
            Tags =
            {
                ["message_type_name"] = "reply_close_session",
                ["type"] = "reply_close_session"
            }
        };
        Send(PacketData(reply.Encode()));
        _session.Connected = false;
    }

    private void HandleEcho(TetherMessage message)
    {
        TetherMessage reply = new TetherMessage { DataString = message.DataString, DataBytes = message.DataBytes };
        foreach ((string k, string v) in message.Tags)
        {
            reply.Tags[k] = v;
        }
        reply.Tags["message_type_name"] = "reply_echo";
        reply.Tags["type"] = "reply_echo";
        Send(PacketData(reply.Encode()));
    }

    private void OnAskWindow(TetherHeader header)
    {
        long wanted = header.NextExpectedReceiveSequence;
        if (wanted < _session.SendSequence)
        {
            byte[]? payload = _session.GetSent(wanted);
            if (payload != null)
            {
                Send(RetransmitPacketData(wanted, payload));
                return;
            }
            Send(PacketTellWindow());
        }
        else
        {
            if (!_session.ConnectionInfoPushed)
            {
                _session.ConnectionInfoPushed = true;
                Console.Error.WriteLine("[Tether] >> AskWindow: pushing reply_game_client_connection_info (ICS={0}:{1})", _icsHost, _icsPort);
                SendConnectionInfo(null);
            }
            else
            {
                Send(PacketTellWindow());
            }
        }
    }

    // ── connection_info reply (advertises the ICS gRPC endpoint) ────────────────
    
    private void SendConnectionInfo(TetherMessage? req = null)
    {
        string port = _icsPort.ToString();
        string endpoint = $"{_icsHost}:{port}";
        Console.Error.WriteLine("[Tether] >> connection_info: advertising ICS {0}:{1}", _icsHost, _icsPort);
        TetherMessage reply = new TetherMessage
        {
            DataString = req?.DataString ?? string.Empty,
            DataBytes = req?.DataBytes ?? Array.Empty<byte>()
        };
        if (req != null)
        {
            foreach ((string k, string v) in req.Tags)
                reply.Tags[k] = v;
        }
        reply.Tags["message_type_name"]  = "reply_game_client_connection_info";
        reply.Tags["type"]               = "reply_game_client_connection_info";
        reply.Tags["result"]             = "ok";
        reply.Tags["ics_host"]           = _icsHost;
        reply.Tags["ics_port"]           = port;
        reply.Tags["ics_endpoint"]       = endpoint;
        reply.Tags["ics_address"]        = endpoint;
        reply.Tags["connection_address"] = endpoint;
        reply.Tags["connection_host"]    = _icsHost;
        reply.Tags["connection_port"]    = port;
        Send(PacketData(reply.Encode()));
    }

    // ── packet builders ────────────────────────────────────────────────────────
    private byte[] PacketConnectResponse()
    {
        TetherHeader header = new TetherHeader
        {
            MagicNumber = TetherHeader.BuildMagic(_session.Version, TetherMsgId.Connect),
            SessionId = _session.SessionId,
            WindowSize = 64,
            SequenceNumber = 0,
            NextExpectedReceiveSequence = _session.ReceiveSequence,
            Timestamp = CurrentTimestamp(),
        };
        
        byte[] packetBytes = new byte[TetherHeader.HeaderSize + (_session.Version >= 2 ? 4 + 15 : 0)];
        header.Encode(packetBytes);
        
        if (_session.Version >= 2)
        {
            const string pid = "launcher-id-101";
            WriteUInt32(packetBytes, TetherHeader.HeaderSize, 15);
            byte[] pidBytes = System.Text.Encoding.ASCII.GetBytes(pid);
            pidBytes.CopyTo(packetBytes, TetherHeader.HeaderSize + 4);
        }
        return packetBytes;
    }

    private byte[] PacketAck()
    {
        TetherHeader header = new TetherHeader
        {
            MagicNumber = TetherHeader.BuildMagic(_session.Version, TetherMsgId.Ack),
            SessionId = _session.SessionId,
            WindowSize = 64,
            SequenceNumber = _session.ReceiveSequence,
            NextExpectedReceiveSequence = _session.ReceiveSequence + 1,
            Timestamp = CurrentTimestamp(),
        };
        
        byte[] packetBytes = new byte[TetherHeader.HeaderSize];
        header.Encode(packetBytes);
        return packetBytes;
    }

    private byte[] PacketTellWindow()
    {
        TetherHeader header = new TetherHeader
        {
            MagicNumber = TetherHeader.BuildMagic(_session.Version, TetherMsgId.TellWindow),
            SessionId = _session.SessionId,
            WindowSize = 64,
            NextExpectedReceiveSequence = _session.ReceiveSequence + 1,
            Timestamp = CurrentTimestamp()
        };
        
        byte[] packetTellWindow = new byte[TetherHeader.HeaderSize];
        header.Encode(packetTellWindow);
        return packetTellWindow;
    }

    private byte[] PacketData(byte[] payload)
    {
        TetherHeader header = new TetherHeader
        {
            MagicNumber = TetherHeader.BuildMagic(_session.Version, TetherMsgId.Data),
            SessionId = _session.SessionId,
            WindowSize = 64,
            DataLength = (ushort)payload.Length,
            SequenceNumber = _session.SendSequence++,
            NextExpectedReceiveSequence = _session.ReceiveSequence + 1,
            Timestamp = CurrentTimestamp(),
        };
        
        _session.StoreSent(header.SequenceNumber, payload);
        byte[] packetBytes = new byte[TetherHeader.HeaderSize + payload.Length];
        header.Encode(packetBytes);
        payload.CopyTo(packetBytes, TetherHeader.HeaderSize);
        return packetBytes;
    }

    private byte[] RetransmitPacketData(long seq, byte[] payload)
    {
        TetherHeader header = new TetherHeader
        {
            MagicNumber = TetherHeader.BuildMagic(_session.Version, TetherMsgId.Data),
            SessionId = _session.SessionId,
            WindowSize = 64,
            DataLength = (ushort)payload.Length,
            SequenceNumber = seq,
            NextExpectedReceiveSequence = _session.ReceiveSequence + 1,
            Timestamp = CurrentTimestamp(),
        };
        
        byte[] packetBytes = new byte[TetherHeader.HeaderSize + payload.Length];
        header.Encode(packetBytes);
        payload.CopyTo(packetBytes, TetherHeader.HeaderSize);
        return packetBytes;
    }

    private void Send(byte[] packet) => _sender.Send(_session.Peer!, packet);

    private static long CurrentTimestamp() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

    private static uint ReadUInt32(ReadOnlySpan<byte> data, int offset) => (uint)data[offset] << 24 | (uint)data[offset + 1] << 16 | (uint)data[offset + 2] << 8 | data[offset + 3];

    private static void WriteUInt32(Span<byte> data, int offset, uint signedValue)
    {
        data[offset] = (byte)(signedValue >> 24); data[offset + 1] = (byte)(signedValue >> 16);
        data[offset + 2] = (byte)(signedValue >> 8); data[offset + 3] = (byte)signedValue;
    }

    private static string MessageName(TetherMsgId id) => id switch
    {
        TetherMsgId.Data => "Data",
        TetherMsgId.Ack => "ACK",
        TetherMsgId.AskWindow => "AskWindow",
        TetherMsgId.TellWindow => "TellWindow",
        TetherMsgId.Connect => "Connect",
        _ => "?",
    };
}
