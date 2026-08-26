using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Net
{
    /// <summary>
    /// Decoded NMT bunch header. Contains the control-channel flags, channel index,
    /// sequence number, bunch data bits, and opcode byte. Port of the NMT header parser.
    /// </summary>
    public sealed class NmtBunchHeader
    {
        // Whether this is a control-channel bunch (NMT) vs replication bunch.
        public bool Control;
    
        // Whether this bunch opens a new channel.
        public bool Open;
    
        // Whether this bunch closes a channel.
        public bool Close;
    
        // Whether this bunch is reliable.
        public bool Reliable;
    
        // The channel index.
        public uint ChIndex;
    
        // The channel sequence number.
        public int ChSequence;
    
        // The number of bits in the bunch data payload.
        public int BunchDataBits;
    
        // The NMT opcode byte.
        public byte Opcode;
    
        // Get the opcode as an NmtOpcode enum value.
        public NmtOpcode OpcodeEnum => (NmtOpcode) Opcode;
    }

    /// <summary>
    /// Reads an NMT bunch header + opcode from bunch bits and routes to handlers.
    /// Recognizes all canonical NMT opcodes (enumerated) and can build the
    /// three S→C reply bunches via the static NmtBuilder helpers.
    /// </summary>
    public sealed class NmtDispatcher
    {
        /// <summary>
        /// Parse the NMT bunch header from <paramref name="bunchBits"/> and return the
        /// opcode, or null if the buffer is too short / malformed. The parser skips the
        /// full header layout written by <see cref="NmtBuilder.WriteNmtBunchHeader"/>.
        /// </summary>
        /// <param name="bunchBits">The raw bunch bits (after the outer header).</param>
        /// <returns>The NMT opcode, or null if parsing fails.</returns>
        public NmtOpcode? Identify(ReadOnlySpan<byte> bunchBits)
        {
            NmtBunchHeader? header = Parse(bunchBits);
            return header?.OpcodeEnum;
        }

        /// <summary>
        /// Parse the full NMT bunch header (including opcode) from <paramref name="bunchBits"/>.
        /// Returns null if the buffer is too short / malformed.
        /// </summary>
        public NmtBunchHeader? Parse(ReadOnlySpan<byte> bunchBits)
        {
            Ue5BitReader reader = new Ue5BitReader(bunchBits);
            return Parse(ref reader);
        }

        /// <summary>
        /// Parse the full NMT bunch header (including opcode) from a bit-positioned
        /// reader (e.g. <see cref="GamePacketParser.CreateBunchReader"/>). The reader
        /// must already be positioned at the start of the bunch. Returns null if the
        /// buffer is too short / malformed.
        /// </summary>
        public NmtBunchHeader? Parse(ref Ue5BitReader reader)
        {
            NmtBunchHeader? header = SkipHeader(ref reader);
        
            if (header == null) { return null; }
        
            header.Opcode = reader.ReadUInt8();
        
            if (reader.Overflowed) { return null; }
        
            return header;
        }

        /// <summary>
        /// Decode the NMT opcode from a bit-positioned reader already positioned at
        /// the start of a bunch. Returns null if the header/opcode can't be read.
        /// </summary>
        public NmtOpcode? Identify(ref Ue5BitReader reader)
        {
            NmtBunchHeader? header = SkipHeader(ref reader);
        
            if (header == null) { return null; }
        
            byte op = reader.ReadUInt8();
        
            if (reader.Overflowed) { return null; }
        
            return (NmtOpcode)op;
        }

        /// <summary>
        /// Parse the NMT bunch header and return a reader positioned at the opcode byte
        /// (immediately after the BunchDataBits field), leaving <paramref name="header"/> filled
        /// with the decoded header fields (opcode left as 0). Throws on malformed input.
        /// </summary>
        /// <param name="bunchBits">The raw bunch bits.</param>
        /// <param name="header">The decoded NMT bunch header.</param>
        /// <returns>A Ue5BitReader positioned at the opcode byte.</returns>
        public Ue5BitReader ParseToPayload(ReadOnlySpan<byte> bunchBits, out NmtBunchHeader header)
        {
            Ue5BitReader reader = new Ue5BitReader(bunchBits);
        
            NmtBunchHeader? bunchHeader = SkipHeader(ref reader);
        
            header = bunchHeader ?? throw new InvalidOperationException("Malformed NMT bunch header.");
        
            return reader;
        }

        /// <summary>
        /// Read the NMT bunch header layout (control/open/close/paused/reliable/chIndex/
        /// pkgmap/mustbemapped/partial/chSeq/ChName/BDB) and leave <paramref name="reader"/>
        /// positioned at the opcode byte. Returns null if the buffer is too short.
        /// </summary>
        /// <param name="reader">The bit reader positioned at the start of the bunch.</param>
        /// <returns>The decoded NmtBunchHeader, or null if parsing fails.</returns>
        private static NmtBunchHeader? SkipHeader(ref Ue5BitReader reader)
        {
            NmtBunchHeader bunchHeader = new NmtBunchHeader
            {
                Control = reader.ReadBit() != 0
            };

            if (bunchHeader.Control)
            {
                bunchHeader.Open = reader.ReadBit() != 0;
                bunchHeader.Close = reader.ReadBit() != 0;
            }
        
            // bIsReplicationPaused (unused)
            reader.ReadBit();
            bunchHeader.Reliable = reader.ReadBit() != 0;

            // ChIndex via SerializeIntPacked.
            ulong? index = reader.ReadSip();
            if (index == null) { return null; }
        
            bunchHeader.ChIndex = (uint)index.Value;

            // bHasPackageMapExports
            reader.ReadBit();
            // bHasMustBeMappedGUIDs
            reader.ReadBit();
            // bPartial
            reader.ReadBit();

            bunchHeader.ChSequence = (int) reader.ReadBits(10);

            // ChName — bHardcoded=1 + 0xFF 0x02, or a full FString otherwise.
            bool hardcoded = reader.ReadBit() != 0;
            if (hardcoded)
            {
                // 0xFF
                reader.ReadUInt8();
                // 0x02
                reader.ReadUInt8();
            }
            else
            {
                // TODO: a non-hardcoded ChName would be a full FString here; NMT never
                // uses it, so we only consume it defensively to keep the cursor aligned.
                if (reader.ReadFString() == null && reader.Overflowed) { return null; }
            }

            bunchHeader.BunchDataBits = (int) reader.ReadBits(13);
        
            return reader.Overflowed ? null : bunchHeader;
        }

        #region ReplyBuilders
        /// <summary>
        /// Build an NMT Welcome bunch (sends the level path and game mode to the client).
        /// </summary>
        /// <param name="ctx">The NMT bunch context (channel sequence, open flag).</param>
        /// <param name="level">The level path (e.g., /Game/Levels/Verra_World_Master/Verra_World_Master).</param>
        /// <param name="gameMode">The game mode path (e.g., AoCGameModeBaseBP_C).</param>
        /// <param name="redirectUrl">Redirect URL (typically empty for AoC).</param>
        /// <returns>A Ue5BitWriter containing the Welcome bunch bytes.</returns>
        public Ue5BitWriter BuildWelcome(NmtBunchContext ctx, string level, string gameMode, string redirectUrl) => NmtBuilder.BuildWelcome(ctx, level, gameMode, redirectUrl);

        /// <summary>
        /// Build an NMT Challenge bunch (sends a random challenge string to the client).
        /// </summary>
        /// <param name="ctx">The NMT bunch context (channel sequence, open flag).</param>
        /// <param name="challenge">The random challenge string.</param>
        /// <returns>A Ue5BitWriter containing the Challenge bunch bytes.</returns>
        public Ue5BitWriter BuildChallenge(NmtBunchContext ctx, string challenge) => NmtBuilder.BuildChallenge(ctx, challenge);

        /// <summary>
        ///  Build an NMT NetGuidAssign bunch (assigns a NetGUID to a package path).
        /// </summary>
        /// <param name="ctx">The NMT bunch context (channel sequence, open flag).</param>
        /// <param name="netGuid">The FIntrepidNetworkGUID to assign.</param>
        /// <param name="path">The package path to assign the GUID to.</param>
        /// <returns>A Ue5BitWriter containing the NetGuidAssign bunch bytes.</returns>
        public Ue5BitWriter BuildNetGuidAssign(NmtBunchContext ctx, FIntrepidNetworkGUID netGuid, string path) => NmtBuilder.BuildNetGuidAssign(ctx, netGuid, path);
    }

    #endregion
}