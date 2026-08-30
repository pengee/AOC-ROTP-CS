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
    /// GOAL 1: Decode ALL genuine ch3 post-open bunches as V3 content-block streams.
    ///
    /// For each non-open ch3 bunch from replay_data.bin, parse the content as a sequence of
    /// V3 content blocks ([bHasRepLayout][bIsActor][...]) until payload exhaustion. For each
    /// channel-actor block ([x][1]), extract the inner command stream as
    /// [bDelete][SIP(handle)][SIP(paramLen)][paramBits] and report every (handle, paramLen).
    ///
    /// Output → Debugging/output/ch3_block_decode.txt
    /// </summary>
    public sealed class ReplayCh3BlockDecoder
    {
        private readonly ITestOutputHelper _output;
        public ReplayCh3BlockDecoder(ITestOutputHelper output) => _output = output;

        private const ulong PcArchetype = 0x309FD7F5912A3C33;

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
        public void DecodeAllCh3PostOpenBunches()
        {
            string fx = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
            var replay = ReplayData.TryLoad(fx);
            Assert.NotNull(replay);

            // locate PC channel by archetype
            int pcChannel = 3;
            var reasm = new PartialReassembler(region =>
            {
                if (region.ContentBits < 192) return;
                try
                {
                    var r = new Ue5BitReader(region.Content, region.ContentBits);
                    r.SetBunchEnd(region.ContentBits);
                    IntrepidNetGuid.Read(ref r);
                    var arch = IntrepidNetGuid.Read(ref r);
                    if (arch.ObjectId == PcArchetype) pcChannel = region.Channel;
                }
                catch { }
            }, filterNonActorChannels: true);
            foreach (var rpkt in replay!.Packets)
            {
                if (rpkt.BunchBits == 0) continue;
                foreach (var chunk in BunchFramingWalker.FramePacket(rpkt))
                    reasm.Feed(chunk, rpkt.Raw);
            }
            reasm.AbandonAll();

            var sb = new StringBuilder();
            sb.AppendLine($"PC channel = {pcChannel}");
            sb.AppendLine();

            int pktIdx = 0;
            int totalBunches = 0;
            int blocksParsed = 0;

            foreach (var rpkt in replay.Packets)
            {
                pktIdx++;
                if (rpkt.BunchBits == 0) continue;
                int bufBits = rpkt.Raw.Length * 8;

                List<BunchChunk> chunks;
                try { chunks = BunchFramingWalker.FramePacket(rpkt).ToList(); }
                catch { continue; }

                foreach (var chunk in chunks)
                {
                    if (chunk.Channel != pcChannel || chunk.Kind == BunchType.ActorOpen) continue;
                    if (chunk.ContentBitCount < 4) continue;
                    int end = chunk.ContentStartBit + chunk.ContentBitCount;
                    if (end > bufBits) continue;
                    totalBunches++;

                    // extract raw bits of this bunch's content
                    byte[] raw = new byte[(chunk.ContentBitCount + 7) / 8];
                    var rr = new Ue5BitReader(rpkt.Raw, bufBits);
                    rr.Position = chunk.ContentStartBit;
                    rr.SetBunchEnd(end);
                    for (int i = 0; i < chunk.ContentBitCount; i++)
                        if (rr.ReadBit() != 0) raw[i / 8] |= (byte)(1 << (i & 8));

                    sb.AppendLine($"── pkt={pktIdx} seq={chunk.Channel} kind={chunk.Kind} " +
                        $"bits={chunk.ContentBitCount} hex={Convert.ToHexString(raw)}");

                    // walk content blocks within the bunch body
                    var br = new Ue5BitReader(raw, raw.Length * 8);
                    br.SetBunchEnd(raw.Length * 8);
                    int blockIdx = 0;

                    while (!br.Overflowed && br.RemainingBits >= 2)
                    {
                        int blockStart = br.Position;
                        int bhr = br.ReadBit();
                        int bia = br.ReadBit();

                        if (bia == 1)
                        {
                            // channel-actor root block: SIP(payloadBits) + payload
                            ulong? nSip = br.ReadSip();
                            if (nSip is null)
                            {
                                sb.AppendLine($"  blk[{blockIdx}] [{bhr}][{bia}] @bit{blockStart}: SIP read fail at bit {br.Position}");
                                break;
                            }
                            sb.AppendLine($"  blk[{blockIdx}] [{bhr}][{bia}] CHANNEL-ACTOR " +
                                $"payload={nSip.Value}bits @bit{br.Position}");

                            // try to decode commands inside the payload
                            int payEnd = br.Position + (int)nSip.Value;
                            if (payEnd > raw.Length * 8)
                            {
                                sb.AppendLine($"    !! payload overruns bunch ({payEnd} > {raw.Length * 8})");
                                break;
                            }
                            DecodeCommands(sb, raw, br.Position, (int)nSip.Value);
                            br.Position = payEnd;
                        }
                        else
                        {
                            // sub-object block: GUID(128) + stably + deleted + class/name + outer + SIP(payload)
                            var subGuid = IntrepidNetGuid.Read(ref br);
                            int stably = br.ReadBit();
                            bool deleted = false;
                            ulong payloadBits = 0;
                            int payloadStart = 0;

                            if (stably == 1)
                            {
                                // stably-named: FString name follows, no class GUID
                                // FString = SIP(charCount+?) then chars — we just skip to payload
                                // for now, report and advance conservatively
                                sb.AppendLine($"  blk[{blockIdx}] [{bhr}][{bia}] STABLY-NAMED subobj " +
                                    $"guid=0x{subGuid.ObjectId:X16} @bit{br.Position}");
                                // can't easily parse FString here without full reader; stop walking
                                sb.AppendLine("    (stably-named block — stopping walk for this bunch)");
                                break;
                            }
                            else
                            {
                                deleted = br.ReadBit() == 1;
                                if (!deleted)
                                {
                                    var clsGuid = IntrepidNetGuid.Read(ref br);
                                    int outerIsActor = br.ReadBit();
                                    var nSip = br.ReadSip();
                                    if (nSip is null)
                                    {
                                        sb.AppendLine($"  blk[{blockIdx}] [{bhr}][{bia}] DYNAMIC " +
                                            $"guid=0x{subGuid.ObjectId:X16} SIP fail");
                                        break;
                                    }
                                    payloadBits = nSip.Value;
                                    payloadStart = br.Position;
                                    sb.AppendLine($"  blk[{blockIdx}] [{bhr}][{bia}] DYNAMIC " +
                                        $"sub=0x{subGuid.ObjectId:X16} cls=0x{clsGuid.ObjectId:X16} " +
                                        $"outer={(outerIsActor == 1 ? "actor" : "guid")} payload={payloadBits}b");
                                    br.Position += (int)payloadBits;
                                }
                                else
                                {
                                    byte closeReason = (byte)br.ReadBits(8);
                                    sb.AppendLine($"  blk[{blockIdx}] [{bhr}][{bia}] DELETED " +
                                        $"reason={closeReason}");
                                }
                            }
                        }

                        blockIdx++;
                        blocksParsed++;
                        if (blockIdx > 32) { sb.AppendLine("  ... max blocks"); break; }
                    }

                    if (blockIdx == 0)
                        sb.AppendLine("  (no blocks parsed)");
                    sb.AppendLine();
                }
            }

            sb.AppendLine($"total post-open ch{pcChannel} bunches: {totalBunches}; blocks walked: {blocksParsed}");
            string file = Path.Combine(OutDir, "ch3_block_decode.txt");
            File.WriteAllText(file, sb.ToString());
            _output.WriteLine($"bunches: {totalBunches}, blocks: {blocksParsed} -> {file}");
            Assert.True(totalBunches > 0, "no bunches decoded");
        }

        /// <summary>
        /// Try to decode a command sequence from the payload region:
        /// [bDelete][SIP(handle)][SIP(paramLen)][paramBits] repeating.
        /// Reports every candidate interpretation.
        /// </summary>
        private void DecodeCommands(StringBuilder sb, byte[] data, int startBit, int lengthBits)
        {
            // dump the raw payload bits for manual inspection
            var bits = new List<char>();
            for (int i = 0; i < Math.Min(lengthBits, 128); i++)
            {
                int pos = startBit + i;
                if (pos < data.Length * 8 && (data[pos >> 3] >> (pos & 7) & 1) != 0)
                    bits.Add('1');
                else
                    bits.Add('0');
            }
            sb.AppendLine($"    payload[0..{Math.Min(lengthBits, 128)}]: {new string(bits.ToArray())}");

            // hypothesis A: [del-bit][SIP(handle)][SIP(paramLen)][paramBits]...
            for (int delOffset = 0; delOffset <= 1; delOffset++)
            {
                int pos = startBit + delOffset;
                if (pos >= startBit + lengthBits) break;

                // read SIP handle
                uint handle = 0; int shift = 0;
                while (pos + 8 <= startBit + lengthBits)
                {
                    byte g = 0;
                    for (int k = 0; k < 8; k++)
                        if ((data[(pos + k) >> 3] >> ((pos + k) & 7) & 1) != 0) g |= (byte)(1 << k);
                    pos += 8;
                    handle |= (uint)((g & 0x7F) << shift);
                    if ((g & 0x80) == 0) break;
                    shift += 7;
                }

                // read SIP paramLen
                uint paramLen = 0; shift = 0;
                while (pos + 8 <= startBit + lengthBits)
                {
                    byte g = 0;
                    for (int k = 0; k < 8; k++)
                        if ((data[(pos + k) >> 3] >> ((pos + k) & 7) & 1) != 0) g |= (byte)(1 << k);
                    pos += 8;
                    paramLen |= (uint)((g & 0x7F) << shift);
                    if ((g & 0x80) == 0) break;
                    shift += 7;
                }

                sb.AppendLine($"    hyp(del@{delOffset}): handle={handle} paramLen={paramLen} consumed_to_bit={pos}");
            }

            // hypothesis B: fixed-width SI(handle, 512) = 9 bits + SIP(0)
            {
                int pos = startBit;
                uint h = 0;
                for (int k = 0; k < 9 && pos < startBit + lengthBits; k++, pos++)
                    if ((data[pos >> 3] >> (pos & 7) & 1) != 0) h |= (uint)(1 << k);
                sb.AppendLine($"    hyp(fixed9): handle={h} remaining={startBit + lengthBits - pos}bits");
            }
        }
    }
}
