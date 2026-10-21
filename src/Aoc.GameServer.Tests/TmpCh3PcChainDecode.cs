using Aoc.GameServer.Protocol.Schema;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

// P2 round 29 (2026-10-12): the genuine ch3 (PlayerController) initial-chain decode pass.
// The live rounds PROVED the IntrepidInitialize dispatch never runs in generative sessions
// (0 invoker-BP hits, 0 failure-branch logs) while every client-side prerequisite exists
// (world/persistent level/LSA all valid live). The leading hypothesis = the PC's initial
// replication is incomplete, deferring BeginPlay forever: round 27's replay-log grep found
// GlobalGMCommands (sub-object 10341532, class 485698175673737329) + its FGuidFCalloutQueue
// FastArray + the BP_AOCHUD class pair on the genuine ch3 — none of which our ch3 sends —
// plus QuestConsumerComponent (10341534), "FTUE Component" (10341536), XPTracker (10341578)
// and TransformComponent0. This pass decodes the GENUINE ch3 open window from the capture
// (every export registration in arrival order, the SNA, every content block, the actor-root
// property stream with the PC schema, the FastArray header scan) into the definitive
// genuine-vs-ours gap list. Never hard-fails: diagnostic dump only.
public class TmpCh3PcChainDecode(ITestOutputHelper output)
{
    private const ulong PcArchetype = 3503756484819958835UL;

    [Fact]
    public void Decode()
    {
        var fixturePath = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
        ReplayData? replay = ReplayData.TryLoad(fixturePath);
        Assert.NotNull(replay);

        var lines = new List<string>();
        var inventory = new List<string>();
        var exportLog = new List<string>();
        var regions = new List<(CompletedRegion Region, int Pkt)>();

        int pktIndex = 0;
        int chunkTotal = 0;
        BunchChunk cur = default;
        int ch3Chunks = 0;

        var reasm = new PartialReassembler(
            region =>
            {
                if (region.Channel == 3 && region.ContentBits > 0)
                {
                    regions.Add((region, pktIndex));
                }
            },
            filterNonActorChannels: true,
            onExport: (ch, guid) =>
            {
                if (ch != 3) return;
                exportLog.Add(
                    $"pkt#{pktIndex} chSeq={cur.ChSeq} kind={cur.Kind} obj={Fmt(guid)}" +
                    (guid.Path is null ? "" : $" path=\"{guid.Path}\""));
            });

        foreach (ReplayPacket pkt in replay!.Packets)
        {
            if (pkt.BunchBits == 0) { pktIndex++; continue; }
            foreach (BunchChunk chunk in BunchFramingWalker.FramePacket(pkt))
            {
                cur = chunk;
                if (chunk.Channel == 3)
                {
                    ch3Chunks++;
                    if (inventory.Count < 250)
                    {
                        inventory.Add(
                            $"pkt#{pktIndex} idx={chunk.Index} chSeq={chunk.ChSeq} kind={chunk.Kind} " +
                            $"bits={chunk.ContentBitCount} start={chunk.ContentStartBit} shift={chunk.ContentShift} " +
                            $"rel={chunk.IsReliable} open={chunk.IsOpen} close={chunk.IsClose} partial={chunk.IsPartial} " +
                            $"init={chunk.PartialInitial} final={chunk.PartialFinal} exp={chunk.HasExports} " +
                            $"name={chunk.ChannelName ?? "-"}");
                    }
                }
                reasm.Feed(chunk, pkt.Raw);
                chunkTotal++;
            }
            pktIndex++;
        }
        reasm.AbandonAll();

        lines.Add("=== P2 round 29 — the genuine ch3 (PlayerController) chain decode (2026-10-12) ===");
        lines.Add($"packets={pktIndex} total chunks={chunkTotal} ch3 chunks={ch3Chunks}");
        lines.Add($"ch3 regions completed (content>0): {regions.Count}   ch3 export entries: {exportLog.Count}");
        lines.Add("");
        lines.Add($"--- ch3 chunk inventory (first {inventory.Count}, capped 250) ---");
        lines.AddRange(inventory);
        lines.Add("");
        lines.Add($"--- ch3 export registrations (arrival order, {exportLog.Count}) ---");
        lines.AddRange(exportLog);

        // Distinct-path summary of the exports.
        lines.Add("");
        lines.Add("--- export path/distinct summary ---");
        var byPath = new Dictionary<string, int>();
        var guidFamilies = new Dictionary<ulong, int>();
        foreach (string e in exportLog)
        {
            int p = e.IndexOf("path=\"", StringComparison.Ordinal);
            string key = p >= 0 ? e[(p + 6)..].TrimEnd('"') : "(no path)";
            byPath[key] = byPath.GetValueOrDefault(key) + 1;
            int o = e.IndexOf("obj=") + 4;
            int sp = e.IndexOf(' ', o);
            string objStr = sp < 0 ? e[o..] : e[o..sp];
            if (ulong.TryParse(objStr, out ulong obj))
            {
                ulong fam = obj >= 10_000_000 && obj < 100_000_000 ? obj / 2 : obj;
                guidFamilies[fam] = guidFamilies.GetValueOrDefault(fam) + 1;
            }
        }
        foreach (KeyValuePair<string, int> kv in byPath)
        {
            lines.Add($"  path x{kv.Value}: {kv.Key}");
        }

        // Decode the first regions (the open window + the immediate follow-ups).
        int dumpCount = Math.Min(regions.Count, 14);
        for (int i = 0; i < dumpCount; i++)
        {
            (CompletedRegion region, int pkt) = regions[i];
            lines.Add("");
            lines.Add($"──── region[{i}] pkt#{pkt} chSeq={region.ChSeq} exportBits={region.ExportBits} " +
                      $"contentBits={region.ContentBits} ────");
            try
            {
                DecodeRegion(lines, region.Content, region.ContentBits, regionIndex: i);
            }
            catch (Exception ex)
            {
                lines.Add($"  decode threw: {ex.GetType().Name}: {ex.Message}");
            }
        }
        if (regions.Count > dumpCount)
        {
            lines.Add("");
            lines.Add($"(remaining {regions.Count - dumpCount} ch3 regions not dumped — sizes:");
            foreach ((CompletedRegion r, int pkt) in regions.Skip(dumpCount).Take(30))
            {
                lines.Add($"  region chSeq={r.ChSeq} pkt#{pkt} bits={r.ContentBits} exportBits={r.ExportBits}");
            }
        }

        string outPath = RepoPath("Debugging/output/p2_ch3_pc_chain_decode.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        File.WriteAllLines(outPath, lines);
        foreach (string line in lines.Take(70)) { output.WriteLine(line); }
    }

    private static void DecodeRegion(List<string> lines, byte[] content, int contentBits, int regionIndex)
    {
        // Is this the PC's OPEN region? Structural test (the extractor-proven form): the
        // region content = [actor guid][archetype guid][level guid][transform][blocks].
        int walkStart = 0;
        var sna = new Ue5BitReader(content, contentBits);
        sna.SetBunchEnd(contentBits);
        var actor = IntrepidNetGuid.Read(ref sna);
        var arch = IntrepidNetGuid.Read(ref sna);
        var level = IntrepidNetGuid.Read(ref sna);
        if (arch.ObjectId == PcArchetype)
        {
            lines.Add($"  SNA: actor={Fmt(actor)} archetype={Fmt(arch)} level={Fmt(level)}");
            // PC SNA tail = the FullDecode form (PcSpawnDecoderTests): hasLoc(+loc) +
            // hasRot + hasScale + hasVel. A PC carries no transform, so typically 4 zero bits.
            int hasLoc = sna.ReadBit();
            string tail = $"hasLoc={hasLoc}";
            if (hasLoc == 1)
            {
                int quantized = sna.ReadBit();
                tail += $",quantized={quantized}";
                if (quantized == 1)
                {
                    int locBits = (int)sna.ReadSerializeInt(25);
                    sna.ReadBits(locBits * 3);
                    tail += $",locBits={locBits}";
                }
                else
                {
                    sna.ReadBits(3 * 32); // fixed-width fallback (not expected for the PC)
                    tail += ",locFixed96";
                }
            }
            int hasRot = sna.ReadBit();
            int hasScale = sna.ReadBit();
            int hasVel = sna.ReadBit();
            tail += $" hasRot={hasRot} hasScale={hasScale} hasVel={hasVel}";
            lines.Add($"  SNA tail: {tail} — content blocks start at bit {sna.Position}");
            walkStart = sna.Position;

            // Locate the real content-block start empirically: scan for the known guid
            // byte patterns (LSB-first LE) anywhere in the region, then try the known
            // block grammar from each plausible start and report the candidates.
            List<(string Name, int Bit)> anchors = ScanGuidAnchors(lines, content, contentBits);
            walkStart = FindBlockStart(lines, content, contentBits, sna.Position, anchors);
        }
        else
        {
            lines.Add($"  (not the PC open — first guids {Fmt(actor)} / {Fmt(arch)}; walking from bit 0)");
        }

        var w = new Ue5BitReader(content, contentBits);
        w.SetBunchEnd(contentBits);
        w.Position = walkStart;

        var schema = PcSchema.Build();
        int n = 0;
        while (w.Position < contentBits && n < 64)
        {
            int before = w.Position;
            ContentBlockReader.ContentBlock? blk;
            try
            {
                blk = ContentBlockReader.ReadBlock(ref w, capturePayload: true, forceUnconditionalGuid: true);
            }
            catch (Exception ex)
            {
                lines.Add($"  blk[{n}] @+{before} walk threw: {ex.GetType().Name}: {ex.Message}");
                break;
            }
            if (blk is null) { lines.Add($"  blk[{n}] @+{before}: null (end)"); break; }
            ContentBlockReader.ContentBlock b = blk.Value;

            string desc = $"  blk[{n}] @+{before} type={b.Type} sub={Fmt(b.SubGuid)}";
            if (b.Type == ContentBlockReader.BlockType.DynamicSubObject && !b.ObjectDeleted)
            {
                desc += $" cls={Fmt(b.ClassGuid)}";
            }
            if (b.ObjectDeleted) { desc += $" DELETED reason={b.CloseReason}"; }
            desc += $" payload={b.PayloadBits}b consumed={b.ConsumedBits}";
            lines.Add(desc);

            if (b.PayloadBytes is { Length: > 0 } pay && b.PayloadBits > 0)
            {
                int show = Math.Min(pay.Length, 96);
                lines.Add($"      payload[{pay.Length}B]: {Convert.ToHexString(pay, 0, show)}" +
                          (pay.Length > show ? "..." : ""));

                if (b.Type is ContentBlockReader.BlockType.ActorRootRepLayout
                    or ContentBlockReader.BlockType.ActorRootNoRepLayout)
                {
                    DumpProps(lines, pay, b.PayloadBits, schema, regionIndex);
                }

                if (b.Type == ContentBlockReader.BlockType.DynamicSubObject && !b.ObjectDeleted)
                {
                    ScanFastArrayHeader(lines, pay, b.PayloadBits);
                }
            }

            if (b.HardOverflow) { lines.Add("      (hard overflow — snap)"); break; }
            n++;
        }
        lines.Add($"  blocks walked: {n}; reader at bit {w.Position}/{contentBits}");
    }

    /// <summary>Decode an actor-root payload as a property stream. For the OPEN region uses
    /// the RepLayout initial-state reader; for later regions tries both the RepLayout reader
    /// and the property-change reader and reports whichever yields named properties.</summary>
    private static void DumpProps(List<string> lines, byte[] pay, int payloadBits, ActorSchema schema, int regionIndex)
    {
        try
        {
            var r = new Ue5BitReader(pay, payloadBits);
            r.SetBunchEnd(payloadBits);
            var decoded = PropertyValueDecoder.DecodeRepLayout(ref r, schema, payloadBits);
            if (decoded is { Count: > 0 })
            {
                lines.Add($"      RepLayout decode ({decoded.Count} props):");
                foreach (var d in decoded.Take(48))
                {
                    lines.Add($"        h={d.Handle} {d.Name} ({d.TypeName}) = {Trunc(d.Value, 90)}");
                }
                return;
            }
            lines.Add("      RepLayout decode: no props");
        }
        catch (Exception ex)
        {
            lines.Add($"      RepLayout decode threw: {ex.GetType().Name}");
        }

        if (regionIndex == 0) return;
        try
        {
            var props = ActorPropertyReader.Decode(3, regionIndex, 0, pay, schema);
            if (props.Count > 0)
            {
                lines.Add($"      property-change decode ({props.Count} props):");
                foreach (var p in props.Take(48))
                {
                    lines.Add($"        h={p.Handle} {p.Name} ({p.TypeName}) bits={p.PayloadBits} = {Trunc(p.Value, 90)}");
                }
            }
        }
        catch (Exception ex)
        {
            lines.Add($"      property-change decode threw: {ex.GetType().Name}");
        }
    }

    /// <summary>Scan a sub-object payload for the TRACE-VERIFIED FastArray delta header
    /// ([u32 count][u64 zero][u32 numChanged], 128 bits) followed by 128-bit elements —
    /// the FGuidFCalloutQueueInfoMapElement form. Location scan only (the grammar is
    /// solved); reports every plausible run.</summary>
    private static void ScanFastArrayHeader(List<string> lines, byte[] pay, int payloadBits)
    {
        if (payloadBits < 256) return;
        try
        {
            var r = new Ue5BitReader(pay, payloadBits);
            r.SetBunchEnd(payloadBits);
            for (int start = 0; start + 256 <= payloadBits; start++)
            {
                r.Position = start;
                uint count = (uint)r.ReadBits(32);
                ulong zero = (ulong)r.ReadBits(32) | ((ulong)r.ReadBits(32) << 32);
                uint numChanged = (uint)r.ReadBits(32);
                if (zero != 0 || numChanged == 0 || numChanged > 64 || count < numChanged || count > 4096)
                {
                    continue;
                }
                int runBits = 128 + (int)numChanged * 128;
                if (start + runBits > payloadBits) continue;
                lines.Add($"      FastArray candidate @bit{start}: count={count} numChanged={numChanged} " +
                          $"runBits={runBits}/{payloadBits}");
            }
        }
        catch
        {
            // scan-only; never fatal
        }
    }

    /// <summary>Scan for known 128-bit guid patterns ([objLo][objHi][srv][rnd] u32 LSB-first)
    /// at any bit offset; report every hit — pins the sub-object block locations without
    /// assuming the SNA-tail length.</summary>
    private static List<(string Name, int Bit)> ScanGuidAnchors(List<string> lines, byte[] content, int contentBits)
    {
        var found = new List<(string, int)>();
        ulong clsGuid = 485698175673737329UL;
        uint clsLo = (uint)clsGuid;
        uint clsHi = (uint)(clsGuid >> 32);
        (string Name, uint[] Words)[] targets =
        {
            ("PC 10341530/60/1860730596", new uint[] { 10341530u, 0u, 60u, 1860730596u }),
            ("GMCommands-sub 10341532/60/1860730596", new uint[] { 10341532u, 0u, 60u, 1860730596u }),
            ("GMCommands-class 485698175673737329/0/0", new uint[] { clsLo, clsHi, 0u, 0u }),
        };
        var r = new Ue5BitReader(content, contentBits);
        r.SetBunchEnd(contentBits);
        int hits = 0;
        for (int start = 0; start + 128 <= contentBits && hits < 24; start++)
        {
            foreach ((string name, uint[] words) in targets)
            {
                r.Position = start;
                bool match = true;
                for (int i = 0; i < 4; i++)
                {
                    if ((uint)r.ReadBits(32) != words[i]) { match = false; break; }
                }
                if (match)
                {
                    lines.Add($"  guid anchor: {name} @bit{start}");
                    found.Add((name, start));
                    hits++;
                }
            }
        }
        if (hits == 0) lines.Add("  guid anchors: none found");
        return found;
    }

    /// <summary>The SNA-tail length is the only unknown; the block grammar is known. Try the
    /// grammar from candidate starts around the model-predicted position, score by guid
    /// plausibility + clean region end, and return the best start (the same locate-a-known-
    /// grammar approach as the ch19 SNA-skip bisect).</summary>
    private static int FindBlockStart(List<string> lines, byte[] content, int contentBits, int from,
        List<(string Name, int Bit)> anchors)
    {
        int bestStart = from;
        int bestScore = int.MinValue;
        var report = new List<string>();

        for (int start = Math.Max(0, from - 96); start <= contentBits - 8; start++)
        {
            var w = new Ue5BitReader(content, contentBits);
            w.SetBunchEnd(contentBits);
            w.Position = start;
            int score = 0, blocks = 0;
            var boundaries = new List<int>();
            try
            {
                while (w.Position < contentBits && blocks < 12)
                {
                    boundaries.Add(w.Position);
                    var blk = ContentBlockReader.ReadBlock(ref w, capturePayload: false, forceUnconditionalGuid: true);
                    if (blk is null) break;
                    var b = blk.Value;
                    if (b.HardOverflow) break;
                    blocks++;
                    if (b.SubGuid.IsValid)
                    {
                        if (b.SubGuid.ServerId == 60 && b.SubGuid.Randomizer == 1860730596
                            && b.SubGuid.ObjectId is > 10_000_000 and < 100_000_000) score += 10;
                        else if (b.SubGuid.ServerId == 0 && b.SubGuid.ObjectId > 1_000_000_000) score += 6;
                        else score -= 4;
                    }
                    if (b.ClassGuid.IsValid)
                    {
                        if (b.ClassGuid.ServerId == 60) score += 10;
                        else if (b.ClassGuid.ServerId == 0 && b.ClassGuid.ObjectId > 1_000_000_000) score += 6;
                    }
                    if (b.PayloadBits > 4096) score -= 10;
                }
            }
            catch { }
            bool cleanEnd = w.Position == contentBits;
            if (cleanEnd) score += 25;
            if (blocks >= 2) score += blocks * 2;
            // Anchor bonus: a walk whose block boundaries hit a known guid-anchor's block
            // start (anchor bit - 2 for the [hasRep][isActor] header) is near-certainly
            // the true parse.
            foreach ((string _, int bit) in anchors)
            {
                int blockStart = bit - 2;
                foreach (int boundary in boundaries)
                {
                    if (boundary == blockStart || boundary == blockStart - 1 || boundary == blockStart + 1)
                    {
                        score += 100;
                        break;
                    }
                }
            }
            if (score > bestScore)
            {
                bestScore = score;
                bestStart = start;
                report.Add($"  candidate start {start}: score={score} blocks={blocks} cleanEnd={cleanEnd} " +
                           $"boundaries=[{string.Join(",", boundaries.Take(8))}]");
            }
        }
        lines.AddRange(report.Take(6));
        lines.Add($"  chosen block start: {bestStart} (score {bestScore})");
        return bestStart;
    }

    private static string Trunc(string? s, int max) =>
        string.IsNullOrEmpty(s) ? "" : (s.Length <= max ? s : s[..max] + "...");

    private static string Fmt(in ContentBlockReader.NetworkGuid g) =>
        g.ObjectId == 0 ? "0" : $"{g.ObjectId}/{g.ServerId}/{g.Randomizer}";

    private static string Fmt(in FIntrepidNetworkGUID g) =>
        g.ObjectId == 0 ? "0" : $"{g.ObjectId}/{g.ServerId}/{g.Randomizer}";

    private static string RepoPath(string rel)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.sln"))) { dir = dir.Parent; }
        return Path.Combine(dir!.FullName, rel);
    }
}
