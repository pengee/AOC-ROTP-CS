using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Replay;

/// <summary>
/// One FInBunch parsed from an S→C packet's bunch stream. Mirrors the writer grammar in
/// <c>ActorBuilder.WriteBunchHeader</c> (ActorBuilder.cs:308) so the parse round-trips the
/// same bytes the emulator emits / the captured replay carries.
/// </summary>
public readonly record struct BunchChunk(
    int Channel,
    int ChSeq,
    int Index,
    bool IsReliable,
    bool IsPartial,
    bool PartialInitial,
    bool PartialFinal,
    bool HasExports,
    bool HasMustMap,
    int ContentStartBit,   // absolute bit offset within pkt.Raw where the bunch content begins
    int ContentBitCount);  // BunchDataBits — number of content bits in this bunch

/// <summary>
/// S→C bunch framing walker. Positions a <see cref="Ue5BitReader"/> at the start of the
/// per-channel bunch stream (<c>BunchStartBit</c>, whose prefix offset is proven by
/// <c>ReplayDataTests.PrefixBitCountEqualsCapturedBunchStartBit</c>) and iterates one
/// FInBunch header after another across the packet's captured window
/// (<c>[BunchStartBit, BunchStartBit+BunchBits)</c>).
///
/// This is the missing phase-2 layer: the previous dump treated the whole window as a
/// single content region, but the client's <c>UActorChannel::ProcessBunch</c> walks each
/// <em>per-channel bunch content</em> (BunchDataBits) separately — and partial bunches are
/// reassembled across packets. Framing produces the individual bunch contents that
/// <see cref="PartialReassembler"/> then merges into the logical content regions.
/// </summary>
public static class BunchFramingWalker
{
    // SerializeInt maxes that mirror the writer exactly (ActorBuilder.WriteBunchHeader).
    private const uint ChSeqMax = 1024;      // WriteSerializeInt(ChSequence, 1024)
    private const uint BunchDataBitsMax = 1024u * 8u; // WriteSerializeInt(bunchDataBits, 1024*8)
    // CloseReason: the live server uses serialize_int(MAX=15) per the C++ reference
    // (game_server.h:3881 read_serialize_int(data, data_len, b, 15)). The emulator's
    // own writer (ActorBuilder.cs:317) uses max=7, but the replay was captured from the
    // live server so the framing walker must match the live-server max. EChannelCloseReason::MAX = 15.
    private const uint CloseReasonMax = 15;

    /// <summary>
    /// Parse all bunch headers in one packet's captured window. Stops cleanly (rather than
    /// faulting) when the window ends or a header no longer fits, mirroring the client which
    /// also stops at the stream terminator. Returns the parsed chunks in stream order.
    /// </summary>
    public static List<BunchChunk> FramePacket(ReplayPacket pkt)
    {
        var result = new List<BunchChunk>();
        if (pkt.BunchBits == 0) return result;

        int windowEnd = pkt.BunchStartBit + pkt.BunchBits;
        var r = new Ue5BitReader(pkt.Raw, Math.Min(windowEnd, pkt.Raw.Length * 8));
        r.Position = pkt.BunchStartBit;

        int index = 0;
        while (r.Position + 8 <= windowEnd)
        {
            int start = r.Position;
            BunchChunk? chunk = TryParseOneBunch(ref r, pkt.Raw, windowEnd);
            if (chunk is null) break;
            result.Add(chunk.Value with { Index = index });
            index++;
            if (r.Position <= start) break; // no progress guard — avoid a spin on garbage
        }
        return result;
    }

    /// <summary>Parse a single FInBunch header at the reader's position. Rolls back on failure.</summary>
    private static BunchChunk? TryParseOneBunch(ref Ue5BitReader r, byte[] raw, int windowEnd)
    {
        var snap = r.Save();
        int start = r.Position;
        if (start + 20 > windowEnd) return null; // too few bits for even a minimal header

        // Mirrors the captured S→C bunch grammar. The frame layout follows the Bunch Header
        // Grammar doc (Game_Packet_Wire_Format.md §5): ChIndex is present only when the bunch
        // is reliable or opens a channel. The C# builder (ActorBuilder.WriteBunchHeader) writes
        // it unconditionally, but the captured replay_features came from the live server which
        // follows §5 — reading it unconditionally desyncs every unreliable bunch (which is how
        // the first run produced garbage channel IDs and 5× the client's region count).
        int bControl = r.ReadBit();
        bool bOpen = false;
        if (bControl != 0)
        {
            bOpen = r.ReadBit() != 0;   // bOpen
            if (r.ReadBit() != 0)       // bClose
            {
                r.ReadSerializeInt(CloseReasonMax); // CloseReason (always 0)
            }
        }

        r.ReadBit();                 // bIsReplicationPaused (always 0)
        int bReliable = r.ReadBit(); // bReliable

        int channel = 0;
        if (bReliable != 0 || bOpen)
        {
            ulong? chIdx = r.ReadSip(); // ChIndex
            if (chIdx is null || chIdx.Value > 0xFFFF) { r.Restore(snap); return null; }
            channel = (int)chIdx.Value;
        }

        int hasExports = r.ReadBit(); // bHasPackageMapExports
        int hasMustMap = r.ReadBit(); // bHasMustBeMappedGUIDs
        int bPartial = r.ReadBit();   // bPartial

        int chSeq = 0;
        if (bReliable != 0)
        {
            chSeq = (int)r.ReadSerializeInt(ChSeqMax);
        }

        bool partialInitial = false, partialFinal = false;
        if (bPartial != 0)
        {
            partialInitial = r.ReadBit() != 0;
            r.ReadBit(); // bPartialCustomExportsFinal
            partialFinal = r.ReadBit() != 0;
        }

        // ChName — written when (reliable && (!partial || partialInitial)).
        if (bReliable != 0 && (bPartial == 0 || partialInitial))
        {
            if (r.ReadBit() != 0) // bHardcoded → packed EName index
            {
                if (r.ReadSip() is null) { r.Restore(snap); return null; }
            }
            else
            {
                // ANSI FString (int32 len incl. NUL + len bytes) then a uint32 ChNameNumber.
                uint len = r.ReadUInt32();
                if (len > 0 && len < 0x1000)
                {
                    for (uint i = 0; i < len; i++) r.ReadUInt8();
                }
                r.ReadUInt32(); // ChNameNumber
            }
        }

        uint bunchDataBits = r.ReadSerializeInt(BunchDataBitsMax);
        if (r.Overflowed) { r.Restore(snap); return null; }

        int contentStart = r.Position;
        int contentBits = (int)bunchDataBits;
        if (contentStart + contentBits > windowEnd)
        {
            r.Restore(snap);
            return null;
        }
        r.Position = contentStart + contentBits; // skip the content bits to the next bunch

        return new BunchChunk(
            channel, chSeq, 0, bReliable != 0, bPartial != 0,
            partialInitial, partialFinal, hasExports != 0, hasMustMap != 0,
            contentStart, contentBits);
    }
}