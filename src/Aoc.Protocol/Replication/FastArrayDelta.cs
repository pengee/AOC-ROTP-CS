using Aoc.Protocol.Wire;

namespace Aoc.Protocol.Replication
{
    /// <summary>
    /// One changed element of a FastArray delta run.
    /// </summary>
    public sealed class FastArrayDeltaElement
    {
        /// <summary>The element's replication key (wire: u32 LE). Matches the client log's new_element element_id.</summary>
        public uint RepKey { get; set; }

        /// <summary>The element's owner object id (wire: u64 LE = the FIntrepidNetworkGUID's low 64; the high 64 is not serialized here).</summary>
        public ulong ObjectId { get; set; }

        /// <summary>The element's payload word (wire: u32 LE, raw bits). For StatInt32InstRep this is an IEEE f32 bit pattern in the capture.</summary>
        public uint ValueRaw { get; set; }
    }

    /// <summary>
    /// A decoded FastArray delta run: the typed model the writer re-encodes from.
    /// </summary>
    public sealed class FastArrayDelta
    {
        /// <summary>The array's total element count (wire: u32 LE). Equals the client log's received element_count, NOT the delta size.</summary>
        public uint ArrayElementCount { get; set; }

        /// <summary>Number of changed elements in the run (wire: u32 LE immediately before the run). Equals the client log's num_changed.</summary>
        public uint NumChanged { get; set; }

        /// <summary>
        /// The header's middle u64 ([u32 cnt][THIS u64][u32 nc]). Zero in every located fixture
        /// so far; decoded rather than hardcoded so the writer reproduces whatever was read.
        /// Semantics (BaseRepKey? reserved?) are a documented residual.
        /// </summary>
        public ulong ZeroField { get; set; }

        /// <summary>The decoded changed elements, in wire order.</summary>
        public List<FastArrayDeltaElement> Elements { get; } = new();

        /// <summary>Bit offset of the run header (the ArrayElementCount u32) within the bunch content this was located in. -1 when not located.</summary>
        public int RegionStartBit { get; set; } = -1;

        /// <summary>Total bits of the encoded region (header + run). 0 when not located.</summary>
        public int BitsConsumed { get; set; }
    }

    /// <summary>
    /// Reader for the FastArray delta run layout.
    ///
    /// Ground truth (2026-09-27, IDA sessions fa_leaf_1..5 + the carved-corpus decode):
    /// the client's live decode path = the walker sub_44E6570 behind the prelude sub_44E4A40;
    /// the changelist reader sub_44E55B0 is the +240-bit0-flag alternate (cold in the capture).
    /// The element run layout below is verified against 106 of 136 ground-truth-keyed
    /// StatInt32InstRep fixtures (Debugging output fa_key_locator.py + the bit-granularity scan):
    ///
    ///   [u32 ArrayElementCount][u64 zero][u32 NumChanged][ N x 128-bit element ]
    ///   element = [u32 RepKey][u64 ObjectId][u32 ValueRaw]
    ///
    /// all fields u32/u64 LE, the run bit-aligned (any bit offset within the bunch content),
    /// N = NumChanged, keys in wire order = the client log's new_element element_id sequence.
    /// </summary>
    public static class FastArrayDeltaReader
    {
        /// <summary>Bits per encoded element (u32 + u64 + u32).</summary>
        public const int ElementBits = 128;

        /// <summary>Bits of the run header ([u32 cnt][u64 zero][u32 nc]).</summary>
        public const int HeaderBits = 128;

        /// <summary>
        /// Locate and decode a delta run inside bunch content using the expected element-key
        /// sequence (from the client log) as the anchor. Scans every bit offset for a
        /// contiguous run of expectedKeys.Count elements whose RepKeys match in order, then
        /// reads the 128-bit header in front of the run and validates the counts.
        /// </summary>
        /// <param name="content">The bunch content bits (the fixture bytes).</param>
        /// <param name="expectedKeys">The expected RepKeys in wire order (the client log's new_element ids).</param>
        /// <param name="expectedNumChanged">Expected NumChanged (the client log's num_changed), or null to skip that check.</param>
        /// <param name="expectedElementCount">Expected ArrayElementCount (the client log's received count), or null to skip that check.</param>
        /// <returns>The decoded model, or null when no offset matches.</returns>
        public static FastArrayDelta? LocateAndDecode(
            ReadOnlySpan<byte> content,
            IReadOnlyList<uint> expectedKeys,
            uint? expectedNumChanged = null,
            uint? expectedElementCount = null)
        {
            if (expectedKeys.Count == 0)
                return null;

            var data = content.ToArray();
            int nbits = data.Length * 8;
            int runBits = HeaderBits + expectedKeys.Count * ElementBits;
            if (nbits < runBits)
                return null;

            for (int start = 0; start <= nbits - runBits; start++)
            {
                bool match = true;
                for (int i = 0; i < expectedKeys.Count; i++)
                {
                    int pos = start + HeaderBits + i * ElementBits;
                    if (ReadUInt32(data, pos) != expectedKeys[i])
                    {
                        match = false;
                        break;
                    }
                }

                if (!match)
                    continue;

                var delta = new FastArrayDelta
                {
                    RegionStartBit = start,
                };

                // Header: [u32 cnt][u64 zero][u32 nc] — read LSB-first from the run start.
                delta.ArrayElementCount = ReadUInt32(data, start);
                ulong zero = ReadUInt64(data, start + 32);
                delta.NumChanged = ReadUInt32(data, start + 96);

                if (expectedNumChanged.HasValue && delta.NumChanged != expectedNumChanged.Value)
                    continue;
                if (expectedElementCount.HasValue && delta.ArrayElementCount != expectedElementCount.Value)
                    continue;

                // The header's middle u64 is zero in every located fixture so far; keep it
                // decoded (not hardcoded) so the writer reproduces whatever was read.
                delta.ZeroField = zero;

                for (int i = 0; i < expectedKeys.Count; i++)
                {
                    int pos = start + HeaderBits + i * ElementBits;
                    delta.Elements.Add(new FastArrayDeltaElement
                    {
                        RepKey = ReadUInt32(data, pos),
                        ObjectId = ReadUInt64(data, pos + 32),
                        ValueRaw = ReadUInt32(data, pos + 96),
                    });
                }

                delta.BitsConsumed = runBits;
                return delta;
            }

            return null;
        }

        /// <summary>Decode a run at a known bit offset (the production path once the property stream pins the region).</summary>
        public static FastArrayDelta? DecodeAt(ReadOnlySpan<byte> content, int startBit, uint numChanged)
        {
            var data = content.ToArray();
            int nbits = data.Length * 8;
            if (startBit < 0 || startBit + HeaderBits + numChanged * ElementBits > nbits)
                return null;

            var delta = new FastArrayDelta
            {
                RegionStartBit = startBit,
                NumChanged = numChanged,
            };

            delta.ArrayElementCount = ReadUInt32(data, startBit);
            delta.ZeroField = ReadUInt64(data, startBit + 32);
            // NumChanged at +96 must equal numChanged; the caller's value wins on mismatch.
            for (int i = 0; i < numChanged; i++)
            {
                int pos = startBit + HeaderBits + i * ElementBits;
                delta.Elements.Add(new FastArrayDeltaElement
                {
                    RepKey = ReadUInt32(data, pos),
                    ObjectId = ReadUInt64(data, pos + 32),
                    ValueRaw = ReadUInt32(data, pos + 96),
                });
            }

            delta.BitsConsumed = HeaderBits + (int)numChanged * ElementBits;
            return delta;
        }

        private static uint ReadUInt32(byte[] data, int bitPos)
        {
            uint v = 0;
            for (int i = 0; i < 32; i++)
            {
                int bit = (data[(bitPos + i) >> 3] >> ((bitPos + i) & 7)) & 1;
                v |= (uint)bit << i;
            }

            return v;
        }

        private static ulong ReadUInt64(byte[] data, int bitPos)
        {
            ulong v = 0;
            for (int i = 0; i < 64; i++)
            {
                int bit = (data[(bitPos + i) >> 3] >> ((bitPos + i) & 7)) & 1;
                v |= (ulong)bit << i;
            }

            return v;
        }
    }
}
