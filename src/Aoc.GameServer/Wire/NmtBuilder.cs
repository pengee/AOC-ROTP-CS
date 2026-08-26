using Aoc.GameServer.Net;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Wire
{
    /// <summary>
    /// Per-bunch context for building NMT messages. Mirrors the C++ NmtBunchContext.
    /// Holds the control-channel sequence number and whether this is the first (opening) bunch.
    /// </summary>
    public struct NmtBunchContext
    {
        // Channel sequence number (10-bit for NMT-format bunches).
        // Per-control-channel reliable-bunch counter. Typical first value after the channel opens: 955.
        public ushort ChSequence;

        // When true this is the FIRST bunch on the control channel and carries bControl=1 + bOpen=1.
        // NMT_Challenge is the typical case; later NMTs (Welcome, NetGUIDAssign) pass false.
        public bool OpensChannel;
    }

    /// <summary>
    /// Pure bunch-bit builders for UE5 NMT control-channel messages. Each builder
    /// returns a <see cref="Ue5BitWriter"/> positioned at the end of the bunch bits
    /// (no termination bit). Call .ToArray() to get the bytes.
    /// </summary>
    public static class NmtBuilder
    {
        // The bit width of the BunchDataBits field in NMT bunch headers (13 bits).
        private const int BdbBits = 13;
    
        // The bit width of the control-channel sequence number in NMT bunch headers (10 bits).
        private const int ChSeqBits = 10;

        /// <summary>
        /// Write an NMT-format bunch header.
        /// Returns the bit position where the 13-bit BunchDataBits field begins.
        /// </summary>
        /// <param name="writer"></param>
        /// <param name="control">bControl. When true, open/close bits are emitted.</param>
        /// <param name="open">bOpen (only meaningful when control is true).</param>
        /// <param name="close">bClose (only meaningful when control is true).</param>
        /// <param name="reliable">bReliable.</param>
        /// <param name="chSequence">10-bit control-channel sequence number.</param>
        /// <param name="chIndex">Channel index (NMT always 0, SerializeIntPacked).</param>
        /// <param name="hasSip">Reserved — channel index is always SIP-encoded.</param>
        /// <param name="chName">Reserved — NMT always uses the hardcoded EName[255] name.</param>
        public static int WriteNmtBunchHeader(Ue5BitWriter writer, bool control, bool open, bool close, bool reliable, int chSequence, int chIndex = 0, bool hasSip = true, string? chName = null)
        {
            // TODO: hasSip / chName are accepted for API parity with the requested
            // signature but NMT always encodes chIndex via SerializeIntPacked and
            // ChName as the hardcoded EName[255] (0xFF 0x02); the C++ does not vary these.
            if (control)
            {
                // bControl = 1
                writer.WriteBit(1);
                // bOpen
                writer.WriteBit(open ? 1 : 0);
                // bClose
                writer.WriteBit(close ? 1 : 0);
            }
            else
            {
                // bControl = 0 (open/close not re-emitted)
                writer.WriteBit(0);
            }

            // bIsReplicationPaused
            writer.WriteBit(0);
            // bReliable
            writer.WriteBit(reliable ? 1 : 0);

            // ChIndex = 0 via SerializeIntPacked — a single byte 0x00 (more-follows
            // bit unset). WriteSip(0) produces exactly those 8 zero bits.
            writer.WriteSip((ulong)chIndex);

            // bHasPackageMapExports
            writer.WriteBit(0);
            // bHasMustBeMappedGUIDs
            writer.WriteBit(0);
            // bPartial
            writer.WriteBit(0);

            // ChSequence (10-bit for NMT C>S-format reliable bunches).
            writer.WriteBits((uint) (chSequence & 0x3FF), ChSeqBits);

            // ChName — bHardcoded=1 + packed 0xFF 0x02 → hardcoded index 255.
            writer.WriteBit(1);
            writer.WriteUInt8(0xFF);
            writer.WriteUInt8(0x02);

            // Reserve 13 bits for BunchDataBits; caller patches after payload.
            int bdbBitPos = writer.BitPosition;
            writer.WriteBits(0, BdbBits);
            return bdbBitPos;
        }

        /// <summary>
        /// Write a 13-bit BunchDataBits field at <paramref name="bitPos"/> without
        /// advancing the writer's position. Used to back-fill BDB after computing
        /// the payload size. Mirrors C++ patch_bunch_data_bits.
        /// </summary>
        public static void PatchBunchDataBits(Ue5BitWriter writer, int bitPos, int bdb) => writer.WriteBitsAt(bitPos, (uint) (bdb & 0x1FFF), BdbBits);

        /// <summary>
        /// Write a UE5 ANSI FString: int32 save_num (incl. NUL) + ASCII bytes + NUL.
        /// Empty string → int32(0), no bytes.
        /// </summary>
        public static void WriteFStringAnsi(Ue5BitWriter writer, string inputString)
        {
            if (string.IsNullOrEmpty(inputString))
            {
                writer.WriteUInt32(0);
                return;
            }
        
            // +1 for NUL
            int saveNum = inputString.Length + 1;
            writer.WriteUInt32((uint)saveNum);

            foreach (char character in inputString)
            {
                writer.WriteUInt8((byte) character);
            }
        
            // NUL terminator
            writer.WriteUInt8(0);
        }

        /// <summary>
        /// Build an NMT_Welcome bunch. FString level + gameMode + redirectUrl.
        /// </summary>
        public static Ue5BitWriter BuildWelcome(string level, string gameMode, string redirectUrl) => BuildWelcome(default, level, gameMode, redirectUrl);

        /// <inheritdoc cref="BuildWelcome(string,string,string)"/>
        public static Ue5BitWriter BuildWelcome(NmtBunchContext context, string level, string gameMode, string redirectUrl)
        {
            Ue5BitWriter writer = new Ue5BitWriter();
            int bdbBitPos = WriteNmtBunchHeader(writer, true, context.OpensChannel, false, true, context.ChSequence);
            int payloadStart = writer.BitPosition;

            // NMT_Welcome = 1
            writer.WriteUInt8((byte) NmtOpcode.Welcome);
            WriteFStringAnsi(writer, level);
            WriteFStringAnsi(writer, gameMode);
            WriteFStringAnsi(writer, redirectUrl);

            int payloadBits = writer.BitPosition - payloadStart;
        
            // overflow 13-bit BDB
            if (payloadBits > 0x1FFF) { return new Ue5BitWriter(); }
        
            PatchBunchDataBits(writer, bdbBitPos, payloadBits);
        
            return writer;
        }

        /// <summary>
        /// Build an NMT_Challenge bunch. Single FString challenge.
        /// </summary>
        public static Ue5BitWriter BuildChallenge(string challenge) => BuildChallenge(default, challenge);

        /// <summary>
        /// Build an NMT_Challenge bunch. Single FString challenge.
        /// </summary>
        public static Ue5BitWriter BuildChallenge(NmtBunchContext context, string challenge)
        {
            Ue5BitWriter writer = new Ue5BitWriter();
            int bdbBitPos = WriteNmtBunchHeader(writer, true, context.OpensChannel, false, true, context.ChSequence);
            int payloadStart = writer.BitPosition;

            // NMT_Challenge = 3
            writer.WriteUInt8((byte) NmtOpcode.Challenge); 
            WriteFStringAnsi(writer, challenge);

            int payloadBits = writer.BitPosition - payloadStart;
        
            if (payloadBits > 0x1FFF) { return new Ue5BitWriter(); }
        
            PatchBunchDataBits(writer, bdbBitPos, payloadBits);
        
            return writer;
        }

        /// <summary>
        /// Build an NMT_NetGUIDAssign bunch. FIntrepidNetworkGUID (128-bit) + FString path.
        /// </summary>
        public static Ue5BitWriter BuildNetGuidAssign(FIntrepidNetworkGUID netGuid, string path) => BuildNetGuidAssign(default, netGuid, path);

        /// <summary>
        /// Build an NMT_NetGUIDAssign bunch. FIntrepidNetworkGUID (128-bit) + FString path.
        /// </summary>
        /// <param name="context"></param>
        /// <param name="netGuid"></param>
        /// <param name="path"></param>
        /// <returns></returns>
        public static Ue5BitWriter BuildNetGuidAssign(NmtBunchContext context, FIntrepidNetworkGUID netGuid, string path)
        {
            Ue5BitWriter writer = new Ue5BitWriter();
            int bdbBitPos = WriteNmtBunchHeader(writer, true, context.OpensChannel, false, true, context.ChSequence);
            int payloadStart = writer.BitPosition;

            // NMT_NetGUIDAssign = 18
            writer.WriteUInt8((byte) NmtOpcode.NetGUIDAssign);
            // FIntrepidNetworkGUID (128-bit)
            IntrepidNetGuid.Write(writer, netGuid);
            WriteFStringAnsi(writer, path);

            int payloadBits = writer.BitPosition - payloadStart;
            if (payloadBits > 0x1FFF) { return new Ue5BitWriter(); }
        
            PatchBunchDataBits(writer, bdbBitPos, payloadBits);
        
            return writer;
        }
    }
}
