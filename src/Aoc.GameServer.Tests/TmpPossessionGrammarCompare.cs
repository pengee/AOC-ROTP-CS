using Aoc.GameServer.Replay;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Wire;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;
using Xunit.Abstractions;

namespace Aoc.GameServer.Tests;

// P2 round 35 (2026-10-12): the post-open property emitter prep. TWO genuinely-validated
// [0][1] forms exist: the possession (chSeq 992: the 17-bit constant + an 11-bit handle 90
// + SIP(129) + the guid — LIVE-PROVEN on our wire) and the genuine 958/959 blocks (parsed by
// ContentBlockReader as [0][1]+SIP(P) with 6-bit handles per the 37-bound). This test parses
// the GENUINE possession bunch from the capture with the repo's own reader and byte-compares
// the structural envelope against OUR emitted possession, settling which block grammar the
// client accepts for a follow-up property bunch. Never hard-fails the suite (diagnostic).
public class TmpPossessionGrammarCompare(ITestOutputHelper output)
{
    [Fact]
    public void Compare()
    {
        var fixturePath = Path.Combine(AppContext.BaseDirectory, "Resources", "replay_data.bin");
        ReplayData? replay = ReplayData.TryLoad(fixturePath);
        Assert.NotNull(replay);

        var lines = new List<string>();
        byte[]? genuineContent = null;
        int genuineBits = 0;
        int genuinePkt = -1;

        int pktIndex = 0;
        foreach (ReplayPacket pkt in replay!.Packets)
        {
            if (pkt.BunchBits == 0) { pktIndex++; continue; }
            foreach (BunchChunk chunk in BunchFramingWalker.FramePacket(pkt))
            {
                if (chunk.Channel == 3 && chunk.ChSeq == 992 && !chunk.IsPartial)
                {
                    genuinePkt = pktIndex;
                    genuineBits = chunk.ContentBitCount;
                    genuineContent = new byte[(genuineBits + 7) / 8];
                    var r = new Ue5BitReader(pkt.Raw, pkt.Raw.Length * 8)
                    {
                        Position = chunk.ContentStartBit,
                    };
                    r.SetBunchEnd(chunk.ContentStartBit + genuineBits);
                    for (int i = 0; i < genuineBits; i++)
                    {
                        if (r.ReadBit() != 0) { genuineContent[i >> 3] |= (byte)(1 << (i & 7)); }
                    }
                }
            }
            pktIndex++;
        }

        Assert.NotNull(genuineContent);
        lines.Add($"genuine possession: pkt#{genuinePkt} contentBits={genuineBits}");

        // Raw bits of the genuine possession content (LSB-first, 8/byte, 64/line).
        lines.Add("genuine content bits:");
        var d = new Ue5BitReader(genuineContent!, genuineBits);
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < genuineBits; i++)
        {
            sb.Append(d.ReadBit() != 0 ? '1' : '0');
            if ((i & 63) == 63) { sb.Append('\n'); }
            else if ((i & 7) == 7) { sb.Append(' '); }
        }
        lines.Add(sb.ToString());

        // Parse with the repo's ContentBlockReader ([0][1]+SIP(P) form).
        var w = new Ue5BitReader(genuineContent!, genuineBits);
        w.SetBunchEnd(genuineBits);
        var blk = ContentBlockReader.ReadBlock(ref w, capturePayload: true, forceUnconditionalGuid: true);
        if (blk is null)
        {
            lines.Add("ReadBlock: null");
        }
        else
        {
            lines.Add($"ReadBlock: type={blk.Value.Type} payloadBits={blk.Value.PayloadBits} consumed={blk.Value.ConsumedBits} overflow={blk.Value.HardOverflow}");
            if (blk.Value.PayloadBytes is { Length: > 0 } pay)
            {
                lines.Add($"payload[{pay.Length}B]: {Convert.ToHexString(pay, 0, Math.Min(pay.Length, 48))}");
            }
        }
        lines.Add($"reader after block: bit {w.Position}/{genuineBits}");

        // Handle reads under both candidate encodings, at the post-envelope position.
        // (a) the 2048-bound Full form (the possession emitter's): 11 bits;
        // (b) the 37-bound variable form: 6 bits.
        int payloadStart = blk is null ? 17 : (genuineBits - blk.Value.PayloadBits is int x && x >= 0 ? x : 17);
        foreach ((int maxHandle, string label) in new[] { (2048, "full2048"), (37, "var37") })
        {
            try
            {
                var h = new Ue5BitReader(genuineContent!, genuineBits);
                h.SetBunchEnd(genuineBits);
                h.Position = payloadStart;
                uint handle = h.ReadSerializeInt((uint)maxHandle);
                lines.Add($"handle@{label} (from bit {payloadStart}): {handle} (read to bit {h.Position})");
            }
            catch (Exception ex)
            {
                lines.Add($"handle@{label} threw: {ex.GetType().Name}");
            }
        }

        // OUR emitted possession content for the structural comparison (a minted block;
        // guid VALUES differ from the capture — compare the ENVELOPE + handle bits).
        SpawnProfile profile = new() { PcChannel = 3, PcChSequence = 954, ServerId = 60 };
        PlayerNetGuidBlock block = new()
        {
            PlayerController = 16777216UL,
            Pawn = 16777218UL,
            PlayerState = 16777220UL,
        };
        (byte[] ours, int ourBits) = PossessionEmitter.BuildContent(block, profile);
        lines.Add($"our possession content: bits={ourBits}");
        var od = new Ue5BitReader(ours, ourBits);
        var osb = new System.Text.StringBuilder();
        for (int i = 0; i < ourBits; i++)
        {
            osb.Append(od.ReadBit() != 0 ? '1' : '0');
            if ((i & 63) == 63) { osb.Append('\n'); }
            else if ((i & 7) == 7) { osb.Append(' '); }
        }
        lines.Add("our content bits:");
        lines.Add(osb.ToString());

        // Byte-level envelope comparison: how many leading bits match the genuine?
        int match = 0;
        var gr = new Ue5BitReader(genuineContent!, genuineBits);
        var or = new Ue5BitReader(ours, ourBits);
        int limit = Math.Min(genuineBits, ourBits);
        while (match < limit && gr.ReadBit() == or.ReadBit()) { match++; }
        lines.Add($"leading matching bits: {match}/{limit}");

        // Parse OUR content with the same reader: what does the client-side block grammar
        // see as our block header + payload size? (Our constant is 17 bits; the genuine's
        // header reads as [0][1]+SIP(155) = 18 bits.)
        var ow = new Ue5BitReader(ours, ourBits);
        ow.SetBunchEnd(ourBits);
        var ourBlk = ContentBlockReader.ReadBlock(ref ow, capturePayload: true, forceUnconditionalGuid: true);
        if (ourBlk is null)
        {
            lines.Add("our ReadBlock: null");
        }
        else
        {
            lines.Add($"our ReadBlock: type={ourBlk.Value.Type} payloadBits={ourBlk.Value.PayloadBits} " +
                      $"consumed={ourBlk.Value.ConsumedBits} overflow={ourBlk.Value.HardOverflow}");
            if (ourBlk.Value.PayloadBytes is { Length: > 0 } opay)
            {
                lines.Add($"our payload[{opay.Length}B]: {Convert.ToHexString(opay, 0, Math.Min(opay.Length, 24))}");
            }
        }
        lines.Add($"our reader after block: bit {ow.Position}/{ourBits}");

        string outPath = RepoPath("Debugging/output/p2_possession_grammar_compare.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        File.WriteAllLines(outPath, lines);
        foreach (string line in lines.Take(40)) { output.WriteLine(line); }
    }

    private static string RepoPath(string rel)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AOC-ROTP-CS.sln"))) { dir = dir.Parent; }
        return Path.Combine(dir!.FullName, rel);
    }
}
