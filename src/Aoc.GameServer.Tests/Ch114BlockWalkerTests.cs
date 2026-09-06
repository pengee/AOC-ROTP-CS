using Aoc.GameServer.Replay;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    /// <summary>
    /// Tier 1: walk the ch=114 player pawn open chain (18926 bits, 2366 bytes) with the standard
    /// V3 content-block grammar to enumerate every block. The appearance block is the one whose
    /// SubGuid matches the pawn+15 stride (ObjectId=pawn+15 = the "CharacterAppearance" stably-named
    /// sub-object). Output every block's (type, sub_guid, payload_bits) to the test output so we
    /// can identify the appearance candidate empirically.
    /// </summary>
    public sealed class Ch114BlockWalkerTests
    {
        private readonly ITestOutputHelper _output;
        public Ch114BlockWalkerTests(ITestOutputHelper output) => _output = output;

        [Fact]
        public void Walk_Ch114_OpenChain_Blocks()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            if (!File.Exists(fx)) { _output.WriteLine("fixture missing"); return; }
            var replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            // 1) Collect ch=114 chunks in packet order
            var allChunks = new List<(ushort Seq, int ChSeq, int Bits, int RawByteOffset, bool IsOpen, bool IsPartial)>();
            foreach (var rpkt in replay!.Packets)
            {
                if (rpkt.BunchBits == 0) continue;
                foreach (var c in BunchFramingWalker.FramePacket(rpkt))
                {
                    if (c.Channel != 114) continue;
                    allChunks.Add((rpkt.OriginalSeq, c.ChSeq, c.ContentBitCount, c.ContentStartBit / 8, c.IsOpen, c.IsPartial));
                }
            }
            allChunks.Sort((a, b) => a.Seq.CompareTo(b.Seq));

            // 2) Find the first PInit (IsOpen=True AND Bits>=6000), then walk the chain
            int firstIdx = allChunks.FindIndex(c => c.IsOpen && c.ChSeq >= 954 && c.Bits >= 6000);
            if (firstIdx < 0) { _output.WriteLine("no PInit found"); return; }
            var opens = new List<(ushort Seq, int ChSeq, int Bits, int RawByteOffset)>();
            opens.Add((allChunks[firstIdx].Seq, allChunks[firstIdx].ChSeq, allChunks[firstIdx].Bits, allChunks[firstIdx].RawByteOffset));
            int expectedNext = allChunks[firstIdx].ChSeq + 1;
            for (int i = firstIdx + 1; i < allChunks.Count; i++)
            {
                var c = allChunks[i];
                if (c.ChSeq == expectedNext)
                {
                    opens.Add((c.Seq, c.ChSeq, c.Bits, c.RawByteOffset));
                    expectedNext++;
                    if (!c.IsPartial) break;
                }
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
                    int b = (file[srcBit >> 3] >> (srcBit & 7)) & 1;
                    if (b != 0) reassembled[outBit >> 3] |= (byte)(1 << (outBit & 7));
                }
                dstBit += o.Bits;
            }
            _output.WriteLine($"[Ch114] reassembled {capturedBits} bits ({reassembledBytes}B) "
                + $"CRC=0x{Crc32(reassembled):X8}");

            // Save the reassembled bytes for further analysis
            string outDir = Path.Combine(AppContext.BaseDirectory, "Resources", "pawn_appearance_ch114.bin");
            try { File.WriteAllBytes(outDir, reassembled); _output.WriteLine($"[Ch114] wrote {outDir}"); } catch { /* not critical */ }

            // 3) Walk the V3 content blocks within the region
            var reader = new Ue5BitReader(reassembled, capturedBits);
            int blockIdx = 0;
            var netGuidExportTracker = new NetGuidExportTracker();
            while (reader.Position < capturedBits && !reader.Overflowed)
            {
                int posBefore = reader.Position;
                var block = ContentBlockReader.ReadBlock(ref reader, capturePayload: true, netGuidExportTracker, channel: 114);
                if (block is null) break;
                if (reader.Position == posBefore) break;
                var b = block.Value;
                _output.WriteLine($"  blk#{blockIdx++:2d} type={b.Type,-20} subGuid=Obj{b.SubGuid.ObjectId} Srv{b.SubGuid.ServerId} Rnd{b.SubGuid.Randomizer:X8} payloadBits={b.PayloadBits,8} (consumed {reader.Position - posBefore}b)");
            }
        }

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