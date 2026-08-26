using System.Text;
using Aoc.GameServer.Replay;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Extracts the PC.Pawn possession wire handle (and/or the ClientRestart RPC handle) from the
    /// REAL replay (replay_data.bin) — ground truth, no guessing, no IDA base-class reconstruction.
    ///
    /// The PC actor-open root payload is PreInit tree + padding (no object-ref), so possession must
    /// arrive in a LATER channel-3 bunch (ActorUpdate property delta, or the ClientRestart RPC). That
    /// bunch carries the player Pawn's 128-bit object-ref at the true wire handle. We collect every
    /// pawn actor GUID from the replay's pawn actor-opens, then decode every post-open channel-3
    /// bunch's property/RPC stream at several maxHandle candidates and flag any 128-bit object-ref
    /// whose GUID matches a pawn.
    /// </summary>
    public sealed class ReplayPcPawnHandleFinder
    {
        private readonly ITestOutputHelper _output;
        public ReplayPcPawnHandleFinder(ITestOutputHelper output) => _output = output;

        private const ulong PawnArchetype = 0x6D5B8B6E7A3DDD97;
        private const ulong PcArchetype = 3503756484819958835UL; // 0x30A512B3...

        private static string OutDir
        {
            get
            {
                foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
                    for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                        if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                            return Path.Combine(d.FullName, "Debugging", "output");
                return Path.GetTempPath();
            }
        }

        [Fact]
        public void FindPcPawnHandleFromReplay()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            var replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            // ── Pass 1: reassemble actor channels; collect pawn GUIDs + locate/stash PC channel ──
            // Actor-opens are sequentially fragmented, so GUIDs only exist in the REASSEMBLED
            // content (not the raw ActorOpen chunk). Mirror ReplayPawnObjRefs' reassembly.
            var pawnGuids = new HashSet<ulong>();
            int pcChannel = -1;
            byte[]? pcContent = null;
            int pcContentBits = 0;
            FIntrepidNetworkGUID? pcGuid = null;
            var reasm = new PartialReassembler(OnRegion, filterNonActorChannels: true);
            void OnRegion(CompletedRegion region)
            {
                if (region.ContentBits < 192) return;
                try
                {
                    var r = new Ue5BitReader(region.Content, region.ContentBits);
                    r.SetBunchEnd(region.ContentBits);
                    var actor = IntrepidNetGuid.Read(ref r);
                    var arch = IntrepidNetGuid.Read(ref r);
                    if (arch.ObjectId == PawnArchetype)
                        pawnGuids.Add(actor.ObjectId);
                    else if (arch.ObjectId == PcArchetype)
                    {
                        pcChannel = region.Channel;
                        pcGuid = actor;
                        pcContent = region.Content.ToArray();
                        pcContentBits = region.ContentBits;
                    }
                }
                catch { /* skip malformed region */ }
            }
            foreach (var rpkt in replay!.Packets)
            {
                if (rpkt.BunchBits == 0) continue;
                foreach (var chunk in BunchFramingWalker.FramePacket(rpkt))
                    reasm.Feed(chunk, rpkt.Raw);
            }
            reasm.AbandonAll();
            _output.WriteLine($"Pawn actor GUIDs found: {pawnGuids.Count}; PC channel = {pcChannel}");

            var maxCandidates = new[] { 128, 256, 512, 1024 };
            int hits = 0;
            string file = Path.Combine(OutDir, "pc_pawn_handle_from_replay.txt");

            using (var sw = new StreamWriter(file))
            {
                // Scan a property/RPC substream for a pawn object-ref; emit each HIT immediately.
                void ScanProps(ref Ue5BitReader rr, int maxHandle, int bunchEnd, string tag)
                {
                    try
                    {
                        var props = ActorRootReader.DecodeProperties(ref rr, maxHandle, bunchEnd);
                        foreach (var p in props)
                        {
                            if (p.PayloadBits < 100 || p.PayloadBits > 200) continue;
                            if (p.RawValue.Length < 16) continue;
                            var gr = new Ue5BitReader(p.RawValue, p.RawValue.Length * 8);
                            var g = IntrepidNetGuid.Read(ref gr);
                            if (pawnGuids.Contains(g.ObjectId))
                            {
                                hits++;
                                string line = $"HIT {tag} maxHandle={maxHandle} HANDLE={p.Handle} " +
                                    $"payloadBits={p.PayloadBits} pawnGuid=0x{g.ObjectId:X16}";
                                sw.WriteLine(line); sw.Flush(); _output.WriteLine(line);
                            }
                        }
                    }
                    catch { /* skip malformed substream */ }
                }

                sw.WriteLine($"Pawn actor GUIDs: {pawnGuids.Count}");
                if (pawnGuids.Count > 0)
                    sw.WriteLine($"  {string.Join(" ", pawnGuids.Select(g => $"0x{g:X16}"))}");
                sw.WriteLine($"PC channel: {pcChannel}");

                // ── Pass 1b: scan the PC actor-open's POST-V3 property substream ──
                if (pcContent is not null && pcContentBits > 0)
                {
                    try
                    {
                        var r = new Ue5BitReader(pcContent, pcContentBits);
                        r.SetBunchEnd(pcContentBits);
                        IntrepidNetGuid.Read(ref r); // actor
                        IntrepidNetGuid.Read(ref r); // archetype
                        IntrepidNetGuid.Read(ref r); // level
                        SpawnHeaderReader.ReadSpawnTransformTail(ref r);
                        int postV3 = r.Position;
                        var v3r = new Ue5BitReader(pcContent, pcContentBits);
                        v3r.Position = postV3;
                        while (true)
                        {
                            var block = ContentBlockReader.ReadBlock(ref v3r, forceUnconditionalGuid: true);
                            if (block is null) break;
                        }
                        int subStart = v3r.Position;
                        sw.WriteLine($"[PC actor-open] postV3Start={postV3} subStart={subStart} bits={pcContentBits}");
                        foreach (int mh in maxCandidates)
                        {
                            var sr = new Ue5BitReader(pcContent, pcContentBits);
                            sr.Position = subStart;
                            sr.SetBunchEnd(pcContentBits);
                            ScanProps(ref sr, mh, pcContentBits, $"pcActorOpen subStart={subStart}");
                        }
                    }
                    catch (Exception ex)
                    {
                        sw.WriteLine($"[PC actor-open] scan error: {ex.Message}");
                    }
                }

                // ── Pass 2a: alignment-agnostic sliding 128-bit window → locate chunks carrying a pawn GUID ──
                // The pawn GUID appears as a bare-128 field, but NOT in any clean property stream
                // (DecodeProperties returned 0 hits everywhere). It is inside ClientRestart-style
                // RPC bunches whose function-index PREFIX breaks property-stream alignment, or in
                // export/continuation contexts. The sliding window finds it regardless. We record
                // every (packet, channel, bitOffset, kind) so Pass 2b can recover the HANDLE.
                var hitChunks = new HashSet<(int Pkt, int Ch)>();
                var hitList = new List<(int Pkt, int Ch, int BitOffset, ulong ObjId, BunchType Kind)>();
                var hitPkts = new HashSet<int>();
                int pktIdx = 0;
                int scanned = 0;
                foreach (var rpkt in replay.Packets)
                {
                    pktIdx++;
                    if (rpkt.BunchBits == 0) continue;
                    int bufBits = rpkt.Raw.Length * 8;
                    IEnumerable<BunchChunk> chunks;
                    try { chunks = BunchFramingWalker.FramePacket(rpkt); }
                    catch { continue; }
                    foreach (var chunk in chunks)
                    {
                        if (chunk.Kind == BunchType.ActorOpen) continue;
                        if (chunk.ContentBitCount < 128 || chunk.ContentBitCount > 8192) continue;
                        int start = chunk.ContentStartBit;
                        int span = chunk.ContentBitCount;
                        if (start + span > bufBits) continue; // bounds guard
                        scanned++;
                        var rr = new Ue5BitReader(rpkt.Raw, bufBits);
                        for (int off = 0; off + 128 <= span; off++)
                        {
                            try
                            {
                                rr.Position = start + off;
                                var g = IntrepidNetGuid.Read(ref rr);
                                if (pawnGuids.Contains(g.ObjectId))
                                {
                                    hitChunks.Add((pktIdx, chunk.Channel));
                                    hitPkts.Add(pktIdx);
                                    hitList.Add((pktIdx, chunk.Channel, off, g.ObjectId, chunk.Kind));
                                }
                            }
                            catch { /* window past buffer */ }
                        }
                    }
                }
                sw.WriteLine($"[sliding-window] chunks scanned={scanned}; chunks-with-pawn-guid={hitChunks.Count}; raw HITs={hitList.Count}");
                sw.WriteLine($"PC channel={pcChannel} pcGuid={(pcGuid.HasValue ? $"0x{pcGuid.Value.ObjectId:X16}" : "n/a")}");

                // ── Pass 2b: for property/RPC-context HIT chunks, brute-force the property-stream ──
                // start offset to recover the HANDLE whose 128-bit value equals a pawn GUID. We only
                // look at ActorUpdate / ActorReliable / Control bunches (the property/RPC contexts) —
                // export/continuation bunches carry the GUID as object identity, not as a property value.
                // The pawn GUID sits at chunk.ContentStartBit+BitOffset; handle+SIP(128) precede it, so
                // we start decoding at (guidPos - pre) for pre in [1,200] and capture the aligned handle.
                var found = new HashSet<string>();
                var propKinds = new HashSet<BunchType> { BunchType.ActorUpdate, BunchType.ActorReliable, BunchType.Control };
                pktIdx = 0;
                foreach (var rpkt in replay.Packets)
                {
                    pktIdx++;
                    if (rpkt.BunchBits == 0) continue;
                    if (!hitPkts.Contains(pktIdx)) continue;
                    int bufBits = rpkt.Raw.Length * 8;
                    IEnumerable<BunchChunk> chunks;
                    try { chunks = BunchFramingWalker.FramePacket(rpkt); }
                    catch { continue; }
                    foreach (var chunk in chunks)
                    {
                        if (!hitChunks.Contains((pktIdx, chunk.Channel))) continue;
                        if (chunk.Kind == BunchType.ActorOpen) continue;
                        if (!propKinds.Contains(chunk.Kind)) continue; // property/RPC context only
                        int end = chunk.ContentStartBit + chunk.ContentBitCount;
                        if (end > bufBits) continue;
                        foreach (var h in hitList.Where(x => x.Pkt == pktIdx && x.Ch == chunk.Channel))
                        {
                            int guidPos = chunk.ContentStartBit + h.BitOffset;
                            for (int pre = 1; pre <= 200; pre++)
                            {
                                int s = guidPos - pre;
                                if (s < chunk.ContentStartBit || s < 0) continue;
                                try
                                {
                                    var rr = new Ue5BitReader(rpkt.Raw, bufBits);
                                    rr.Position = s;
                                    rr.SetBunchEnd(end);
                                    var props = ActorRootReader.DecodeProperties(ref rr, 2048, end);
                                    foreach (var p in props)
                                    {
                                        if (p.RawValue.Length < 16) continue;
                                        var gr = new Ue5BitReader(p.RawValue, p.RawValue.Length * 8);
                                        var g = IntrepidNetGuid.Read(ref gr);
                                        if (!pawnGuids.Contains(g.ObjectId)) continue;
                                        string key = $"{chunk.Channel}|{pktIdx}|{pre}|{p.Handle}";
                                        if (found.Add(key))
                                        {
                                            string line = $"HANDLE ch={chunk.Channel} kind={chunk.Kind} " +
                                                $"pkt={pktIdx} preBits={pre} HANDLE={p.Handle} " +
                                                $"payloadBits={p.PayloadBits} -> pawnGuid=0x{g.ObjectId:X16}";
                                            sw.WriteLine(line); sw.Flush(); _output.WriteLine(line);
                                        }
                                    }
                                }
                                catch { /* misaligned pre; skip */ }
                            }
                        }
                    }
                }
                sw.WriteLine($"[handle-recovery] unique handles found: {found.Count}");
                sw.WriteLine($"TOTAL raw HITs: {hitList.Count}");
            }
            _output.WriteLine($"TOTAL HITS: {hits}  -> {file}");
            Assert.True(true);
        }
    }
}
