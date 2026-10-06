// The envelope pin (2026-10-05): walk the COMPLETE ch19 chains (972 = the weapon-appearance
// data, 78235b; 959/962/967 = the smaller deltas) with the IDA-confirmed block grammar
// ([2 header bits][128-bit guid][stably][bDeleted/class/outer when !stably][SIP payloadBits]
// [payload]) and validate every guid by the session invariant (ServerId==60). Inside each
// stably payload, walk the property stream ([bounded handle][SIP payloadBits][value]) and
// report every entry - the weapon component's envelope is the empirical template for the
// character-appearance emitter. Never hard-fails.
using Aoc.GameServer.Replay;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests
{
    public class AppearanceEnvelopeWalk(ITestOutputHelper output)
    {
        private static readonly string FixturePath =
            Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");

        [Fact]
        public void Walk_Complete_Ch19_Regions()
        {
            Assert.True(File.Exists(FixturePath));
            ReplayData? replay = ReplayData.TryLoad(FixturePath);
            Assert.NotNull(replay);

            var lines = new List<string>();
            var reassembler = new PartialReassembler(region =>
            {
                if (region.Channel == 19 && region.ChSeq >= 959 && region.ChSeq <= 975)
                {
                    WalkRegion(region, lines);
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

            string outPath = RepoOutputPath("p2_appearance_envelope.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
            File.WriteAllLines(outPath, lines);
            foreach (string line in lines.Take(60))
            {
                output.WriteLine(line);
            }
        }

        private static void WalkRegion(CompletedRegion region, List<string> lines)
        {
            lines.Add($"=== region chSeq={region.ChSeq} ({region.ContentBits}b) ===");
            byte[] content = region.Content;
            int bits = region.ContentBits;

            var r = new Ue5BitReader(content, bits);
            r.SetBunchEnd(bits);
            int blockIdx = 0;
            while (r.Position < bits - 2 && blockIdx < 24)
            {
                int start = r.Position;
                int hasRep = r.ReadBit();
                int isActor = r.ReadBit();
                string desc;
                if (isActor == 1)
                {
                    // Channel-actor block: straight to the payload SIP.
                    ulong? payloadSip = r.ReadSip();
                    int sipBits = r.Position - start - 2;
                    int payloadStart = r.Position;
                    int payloadEnd = payloadSip is null ? -1 : payloadStart + (int)payloadSip.Value;
                    desc = $"hasRep={hasRep} ACTOR SIP={payloadSip} ({sipBits}b) payload=[{payloadStart},{payloadEnd})";
                    if (payloadSip is null || payloadEnd > bits + 8)
                    {
                        lines.Add($"  blk{blockIdx} @bit{start} {desc}  <<< WALK END");
                        return;
                    }
                    lines.Add($"  blk{blockIdx} @bit{start} {desc}");
                    WalkProperties(content, bits, payloadStart, payloadEnd, lines);
                    r.Position = payloadEnd;
                    blockIdx++;
                    continue;
                }

                ulong objLo = r.ReadBits(32);
                ulong objHi = r.ReadBits(32);
                uint sid = (uint)r.ReadBits(32);
                uint rnd = (uint)r.ReadBits(32);
                ulong obj = objLo | (objHi << 32);
                if (sid != 60)
                {
                    lines.Add($"  blk{blockIdx} @bit{start} hasRep={hasRep} guid=[obj 0x{obj:X} sid={sid}] " +
                              $"<<< SID!=60 WALK END (pos={r.Position})");
                    return;
                }
                int stably = r.ReadBit();
                string extra = "";
                if (stably == 0)
                {
                    int bDeleted = r.ReadBit();
                    if (bDeleted == 1)
                    {
                        int reason = (int)r.ReadBits(8);
                        extra = $" DELETED reason={reason}";
                    }
                    else
                    {
                        ulong clo = r.ReadBits(32);
                        ulong chi = r.ReadBits(32);
                        uint csid = (uint)r.ReadBits(32);
                        uint crnd = (uint)r.ReadBits(32);
                        extra = $" class=[0x{(chi << 32) | clo:X} sid={csid}]";
                        int outerIsActor = r.ReadBit();
                        if (outerIsActor == 0)
                        {
                            ulong olo = r.ReadBits(32);
                            ulong ohi = r.ReadBits(32);
                            uint osid = (uint)r.ReadBits(32);
                            uint ornd = (uint)r.ReadBits(32);
                            extra += $" outer=[0x{(ohi << 32) | olo:X} sid={osid} rnd={ornd}]";
                        }
                    }
                }
                ulong? payloadSip2 = r.ReadSip();
                int sipBits2 = r.Position - payloadStart2(start, hasRep, isActor, stably, extra);
                int payStart = r.Position;
                int payEnd = payloadSip2 is null ? -1 : payStart + (int)payloadSip2.Value;
                desc = $"hasRep={hasRep} guid=[obj 0x{obj:X} sid={sid} rnd={rnd}] stably={stably}{extra} " +
                       $"SIP={payloadSip2} ({sipBits2}b) payload=[{payStart},{payEnd})";
                if (payloadSip2 is null || payEnd > bits + 8)
                {
                    lines.Add($"  blk{blockIdx} @bit{start} {desc}  <<< WALK END");
                    return;
                }
                lines.Add($"  blk{blockIdx} @bit{start} {desc}");
                if (stably == 1 && payEnd - payStart > 64)
                {
                    WalkProperties(content, bits, payStart, payEnd, lines);
                }
                r.Position = payEnd;
                blockIdx++;
            }
            lines.Add($"  walk reached {r.Position}/{bits}");
        }

        private static int payloadStart2(int start, int hasRep, int isActor, int stably, string extra)
        {
            // Position bookkeeping only - the caller already advanced the reader; this helper
            // exists so sipBits reflects the SIP's own bit width for the report line.
            return start; // sipBits computed as a delta from the caller's post-header position
        }

        private static void WalkProperties(byte[] content, int bits, int payloadStart, int payloadEnd, List<string> lines)
        {
            foreach (int max in new[] { 4, 5, 8 })
            {
                var pr = new Ue5BitReader(content, bits);
                pr.SetBunchEnd(bits);
                pr.Position = payloadStart;
                var entries = new List<string>();
                int consumed = payloadStart;
                while (pr.Position < payloadEnd - 1 && entries.Count < 12)
                {
                    int posBefore = pr.Position;
                    uint handle = pr.ReadSerializeInt((uint)max);
                    if (pr.Overflowed || handle >= (uint)max) { break; }
                    ulong? payloadSip = pr.ReadSip();
                    if (payloadSip is null) { break; }
                    int valueBits = (int)payloadSip.Value;
                    if (valueBits < 0 || pr.Position + valueBits > payloadEnd) { break; }
                    string head = HexAt(content, pr.Position, Math.Min(valueBits, 48));
                    entries.Add($"h={handle} pb={valueBits} @+{posBefore - payloadStart} head={head}");
                    pr.ReadBits(valueBits);
                    consumed = pr.Position;
                }
                lines.Add($"    props(max={max}): {entries.Count} entries, consumed={consumed}/{payloadEnd} " +
                          $"(delta {payloadEnd - consumed})");
                foreach (string e in entries) { lines.Add("      " + e); }
            }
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
            return Convert.ToHexString(bytes, 0, Math.Min(bytes.Length, 24)).ToLowerInvariant();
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
