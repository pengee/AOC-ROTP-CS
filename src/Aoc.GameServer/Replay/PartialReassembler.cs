namespace Aoc.GameServer.Replay;

/// <summary>
/// One logical content region after partial-bunch reassembly: the merged BunchDataBits of
/// a bunch chain (or a single non-partial bunch), with its content copied into a contiguous
/// buffer so the region can be walked with ContentBlockReader regardless of which packets
/// the chunks arrived in. <see cref="RegionIndex"/> is the monotonic, stream-order region
/// number — the client parses regions in the same order, so the diff aligns per index.
/// </summary>
public readonly record struct CompletedRegion(
    byte[] Content,
    int ContentBits,
    int Channel,
    int ChSeq,       // the opening chunk's ChSequence (informational; 0 when unknown)
    int RegionIndex);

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

    // Per-channel pending partial chain: ordered (content bytes, bit count) pieces.
    private readonly Dictionary<int, List<(byte[] Bytes, int Bits)>> _partials = new();
    private readonly Dictionary<int, int> _openSeq = new();

    /// <summary>Number of completed regions emitted so far.</summary>
    public int CompletedCount { get; private set; }

    /// <summary>Number of half-open partial chains abandoned (dropped).</summary>
    public int DropCount { get; private set; }

    /// <summary>Monotonic region counter assigned on completion (stream order).</summary>
    public int RegionIndexCounter { get; private set; }

    public PartialReassembler(Action<CompletedRegion> onRegion) => _onRegion = onRegion;

    /// <summary>Feed one framed bunch chunk (in stream order) from <paramref name="raw"/>.</summary>
    public void Feed(BunchChunk chunk, byte[] raw)
    {
        byte[] content = new byte[(chunk.ContentBitCount + 7) / 8];
        CopyBitRange(raw, chunk.ContentStartBit, chunk.ContentBitCount, content, 0);

        if (!chunk.IsPartial)
        {
            // A whole bunch is its own region. A half-open chain on this channel is a
            // protocol violation at this point — drop it rather than merge wrongly.
            if (_partials.Remove(chunk.Channel)) DropCount++;
            _openSeq.Remove(chunk.Channel);
            Emit(content, chunk.ContentBitCount, chunk.Channel, chunk.ChSeq);
            return;
        }

        if (chunk.PartialInitial || !_partials.TryGetValue(chunk.Channel, out var acc))
        {
            // Start (or restart) a chain for this channel.
            _partials[chunk.Channel] = new List<(byte[], int)> { (content, chunk.ContentBitCount) };
            _openSeq[chunk.Channel] = chunk.ChSeq;
        }
        else
        {
            acc.Add((content, chunk.ContentBitCount));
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
            return;
        }

        byte[] merged = new byte[(totalBits + 7) / 8];
        int bitOffset = 0;
        foreach (var (piece, bits) in collected)
        {
            CopyBitRange(piece, 0, bits, merged, bitOffset);
            bitOffset += bits;
        }
        Emit(merged, totalBits, chunk.Channel, hadOpen ? openSeq : chunk.ChSeq);
    }

    /// <summary>Drop every half-open chain (called when the replay stream ends).</summary>
    public void AbandonAll()
    {
        if (_partials.Count == 0) return;
        DropCount += _partials.Count;
        _partials.Clear();
        _openSeq.Clear();
    }

    private void Emit(byte[] content, int contentBits, int channel, int chSeq)
    {
        _onRegion(new CompletedRegion(content, contentBits, channel, chSeq, RegionIndexCounter++));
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
}