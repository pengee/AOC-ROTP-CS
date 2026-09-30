using System.Buffers.Binary;

namespace Aoc.GameServer.Replay
{
    /// <summary>
    /// One captured S→C packet from a real server relay session, plus the metadata
    /// needed to re-emit it in a local emulation session. Byte-for-byte port of the
    /// C++ ReplayPacketInfo (game_server.h:419).
    /// </summary>
    public sealed class ReplayPacket
    {
        // Relative to first packet.
        public uint TimestampMs;
        public ushort OriginalSeq;
        public ushort OriginalAck;
        // Bit offset (within Raw) where bunch data starts. LEGACY fixture metadata:
        // generated with the old unconditional-ServerFrame outer model, so on hpi=0
        // packets it is +1 bit (and +9 with a phantom frame byte) past the client's
        // true stream start (P1.4q-3). OWNED BY ReplayPacketBuilder (byte-verbatim
        // rebuild, live-verified) — do NOT "fix" it in place. Every GT/decoder walk
        // must self-parse via PacketParser.ParseOuterHeader + walk to TotalBits−1.
        public ushort BunchStartBit;
        // Number of bunch data bits (same legacy bias: TotalBits − BunchStartBit).
        public ushort BunchBits;
        public byte HasPktInfo;
        public byte HasSrvFrame;
        public byte FrameTime;
        public ushort Jitter;
        public byte HistCount;
        // Full original packet bytes.
        public byte[] Raw = [];
    }

    /// <summary>
    /// Loader for the YLPR replay file format ('RPLY', version 1): the S→C capture
    /// fixture used by the parent project to bootstrap the client into the world.
    /// Byte-for-byte port of ReplayData::load (game_server.h:433-525).
    ///
    /// Header layout (little-endian):
    ///   magic(4) version(4) count(4)
    ///   server_custom_field(6) client_custom_field(6)
    ///   session_id(1) client_id(1) initial_seq(2) initial_ack(2) reserved(4)
    ///
    /// Per packet:
    ///   timestamp_ms(4) raw_size(2) original_seq(2) original_ack(2)
    ///   bunch_start_bit(2) bunch_bits(2)
    ///   has_pkt_info(1) has_srv_frame(1) frame_time(1) jitter(2) hist_count(1)
    ///   raw bytes(raw_size)
    /// </summary>
    public sealed class ReplayData
    {
        public const uint Magic = 0x52504C59; // 'RPLY'
        public const uint Version = 1;
        public const int MaxRawSize = 65000;
        public const int HeaderSize = 34;

        public uint PacketCount { get; private set; }
        public byte[] ServerCustomField { get; } = new byte[6];
        public byte[] ClientCustomField { get; } = new byte[6];
        public byte SessionId { get; private set; }
        public byte ClientId { get; private set; }
        public ushort InitialSeq { get; private set; }
        public ushort InitialAck { get; private set; }
        public List<ReplayPacket> Packets { get; } = [];

        /// <summary>True if the file loaded cleanly (magic+version valid, at least the header parsed).</summary>
        public bool IsValid { get; private set; }

        /// <summary>Total bytes actually read for this packet's metadata + raw (for tests / diagnostics).</summary>
        public int LoadedPacketCount { get; private set; }

        /// <summary>
        /// Load a replay file from disk. Mirrors the C++ loader exactly: stops at the
        /// first malformed record (EOF or suspicious raw_size) and keeps what loaded.
        /// </summary>
        public static ReplayData? TryLoad(string path)
        {
            try
            {
                byte[] bytes = File.ReadAllBytes(path);
                ReplayData data = new();
                if (!data.Parse(bytes)) { return null; }
                return data;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"[Replay] Cannot open {path}: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Parse a replay buffer in memory. Returns true if the header is valid;
        /// packet records are read until EOF or a bad record (mirrors the C++ resize
        /// + break semantics).
        /// </summary>
        public bool Parse(ReadOnlySpan<byte> bytes)
        {
            Packets.Clear();

            if (bytes.Length < HeaderSize)
            {
                Console.Error.WriteLine($"[Replay] Invalid file: too short ({bytes.Length}B)");
                return false;
            }

            int o = 0;
            uint magic = BinaryPrimitives.ReadUInt32LittleEndian(bytes[o..]);
            o += 4;
            uint version = BinaryPrimitives.ReadUInt32LittleEndian(bytes[o..]);
            o += 4;
            uint count = BinaryPrimitives.ReadUInt32LittleEndian(bytes[o..]);
            o += 4;

            if (magic != Magic || version != Version)
            {
                Console.Error.WriteLine($"[Replay] Invalid file: magic=0x{magic:X8} ver={version}");
                return false;
            }

            bytes.Slice(o, 6).CopyTo(ServerCustomField); o += 6;
            bytes.Slice(o, 6).CopyTo(ClientCustomField); o += 6;
            SessionId = bytes[o++];
            ClientId = bytes[o++];
            InitialSeq = BinaryPrimitives.ReadUInt16LittleEndian(bytes[o..]);
            o += 2;
            InitialAck = BinaryPrimitives.ReadUInt16LittleEndian(bytes[o..]);
            o += 2;
            o += 4; // reserved

            PacketCount = count;
            IsValid = true;
            LoadedPacketCount = 0;

            for (uint i = 0; i < count; i++)
            {
                if (o + 19 > bytes.Length)
                {
                    Console.Error.WriteLine($"[Replay] EOF reading packet #{i} metadata");
                    break;
                }

                ReplayPacket p = new()
                {
                    TimestampMs = BinaryPrimitives.ReadUInt32LittleEndian(bytes[o..]),
                };
                o += 4;
                ushort rawSize = BinaryPrimitives.ReadUInt16LittleEndian(bytes[o..]);
                o += 2;
                p.OriginalSeq = BinaryPrimitives.ReadUInt16LittleEndian(bytes[o..]);
                o += 2;
                p.OriginalAck = BinaryPrimitives.ReadUInt16LittleEndian(bytes[o..]);
                o += 2;
                p.BunchStartBit = BinaryPrimitives.ReadUInt16LittleEndian(bytes[o..]);
                o += 2;
                p.BunchBits = BinaryPrimitives.ReadUInt16LittleEndian(bytes[o..]);
                o += 2;
                p.HasPktInfo = bytes[o++];
                p.HasSrvFrame = bytes[o++];
                p.FrameTime = bytes[o++];
                p.Jitter = BinaryPrimitives.ReadUInt16LittleEndian(bytes[o..]);
                o += 2;
                p.HistCount = bytes[o++];

                if (rawSize == 0 || rawSize > MaxRawSize)
                {
                    Console.Error.WriteLine($"[Replay] Pkt #{i}: suspicious raw_size={rawSize}, stopping");
                    break;
                }
                if (o + rawSize > bytes.Length)
                {
                    Console.Error.WriteLine($"[Replay] EOF reading packet #{i} raw data ({rawSize}B)");
                    break;
                }

                p.Raw = bytes.Slice(o, rawSize).ToArray();
                o += rawSize;
                Packets.Add(p);
                LoadedPacketCount++;
            }

            if (LoadedPacketCount < 3)
            {
                Console.Error.WriteLine($"[Replay] Only {LoadedPacketCount} packets loaded — file unusable");
                return false;
            }

            Console.Error.WriteLine($"[Replay] Loaded {LoadedPacketCount}/{count} packets from {bytes.Length}B "
                                    + $"(initSeq={InitialSeq} initAck={InitialAck} custom={Convert.ToHexString(ServerCustomField)})");
            return true;
        }
    }
}
