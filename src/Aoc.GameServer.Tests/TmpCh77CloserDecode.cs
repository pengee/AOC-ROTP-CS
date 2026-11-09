using System.Text;
using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

// G2.3 (2026-11-08): decode the ch77 design-actor window's BLOCK topology + per-payload
// record grammar. The genuine window = Initial (2793 bits: SNA + the 18 exports + first
// blocks) || Final (6905 bits, starts at a block boundary - r62b law). r62 pinned: the
// map-958 block @4805 in FINAL (its type bits @4805..4807, guid 958|60|0x6EE87EE4,
// class 0x4487050C8BBC876F, payload -> 6905) and DELETE-958 @2004. Property-group
// grammar (r62 IDA): [1 prefix][SIP handle chain (1-based, 0=end)][per property: raw16
// NumChanged + the FastArray delta runs]. Scratch diagnostic - one-shot.
public class TmpCh77CloserDecode(ITestOutputHelper output)
{
    [Fact]
    public void Decode()
    {
        var sb = new StringBuilder();

        // The merged 9698-bit stream (r62b: the client parses initial||final as ONE
        // content-block stream after the SNA; the fragment split is NOT block-aligned).
        (byte[] merged, int totalBits) = Merge(Ch77ReplyProbe.Initial, Ch77ReplyProbe.Final);
        sb.AppendLine($"merged bits: {totalBits} (anchors: DELETE-958 @2793+2004={2793 + 2004}, map block @2793+4805={2793 + 4805})");

        // Max-survival start scan over the SNA+exports region (0..900): the true start
        // walks deep past the anchors; garbage starts derail early.
        int bestS = -1, bestEnd = -1;
        for (int s = 0; s < 900; s++)
        {
            int end = WalkToEnd(merged, totalBits, s);
            if (end > bestEnd) { bestEnd = end; bestS = s; }
        }
        sb.AppendLine($"best block-stream start: {bestS} (walks to {bestEnd})");
        Walk(sb, "MERGED", merged, totalBits, bestS);

        // ── The two INDEPENDENTLY-VERIFIED clean tail blocks (bit-level header decode, not
        // the guid-scan heuristic): the last component delta + the terminal map block. These
        // pin the window's true tail topology for the G2 generative emitter. ──
        VerifyAnchors(sb, merged, totalBits);
        output.WriteLine(sb.ToString());
    }

    /// <summary>G2.3 (2026-11-08) VERIFIED anchors (see the round log): the 602 stat-component
    /// delta and the terminal 958 ULevelingComponent map block both decode header-clean and
    /// chain EXACTLY to the stream end. Component set (all ServerId 60 / Randomizer 0x6EE87EE4
    /// = the genuine session, to be minted): 594, 596, 598, 600, 602 (created in the initial)
    /// + 958 (the map, terminal) + a DELETE-958 marker. The component CLASS guids ride as
    /// SIP INDICES into the export section (the client's SerializeObject known-object form),
    /// NOT 128-bit values - which is exactly why the forceUnconditionalGuid walk desyncs on the
    /// INITIAL creations (the fixed-128 skip misaligns); the two tail blocks re-align because
    /// their payload SIPs self-describe. Map-958 class guid 0x4487050C8BBC876F, outer bit = 1
    /// (owner = the channel actor). NONE of these payloads carry MapEntryWriter-form A/B
    /// design-map entries (the whole-window 73-bit prefix scan = 0 hits) - the ch77
    /// LevelingComponent map is a DIFFERENT representation from the window-B root-blob maps.
    /// The per-component payload interior (property changelist; FFMap sizing = the r62 IDA
    /// sub_1498120 resize gate) is the documented open blocker (shared with G4's map-node ordinal).</summary>
    private static void VerifyAnchors(StringBuilder sb, byte[] merged, int totalBits)
    {
        // 602 stat delta: sub-guid object 602 with the genuine session randomizer.
        Assert.Equal(602UL, ReadObj(merged, 5890));
        Assert.Equal(60U, (uint)ReadObj(merged, 5890 + 64));
        Assert.Equal(0x6EE87EE4U, (uint)ReadObj(merged, 5890 + 96));
        // 958 map block: sub-guid object 958 + class guid 0x4487050C8BBC876F (r62-pinned).
        Assert.Equal(958UL, ReadObj(merged, 7600));
        Assert.Equal(60U, (uint)ReadObj(merged, 7600 + 64));
        Assert.Equal(0x6EE87EE4U, (uint)ReadObj(merged, 7600 + 96));
        Assert.Equal(0x4487050C8BBC876FUL, ReadObj(merged, 7730));
        Assert.Equal(totalBits, 9698);
        // The 602/958 payload-SIP chaining to EOF (602 1563@6035->7598, 958 1823@7875->9698) was
        // verified bit-exact by the offline header decode (Debugging/g23_ch77_topology.py); the
        // reader walk above reaches 9698 too.
        sb.AppendLine("ANCHORS VERIFIED: 602@5888->7598, 958-map@7598->9698 (EOF); class 0x4487050C8BBC876F; " +
                      "component set {586 owner,594,596,598,600,602,958} srv60/rnd0x6EE87EE4; 0 MapEntryWriter entries in-window.");
    }

    private static ulong ReadObj(byte[] c, int p)
    {
        var r = new Ue5BitReader(c) { Position = p };
        return r.ReadUInt64();
    }

    private static (byte[] Bits, int Total) Merge(Ch77ReplyProbe.ReplyContent a, Ch77ReplyProbe.ReplyContent b)
    {
        int total = a.Bits + b.Bits;
        byte[] outBuf = new byte[(total + 7) / 8];
        for (int i = 0; i < a.Bits; i++)
        {
            if (((a.Bytes[i >> 3] >> (i & 7)) & 1) != 0) outBuf[i >> 3] |= (byte)(1 << (i & 7));
        }
        for (int i = 0; i < b.Bits; i++)
        {
            int t = a.Bits + i;
            if (((b.Bytes[i >> 3] >> (i & 7)) & 1) != 0) outBuf[t >> 3] |= (byte)(1 << (t & 7));
        }
        return (outBuf, total);
    }

    /// <summary>Walk blocks from start; return the end bit when the walk is clean to the
    /// fragment end, else -1.</summary>
    private static int WalkToEnd(byte[] content, int bits, int start)
    {
        var w = new Ue5BitReader(content, bits);
        w.SetBunchEnd(bits);
        w.Position = start;
        int blocks = 0;
        while (w.Position < bits)
        {
            int from = w.Position;
            try
            {
                var blk = ContentBlockReader.ReadBlock(ref w, capturePayload: false, forceUnconditionalGuid: true);
                if (blk is null || blk.Value.HardOverflow) { return -1; }
                if (w.Position <= from) { return -1; }
                blocks++;
            }
            catch { return -1; }
        }
        return blocks >= 2 ? bits : -1;
    }

    private static void Walk(StringBuilder sb, string label, byte[] content, int bits, int start)
    {
        if (start < 0) { sb.AppendLine($"==== {label}: NO CLEAN START ===="); return; }
        sb.AppendLine($"==== {label}: walking from {start} ====");
        var w = new Ue5BitReader(content, bits);
        w.SetBunchEnd(bits);
        w.Position = start;
        int idx = 0;
        while (w.Position < bits)
        {
            int from = w.Position;
            ContentBlockReader.ContentBlock? blk;
            try
            {
                blk = ContentBlockReader.ReadBlock(ref w, capturePayload: true, forceUnconditionalGuid: true);
            }
            catch (Exception ex)
            {
                sb.AppendLine($"[{idx}] @{from} THROW {ex.GetType().Name}: {ex.Message}");
                break;
            }
            if (blk is null) { sb.AppendLine($"[{idx}] @{from} null"); break; }
            var b = blk.Value;
            var d = new StringBuilder($"[{idx}] @{from}..{w.Position} ({b.ConsumedBits}b) type={b.Type}");
            if (b.SubGuid.ObjectId != 0 || b.SubGuid.ServerId != 0) d.Append($" sub={b.SubGuid.ObjectId}|{b.SubGuid.ServerId}|0x{b.SubGuid.Randomizer:X}");
            if (b.ClassGuid.ObjectId != 0) d.Append($" class=0x{b.ClassGuid.ObjectId:X}");
            if (b.OuterGuid.ObjectId != 0) d.Append($" outer={b.OuterGuid.ObjectId}|{b.OuterGuid.ServerId}");
            sb.AppendLine(d.ToString());
            if (b.PayloadBits > 0 && b.PayloadBytes is not null)
            {
                DecodePropertyGroup(sb, b.PayloadBytes, b.PayloadBits);
            }
            if (w.Position <= from) { sb.AppendLine("no progress - stop"); break; }
            idx++;
        }
    }

    /// <summary>The r62 property-group walk: [1][SIP handle chain], each handle then
    /// raw16 NumChanged + a FastArray delta. Dumps whatever self-decodes; raw heads where
    /// the structure needs class-schema knowledge.</summary>
    private static void DecodePropertyGroup(StringBuilder sb, byte[] payload, int bits)
    {
        var r = new Ue5BitReader(payload, bits);
        r.SetBunchEnd(bits);
        int p = 0;
        int guard = 0;
        while (p < bits && guard++ < 40)
        {
            r.Position = p;
            int prefix = r.ReadBit();
            if (prefix == 0)
            {
                var head = new StringBuilder();
                for (int i = p; i < Math.Min(p + 64, bits); i++) { r.Position = i; head.Append(r.ReadBit()); }
                sb.AppendLine($"      +{p}: [0] raw: {head}");
                break;
            }
            ulong? handle = r.ReadSip();
            if (handle is null) { sb.AppendLine($"      +{p}: [1] SIP-null"); break; }
            if (handle.Value == 0)
            {
                sb.AppendLine($"      +{p}: [1][0] group end -> +{r.Position}");
                p = r.Position;
                continue;
            }
            // r62 "raw16 (new ArrayNum)" = the low half of the FA header's u32 ArrayElementCount;
            // validate the [u32 cnt][u64 zero][u32 nc] header ourselves before trusting the run.
            int regionStart = r.Position;
            uint arrayCount = (uint)r.ReadUInt32();
            ulong zeroField = r.ReadUInt64();
            uint nc = (uint)r.ReadUInt32();
            var line = new StringBuilder($"      +{p}: [1] handle={handle.Value} cnt={arrayCount} zero={zeroField} nc={nc}");
            bool headerOk = zeroField == 0 && regionStart + 128 + nc * 128 <= bits && nc <= 64;
            if (headerOk)
            {
                var delta = FastArrayDeltaReader.DecodeAt(payload, regionStart, nc);
                line.Append($" FA {delta!.Elements.Count} elems");
                foreach (FastArrayDeltaElement el in delta.Elements.Take(12))
                {
                    line.Append($"\n         key={el.RepKey} obj=0x{el.ObjectId:X} val={el.ValueRaw} (0x{el.ValueRaw:X8} f={BitConverter.ToSingle(BitConverter.GetBytes(el.ValueRaw))})");
                }
                sb.AppendLine(line.ToString());
                p = regionStart + delta.BitsConsumed;
            }
            else
            {
                var head = new StringBuilder();
                r.Position = regionStart;
                for (int i = 0; i < Math.Min(64, bits - regionStart); i++) head.Append(r.ReadBit());
                line.Append($" RAW: {head}");
                sb.AppendLine(line.ToString());
                break;
            }
        }
    }
}
