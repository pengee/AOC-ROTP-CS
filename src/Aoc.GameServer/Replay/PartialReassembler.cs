using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Replay
{
    /// <summary>
    /// One logical content region after partial-bunch reassembly: the merged BunchDataBits of
    /// a bunch chain (or a single non-partial bunch), with its content copied into a contiguous
    /// buffer so the region can be walked with ContentBlockReader regardless of which packets
    /// the chunks arrived in. <see cref="RegionIndex"/> is the monotonic, stream-order region
    /// number — the client parses regions in the same order, so the diff aligns per index.
    /// <see cref="ExportBits"/> is nonzero only in <c>preserveExports</c> mode: the bit-length
    /// of the export-section prefix(s) retained at the start of (or inside) the region.
    /// </summary>
    public readonly record struct CompletedRegion(
        byte[] Content,
        int ContentBits,
        int Channel,
        int ChSeq,       // the opening chunk's ChSequence (informational; 0 when unknown)
        int RegionIndex,
        int ExportBits = 0);

    /// <summary>
    /// Cross-packet partial-bunch reassembly, modeled on the client's
    /// <c>UActorChannel::ReceivedNextBunch</c> common path:
    ///   - non-partial bunch          → one completed region immediately;
    ///   - partial chain (initial…final, possibly across packets) → merged into one region
    ///     when the chunk with <c>PartialFinal</c> arrives;
    ///   - a non-partial bunch on a channel with a half-open partial chain, or the replay
    ///     ending mid-chain → the chain is dropped and counted (<see cref="DropCount"/>), so
    ///     the diff attributes the gap to reassembly rather than to the block grammar.
    /// Content bits are copied out of the source packets as chunks arrive, so by the time a
    /// chain completes the merged region is fully materialized.
    /// </summary>
    public sealed class PartialReassembler
    {
        private readonly Action<CompletedRegion> _onRegion;
        private readonly bool _filterNonActorChannels;
        private readonly Action<int, ContentBlockReader.NetworkGuid>? _onExport;
        private readonly bool _preserveExports;

        // Per-channel pending partial chain: ordered (content bytes, bit count) pieces.
        private readonly Dictionary<int, List<(byte[] Bytes, int Bits)>> _partials = new();
        private readonly Dictionary<int, int> _openSeq = new();

        // preserveExports mode: per-channel export-section bits retained so far in the
        // current chain (a whole bunch consumes it immediately, a partial chain accumulates
        // across chunks and attaches to the region when the chain completes).
        private readonly Dictionary<int, int> _chainExportBits = new();

        /// <summary>Number of completed regions emitted so far.</summary>
        public int CompletedCount { get; private set; }

        /// <summary>Number of half-open partial chains abandoned (dropped).</summary>
        public int DropCount { get; private set; }

        /// <summary>Monotonic region counter assigned on completion (stream order).</summary>
        public int RegionIndexCounter { get; private set; }

        /// <param name="onRegion">Invoked for every completed content region in stream order.</param>
        /// <param name="filterNonActorChannels">
        /// When true, regions on channels 0–2 (Control/Voice/DataStream) are skipped BEFORE a
        /// region index is assigned, so <see cref="RegionIndexCounter"/> stays contiguous over
        /// walked (actor) regions — the client never RCP-walks ch0/1/2, and the diff aligns the
        /// region index with the client's walk order. Default false: unfiltered regions keep
        /// stream order (legacy diagnostic behavior).
        /// </param>
        /// <param name="onExport">
        /// Invoked for every non-NULL NetGUID entry parsed from a bunch's export section, in
        /// wire order: (channel, guid). The client registers these into its per-channel export
        /// history (UIntrepidNetServerPackageMap) before walking the bunch content, so a
        /// downstream NetGuidExportTracker should do the same (Phase 2b).
        /// </param>
        public PartialReassembler(
            Action<CompletedRegion> onRegion,
            bool filterNonActorChannels = false,
            Action<int, ContentBlockReader.NetworkGuid>? onExport = null,
            bool preserveExports = false)
        {
            _onRegion = onRegion;
            _filterNonActorChannels = filterNonActorChannels;
            _onExport = onExport;
            _preserveExports = preserveExports;
        }

        /// <summary>Feed one framed bunch chunk (in stream order) from <paramref name="raw"/>.</summary>
        public void Feed(BunchChunk chunk, byte[] raw)
        {
            // Apply per-bunch framing-drift shift (see BunchFramingWalker.ContentShift).
            // Shift 0 is the historical behavior; non-zero corrects a small bit offset that
            // would otherwise desync every subsequent SIP read in the bunch.
            int effectiveBits = chunk.ContentBitCount - chunk.ContentShift;
            if (effectiveBits < 0) effectiveBits = 0;
            byte[] content = new byte[(effectiveBits + 7) / 8];
            CopyBitRange(raw, chunk.ContentStartBit + chunk.ContentShift, effectiveBits, content, 0);
            int contentBits = effectiveBits;
            int exportBits = 0;

            // Strip per-bunch NetGUID export section (consumed by ReceiveNetGUIDBunch
            // before the client walks the bunch content). Proven grammar (Phase 0E):
            //   gate(1) + count(int32) + per-entry: GUID(128) + optional outer+path+checksum.
            if (chunk.HasExports)
            {
                int stripped = StripExportSection(content, 0, contentBits, _onExport, chunk.Channel);
                if (stripped > 0)
                {
                    exportBits = stripped;
                    int remaining = contentBits - stripped;
                    if (remaining > 0 && !_preserveExports)
                    {
                        // Export sections are ≡1 (mod 8): a 1-bit gate + 32-bit count + per-entry
                        // GUID(128)/flags(8)/path/checksum pieces that are all byte-aligned, so the
                        // total is 33 + 8k bits. A byte-level shift (the old `(stripped & 7) == 0`
                        // guard) is therefore NEVER taken, leaving the content buffer prefixed with
                        // garbage export bits while contentBits is already reduced — the block
                        // walker then parses those bits as headers and emits MALFORMED. Shift
                        // bit-by-bit with CopyBitRange (preserves the LSB-first stream) so the
                        // region starts exactly after the export section.
                        byte[] trimmed = new byte[(remaining + 7) / 8];
                        CopyBitRange(content, stripped, remaining, trimmed, 0);
                        content = trimmed;
                    }
                    if (!_preserveExports) contentBits = remaining;
                    // In preserve mode the export bits stay at the region start (or mid-region
                    // for a later chain chunk); ExportBits accumulates so consumers know the
                    // layout [exports][content] of each contributing chunk.
                }
            }

            if (!chunk.IsPartial)
            {
                // A whole bunch is its own region. A half-open chain on this channel is a
                // protocol violation at this point — drop it rather than merge wrongly.
                if (_partials.Remove(chunk.Channel)) DropCount++;
                _openSeq.Remove(chunk.Channel);
                _chainExportBits.Remove(chunk.Channel);
                // 0/1-bit region (e.g. a pure-export bunch whose content was fully stripped):
                // produces no content blocks client-side — skip the phantom region so the
                // region index stays aligned with the client (mirrors the partial branch guard).
                if (contentBits >= 2) Emit(content, contentBits, chunk.Channel, chunk.ChSeq, exportBits);
                return;
            }

            if (chunk.PartialInitial || !_partials.TryGetValue(chunk.Channel, out var acc))
            {
                // Start (or restart) a chain for this channel.
                _partials[chunk.Channel] = new List<(byte[], int)> { (content, contentBits) };
                _openSeq[chunk.Channel] = chunk.ChSeq;
                _chainExportBits[chunk.Channel] = exportBits;
            }
            else
            {
                acc.Add((content, contentBits));
                _chainExportBits[chunk.Channel] = _chainExportBits.TryGetValue(chunk.Channel, out int prev) ? prev + exportBits : exportBits;
            }

            if (!chunk.PartialFinal) return;

            // Chain complete — merge all pieces into one contiguous region.
            var collected = _partials[chunk.Channel];
            _partials.Remove(chunk.Channel);
            bool hadOpen = _openSeq.Remove(chunk.Channel, out int openSeq);

            int totalBits = 0;
            foreach (var (_, bits) in collected) totalBits += bits;
            if (totalBits < 2)
            {
                // A 0/1-bit chain produces no content blocks client-side — skip the phantom region.
                _chainExportBits.Remove(chunk.Channel);
                return;
            }

            byte[] merged = new byte[(totalBits + 7) / 8];
            int bitOffset = 0;
            foreach (var (piece, bits) in collected)
            {
                CopyBitRange(piece, 0, bits, merged, bitOffset);
                bitOffset += bits;
            }
            int chainExports = _chainExportBits.Remove(chunk.Channel, out int ex) ? ex : 0;
            Emit(merged, totalBits, chunk.Channel, hadOpen ? openSeq : chunk.ChSeq, chainExports);
        }

        /// <summary>Drop every half-open chain (called when the replay stream ends).</summary>
        public void AbandonAll()
        {
            if (_partials.Count == 0) return;
            DropCount += _partials.Count;
            _partials.Clear();
            _openSeq.Clear();
            _chainExportBits.Clear();
        }

        private void Emit(byte[] content, int contentBits, int channel, int chSeq, int exportBits = 0)
        {
            // Channels 0-2 are Control/Voice/DataStream: the client never walks their content
            // as actor blocks, so when filtering they must not consume a region index (keeps
            // RegionIndex contiguous over walked actor regions for per-index alignment).
            if (_filterNonActorChannels && channel < 3) return;
            _onRegion(new CompletedRegion(content, contentBits, channel, chSeq, RegionIndexCounter++, exportBits));
            CompletedCount++;
        }

        /// <summary>
        /// Copy <paramref name="bitCount"/> bits from <paramref name="src"/> starting at bit
        /// <paramref name="srcStartBit"/> into <paramref name="dst"/> at bit
        /// <paramref name="dstStartBit"/>, preserving the LSB-first bit convention so a
        /// Ue5BitReader over <paramref name="dst"/> sees the same bit stream.
        /// </summary>
        private static void CopyBitRange(byte[] src, int srcStartBit, int bitCount, byte[] dst, int dstStartBit)
        {
            if (bitCount <= 0) return;
            for (int i = 0; i < bitCount; i++)
            {
                int bit = (src[(srcStartBit + i) >> 3] >> ((srcStartBit + i) & 7)) & 1;
                if (bit != 0)
                {
                    int dstBit = dstStartBit + i;
                    dst[dstBit >> 3] |= (byte)(1 << (dstBit & 7));
                }
            }
        }

        /// <summary>
        /// Parse and return the bit-length of the NetGUID export section at the start of a
        /// bunch's content. Returns 0 if parsing fails (conservative: keep all bits).
        /// Grammar (proven bit-exact on the capture, IDA sub_427E810 + sub_42740F0; ch3
        /// seq954 consumes exactly 3545 bits and seq956 exactly 873 — the whole BunchDataBits
        /// of a 100%-exports chunk):
        ///   gate(1) + count(int32) + per-entry:
        ///     guid(128); guid==0 → entry ends (NULL, no flags read);
        ///     flags(8); flags&1 (hasPath) → recursive outer entry, then FString path,
        ///     then (flags&4 → int32 checksum).
        /// All reads are bit-oriented from the content start; the 1-bit gate makes every raw
        /// field appear shifted left by one (count 0x02 reads as 1, etc.).
        /// Every non-NULL entry's GUID (including recursive outer GUIDs) is reported via
        /// <paramref name="onExport"/> in wire order — the client registers these into its
        /// per-channel export history before walking the bunch content.
        /// </summary>
        internal static int StripExportSection(
            byte[] buf, int startBit, int totalBits,
            Action<int, ContentBlockReader.NetworkGuid>? onExport, int channel)
        {
            var r = new Ue5BitReader(buf, totalBits);
            r.Position = startBit;

            if (r.ReadBit() == 1) return 0; // bHasRepLayoutExport — not seen in captures; keep all bits
            uint count = r.ReadUInt32();    // 32 bits from bit 1 (value = rawDword >> 1)
            if (count == 0 || count > 1000 || r.Overflowed) return 0;

            for (uint i = 0; i < count; i++)
            {
                if (!ReadExportEntry(ref r, 0, onExport, channel)) return 0;
            }
            return r.Overflowed ? 0 : (r.Position - startBit);
        }

        /// <summary>
        /// One export entry, mirroring IDA sub_42740F0. Returns false (no strip) if the
        /// remaining bits cannot satisfy the entry's fixed fields.
        /// <c>Ue5BitReader</c> is a ref struct — it MUST be passed by ref so the recursive
        /// outer-entry reads advance the caller's position (passing by value would re-read
        /// from the stale position and corrupt the parse).
        /// </summary>
        private static bool ReadExportEntry(
            ref Ue5BitReader r, int depth,
            Action<int, ContentBlockReader.NetworkGuid>? onExport, int channel)
        {
            if (depth > 16 || r.RemainingBits < 128) return false;
            ulong low64 = r.ReadUInt64();
            ulong high64 = r.ReadUInt64();  // full 128-bit GUID consumed
            if (low64 == 0) return true;    // NULL guid — entry ends, no flags/path/checksum
            // Wire layout = IntrepidNetGuid.Read: ObjectId = low64, ServerId = low32 of
            // high64, Randomizer = high32 of high64. Report before recursing so the outer
            // entry of a hasPath entry (read next) registers in wire order.
            // Report the entry's GUID first (entry-before-outer wire order). onExport does not
            // feed the export-index tracker, so this ordering only affects NetGuid/ActorPath
            // string attribution (NetGuid uses first-wins in the consumer).
            onExport?.Invoke(channel, new ContentBlockReader.NetworkGuid
            {
                ObjectId = low64,
                ServerId = (uint)high64,
                Randomizer = (uint)(high64 >> 32),
            });
            if (r.RemainingBits < 8) return false;
            byte flags = r.ReadUInt8();
            if ((flags & 1) == 0) return true; // no path — entry ends after guid+flags
            // hasPath: the outer entry is a full recursive entry (read entirely — including
            // its own outer chain, path and checksum) BEFORE this entry's own path.
            if (!ReadExportEntry(ref r, depth + 1, onExport, channel)) return false;
            string? path = ReadFString(ref r);
            if (path is null) return false;
            if ((flags & 4) != 0)
            {
                if (r.RemainingBits < 32) return false;
                r.Position += 32; // checksum uint32
            }
            // Re-invoke with the resolved path. The consumer applies ActorPath last-wins, so
            // the current entry's path (resolved after its outer) wins over the outer's path.
            onExport?.Invoke(channel, new ContentBlockReader.NetworkGuid
            {
                ObjectId = low64,
                ServerId = (uint)high64,
                Randomizer = (uint)(high64 >> 32),
                Path = path,
            });
            return true;
        }

        /// <summary>
        /// Read one FString (int32 length; positive ANSI incl. NUL terminator, negative UTF-16).
        /// Returns the decoded string (the trailing NUL stripped for ANSI), or null if the
        /// declared length overruns the remaining bits. B4 (Phase 3) uses this to capture the
        /// hasPath export entry's actor path.
        /// </summary>
        private static string? ReadFString(ref Ue5BitReader r)
        {
            if (r.RemainingBits < 32) return null;
            int len = unchecked((int)r.ReadUInt32());
            if (len == 0) return "";
            if (len > 0 && len < 0x100000)                            // ANSI incl. NUL
            {
                if (r.RemainingBits < (long)len * 8) return null;
                var sb = new System.Text.StringBuilder(len - 1);
                for (int i = 0; i < len; i++)
                {
                    byte b = r.ReadUInt8();
                    if (i < len - 1) sb.Append((char)b);
                }
                return sb.ToString();
            }
            if (len < 0 && len > -0x100000)                           // UTF-16
            {
                int count = -len;
                if (r.RemainingBits < (long)count * 16) return null;
                var sb = new System.Text.StringBuilder(count);
                for (int i = 0; i < count; i++)
                {
                    byte lo = r.ReadUInt8();
                    byte hi = r.ReadUInt8();
                    sb.Append((char)(lo | (hi << 8)));
                }
                return sb.ToString();
            }
            return null;
        }
    }
}