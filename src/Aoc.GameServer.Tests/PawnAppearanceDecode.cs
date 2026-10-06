// Phase A of P2 player completeness (2026-10-04, plan-approved): locate the genuine capture's
// Character Appearance sub-object payload and decode its interior so the pawn emitter can carry
// capture-derived VALUES (Option-2: no captured bytes in emitters; the decoded VALUES become the
// emitter's synthetic tables). Report -> Debugging/output/p2_appearance_decode.txt. Never
// hard-fails on decode surprises; the census is the ground truth for the Phase-B emitter constants.
//
// Capture archaeology is deliberately re-derived here (never trusted): the 2026-08-10 ch19+offsets
// ground truth came from a capture no longer in the workspace, and the 2026-09-01 "ch114 pawn
// open" identification is PROVEN WRONG (ch114 ChSeq 954 = the terrain cell open, decoded 2026-10-04
// in Ch114OpenDecode). This pass walks EVERY channel's reassembled regions with the production
// reader stack (PartialReassembler + ContentBlockReader) and censuses every large stably-named
// sub-object payload, so the appearance's location falls out of evidence rather than memory.
//
// SDK-derived prior (SDK/GameSystemsPlugin_classes.hpp:17811): CharacterAppearanceComponent
// = UBaseModularAppearanceComponent : UAoCActorComponent; UAoCActorComponent adds no net props, so
// the RepLayout = 4 net properties: AppearanceIDs (TArray<FAppearanceId>), SharedAppearanceInfoId,
// CharacterCustomization (FCharacterCustomizationSaveData — the big one: packed scalars +
// DecalData/DecalBlendGroups TArrays), bForceHideHeldItems (1 bit).

using Aoc.GameServer.Replay;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class PawnAppearanceDecode(ITestOutputHelper output)
    {
        private static readonly string FixturePath =
            Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");

        // CharacterAppearanceComponent's net-prop count (the RepLayout property bound source).
        internal const int AppearanceNetPropCount = 4;

        /// <summary>The candidate window: a CharacterCustomization-sized payload (~176B packed
        /// scalars + the DecalData/DecalBlendGroups TArrays ≈ 31k bits for ~90 decals).</summary>
        internal const int MinCandidateBits = 6000;
        internal const int MaxCandidateBits = 60000;

        private sealed record StablyCandidate(
            int Channel, int ChSeq, int RegionIndex, int BlockIndex,
            ContentBlockReader.NetworkGuid Guid, int PayloadBits, byte[] Payload);

        /// <summary>
        /// One full-replay pass: PartialReassembler over ALL channels (no filter — the
        /// appearance's location is unknown), each completed region walked with the production
        /// ContentBlockReader. Censuses every stably-named sub-object payload > 512 bits by
        /// channel, then decodes each candidate in the CharacterCustomization-sized window:
        /// the §2.6 nested-prelude check (sub_44E55B0 pair walk), the property stream
        /// ([bounded handle][SIP payloadBits][value]) with the SDK-derived max attempts, and
        /// the FCharacterCustomizationSaveData-shaped parse of the big value with exact-end
        /// validation. Report -> Debugging/output/p2_appearance_decode.txt.
        /// </summary>
        [Fact]
        public void Census_And_Decode_Appearance()
        {
            Assert.True(File.Exists(FixturePath));
            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);

            var lines = new List<string>();
            var candidates = new List<StablyCandidate>();
            var blockTypeCounts = new SortedDictionary<string, int>();
            var stablyBigByChannel = new SortedDictionary<int, int>();
            var regionsByChannel = new SortedDictionary<int, int>();
            var bigStablyLines = new List<string>();
            var bigOtherLines = new List<string>();
            int regionsTotal = 0;
            int blocksTotal = 0;

            void OnRegion(CompletedRegion region)
            {
                regionsTotal++;
                regionsByChannel[region.Channel] = regionsByChannel.GetValueOrDefault(region.Channel) + 1;

                var reader = new Ue5BitReader(region.Content, region.ContentBits);
                reader.SetBunchEnd(region.ContentBits);
                int blockIdx = 0;
                while (reader.RemainingBunchBits > 1 && blockIdx < 128)
                {
                    ContentBlockReader.ContentBlock? blk;
                    try
                    {
                        blk = ContentBlockReader.ReadBlock(ref reader, capturePayload: true, channel: region.Channel);
                    }
                    catch
                    {
                        break;
                    }
                    if (blk is null) { break; }
                    int thisIdx = blockIdx++;
                    blocksTotal++;
                    var b = blk.Value;
                    blockTypeCounts[b.Type.ToString()] = blockTypeCounts.GetValueOrDefault(b.Type.ToString()) + 1;

                    if (b.Type == ContentBlockReader.BlockType.StablyNamedSubObject && b.PayloadBits > 512)
                    {
                        stablyBigByChannel[region.Channel] = stablyBigByChannel.GetValueOrDefault(region.Channel) + 1;
                        int byteLen = b.PayloadBytes?.Length ?? 0;
                        if (bigStablyLines.Count < 120)
                        {
                            bigStablyLines.Add(
                                $"ch={region.Channel} chSeq={region.ChSeq} region#{region.RegionIndex} blk{thisIdx} " +
                                $"guid=[obj 0x{b.SubGuid.ObjectId:X} sid={b.SubGuid.ServerId} rnd={b.SubGuid.Randomizer}] " +
                                $"payload={b.PayloadBits}b bytes={byteLen}");
                        }
                        if (b.PayloadBits is >= MinCandidateBits and <= MaxCandidateBits &&
                            byteLen > 0 && candidates.Count < 8)
                        {
                            candidates.Add(new StablyCandidate(region.Channel, region.ChSeq, region.RegionIndex,
                                thisIdx, b.SubGuid, b.PayloadBits, b.PayloadBytes!));
                        }
                    }
                    else if (b.PayloadBits > 8192 && bigOtherLines.Count < 40)
                    {
                        // Large non-stably payloads (or garbage SIPs — bytes empty = misparse marker).
                        bigOtherLines.Add(
                            $"ch={region.Channel} chSeq={region.ChSeq} region#{region.RegionIndex} blk{thisIdx} " +
                            $"{b.Type} payload={b.PayloadBits}b bytes={b.PayloadBytes?.Length ?? 0}");
                    }
                }
            }

            var reassembler = new PartialReassembler(OnRegion);
            for (int i = 0; i < replay!.Packets.Count; i++)
            {
                ReplayPacket pkt = replay.Packets[i];
                if (pkt.BunchBits == 0) { continue; }
                foreach (BunchChunk chunk in BunchFramingWalker.FramePacket(pkt))
                {
                    reassembler.Feed(chunk, pkt.Raw);
                }
            }
            reassembler.AbandonAll();

            lines.Add("=== full-replay census (all channels, reassembled regions) ===");
            lines.Add($"packets: {replay.Packets.Count}, regions: {regionsTotal}, blocks: {blocksTotal}, " +
                      $"half-open chains dropped: {reassembler.DropCount}");
            lines.Add("--- regions by channel (top 20) ---");
            foreach ((int ch, int n) in regionsByChannel.OrderByDescending(kv => kv.Value).Take(20))
            {
                lines.Add($"  ch={ch}: {n} regions");
            }
            lines.Add("--- block types ---");
            foreach ((string t, int n) in blockTypeCounts.OrderByDescending(kv => kv.Value))
            {
                lines.Add($"  {t}: {n}");
            }
            lines.Add("--- stably-named payloads > 512 bits by channel ---");
            foreach ((int ch, int n) in stablyBigByChannel)
            {
                lines.Add($"  ch={ch}: {n}");
            }
            lines.Add("--- stably-named payloads > 512 bits (up to 120) ---");
            foreach (string s in bigStablyLines) { lines.Add("  " + s); }
            lines.Add("--- non-stably payloads > 8192 bits (up to 40) ---");
            foreach (string s in bigOtherLines) { lines.Add("  " + s); }
            lines.Add(string.Empty);

            lines.Add($"=== candidates in [{MinCandidateBits}, {MaxCandidateBits}] bits: {candidates.Count} ===");
            foreach (StablyCandidate cand in candidates)
            {
                lines.Add(string.Empty);
                DecodeStablyPayload(cand, lines);
            }

            string outPath = RepoOutputPath("p2_appearance_decode.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
            File.WriteAllLines(outPath, lines);
            foreach (string line in lines.Take(60))
            {
                output.WriteLine(line);
            }
        }

        /// <summary>
        /// Decode one candidate payload's interior. Order (derive, never enumerate):
        /// 1. the §2.6 nested-prelude check — the sub_44E55B0 pair walk [SIP handle][SIP subLen]
        ///    [skip subLen], terminating on handle 0; a failed first read = plain property stream.
        /// 2. the property stream [bounded handle][SIP payloadBits][value] with the two SDK-derived
        ///    max attempts (4 = the net-prop bound, 5 = the reader convention); structural
        ///    validation = the walk ends exactly at the payload end.
        /// 3. the FCharacterCustomizationSaveData-shaped parse of the big value with exact-end
        ///    validation (packed scalars + DecalData + DecalBlendGroups TArrays).
        /// </summary>
        private static void DecodeStablyPayload(StablyCandidate cand, List<string> lines)
        {
            lines.Add($"=== candidate ch={cand.Channel} chSeq={cand.ChSeq} region#{cand.RegionIndex} " +
                      $"blk{cand.BlockIndex} guid=[obj 0x{cand.Guid.ObjectId:X} sid={cand.Guid.ServerId} " +
                      $"rnd={cand.Guid.Randomizer}] payload={cand.PayloadBits}b ===");
            byte[] payload = cand.Payload;
            int totalBits = Math.Min(cand.PayloadBits, payload.Length * 8);

            // 1. The nested-prelude pair walk (sub_44E55B0, ReplicationGrammar §2.6).
            var r = new Ue5BitReader(payload, payload.Length * 8);
            r.SetBunchEnd(payload.Length * 8);
            int preludeEnd = 0;
            var pairs = new List<string>();
            bool preludeOk = false;
            while (r.Position < totalBits - 2 && pairs.Count < 64)
            {
                var snap = r.Save();
                ulong? h = r.ReadSip();
                if (h is null) { r.Restore(snap); break; }
                if (h == 0)
                {
                    // Empty changelist terminator — the property stream follows.
                    preludeEnd = r.Position;
                    pairs.Add($"[0 @bit{snap.Pos}]");
                    preludeOk = true;
                    break;
                }
                ulong? subLen = r.ReadSip();
                if (subLen is null || r.Position + (long)subLen.Value > totalBits)
                {
                    // Not a valid prelude pair — the payload is a plain property stream.
                    r.Restore(snap);
                    break;
                }
                r.ReadBits((int)subLen.Value);
                pairs.Add($"[h={h} subLen={subLen} @bit{snap.Pos}]");
                preludeEnd = r.Position;
                preludeOk = true;
            }
            lines.Add($"  prelude: {(preludeOk ? $"PRESENT, {pairs.Count} pairs, ends at bit{preludeEnd}" : "not detected (plain property stream from bit 0)")}");
            foreach (string p in pairs.Take(12)) { lines.Add("    " + p); }

            // 2. The property stream with the SDK-derived max attempts.
            foreach (int max in new[] { AppearanceNetPropCount, AppearanceNetPropCount + 1 })
            {
                var pr = new Ue5BitReader(payload, payload.Length * 8);
                pr.SetBunchEnd(payload.Length * 8);
                pr.Position = preludeEnd;
                var entries = new List<string>();
                int consumed = preludeEnd;
                bool exactEnd = false;
                while (pr.Position < totalBits - 1 && entries.Count < 32)
                {
                    int posBefore = pr.Position;
                    uint handle = pr.ReadSerializeInt((uint)max);
                    if (pr.Overflowed || handle >= (uint)max) { break; }
                    ulong? payloadSip = pr.ReadSip();
                    if (payloadSip is null) { break; }
                    int valueBits = (int)payloadSip.Value;
                    if (valueBits < 0 || valueBits > pr.RemainingBits) { break; }
                    string head = HexAt(payload, pr.Position, Math.Min(valueBits, 256));
                    entries.Add($"h={handle} payload={valueBits}b @bit{posBefore} head={head}");
                    pr.ReadBits(valueBits);
                    consumed = pr.Position;
                }
                exactEnd = consumed >= totalBits - 8;
                lines.Add($"  property walk max={max}: {entries.Count} entries, consumed={consumed}/{totalBits} " +
                          $"({(exactEnd ? "EXACT END" : "not exact")})");
                foreach (string e in entries) { lines.Add("    " + e); }
            }

            // 3. The FCharacterCustomizationSaveData-shaped parse of the big value.
            // The big entry = the property whose payloadBits > 8000; its value start = from the
            // max-4 walk's entry list when present.
            var bigEntries = new List<(int Handle, int ValueBits, int ValueStart)>();
            {
                var pr = new Ue5BitReader(payload, payload.Length * 8);
                pr.SetBunchEnd(payload.Length * 8);
                pr.Position = preludeEnd;
                while (pr.Position < totalBits - 1 && bigEntries.Count < 32)
                {
                    uint handle = pr.ReadSerializeInt((uint)AppearanceNetPropCount);
                    if (pr.Overflowed || handle >= (uint)AppearanceNetPropCount) { break; }
                    ulong? payloadSip = pr.ReadSip();
                    if (payloadSip is null) { break; }
                    int valueBits = (int)payloadSip.Value;
                    if (valueBits < 0 || valueBits > pr.RemainingBits) { break; }
                    bigEntries.Add(((int)handle, valueBits, pr.Position));
                    pr.ReadBits(valueBits);
                }
            }
            (int handle, int valueBits, int valueStart)? big = bigEntries.FirstOrDefault(e => e.ValueBits > 8000);
            if (big is null)
            {
                lines.Add("  customization parse: no big value (>8000b) in the max-4 walk — skipped");
                return;
            }
            ParseCustomization(payload, big.Value.valueStart, big.Value.valueBits, big.Value.handle, lines);
        }

        /// <summary>
        /// Parse a value as FCharacterCustomizationSaveData's wire form: the packed scalars in
        /// SDK declaration order, then DecalData [u32 count][N × 41B], then DecalBlendGroups
        /// [u32 count][M × 24B]. Exact-end validation decides.
        /// </summary>
        private static void ParseCustomization(byte[] payload, int startBit, int valueBits, int handle, List<string> lines)
        {
            var r = new Ue5BitReader(payload, payload.Length * 8);
            r.SetBunchEnd(payload.Length * 8);
            r.Position = startBit;
            int end = startBit + valueBits;
            try
            {
                long presetGuid = (long)r.ReadBits(64);
                int randomSeed = (int)r.ReadBits(32);
                float skinHue = ReadFloat(r);
                float skinPigment = ReadFloat(r);
                float nd01 = ReadFloat(r);
                float nd02 = ReadFloat(r);
                int skinSet = (int)r.ReadBits(32);
                long eyeColor = (long)r.ReadBits(64);
                long eyeShape = (long)r.ReadBits(64);
                long scleraShape = (long)r.ReadBits(64);
                long eyebrows = (long)r.ReadBits(64);
                long headHair = (long)r.ReadBits(64);
                long headHairRoot = (long)r.ReadBits(64);
                long headHairTip = (long)r.ReadBits(64);
                float hairLength = ReadFloat(r);
                float hairContrast = ReadFloat(r);
                float hairGradient = ReadFloat(r);
                long fhLip = (long)r.ReadBits(64);
                long fhChin = (long)r.ReadBits(64);
                long fhCheek = (long)r.ReadBits(64);
                float fhLipLen = ReadFloat(r);
                float fhChinLen = ReadFloat(r);
                float fhCheekLen = ReadFloat(r);
                float eyelashLen = ReadFloat(r);
                long fhRoot = (long)r.ReadBits(64);
                long fhTip = (long)r.ReadBits(64);
                float fhContrast = ReadFloat(r);
                float fhGradient = ReadFloat(r);
                long nailColor = (long)r.ReadBits(64);
                float nailOpacity = ReadFloat(r);
                int scalarsEnd = r.Position - startBit;

                uint decalCount = r.ReadUInt32();
                var decals = new List<string>();
                for (uint i = 0; i < decalCount && r.Position + 41 * 8 <= end; i++)
                {
                    long guid = (long)r.ReadBits(64);
                    float strength = ReadFloat(r);
                    float scaleU = ReadFloat(r);
                    float scaleV = ReadFloat(r);
                    int slotIndex = (int)r.ReadBits(8);
                    long mergeBase = (long)r.ReadBits(64);
                    float offU = ReadFloat(r);
                    float offV = ReadFloat(r);
                    float angle = ReadFloat(r);
                    if (decals.Count < 6)
                    {
                        decals.Add($"[{i}] guid=0x{guid:X} strength={strength:0.###} scale=({scaleU:0.###},{scaleV:0.###}) " +
                                   $"slot={slotIndex} merge=0x{mergeBase:X} off=({offU:0.###},{offV:0.###}) angle={angle:0.###}");
                    }
                }
                uint blendCount = r.ReadUInt32();
                var blends = new List<string>();
                for (uint i = 0; i < blendCount && r.Position + 24 * 8 <= end; i++)
                {
                    long decalGuid = (long)r.ReadBits(64);
                    long colorGuid = (long)r.ReadBits(64);
                    float intensity = ReadFloat(r);
                    r.ReadBits(32); // pad
                    if (blends.Count < 4)
                    {
                        blends.Add($"[{i}] decal=0x{decalGuid:X} color=0x{colorGuid:X} intensity={intensity:0.###}");
                    }
                }
                int consumedTotal = r.Position - startBit;
                bool exact = consumedTotal >= valueBits - 8 && consumedTotal <= valueBits;
                lines.Add($"  customization parse (h={handle}, {valueBits}b @bit{startBit}): " +
                          $"{(exact ? "EXACT END" : $"consumed={consumedTotal} vs {valueBits} — MISMATCH")}");
                lines.Add($"    scalars: preset=0x{presetGuid:X} seed={randomSeed} skinHue={skinHue:0.###} " +
                          $"pigment={skinPigment:0.###} nd=({nd01:0.###},{nd02:0.###}) skinSet={skinSet}");
                lines.Add($"    eyes: color=0x{eyeColor:X} shape=0x{eyeShape:X} sclera=0x{scleraShape:X} " +
                          $"brows=0x{eyebrows:X} lashLen={eyelashLen:0.###}");
                lines.Add($"    hair: head=0x{headHair:X} root=0x{headHairRoot:X} tip=0x{headHairTip:X} " +
                          $"len={hairLength:0.###} contrast={hairContrast:0.###} gradient={hairGradient:0.###}");
                lines.Add($"    facial: lip=0x{fhLip:X} chin=0x{fhChin:X} cheek=0x{fhCheek:X} " +
                          $"lens=({fhLipLen:0.###},{fhChinLen:0.###},{fhCheekLen:0.###}) root=0x{fhRoot:X} tip=0x{fhTip:X} " +
                          $"contrast={fhContrast:0.###} gradient={fhGradient:0.###}");
                lines.Add($"    nails: color=0x{nailColor:X} opacity={nailOpacity:0.###}");
                lines.Add($"    decalData: count={decalCount} ({scalarsEnd}b scalars; " +
                          $"{(r.Position - startBit)}b after arrays vs {valueBits}b)");
                foreach (string d in decals) { lines.Add("      " + d); }
                lines.Add($"    decalBlendGroups: count={blendCount}");
                foreach (string bl in blends) { lines.Add("      " + bl); }
            }
            catch (Exception ex)
            {
                lines.Add($"  customization parse FAILED at bit{r.Position} (start={startBit}, {valueBits}b): {ex.Message}");
            }
        }

        /// <summary>Read 32 bits as an IEEE754 float (LSB-first wire order = little-endian bytes).</summary>
        private static float ReadFloat(Ue5BitReader r)
        {
            uint bits = (uint)r.ReadBits(32);
            return BitConverter.UInt32BitsToSingle(bits);
        }

        private static string HexAt(byte[] payload, int startBit, int bitCount)
        {
            int byteLen = (bitCount + 7) / 8;
            var bytes = new byte[byteLen];
            for (int i = 0; i < bitCount && (startBit + i) < payload.Length * 8; i++)
            {
                if (((payload[(startBit + i) >> 3] >> ((startBit + i) & 7)) & 1) != 0)
                {
                    bytes[i >> 3] |= (byte)(1 << (i & 7));
                }
            }
            return Convert.ToHexString(bytes, 0, Math.Min(bytes.Length, 32)).ToLowerInvariant();
        }

        /// <summary>
        /// Focused follow-up (2026-10-04, after the census): the census found the real large
        /// stably-named payloads but the interior decodes failed to validate. This pass captures
        /// every candidate payload and reports the RAW structure evidence: the payload's first
        /// bytes as hex, the §2.6 prelude walk, the property walk from bit 0 AND from the prelude
        /// end, and a byte-aligned FString locator ([u32 len][printable ASCII len-1 + NUL]) whose
        /// hit positions reveal where the property values sit. Also dumps the ch19 candidate
        /// region's full block walk with the client's true 128-bit GUID reads
        /// (forceUnconditionalGuid) and its partial-chain fragments. Never hard-fails.
        /// </summary>
        [Fact]
        public void Dump_Appearance_Structure_Evidence()
        {
            Assert.True(File.Exists(FixturePath));
            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);

            var lines = new List<string>();
            var candidates = new List<StablyCandidate>();
            var regionChunks = new Dictionary<int, List<string>>(); // regionIndex -> fragment descriptions
            var regionBlockWalks = new Dictionary<int, List<string>>(); // regionIndex -> full block walk lines

            void OnRegion(CompletedRegion region)
            {
                var reader = new Ue5BitReader(region.Content, region.ContentBits);
                reader.SetBunchEnd(region.ContentBits);
                int blockIdx = 0;
                bool wantFullWalk = region.Channel == 19 && region.ChSeq == 955;
                var walkLines = wantFullWalk ? new List<string>() : null;
                while (reader.RemainingBunchBits > 1 && blockIdx < 128)
                {
                    ContentBlockReader.ContentBlock? blk;
                    try
                    {
                        blk = ContentBlockReader.ReadBlock(ref reader, capturePayload: true, channel: region.Channel,
                            forceUnconditionalGuid: wantFullWalk);
                    }
                    catch
                    {
                        break;
                    }
                    if (blk is null) { break; }
                    int thisIdx = blockIdx++;
                    var b = blk.Value;
                    if (walkLines is not null)
                    {
                        walkLines.Add(
                            $"blk{thisIdx} @bit{b.StartBit} type={b.Type} stably={b.StablyNamed} " +
                            $"guid=[obj 0x{b.SubGuid.ObjectId:X} sid={b.SubGuid.ServerId} rnd={b.SubGuid.Randomizer}] " +
                            $"payload={b.PayloadBits}b bytes={b.PayloadBytes?.Length ?? 0} consumed={b.ConsumedBits}");
                    }
                    if (b.Type == ContentBlockReader.BlockType.StablyNamedSubObject &&
                        b.PayloadBits is >= MinCandidateBits and <= MaxCandidateBits &&
                        (b.PayloadBytes?.Length ?? 0) > 0 && candidates.Count < 8)
                    {
                        candidates.Add(new StablyCandidate(region.Channel, region.ChSeq, region.RegionIndex,
                            thisIdx, b.SubGuid, b.PayloadBits, b.PayloadBytes!));
                    }
                }
                if (walkLines is not null)
                {
                    regionBlockWalks[region.RegionIndex] = walkLines;
                }
            }

            var reassembler = new PartialReassembler(OnRegion);
            for (int i = 0; i < replay!.Packets.Count; i++)
            {
                ReplayPacket pkt = replay.Packets[i];
                if (pkt.BunchBits == 0) { continue; }
                foreach (BunchChunk chunk in BunchFramingWalker.FramePacket(pkt))
                {
                    reassembler.Feed(chunk, pkt.Raw);
                }
            }
            reassembler.AbandonAll();

            foreach (StablyCandidate cand in candidates)
            {
                lines.Add(string.Empty);
                lines.Add($"=== candidate ch={cand.Channel} chSeq={cand.ChSeq} region#{cand.RegionIndex} " +
                          $"blk{cand.BlockIndex} guid=[obj 0x{cand.Guid.ObjectId:X} sid={cand.Guid.ServerId} " +
                          $"rnd={cand.Guid.Randomizer}] payload={cand.PayloadBits}b ({cand.Payload.Length}B) ===");
                byte[] payload = cand.Payload;
                int totalBits = Math.Min(cand.PayloadBits, payload.Length * 8);

                // (a) The first 256 bits as hex (the raw structure evidence).
                lines.Add($"  head[0..256b): {HexAt(payload, 0, Math.Min(256, totalBits))}");

                // (b) The prelude walk from bit 0.
                var r = new Ue5BitReader(payload, payload.Length * 8);
                r.SetBunchEnd(payload.Length * 8);
                (int end, int pairs, bool present) = WalkPrelude(r, totalBits);
                lines.Add($"  prelude: {(present ? $"PRESENT {pairs} pairs, ends at bit{end}" : "not detected")}");

                // (c) The property walks: from bit 0 and from the prelude end (max = the
                // SDK-derived net-prop bound and the reader convention).
                foreach ((int start, string label) in new[] { (0, "from bit0"), (end, "from preludeEnd") })
                {
                    foreach (int max in new[] { AppearanceNetPropCount, AppearanceNetPropCount + 1 })
                    {
                        var pr = new Ue5BitReader(payload, payload.Length * 8);
                        pr.SetBunchEnd(payload.Length * 8);
                        pr.Position = start;
                        var entries = new List<string>();
                        int consumed = start;
                        while (pr.Position < totalBits - 1 && entries.Count < 32)
                        {
                            int posBefore = pr.Position;
                            uint handle = pr.ReadSerializeInt((uint)max);
                            if (pr.Overflowed || handle >= (uint)max) { break; }
                            ulong? payloadSip = pr.ReadSip();
                            if (payloadSip is null) { break; }
                            int valueBits = (int)payloadSip.Value;
                            if (valueBits < 0 || valueBits > pr.RemainingBits) { break; }
                            entries.Add($"h={handle} pb={valueBits} @bit{posBefore} head={HexAt(payload, pr.Position, Math.Min(valueBits, 64))}");
                            pr.ReadBits(valueBits);
                            consumed = pr.Position;
                        }
                        lines.Add($"  walk {label} max={max}: {entries.Count} entries, consumed={consumed}/{totalBits}");
                        foreach (string e in entries) { lines.Add("    " + e); }
                    }
                }

                // (d) The byte-aligned FString locator: [u32 len in 4..64][printable len-1 + NUL].
                var fstrings = FindFStrings(payload, totalBits);
                lines.Add($"  FString locator: {fstrings.Count} hits");
                foreach (string f in fstrings.Take(30)) { lines.Add("    " + f); }
            }

            if (regionBlockWalks.TryGetValue(49, out var ch49))
            {
                lines.Add(string.Empty);
                lines.Add("=== ch19 chSeq955 region#49 full block walk (128-bit GUIDs) ===");
                foreach (string w in ch49) { lines.Add("  " + w); }
            }

            string outPath = RepoOutputPath("p2_appearance_structure.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
            File.WriteAllLines(outPath, lines);
            foreach (string line in lines.Take(60))
            {
                output.WriteLine(line);
            }
        }

        /// <summary>Walk the §2.6 nested prelude: [SIP handle][SIP subLen][skip subLen] pairs,
        /// terminating on handle 0. Returns (end bit, pair count, present).</summary>
        private static (int End, int Pairs, bool Present) WalkPrelude(Ue5BitReader r, int totalBits)
        {
            int pairs = 0;
            while (r.Position < totalBits - 2 && pairs < 64)
            {
                var snap = r.Save();
                ulong? h = r.ReadSip();
                if (h is null) { r.Restore(snap); return (0, pairs, false); }
                if (h == 0) { return (r.Position, pairs + 1, true); }
                ulong? subLen = r.ReadSip();
                if (subLen is null || r.Position + (long)subLen.Value > totalBits)
                {
                    r.Restore(snap);
                    return (0, pairs, false);
                }
                r.ReadBits((int)subLen.Value);
                pairs++;
            }
            return (0, pairs, false);
        }

        /// <summary>
        /// Scan the payload for byte-aligned FString shapes: a u32 length in [4, 64] at byte
        /// offset B, followed by (len-1) printable ASCII bytes and a NUL. Reports the hit
        /// offsets + the strings — the positions reveal where property values sit.
        /// </summary>
        private static List<string> FindFStrings(byte[] payload, int totalBits)
        {
            var hits = new List<string>();
            int byteLen = totalBits / 8;
            for (int b = 0; b + 4 <= byteLen && hits.Count < 60; b++)
            {
                uint len = payload[b] | ((uint)payload[b + 1] << 8) | ((uint)payload[b + 2] << 16) | ((uint)payload[b + 3] << 24);
                // The FString wire form: [u32 save_num INCLUDING NUL][data at b+4 .. b+4+len).
                if (len is < 4 or > 64 || b + 4 + (int)len > byteLen) { continue; }
                bool printable = true;
                for (int i = 0; i < (int)len - 1; i++)
                {
                    char c = (char)payload[b + 4 + i];
                    if (c is < (char)0x20 or > (char)0x7E) { printable = false; break; }
                }
                if (!printable || payload[b + 4 + (int)len - 1] != 0) { continue; }
                string s = System.Text.Encoding.ASCII.GetString(payload, b + 4, (int)len - 1);
                hits.Add($"@byte{b} (bit{b * 8}) len={len} \"{s}\"");
            }
            return hits;
        }

        /// <summary>
        /// Decisive follow-up (2026-10-04): the ch19 candidate (region#49 blk2, 1987 bytes) is
        /// the strongest appearance-payload candidate but its interior decode never validated.
        /// This pass dumps the RAW evidence: the ch19 chSeq-955 chain's fragments, the region's
        /// total bits, blk2's full payload hex with a column view (u32/i64/float per dword),
        /// and the FString locator over the whole region content (not just the payload).
        /// Never hard-fails.
        /// </summary>
        [Fact]
        public void Dump_Ch19_Chain_And_Payload()
        {
            Assert.True(File.Exists(FixturePath));
            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);

            var lines = new List<string>();

            // 1. The ch19 chSeq-955 partial chain's fragments (packet order).
            lines.Add("=== ch19 chunks around chSeq 955 ===");
            var ch19Chunks = new List<(int Pkt, BunchChunk Chunk)>();
            for (int i = 0; i < replay!.Packets.Count; i++)
            {
                ReplayPacket pkt = replay.Packets[i];
                if (pkt.BunchBits == 0) { continue; }
                foreach (BunchChunk chunk in BunchFramingWalker.FramePacket(pkt))
                {
                    if (chunk.Channel == 19) { ch19Chunks.Add((i, chunk)); }
                }
            }
            int first955 = ch19Chunks.FindIndex(c => c.Chunk.ChSeq >= 950 && c.Chunk.ChSeq <= 960);
            foreach ((int pkt, BunchChunk chunk) in ch19Chunks.Skip(Math.Max(0, first955 - 2)).Take(24))
            {
                lines.Add($"  pkt#{pkt} chSeq={chunk.ChSeq} bits={chunk.ContentBitCount} " +
                          $"kind={chunk.Kind} rel={chunk.IsReliable} open={chunk.IsOpen} " +
                          $"init={chunk.PartialInitial} final={chunk.PartialFinal} shift={chunk.ContentShift}");
            }

            // 2. Reassemble the chain (the reassembler's merge model) and report the region.
            byte[]? regionContent = null;
            int regionBits = 0;
            var reassembler = new PartialReassembler(region =>
            {
                if (region.Channel == 19 && region.ChSeq >= 950 && region.ChSeq <= 960 && regionContent is null)
                {
                    regionContent = region.Content;
                    regionBits = region.ContentBits;
                }
            });
            foreach (ReplayPacket pkt in replay.Packets)
            {
                if (pkt.BunchBits == 0) { continue; }
                foreach (BunchChunk chunk in BunchFramingWalker.FramePacket(pkt))
                {
                    reassembler.Feed(chunk, pkt.Raw);
                }
            }
            reassembler.AbandonAll();
            lines.Add($"=== region: {(regionContent is null ? "NOT REASSEMBLED" : $"{regionBits} bits ({regionContent.Length}B)")} ===");
            if (regionContent is null)
            {
                WriteReport(lines, "p2_appearance_ch19.txt");
                return;
            }

            // 3. The default-model block walk of the region (all blocks, start bits, sizes).
            lines.Add("=== region block walk (default SubGuid model) ===");
            var reader = new Ue5BitReader(regionContent, regionBits);
            reader.SetBunchEnd(regionBits);
            int blockIdx = 0;
            while (reader.RemainingBunchBits > 1 && blockIdx < 64)
            {
                ContentBlockReader.ContentBlock? blk;
                try { blk = ContentBlockReader.ReadBlock(ref reader, capturePayload: true, channel: 19); }
                catch { break; }
                if (blk is null) { break; }
                int thisIdx = blockIdx++;
                var b = blk.Value;
                lines.Add($"  blk{thisIdx} @bit{b.StartBit} type={b.Type} stably={b.StablyNamed} " +
                          $"guid=[obj 0x{b.SubGuid.ObjectId:X} sid={b.SubGuid.ServerId} rnd={b.SubGuid.Randomizer}] " +
                          $"payload={b.PayloadBits}b bytes={b.PayloadBytes?.Length ?? 0}");

                // Dump the payload hex of every block with > 200 captured bytes.
                if ((b.PayloadBytes?.Length ?? 0) > 200 && lines.Count < 400)
                {
                    byte[] pb = b.PayloadBytes!;
                    lines.Add($"    payload hex ({pb.Length}B): {Convert.ToHexString(pb, 0, Math.Min(pb.Length, 512)).ToLowerInvariant()}");
                }
            }

            // 4. The FString locator over the whole region content.
            var fstrings = FindFStrings(regionContent, regionBits);
            lines.Add($"=== FString locator over the region: {fstrings.Count} hits ===");
            foreach (string f in fstrings.Take(40)) { lines.Add("  " + f); }

            WriteReport(lines, "p2_appearance_ch19.txt");
        }

        private void WriteReport(List<string> lines, string fileName)
        {
            string outPath = RepoOutputPath(fileName);
            Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
            File.WriteAllLines(outPath, lines);
            foreach (string line in lines.Take(50))
            {
                output.WriteLine(line);
            }
        }

        /// <summary>
        /// Comprehensive morph census (2026-10-04): the region#49 walk desyncs mid-stream, so
        /// morphs hide in the walk's gaps and the neighboring ch19 chains. This pass reassembles
        /// EVERY ch19 chain in the chSeq-955..978 window, walks each with the production reader,
        /// parses the morph entries ([u32 len][name+NUL][floats...]) from every captured payload,
        /// and additionally scans each region's raw bits at every bit offset for the FString
        /// pattern (the payloads are carved at arbitrary bit offsets, so a byte-aligned scan of
        /// the region misses most). Reports the full name → value table. Never hard-fails.
        /// </summary>
        [Fact]
        public void Parse_Morph_Entries()
        {
            Assert.True(File.Exists(FixturePath));
            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);

            var lines = new List<string>();

            // Reassemble EVERY ch19 region in the window (the appearance data spans chains).
            var regions = new List<(int ChSeq, byte[] Content, int Bits)>();
            var reassembler = new PartialReassembler(region =>
            {
                if (region.Channel == 19 && region.ChSeq >= 950 && region.ChSeq <= 980)
                {
                    regions.Add((region.ChSeq, region.Content, region.ContentBits));
                }
            });
            foreach (ReplayPacket pkt in replay.Packets)
            {
                if (pkt.BunchBits == 0) { continue; }
                foreach (BunchChunk chunk in BunchFramingWalker.FramePacket(pkt))
                {
                    reassembler.Feed(chunk, pkt.Raw);
                }
            }
            reassembler.AbandonAll();
            lines.Add($"ch19 regions in [950, 980]: {regions.Count} — " +
                      string.Join(", ", regions.Select(r => $"chSeq={r.ChSeq} ({r.Bits}b)")));

            var allMorphs = new List<string>();
            foreach ((int chSeq, byte[] content, int bits) in regions)
            {
                lines.Add($"=== region chSeq={chSeq} ({bits}b) ===");

                // Walk the region's blocks; parse the morph entries in every payload with bytes.
                var reader = new Ue5BitReader(content, bits);
                reader.SetBunchEnd(bits);
                int blockIdx = 0;
                int regionMorphs = 0;
                while (reader.RemainingBunchBits > 1 && blockIdx < 64)
                {
                    ContentBlockReader.ContentBlock? blk;
                    try { blk = ContentBlockReader.ReadBlock(ref reader, capturePayload: true, channel: 19); }
                    catch { break; }
                    if (blk is null) { break; }
                    int thisIdx = blockIdx++;
                    var b = blk.Value;
                    byte[]? pb = b.PayloadBytes;
                    if (pb is null || pb.Length == 0) { continue; }

                    var hits = FindFStrings(pb, pb.Length * 8);
                    if (hits.Count == 0) { continue; }
                    lines.Add($"  blk{thisIdx} @bit{b.StartBit} type={b.Type} stably={b.StablyNamed} " +
                              $"guid=[obj 0x{b.SubGuid.ObjectId:X}] payload={b.PayloadBits}b bytes={pb.Length}: " +
                              $"{hits.Count} FString hits");

                    foreach (string h in hits)
                    {
                        // h = "@byte{b} (bit{b * 8}) len={len} \"{s}\""
                        int byteIdx = h.IndexOf("byte", StringComparison.Ordinal) + 4;
                        int sp = h.IndexOf(' ', byteIdx);
                        int at = int.Parse(h[byteIdx..sp]);
                        int lenIdx = h.IndexOf("len=", StringComparison.Ordinal) + 4;
                        int quote = h.IndexOf('"', lenIdx);
                        int len = int.Parse(h[lenIdx..quote].Trim());
                        int nameStart = at + 4;
                        int afterNul = nameStart + len;
                        string before = at >= 8 ? Convert.ToHexString(pb, at - 8, 8).ToLowerInvariant() : "(start)";
                        int tail = Math.Min(16, pb.Length - afterNul);
                        string after = tail > 0 ? Convert.ToHexString(pb, afterNul, tail).ToLowerInvariant() : "(end)";
                        // The tail dwords as floats.
                        var floats = new List<string>();
                        for (int off = 0; off + 4 <= tail; off += 4)
                        {
                            float f = BitConverter.UInt32BitsToSingle(
                                pb[afterNul + off] | ((uint)pb[afterNul + off + 1] << 8) |
                                ((uint)pb[afterNul + off + 2] << 16) | ((uint)pb[afterNul + off + 3] << 24));
                            floats.Add(f.ToString("0.###"));
                        }
                        string name = System.Text.Encoding.ASCII.GetString(pb, nameStart, len - 1);
                        string entry = $"    \"{name}\" before=[{before}] after=[{after}] floats=[{string.Join(", ", floats)}]";
                        lines.Add(entry);
                        allMorphs.Add($"chSeq{chSeq}: \"{name}\" floats=[{string.Join(", ", floats)}]");
                        regionMorphs++;
                    }
                }

                // The bit-level FString scan: the payloads are carved at arbitrary bit offsets,
                // so strings sit at non-byte-aligned positions in the region's raw bits.
                var bitHits = FindFStringsAtBits(content, bits);
                lines.Add($"  bit-level FString scan: {bitHits.Count} hits");
                foreach (string h in bitHits.Take(100))
                {
                    lines.Add("    " + h);
                    allMorphs.Add($"chSeq{chSeq}: {h}");
                }
                lines.Add($"  region morphs: {regionMorphs} payload-level + {bitHits.Count} bit-level");
            }

            lines.Add($"=== total morph entries found: {allMorphs.Count} ===");

            // The entry grammar: the gap bytes between consecutive morph hits (sorted by bit).
            lines.Add(string.Empty);
            lines.Add("=== entry grammar: consecutive-hit gap analysis (region chSeq=955) ===");
            var g955 = regions.FirstOrDefault(r => r.ChSeq == 955);
            if (g955.Content is not null)
            {
                var bitHits = FindFStringsAtBits(g955.Content, g955.Bits);
                for (int i = 0; i + 1 < bitHits.Count; i++)
                {
                    int atA = int.Parse(bitHits[i].Split('@')[1].Split(' ')[0].TrimStart('b', 'i', 't'));
                    int lenA = int.Parse(bitHits[i].Split("len=")[1].Split(' ')[0]);
                    int atB = int.Parse(bitHits[i + 1].Split('@')[1].Split(' ')[0].TrimStart('b', 'i', 't'));
                    string nameA = bitHits[i].Split('"')[1];
                    int entryEndBit = atA + 32 + lenA * 8;   // after the NUL (bit-wise)
                    int gapBits = atB - entryEndBit;
                    // The tail: the first 2 dwords after the NUL as floats + the remaining bits.
                    var r = new Ue5BitReader(g955.Content, g955.Bits);
                    r.SetBunchEnd(g955.Bits);
                    r.Position = entryEndBit;
                    float w1 = 0, w2 = 0;
                    int tailBits = atB - entryEndBit;
                    if (tailBits >= 64)
                    {
                        w1 = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
                        w2 = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
                    }
                    int leftover = Math.Max(0, tailBits - 64);
                    string extra = leftover > 0 ? HexAt(g955.Content, entryEndBit + 64, Math.Min(leftover, 96)) : "";
                    lines.Add($"  \"{nameA}\" tail={tailBits}b w1={w1:0.###} w2={w2:0.###} extra[{leftover}b]={extra}");
                }

                // The region's prefix (before the first morph) and the post-array tail.
                if (bitHits.Count > 0)
                {
                    int firstAt = int.Parse(bitHits[0].Split('@')[1].Split(' ')[0].TrimStart('b', 'i', 't'));
                    int lastAt = int.Parse(bitHits[^1].Split('@')[1].Split(' ')[0].TrimStart('b', 'i', 't'));
                    int lastLen = int.Parse(bitHits[^1].Split("len=")[1].Split(' ')[0]);
                    int lastEnd = lastAt + 32 + lastLen * 8;
                    lines.Add($"  prefix[0..{firstAt}): {HexAt(g955.Content, 0, Math.Min(firstAt, 384))}");
                    lines.Add($"  tail[{lastEnd}..{g955.Bits}): {HexAt(g955.Content, lastEnd, g955.Bits - lastEnd)}");

                    // The block-header bit strings at the walk's blk2/blK3 positions (the SIP
                    // reads that drove the desync).
                    string BitsAt(int at, int count)
                    {
                        var sb = new System.Text.StringBuilder();
                        for (int i = 0; i < count && at + i < g955.Bits; i++)
                        {
                            sb.Append((g955.Content[(at + i) >> 3] >> ((at + i) & 7)) & 1);
                        }
                        return sb.ToString();
                    }
                    lines.Add($"  bits@131..195 (blk2 header): {BitsAt(131, 64)}");
                    lines.Add($"  bits@16051..16115 (blk3 header): {BitsAt(16051, 64)}");
                    lines.Add($"  bits@158..222 (blk2 payload start): {BitsAt(158, 64)}");
                }
            }

            // The RandomChar tail: 9331 bits of numeric data between the RandomChar entry and
            // the face morphs — parse it as the SDK-shaped decal arrays (the labeled attempt).
            lines.Add(string.Empty);
            lines.Add("=== RandomChar tail parse (decal arrays, labeled attempt) ===");
            var g955b = regions.FirstOrDefault(r => r.ChSeq == 955);
            if (g955b.Content is not null)
            {
                int randAt = 1153, randLen = 11;
                int tailStart = randAt + 32 + randLen * 8;   // bit-wise: after the NUL
                int tailBits = 10604 - tailStart;
                var r = new Ue5BitReader(g955b.Content, g955b.Bits);
                r.SetBunchEnd(g955b.Bits);
                r.Position = tailStart;
                try
                {
                    // The SDK's FCharacterCustomizationSaveData scalars (packed, declaration order).
                    long preset = (long)r.ReadBits(64);
                    int seed = (int)r.ReadBits(32);
                    float hue = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
                    float pig = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
                    float nd1 = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
                    float nd2 = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
                    int skinSet = (int)r.ReadBits(32);
                    long eyeColor = (long)r.ReadBits(64);
                    long eyeShape = (long)r.ReadBits(64);
                    long sclera = (long)r.ReadBits(64);
                    long brows = (long)r.ReadBits(64);
                    long headHair = (long)r.ReadBits(64);
                    long hairRoot = (long)r.ReadBits(64);
                    long hairTip = (long)r.ReadBits(64);
                    float hairLen = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
                    float hairCon = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
                    float hairGrad = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
                    long fhLip = (long)r.ReadBits(64);
                    long fhChin = (long)r.ReadBits(64);
                    long fhCheek = (long)r.ReadBits(64);
                    float fhLipLen = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
                    float fhChinLen = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
                    float fhCheekLen = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
                    float lashLen = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
                    long fhRoot = (long)r.ReadBits(64);
                    long fhTip = (long)r.ReadBits(64);
                    float fhCon = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
                    float fhGrad = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
                    long nailColor = (long)r.ReadBits(64);
                    float nailOp = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
                    int scalarsBits = r.Position - tailStart;
                    uint decalCount = r.ReadUInt32();
                    var decals = new List<string>();
                    for (uint i = 0; i < decalCount && i < 64; i++)
                    {
                        long guid = (long)r.ReadBits(64);
                        float strength = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
                        float su = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
                        float sv = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
                        int slot = (int)r.ReadBits(8);
                        long mergeBase = (long)r.ReadBits(64);
                        float ou = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
                        float ov = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
                        float ang = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
                        if (i < 8)
                        {
                            decals.Add($"[{i}] guid=0x{guid:X} str={strength:0.###} scale=({su:0.###},{sv:0.###}) slot={slot} merge=0x{mergeBase:X} off=({ou:0.###},{ov:0.###}) ang={ang:0.###}");
                        }
                    }
                    uint blendCount = r.ReadUInt32();
                    var blends = new List<string>();
                    for (uint i = 0; i < blendCount && i < 32; i++)
                    {
                        long dg = (long)r.ReadBits(64);
                        long cg = (long)r.ReadBits(64);
                        float inten = BitConverter.UInt32BitsToSingle((uint)r.ReadBits(32));
                        r.ReadBits(32);
                        if (i < 4) { blends.Add($"[{i}] decal=0x{dg:X} color=0x{cg:X} intensity={inten:0.###}"); }
                    }
                    int consumed = r.Position - tailStart;
                    bool exact = consumed >= tailBits - 8 && consumed <= tailBits;
                    lines.Add($"  tail={tailBits}b, consumed={consumed} ({(exact ? "EXACT END" : "MISMATCH")})");
                    lines.Add($"  scalars: preset=0x{preset:X} seed={seed} hue={hue:0.###} pig={pig:0.###} " +
                              $"nd=({nd1:0.###},{nd2:0.###}) skinSet={skinSet}");
                    lines.Add($"  eyes: color=0x{eyeColor:X} shape=0x{eyeShape:X} sclera=0x{sclera:X} brows=0x{brows:X} lashLen={lashLen:0.###}");
                    lines.Add($"  hair: head=0x{headHair:X} root=0x{hairRoot:X} tip=0x{hairTip:X} " +
                              $"len={hairLen:0.###} con={hairCon:0.###} grad={hairGrad:0.###}");
                    lines.Add($"  facial: lip=0x{fhLip:X} chin=0x{fhChin:X} cheek=0x{fhCheek:X} " +
                              $"lens=({fhLipLen:0.###},{fhChinLen:0.###},{fhCheekLen:0.###}) root=0x{fhRoot:X} tip=0x{fhTip:X} " +
                              $"con={fhCon:0.###} grad={fhGrad:0.###}");
                    lines.Add($"  nails: color=0x{nailColor:X} opacity={nailOp:0.###}");
                    lines.Add($"  decalData: count={decalCount} (scalars {scalarsBits}b)");
                    foreach (string d in decals) { lines.Add("    " + d); }
                    lines.Add($"  decalBlendGroups: count={blendCount}");
                    foreach (string bl in blends) { lines.Add("    " + bl); }
                }
                catch (Exception ex)
                {
                    lines.Add($"  decal-array parse FAILED at bit{r.Position} (tailStart={tailStart}, {tailBits}b): {ex.Message}");
                    lines.Add($"  tail head hex: {HexAt(g955b.Content, tailStart, Math.Min(tailBits, 512))}");
                }

                // The prefix (region start .. the first morph) — the payload's envelope evidence.
                lines.Add($"  prefix[0..1153) hex: {HexAt(g955b.Content, 0, 1153)}");
                // The RandomChar tail hex (the 9331-bit numeric zone) — full dump for structure.
                int tStart = 1153 + 32 + 11 * 8;
                lines.Add($"  RandomChar tail hex [{tStart}..10604):");
                for (int off = 0; off < 10604 - tStart; off += 512)
                {
                    int chunk = Math.Min(512, 10604 - tStart - off);
                    lines.Add($"    +{off}b: {HexAt(g955b.Content, tStart + off, chunk)}");
                }
                // The RandomChar entry itself: len + name + the 2 floats.
                var rr = new Ue5BitReader(g955b.Content, g955b.Bits);
                rr.SetBunchEnd(g955b.Bits);
                rr.Position = randAt;
                uint rcLen = (uint)rr.ReadBits(32);
                byte[] rcName = new byte[randLen];
                for (int i = 0; i < randLen * 8; i++)
                {
                    if (rr.ReadBit() != 0) { rcName[i >> 3] |= (byte)(1 << (i & 7)); }
                }
                float rcW1 = BitConverter.UInt32BitsToSingle((uint)rr.ReadBits(32));
                float rcW2 = BitConverter.UInt32BitsToSingle((uint)rr.ReadBits(32));
                int rcBit = rr.ReadBit();
                lines.Add($"  RandomChar entry: len={rcLen} name=\"{System.Text.Encoding.ASCII.GetString(rcName, 0, (int)rcLen - 1)}\" " +
                          $"w1={rcW1:0.###} w2={rcW2:0.###} bit={rcBit}");
            }

            WriteReport(lines, "p2_appearance_morphs.txt");
        }

        /// <summary>
        /// Region#49 header-form test (2026-10-04, the envelope work): the region = the tail of
        /// the ch19 chSeq-955 chain whose initial (954) is absent, so bit0 may sit MID-BLOCK.
        /// Reads the region's head under BOTH SubGuid models (SIP-peek and the client's real
        /// 128-bit form) and checks which blk2 payload boundary covers the morph array
        /// (contiguous 10604..29343 with uniform 65-bit tails). Never hard-fails.
        /// </summary>
        [Fact]
        public void Verify_Region49_Header_Forms()
        {
            Assert.True(File.Exists(FixturePath));
            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);

            byte[]? content = null;
            int bits = 0;
            var reassembler = new PartialReassembler(region =>
            {
                if (region.Channel == 19 && region.ChSeq == 955 && content is null)
                {
                    content = region.Content;
                    bits = region.ContentBits;
                }
            });
            foreach (ReplayPacket pkt in replay!.Packets)
            {
                if (pkt.BunchBits == 0) { continue; }
                foreach (BunchChunk chunk in BunchFramingWalker.FramePacket(pkt))
                {
                    reassembler.Feed(chunk, pkt.Raw);
                }
            }
            reassembler.AbandonAll();
            Assert.NotNull(content);

            var lines = new List<string>();
            lines.Add($"region 955: {bits} bits ({content!.Length}B)");

            string BitsAt(int at, int count)
            {
                var sb = new System.Text.StringBuilder();
                for (int i = 0; i < count && at + i < bits; i++)
                {
                    sb.Append((content[(at + i) >> 3] >> ((at + i) & 7)) & 1);
                }
                return sb.ToString();
            }

            var r = new Ue5BitReader(content, bits);
            r.SetBunchEnd(bits);

            // blk0: [0][1] + SIP(payloadBits) + payload — the walk's form.
            r.Position = 0;
            int hasRep0 = r.ReadBit();
            int isActor0 = r.ReadBit();
            var snap0 = r.Save();
            ulong? sip0 = r.ReadSip();
            int sip0Bits = r.Position - 2;
            lines.Add($"blk0: hasRep={hasRep0} isActor={isActor0} SIP@2={sip0} ({sip0Bits}b) " +
                      $"payloadEnd={(sip0 is null ? -1 : 2 + sip0Bits + (int)sip0.Value)} bits[0..40]={BitsAt(0, 40)}");
            if (sip0 is not null)
            {
                r.Position = 2 + sip0Bits;
                lines.Add($"  blk0 payload[{sip0.Value}b] hex: {HexAt(content, 2 + sip0Bits, Math.Min((int)sip0.Value, 256))}");
            }

            // blk1 @30: [0][0] + guid + [stably] + SIP + payload — try BOTH guid forms.
            r.Restore(new Ue5BitReader.Snapshot(30, false));
            int hasRep1 = r.ReadBit();
            int isActor1 = r.ReadBit();
            var snap1 = r.Save();
            ulong? sipGuid1 = r.ReadSip();
            int sipGuid1Bits = r.Position - 32;
            r.Restore(snap1);
            uint g1lo = (uint)r.ReadBits(32);
            uint g1hi = (uint)r.ReadBits(32);
            uint g1sid = (uint)r.ReadBits(32);
            uint g1rnd = (uint)r.ReadBits(32);
            lines.Add($"blk1 @30: hasRep={hasRep1} isActor={isActor1} " +
                      $"SIP-guid={sipGuid1} ({sipGuid1Bits}b) | 128b-guid=[obj 0x{((ulong)g1hi << 32) | g1lo:X} sid={g1sid} rnd={g1rnd}] " +
                      $"bits[30..70]={BitsAt(30, 40)}");

            // blk2 @131: [1][0] + guid + [stably] + SIP — the REAL 128-bit form puts the SIP at
            // bit 262; the walk's default form at ~150. Check the payload end vs the morph
            // array (contiguous 10604..29343).
            r.Restore(new Ue5BitReader.Snapshot(131, false));
            int hasRep2 = r.ReadBit();
            int isActor2 = r.ReadBit();
            uint g2lo = (uint)r.ReadBits(32);
            uint g2hi = (uint)r.ReadBits(32);
            uint g2sid = (uint)r.ReadBits(32);
            uint g2rnd = (uint)r.ReadBits(32);
            lines.Add($"blk2 @131: hasRep={hasRep2} isActor={isActor2} " +
                      $"128b-guid=[obj 0x{((ulong)g2hi << 32) | g2lo:X} sid={g2sid} rnd={g2rnd}]");
            int stablyAt = 131 + 2 + 128;
            r.Position = stablyAt;
            int stably2 = r.ReadBit();
            var snapSip2 = r.Save();
            ulong? sip2 = r.ReadSip();
            int sip2Bits = r.Position - (stablyAt + 1);
            int payload2Start = stablyAt + 1 + sip2Bits;
            int payload2End = sip2 is null ? -1 : payload2Start + (int)sip2.Value;
            lines.Add($"  stably@{stablyAt}={stably2} SIP@{stablyAt + 1}={sip2} ({sip2Bits}b) " +
                      $"payload=[{payload2Start}, {payload2End}) regionEnd={bits} " +
                      $"coversMorphArray={(payload2End >= 29343 ? "YES" : "no")}");
            if (sip2 is not null && payload2End <= bits + 8)
            {
                // The payload's interior: the property-stream walk from its start.
                foreach (int max in new[] { 4, 5 })
                {
                    var pr = new Ue5BitReader(content, bits);
                    pr.SetBunchEnd(bits);
                    pr.Position = payload2Start;
                    var entries = new List<string>();
                    int consumed = payload2Start;
                    while (pr.Position < bits - 1 && entries.Count < 24)
                    {
                        int posBefore = pr.Position;
                        uint handle = pr.ReadSerializeInt((uint)max);
                        if (pr.Overflowed || handle >= (uint)max) { break; }
                        ulong? payloadSip = pr.ReadSip();
                        if (payloadSip is null) { break; }
                        int valueBits = (int)payloadSip.Value;
                        if (valueBits < 0 || valueBits > pr.RemainingBits) { break; }
                        entries.Add($"h={handle} pb={valueBits} @bit{posBefore} head={HexAt(content, pr.Position, Math.Min(valueBits, 64))}");
                        pr.ReadBits(valueBits);
                        consumed = pr.Position;
                    }
                    lines.Add($"  payload walk max={max}: {entries.Count} entries, consumed={consumed}/{bits}");
                    foreach (string e in entries) { lines.Add("    " + e); }
                }
            }

            // The region's TRUE form: bits 0-127 = a full 128-bit IntrepidNetGuid (obj=10342562,
            // sid=60, rnd=1860730596 = the session's ServerId+randomizer) — the [hasRep][isActor]
            // header bits sit in the missing chSeq-954 initial. So bit128 = the stably bit and
            // the SIP follows at 129.
            r.Restore(new Ue5BitReader.Snapshot(128, false));
            int stablyTrue = r.ReadBit();
            var snapSipT = r.Save();
            ulong? sipT = r.ReadSip();
            int sipTBits = r.Position - 129;
            int payloadTStart = 129 + sipTBits;
            int payloadTEnd = sipT is null ? -1 : payloadTStart + (int)sipT.Value;
            lines.Add($"TRUE form: guid[0..128) stably@128={stablyTrue} SIP@129={sipT} ({sipTBits}b) " +
                      $"payload=[{payloadTStart}, {payloadTEnd}) regionEnd={bits} " +
                      $"coversMorphArray={(payloadTEnd >= 29343 ? "YES" : "no")}");
            if (sipT is not null && payloadTEnd <= bits + 8)
            {
                // The payload's interior: the property-stream walk from its start. Also report
                // where the morph array (10604) sits relative to the payload start.
                lines.Add($"  morph array starts at +{(10604 - payloadTStart)} inside the payload");
                foreach (int max in new[] { 4, 5, 8, 16 })
                {
                    var pr = new Ue5BitReader(content, bits);
                    pr.SetBunchEnd(bits);
                    pr.Position = payloadTStart;
                    var entries = new List<string>();
                    int consumed = payloadTStart;
                    while (pr.Position < bits - 1 && entries.Count < 16)
                    {
                        int posBefore = pr.Position;
                        uint handle = pr.ReadSerializeInt((uint)max);
                        if (pr.Overflowed || handle >= (uint)max) { break; }
                        ulong? payloadSip = pr.ReadSip();
                        if (payloadSip is null) { break; }
                        int valueBits = (int)payloadSip.Value;
                        if (valueBits < 0 || valueBits > pr.RemainingBits) { break; }
                        entries.Add($"h={handle} pb={valueBits} @bit{posBefore} (+{(posBefore - payloadTStart)} in payload) " +
                                    $"head={HexAt(content, pr.Position, Math.Min(valueBits, 48))}");
                        pr.ReadBits(valueBits);
                        consumed = pr.Position;
                    }
                    lines.Add($"  payload walk max={max}: {entries.Count} entries, consumed={consumed}/{bits} " +
                              $"(end delta {bits - consumed})");
                    foreach (string e in entries) { lines.Add("    " + e); }
                }
            }

            // The block-stream walk under the TRUE form: the region starts MID-BLOCK (the
            // [hasRep][isActor] bits are in the missing initial) at the guid field; every
            // subsequent block carries its full header. Real 128-bit guid reads throughout.
            lines.Add("=== block-stream walk (128-bit guids, block A header-bits in the initial) ===");
            {
                int pos = 0;
                int blockIdx = 0;
                bool first = true;   // block A: no [hasRep][isActor] bits (in the initial)
                while (pos < bits - 2 && blockIdx < 24)
                {
                    var br = new Ue5BitReader(content, bits);
                    br.SetBunchEnd(bits);
                    br.Position = pos;
                    int hasRep = -1, isActor = -1;
                    if (!first)
                    {
                        hasRep = br.ReadBit();
                        isActor = br.ReadBit();
                    }
                    ulong obj = ((ulong)br.ReadBits(32) << 0);
                    ulong objHi = br.ReadBits(32);
                    obj |= objHi << 32;
                    uint sid = (uint)br.ReadBits(32);
                    uint rnd = (uint)br.ReadBits(32);
                    int stably = br.ReadBit();
                    string extra = "";
                    if (stably == 0)
                    {
                        int bDeleted = br.ReadBit();
                        if (bDeleted == 1)
                        {
                            int closeReason = (int)br.ReadBits(8);
                            extra = $" DELETED reason={closeReason}";
                        }
                        else
                        {
                            ulong clo = br.ReadBits(32);
                            ulong chi = br.ReadBits(32);
                            uint csid = (uint)br.ReadBits(32);
                            uint crnd = (uint)br.ReadBits(32);
                            extra = $" class=[0x{(chi << 32) | clo:X} sid={csid}]";
                            int outerIsActor = br.ReadBit();
                            if (outerIsActor == 0)
                            {
                                ulong olo = br.ReadBits(32);
                                ulong ohi = br.ReadBits(32);
                                uint osid = (uint)br.ReadBits(32);
                                uint ornd = (uint)br.ReadBits(32);
                                extra += $" outer=[0x{(ohi << 32) | olo:X} sid={osid} rnd={ornd}]";
                            }
                        }
                    }
                    var snapSip = br.Save();
                    ulong? payloadSip = br.ReadSip();
                    int sipBits = br.Position - snapSip.Pos;
                    int payloadStart = br.Position;
                    int payloadEnd = payloadSip is null ? -1 : payloadStart + (int)payloadSip.Value;
                    bool coversMorphs = payloadStart <= 10604 && payloadEnd >= 29343;
                    lines.Add($"blk{blockIdx} @bit{pos} hasRep={hasRep} isActor={isActor} " +
                              $"guid=[obj 0x{obj:X} sid={sid} rnd={rnd}] stably={stably}{extra} " +
                              $"SIP={payloadSip} ({sipBits}b) payload=[{payloadStart},{payloadEnd}) " +
                              $"bytes={(payloadSip is null ? 0 : ((int)payloadSip.Value + 7) / 8)}" +
                              (coversMorphs ? "  <<< CONTAINS THE MORPH ARRAY" : ""));
                    if (payloadSip is null || payloadEnd > bits + 8) { break; }
                    pos = payloadEnd;
                    blockIdx++;
                    first = false;
                }
            }

            // The structural boundaries: blk1's header (@7587, right after block A's payload)
            // and the zone just before the morph array (the container's header + SIP).
            string BitsAt2(int at, int count)
            {
                var sb = new System.Text.StringBuilder();
                for (int i = 0; i < count && at + i < bits; i++)
                {
                    sb.Append((content[(at + i) >> 3] >> ((at + i) & 7)) & 1);
                }
                return sb.ToString();
            }
            lines.Add($"bits@7587..7715 (blk1 header zone): {BitsAt2(7587, 128)}");
            lines.Add($"bits@7587..7651 hex: {HexAt(content, 7587, 64)}");
            lines.Add($"bits@10400..10660 (pre-array zone): {BitsAt2(10400, 260)}");
            lines.Add($"bits@10500..10660 hex: {HexAt(content, 10500, 160)}");
            lines.Add($"bits@29330..29350 (the tail): {BitsAt2(29330, 20)}");

            // The envelope hunt: the bits just before the first morph entry (@1153) and just
            // before the face-morph run (@10604) - the property handle + SIP + the map count.
            lines.Add($"bits@1100..1160 (pre-RandomChar): {BitsAt2(1100, 60)}");
            lines.Add($"hex@1104..1160: {HexAt(content, 1104, 56)}");
            lines.Add($"bits@10560..10612 (pre-array): {BitsAt2(10560, 52)}");

            // Hunt the missing initial: dump every chunk in packets 70-85 (all channels) and any
            // ch19 bunch anywhere with chSeq in [940, 955].
            lines.Add("=== packets 70-85, all chunks ===");
            for (int i = 70; i <= 85 && i < replay.Packets.Count; i++)
            {
                ReplayPacket pkt = replay.Packets[i];
                if (pkt.BunchBits == 0) { continue; }
                foreach (BunchChunk chunk in BunchFramingWalker.FramePacket(pkt))
                {
                    lines.Add($"  pkt#{i} ch={chunk.Channel} chSeq={chunk.ChSeq} bits={chunk.ContentBitCount} " +
                              $"kind={chunk.Kind} rel={chunk.IsReliable} open={chunk.IsOpen} " +
                              $"init={chunk.PartialInitial} final={chunk.PartialFinal} pme={chunk.HasExports}");
                }
            }
            lines.Add("=== ch19 bunches with chSeq in [900, 955] (whole capture) ===");
            for (int i = 0; i < replay.Packets.Count; i++)
            {
                ReplayPacket pkt = replay.Packets[i];
                if (pkt.BunchBits == 0) { continue; }
                foreach (BunchChunk chunk in BunchFramingWalker.FramePacket(pkt))
                {
                    if (chunk.Channel == 19 && chunk.ChSeq >= 900 && chunk.ChSeq <= 955)
                    {
                        lines.Add($"  pkt#{i} ch=19 chSeq={chunk.ChSeq} bits={chunk.ContentBitCount} " +
                                  $"kind={chunk.Kind} rel={chunk.IsReliable} open={chunk.IsOpen} " +
                                  $"init={chunk.PartialInitial} final={chunk.PartialFinal} pme={chunk.HasExports}");
                    }
                }
            }

            string outPath = RepoOutputPath("p2_appearance_header.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
            File.WriteAllLines(outPath, lines);
            foreach (string line in lines)
            {
                output.WriteLine(line);
            }
        }

        /// <summary>Bit-level FString scan: at every bit offset, read a u32 len (4..64) and then
        /// the string BITS (all reads bit-wise — no byte-alignment assumption, since payloads are
        /// carved at arbitrary bit offsets). Catches strings at any alignment.</summary>
        private static List<string> FindFStringsAtBits(byte[] content, int totalBits)
        {
            var hits = new List<string>();
            for (int bit = 0; bit + 8 * 8 <= totalBits && hits.Count < 300; bit++)
            {
                uint len = 0;
                for (int i = 0; i < 32; i++)
                {
                    if (((content[(bit + i) >> 3] >> ((bit + i) & 7)) & 1) != 0)
                    {
                        len |= 1u << i;
                    }
                }
                if (len is < 4 or > 64 || bit + 32 + (int)len * 8 > totalBits) { continue; }
                bool printable = true;
                var chars = new char[len];
                for (int i = 0; i < (int)len - 1; i++)
                {
                    char c = (char)ReadByteAtBits(content, bit + 32 + i * 8);
                    chars[i] = c;
                    if (c is < (char)0x20 or > (char)0x7E) { printable = false; break; }
                }
                if (!printable) { continue; }
                if (ReadByteAtBits(content, bit + 32 + ((int)len - 1) * 8) != 0) { continue; }
                string s = new string(chars, 0, (int)len - 1);
                hits.Add($"@bit{bit} len={len} \"{s}\"");
            }
            return hits;
        }

        private static int ReadByteAtBits(byte[] content, int bit)
        {
            int v = 0;
            for (int i = 0; i < 8; i++)
            {
                if (((content[(bit + i) >> 3] >> ((bit + i) & 7)) & 1) != 0)
                {
                    v |= 1 << i;
                }
            }
            return v;
        }

        // Debugging/output sits next to the repo root (Debugging/output rule), not under bin/.
        private static string RepoOutputPath(string fileName)
        {
            DirectoryInfo? dir = new(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.sln")) &&
                   !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.slnx")))
            {
                dir = dir.Parent;
            }
            string root = dir is null ? AppContext.BaseDirectory : dir.FullName;
            return Path.Combine(root, "Debugging", "output", fileName);
        }
    }
}
