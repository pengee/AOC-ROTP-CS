using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;

namespace Aoc.GameServer.Replay
{
    /// <summary>
    /// One V3 content block as a diff-ready record. The client's per-batch x64dbg
    /// records (ReadContentBlockPayload) carry the same per-block shape:
    ///   StartBit/ConsumedBits  <-> client batch pos / consumed
    ///   PayloadBits            <-> client numBits (the SIP payload size)
    ///   Type                   <-> header family ([01] actor-root vs [00] sub-object)
    /// The trailing fields tag the region the block belongs to (channel, bunch seq,
    /// global region index) so the diff can align per-index with the client's regions.
    /// PayloadHex (MSB-first, padded) is the raw payload bits the client payload-bytes
    /// diff (a future byte-level capture) would compare against.
    /// </summary>
    public readonly record struct V3BlockDumpRecord(
        int Index,
        ushort BunchSeq,
        int StartBit,
        int ConsumedBits,
        int PayloadBits,
        string Type,
        string PayloadHex,
        int Channel = 0,
        int ChSeq = 0,
        int RegionIndex = -1);

    /// <summary>
    /// Emulator-side content-block dump for the replay, comparable to the client capture
    /// in ClientLogs/x64dbg_TraceExecLogger.txt. The replay packets are first framed into
    /// per-channel bunches (<see cref="BunchFramingWalker"/>) and reassembled across packets
    /// (<see cref="PartialReassembler"/>), then each logical bunch content region is walked
    /// with ContentBlockReader and one CSV record is written per block, in the same global
    /// order the client parsed them.
    ///
    /// Env gates (repo AOC_SPAWN_* convention):
    ///   AOC_SPAWN_V3_DUMP        non-zero enables dumping
    ///   AOC_SPAWN_V3_DUMP_FILE   override replay dump path (default %TEMP%\aoc_v3_block_dump.csv)
    ///   AOC_SPAWN_V3_SPAWN_FILE  override PC-spawn dump path (default %TEMP%\aoc_v3_spawn_dump.csv)
    /// </summary>
    public static class V3BlockDump
    {
        public static bool Enabled => IsEnvFlag(Environment.GetEnvironmentVariable("AOC_SPAWN_V3_DUMP"));

        /// <summary>
        /// True when the dump is being produced for the offline replay diff (Phase 2f): the
        /// region index in each record must align with the client's actor-walk order, so
        /// ch0/1/2 (Control/Voice/DataStream) regions — which the client never RCP-walks — are
        /// filtered out by the reassembler. Live server-side dumps without the diff env keep
        /// unfiltered stream order (legacy behavior); FramingTraceAlignmentTests builds its own
        /// reassembler with the default off and is untouched either way.
        /// </summary>
        public static bool FilterNonActorChannels =>
            IsEnvFlag(Environment.GetEnvironmentVariable("AOC_SPAWN_V3_DIFF_REPLAY"))
            || IsEnvFlag(Environment.GetEnvironmentVariable("AOC_SPAWN_V3_DUMP"));

        public static string ReplayFilePath =>
            Environment.GetEnvironmentVariable("AOC_SPAWN_V3_DUMP_FILE")
            ?? ResolveRepoOutput("aoc_v3_block_dump.csv");

        public static string SpawnFilePath =>
            Environment.GetEnvironmentVariable("AOC_SPAWN_V3_SPAWN_FILE")
            ?? ResolveRepoOutput("aoc_v3_spawn_dump.csv");

        private static readonly object Gate = new();
        private static StreamWriter? _replay;
        private static StreamWriter? _spawn;
        private static int _index;
        private static PartialReassembler? _reassembler;
        private static ushort _currentPacketSeq;

        private static bool IsEnvFlag(string? s)
        {
            if (string.IsNullOrWhiteSpace(s)) return false;
            return s is "1" or "true" or "TRUE" or "on" or "ON";
        }

        /// <summary>
        /// Resolve dump output into the repo's Debugging/output directory so generated
        /// artifacts never land in %TEMP%. Anchors on the solution file (AOC-ROTP-CS.sln),
        /// walking up from the current directory then the assembly base directory; falls
        /// back to %TEMP% if the repo cannot be located.
        /// </summary>
        private static string ResolveRepoOutput(string fileName)
        {
            foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            {
                for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                {
                    if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                    {
                        string outDir = Path.Combine(d.FullName, "Debugging", "output");
                        Directory.CreateDirectory(outDir);
                        return Path.Combine(outDir, fileName);
                    }
                }
            }
            return Path.Combine(Path.GetTempPath(), fileName);
        }

        /// <summary>
        /// Walk a content-block region of one logical bunch with ContentBlockReader, emitting
        /// one record per block. Pure (no I/O) so it can be unit-tested against the fixture.
        /// The region is usually the extracted content of a reassembled bunch (regionStartBit
        /// 0 over a contiguous buffer), but arbitrary spans of a larger buffer are supported.
        /// </summary>
        /// <param name="bunchBits">The buffer holding the region's content bits.</param>
        /// <param name="regionStartBit">Bit offset where the content-block region begins.</param>
        /// <param name="regionBits">Number of bits in the content-block region.</param>
        /// <param name="startIndex">Global index prefix for the first record.</param>
        /// <param name="bunchSeq">The delivering packet's original sequence (informational cross-check).</param>
        /// <param name="channel">Channel the region belongs to (informational cross-check).</param>
        /// <param name="chSeq">The region's bunch sequence (informational cross-check).</param>
        /// <param name="regionIndex">Global monotonic region index (the diff alignment key).</param>
        /// <returns>The parsed records in stream order.</returns>
        public static List<V3BlockDumpRecord> WalkContentBlocks(
            byte[] bunchBits, int regionStartBit, int regionBits, int startIndex, ushort bunchSeq,
            int channel = 0, int chSeq = 0, int regionIndex = -1)
        {
            var records = new List<V3BlockDumpRecord>();
            var r = new Ue5BitReader(bunchBits, regionStartBit + regionBits);
            r.Position = regionStartBit;
            r.SetBunchEnd(regionStartBit + regionBits);

            int index = startIndex;
            while (true)
            {
                int posBefore = r.Position;
                ContentBlockReader.ContentBlock? block = ContentBlockReader.ReadBlock(ref r, capturePayload: true);
                if (block is null) break;
                var b = block.Value;

                // Guard 1 — a block with capturePayload on must have made progress or the
                // reader would hang. If the SIP payload size was garbage and ReadBitsToBytes
                // refused to allocate (empty bytes with PayloadBits > 0), the grammar has
                // diverged from the live client here — stop this region and keep what parsed.
                if (r.Position == posBefore) break;
                bool malformed = b.PayloadBits > 0 && b.PayloadBytes is { Length: 0 };
                if (malformed)
                {
                    records.Add(new V3BlockDumpRecord(
                        index++, bunchSeq, b.StartBit, b.ConsumedBits, b.PayloadBits,
                        $"{b.Type}:MALFORMED", "", channel, chSeq, regionIndex));
                    break;
                }

                records.Add(new V3BlockDumpRecord(
                    index++,
                    bunchSeq,
                    b.StartBit,
                    b.ConsumedBits,
                    b.PayloadBits,
                    b.Type.ToString(),
                    b.PayloadBytes is null ? "" : Convert.ToHexString(b.PayloadBytes),
                    channel,
                    chSeq,
                    regionIndex));
            }
            return records;
        }

        /// <summary>Write the replayed content blocks delivered by one packet to the replay dump.</summary>
        public static void WriteReplay(ReplayPacket rpkt)
        {
            if (!Enabled) return;
            EnsureReplayOpen();
            lock (Gate)
            {
                _reassembler ??= new PartialReassembler(OnRegion, filterNonActorChannels: FilterNonActorChannels);
                _currentPacketSeq = rpkt.OriginalSeq;
                foreach (BunchChunk chunk in BunchFramingWalker.FramePacket(rpkt))
                {
                    _reassembler.Feed(chunk, rpkt.Raw);
                }
            }
        }

        /// <summary>
        /// One logical content region completed (by a whole bunch or a final partial chunk).
        /// Walks the region content and appends its block records to the dump. Runs under
        /// <see cref="Gate"/> because Feed is called under it.
        /// </summary>
        private static void OnRegion(CompletedRegion region)
        {
            if (region.ContentBits < 2) return; // no blocks client-side; do not create a phantom region
            List<V3BlockDumpRecord> records = WalkContentBlocks(
                region.Content, 0, region.ContentBits, _index, _currentPacketSeq,
                region.Channel, region.ChSeq, region.RegionIndex);
            foreach (var rec in records) _replay!.WriteLine(Format(rec));
            _index += records.Count;
        }

        /// <summary>Record one synthetic PC-spawn V3 block to the separate spawn dump.</summary>
        public static void WriteSpawn(V3BlockDumpRecord rec)
        {
            if (!Enabled) return;
            EnsureSpawnOpen();
            lock (Gate) _spawn!.WriteLine(Format(rec));
        }

        /// <summary>Flush and close the replay dump (called at the end of the replay loop).</summary>
        public static void Close()
        {
            lock (Gate)
            {
                _reassembler?.AbandonAll();
                if (_reassembler is { DropCount: > 0 })
                {
                    _replay?.WriteLine($"# reassembly: completed={_reassembler.CompletedCount} dropped={_reassembler.DropCount}");
                }
                _replay?.Flush();
                _replay?.Close();
                _replay = null;
                _spawn?.Flush();
                _spawn?.Close();
                _spawn = null;
                _reassembler = null;
            }
        }

        /// <summary>
        /// Extract <paramref name="bitCount"/> bits starting at <paramref name="startBit"/>
        /// from the buffer and render them as an uppercase hex string (MSB-first, padded to a
        /// whole byte, bit 0 of the span -> bit 0 of the first byte). Used to give a generator
        /// block the same bytes ContentBlockReader would capture for it.
        /// </summary>
        public static string HexBits(ReadOnlySpan<byte> buf, int startBit, int bitCount)
        {
            if (bitCount <= 0) return "";
            byte[] bytes = new byte[(bitCount + 7) / 8];
            for (int i = 0; i < bitCount; i++)
            {
                int idx = startBit + i;
                int bit = (buf[idx >> 3] >> (idx & 7)) & 1;
                if (bit != 0) bytes[i >> 3] |= (byte)(1 << (i & 7));
            }
            return Convert.ToHexString(bytes);
        }

        private static void EnsureReplayOpen()
        {
            lock (Gate)
            {
                if (_replay is not null) return;
                _replay = new StreamWriter(ReplayFilePath, append: true) { AutoFlush = true };
                _replay.WriteLine($"# V3 content-block dump {DateTime.UtcNow:O}");
                _replay.WriteLine("# Index,BunchSeq,StartBit,ConsumedBits,PayloadBits,Type,PayloadHex,Channel,ChSeq,RegionIndex");
            }
        }

        private static void EnsureSpawnOpen()
        {
            lock (Gate)
            {
                if (_spawn is not null) return;
                _spawn = new StreamWriter(SpawnFilePath, append: true) { AutoFlush = true };
                _spawn.WriteLine($"# V3 PC-spawn content-block dump {DateTime.UtcNow:O}");
                _spawn.WriteLine("# Index,BunchSeq,StartBit,ConsumedBits,PayloadBits,Type,PayloadHex");
            }
        }

        private static string Format(V3BlockDumpRecord rec) =>
            $"{rec.Index},{rec.BunchSeq},{rec.StartBit},{rec.ConsumedBits},{rec.PayloadBits},{rec.Type},{rec.PayloadHex},{rec.Channel},{rec.ChSeq},{rec.RegionIndex}";
    }
}