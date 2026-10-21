using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

// P2 round 27 (2026-10-11e): the activation-trigger dig. The r22 run = the data path
// COMPLETE (0 NOT_IN_CACHE, every block resolved, the component created during the
// spawn) yet bIsActive stays 0x20 - the activation trigger is NOT in anything we send.
// The genuine ch19 bunches we never identified: the partial init BEFORE 955 (the bunch
// whose continuation = 955-958) and the FULL non-partial bunch at 971 (5150 bits, no
// exports, sitting between the QuestStorage final and the 972 actor-open) + everything
// after 983. Deep-decode all of them. Never hard-fails.
public class TmpCh19ActivationCandidates(ITestOutputHelper output)
{
    [Fact]
    public void Decode()
    {
        var fixturePath = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
        ReplayData? replay = ReplayData.TryLoad(fixturePath);
        Assert.NotNull(replay);

        var lines = new List<string>();
        var reassembler = new PartialReassembler(region => { });
        var ch19 = new List<(BunchChunk chunk, byte[] raw, int pkt)>();
        int pktIndex = 0;
        foreach (ReplayPacket pkt in replay!.Packets)
        {
            if (pkt.BunchBits == 0) { pktIndex++; continue; }
            foreach (BunchChunk chunk in BunchFramingWalker.FramePacket(pkt))
            {
                if (chunk.Channel == 19 && chunk.ChSeq >= 900 && chunk.ChSeq <= 1200)
                {
                    ch19.Add((chunk, pkt.Raw, pktIndex));
                }
                reassembler.Feed(chunk, pkt.Raw);
            }
            pktIndex++;
        }
        reassembler.AbandonAll();

        lines.Add($"ch19 chunks in [900,1200]: {ch19.Count}");
        foreach ((BunchChunk chunk, byte[] raw, int pkt) in ch19)
        {
            lines.Add($"chSeq={chunk.ChSeq} BDB={chunk.ContentBitCount} rel={chunk.IsReliable} " +
                      $"open={chunk.IsOpen} partial={chunk.IsPartial} init={chunk.PartialInitial} " +
                      $"final={chunk.PartialFinal} pme={chunk.HasExports} " +
                      $"contentStartBit={chunk.ContentStartBit} kind={chunk.Kind} pkt#{pkt}");
        }

        // Deep-decode: every FULL (non-partial) bunch and every partial-INIT in the
        // window - those start a logical bunch whose content begins at contentStartBit.
        foreach ((BunchChunk chunk, byte[] raw, int pkt) in ch19)
        {
            bool startsBunch = !chunk.IsPartial || chunk.PartialInitial;
            if (!startsBunch) { continue; }
            if (chunk.ChSeq is < 950 or > 990) { continue; } // focus on the unknown zone

            lines.Add($"=== chSeq={chunk.ChSeq} (pkt#{pkt}) BDB={chunk.ContentBitCount} " +
                      $"partial={chunk.IsPartial} init={chunk.PartialInitial} final={chunk.PartialFinal} ===");
            Ue5BitReader r = new(raw, raw.Length * 8);
            try
            {
                // The content-block walk from contentStartBit (the dispatcher form).
                int start = chunk.ContentStartBit;
                var walked = new List<string>();
                Ue5BitReader w = new(raw, raw.Length * 8);
                w.SetBunchEnd(raw.Length * 8);
                w.Position = start;
                int n = 0;
                while (w.RemainingBunchBits > 1 && n < 40)
                {
                    ContentBlockReader.ContentBlock? blk;
                    try { blk = ContentBlockReader.ReadBlock(ref w, capturePayload: false, forceUnconditionalGuid: true); }
                    catch (Exception ex)
                    {
                        walked.Add($"  walk threw at +{w.Position - start}: {ex.GetType().Name}: {ex.Message[..Math.Min(90, ex.Message.Length)]}");
                        break;
                    }
                    if (blk is null || blk.Value.HardOverflow) { walked.Add($"  walk stop at +{w.Position - start} (null/overflow)"); break; }
                    walked.Add($"  blk[{n}] type={blk.Value.Type} stably={blk.Value.StablyNamed} " +
                               $"guid=0x{blk.Value.SubGuid.ObjectId:X} payloadBits={blk.Value.PayloadBits}");
                    n++;
                }
                lines.Add($"  content-block walk from +0 ({walked.Count} entries):");
                lines.AddRange(walked);
            }
            catch (Exception ex)
            {
                lines.Add($"  deep decode threw: {ex.GetType().Name}: {ex.Message[..Math.Min(120, ex.Message.Length)]}");
            }

            // The raw bit dump of the first 384 content bits.
            Ue5BitReader d = new(raw, raw.Length * 8);
            d.SetBunchEnd(raw.Length * 8);
            d.Position = chunk.ContentStartBit;
            var head = new System.Text.StringBuilder();
            int bits = Math.Min(384, chunk.ContentBitCount);
            for (int i = 0; i < bits; i++)
            {
                head.Append(d.ReadBit() != 0 ? '1' : '0');
                if ((i & 7) == 7) { head.Append(' '); }
                if ((i & 63) == 63) { head.Append('\n'); }
            }
            lines.Add("  first content bits (LSB-first):");
            lines.Add(head.ToString());
        }

        string outPath = RepoPath("Debugging/output/p2_ch19_activation_candidates.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        File.WriteAllLines(outPath, lines);
        foreach (string line in lines.Take(60)) { output.WriteLine(line); }
    }

    [Fact]
    public void Decode984And971()
    {
        var fixturePath = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
        ReplayData? replay = ReplayData.TryLoad(fixturePath);
        Assert.NotNull(replay);

        var lines = new List<string>();
        var reassembler = new PartialReassembler(region => { });
        int pktIndex = 0;
        foreach (ReplayPacket pkt in replay!.Packets)
        {
            if (pkt.BunchBits == 0) { pktIndex++; continue; }
            foreach (BunchChunk chunk in BunchFramingWalker.FramePacket(pkt))
            {
                bool interesting = chunk.Channel == 19 &&
                    ((chunk.ChSeq == 984 && pktIndex == 620) || (chunk.ChSeq == 971 && pktIndex == 97));
                if (!interesting) { reassembler.Feed(chunk, pkt.Raw); continue; }

                lines.Add($"=== chSeq={chunk.ChSeq} pkt#{pktIndex} BDB={chunk.ContentBitCount} " +
                          $"contentStartBit={chunk.ContentStartBit} ===");
                Ue5BitReader r = new(pkt.Raw, pkt.Raw.Length * 8);
                r.SetBunchEnd(pkt.Raw.Length * 8);
                r.Position = chunk.ContentStartBit;
                // Capture the full content verbatim (bit-exact copy out of the packet).
                int contentBits = Math.Min(chunk.ContentBitCount, pkt.Raw.Length * 8 - chunk.ContentStartBit);
                byte[] content = new byte[(contentBits + 7) / 8];
                for (int b = 0; b < contentBits; b++)
                {
                    if (r.ReadBit() != 0) { content[b >> 3] |= (byte)(1 << (b & 7)); }
                }
                lines.Add($"content = {contentBits} bits:");
                var hex = new System.Text.StringBuilder();
                for (int i = 0; i < content.Length; i++) { hex.Append(content[i].ToString("x2")); }
                lines.Add("  " + hex);

                // The content-block header walk (with the payload captured) to get the
                // exact post-header payload.
                Ue5BitReader w = new(content, contentBits);
                w.SetBunchEnd(contentBits);
                try
                {
                    var blk = ContentBlockReader.ReadBlock(ref w, capturePayload: true, forceUnconditionalGuid: true);
                    if (blk is not null)
                    {
                        lines.Add($"block: type={blk.Value.Type} stably={blk.Value.StablyNamed} " +
                                  $"guid=0x{blk.Value.SubGuid.ObjectId:X} payloadBits={blk.Value.PayloadBits} " +
                                  $"headerBits={(blk.Value.PayloadBytes is null ? -1 : (contentBits - blk.Value.PayloadBits))}");
                        if (blk.Value.PayloadBytes is { Length: > 0 } pay)
                        {
                            var phex = new System.Text.StringBuilder();
                            for (int i = 0; i < pay.Length; i++) { phex.Append(pay[i].ToString("x2")); }
                            lines.Add($"payload = {pay.Length}B: {phex}");
                        }
                    }
                    else { lines.Add("block walk: null"); }
                }
                catch (Exception ex)
                {
                    lines.Add($"block walk threw: {ex.GetType().Name}: {ex.Message[..Math.Min(120, ex.Message.Length)]}");
                }

                // The property-change chain decode (the pawn schema), from several
                // header offsets (the [hasRep][isActor] form = +2; also try +0/+1).
                foreach (int headerBits in stackalloc[] { 0, 1, 2, 3 })
                {
                    byte[] sub = new byte[content.Length];
                    // Bit-shift the content right by headerBits into a byte array.
                    for (int b = 0; b < contentBits - headerBits; b++)
                    {
                        int src = b + headerBits;
                        if ((content[src >> 3] >> (src & 7) & 1) != 0) { sub[b >> 3] |= (byte)(1 << (b & 7)); }
                    }
                    var schema = Protocol.Schema.PlayerPawnSchema.Build();
                    foreach (int maxH in stackalloc[] { 198, 256, 1024 })
                    {
                        try
                        {
                            var props = Replay.ActorPropertyReader.Decode(19, 0, 0, sub, schema, maxH);
                            if (props.Count > 0)
                            {
                                lines.Add($"property decode (header={headerBits}, maxHandle={maxH}): {props.Count} props");
                                foreach (var p in props.Take(12))
                                {
                                    lines.Add($"  h={p.Handle} {p.Name} ({p.TypeName}) bits={p.PayloadBits} " +
                                              $"consumed={p.ValueBitsConsumed} value={p.Value[..Math.Min(60, p.Value.Length)]}");
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            lines.Add($"property decode (header={headerBits}, maxHandle={maxH}) threw: {ex.GetType().Name}");
                        }
                    }
                }
                reassembler.Feed(chunk, pkt.Raw);
            }
            pktIndex++;
        }
        reassembler.AbandonAll();

        string outPath = RepoPath("Debugging/output/p2_ch19_984_971_decode.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        File.WriteAllLines(outPath, lines);
        foreach (string line in lines.Take(50)) { output.WriteLine(line); }
    }

    private static string RepoPath(string rel)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.sln"))) { dir = dir.Parent; }
        return Path.Combine(dir!.FullName, rel);
    }
}
