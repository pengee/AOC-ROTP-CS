using Aoc.Protocol.Wire;

namespace Aoc.Protocol.Replication
{
    /// <summary>
    /// Writer for the FastArray delta run layout — the exact inverse of
    /// <see cref="FastArrayDeltaReader"/>. Every byte is derived from the
    /// <see cref="FastArrayDelta"/> model (the Option-2 rule: never baked from capture bytes).
    ///
    /// Region layout (IDA-verified against the carved corpus, 2026-09-27):
    ///   [u32 ArrayElementCount][u64 ZeroField][u32 NumChanged][ N x element ]
    ///   element = [u32 RepKey][u64 ObjectId][u32 ValueRaw]
    ///
    /// All fields LSB-first u32/u64 LE; the run is bit-aligned. The oracle for the
    /// M5 item-5 gate = a bit-exact re-encode of the located corpus regions
    /// (FastArrayDeltaWriterTests).
    /// </summary>
    public static class FastArrayDeltaWriter
    {
        /// <summary>
        /// Encode the delta region ([u32 cnt][u64 zero][u32 nc][ N x element ]) from the model.
        /// </summary>
        public static byte[] Write(FastArrayDelta delta)
        {
            int bits = FastArrayDeltaReader.HeaderBits + delta.Elements.Count * FastArrayDeltaReader.ElementBits;
            var w = new Ue5BitWriter((bits + 7) / 8 + 8);
            WriteInto(w, delta);
            return w.ToArray();
        }

        /// <summary>
        /// Encode the delta region into an existing writer at its current bit position
        /// (for composing into a larger bunch payload later).
        /// </summary>
        public static void WriteInto(Ue5BitWriter w, FastArrayDelta delta)
        {
            w.WriteUInt32(delta.ArrayElementCount);
            w.WriteUInt64(delta.ZeroField);
            w.WriteUInt32(delta.NumChanged);
            foreach (var e in delta.Elements)
            {
                w.WriteUInt32(e.RepKey);
                w.WriteUInt64(e.ObjectId);
                w.WriteUInt32(e.ValueRaw);
            }
        }
    }
}
