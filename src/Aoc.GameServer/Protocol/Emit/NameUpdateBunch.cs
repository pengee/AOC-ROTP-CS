using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit
{
    /// <summary>
    /// Name-update bunch emitter: builds PlayerController.
    /// Name property-delta bunches in V1 (verbatim prefix)
    /// and V2 (canonical UE5 delta format).
    /// Used by NativeConnectSequencer during spawn.
    /// </summary>
    public static class NameUpdateBunch
    {
        // Verbatim 16-byte prefix copied from captured pkt#104 (bits 1496..1624).
        // byte layout: 00 00 00 01 | 00 00 00 01 | 00 00 00 01 | 00 00 00 6A
        private static readonly byte[] KPrefix =
        [
            0x00, 0x00, 0x00, 0x01,
            0x00, 0x00, 0x00, 0x01,
            0x00, 0x00, 0x00, 0x01,
            0x00, 0x00, 0x00, 0x6A
        ];

        /// <summary>
        /// V1 payload (deprecated for live sends; kept for byte-identity tests
        /// against the captured pkt#104 region). Writes the 16-byte prefix
        /// followed by an ANSI FString name + NUL. Returns bits written.
        /// </summary>
        public static int BuildPayloadV1(string name, Ue5BitWriter writer)
        {
            int start = writer.BitPosition;
        
            foreach (byte prefix in KPrefix)
            {
                writer.WriteUInt8(prefix);
            }
        
            NmtBuilder.WriteFStringAnsi(writer, name);
        
            return writer.BitPosition - start;
        }

        /// <summary>
        /// V2 payload — canonical property-delta bunch on an already-open actor
        /// channel: [bHasRepLayoutExport=0][uint32 NumGUIDs=0][uint32 cmd_index]
        /// [FString save_num][FString bytes + NUL]. Returns bits written.
        /// </summary>
        public static int BuildPayloadV2(string name, uint cmdIndex, Ue5BitWriter writer)
        {
            int start = writer.BitPosition;
            // bHasRepLayoutExport = 0
            writer.WriteBit(0);
            // NumGUIDsInBunch = 0
            writer.WriteUInt32(0);
            // property cmd_index
            writer.WriteUInt32(cmdIndex);
        
            NmtBuilder.WriteFStringAnsi(writer, name);
        
            return writer.BitPosition - start;
        }

        /// <summary>
        /// Build a full Name-update bunch (bunch header + V1 verbatim payload).
        /// Caller provides the PC actor channel and a reliable sequence number.
        /// </summary>
        /// <param name="channel">The PlayerController channel index.</param>
        /// <param name="checkSequence">The reliable channel sequence number.</param>
        /// <param name="name">The player controller name string.</param>
        /// <returns>The complete Name-update bunch bytes.</returns>
        public static byte[] BuildBunchV1(uint channel, uint checkSequence, string name)
        {
            EmitContext context = new EmitContext
            {
                Channel = channel,
                ChSequence = checkSequence,
                IsReliable = true,
                IsPartial = false,
                IsControl = false,
                BOpen = false,
                BClose = false,
                ChNameIsHardcoded = true,
                ChNameENameIdx = 102,
            };
        
            Ue5BitWriter writer = new Ue5BitWriter(128);
            Ue5BitWriter payload = new Ue5BitWriter(64);
        
            BuildPayloadV1(name, payload);
            uint bitPosition = (uint) payload.BitPosition;
            ActorBuilder.WriteBunchHeader(writer, context, bitPosition);
        
            for (int i = 0; i < payload.BitPosition; i++)
            {
                int bit = (payload.RawBytes[i >> 3] >> (i & 7)) & 1;
                writer.WriteBit(bit);
            }
        
            return writer.ToArray();
        }

        /// <summary>
        /// Build a full Name-update bunch (bunch header + V2 canonical UE5 delta payload).
        /// </summary>
        /// <param name="channel">The PlayerController channel index.</param>
        /// <param name="checkSequence">The reliable channel sequence number.</param>
        /// <param name="name">The player controller name string.</param>
        /// <param name="commandIndex">The property cmd_index for the Name property update.</param>
        /// <returns>The complete Name-update bunch bytes.</returns>
        public static byte[] BuildBunchV2(uint channel, uint checkSequence, string name, uint commandIndex)
        {
            EmitContext context = new EmitContext
            {
                Channel = channel,
                ChSequence = checkSequence,
                IsReliable = true,
                IsPartial = false,
                IsControl = false,
                BOpen = false,
                BClose = false,
                ChNameIsHardcoded = true,
                ChNameENameIdx = 102,
            };
        
            Ue5BitWriter writer = new Ue5BitWriter(128);
            Ue5BitWriter payload = new Ue5BitWriter(64);
        
            BuildPayloadV2(name, commandIndex, payload);
            uint bdb = (uint)payload.BitPosition;
            ActorBuilder.WriteBunchHeader(writer, context, bdb);
        
            for (int i = 0; i < payload.BitPosition; i++)
            {
                int bit = (payload.RawBytes[i >> 3] >> (i & 7)) & 1;
                writer.WriteBit(bit);
            }
        
            return writer.ToArray();
        }
    }
}
