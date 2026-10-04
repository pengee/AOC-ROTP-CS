using Aoc.GameServer.Protocol.Emit;
using Aoc.Protocol.Replication;
using System.Globalization;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Wire;
using System.Text;
using Xunit;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Concrete proof that the PC actor-open emitter's sub-object blocks are mis-modeled
    /// against the CLIENT's real content-block grammar (ContentBlockReader, grounded in
    /// AOCClient sub_143F2C340 / sub_143F2DA40 / sub_141E960).
    ///
    /// The pre-existing PcV3BlockGeneratorTests.WalkV3 uses a SYMMETRIC walker that mirrors
    /// the emitter's (wrong) bIsDynamic/bHasPayload grammar, so it passed while being blind
    /// to the live mismatch. These tests instead walk with the authoritative client reader.
    /// </summary>
    public class PcWireClientModelTests
    {
        private const ulong PcObj = 16777216UL;

        [Fact]
        public void GenuinePcCapture_ParsesCleanlyWithClientGrammar()
        {
            // Oracle validation: the REAL client parsed this capture, so the client-model
            // reader must too. If this fails, ContentBlockReader is wrong (not the emitter).
            byte[] genuine = LoadGenuinePc();
            int totalBits = genuine.Length * 8;

            // The genuine file's exact SNA framing is not hard-coded here. Scan every bit
            // offset; the client grammar will parse the genuine V3 region cleanly from exactly
            // one offset (the true V3 start). A correct parse yields >= 8 blocks with at least
            // 4 dynamic sub-objects carrying REAL (non-zero) instance GUIDs, and any overflow
            // only after the V3 region (in the post-V3 substream).
            int bestStart = -1;
            List<ContentBlockReader.ContentBlock> bestBlocks = null!;
            for (int start = 0; start <= totalBits - 64; start++)
            {
                Ue5BitReader rr = new Ue5BitReader(genuine, totalBits);
                rr.SetBunchEnd(totalBits);
                rr.Position = start;
                List<ContentBlockReader.ContentBlock> blocks = WalkClientGrammar(ref rr, maxBlocks: 16, out int overflowAtBlock);
                int validDynamic = blocks.Count(b => b.Type == ContentBlockReader.BlockType.DynamicSubObject && b.SubGuid.ObjectId != 0);
                if (blocks.Count < 8 || validDynamic < 4 || overflowAtBlock is >= 0 and < 8) { continue; }
                bestStart = start;
                bestBlocks = blocks;
                break;
            }

            Assert.True(bestStart >= 0,
                "no offset in the genuine capture yields a clean V3 parse (>=8 blocks, >=4 real dynamic sub-guids) under the client grammar");
            // Only [0][0] dynamic sub-objects carry an instance GUID; actor-root blocks
            // ([1][1] / [0][1]) legitimately have ObjectId == 0.
            Assert.All(bestBlocks, b =>
            {
                if (b.Type == ContentBlockReader.BlockType.DynamicSubObject)
                {
                    Assert.True(b.SubGuid.ObjectId != 0, "genuine dynamic sub-object must carry a non-zero instance GUID");
                }
            });
        }

        [Fact]
        public void EmitterPcSpawn_AlignsUnderClientGrammar()
        {
            // Walks the EMITTER output with the real client reader. Under the current (buggy)
            // [0][0] sub-object writer, the client reads the emitter's bIsDynamic bit as bDeleted,
            // stops the block early, and the next 128-bit read is garbage -> overflow / wrong GUIDs.
            byte[] generated = PcV3BlockGenerator.Build(PcObj, 60, SpawnEmitters.RandomHash(PcObj),
                new SpawnProfile { PcChannel = 3, PcChSequence = 954, ServerId = 60 },
                new PlayerNetGuidBlock { PlayerController = PcObj, Pawn = 16777218UL, PlayerState = 16777220UL },
                out int payloadBits);

            int v3Start = FindV3Boundary(generated);
            int v3Bits = payloadBits - v3Start;
            byte[] v3 = ExtractV3Blocks(generated, v3Start);

            Ue5BitReader r = new Ue5BitReader(v3, v3Bits);
            List<ContentBlockReader.ContentBlock> blocks = WalkClientGrammar(ref r, maxBlocks: 64, out int overflowAtBlock);
            
            List<ulong> subGuids = (from b in blocks where b.Type == ContentBlockReader.BlockType.DynamicSubObject select b.SubGuid.ObjectId).ToList();

            // The component instance GUIDs the emitter mints must be the ones the client reads
            // (count follows PcComponentScriptPaths — three chains fit the 8191-bit budget).
            Assert.Equal(SpawnEmitters.PcComponentScriptPaths.Length, subGuids.Count);
            for (int i = 0; i < SpawnEmitters.PcComponentScriptPaths.Length; i++)
            {
                ulong expected = SpawnEmitters.DeriveComponentObjId(PcObj, (uint)(i + 1));
                Assert.Contains(expected, subGuids);
            }
            Assert.True(overflowAtBlock < 0, "emitter PC spawn must walk without overflow under the client grammar");
        }

        /// <summary>
        /// Pin the CURRENT (fixed) emitter's wire contract: the PC ActorOpen SNA must carry the
        /// actor/archetype/level as 128-bit FIntrepidNetworkGUID (IntrepidNetGuid.Write, 4x uint32 LE).
        /// The live dump's PcSpawn bunch ALSO contains these bytes (LiveDump_PcBunch_FixReachedWire_Has128BitSna),
        /// confirming the fix reached the wire; this test independently proves the emitter source is
        /// the origin of that contract.
        /// </summary>
        [Fact]
        public void CurrentEmitter_Has128BitSna()
        {
            // The current PcV3BlockGenerator writes the SNA actor/archetype/level as 128-bit
            // FIntrepidNetworkGUID. The bit stream is NOT byte-aligned at the SNA, so a byte-level
            // search misses it; we search the 128-bit pattern at bit granularity (LSB-first, exactly
            // as IntrepidNetGuid.Write serializes). EmitterPcSpawn_AlignsUnderClientGrammar independently
            // confirms the same bytes walk cleanly under the client oracle.
            byte[] generated = PcV3BlockGenerator.Build(PcObj, 60, SpawnEmitters.RandomHash(PcObj),
                new SpawnProfile { PcChannel = 3, PcChSequence = 954, ServerId = 60 },
                new PlayerNetGuidBlock { PlayerController = PcObj, Pawn = 16777218UL, PlayerState = 16777220UL },
                out _);

            Assert.True(HasBitPattern(generated, PcObj, 60, SpawnEmitters.RandomHash(PcObj)), "current emitter SNA must carry 128-bit PC actor GUID");
            Assert.True(HasBitPattern(generated, SpawnEmitters.PcArchetypeObj, 0, 0), "current emitter SNA must carry 128-bit PC archetype GUID");
            Assert.True(HasBitPattern(generated, SpawnEmitters.PcLevelObj, 0, 0), "current emitter SNA must carry 128-bit PC level GUID");
        }

        /// <summary>
        /// Decisive source-vs-wire check: the LIVE server's PcSpawn bunch (dump bunch #0) must carry
        /// a 128-bit SNA actor GUID with the PC's ServerId (60) — proof the running server was built
        /// from the current (fixed) emitter and the fix reached the wire.
        ///
        /// SESSION-AGNOSTIC (2026-10-01): the NetGuidAllocator MINTS ObjectIds per connection
        /// (a fresh host's first attempt = 0x01000000; a second attempt = +0xC0 = 0x010000C0,
        /// confirmed by the v20-session dump), so the ObjectId is NOT hardcoded here — the
        /// assertion scans for ANY [obj >= 0x01000000][sid=60][nonzero rnd] 128-bit window.
        /// Regression guard: if a future deploy ships a pre-fix build (the 32-bit GUID form),
        /// the 128-bit window vanishes and this test FAILS. Skipped when no dump is present.
        /// </summary>
        [Fact]
        public void LiveDump_PcBunch_FixReachedWire_Has128BitSna()
        {
            string path = Path.Combine(Path.GetTempPath(), "aoc_spawn_dump.txt");
            if (!File.Exists(path))
            {
                // no live run captured; nothing to compare against
                return;
            }

            byte[] pcBunch = ParseDumpBunch(path, 0);
            Assert.NotEmpty(pcBunch);

            int totalBits = pcBunch.Length * 8;
            bool found = false;
            for (int startBit = 0; startBit <= totalBits - 128 && !found; startBit++)
            {
                int bit = startBit;
                ulong obj = 0;
                for (int b = 0; b < 64; b++, bit++)
                {
                    obj |= (ulong)((pcBunch[bit >> 3] >> (bit & 7)) & 1) << b;
                }
                uint sid = 0;
                uint rnd = 0;
                for (int b = 0; b < 32; b++, bit++)
                {
                    sid |= (uint)((pcBunch[bit >> 3] >> (bit & 7)) & 1) << b;
                }
                for (int b = 0; b < 32; b++, bit++)
                {
                    rnd |= (uint)((pcBunch[bit >> 3] >> (bit & 7)) & 1) << b;
                }
                if (sid == 60 && rnd != 0 && obj >= 0x01000000UL && obj < 0x02000000UL)
                {
                    found = true;
                }
            }
            Assert.True(found, "live PcSpawn must contain a 128-bit SNA with ServerId 60 — fix must reach the wire");
        }

        /// <summary>
        /// Walk the LIVE server's PC ActorOpen (dump bunch #0) V3 content blocks with the client
        /// oracle. Rather than trusting FindV3Boundary's MAIN-location decode, scan every bit offset
        /// for the one offset that parses cleanly (>=4 blocks, >=4 real component sub-objects, no
        /// early desync) — the same format-independent method that validates the genuine capture.
        /// The >=4 threshold matches the simplified P3 emitter (4 SDK components, then the channel
        /// actor's own actor-root block terminates V3 — ReadBlock returns null there, so it is not
        /// counted). If a clean offset exists, the live PC bytes are wire-correct. If NO clean offset
        /// exists, the live PC spawn V3 region is genuinely broken.
        /// </summary>
        [Fact]
        public void LiveDump_PcBunch_WalksUnderClientGrammar()
        {
            string path = Path.Combine(Path.GetTempPath(), "aoc_spawn_dump.txt");
            Assert.True(File.Exists(path), $"live spawn dump not found at {path}; run the emulator against the live client first");

            byte[] pcBunch = ParseDumpBunch(path, 0);
            Assert.NotEmpty(pcBunch);
            int totalBits = pcBunch.Length * 8;

            int bestStart = -1;
            List<ContentBlockReader.ContentBlock> bestBlocks = null!;
            for (int start = 0; start <= totalBits - 64; start++)
            {
                Ue5BitReader rr = new Ue5BitReader(pcBunch, totalBits)
                {
                    Position = start
                };
                List<ContentBlockReader.ContentBlock> blocks = WalkClientGrammar(ref rr, maxBlocks: 64, out int overflowAtBlock);
                int validDynamic = blocks.Count(b => b.Type == ContentBlockReader.BlockType.DynamicSubObject && b.SubGuid.ObjectId != 0);
                
                if (blocks.Count < 4 || validDynamic < 4 || (overflowAtBlock >= 0 && overflowAtBlock < blocks.Count)) { continue; }
                
                bestStart = start;
                bestBlocks = blocks;
                break;
            }

            Assert.True(bestStart >= 0, "no bit offset in the live PcSpawn yields a clean V3 parse under the client grammar — the live PC spawn V3 region is genuinely broken");
            Assert.All(bestBlocks, b =>
            {
                if (b.Type == ContentBlockReader.BlockType.DynamicSubObject)
                {
                    Assert.True(b.SubGuid.ObjectId != 0, "live dynamic sub-object must carry a non-zero instance GUID");
                }
            });
        }

        /// <summary>
        /// Diagnose the REMAINING bottleneck after the wire-format fix landed: walk the genuine PC
        /// capture (the real AOC server's PC ActorOpen V3 region) with the client oracle and write its
        /// block topology to Debugging/output/genuine_pc_topology.txt. The genuine server emits
        /// stably-named sub-objects our simplified emitter omits; the client's AAoCPlayerController
        /// expects them, so their absence is the live "Stably named sub-object not found" ->
        /// ContentBlockFail. This test produces the evidence.
        /// </summary>
        [Fact]
        public void GenuinePcCapture_Topology()
        {
            byte[] genuine = LoadGenuinePc();
            int totalBits = genuine.Length * 8;

            int bestStart = -1;
            List<ContentBlockReader.ContentBlock> bestBlocks = null!;
            for (int start = 0; start <= totalBits - 64; start++)
            {
                Ue5BitReader rr = new Ue5BitReader(genuine, totalBits)
                {
                    Position = start
                };
                List<ContentBlockReader.ContentBlock> blocks = WalkClientGrammar(ref rr, maxBlocks: 64, out int overflowAtBlock);
                int validDynamic = blocks.Count(b => b.Type == ContentBlockReader.BlockType.DynamicSubObject && b.SubGuid.ObjectId != 0);
                if (blocks.Count < 8 || validDynamic < 4 || (overflowAtBlock >= 0 && overflowAtBlock < 8)) { continue; }
                bestStart = start;
                bestBlocks = blocks;
                break;
            }
            Assert.True(bestStart >= 0, "no clean V3 parse in genuine capture");

            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"Genuine PC V3 parse from bit {bestStart} ({bestBlocks.Count} blocks):");
            foreach (ContentBlockReader.ContentBlock b in bestBlocks)
            {
                sb.AppendLine($"  {b.Type} subObj={b.SubGuid.ObjectId} stably={b.StablyNamed} " + $"class={b.ClassGuid.ObjectId} deleted={b.ObjectDeleted} payloadBits={b.PayloadBits}");
            }
            int stably = bestBlocks.Count(b => b.StablyNamed);
            int dynamic = bestBlocks.Count(b => b.Type == ContentBlockReader.BlockType.DynamicSubObject);
            sb.AppendLine($"STABLELY_NAMED={stably} DYNAMIC={dynamic}");
            File.WriteAllText(Path.Combine(OutDir(), "genuine_pc_topology.txt"), sb.ToString());
        }

        // Bit-level subsequence search for a 128-bit FIntrepidNetworkGUID written LSB-first
        // (ObjectIdLo, ObjectIdHi, ServerId, Randomizer — 4x uint32), matching IntrepidNetGuid.Write.
        // Needed because the replication bit stream is not byte-aligned at the SNA.
        private static bool HasBitPattern(byte[] bytes, ulong objId, uint serverId, uint randomizer)
        {
            uint objLo = (uint)(objId & 0xFFFFFFFFUL);
            uint objHi = (uint)(objId >> 32);
            uint[] u32 = { objLo, objHi, serverId, randomizer };
            int totalBits = bytes.Length * 8;
            for (int startBit = 0; startBit <= totalBits - 128; startBit++)
            {
                bool match = true;
                int bit = startBit;
                for (int w = 0; w < 4 && match; w++)
                    for (int b = 0; b < 32; b++)
                    {
                        int expected = (int)((u32[w] >> b) & 1);
                        int actual = (bytes[bit >> 3] >> (bit & 7)) & 1;
                        if (actual != expected) { match = false; break; }
                        bit++;
                    }

                if (match)
                {
                    return true;
                }
            }
            return false;
        }

        // ── helpers ──

        private static List<ContentBlockReader.ContentBlock> WalkClientGrammar(ref Ue5BitReader r, int maxBlocks, out int overflowAtBlock)
        {
            List<ContentBlockReader.ContentBlock> blocks = [];
            overflowAtBlock = -1;
            for (int i = 0; i < maxBlocks; i++)
            {
                if (r.Overflowed) { overflowAtBlock = i; break; }
                if (r.RemainingBits < 2) break;
                // capturePayload:true engages ContentBlockReader's remaining-bits guard on the
                // payload read, so a misaligned stream (garbage SIP size) returns an empty payload
                // instead of spinning on ReadBits(hugeNumber).
                ContentBlockReader.ContentBlock? b = ContentBlockReader.ReadBlock(ref r, capturePayload: true, forceUnconditionalGuid: true);
                if (b is null) break;
                blocks.Add(b.Value);
            }
            return blocks;
        }

        private static int FindV3Boundary(byte[] payload)
        {
            Ue5BitReader r = new Ue5BitReader(payload, payload.Length * 8);
            r.ReadBit(); // bHasRepLayoutExport
            uint numGuids = r.ReadUInt32();
            // Safety cap: a genuine PC spawn carries ~12 exports. A garbage value would otherwise
            // spin the SkipExport loop; clamp so an unexpected framing is reported, not hung.
            if (numGuids > 256) numGuids = 256;
            for (int i = 0; i < numGuids; i++)
            {
                SkipExport(ref r);
            }
            IntrepidNetGuid.Read(ref r);
            IntrepidNetGuid.Read(ref r);
            IntrepidNetGuid.Read(ref r);
            if (r.ReadBit() != 0 && r.ReadBit() != 0)
            {
                uint prefix = r.ReadSerializeInt(128);
                uint numBits = prefix & 0x3F;
                r.ReadBits((int)(numBits > 0 ? numBits * 3 : 64 * 3));
            }
            r.ReadBit(); r.ReadBit(); r.ReadBit();
            // Skip the PC-specific 40-zero-bit post-transform tail (PcV3BlockGenerator
            // .PostTransformTailBits — genuine-capture proven 2026-08-24; the live client consumes
            // exactly these bits between the transform and its first content-block read). The old
            // "SpawnTailResidualBits = 0" model is superseded for the PC path.
            r.Position += PcV3BlockGenerator.PostTransformTailBits;
            return r.Position;
        }

        private static byte[] ExtractV3Blocks(byte[] payload, int startBit)
        {
            int totalBits = payload.Length * 8 - startBit;
            byte[] result = new byte[(totalBits + 7) / 8];
            for (int i = 0; i < totalBits; i++)
            {
                int srcByte = (startBit + i) >> 3;
                int srcBit = (startBit + i) & 7;
                if (((payload[srcByte] >> srcBit) & 1) != 0)
                {
                    result[i >> 3] |= (byte)(1 << (i & 7));
                }
            }
            return result;
        }

        private static void SkipExport(ref Ue5BitReader r)
        {
            FIntrepidNetworkGUID g = IntrepidNetGuid.Read(ref r);
            if (g.ObjectId == 0) return;
            int flags = r.ReadUInt8();
            
            if ((flags & 1) == 0) { return; }
            
            SkipExport(ref r);
            r.ReadFString();
            if ((flags & 4) != 0)
            {
                r.ReadUInt32();
            }
        }

        private static byte[] LoadGenuinePc()
        {
            string dir = OutDir();
            string path = Path.Combine(dir, "captured_pc_spawn_reassembled_ch3.bin");
            Assert.True(File.Exists(path), $"genuine PC capture not found at {path}; run ReplayPcExtractor first");
            return File.ReadAllBytes(path);
        }

        private static string OutDir()
        {
            foreach (string start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
            {
                for (DirectoryInfo? d = new DirectoryInfo(start); d is not null; d = d.Parent)
                {
                    if (File.Exists(Path.Combine(d.FullName, "AOC-ROTP-CS.sln")))
                    {
                        return Path.Combine(d.FullName, "Debugging", "output");
                    }
                }
            }
            return Path.GetTempPath();
        }

        private static byte[] ParseDumpBunch(string path, int index)
        {
            string[] lines = File.ReadAllLines(path);
            bool inBunch = false;
            List<byte> bytes = [];
            foreach (string line in lines)
            {
                if (line.StartsWith($"--- bunch #{index} (RAW"))
                {
                    inBunch = true;
                    continue;
                }
                
                if (inBunch && line.StartsWith("--- bunch #"))
                {
                    break; // next bunch header (RAW of #index+1 or WRAPPED of #index) ends our section
                }

                if (!inBunch) { continue; }
                
                int colon = line.IndexOf(':');
                if (colon < 0) continue;
                string hexPart = line.Substring(colon + 1);
                
                foreach (string tok in hexPart.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    if (tok.Length == 2 && byte.TryParse(tok, NumberStyles.HexNumber, null, out byte b))
                    {
                        bytes.Add(b);
                    }
                }
            }
            return bytes.ToArray();
        }
    }
}
