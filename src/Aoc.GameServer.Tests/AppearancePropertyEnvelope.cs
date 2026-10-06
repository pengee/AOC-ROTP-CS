// The property-envelope pin (2026-10-05, run 21 follow-up): the client parses a stably-named
// sub-object payload as a PROPERTY STREAM ([bounded handle][SIP payloadBits][value], the
// sub_3F2DC60 loop) - run 21 proved it ("ReceiveProperties: Invalid property terminator
// handle - Handle=20" on our raw morph array). This pass walks region#49's appearance payload
// (blk2, 15893b) as a property stream across a range of bounded-handle Maxima and reports the
// walk that consumes the payload EXACTLY - the handle bound is derived from the walk that
// self-validates, not guessed. Never hard-fails.
using Aoc.GameServer.Replay;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class AppearancePropertyEnvelope(ITestOutputHelper output)
    {
        private static readonly string FixturePath =
            Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");

        [Fact]
        public void Walk_Appearance_Payload_As_Property_Stream()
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
            lines.Add($"region 955: {bits} bits");

            // The appearance block's payload — the TRUE form (Verify_Region49_Header_Forms):
            // the region starts at the 128-bit guid (0x9DCCA2|60|1860730596), stably@128=1,
            // SIP@129=7442 (16b) -> the payload = [145, 7587). The block's [hasRep][isActor]
            // bits live in the missing chSeq-954 initial.
            int payloadStart = 145;
            int payloadEnd = 7587;
            lines.Add($"appearance payload=[{payloadStart},{payloadEnd}) ({payloadEnd - payloadStart}b)");

            // The 2.6 nested-prelude walk first: [SIP handle][SIP subLen][skip subLen] pairs,
            // terminating on handle 0. Then the property stream on the remainder.
            var wr = new Ue5BitReader(content!, bits);
            wr.SetBunchEnd(bits);
            wr.Position = payloadStart;
            int preludeEnd = payloadStart;
            var pairs = new List<string>();
            bool preludeOk = false;
            while (wr.Position < payloadEnd - 2 && pairs.Count < 64)
            {
                var snap = wr.Save();
                ulong? h = wr.ReadSip();
                if (h is null) { wr.Restore(snap); break; }
                if (h == 0)
                {
                    preludeEnd = wr.Position;
                    pairs.Add($"[0 @+{snap.Pos - payloadStart}]");
                    preludeOk = true;
                    break;
                }
                ulong? subLen = wr.ReadSip();
                if (subLen is null || wr.Position + (long)subLen.Value > payloadEnd)
                {
                    wr.Restore(snap);
                    break;
                }
                wr.ReadBits((int)subLen.Value);
                pairs.Add($"[h={h} subLen={subLen} @+{snap.Pos - payloadStart}]");
                preludeEnd = wr.Position;
                preludeOk = true;
            }
            lines.Add($"prelude: {(preludeOk ? $"PRESENT {pairs.Count} pairs, ends @+{preludeEnd - payloadStart}" : "not detected")}");
            foreach (string p2 in pairs.Take(16)) { lines.Add("    " + p2); }
            payloadStart = preludeEnd;
            lines.Add($"property stream from @+{payloadStart - 145} (abs {payloadStart})");

            // Walk the payload as a property stream across handle Maxima; the validating walk
            // consumes the payload EXACTLY with entries whose [handle][SIP][value] chain closes.
            foreach (int max in new[] { 4, 5, 8, 10, 12, 16, 20, 24, 28, 32, 40, 48, 56, 64, 96, 128 })
            {
                var pr = new Ue5BitReader(content!, bits);
                pr.SetBunchEnd(bits);
                pr.Position = payloadStart;
                var entries = new List<string>();
                int consumed = payloadStart;
                bool clean = true;
                while (pr.Position < payloadEnd && entries.Count < 40)
                {
                    int posBefore = pr.Position;
                    uint handle = pr.ReadSerializeInt((uint)max);
                    if (pr.Overflowed) { clean = false; break; }
                    if (handle >= (uint)max)
                    {
                        entries.Add($"TERMINATOR h={handle} @+{posBefore - payloadStart}");
                        consumed = pr.Position;
                        break;
                    }
                    ulong? payloadSip2 = pr.ReadSip();
                    if (payloadSip2 is null) { clean = false; break; }
                    int valueBits = (int)payloadSip2.Value;
                    if (valueBits < 0 || pr.Position + valueBits > payloadEnd) { clean = false; break; }
                    string head = HexHead(content!, pr.Position, Math.Min(valueBits, 40));
                    entries.Add($"h={handle} pb={valueBits} @+{posBefore - payloadStart} head={head}");
                    pr.ReadBits(valueBits);
                    consumed = pr.Position;
                }
                bool exact = clean && consumed == payloadEnd;
                lines.Add($"max={max}: entries={entries.Count} consumed={consumed}/{payloadEnd} " +
                          $"({(exact ? "EXACT END ***" : clean ? "clean-but-short" : "BROKEN")})");
                if (entries.Count > 0 && entries.Count <= 24)
                {
                    foreach (string e in entries) { lines.Add("    " + e); }
                }
            }

            string outPath = RepoOutputPath("p2_appearance_propstream.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
            File.WriteAllLines(outPath, lines);
            foreach (string line in lines.Take(70))
            {
                output.WriteLine(line);
            }
        }

        private static string HexHead(byte[] content, int startBit, int bitCount)
        {
            int byteLen = (bitCount + 7) / 8;
            var bytes = new byte[byteLen];
            for (int i = 0; i < bitCount && (startBit + i) < content.Length * 8; i++)
            {
                if (((content[(startBit + i) >> 3] >> ((startBit + i) & 7)) & 1) != 0)
                {
                    bytes[i >> 3] |= (byte)(1 << (i & 7));
                }
            }
            return Convert.ToHexString(bytes, 0, Math.Min(bytes.Length, 16)).ToLowerInvariant();
        }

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
