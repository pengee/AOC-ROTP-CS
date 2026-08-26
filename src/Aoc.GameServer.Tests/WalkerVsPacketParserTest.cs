using Aoc.GameServer.Replay;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Diagnostic: run both PacketParser.ParsePacket (the canonical live-server parser) and
    /// BunchFramingWalker.FramePacket on the same replay packet, then compare the (channel,
    /// chSeq, isPartial) tuples. The walker should match the canonical parser exactly now that
    /// ChIndex is unconditional and ChName uses reliable||open.
    /// </summary>
    public sealed class WalkerVsPacketParserTest
    {
        private static readonly string FixturePath =
            Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");

        private static string ReportPath =>
            Path.Combine(FindRepoRoot(), "Debugging", "output", "walker_vs_parser.txt");

        private static string FindRepoRoot()
        {
            for (DirectoryInfo? d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln"))) return d.FullName;
            return AppContext.BaseDirectory;
        }

        [Fact]
        public void CompareWalkerVsPacketParser_OnFirstPackets()
        {
            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);

            using var sw = new StreamWriter(ReportPath);
            sw.WriteLine("=== BunchFramingWalker vs PacketParser comparison ===");

            int exactPackets = 0, mismatchPackets = 0, checkedPackets = 0;

            foreach (ReplayPacket rpkt in replay!.Packets)
            {
                if (rpkt.BunchBits == 0) continue;
                checkedPackets++;
                if (checkedPackets > 200) break; // first 200 non-empty packets

                // Canonical parse: PacketParser over the full raw packet
                ParsedPacket? parsed = PacketParser.ParsePacket(rpkt.Raw, PacketDirection.ServerToClient);
                var canonical = parsed?.Bunches
                    .Select(b => (b.Channel, b.CheckSequence, b.IsPartial, b.BunchDataBits))
                    .ToList() ?? new();

                // Walker parse: over the bunch window only
                var walker = BunchFramingWalker.FramePacket(rpkt)
                    .Select(c => ((uint)c.Channel, (uint)c.ChSeq, c.IsPartial, (uint)c.ContentBitCount))
                    .ToList();

                bool match = canonical.Count == walker.Count;
                if (match)
                {
                    for (int i = 0; i < canonical.Count; i++)
                    {
                        if (canonical[i].Channel != walker[i].Item1 ||
                            canonical[i].CheckSequence != walker[i].Item2 ||
                            canonical[i].IsPartial != walker[i].Item3)
                        {
                            match = false; break;
                        }
                    }
                }

                if (match) exactPackets++;
                else
                {
                    mismatchPackets++;
                    if (mismatchPackets == 1)
                    {
                        // Deep trace: walk both parsers properly (advancing past each content)
                        sw.WriteLine($"\n=== DEEP TRACE oseq={rpkt.OriginalSeq} ===");
                        sw.WriteLine($"bsb={rpkt.BunchStartBit} bbits={rpkt.BunchBits} windowEnd={rpkt.BunchStartBit + rpkt.BunchBits} rawBits={rpkt.Raw.Length * 8}");

                        var traceReader = new Ue5BitReader(rpkt.Raw, rpkt.Raw.Length * 8);
                        traceReader.Position = rpkt.BunchStartBit;
                        int traceEnd = rpkt.BunchStartBit + rpkt.BunchBits;
                        for (int i = 0; i < 12 && traceReader.Position < traceEnd; i++)
                        {
                            int before = traceReader.Position;
                            ParsedBunch? b = PacketParser.ParseBunchHeader(ref traceReader, traceEnd);
                            if (b is null) { sw.WriteLine($"  canonical bunch[{i}] @{before}: PARSE FAILED (pos now {traceReader.Position})"); break; }
                            sw.WriteLine($"  canonical bunch[{i}] @{before}: ch{b.Channel} seq{b.CheckSequence} partial={b.IsPartial} bdb={b.BunchDataBits} dataStart={b.DataStartBit} headerBits={b.HeaderBits}");
                            traceReader.Position = b.DataStartBit + (int)b.BunchDataBits;
                        }
                        sw.WriteLine($"  canonical position after loop: {traceReader.Position}");

                        sw.WriteLine($"  --- walker ---");
                        var wchunks = BunchFramingWalker.FramePacket(rpkt);
                        foreach (var c in wchunks.Take(12))
                        {
                            sw.WriteLine($"  walker bunch[{c.Index}]: ch{c.Channel} seq{c.ChSeq} partial={c.IsPartial} bdb={c.ContentBitCount} start={c.ContentStartBit}");
                        }
                    }
                    if (mismatchPackets <= 30)
                    {
                        sw.WriteLine($"\noseq={rpkt.OriginalSeq} bsb={rpkt.BunchStartBit} bbits={rpkt.BunchBits} " +
                                     $"hpkt={rpkt.HasPktInfo} hsrv={rpkt.HasSrvFrame}");
                        sw.WriteLine($"  canonical ({canonical.Count}): {string.Join(" ", canonical.Take(8).Select(b => $"ch{b.Channel}/seq{b.CheckSequence}/p{b.IsPartial}/{b.BunchDataBits}b"))}");
                        sw.WriteLine($"  walker    ({walker.Count}): {string.Join(" ", walker.Take(8).Select(b => $"ch{b.Item1}/seq{b.Item2}/p{b.Item3}/{b.Item4}b"))}");
                    }
                }
            }

            sw.WriteLine($"\n=== Summary (first {checkedPackets} non-empty packets) ===");
            sw.WriteLine($"exact match: {exactPackets}  mismatch: {mismatchPackets}");
            sw.Flush();

            // Diagnostic only
            Assert.True(true);
        }

        /// <summary>
        /// Anchor the client-trace chains: find every replay packet whose walker output
        /// contains ch0 seq954/955 or ch3 seq954/955/956, and dump the first few packets'
        /// full walker output. Tells us where in the replay the client's first logged
        /// regions (ch0 954/955, ch3 954→955→956 chain) actually live.
        /// </summary>
        [Fact]
        public void LocateAnchorChains()
        {
            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);

            var targets = new HashSet<(int, int)> { (0, 954), (0, 955), (3, 954), (3, 955), (3, 956) };
            var hits = new List<string>();
            int nonEmpty = 0;

            foreach (ReplayPacket rpkt in replay!.Packets)
            {
                if (rpkt.BunchBits == 0) continue;
                var chunks = BunchFramingWalker.FramePacket(rpkt);
                foreach (var c in chunks)
                {
                    if (targets.Contains((c.Channel, c.ChSeq)))
                    {
                        hits.Add($"idx={replay.Packets.IndexOf(rpkt)} oseq={rpkt.OriginalSeq} bsb={rpkt.BunchStartBit} bits={rpkt.BunchBits} " +
                                 $"hpkt={rpkt.HasPktInfo} hsrv={rpkt.HasSrvFrame} chunk=ch{c.Channel}/seq{c.ChSeq} partial={c.IsPartial} " +
                                 $"init={c.PartialInitial} fin={c.PartialFinal} exp={c.HasExports} bdb={c.ContentBitCount} start={c.ContentStartBit}");
                    }
                }
                if (nonEmpty < 12)
                {
                    hits.Add($"FIRST[{(nonEmpty)}] idx={replay.Packets.IndexOf(rpkt)} oseq={rpkt.OriginalSeq} bsb={rpkt.BunchStartBit} bits={rpkt.BunchBits} " +
                             $"hpkt={rpkt.HasPktInfo} hsrv={rpkt.HasSrvFrame} chunks=[{string.Join(";", chunks.Select(c => $"{c.Channel}/{c.ChSeq}/p{c.IsPartial}/i{c.PartialInitial}/f{c.PartialFinal}/e{c.HasExports}/{c.ContentBitCount}b"))}]");
                    nonEmpty++;
                }
            }

            using var sw = new StreamWriter(Path.Combine(FindRepoRoot(), "Debugging", "output", "anchor_chains.txt"));
            sw.WriteLine("=== anchor chain locations ===");
            foreach (var h in hits) sw.WriteLine(h);
            sw.Flush();

            Assert.True(true);
        }
    }
}
