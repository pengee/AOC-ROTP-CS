using Aoc.GameServer.Net;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Wire
{
    /// <summary>
    /// Builds the S>C ClientAckUpdateLevelVisibility (SULV ACK) bunch.
    /// Reliable bunch on ch=3.
    ///
    /// S2 FINAL FORM v2 (2026-10-02, v21-trace + possession byte decode). The bunch content
    /// = a content-block stream whose envelope is LENGTH-DEPENDENT and UNTAGGED:
    ///
    ///   [0][1]                                  — hasRepLayout=0, bIsActor=1 (2-bit header)
    ///   [NumPayloadBits = SIP(N)]               — N = the EXACT bit count after this SIP:
    ///                                             handleBits + varintBits(paramBits) + paramBits.
    ///                                             (The possession: SIP(155) with 155 =
    ///                                             10 + 16 + 129. The earlier tagged
    ///                                             (N&lt;&lt;1)|1 form = a misdecode that doubled
    ///                                             the count and died at the client's
    ///                                             payload-bounds check, silently.)
    ///   [handle idx = SI(19, 1032) = 10 bits]   — the field-table idx, CAPTURE-GROUNDED
    ///       (v24 dump: alphabetical Client-RPC run, ack = 19); the read bound = the
    ///       PC's range-list head [1025..1031) -> 1032 (TRACE-GROUNDED v18/v19).
    ///   [SIP(paramBits)]                        — the value length (sub_14F5750 form)
    ///   [params]                                — per the SDK (Engine.PlayerController.
    ///       ClientAckUpdateLevelVisibility): FName PackageName (soft form: 1-bit
    ///       hardcoded=0 + len32 incl NUL + ascii + NUL + number32),
    ///       FNetLevelVisibilityTransactionId (u32), bool bClientAckCanMakeVisible (1 bit).
    ///
    /// Callers send via <see cref="ReliableDelivery.SendReliable"/> (fresh OutSeq per
    /// packet + resend-until-acked registration).
    /// </summary>
    public static class ClientAckUpdateLevelVisibilityBuilder
    {
        // Wire handle for ClientAckUpdateLevelVisibility = 21. GROUND TRUTH + the dispatch
        // 1-off (2026-10-03): the v25 field-table dump read the client's own table with names
        // (18 = BroadcastRPC, 19 = ClientAckTimeDilation, 20 = ClientAckUpdateLevelVisibility
        // (48745), 21..96 = 77 more in perfect alphabetical continuity) - and runs 8/9 proved
        // a SYSTEMATIC dispatch 1-off inside the FUNCTION range: written 19 dispatched to the
        // 18-entry (run 8, "Rejected RPC ... BroadcastRPC"), written 20 dispatched to the
        // 19-entry (run 9, "ReceivePropertiesForRPC - Mismatch read. Function:
        // ClientAckTimeDilation"), while the first property range resolves exactly (run 7:
        // written 7 -> "Invalid replicated field 7"). Mechanism: the function-range node's
        // cmds array starts one entry before its range start. So the wire handle = the
        // table slot + 1 = 21 (dispatched -> the 20-entry = the ack).
        public static uint WireHandle => (uint) RpcCommands.ClientAckUpdateLevelVisibility;

        // The handle-read bound: the PC's range-list head [1025..1031) -> Max = 1032
        // (TRACE-GROUNDED, v18/v19). SI(19, 1032) = 10 bits (19 >= max-1024 = 8).
        public const uint HandleMax = 1032;

        /// <summary>
        /// Build the bare SULV ACK bunch (bunch header + payload, NO packet framing).
        /// S2 run-7 fix (2026-10-02, v21 trace): the envelope SIP is the UNTAGGED
        /// NumPayloadBits — the exact bit count after the SIP. The possession byte-decode
        /// proves it: [0][1][SIP(155)][45][SIP(129)][129b] with 155 = 10+16+129. The
        /// earlier tagged (N&lt;&lt;1)|1 form (from a misdecode of that same bunch) doubled
        /// the count; the client's payload-bounds check overflowed before the field read
        /// and the bunch failed SILENTLY (run-6: ContentBlockFail with no RepIndex error).
        ///
        ///   [0][1]                                  — hasRepLayout=0, bIsActor=1
        ///   [SIP(numPayloadBits)]                   — UNTAGGED: handleBits+varint+params
        ///   [handle idx = SI(19, 1032) = 10 bits]   — the field-table idx (v24-grounded)
        ///   [SIP(paramBits)]                        — the value length
        ///   [params]
        /// </summary>
        /// <param name="session">The client session (provides chSeq tracking).</param>
        /// <param name="packageName">The package name from the SULV request (soft FName).</param>
        /// <returns>The complete bunch bytes and the per-channel chSeq used.</returns>
        public static (byte[] Bunch, ushort ChSeq) BuildBunch(ClientSession session, string packageName)
        {
            ushort chSeq = session.NextReliableChSeq(3);

            // Parameter payload bits: PER-PARAM has-payload flag (sub_44E4D20 = stock UE5's
            // per-property RPC read, IDA-confirmed 2026-10-03: for each param the client reads
            // ONE bit first; bit=1 -> the param's serializer reads the value, bit=0 -> skip.
            // Run 10 proved the raw form desyncs: the client read our FName's hard bit as the
            // first flag (0 = skip) and consumed 3 of 306 bits -> "Mismatch read").
            // 3 flags + soft FName (1+32+8L+32) + txnId(8!) + canMakeVisible(1). The txn =
            // 8 BITS on the wire (v27 instrument: the client consumed 285 of 309 bits =
            // 3 flags + 273 FName + 8 txn + 1 bool - the FNetLevelVisibilityTransactionId's
            // net form packs it to a byte despite the 4-byte in-memory size).
            int strLen = packageName.Length + 1; // length incl. NUL
            int paramBits = 3 + 1 + 32 + strLen * 8 + 32 + 8 + 1;
            
            // NumPayloadBits = the EXACT bit count after the envelope SIP (handle read +
            // value-length varint + the value itself). CAPTURE-GROUNDED (2026-10-02, v21):
            // the possession decodes as [0][1][SIP(155)][45][SIP(129)][129b] where
            // 155 = 10 + 16 + 129 exactly - the envelope SIP is the UNTAGGED count. The
            // earlier "(payloadBits << 1) | 1" tagged form was a misdecode: it doubled the
            // count (we wrote SIP(667) for a 351-bit bunch), the client's payload-bounds
            // check overflowed before the field read, and the bunch failed SILENTLY
            // (run-6's ContentBlockFail with no RepIndex error).
            int numPayloadBits = Ue5BitWriter.SerializeIntBitCount(WireHandle, HandleMax)
                                 + VarintBitCount((uint)paramBits)
                                 + paramBits;
            
            int bunchDataBits = 2 // [0][1] content-block header
                                + VarintBitCount((uint)numPayloadBits)
                                + numPayloadBits;

            Ue5BitWriter writer = new Ue5BitWriter(128);
            writer.WriteBit(0); // bControl
            writer.WriteBit(0); // bIsRepPaused
            writer.WriteBit(1); // bReliable
            writer.WriteSip(3u); // ChIndex
            writer.WriteBit(0); // bExports
            writer.WriteBit(0); // bGuids
            writer.WriteBit(0); // bPartial
            writer.WriteSerializeInt(chSeq, 1024); // ChSequence
            writer.WriteBit(1); // ChName.bHardcoded
            writer.WriteSip(102u); // ChName.EName = NAME_Actor
            writer.WriteSerializeInt((uint)bunchDataBits, PacketParser.MaxPktBits); // BunchDataBits (8224 bound, S→C)

            // Content: the length-dependent content-block envelope.
            writer.WriteBit(0); // hasRepLayout = 0
            writer.WriteBit(1); // bIsActor = 1
            writer.WriteSip((uint)numPayloadBits); // NumPayloadBits (UNTAGGED count, capture-verified)

            // The tagged-handle field call: the field-table idx (10-bit read, Mode-B bound).
            writer.WriteSerializeInt(WireHandle, HandleMax); // handle idx 7
            writer.WriteSip((uint)paramBits); // the value length (chunked varint, sub_14F5750 form)

            // Param 1: PackageName — per-param has-payload flag, then the soft FName.
            writer.WriteBit(1); // param 1 has payload
            writer.WriteBit(0); // bHardcoded = 0 (soft)
            writer.WriteBits((uint)strLen, 32); // length incl. NUL
            foreach (char c in packageName)
            {
                writer.WriteBits((byte)c, 8); // ASCII bytes
            }
            writer.WriteBits(0u, 8); // NUL terminator (8 bits, per C++ RE)
            writer.WriteBits(0u, 32); // FName number = 0

            // Param 2: FNetLevelVisibilityTransactionId.Data (u32; the capture's request
            // footers carry 0, echoed back).
            writer.WriteBit(1); // param 2 has payload
            writer.WriteBits(0u, 8); // the txn = ONE BYTE on the wire (v27-grounded)

            // Param 3: bClientAckCanMakeVisible = true (1 bit, NOT 8 bits).
            writer.WriteBit(1); // param 3 has payload
            writer.WriteBit(1);

            return (writer.ToArray(), chSeq);
        }

        /// <summary>Bit count of the chunked-varint encoding (sub_14F5750 / WriteSip form).</summary>
        public static int VarintBitCount(uint value)
        {
            int bits = 0;
            do
            {
                bits += 8;
                value >>= 7;
            }
            while (value > 0);
            return bits;
        }

        /// <summary>
        /// Build a complete SULV ACK game packet (test/diagnostic convenience). Production senders
        /// use <see cref="BuildBunch"/> + <see cref="ReliableDelivery.SendReliable"/> so the packet
        /// gets a fresh OutSeq and resend tracking.
        /// </summary>
        public static byte[] Build(ClientSession session, string packageName)
        {
            (byte[] bunch, _) = BuildBunch(session, packageName);
            return new GamePacketBuilder().BuildGamePacket(session, bunch);
        }
    }
}
