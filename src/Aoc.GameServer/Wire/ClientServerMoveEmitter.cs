using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Wire
{
    /// <summary>
    /// Structured model for a C&gt;S <c>ServerMove</c> request. Carries only the fields that are
    /// actually ground-truthed; everything else on the wire is unmodeled (see
    /// <see cref="ClientServerMoveEmitter"/>).
    ///
    /// <b>Status: heuristic-derived, NOT capture-verified.</b> No ServerMove fixture exists in the
    /// capture window, so the BitDiff DoD is deferred (see <c>CS_Gameplay_Wire_Format.md</c>). The
    /// only wire facts that ARE ground-truthed are the <c>BunchScanner.DetectServerMove</c> contract:
    /// an unreliable, non-control bunch of exactly <see cref="ClientServerMoveEmitter.ServerMoveBunchDataBits"/>
    /// data bits whose payload carries a 36-bit timestamp at byte 7-10 (LE) + byte 11 low nibble.
    /// </summary>
    public sealed class CsServerMoveModel
    {
        /// <summary>Transport FNetPacketNotify packet sequence (14 bits).</summary>
        public ushort Seq;
        /// <summary>Transport acked incoming sequence (14 bits).</summary>
        public ushort AckedSeq = 14290;
        /// <summary>
        /// Reliable-channel check sequence. <b>Unset on the wire</b> for ServerMove: it is an
        /// <i>unreliable</i> bunch, and the reliable check sequence is a reliable-only field
        /// (UE5 FInBunch). Present here for parity with the SULV model but never emitted.
        /// </summary>
        public int Channel = 3;
        /// <summary>
        /// 36-bit ServerMove timestamp the client is reporting. This is the only payload field the
        /// <c>BunchScanner.DetectServerMove</c> heuristic reads, so it is the one byte-faithful
        /// constraint the emitter must honor.
        /// </summary>
        public ulong Timestamp;

        // Per-capture transport identity (constant across the capture window — shared with the SULV
        // transport framing, which IS capture-verified).
        public byte SessionId = 0;
        public byte ClientId = 7;
        public uint HistoryWord = 0x003FFFFFFu;  // 0x03FFFFFF = 26 low bits set (FNetChannelHistory)
        public ulong CustomField = 0x93E2ABDE6B7ul;
    }

    /// <summary>
    /// First-principles re-encoder for the C&gt;S <c>ServerMove</c> RPC — the client reporting its
    /// movement state (a 36-bit server-move timestamp) to the server.
    ///
    /// <b>VERIFICATION STATUS: heuristic-derived, NOT capture-verified. No ServerMove fixture
    /// exists, so the BitDiff DoD is DEFERRED.</b> Only the following are ground-truthed by the
    /// pre-existing <c>BunchScanner.DetectServerMove</c> contract (the source-of-truth for C&gt;S
    /// ServerMove detection):
    /// <code>
    ///   * unreliable (isReliable=0), non-control (isControl=0) bunch
    ///   * BunchDataBits = 230 (ServerMoveBunchDataBits)
    ///   * 36-bit timestamp in the payload: ts_lo 32-bit = payload bytes 7-10 (LE),
    ///     ts_hi 4-bit = payload byte 11 &amp; 0x0F   (i.e. payload bits [56, 92), LSB-first)
    /// </code>
    /// Everything else (the 194 unmodeled payload bits, the exact channel index, and whether the
    /// unreliable header still carries the channel-name field) is an <b>assumption</b> and is
    /// documented as such. The transport header reuses the capture-verified C&gt;S transport framing
    /// shared with <see cref="ClientSulvEmitter"/>.
    /// </summary>
    public static class ClientServerMoveEmitter
    {
        public const uint Magic = 0x500C7696u;
        public const int ServerMoveBunchDataBits = 230;
        public const int TsPayloadBitOffset = 56;   // payload byte 7 (LSB-first: bit 56 == byte 7 bit 0)
        public const int TsLowBits = 32;
        public const int TsHighBits = 4;
        public const int TsTotalBits = TsLowBits + TsHighBits;   // 36
        public const int ChannelNameIndex = 102;                 // EName[102] = Actor (assumed, see note)

        /// <summary>
        /// Re-encode a <see cref="CsServerMoveModel"/> into a structurally-correct C&gt;S ServerMove
        /// datagram. The 36-bit timestamp is placed at the exact payload position the
        /// <c>BunchScanner.DetectServerMove</c> heuristic reads; the remaining 194 payload bits are
        /// zero (unmodeled — no capture exists to derive them from).
        /// </summary>
        public static byte[] Build(CsServerMoveModel m)
        {
            if (m.Timestamp >> TsTotalBits != 0)
                throw new ArgumentException(
                    $"ServerMove timestamp must fit in {TsTotalBits} bits (got {m.Timestamp:X})", nameof(m));

            var w = new Ue5BitWriter(2048);

            // ---- transport header (152 bits, pktinfo=0) — capture-verified, shared with SULV ----
            w.WriteBits(Magic, 32);
            w.WriteBits((ulong)(m.SessionId & 0x3), 2);
            w.WriteBits((ulong)(m.ClientId & 0x7), 3);
            w.WriteBits(0u, 1); // handshake = 0 (game data, not a handshake packet)

            const int histCount = 1;
            uint packed = ((uint)(m.Seq & 0x3FFF) << 18)
                          | ((uint)(m.AckedSeq & 0x3FFF) << 4)
                          | ((uint)((histCount - 1) & 0x0F));
            w.WriteBits(packed, 32);
            w.WriteBits(m.HistoryWord, 32);

            for (int i = 0; i < 6; i++)
                w.WriteBits((m.CustomField >> (i * 8)) & 0xFF, 8);

            w.WriteBits(0u, 1); // hasPktInfo
            w.WriteBits(0u, 1); // hasFrameTime

            // ---- C>S bunch header (unreliable variant) ----
            w.WriteBits(0u, 1);                 // isControl = 0
            w.WriteBits(0u, 1);                 // isReliable = 0  (unreliable)
            w.WriteSip((ulong)m.Channel);       // channel = 3 (SIP) — value unverified (no capture)
            w.WriteBits(0u, 1);                 // hasPkgMapExports = 0
            w.WriteBits(0u, 1);                 // hasMustMapGuids = 0
            w.WriteBits(0u, 1);                 // isPartial = 0
            // NO reliable check sequence here — it is a reliable-only field and this is unreliable.
            w.WriteBits(1u, 1);                 // channel name isHardcoded = 1 (assumed)
            w.WriteSip(ChannelNameIndex);       // channel name index = 102 (EName[102]=Actor, assumed)
            w.WriteSerializeInt((uint)ServerMoveBunchDataBits, 8192); // bdb = 230

            // ---- payload: 230 bits, timestamp at payload bits [56, 92) ----
            w.WriteBits(0u, TsPayloadBitOffset);                       // 56 unmodeled bits (assumed 0)
            w.WriteBits((uint)(m.Timestamp & 0xFFFFFFFFul), TsLowBits); // ts_lo -> bytes 7-10 (LE)
            w.WriteBits((m.Timestamp >> 32) & 0xF, TsHighBits);         // ts_hi -> byte 11 & 0x0F
            w.WriteBits(0u, ServerMoveBunchDataBits - TsPayloadBitOffset - TsTotalBits); // 138 unmodeled bits

            // ---- termination: AoC sentinel '1' + UE5 AddTermination ('1' + pad-to-byte) ----
            w.WriteBits(1u, 1);
            w.AddTermination();
            return w.ToArray();
        }
    }

    /// <summary>
    /// Decoded C&gt;S <c>ServerMove</c> request — the fields the <c>BunchScanner.DetectServerMove</c>
    /// contract exposes, recovered from a datagram produced by <see cref="ClientServerMoveEmitter"/>.
    /// </summary>
    public sealed class CsServerMoveDecoded
    {
        public uint Magic;
        public ushort Seq;
        public ushort AckedSeq;
        public bool IsControl;
        public bool IsReliable;
        public uint Channel;
        /// <summary>Resolved channel-name for the captured name index via <see cref="FNameResolver"/>.</summary>
        public string? Name;
        public int BunchDataBits;
        public ulong Timestamp;
    }

    /// <summary>
    /// Inverse of <see cref="ClientServerMoveEmitter"/>. Validates the <c>BunchScanner.DetectServerMove</c>
    /// contract: the payload must be exactly <see cref="ClientServerMoveEmitter.ServerMoveBunchDataBits"/>
    /// bits and the 36-bit timestamp must be readable at payload byte 7-10 (LE) + byte 11 low nibble.
    /// Self-consistency / deferred-DoD tooling only — there is no capture fixture to diff against.
    /// </summary>
    public static class ClientServerMoveReader
    {
        public static CsServerMoveDecoded Decode(ReadOnlySpan<byte> data)
        {
            var r = new Ue5BitReader(data);
            var d = new CsServerMoveDecoded();

            d.Magic = r.ReadUInt32();
            r.ReadBits(2);                              // session
            r.ReadBits(3);                              // client
            r.ReadBit();                                // handshake
            uint packed = r.ReadUInt32();
            d.Seq = (ushort)((packed >> 18) & 0x3FFF);
            d.AckedSeq = (ushort)((packed >> 4) & 0x3FFF);
            r.ReadBits(32);                             // history word
            r.ReadBits(48);                             // AoC custom field
            r.ReadBit();                                // hasPktInfo
            r.ReadBit();                                // hasFrameTime

            // ---- bunch header ----
            d.IsControl = r.ReadBit() != 0;
            d.IsReliable = r.ReadBit() != 0;
            d.Channel = (uint)r.ReadSip()!.Value;
            r.ReadBit();                                // hasPkgMapExports
            r.ReadBit();                                // hasMustMapGuids
            r.ReadBit();                                // isPartial
            r.ReadBit();                                // nameIsHardcoded
            var nameIdx = (uint)r.ReadSip()!.Value;     // name index (was discarded)
            d.Name = FNameResolver.Resolve((int)nameIdx);
            d.BunchDataBits = (int)r.ReadSerializeInt(8192);

            if (d.BunchDataBits != ClientServerMoveEmitter.ServerMoveBunchDataBits)
                throw new ArgumentException(
                    $"ServerMove BunchDataBits={d.BunchDataBits} (expected " +
                    $"{ClientServerMoveEmitter.ServerMoveBunchDataBits})");

            // ---- payload: recover the timestamp via the EXACT DetectServerMove byte math ----
            var payload = r.GetBytesAt(r.Position, d.BunchDataBits);
            ulong tsLo = (ulong)payload[7] | ((ulong)payload[8] << 8) | ((ulong)payload[9] << 16) | ((ulong)payload[10] << 24);
            ulong tsHi = (ulong)(payload[11] & 0x0F);
            d.Timestamp = tsLo | (tsHi << 32);

            return d;
        }
    }
}
