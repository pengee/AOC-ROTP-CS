using Aoc.Protocol.Wire;

namespace Aoc.Protocol.Replication
{
    /// <summary>
    /// Reader for the AoC chat-message envelope found on PlayerController
    /// channel-3 bunches (capture fixture: replay_data.bin packets 3649, 4052,
    /// 15298, 17216, 17923, 18361, 18967, 23888, 24399).
    ///
    /// GROUND TRUTH: 9 real chat messages captured from a live session. Every
    /// message decodes at exactly the same bit offsets, so the format is a fixed
    /// envelope, NOT a ReceiveProperties_r actor-root command tree — running
    /// <see cref="ActorRootReader.Decode"/> on the payload produces garbage
    /// (cmd index ~10092, valueBits 777) and overflows, because the leading
    /// SIP fields are not command/value-bits pairs.
    ///
    /// WIRE FORMAT (bit offsets relative to the bunch data start; the dataStart
    /// of every captured chat bunch is byte-aligned at packet bit 208):
    ///
    ///   rel   0    [0] bIsChannelActor = 0
    ///   rel   1    [1] bHasRep         = 1          -> actor-root (no RepLayout)
    ///   rel   2    SIP(size)                      ; == bunchDataBits - 18
    ///   rel  18    SIP(field0)                    ; 2 bytes; low byte ALWAYS 0x6D
    ///                                              ; captured values: 0x076D / 0x176D
    ///                                              ; / 0x276D / 0x376D
    ///   rel  34    SIP(field1)                    ; 2 bytes usually (0x0305..0x0315)
    ///                                              ; or 1 byte (0x09)
    ///   rel   ?    SIP(field2)                    ; 0 (most) or 6
    ///   rel  61    FString(message)               ; FIXED offset in all 9 captures
    ///   rel   ?    FString(sender)                ; immediately after message
    ///   tail      26 bits, constant value 0x32    ; 0b11_0010 LSB-first, identical
    ///                                              ; in all 9 captures
    ///
    /// SEMANTICS: field0/field1/field2 are not yet mapped (only 9 samples exist;
    /// no second capture to correlate against). field0's constant low byte 0x6D
    /// and field1's typical 0x03xx pattern suggest packed type/index fields, but
    /// their meaning is UNKNOWN. Because of that, this reader is a VALIDATOR only:
    /// it certifies the envelope shape and extracts the chat text. Do NOT emit
    /// chat from this class — generating a message the client will render requires
    /// byte-faithful preservation of field0/field1, which is why emission is
    /// deferred until the fields are mapped (byte-faithful reskin or a second
    /// capture).
    ///
    /// The FString at rel 61 uses the standard UE5 encoding: int32 length
    /// INCLUDING the trailing NUL (positive = ASCII), then characters.
    /// </summary>
    public static class ChatWireFormatReader
    {
        /// <summary>Bunch-relative bit offset where the message FString starts. Fixed in all captures.</summary>
        public const int MessageBitOffset = 61;

        /// <summary>Bunch-relative bit offset where the SIP(field0) starts.</summary>
        public const int Field0BitOffset = 18;

        /// <summary>Number of trailing bits after the sender FString (constant 0x32 in all 9 captures).</summary>
        public const int TailBitLength = 26;

        /// <summary>Constant trailing bits: value 0x32 over 26 bits (LSB-first), zero-padded to a byte.</summary>
        public static readonly byte[] ConstantTail = { 0x32, 0x00, 0x00, 0x00 };

        /// <summary>
        /// Decoded chat envelope. All fields are populated by <see cref="Decode"/>.
        /// </summary>
        /// <param name="BunchDataBits">Total bunch payload length in bits.</param>
        /// <param name="Size">SIP(size) after the [0][1] block header. Expected BunchDataBits - 2.</param>
        /// <param name="Field0">First SIP after the size field (rel 18). Low byte 0x6D in all captures.</param>
        /// <param name="Field1">Second SIP (rel 34 in 2-byte captures).</param>
        /// <param name="Field2">Third SIP; 0 in most captures, 6 in two.</param>
        /// <param name="Message">Decoded chat text.</param>
        /// <param name="Sender">Decoded sender display name.</param>
        /// <param name="MessageBitPos">Bit offset where the message FString was found (validated == MessageBitOffset).</param>
        /// <param name="TailBits">Bits after the sender FString (length == TailBitLength when valid).</param>
        /// <param name="GapBits">Raw bits between the end of <see cref="Field2"/> (a SIP) and the fixed
        ///   message start at <see cref="MessageBitOffset"/>. Width is <see cref="GapBitLength"/> (3 bits
        ///   when field1 is a 2-byte SIP, 11 bits when field1 is the 1-byte form 0x09). These bits are NOT
        ///   modeled as a field in the reader (semantics unmapped) — the writer reproduces them verbatim
        ///   so the emitted envelope is byte-faithful.</param>
        /// <param name="GapBitLength">Number of valid bits in <see cref="GapBits"/>.</param>
        public readonly record struct ChatEnvelope(
            int BunchDataBits,
            ulong Size,
            ulong Field0,
            ulong Field1,
            ulong Field2,
            string Message,
            string Sender,
            int MessageBitPos,
            byte[] TailBits,
            ushort GapBits,
            int GapBitLength);

        /// <summary>
        /// Decode a chat envelope from a bunch payload buffer whose bit 0 is the
        /// [0][1] block header (i.e. the captured fixture slices, which begin at
        /// the bunch data start).
        /// </summary>
        /// <param name="payload">Bunch payload bytes (LSB-first bit-packed).</param>
        /// <param name="bunchDataBits">Number of valid payload bits (defaults to payload.Length * 8).</param>
        /// <returns>The decoded envelope, or null if the payload is not a chat envelope.</returns>
        public static ChatEnvelope? Decode(ReadOnlySpan<byte> payload, int bunchDataBits = 0)
        {
            if (bunchDataBits <= 0)
                bunchDataBits = payload.Length * 8;

            Ue5BitReader probe = new(payload, bunchDataBits);

            // rel 0-1: block header must be [0][1]
            int bIsChannelActor = probe.ReadBit();
            int bHasRep = probe.ReadBit();
            if (bIsChannelActor != 0 || bHasRep != 1)
                return null;

            // rel 2: SIP(size) == bits remaining after the 2-bit [0][1] header.
            // The fixture slice may carry up to 7 trailing pad bits (it is extended to
            // a byte boundary), so the REAL envelope domain is 2 + size, not the padded
            // byte length -- we re-bind the reader to that exact domain below.
            ulong? size = probe.ReadSip();
            if (size == null)
                return null;
            int contentEnd = (int)size.Value + 2;
            if (contentEnd < MessageBitOffset || contentEnd > bunchDataBits)
                return null;

            // Re-bind reader so message/tail reads stay inside the true content.
            Ue5BitReader r = new(payload, contentEnd);

            // rel 18+: the three leading SIP fields (best effort; semantics unknown)
            r.Position = Field0BitOffset;
            ulong? field0 = r.ReadSip();
            if (field0 == null)
                return null;
            ulong? field1 = r.ReadSip();
            if (field1 == null)
                return null;
            ulong? field2 = r.ReadSip();
            if (field2 == null)
                return null;

            // Unmodeled gap between the end of field2 (a SIP) and the fixed message start at
            // MessageBitOffset (61). Its width varies (3 bits for the 2-byte field1 form, 11 bits for
            // the 1-byte 0x09 form). Capture it verbatim so the writer can reproduce the exact bytes.
            int gapStart = r.Position;
            int gapLen = MessageBitOffset - gapStart;
            ushort gapBits = 0;
            for (int i = 0; i < gapLen; i++)
            {
                if (r.ReadBit() != 0)
                    gapBits |= (ushort)(1 << i);
            }

            // Canonical message position
            r.Position = MessageBitOffset;
            string? message = r.ReadFString(1024);
            if (message == null)
                return null;
            string? sender = r.ReadFString(1024);
            if (sender == null)
                return null;

            // Trailing bits
            int remaining = contentEnd - r.Position;
            byte[] tail = new byte[(remaining + 7) / 8];
            for (int i = 0; i < remaining; i++)
            {
                int bit = r.ReadBit();
                if (bit != 0)
                    tail[i >> 3] |= (byte)(1 << (i & 7));
            }

            return new ChatEnvelope(
                contentEnd, size.Value, field0.Value, field1.Value, field2.Value,
                message, sender, MessageBitOffset, tail, gapBits, gapLen);
        }

        /// <summary>
        /// True when the envelope matches every structural invariant of the
        /// 9 captured chat messages: [0][1] block header (implied by Decode),
        /// size == BunchDataBits - 2, message at rel 61, and the 26-bit
        /// constant tail.
        /// </summary>
        public static bool IsValidChatEnvelope(ChatEnvelope e)
        {
            if (e.MessageBitPos != MessageBitOffset)
                return false;
            if (e.Size != (ulong)(e.BunchDataBits - 2))
                return false;
            return TailMatchesConstant(e.TailBits);
        }

        /// <summary>
        /// Compare the trailing bits after the sender FString against the documented
        /// 26-bit constant (value 0x32, LSB-first). Reads exactly
        /// <see cref="TailBitLength"/>=26 bits from the tail buffer.
        /// </summary>
        public static bool TailMatchesConstant(byte[] tail)
        {
            if (tail.Length * 8 < TailBitLength)
                return false;
            ulong v = 0;
            for (int i = 0; i < TailBitLength; i++)
            {
                if (((tail[i >> 3] >> (i & 7)) & 1) != 0)
                    v |= 1UL << i;
            }
            return v == 0x32;
        }
    }
}
