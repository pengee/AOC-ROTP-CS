// G3c TRIAGE (2026-11-20) - tile the ch19 region probe's STRUCTURAL WRAPPER: the 487b SNA +
// the 8 small content blocks around the (now generative, r104d) morph block. This is the last
// captured emission on the live path (~2.3Kb, docs/plans G3c). The test (1) PINS the inventory
// as the regression baseline for the generative wrapper twin and (2) writes a full hex dump of
// every wrapper block (SNA fields + block headers + payload bit windows) to
// Debugging/output/g3c_wrapper_tile.md - the decode input for the per-block law writers.
using System.Text;
using Aoc.GameServer.Protocol.Emit;
using Aoc.GameServer.Replay;
using Aoc.Protocol.Replication;
using Aoc.Protocol.Wire;
using Xunit;

namespace Aoc.GameServer.Tests;

public class G3cRegionWrapperTriageTests
{
    [Fact]
    public void Tile_Wrapper_Pins_Inventory_And_Dumps_Law_Input()
    {
        byte[] content = AppearanceChainRegionProbe.Content;
        int bits = AppearanceChainRegionProbe.ContentBits;
        Assert.Equal(29_350, bits);

        StringBuilder sb = new();
        sb.AppendLine("# G3c tile - ch19 region 955 wrapper (29,350b probe, morph generative since r104d)");
        sb.AppendLine();

        // ---------- 1) the SNA ----------
        Ue5BitReader r = new(content, bits);
        r.SetBunchEnd(bits);
        r.Position = 0;
        var sna = SpawnHeaderReader.ReadSerializeNewActor(ref r);
        int snaBits = r.Position;
        sb.AppendLine($"## SNA: {snaBits} bits (expected 487)");
        sb.AppendLine($"- actor    = {sna.Actor.ObjectId:X16}|{sna.Actor.ServerId}|{sna.Actor.Randomizer}");
        sb.AppendLine($"- archetype= {sna.Archetype.ObjectId:X16}|{sna.Archetype.ServerId}|{sna.Archetype.Randomizer}");
        sb.AppendLine($"- level    = {sna.Level.ObjectId:X16}|{sna.Level.ServerId}|{sna.Level.Randomizer}");
        sb.AppendLine($"- transform: {sna.Transform}");
        sb.AppendLine($"- valid per SpawnHeaderReader: {SpawnHeaderReader.IsValidSpawnHeader(sna)}");
        Assert.Equal(487, snaBits);

        // ---------- 2) the 9 content blocks ----------
        List<ContentBlockReader.ContentBlock> blocks = new();
        while (r.Position < bits)
        {
            ContentBlockReader.ContentBlock? b =
                ContentBlockReader.ReadBlock(ref r, capturePayload: false, forceUnconditionalGuid: true);
            if (b is null || b.Value.HardOverflow)
            {
                sb.AppendLine($"!! walk stopped at {r.Position} (null={b is null} overflow={b?.HardOverflow})");
                break;
            }
            blocks.Add(b.Value);
        }
        Assert.Equal(9, blocks.Count);
        Assert.Equal(bits, r.Position);   // exact tile, zero residue

        sb.AppendLine();
        sb.AppendLine("## Block inventory");
        sb.AppendLine("| # | start | end | consumed | type | sub guid | stably | deleted | class guid | outer guid | payloadBits |");
        sb.AppendLine("|---|-------|-----|----------|------|----------|--------|---------|------------|------------|-------------|");
        for (int i = 0; i < blocks.Count; i++)
        {
            ContentBlockReader.ContentBlock b = blocks[i];
            string sub = b.SubGuid.ObjectId != 0 || b.Type is ContentBlockReader.BlockType.DynamicSubObject or ContentBlockReader.BlockType.StablyNamedSubObject
                ? $"{b.SubGuid.ObjectId:X8}({b.SubGuid.ObjectId})|{b.SubGuid.ServerId}|{b.SubGuid.Randomizer}" : "-";
            string cls = b.ClassGuid.ObjectId != 0 ? $"{b.ClassGuid.ObjectId:X16}|{b.ClassGuid.ServerId}|{b.ClassGuid.Randomizer}" : "-";
            string outer = b.OuterGuid.ObjectId != 0 ? $"{b.OuterGuid.ObjectId:X8}|{b.OuterGuid.ServerId}|{b.OuterGuid.Randomizer}" : "-";
            sb.AppendLine($"| {i} | {b.StartBit} | {b.StartBit + b.ConsumedBits} | {b.ConsumedBits} | {b.Type} | {sub} | {b.StablyNamed} | {b.ObjectDeleted} | {cls} | {outer} | {b.PayloadBits} |");
        }

        // ---------- 3) payload hex dumps of the 8 wrapper blocks (morph = skip, law CLOSED) ----------
        sb.AppendLine();
        sb.AppendLine("## Wrapper payload dumps (LSB-first wire bytes; header = bits before the payload)");
        for (int i = 0; i < blocks.Count; i++)
        {
            ContentBlockReader.ContentBlock b = blocks[i];
            if (b.PayloadBits > 4096) { sb.AppendLine($"- block {i}: payload {b.PayloadBits}b SKIPPED (the morph block - M1 law, MorphStructLawTests)"); continue; }
            int payloadStart = b.StartBit + b.ConsumedBits - b.PayloadBits;
            int headerBits = payloadStart - b.StartBit;
            sb.AppendLine();
            sb.AppendLine($"### block {i}: header {headerBits}b @ {b.StartBit}, payload {b.PayloadBits}b @ {payloadStart}");
            sb.AppendLine("header: " + Hex(content, b.StartBit, headerBits));
            sb.AppendLine("payload: " + Hex(content, payloadStart, b.PayloadBits));
        }

        string dir = AppContext.BaseDirectory;
        while (dir is not null && !Directory.Exists(Path.Combine(dir, "Debugging"))) dir = Path.GetDirectoryName(dir);
        Assert.NotNull(dir);
        string outPath = Path.Combine(dir, "Debugging", "output", "g3c_wrapper_tile.md");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        File.WriteAllText(outPath, sb.ToString());
        Assert.Contains("## SNA", File.ReadAllText(outPath));
    }

    private static string Hex(byte[] data, int bitStart, int bitCount)
    {
        StringBuilder sb = new();
        for (int i = 0; i < bitCount; i += 8)
        {
            int v = 0;
            for (int j = 0; j < 8 && i + j < bitCount; j++)
            {
                int p = bitStart + i + j;
                v |= ((data[p >> 3] >> (p & 7)) & 1) << j;
            }
            sb.Append($"{v:x2} ");
            if ((i / 8) % 16 == 15) sb.Append("| ");
        }
        return sb.ToString().TrimEnd();
    }
}
