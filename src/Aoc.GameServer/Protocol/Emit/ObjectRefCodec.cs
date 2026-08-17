using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit
{
    /// <summary>
    /// Encoder for compressed package-map object references in the post-V3 property stream.
    ///
    /// A UObject* replicated property (e.g. Pawn.Owner / Instigator / PlayerState / Controller) is
    /// NOT carried as a 128-bit FIntrepidNetworkGUID (the SNA / InternalLoadObject form, see
    /// <see cref="IntrepidNetGuid"/>). Instead the property's SerializeItem writes a compressed
    /// NetGUID through sub_3F2DC60's ReadPropertyChangeHeader path:
    ///
    ///   NEW (un-mapped) ref = 72 bits = ObjectId(64, LSB-first) + flag byte 0x01(8)
    ///   KNOWN (already in the package map) ref = a smaller NetGUID form (BitDiff-gated; see below)
    ///
    /// The 72-bit form is VERIFIED byte-exact against the captured ch=78 PlayerState reference
    /// (Debugging/output/pawn_objref_raw.txt):
    ///   rawLE = 0xFD 0x38 0x4F 0xA1 0x02 0x88 0x96 0x26 0x01
    ///   -> ObjectId = 0x2696_8802_A14F_38FD (low 64 bits, LSB-first)
    ///   -> flag    = 0x01            (high 8 bits)
    /// WriteNew writes WriteBits(objectId, 64) then WriteBits(0x01, 8), which reproduces the
    /// 9 raw bytes exactly, confirming the bit layout (not the reverse — this is ground truth).
    ///
    /// The KNOWN-ref encoding (a smaller NetGUID than the full 72-bit NEW form) is NOT yet pinned:
    /// the live client only ever emits NEW refs for spawn-time actor links, so there is no captured
    /// sample to reverse. It is left as a documented extension point; emitters MUST use NEW refs for
    /// spawn-time links (the referenced actors are introduced by the same spawn, so they are always
    /// un-mapped from the client's perspective) — which is exactly what the captured stream does.
    /// </summary>
    public static class ObjectRefCodec
    {
        /// <summary>The wire width in bits of a NEW (un-mapped) object reference.</summary>
        public const int NewRefBits = 72;

        /// <summary>The flag byte emitted after the ObjectId for a NEW ref.</summary>
        public const byte NewRefFlag = 0x01;

        /// <summary>
        /// Write a NEW (un-mapped) object reference: 72 bits = ObjectId(64, LSB-first) + flag 0x01(8).
        /// Returns the number of bits written (always <see cref="NewRefBits"/>).
        /// </summary>
        /// <param name="writer">The bit writer to write to.</param>
        /// <param name="objectId">The 64-bit object identifier of the referenced actor.</param>
        public static int WriteNew(Ue5BitWriter writer, ulong objectId)
        {
            writer.WriteBits(objectId, 64);
            writer.WriteBits(NewRefFlag, 8);
            return NewRefBits;
        }

        // KNOWN-ref writer: BitDiff-gated. A KNOWN ref uses a smaller NetGUID form once the actor
        // is already present in the client's package map. Not exercised by spawn-time links, so it
        // is intentionally unimplemented until a captured KNOWN-ref sample exists to reverse.
    }
}