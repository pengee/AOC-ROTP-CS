using Aoc.GameServer.Net;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Wire
{
    /// <summary>
    /// Builds the S&gt;C ClientAckGoodMove ack: an UNRELIABLE ch19 bunch carrying ONE
    /// 68-bit content stream. THE GENUINE LAW (r122b-M4b, 2026-12-09, decoded from the
    /// fixture replay_data.bin — 4,189 identical-shape acks from world entry to capture
    /// end, median cadence 228 ms = the NetworkMinTimeBetweenClientAckGoodMoves throttle):
    ///
    /// <code>
    /// [0]        bHasRepLayout            1b   (ContentBlockReader header)
    /// [1]        bIsActor                 1b   -> block addresses the CHANNEL ACTOR (pawn);
    ///                                           NO NetGUID is read. THIS is why the old
    ///                                           0x0aa846e9-prefixed bunch died: its bit0 was
    ///                                           1 (0xE9) -> sub-object path -> SerializeObject
    ///                                           on garbage -> ContentBlockHeaderObjFail.
    /// [SIP 58]   NumPayloadBits           8b
    /// [35]       function net handle      8b   (bounded SerializeInt, first range-node
    ///                                           Max=256; the unique width that consumes the
    ///                                           stream on every sample). Flat netcache index
    ///                                           35 of PlayerPawn_C = the first ACharacter-block
    ///                                           RPC = ClientAckGoodMove(float Timestamp).
    /// [SIP 42]   param payload bits       8b
    /// [645]      param framing prefix    10b   CONSTANT across all 4,189 fixture acks
    ///                                           (0x285; the float-property param wrapper —
    ///                                           semantics owned by the client's param reader,
    ///                                           reproduced verbatim like the chat envelope).
    /// [f32]      acked ClientTimeStamp   32b   IEEE754 seconds in the CLIENT's move domain.
    ///                                           Between consecutive acks it advances ~1.0x;
    ///                                           across the 15-min fixture session it is
    ///                                           non-monotonic (7 -> 221 -> 196 -> 172 -> 188),
    ///                                           INTERPRETED as the ClientTimeStamp restarting
    ///                                           on respawn/re-possession (fits every sample;
    ///                                           not independently verified). It is the same
    ///                                           f32 the BunchScanner reads at
    ///                                           ServerMovePacked bits [59,91) — echo it back.
    /// </code>
    ///
    /// Verified: all seven pinned samples parse to exactly 68 bits under this grammar, and
    /// sample 1 re-encodes BIT-IDENTICALLY (ClientAckGoodMoveGenuineFormTests). The old
    /// 2026-09 "funcId 0x0aa846e9 + 36-bit int ts" spec was the same 68 bits misframed:
    /// it read the [0][1]+SIP preamble as a u32 magic and the f32 as an integer count.
    /// </summary>
    public static class ClientAckGoodMoveBuilder
    {
        /// <summary>PlayerPawn_C flat netcache handle = ClientAckGoodMove(float).</summary>
        public const uint AckHandle = 35;

        /// <summary>NumPayloadBits after the [0][1] actor header.</summary>
        public const int NumPayloadBits = 58;

        /// <summary>Param payload bits (prefix + float).</summary>
        public const int ParamBits = 42;

        /// <summary>Constant 10-bit param framing prefix (fixture-verified, all 4,189 acks).</summary>
        public const uint ParamPrefix = 645;

        /// <summary>Total payload size written (the bunch DataBits field).</summary>
        public const int PayloadBits = 68;

        /// <summary>
        /// THE GENUINE CADENCE (fixture: median 228 ms between consecutive acks, p10 198 /
        /// p90 236, world entry -> capture end). The server acks only the LATEST move ts at
        /// this rate — one ack per throttle window, never per move.
        /// </summary>
        public const double MinAckIntervalSeconds = 0.228;

        /// <summary>
        /// Build one ClientAckGoodMove packet.
        /// </summary>
        /// <param name="session">Client session (seq numbers, custom field).</param>
        /// <param name="timestampFloatBits">The acked move's timestamp as its IEEE754 f32
        /// bit pattern — the low 32 bits of the 36-bit window BunchScanner captures at
        /// ServerMovePacked bits [59,95).</param>
        public static byte[] Build(ClientSession session, ulong timestampFloatBits)
        {
            var builder = new GamePacketBuilder();
            builder.WriteServerPrefix(session, false);
            builder.WritePacketInfo(true, 1023, false);

            // Unreliable bunch on ch=19 (the pawn actor channel; unreliable content streams
            // ride alongside the reliable window without disturbing it).
            var w = builder.Writer;
            w.WriteBit(0);                 // bControl
            w.WriteBit(0);                 // bIsRepPaused
            w.WriteBit(0);                 // bReliable
            w.WriteSip(19u);               // ChIndex
            w.WriteBit(0);                 // bExports
            w.WriteBit(0);                 // bGuids
            w.WriteBit(0);                 // bPartial
            w.WriteSerializeInt((uint)PayloadBits, 1024 * 8); // BunchDataBits = 68

            WritePayload(w, timestampFloatBits);

            return builder.Finish();
        }

        /// <summary>Write just the 68-bit ack content stream (the fixture-pinned law; see
        /// class doc). Public for the bit-exact tests.</summary>
        public static void WritePayload(Ue5BitWriter w, ulong timestampFloatBits)
        {
            w.WriteBit(0);                 // bHasRepLayout
            w.WriteBit(1);                 // bIsActor  -> channel actor, no guid
            w.WriteSip((uint)NumPayloadBits);
            w.WriteBits(AckHandle, 8);     // bounded SerializeInt(Max=256): 8 bits
            w.WriteSip((uint)ParamBits);
            w.WriteBits(ParamPrefix, 10);  // constant param framing
            w.WriteBits((uint)(timestampFloatBits & 0xFFFFFFFF), 32); // f32 ClientTimeStamp
        }
    }
}
