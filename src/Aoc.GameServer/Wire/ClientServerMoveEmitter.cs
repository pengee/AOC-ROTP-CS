using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Wire
{
    /// <summary>
    /// Structured model for a C→S <c>ServerMovePacked</c> request: the transport/bunch identity
    /// plus the capture-verified <see cref="ServerMovePayload"/>.
    ///
    /// <b>Status: payload = TRACE-VERIFIED (2026-09-24 ch19 capture, 629 bunches); the transport
    /// header = capture-verified (shared with SULV); the unreliable bunch header = grammar-inherited
    /// (the hunt capture logs payload bits only, so the bunch-header fields stay unverified).</b>
    /// The channel index is per-session (the pawn's actor channel = the index the server assigned at
    /// spawn — 19 in the 2026-09-24 session, ch78/90/94/111 in the recorded capture), so it is a
    /// model field, not a constant.
    /// </summary>
    public sealed class CsServerMoveModel
    {
        /// <summary>Transport FNetPacketNotify packet sequence (14 bits).</summary>
        public ushort Seq;
        /// <summary>Transport acked incoming sequence (14 bits).</summary>
        public ushort AckedSeq = 14290;
        /// <summary>
        /// The actor channel this movement bunch rides (SIP). Per-session — 19 in the 2026-09-24
        /// capture; the old hard-coded 3 was wrong (UE channel indices are symmetric and the
        /// movement RPCs ride the pawn's actor channel).
        /// </summary>
        public int Channel = 19;
        /// <summary>The capture-verified bunch payload (frame + header + timestamp + move records).</summary>
        public required ServerMovePayload Payload;

        // Per-capture transport identity (constant across the capture window — shared with the SULV
        // transport framing, which IS capture-verified).
        public byte SessionId = 0;
        public byte ClientId = 7;
        public uint HistoryWord = 0x003FFFFFFu;  // 0x03FFFFFF = 26 low bits set (FNetChannelHistory)
        public ulong CustomField = 0x93E2ABDE6B7ul;
    }

    /// <summary>
    /// Re-encoder for the C→S <c>ServerMovePacked</c> RPC — the client reporting its movement batch
    /// to the server.
    ///
    /// <b>VERIFICATION STATUS: the payload is TRACE-VERIFIED</b> (see <see cref="ServerMovePayload"/>;
    /// the oracle = the 629-bunch decode + the byte-exact re-encode in
    /// <c>ServerMoveCaptureDecodeTests</c>). The transport header reuses the capture-verified C→S
    /// transport framing shared with <see cref="ClientSulvEmitter"/>. The unreliable bunch-header
    /// fields below the channel (hasPkgMapExports/nameIsHardcoded/name index) remain
    /// grammar-inherited assumptions — the hunt capture logs payload bits only, so they are not
    /// verifiable from it; BunchDataBits is now the variable payload length (fixed-13 SerializeInt).
    /// </summary>
    public static class ClientServerMoveEmitter
    {
        public const uint Magic = 0x500C7696u;
        /// <summary>EName[102] = Actor — the bunch-header name index (grammar-inherited assumption).</summary>
        public const int ChannelNameIndex = 102;

        /// <summary>
        /// Re-encode a <see cref="CsServerMoveModel"/> into a C→S ServerMovePacked datagram. The
        /// bunch data bits = the payload's bit count (variable — 230 was only the single-standing-move
        /// minimum the legacy heuristic keyed on).
        /// </summary>
        public static byte[] Build(CsServerMoveModel m)
        {
            var payloadBytes = m.Payload.Encode();
            int payloadBits = m.Payload.BitCount;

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
            w.WriteSip((ulong)m.Channel);       // channel — per-session (19 in the 2026-09-24 capture)
            w.WriteBits(0u, 1);                 // hasPkgMapExports = 0 (grammar-inherited)
            w.WriteBits(0u, 1);                 // hasMustMapGuids = 0 (grammar-inherited)
            w.WriteBits(0u, 1);                 // isPartial = 0
            // NO reliable check sequence here — it is a reliable-only field and this is unreliable.
            w.WriteBits(1u, 1);                 // channel name isHardcoded = 1 (grammar-inherited)
            w.WriteSip(ChannelNameIndex);       // channel name index = 102 (EName[102]=Actor, grammar-inherited)
            w.WriteSerializeInt((uint)payloadBits, 8192); // bdb = the payload length (C->S fixed-13)

            // ---- payload: the capture-verified frame (see ServerMovePayload) ----
            foreach (byte b in payloadBytes)
                w.WriteUInt8(b);

            // ---- termination: AoC sentinel '1' + UE5 AddTermination ('1' + pad-to-byte) ----
            w.WriteBits(1u, 1);
            w.AddTermination();
            return w.ToArray();
        }
    }

    /// <summary>
    /// Decoded C→S <c>ServerMovePacked</c> request — the transport/bunch identity plus the
    /// capture-verified payload (see <see cref="ServerMovePayload"/>).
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
        public ServerMovePayload Payload = null!;
    }

    /// <summary>
    /// Inverse of <see cref="ClientServerMoveEmitter"/>: parses the datagram down to the payload and
    /// hands it to <see cref="ServerMovePayload.Decode"/> (which enforces the SIP length law and the
    /// fixed frame offsets).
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

            // ---- payload: the capture-verified frame ----
            var payload = r.GetBytesAt(r.Position, d.BunchDataBits);
            d.Payload = ServerMovePayload.Decode(payload, d.BunchDataBits);

            return d;
        }
    }
}
