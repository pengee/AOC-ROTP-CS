// G5 (2026-11-21): the morph-block region surgery, ported verbatim from the production
// MorphBlockSynthesizer when the rung-2 model retired (PLAN G5). TEST-ONLY: these helpers read
// the CAPTURE ORACLE (AppearanceChainRegionProbe) and do bit-level fixture surgery for the
// decode/walk tests. Production never carries capture bytes (CaptureCertificationTests pins it).
using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Protocol.Emit;

internal static class OracleMorph
{
    /// <summary>The genuine fixture's ord-7 struct window [81..26942) of the 26,950-bit morph
    /// payload inside the captured region-955 content (the r104 M1-law oracle input).</summary>
    public static byte[] ExtractGenuineStructBits(out int len)
        => StructWindowOfRegion(AppearanceChainRegionProbe.Content, AppearanceChainRegionProbe.ContentBits, out len);

    public static byte[] StructWindowOfRegion(byte[] region, int regionBits, out int len)
    {
        Ue5BitReader r = new(region, regionBits);
        r.SetBunchEnd(regionBits);
        r.Position = 487;
        while (r.Position < regionBits)
        {
            ContentBlockReader.ContentBlock? nb;
            try { nb = ContentBlockReader.ReadBlock(ref r, capturePayload: true, forceUnconditionalGuid: true); }
            catch { break; }
            if (nb is null || nb.Value.HardOverflow) break;
            if (nb.Value.SubGuid.ObjectId == MorphBlockSynthesizer.MorphBlockSubObj)
            {
                int payloadBits = nb.Value.PayloadBits;
                if (nb.Value.PayloadBytes is not { } payload) break;
                int BitAt(int p) => (payload[p >> 3] >> (p & 7)) & 1;
                int SipLen(int p)
                {
                    int n = 0;
                    while (n < 64 && p + n + 8 <= payloadBits)
                    {
                        if ((BitAt(p + n) & 1) == 0) return n + 8;
                        n += 8;
                    }
                    return 8;
                }
                // [flag 1][SIP ord4][guid 64][SIP ord7] - then the struct value.
                int structStart = 1 + SipLen(1) + 64 + SipLen(1 + SipLen(1) + 64);
                int structEnd = payloadBits - 8;      // the trailing ord-0 chunk
                len = structEnd - structStart;
                byte[] window = new byte[(len + 7) / 8];
                for (int i = 0; i < len; i++)
                {
                    if (BitAt(structStart + i) != 0) window[i >> 3] |= (byte)(1 << (i & 7));
                }
                return window;
            }
        }
        throw new InvalidOperationException("the morph block was not found in the region content");
    }

    /// <summary>The ord-7 struct window of a BUILT CHAIN (not a region): the chain shape
    /// [flag 0][SIP ord4][guid 64][SIP ord7][window][SIP 0] (the only form Build emits).</summary>
    public static (byte[] Window, int Bits) StructWindowOfChain(byte[] chain, int bits)
    {
        int BitAt(int p) => (chain[p >> 3] >> (p & 7)) & 1;
        int SipLen(int p)
        {
            int n = 0;
            while (n < 64 && p + n + 8 <= bits)
            {
                if ((BitAt(p + n) & 1) == 0) return n + 8;
                n += 8;
            }
            return 8;
        }
        int structStart = 1 + SipLen(1) + 64 + SipLen(1 + SipLen(1) + 64);
        int len = bits - 8 - structStart;
        if (len < 0) throw new InvalidOperationException("chain carries no ord-7 struct window");
        byte[] window = new byte[(len + 7) / 8];
        for (int i = 0; i < len; i++)
        {
            if (BitAt(structStart + i) != 0) window[i >> 3] |= (byte)(1 << (i & 7));
        }
        return (window, len);
    }

    /// <summary>Replace the morph block's payload inside a captured region-955 content stream
    /// (test fixture surgery; the production splice was deleted at G5). The block stream starts
    /// after the 487-bit SNA; the header's NumPayloadBits SIP is located by decode-back.</summary>
    public static byte[] ReplaceMorphBlockPayload(byte[] content, int contentBits,
        byte[] newPayload, int newBits, out int newContentBits)
    {
        Ue5BitReader r = new(content, contentBits);
        r.SetBunchEnd(contentBits);
        r.Position = 487;                       // the SNA precedes the block stream
        int start = -1, consumed = 0, payloadBits = 0;
        while (r.Position < contentBits)
        {
            int s = r.Position;
            ContentBlockReader.ContentBlock? nb;
            try { nb = ContentBlockReader.ReadBlock(ref r, capturePayload: true, forceUnconditionalGuid: true); }
            catch { break; }
            if (nb is null || nb.Value.HardOverflow) break;
            if (nb.Value.SubGuid.ObjectId == MorphBlockSynthesizer.MorphBlockSubObj)
            {
                start = s;
                consumed = nb.Value.ConsumedBits;
                payloadBits = nb.Value.PayloadBits;
                break;
            }
        }
        if (start < 0) throw new InvalidOperationException("the morph block was not found in the region content");
        int payloadStart = start + consumed - payloadBits;

        int BitAt(byte[] d, int pos) => (d[pos >> 3] >> (pos & 7)) & 1;
        int ByteAt(byte[] d, int pos)
        {
            int v = 0;
            for (int i = 0; i < 8; i++) v |= BitAt(d, pos + i) << i;
            return v;
        }
        int sipLen = 0;
        for (int len = 8; len <= 64; len += 8)
        {
            if (payloadStart - len < start) break;
            ulong v = 0;
            int shift = 0;
            for (int q = 0; q < len / 8; q++)
            {
                v |= (ulong)(ByteAt(content, payloadStart - len + 8 * q) >> 1) << shift;
                shift += 7;
            }
            if (v == (ulong)payloadBits) { sipLen = len; break; }
        }
        if (sipLen == 0) throw new InvalidOperationException("the morph block's NumPayloadBits SIP did not decode");

        Ue5BitWriter w = new(content.Length + 1024);
        for (int i = 0; i < payloadStart - sipLen; i++) w.WriteBit((content[i >> 3] >> (i & 7)) & 1);
        w.WriteSip((ulong)newBits);
        for (int i = 0; i < newBits; i++) w.WriteBit((newPayload[i >> 3] >> (i & 7)) & 1);
        for (int i = start + consumed; i < contentBits; i++) w.WriteBit((content[i >> 3] >> (i & 7)) & 1);
        newContentBits = w.BitPosition;
        return w.ToArray();
    }
}
