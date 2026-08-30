using System.Text;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Wire
{
    /// <summary>
    /// One decoded <c>ServerUpdateLevelVisibility</c> (SULV) visibility cell.
    /// </summary>
    /// <param name="Flag">Per-cell flag at header bit 46.</param>
    /// <param name="Path">The 88-char Unreal asset path (trailing NUL stripped).</param>
    public sealed record CsSulvDecodedCell(bool Flag, string Path);

    /// <summary>
    /// Full decode of a captured C&gt;S <c>ServerUpdateLevelVisibility</c> datagram — the
    /// inverse of <see cref="ClientSulvEmitter.Build"/>. Parses the 152-bit transport prefix,
    /// the 45-bit C&gt;S bunch header, and the N × 834-bit visibility cells back into semantic
    /// fields. Used as a round-trip oracle (decode a real capture and compare to the
    /// machine-extracted fixture model) and to ground <c>CS_Gameplay_Wire_Format.md</c>.
    ///
    /// Unlike <see cref="BunchScanner.DetectServerUpdateLevelVisibility"/> (a forward
    /// signature scan for the <c>12-byte "_Generated_/"</c> string), this reader consumes the
    /// exact bit layout, so it recovers per-cell flags, sequence counters, and the full path
    /// rather than just the package name. The scanner heuristic is kept as the cheap online
    /// detector; this reader is the offline byte-exact decode.
    /// </summary>
    public sealed class CsSulvDecoded
    {
        // ---- transport (152 bits) ----
        public uint Magic;
        public byte SessionId;
        public byte ClientId;
        public bool Handshake;
        public ushort Seq;
        public ushort AckedSeq;
        public byte HistoryCount;
        public uint HistoryWord;
        public ulong CustomField;
        public bool HasPktInfo;
        public bool HasFrameTime;

        // ---- C>S bunch header (45 bits) ----
        public bool IsControl;
        public bool IsReliable;
        public uint Channel;
        public bool HasPkgMapExports;
        public bool HasMustMapGuids;
        public bool IsPartial;
        public int CheckSeq;
        public bool NameIsHardcoded;
        public uint NameIndex;
        /// <summary>Resolved name for <see cref="NameIndex"/> via <see cref="FNameResolver"/> (e.g. "Actor").</summary>
        public string? Name;
        public int BunchDataBits;

        // ---- payload: N cells x 834 bits ----
        public IReadOnlyList<CsSulvDecodedCell> Cells = Array.Empty<CsSulvDecodedCell>();

        // ---- bits after the last cell (sentinel '1' + termination '1' + pad) ----
        public int TrailingBits;
        public uint TrailingValue;
    }

    /// <summary>
    /// First-principles decoder for the C&gt;S <c>ServerUpdateLevelVisibility</c> (SULV) datagram —
    /// the exact inverse of <see cref="ClientSulvEmitter"/>. See <c>CS_Gameplay_Wire_Format.md</c>.
    /// </summary>
    public static class ClientSulvReader
    {
        /// <summary>
        /// Decode the full C&gt;S SULV datagram. Throws <see cref="ArgumentException"/> if the
        /// magic, cell length, or BunchDataBits are not consistent with the SULV layout.
        /// </summary>
        public static CsSulvDecoded Decode(ReadOnlySpan<byte> data)
        {
            var r = new Ue5BitReader(data);
            var d = new CsSulvDecoded();

            // ---- transport header (152 bits) ----
            d.Magic = r.ReadUInt32();
            if (d.Magic != ClientSulvEmitter.Magic)
                throw new ArgumentException($"Bad magic 0x{d.Magic:X8} (expected 0x{ClientSulvEmitter.Magic:X8})");
            d.SessionId = (byte)r.ReadBits(2);
            d.ClientId = (byte)r.ReadBits(3);
            d.Handshake = r.ReadBit() == 1;

            uint packed = r.ReadUInt32();
            d.Seq = (ushort)(packed >> 18 & 0x3FFF);
            d.AckedSeq = (ushort)(packed >> 4 & 0x3FFF);
            d.HistoryCount = (byte)((packed & 0x0F) + 1);
            for (int i = 0; i < d.HistoryCount; i++)
            {
                uint h = r.ReadUInt32();
                if (i == 0) { d.HistoryWord = h; }
            }

            ulong custom = 0;
            for (int i = 0; i < 6; i++)
                custom |= (ulong)r.ReadBits(8) << (i * 8);
            d.CustomField = custom;

            d.HasPktInfo = r.ReadBit() == 1;
            d.HasFrameTime = r.ReadBit() == 1;

            // ---- C>S bunch header (45 bits; NO IsPaused on this direction) ----
            d.IsControl = r.ReadBit() == 1;
            d.IsReliable = r.ReadBit() == 1;
            d.Channel = (uint)r.ReadSip()!.Value;
            d.HasPkgMapExports = r.ReadBit() == 1;
            d.HasMustMapGuids = r.ReadBit() == 1;
            d.IsPartial = r.ReadBit() == 1;
            d.CheckSeq = (int)r.ReadSerializeInt(1024);
            d.NameIsHardcoded = r.ReadBit() == 1;
            d.NameIndex = (uint)r.ReadSip()!.Value;
            d.Name = FNameResolver.Resolve((int)d.NameIndex);
            d.BunchDataBits = (int)r.ReadSerializeInt(8192);

            // ---- payload: N cells x 834 bits (count derived from BunchDataBits) ----
            if (d.BunchDataBits == 0 || d.BunchDataBits % ClientSulvEmitter.CellBits != 0)
                throw new ArgumentException(
                    $"SULV BunchDataBits={d.BunchDataBits} is not a positive multiple of " +
                    $"{ClientSulvEmitter.CellBits}");
            int n = d.BunchDataBits / ClientSulvEmitter.CellBits;
            var cells = new List<CsSulvDecodedCell>(n);
            for (int i = 0; i < n; i++)
            {
                ulong header = r.ReadBits(ClientSulvEmitter.CellHeaderBits);
                bool flag = ((header >> ClientSulvEmitter.CellHeaderFlagBit) & 1) == 1;

                uint len = (uint)r.ReadBits(ClientSulvEmitter.CellLenBits);
                if (len != ClientSulvEmitter.CellChars)
                    throw new ArgumentException($"SULV cell {i} length={len} (expected {ClientSulvEmitter.CellChars})");

                var buf = new byte[len];
                for (int b = 0; b < len; b++)
                    buf[b] = (byte)r.ReadBits(8);

                // 41-bit trailing footer (all-zero in capture). Consume it so the cell
                // spans exactly CellBits=834 bits and the next cell / trailing sentinel
                // stays bit-aligned.
                r.ReadBits(ClientSulvEmitter.CellFooterBits);

                int nul = Array.IndexOf(buf, (byte)0);
                int pathLen = nul < 0 ? buf.Length : nul;
                cells.Add(new CsSulvDecodedCell(flag, Encoding.ASCII.GetString(buf, 0, pathLen)));
            }
            d.Cells = cells;

            // ---- trailing bits (sentinel '1' + termination '1' + pad-to-byte) ----
            d.TrailingBits = r.RemainingBits;
            d.TrailingValue = r.RemainingBits > 0 ? (uint)r.ReadBits(r.RemainingBits) : 0u;

            return d;
        }
    }
}
