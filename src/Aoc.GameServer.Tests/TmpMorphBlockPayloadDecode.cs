using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

// P2 v37 (2026-10-11): the ch19 morph block's 26950-bit payload = the component's
// initial-section property list - the ONE decode never done. The genuine server packs
// the component's state here (the Customization landed per the r17 scrape, so the
// payload IS applied client-side); the inventory answers what else it carries
// (an activation-relevant property? the state that drives the setup copy?).
// Never hard-fails; the output = Debugging/output/p2_morphblock_payload_decode.txt.
public class TmpMorphBlockPayloadDecode(ITestOutputHelper output)
{
    [Fact]
    public void Decode()
    {
        // The ch19 region-955 verbatim content (the probe = the same bytes the emitter
        // replays). Walk the 9 blocks; the LAST = the morph block (the stably-named
        // "Character Appearance" block, guid 0x9DCCB2).
        byte[] content = (byte[])AppearanceChainRegionProbe.Content.Clone();
        int contentBits = AppearanceChainRegionProbe.ContentBits;

        var lines = new List<string>
        {
            $"region contentBits={contentBits}",
        };

        Ue5BitReader r = new(content, contentBits);
        r.SetBunchEnd(contentBits);
        // The ch19 region's SNA = a different shape than the ch4 chain's. Bisect the
        // skip with the STRONG validator: the walk must yield the known structure
        // (the morph block = the LAST, 26950 bits).
        int skip = -1;
        List<ContentBlockReader.ContentBlock> best = new();
        for (int candidate = 300; candidate <= 1600; candidate++)
        {
            r.Position = candidate;
            var walked = new List<ContentBlockReader.ContentBlock>();
            Ue5BitReader w = new(content, contentBits);
            w.SetBunchEnd(contentBits);
            w.Position = candidate;
            try
            {
                while (w.RemainingBunchBits > 1 && walked.Count < 12)
                {
                    ContentBlockReader.ContentBlock? blk;
                    try { blk = ContentBlockReader.ReadBlock(ref w, capturePayload: false, forceUnconditionalGuid: true); }
                    catch { break; }
                    if (blk is null || blk.Value.HardOverflow) { break; }
                    walked.Add(blk.Value);
                }
            }
            catch { }
            bool hasMorph = walked.Count > 0 && walked[^1].PayloadBits == 26950;
            if (hasMorph)
            {
                skip = candidate;
                best = walked;
                break;
            }
        }
        if (skip < 0)
        {
            lines.Add("BISECT FAILED: no skip yields the 26950-bit morph block");
            File.WriteAllLines(RepoPath("Debugging/output/p2_morphblock_payload_decode.txt"), lines);
            foreach (string line in lines.Take(20)) { output.WriteLine(line); }
            return;
        }
        lines.Add($"SNA skip = {skip} bits, blocks = {best.Count}");
        foreach (var b in best)
        {
            lines.Add($"  block type={b.Type} stably={b.StablyNamed} guid=0x{b.SubGuid.ObjectId:X} payloadBits={b.PayloadBits}");
        }
        r.Position = skip;

        var blocks = new List<ContentBlockReader.ContentBlock>();
        while (r.RemainingBunchBits > 1 && blocks.Count < 32)
        {
            ContentBlockReader.ContentBlock? blk;
            try
            {
                blk = ContentBlockReader.ReadBlock(ref r, capturePayload: true, forceUnconditionalGuid: true);
            }
            catch (Exception ex)
            {
                lines.Add($"block walk threw at bit {r.Position}: {ex.GetType().Name}: {ex.Message[..Math.Min(100, ex.Message.Length)]}");
                break;
            }
            if (blk is null) { break; }
            blocks.Add(blk.Value);
            lines.Add($"block[{blocks.Count - 1}] type={blk.Value.Type} stably={blk.Value.StablyNamed} " +
                      $"guid=0x{blk.Value.SubGuid.ObjectId:X} payloadBits={blk.Value.PayloadBits} " +
                      $"payloadBytes={(blk.Value.PayloadBytes?.Length ?? 0)}B hardOverflow={blk.Value.HardOverflow}");
            if (blk.Value.HardOverflow) { break; }
        }

        if (blocks.Count == 0)
        {
            lines.Add("NO blocks decoded - aborting");
            File.WriteAllLines(RepoPath("Debugging/output/p2_morphblock_payload_decode.txt"), lines);
            return;
        }

        // The morph block = the last block with the largest payload (the 26950b one).
        ContentBlockReader.ContentBlock morph = blocks[^1];
        lines.Add($"morph block = block[{blocks.Count - 1}] payloadBits={morph.PayloadBits}");
        byte[]? payload = morph.PayloadBytes;
        if (payload is null || payload.Length == 0)
        {
            lines.Add("no payload bytes captured");
            File.WriteAllLines(RepoPath("Debugging/output/p2_morphblock_payload_decode.txt"), lines);
            return;
        }

        int payloadBits = payload.Length * 8;
        lines.Add($"payload = {payload.Length}B = {payloadBits}b");

        // The first 512 bits = the raw bit dump (LSB-first per byte, the wire order).
        Ue5BitReader pr = new(payload, payloadBits);
        pr.SetBunchEnd(payloadBits);
        var head = new System.Text.StringBuilder();
        for (int i = 0; i < Math.Min(512, payloadBits); i++)
        {
            head.Append(pr.ReadBit() != 0 ? '1' : '0');
            if ((i & 7) == 7) { head.Append(' '); }
            if ((i & 63) == 63) { head.Append('\n'); }
        }
        lines.Add("--- first 512 bits (LSB-first, 8b groups) ---");
        lines.Add(head.ToString());

        // Structural scan: walk the payload as the CHANGE-SECTION field chain
        // (sub_3F2DC60 Mode-B): [slot50 bounded handle][slot51 NumPayloadBits][value...].
        // The handles = small ints; the values = skipped (the inventory = the sizes).
        // Also detect SIP-prefixed ASCII strings (the recognizable values).
        lines.Add("--- structural chain scan (change-section grammar attempt) ---");
        Ue5BitReader s = new(payload, payloadBits);
        s.SetBunchEnd(payloadBits);
        int fieldIdx = 0;
        try
        {
            while (s.Position + 64 <= payloadBits && fieldIdx < 64)
            {
                int fieldStart = s.Position;
                // slot50 attempt: a bounded small int (the handles = tiny; read 16 bits raw).
                uint raw16 = (uint)s.ReadBits(16);
                s.Position = fieldStart;
                // slot51-style chunked varint (7 value bits + the LSB continuation, max 5B):
                // try reading the FIRST token as a chunked varint.
                s.Position = fieldStart;
                ulong v = 0;
                int shift = 0;
                bool cont = true;
                int consumed = 0;
                while (cont && consumed < 5 && s.Position < payloadBits)
                {
                    byte chunk = (byte)s.ReadBits(8);
                    cont = (chunk & 1) != 0;
                    v |= (ulong)(chunk >> 1) << shift;
                    shift += 7;
                    consumed++;
                }
                if (!cont && v > 0 && v < 4096)
                {
                    lines.Add($"field[{fieldIdx}] @{fieldStart}: chunked-varint={v} ({consumed}B, the next {payloadBits - s.Position}b remain)");
                    fieldIdx++;
                }
                else
                {
                    lines.Add($"field[{fieldIdx}] @{fieldStart}: no clean varint (v={v}, cont={cont}) - stopping the scan");
                    break;
                }
            }
        }
        catch (Exception ex)
        {
            lines.Add($"chain scan threw: {ex.GetType().Name}: {ex.Message[..Math.Min(100, ex.Message.Length)]}");
        }

        // The ASCII-string scan (the byte-aligned + the bit-shifted): the FStrings in the
        // payload = recognizable (the morph names!).
        lines.Add("--- printable ASCII runs >= 6 chars (the byte-aligned scan) ---");
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < payload.Length; i++)
        {
            byte b = payload[i];
            if (b >= 0x20 && b < 0x7F) { sb.Append((char)b); }
            else
            {
                if (sb.Length >= 6) { lines.Add($"  @{i - sb.Length}: {sb}"); }
                sb.Clear();
            }
        }
        if (sb.Length >= 6) { lines.Add($"  @{payload.Length - sb.Length}: {sb}"); }

        File.WriteAllLines(RepoPath("Debugging/output/p2_morphblock_payload_decode.txt"), lines);
        foreach (string line in lines.Take(40)) { output.WriteLine(line); }
    }

    private static string RepoPath(string rel)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.sln"))) { dir = dir.Parent; }
        return Path.Combine(dir!.FullName, rel);
    }
}
