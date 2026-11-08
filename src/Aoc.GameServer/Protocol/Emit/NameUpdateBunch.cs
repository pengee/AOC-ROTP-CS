using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit
{
    /// <summary>
    /// Name-update bunch emitter: the PlayerController Name property-delta bunch in the
    /// canonical UE5 delta format (V2). Used by NativeConnectSequencer during spawn,
    /// gated behind AOC_SPAWN_MINIMAL.
    /// r63 G1a: the V1 path (verbatim 16-byte prefix from captured pkt#104) is DELETED -
    /// it was the old property-command form, which the r50 bunch-content law proved FATAL
    /// on an open actor channel ("every bunch payload on an open actor channel = a
    /// content-block stream"). The proper content-block name form remains the tracked open
    /// item (the pawn tag currently reads the LOCAL PS.PlayerName, set client-side; see
    /// docs/STATUS.md round 52).
    /// </summary>
    public static class NameUpdateBunch
    {
        /// <summary>
        /// V2 payload — canonical property-delta bunch on an already-open actor
        /// channel: [bHasRepLayoutExport=0][uint32 NumGUIDs=0][uint32 cmd_index]
        /// [FString save_num][FString bytes + NUL]. Returns bits written.
        /// NOTE: this form predates the r50 law - on the CURRENT client build the bunch
        /// desyncs the content-block walker (the r49→r50 fatal); the gate stays OFF by
        /// default and the replacement is the content-block property record (open item).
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
