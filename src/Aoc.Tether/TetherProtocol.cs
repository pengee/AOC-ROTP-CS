using Aoc.Services.Tether;
using Aoc.Tether.Wire;
using System.Net;
using Aoc.Services;

namespace Aoc.Tether
{
    /// <summary>
    /// Pure (socket-free) implementation of the UDP tether ARQ protocol + application
    /// handlers. Mirrors <c>TetherServiceImpl</c> (<c>services/tether/tether_service.h</c>).
    /// Datagrams are produced through an injected <see cref="ITetherSender"/> so the logic
    /// is unit-testable without binding a socket.
    /// </summary>
    public sealed class TetherProtocol
    {
        // Single ARQ session state — a new Connect replaces any previous session.
        private readonly TetherSession _session = new();

        // Auth tags injected into reply messages (auth_token, etc.).
        private readonly TetherAuthTags _authTags;

        // Datagram sink — allows unit testing without a real socket.
        private readonly ITetherSender _sender;

        // ICS gRPC endpoint host advertised in reply_game_client_connection_info.
        private readonly string _icsHost;

        // ICS gRPC endpoint port advertised in reply_game_client_connection_info.
        private readonly int _icsPort;

        /// <summary>
        /// Constructs a TetherProtocol with the given auth tags, datagram sender, and
        /// ICS endpoint. Default endpoint is 127.0.0.1:443.
        /// </summary>
        /// <param name="authTags">Auth tags injected into reply messages</param>
        /// <param name="sender">Datagram sink for sending packets</param>
        /// <param name="icsHost">ICS gRPC endpoint host</param>
        /// <param name="icsPort">ICS gRPC endpoint port</param>
        public TetherProtocol(TetherAuthTags authTags, ITetherSender sender, string icsHost = "127.0.0.1", int icsPort = 443)
        {
            _authTags = authTags ?? new TetherAuthTags();
            _sender = sender;
            _icsHost = icsHost;
            _icsPort = icsPort;
        }

        /// <summary>
        /// Returns a human-readable name for a TetherMsgId value, used in debug logging.
        /// </summary>
        private static string GetMessageName(TetherMsgId id) => id switch
        {
            TetherMsgId.Data => "Data",
            TetherMsgId.Ack => "ACK",
            TetherMsgId.AskWindow => "AskWindow",
            TetherMsgId.TellWindow => "TellWindow",
            TetherMsgId.Connect => "Connect",
            _ => "?",
        };
    
        // True after a Connect handshake completes.
        public bool IsConnected => _session.Connected;
    
        /// <summary>
        /// Sends a packet through the injected sender to the current session peer.
        /// </summary>
        private void Send(byte[] packet) => _sender.Send(_session.Peer!, packet);

        /// <summary>
        /// Returns the current UTC timestamp as Unix milliseconds.
        /// </summary>
        private static long CurrentTimestamp() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        /// <summary>
        /// Reads 4 big-endian bytes at the given offset as a uint32.
        /// </summary>
        private static uint ReadUInt32(ReadOnlySpan<byte> data, int offset) => (uint)data[offset] << 24 | (uint)data[offset + 1] << 16 | (uint)data[offset + 2] << 8 | data[offset + 3];

        /// <summary>
        /// Writes a uint32 as 4 big-endian bytes at the given offset.
        /// </summary>
        private static void WriteUInt32(Span<byte> data, int offset, uint signedValue)
        {
            data[offset] = (byte) (signedValue >> 24); data[offset + 1] = (byte) (signedValue >> 16);
            data[offset + 2] = (byte) (signedValue >> 8); data[offset + 3] = (byte) signedValue;
        }
    
        /// <summary>
        /// Handles an incoming datagram: decodes the header, validates the magic number,
        /// dispatches to the appropriate handler based on message type. Silently drops
        /// undersized or invalid packets.
        /// </summary>
        /// <param name="datagram">The raw UDP datagram bytes</param>
        /// <param name="peer">The source IPEndPoint of the datagram</param>
        public void HandlePacket(ReadOnlySpan<byte> datagram, IPEndPoint peer)
        {
            if (datagram.Length < TetherHeader.HeaderSize) { return; }

            TetherHeader header = TetherHeader.Decode(datagram);
            if (!header.IsValid)
            {
                Console.Error.WriteLine($"[Tether] << Invalid Header ({datagram.Length} len)");
                return;
            }

            Console.Error.WriteLine($"[Tether] << {GetMessageName(header.MsgId)} (Session={header.SessionId} Sequence={header.SequenceNumber} Next={header.NextExpectedReceiveSequence} Window={header.WindowSize} Version={header.Version})");

            ReadOnlySpan<byte> payload = datagram[TetherHeader.HeaderSize..];
            switch (header.MsgId)
            {
                case TetherMsgId.Connect:
                    OnConnect(header, payload, peer);
                    break;
                case TetherMsgId.Data:
                    // Data packets are only accepted after Connect and for the current session.
                    if (_session.Connected && _session.SessionId == header.SessionId)
                    {
                        OnData(header, payload);
                    }
                    break;
                // No retransmit tracking needed in the emulator — Ack is acknowledged implicitly.
                case TetherMsgId.Ack:
                    break;
                case TetherMsgId.AskWindow:
                    // Client asks what the server has sent; triggers retransmit or connection_info push.
                    if (_session.Connected && _session.SessionId == header.SessionId)
                    {
                        OnAskWindow(header);
                    }
                    break;
                case TetherMsgId.TellWindow:
                    // Peer informs us of its send window size.
                    if (_session.Connected && _session.SessionId == header.SessionId)
                    {
                        _session.WindowSize = header.WindowSize;
                    }
                    break;
                default:
                    Console.WriteLine($"[Tether] UNHANDLED MSG {header.MsgId}");
                    break;
            }
        }

        #region ARQHandlers
        /// <summary>
        /// Handles a Connect datagram: parses the Connect payload (remote_addr + optional
        /// processor_id), initializes session state, and sends a Connect response with the
        /// launcher ID trailer for protocol version >= 2.
        /// </summary>
        private void OnConnect(TetherHeader header, ReadOnlySpan<byte> payload, IPEndPoint peer)
        {
            int off = 0;
            if (off + 4 <= payload.Length)
            {
                // Parse remote_addr length and skip the address bytes (unused by emulator).
                int alen = (int) ReadUInt32(payload, off);
                off += 4;
            
                if (off + alen <= payload.Length)
                {
                    off += alen;
                }
            }

            // Version >= 2 includes an optional processor_id trailer.
            if (header.Version >= 2 && off + 4 <= payload.Length)
            {
                int pil = (int) ReadUInt32(payload, off);
                off += 4;
            
                if (off + pil <= payload.Length)
                {
                    // processor_id (unused by emulator).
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

        /// <summary>
        /// Handles a Data datagram: acknowledges receipt, decodes the application-level
        /// message, and dispatches to the appropriate handler based on message_type_name tag.
        /// </summary>
        private void OnData(TetherHeader header, ReadOnlySpan<byte> payload)
        {
            _session.ReceiveSequence = header.SequenceNumber;
            Send(PacketAck());

            if (payload.Length == 0) { return; }

            TetherMessage message = TetherMessage.Decode(payload);
            Console.Error.WriteLine("[Tether] << Message tags={0} data_string={1}B data_bytes={2}B", message.Tags.Count, message.DataString.Length, message.DataBytes.Length);

            foreach ((string k, string v) in message.Tags)
            {
                Console.Error.WriteLine("[Tether] << {0}={1}", k, v);
            }

            // All application messages must carry a message_type_name tag.
            if (!message.Tags.TryGetValue(ProtocolStrings.TetherTagKeys.MessageTypeName, out string? type)) { return; }

            Console.Error.WriteLine("[Tether] >> Dispatch '{0}'", type);

            switch (type)
            {
                case ProtocolStrings.TetherMessageTypes.TetherRequestOpenSession:
                    HandleOpenSession(message);
                    break;
                case ProtocolStrings.TetherMessageTypes.TetherRequestCloseSession:
                    HandleCloseSession(message);
                    break;
                case ProtocolStrings.TetherMessageTypes.TetherRequestEcho:
                    HandleEcho(message);
                    break;
                case ProtocolStrings.TetherMessageTypes.TetherRequestConnectionInfo:
                    SendConnectionInfo(message);
                    break;
            }
        }
        #endregion
    
        #region AppMessageHandlers
        /// <summary>
        /// Handles request_open_session: sends seq=0 (echo of the request with auth tags injected)
        /// followed by seq=1 (reply_open_session with result=ok and auth tags). This two-packet
        /// response is what the client expects to complete the session handshake.
        /// </summary>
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
                    [ProtocolStrings.TetherTagKeys.MessageTypeName] = ProtocolStrings.TetherMessageTypes.TetherReplyOpenSession,
                    [ProtocolStrings.TetherTagKeys.Type] = ProtocolStrings.TetherMessageTypes.TetherReplyOpenSession,
                    [ProtocolStrings.TetherTagKeys.Result] = "ok"
                }
            };
            _authTags.ApplyTo(reply.Tags);
            Send(PacketData(reply.Encode()));
        }

        /// <summary>
        /// Handles request_close_session: sends reply_close_session and transitions the
        /// session to disconnected state.
        /// </summary>
        private void HandleCloseSession(TetherMessage message)
        {
            TetherMessage reply = new TetherMessage
            {
                Tags =
                {
                    [ProtocolStrings.TetherTagKeys.MessageTypeName] = ProtocolStrings.TetherMessageTypes.TetherReplyCloseSession,
                    [ProtocolStrings.TetherTagKeys.Type] = ProtocolStrings.TetherMessageTypes.TetherReplyCloseSession
                }
            };
            Send(PacketData(reply.Encode()));
            _session.Connected = false;
        }

        /// <summary>
        /// Handles request_echo: mirrors back all request tags and payload data with
        /// message_type_name changed to "reply_echo".
        /// </summary>
        private void HandleEcho(TetherMessage message)
        {
            TetherMessage reply = new TetherMessage { DataString = message.DataString, DataBytes = message.DataBytes };
            foreach ((string k, string v) in message.Tags)
            {
                reply.Tags[k] = v;
            }
            reply.Tags[ProtocolStrings.TetherTagKeys.MessageTypeName] = ProtocolStrings.TetherMessageTypes.TetherReplyEcho;
            reply.Tags[ProtocolStrings.TetherTagKeys.Type] = ProtocolStrings.TetherMessageTypes.TetherReplyEcho;
            Send(PacketData(reply.Encode()));
        }

        /// <summary>
        /// Handles AskWindow: if the client wants a sequence already sent, retransmits it;
        /// otherwise if connection_info hasn't been pushed yet, pushes it proactively;
        /// else sends TellWindow to acknowledge the peer's window.
        /// </summary>
        private void OnAskWindow(TetherHeader header)
        {
            long wanted = header.NextExpectedReceiveSequence;
            if (wanted < _session.SendSequence)
            {
                // Client is asking for a packet we already sent — retransmit it.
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
                // Client is asking for a future sequence — proactively push connection_info.
                if (!_session.ConnectionInfoPushed)
                {
                    _session.ConnectionInfoPushed = true;
                    Console.Error.WriteLine("[Tether] >> AskWindow -> reply_game_client_connection_info (ICS={0}:{1})", _icsHost, _icsPort);
                    SendConnectionInfo(null);
                }
                else
                {
                    Send(PacketTellWindow());
                }
            }
        }
        #endregion
    
        /// <summary>
        /// Sends a reply_game_client_connection_info Data packet containing the ICS host,
        /// port, and endpoint. Echoes request tags when a request message is provided.
        /// Called either from AskWindow (proactive push) or in response to a direct
        /// request_game_client_connection_info.
        /// </summary>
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
                {
                    reply.Tags[k] = v;
                }
            }
        
            reply.Tags[ProtocolStrings.TetherTagKeys.MessageTypeName]   = ProtocolStrings.TetherMessageTypes.TetherReplyConnectionInfo;
            reply.Tags[ProtocolStrings.TetherTagKeys.Type]              = ProtocolStrings.TetherMessageTypes.TetherReplyConnectionInfo;
            reply.Tags[ProtocolStrings.TetherTagKeys.Result]            = "ok";
            reply.Tags[ProtocolStrings.TetherTagKeys.IcsHost]           = _icsHost;
            reply.Tags[ProtocolStrings.TetherTagKeys.IcsPort]           = port;
            reply.Tags[ProtocolStrings.TetherTagKeys.IcsEndpoint]       = endpoint;
            reply.Tags[ProtocolStrings.TetherTagKeys.IcsAddress]        = endpoint;
            reply.Tags[ProtocolStrings.TetherTagKeys.ConnectionAddress] = endpoint;
            reply.Tags[ProtocolStrings.TetherTagKeys.ConnectionHost]    = _icsHost;
            reply.Tags[ProtocolStrings.TetherTagKeys.ConnectionPort]    = port;
            Send(PacketData(reply.Encode()));
        }

        #region PacketBuilders
        /// <summary>
        /// Builds a Connect response: header with seq=0, plus an optional launcher ID
        /// trailer (4-byte length + "launcher-id-101") for protocol version >= 2.
        /// </summary>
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

            if (_session.Version < 2)
            {
                return packetBytes;
            }
        
            const string pid = ProtocolStrings.LauncherIdTrailer;
            WriteUInt32(packetBytes, TetherHeader.HeaderSize, 15);
            byte[] pidBytes = System.Text.Encoding.ASCII.GetBytes(pid);
            pidBytes.CopyTo(packetBytes, TetherHeader.HeaderSize + 4);
            return packetBytes;
        }

        /// <summary>
        /// Builds an Ack packet: header with msg=Ack, seq=receiveSequence, next=receiveSequence+1.
        /// </summary>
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

        /// <summary>
        /// Builds a TellWindow packet: header with msg=TellWindow, next=receiveSequence+1.
        /// Informs the peer of our current receive position.
        /// </summary>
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

        /// <summary>
        /// Builds a Data packet: increments sendSequence, stores the payload in the
        /// retransmit ring buffer, then encodes header + payload.
        /// </summary>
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

        /// <summary>
        /// Builds a retransmitted Data packet at the given sequence number (no ring buffer store).
        /// </summary>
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
        #endregion
    }
}
