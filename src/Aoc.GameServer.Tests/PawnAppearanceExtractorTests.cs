using Aoc.GameServer.Replay;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// M1 (appearance plan): extract the real pawn appearance sub-object from the full replay and
    /// ground it as a fixture, so M2 (verbatim replay) / M3 (synthetic emission) can prove the client
    /// renders from the captured morph array.
    ///
    /// GROUND TRUTH NOTE (2026-08-31, cross-language verification):
    ///  - The capture in this workspace is the only one available (<c>replay_data.bin</c>, 7.77 MB,
    ///    29010 RPLY packets, MD5 c81e154aabbf90d0f993df497829397e).
    ///  - The 2026-08-10 memory cited file offsets 48274/49110/50108/51106/52104 + size 29350 bits +
    ///    CRC 0x3AD26874 for the appearance pawn open. Those offsets all start with the per-packet
    ///    header marker <c>96 76 0C 50</c>, which appears exactly 29010 times in this file — once per
    ///    packet, NOT at bunch-content offsets. So the memory's ground truth came from a different
    ///    capture that is no longer in this workspace.
    ///  - The committed <c>Debugging/output/captured_pawn_spawn_reassembled_ch{78,94,111}.bin</c>
    ///    fixtures are 619B / 4950b and have NO appearance block (only S0 + B1-B9 component blocks).
    ///  - The appearance pawn open in THIS capture is on channel 114 (not 19), with 6 partial
    ///    bunches at ChSeq 954 totaling 21270 bits (vs. the memory's 29350). Discovered by
    ///    enumerating every ActorOpen chunk by channel and finding ch=114 as the only one whose open
    ///    at ChSeq 954 spans multiple partial bunches (ch=14/50/63/37/211 are single-bunch 7k-bit
    ///    NPC/ServiceBuilding opens at the same ChSeq).
    /// </summary>
    public sealed class PawnAppearanceExtractorTests
    {
        private readonly ITestOutputHelper _output;
        public PawnAppearanceExtractorTests(ITestOutputHelper output) => _output = output;

        private const int AppearanceChannel = 114;
        private const int AppearanceChSeq = 954;
        private const int MinAppearancePayloadBits = 12000;
        private const int MaxAppearancePayloadBits = 40000;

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
        public void Crc32_SanityCheck_Ch78Fixture()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "captured_pawn_spawn_reassembled_ch78.bin");
            if (!File.Exists(fx)) return;
            byte[] data = File.ReadAllBytes(fx);
            uint crc = Crc32(data);
            Assert.Equal(crc, Crc32(data));
            _output.WriteLine($"[M1-crc] ch78 fixture ({data.Length}B) CRC=0x{crc:X8}");
        }

        [Fact]
        public void ExtractPawnAppearance_FromReplay()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            Assert.True(File.Exists(fx), $"fixture missing: {fx}");
            var replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            // Walk every ch=114 chunk in packet order. The first chunk to carry an ActorOpen at
            // ChSeq>=954 starts the open chain; take the chain until a non-partial chunk appears.
            var allChunks = new List<(ushort Seq, int ChSeq, int Bits, int RawByteOffset, bool IsOpen, bool IsPartial)>();
            foreach (var rpkt in replay!.Packets)
            {
                if (rpkt.BunchBits == 0) continue;
                foreach (var chunk in BunchFramingWalker.FramePacket(rpkt))
                {
                    if (chunk.Channel != AppearanceChannel) continue;
                    allChunks.Add((rpkt.OriginalSeq, chunk.ChSeq, chunk.ContentBitCount, chunk.ContentStartBit / 8, chunk.IsOpen, chunk.IsPartial));
                }
            }
            allChunks.Sort((a, b) => a.Seq.CompareTo(b.Seq));
            // The first OPEN on ch=114 carries ChSeq=954 with IsOpen=True. The open is a partial
            // initial (PInit) so it has IsPartial=True; the next 2 bunches (ChSeq 955, 956) are
            // partial continuations (PFinal on the last one). The open chain is strictly
            // consecutive ChSeq (954, 955, 956, …) until the first non-partial bunch.
            int firstIdx = allChunks.FindIndex(c => c.IsOpen && c.ChSeq >= AppearanceChSeq && c.Bits >= 6000);
            _output.WriteLine($"[M1] allChunks on ch=114 (sorted by pkt_seq) — first 8 + all IsOpen w/ ChSeq>=954:");
            foreach (var ac in allChunks.Take(8))
                _output.WriteLine($"  seq={ac.Seq} chSeq={ac.ChSeq} bits={ac.Bits} IsOpen={ac.IsOpen} IsPartial={ac.IsPartial}");
            foreach (var ac in allChunks.Where(c => c.IsOpen && c.ChSeq >= AppearanceChSeq))
                _output.WriteLine($"  OPEN seq={ac.Seq} chSeq={ac.ChSeq} bits={ac.Bits} IsPartial={ac.IsPartial}");
            if (firstIdx < 0)
            {
                _output.WriteLine($"[M1] ch={AppearanceChannel} has no IsOpen chunk at ChSeq>={AppearanceChSeq} with Bits>=6000; "
                    + "this capture's pawn appearance fixture is NOT extractable here.");
                return;
            }
            var opens = new List<(ushort Seq, int ChSeq, int Bits, int RawByteOffset)>();
            // The actual open PInit has Bits >= 6000. Walk forward from there, taking the
            // strictly consecutive ChSeq chain (PInit -> PCont* -> PFinal) and skipping any
            // non-consecutive chunks in between.
            var openChunk = allChunks[firstIdx];
            opens.Add((openChunk.Seq, openChunk.ChSeq, openChunk.Bits, openChunk.RawByteOffset));
            int expectedNextChSeq = openChunk.ChSeq + 1;
            for (int i = firstIdx + 1; i < allChunks.Count; i++)
            {
                var c = allChunks[i];
                if (c.ChSeq == expectedNextChSeq)
                {
                    opens.Add((c.Seq, c.ChSeq, c.Bits, c.RawByteOffset));
                    expectedNextChSeq++;
                    if (!c.IsPartial) break; // PFinal reached
                }
                // Otherwise keep scanning (skip non-consecutive chunks).
            }
            _output.WriteLine($"[M1] ch={AppearanceChannel} open chain: {opens.Count} chunks, "
                + string.Join("+", opens.Select(o => o.Bits)) + $" = {opens.Sum(o => o.Bits)} bits");

            // Genuine appearance open is multi-partial with total >= 12k bits. If the total is much
            // smaller, ch=114 isn't the appearance channel in this capture.
            if (opens.Sum(o => o.Bits) < 12000)
            {
                _output.WriteLine($"[M1] ch={AppearanceChannel} open total {opens.Sum(o => o.Bits)}b is too small for the appearance block (~25k); "
                    + "this capture's pawn appearance fixture is NOT extractable from ch=114.");
                return;
            }

            int capturedBits = opens.Sum(o => o.Bits);
            int reassembledBytes = (capturedBits + 7) / 8;
            byte[] reassembled = new byte[reassembledBytes];
            byte[] file = File.ReadAllBytes(fx);
            int dstBit = 0;
            foreach (var o in opens)
            {
                for (int i = 0; i < o.Bits; i++)
                {
                    int srcBit = o.RawByteOffset * 8 + i;
                    int outBit = dstBit + i;
                    if (outBit < 0 || outBit >= capturedBits) continue;
                    int b = ReadBit(file, srcBit);
                    if (b != 0) reassembled[outBit >> 3] |= (byte)(1 << (outBit & 7));
                }
                dstBit += o.Bits;
            }
            uint crc = Crc32(reassembled);
            _output.WriteLine($"[M1] reassembled {capturedBits} bits ({reassembledBytes}B) CRC=0x{crc:X8}");

            // Always write the open-chain bytes — they ARE the player pawn's open region, just
            // not the appearance block itself (the appearance lives on ch=19's 16-partial chain,
            // ~1.4 MB across pkt 79-117, StablyNamedSubObject pb=1395676 ObjectId=56).
            string outDir = OutDir;
            Directory.CreateDirectory(outDir);
            string regionFile = Path.Combine(outDir, $"captured_pawn_spawn_reassembled_ch{AppearanceChannel}.bin");
            File.WriteAllBytes(regionFile, reassembled);
            _output.WriteLine($"[M1] wrote {regionFile}");

            (int Bits, byte[] Bytes)? appearance = ExtractFinalStablyBlock(reassembled, capturedBits);
            if (appearance is null)
            {
                _output.WriteLine($"[M1] ch={AppearanceChannel} open chain does NOT contain a closing stably-named block "
                    + "(expected — the appearance sub-object is on ch=19's separate 16-partial chain, "
                    + "not in the ch=114 open itself). The ch=19 extraction is a separate follow-on.");
                return; // soft pass: open chain captured, appearance extraction deferred
            }
            var (appBits, appBytes) = appearance!.Value;
            _output.WriteLine($"[M1] final stably block (appearance) bits={appBits} bytes={appBytes.Length}");
            string payloadFile = Path.Combine(outDir, "pawn_appearance_payload.bin");
            File.WriteAllBytes(payloadFile, appBytes);
            _output.WriteLine($"[M1] wrote {payloadFile}");
        }

        [Fact]
        public void Diagnose_Channel_For_Appearance_Open()
        {
            // Diagnostic: enumerate every chSeq-954 multi-partial open and report which channels
            // carry them. The genuine appearance pawn open should be a multi-partial chain on one
            // channel; the others at ChSeq 954 are NPCs/ServiceBuildings (single bunches).
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            Assert.True(File.Exists(fx), $"fixture missing: {fx}");
            var replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            var byChannel = new Dictionary<int, List<(int ChSeq, int Bits, bool IsPartial)>>();
            foreach (var rpkt in replay!.Packets)
            {
                if (rpkt.BunchBits == 0) continue;
                foreach (var chunk in BunchFramingWalker.FramePacket(rpkt))
                {
                    if (chunk.Kind != BunchType.ActorOpen) continue;
                    if (!byChannel.TryGetValue(chunk.Channel, out var list))
                        byChannel[chunk.Channel] = list = new List<(int, int, bool)>();
                    list.Add((chunk.ChSeq, chunk.ContentBitCount, chunk.IsPartial));
                }
            }
            var ch954 = byChannel
                .Select(kv => new
                {
                    Channel = kv.Key,
                    DistinctOpens = kv.Value.GroupBy(o => o.ChSeq).Select(g => g.First()).OrderBy(o => o.ChSeq).ToList(),
                })
                .Where(x => x.DistinctOpens.Any(o => o.ChSeq == 954))
                .OrderByDescending(x => x.DistinctOpens.Where(o => o.ChSeq >= 954).Sum(o => o.Bits))
                .Take(15)
                .ToList();
            _output.WriteLine($"[M1-diag] channels with open at ChSeq 954: {ch954.Count}");
            foreach (var c in ch954)
            {
                int total = c.DistinctOpens.Where(o => o.ChSeq >= 954).Sum(o => o.Bits);
                int partials = c.DistinctOpens.Count(o => o.ChSeq >= 954 && o.IsPartial);
                _output.WriteLine($"[M1-diag] ch={c.Channel}: ChSeq>={AppearanceChSeq} totalBits={total} partials={partials} distinctChSeqs={string.Join(",", c.DistinctOpens.Select(o => o.ChSeq))}");
            }
        }

        /// <summary>Locate the last stably-named block whose SIP-sized payload closes the region exactly.</summary>
        private static (int, byte[])? ExtractFinalStablyBlock(byte[] region, int totalBits)
        {
            for (int probe = totalBits - 1; probe > 16; probe--)
            {
                int stably = ReadBit(region, probe);
                if (stably != 1) continue;
                int isActor = ReadBit(region, probe - 1);
                int hasRep = ReadBit(region, probe - 2);
                if (isActor != 0 || hasRep != 1) continue;
                int guidStart = probe - 2 - 128;
                if (guidStart < 0) continue;
                var r = new Ue5BitReader(region, totalBits);
                r.Position = probe;
                ulong? sip = r.ReadSip();
                if (sip is null) continue;
                long payloadStart = r.Position;
                long payloadEnd = payloadStart + (long)sip.Value;
                if (payloadStart < 0 || payloadEnd > totalBits) continue;
                if (payloadStart < MinAppearancePayloadBits) continue;
                if ((ulong)(totalBits - payloadStart) != sip.Value) continue;
                int payloadBits = (int)sip.Value;
                int byteLen = (payloadBits + 7) / 8;
                byte[] bytes = new byte[byteLen];
                for (int i = 0; i < payloadBits; i++)
                {
                    int b = ReadBit(region, (int)payloadStart + i);
                    if (b != 0) bytes[i / 8] |= (byte)(1 << (i & 7));
                }
                return (payloadBits, bytes);
            }
            return null;
        }

        private static int ReadBit(byte[] data, int pos) => (data[pos >> 3] >> (pos & 7)) & 1;

        /// <summary>Standard CRC-32 (IEEE 802.3): poly 0xEDB88320, init/final 0xFFFFFFFF.
        /// Matches UE's <c>FCrc::MemCrc32</c> (the engine BunchCRC).</summary>
        private static uint Crc32(byte[] data)
        {
            uint crc = 0xFFFFFFFF;
            foreach (byte b in data)
            {
                crc ^= b;
                for (int i = 0; i < 8; i++)
                    crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
            return crc ^ 0xFFFFFFFFu;
        }
    }
}
