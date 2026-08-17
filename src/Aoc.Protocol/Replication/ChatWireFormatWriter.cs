using Aoc.Protocol.Wire;
using System.Text;

namespace Aoc.Protocol.Replication
{
    /// <summary>
    /// Writer for the AoC chat-message envelope carried on PlayerController (channel-3) bunches.
    /// This is the exact inverse of <see cref="ChatWireFormatReader"/>: given a decoded
    /// <see cref="ChatWireFormatReader.ChatEnvelope"/>, it re-emits the byte-identical bunch
    /// payload. The oracle for milestone M3 is <c>BitDiff.Compare(capture, emit).Passed == true</c>
    /// against the 9 <c>chat_p*.bin</c> fixtures.
    ///
    /// WIRE FORMAT emitted (LSB-first, bit offsets relative to the bunch data start; mirrors the
    /// reader's grammar in <see cref="ChatWireFormatReader"/>):
    ///
    ///   rel   0    [0] bIsChannelActor = 0
    ///   rel   1    [1] bHasRep         = 1          -> actor-root (no RepLayout)
    ///   rel   2    SIP(size)                        ; size == contentBits - 2 (== BunchDataBits - 2)
    ///   rel  18    SIP(field0)                      ; low byte ALWAYS 0x6D
    ///   rel  34    SIP(field1)                      ; 2 bytes usually, 1 byte (0x09) otherwise
    ///   rel   ?    SIP(field2)                      ; 0 (most) or 6
    ///   rel   ?    gap bits                         ; unmapped; 3 bits (2-byte field1) or 11 bits (1-byte field1)
    ///   rel  61    FString(message)                 ; FIXED at rel 61 in all 9 captures
    ///   rel   ?    FString(sender)
    ///   tail      26 bits, constant value 0x32      ; LSB-first, identical in all 9 captures
    ///
    /// The header fields (field0/field1/field2), the gap, and the 26-bit tail are protocol framing
    /// whose semantics are not yet mapped (see <see cref="ChatWireFormatReader"/>). The writer
    /// reproduces them verbatim from the decoded envelope, so it is byte-faithful; emitting a
    /// *novel* chat message (deriving those fields for an arbitrary message) remains future work.
    ///
    /// The emit length is <c>ceil((2 + size) / 8)</c> bytes, zero-padded to the byte boundary —
    /// i.e. the chat envelope region <c>[0, contentEnd)</c>. Bytes beyond <c>contentEnd</c> in the
    /// capture fixtures are packet residue (the next bunch) and are excluded from the M3 oracle.
    /// </summary>
    public static class ChatWireFormatWriter
    {
        /// <summary>
        /// Re-emit a decoded chat envelope as a byte buffer (the bunch payload, starting at the
        /// <c>[0][1]</c> block header). The output is the exact inverse of
        /// <see cref="ChatWireFormatReader.Decode"/>, so <c>decode(encode(env))</c> reproduces the
        /// original capture bits for the envelope region <c>[0, 2 + env.Size)</c>.
        /// </summary>
        /// <param name="env">A decoded envelope (typically obtained via <see cref="ChatWireFormatReader.Decode"/>).</param>
        /// <returns>The emitted bunch payload bytes, zero-padded to a byte boundary.</returns>
        public static byte[] WriteChatEnvelope(ChatWireFormatReader.ChatEnvelope env)
        {
            Ue5BitWriter w = new Ue5BitWriter(256);

            // [0][1] block header — actor-root, no RepLayout.
            w.WriteBit(0); // bIsChannelActor
            w.WriteBit(1); // bHasRep

            // Header SIPs (exact inverse of the reader's ReadSip calls).
            w.WriteSip(env.Size);
            w.WriteSip(env.Field0);
            w.WriteSip(env.Field1);
            w.WriteSip(env.Field2);

            // Unmodeled gap bits between field2 and the fixed message start (3 or 11 bits).
            // Reproduced verbatim — semantics unmapped.
            w.WriteBits(env.GapBits, env.GapBitLength);

            // Message + sender FStrings. NOTE: UE5 FString counts INCLUDE the trailing NUL
            // terminator (the reader's ReadFString reads `count` bytes and stops at NUL). The
            // fixtures store "facts" as length-prefix 6 + "facts\0". Ue5BitWriter.WriteFString
            // omits the NUL (length 5, no terminator), which would not match the capture, so we
            // write the NUL-inclusive form here rather than call the off-limits helper.
            WriteFStringWithNull(w, env.Message);
            WriteFStringWithNull(w, env.Sender);

            // 26-bit constant tail (value 0x32, LSB-first).
            ulong tail = 0;
            int tailBits = Math.Min(ChatWireFormatReader.TailBitLength, env.TailBits.Length * 8);
            for (int i = 0; i < tailBits; i++)
            {
                int byteIdx = i >> 3;
                int bitIdx = i & 7;
                if (byteIdx < env.TailBits.Length && ((env.TailBits[byteIdx] >> bitIdx) & 1) != 0)
                {
                    tail |= 1UL << i;
                }
            }
            w.WriteBits(tail, ChatWireFormatReader.TailBitLength);

            return w.ToArray();
        }

        /// <summary>
        /// Write a UE5 FString with the NUL-inclusive length convention used by the chat fixtures
        /// and <see cref="Ue5BitReader.ReadFString"/>: the int32 length counts the bytes INCLUDING
        /// the trailing NUL, followed by the UTF-8 bytes and a NUL terminator.
        /// </summary>
        private static void WriteFStringWithNull(Ue5BitWriter w, string s)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(s ?? string.Empty);
            w.WriteUInt32((uint)bytes.Length + 1);
            foreach (byte b in bytes)
            {
                w.WriteUInt8(b);
            }
            w.WriteUInt8(0);
        }
    }
}