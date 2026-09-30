using System.Text;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Wire
{
    /// <summary>
    /// One <c>ServerUpdateLevelVisibility</c> (SULV) visibility cell — a single world/streaming
    /// sub-level path the client is reporting to the server.
    /// </summary>
    /// <param name="Flag">Per-cell flag at header bit 46. 0 = newly-visible/changed, 1 =
    /// re-affirmed (observed; see <c>CS_Gameplay_Wire_Format.md</c>).</param>
    /// <param name="Path">The 88-char Unreal asset path (a 63-char constant prefix + a 25-char
    /// uppercase-alphanumeric id), e.g. <c>/Game/Levels/Verra_World_Master/.../_Generated_/AAAAAAAAAAAAAAAAAAAAAAAAA</c>.
    /// The emitter appends the trailing NUL itself (the wire length field is 89 = 88 + 1).</param>
    public sealed record CsSulvCell(bool Flag, string Path);

    /// <summary>
    /// Structured model for a captured C&gt;S <c>ServerUpdateLevelVisibility</c> datagram.
    /// Carries only the SEMANTIC content (path ids, per-cell flags, sequence counters); the byte
    /// re-encode is performed independently by <see cref="ClientSulvEmitter"/> and validated by
    /// <c>BitDiff</c> against the real captured bytes (no captured bytes are baked in here).
    ///
    /// The four <c>init</c>-style transport values (<see cref="SessionId"/>, <see cref="ClientId"/>,
    /// <see cref="HistoryWord"/>, <see cref="CustomField"/>) are constant across the capture window
    /// and default to the captured values; per-packet values (<see cref="Seq"/>, <see cref="CheckSeq"/>,
    /// <see cref="AckedSeq"/>, <see cref="Cells"/>) are set per fixture.
    /// </summary>
    public sealed class CsSulvModel
    {
        /// <summary>Transport FNetPacketNotify packet sequence (14 bits).</summary>
        public ushort Seq;
        /// <summary>Transport acked incoming sequence (14 bits). Constant 14290 across the capture.</summary>
        public ushort AckedSeq = 14290;
        /// <summary>Reliable channel-3 check sequence (bunch header, <c>SerializeInt(1024)</c>).</summary>
        public int CheckSeq;
        /// <summary>The visibility cells in order (N = BunchDataBits / 834; no explicit count on the wire).</summary>
        public IReadOnlyList<CsSulvCell> Cells = Array.Empty<CsSulvCell>();

        // Per-capture transport identity (constant across the 11-packet window).
        public byte SessionId = 0;
        public byte ClientId = 7;
        public uint HistoryWord = 0x003FFFFFFu;  // 0x03FFFFFF = 26 low bits set (FNetChannelHistory)
        public ulong CustomField = 0x93E2ABDE6B7ul;
    }

    /// <summary>
    /// First-principles re-encoder for the C&gt;S <c>ServerUpdateLevelVisibility</c> (SULV) RPC —
    /// the client telling the server which world/streaming sub-levels it currently sees.
    ///
    /// Wire layout (capture-derived, byte-faithful; see <c>CS_Gameplay_Wire_Format.md</c>):
    /// <code>
    /// transport (152 bits, pktinfo=0):
    ///   magic(32)=0x500c7696, session(2), client(3), handshake(1)=0,
    ///   packed(32)=(seq&0x3FFF)&lt;&lt;18 | (acked&0x3FFF)&lt;&lt;4 | (histCount-1)&amp;0x0F  [histCount=1],
    ///   hist(32) x 1 = 0x03FFFFFF, custom(48)=0x93e2abde6b7, hasPktInfo(1)=0, hasFrameTime(1)=0
    /// bunch header (45 bits, 152 -&gt; 197; NO IsPaused bit on this C&gt;S variant):
    ///   isControl(1)=0, isReliable(1)=1, ch SIP=3,
    ///   hasPkgMapExports(1)=0, hasMustMapGuids(1)=0, isPartial(1)=0,
    ///   checkSeq SerializeInt(1024),
    ///   nameIsHardcoded(1)=1, nameIdx SIP=102 (EName[102]=Actor),
    ///   bdb SerializeInt(8192) = N * 834
    /// payload: N cells x 834 bits, N = bdb // 834 (count is NOT explicit — derived from bdb):
    ///   [header(49) = 0x30c2d1703186 | flag&lt;&lt;46] [len(32)=89] [88 path chars + 1 NUL] [footer(41)=0]
    /// termination: sentinel '1' + UE5 AddTermination('1' + pad-to-byte)  (trailing 0x3)
    /// </code>
    /// </summary>
    public static class ClientSulvEmitter
    {
        public const uint Magic = 0x500C7696u;
        public const int CellBits = 834;
        public const int CellHeaderBits = 49;
        public const int CellLenBits = 32;
        public const int CellChars = 89;        // 88 path + 1 trailing NUL
        public const int CellFooterBits = 41;
        public const int CellHeaderFlagBit = 46;
        public const ulong CellHeaderBase = 0x30C2D1703186ul;  // flag=0 header (flag bit 46 ORed in when set)
        public const int ChannelIndex = 3;
        public const int NameChannelIndex = 102;  // EName[102] = Actor

        /// <summary>
        /// Re-encode a <see cref="CsSulvModel"/> into the exact captured C&gt;S SULV datagram bytes.
        /// </summary>
        public static byte[] Build(CsSulvModel m)
        {
            if (m.Cells.Count == 0)
                throw new ArgumentException("SULV model must have at least one cell", nameof(m));

            var w = new Ue5BitWriter(2048);

            // ---- transport header (152 bits) ----
            w.WriteBits(Magic, 32);
            w.WriteBits((ulong)(m.SessionId & 0x3), 2);
            w.WriteBits((ulong)(m.ClientId & 0x7), 3);
            w.WriteBits(0u, 1); // handshake = 0 (game data, not a handshake packet)

            // FNetPacketNotify packed word: (seq<<18 | acked<<4 | histCount-1), histCount = 1.
            const int histCount = 1;
            uint packed = ((uint)(m.Seq & 0x3FFF) << 18)
                          | ((uint)(m.AckedSeq & 0x3FFF) << 4)
                          | ((uint)((histCount - 1) & 0x0F));
            w.WriteBits(packed, 32);
            w.WriteBits(m.HistoryWord, 32);

            // 48-bit AoC custom field, written LSB-first (6 bytes, each LSB-first).
            for (int i = 0; i < 6; i++)
                w.WriteBits((m.CustomField >> (i * 8)) & 0xFF, 8);

            // PacketInfo: hasPktInfo=0 -> no jitter; the trailing hasFrameTime bit is present = 0.
            w.WriteBits(0u, 1); // hasPktInfo
            w.WriteBits(0u, 1); // hasFrameTime

            // ---- C>S bunch header (45 bits; NO IsPaused on this direction) ----
            w.WriteBits(0u, 1);                 // isControl = 0
            w.WriteBits(1u, 1);                 // isReliable = 1
            w.WriteSip(ChannelIndex);           // channel = 3
            w.WriteBits(0u, 1);                 // hasPkgMapExports = 0
            w.WriteBits(0u, 1);                 // hasMustMapGuids = 0
            w.WriteBits(0u, 1);                 // isPartial = 0
            w.WriteSerializeInt((uint)m.CheckSeq, 1024); // check sequence (reliable only)
            w.WriteBits(1u, 1);                 // channel name isHardcoded = 1
            w.WriteSip(NameChannelIndex);       // channel name index = 102 (EName[102] = Actor)

            int bdb = m.Cells.Count * CellBits;
            w.WriteSerializeInt((uint)bdb, 8192); // bunch data bits = N * 834 (C->S fixed-13)

            // ---- payload: N cells x 834 bits ----
            foreach (var cell in m.Cells)
            {
                if (cell.Path.Length != CellChars - 1)
                    throw new ArgumentException(
                        $"SULV cell path must be {CellChars - 1} chars (got {cell.Path.Length})");

                ulong header = CellHeaderBase | (cell.Flag ? 1ul << CellHeaderFlagBit : 0ul);
                w.WriteBits(header, CellHeaderBits);   // 49-bit header
                w.WriteBits((uint)CellChars, CellLenBits); // len = 89
                byte[] path = Encoding.ASCII.GetBytes(cell.Path);
                for (int i = 0; i < path.Length; i++)
                    w.WriteBits(path[i], 8);           // 88 path chars
                w.WriteBits(0u, 8);                    // trailing NUL (char 88)
                w.WriteBits(0u, CellFooterBits);       // 41-bit footer = 0
            }

            // ---- termination: AoC sentinel '1' + UE5 AddTermination ('1' + pad) ----
            w.WriteBits(1u, 1);
            w.AddTermination();
            return w.ToArray();
        }
    }
}
